using System.Collections.Generic;
using System.Linq;
using GoingMedievalGodMode.Core;
using NSEipix;
using NSEipix.Base;
using NSMedieval.BuildingComponents;
using NSMedieval.Construction;
using NSMedieval.Manager;
using NSMedieval.Terrain;
using NSMedieval.Types;
using NSMedieval.Village;
using static GoingMedievalGodMode.Core.Lang;

namespace GoingMedievalGodMode.Features.Build
{
    /// <summary>
    /// Build &amp; Terraform features. Native toggles are plain (unsaved) fields on game singletons, so their state is
    /// read straight from the game. Mod-owned toggles are static, in-memory only, and reset on scene change.
    /// </summary>
    internal static class BuildFeatures
    {
        private static readonly Queue<BaseBuildingInstance> DeconstructQueue = new Queue<BaseBuildingInstance>();

        // Mod-owned runtime toggles (consumed by Patches/BuildPatches.cs).
        public static bool InstantDeconstruct;
        public static bool InstantMining;
        public static bool InstantHarvest;
        public static bool IgnoreStability;

        public static ICheat InstantBuildCheat { get; private set; }
        public static ICheat FreeBuildCheat { get; private set; }
        public static ICheat InstantDeconstructCheat { get; private set; }
        public static ICheat InstantMiningCheat { get; private set; }
        public static ICheat InstantTerraformCheat { get; private set; }
        public static ICheat InstantHarvestCheat { get; private set; }
        public static ICheat InstantClearCheat { get; private set; }
        public static ICheat IgnoreStabilityCheat { get; private set; }

        public static void Register()
        {
            InstantBuildCheat = CheatRegistry.Register(new DelegateCheat("build.instant", N("Instant Build"),
                () => Game.TryGet<BuildingPlacementManager>(out var m) && m.Autoconstruct,
                v => { if (Game.TryGet<BuildingPlacementManager>(out var m)) m.Autoconstruct = v; }));

            FreeBuildCheat = CheatRegistry.Register(new DelegateCheat("build.free", N("Free Build"),
                () => Game.TryGet<BuildingPlacementManager>(out var m) && m.ConstructWithoutResource,
                v => { if (Game.TryGet<BuildingPlacementManager>(out var m)) m.ConstructWithoutResource = v; }));

            InstantDeconstructCheat = CheatRegistry.Register(new DelegateCheat("build.deconstruct", N("Instant Deconstruct"),
                () => InstantDeconstruct, v => InstantDeconstruct = v));

            InstantMiningCheat = CheatRegistry.Register(new DelegateCheat("build.mining", N("Instant Mining"),
                () => InstantMining, v => InstantMining = v));

            InstantTerraformCheat = CheatRegistry.Register(new DelegateCheat("build.terraform", N("Instant Terraform"),
                () => Game.TryGet<GroundManager>(out var g) && g.InstantDig,
                v => { if (Game.TryGet<GroundManager>(out var g)) g.InstantDig = v; }));

            InstantHarvestCheat = CheatRegistry.Register(new DelegateCheat("build.harvest", N("Instant Harvest"),
                () => InstantHarvest, v => InstantHarvest = v));

            InstantClearCheat = CheatRegistry.Register(new DelegateCheat("build.clear", N("Instant Clear"),
                () => Game.TryGet<PlantResourceManager>(out var p) && p.InstantCut,
                v => { if (Game.TryGet<PlantResourceManager>(out var p)) p.InstantCut = v; }));

            IgnoreStabilityCheat = CheatRegistry.Register(new DelegateCheat("build.stability", N("No Stability"),
                () => IgnoreStability, v => IgnoreStability = v));
        }

        /// <summary>Reset mod-owned toggles (native ones die with their singletons on scene change).</summary>
        public static void ResetRuntimeState()
        {
            InstantDeconstruct = InstantMining = InstantHarvest = IgnoreStability = false;
            DeconstructQueue.Clear();
        }

        public static void QueueDeconstruct(BaseBuildingInstance building) => DeconstructQueue.Enqueue(building);

        /// <summary>Called every frame from the host (main thread), outside the game's own iteration loops.</summary>
        public static void Tick()
        {
            var processed = 0;
            while (DeconstructQueue.Count > 0 && processed++ < 64)
            {
                var building = DeconstructQueue.Dequeue();
                Safe.Run("Build.InstantDeconstruct", () =>
                {
                    if (building == null || building.HasDisposed || !building.MarkedForDestruction ||
                        building.ConstructionPhase != ConstructionPhase.Finished)
                    {
                        return;
                    }
                    building.SetMarkedForDestruction(false); // drops the queued deconstruct job
                    building.BuildingDeconstructed(building.WorldPosition); // native completion: refunds materials
                });
            }
        }

        /// <summary>
        /// Mirrors the native "finishAllBluerpints" dev command: collects all unfinished/blueprint buildings,
        /// completes the supported ones, and retries the rest as they gain support until nothing more can be completed.
        /// </summary>
        public static int CompleteAllBlueprints()
        {
            return Safe.Run("Build.CompleteAll", () =>
            {
                var map = VillageManager.ActiveVillage?.Map;
                if (map == null)
                {
                    Plugin.Log.LogWarning("[Build] No active village map; cannot complete blueprints.");
                    return 0;
                }

                var list = new List<BaseBuildingInstance>();
                foreach (var type in new[] { GridDataType.BuildingUnfinished, GridDataType.BuildingBlueprint,
                             GridDataType.BeamUnfinished, GridDataType.BeamBlueprint })
                {
                    list.AddRange(map.GetWorldObjectsList<BaseBuildingInstance>(type));
                }
                foreach (var type in new[] { GridDataType.Stairs, GridDataType.Roof })
                {
                    list.AddRange(map.GetWorldObjectsList<BaseBuildingInstance>(type)
                        .Where(b => b.ConstructionPhase == ConstructionPhase.Blueprint || b.ConstructionPhase == ConstructionPhase.Foundation));
                }

                var pending = list.Where(b => b != null && !b.HasDisposed && b.OwnedByPlayer())
                    .Distinct()
                    .OrderBy(b => b.GetGridPosition().y)
                    .ToList();
                var total = pending.Count;
                Plugin.Log.LogInfo($"[Build] Completing {total} blueprint(s)");
                CompleteInOrder(pending, 0);
                return total;
            }, 0);
        }

        private static void CompleteInOrder(List<BaseBuildingInstance> pending, int pass)
        {
            var progressed = false;
            for (var i = pending.Count - 1; i >= 0; i--)
            {
                var b = pending[i];
                if (b == null || b.HasDisposed)
                {
                    pending.RemoveAt(i);
                    continue;
                }
                if (b.HasStabilityToBuild || IgnoreStability)
                {
                    b.AutoConstructSequence();
                    pending.RemoveAt(i);
                    progressed = true;
                }
            }

            // Lower floors finishing can give upper blueprints support; retry a bounded number of times.
            if (pending.Count > 0 && (progressed || pass < 3) && pass < 60 && MonoSingleton<TaskController>.IsInstantiated())
            {
                MonoSingleton<TaskController>.Instance.WaitForUnscaled(0.1f).Then(() =>
                    Safe.Run("Build.CompleteAll.Retry", () => CompleteInOrder(pending, pass + 1)));
            }
            else if (pending.Count > 0)
            {
                Plugin.Log.LogInfo($"[Build] {pending.Count} blueprint(s) left unfinished (no structural support).");
            }
        }
    }
}
