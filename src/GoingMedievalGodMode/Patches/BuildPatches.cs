using System;
using System.Reflection;
using GoingMedievalGodMode.Core;
using GoingMedievalGodMode.Features.Build;
using HarmonyLib;
using NSMedieval;
using NSMedieval.BuildingComponents;
using NSMedieval.Construction;
using NSMedieval.Goap;
using NSMedieval.Goap.Actions;
using NSMedieval.State;
using NSMedieval.Types;

namespace GoingMedievalGodMode.Patches
{
    /// <summary>
    /// Instant Deconstruct: every deconstruct path (drag order, info-panel button, keybind, context menu) ends in
    /// SetMarkedForDestruction(true). We queue the building and complete it next frame via the native
    /// BuildingDeconstructed (normal material refund), outside the game's own iteration.
    /// </summary>
    [HarmonyPatch(typeof(BaseBuildingInstance), nameof(BaseBuildingInstance.SetMarkedForDestruction))]
    internal static class InstantDeconstructPatch
    {
        private static void Postfix(BaseBuildingInstance __instance, bool value)
        {
            if (!value || !BuildFeatures.InstantDeconstruct || __instance == null)
            {
                return;
            }
            Safe.Run("Patch.InstantDeconstruct", () =>
            {
                // MarkedForDestruction stays false when the game rejected the order (e.g. building locked by an event).
                if (__instance.MarkedForDestruction && __instance.ConstructionPhase == ConstructionPhase.Finished)
                {
                    BuildFeatures.QueueDeconstruct(__instance);
                }
            });
        }
    }

    /// <summary>
    /// Instant Mining / Instant Harvest: settlers still walk to the target, but the timed "obtaining" step finishes
    /// immediately, so yields, skill XP and drops are produced normally. Scoped to player settlers only (enemy
    /// plant cutting uses a different action and is untouched).
    /// </summary>
    [HarmonyPatch(typeof(MapResourceActions), nameof(MapResourceActions.StartObtaining))]
    internal static class InstantWorkPatch
    {
        private const float InstantSeconds = 0.05f;
        private const string ClosureField = "totalTime";
        private static readonly FieldInfo TickEventField = AccessTools.Field(typeof(GoapAction), "OnTickEvent");
        private static bool loggedSuccess;
        private static bool loggedFailure;

        private static void Postfix(GoapAction __result, OrderType order)
        {
            if (__result == null)
            {
                return;
            }
            var isMining = order == OrderType.Digging;
            var isHarvest = order == OrderType.Chopping || order == OrderType.CutAllVegetation || order == OrderType.Harvesting;
            if (!isMining && !isHarvest)
            {
                return;
            }

            var action = __result;
            action.OnPostInit = () => Safe.Run("Patch.InstantWork", () =>
            {
                if ((isMining && !BuildFeatures.InstantMining) || (isHarvest && !BuildFeatures.InstantHarvest))
                {
                    return;
                }
                if (!(action.AgentOwner is HumanoidInstance settler) || !settler.IsLabourer())
                {
                    return;
                }
                ShortenTimer(action);
            });
        }

        /// <summary>The timer lives in the compiler-generated closure shared by the action's OnTick handler.</summary>
        private static void ShortenTimer(GoapAction action)
        {
            if (TickEventField?.GetValue(action) is Delegate tick)
            {
                foreach (var handler in tick.GetInvocationList())
                {
                    var target = handler.Target;
                    var field = target != null ? AccessTools.Field(target.GetType(), ClosureField) : null;
                    if (field == null || field.FieldType != typeof(float))
                    {
                        continue;
                    }
                    if ((float)field.GetValue(target) > InstantSeconds)
                    {
                        field.SetValue(target, InstantSeconds);
                    }
                    if (!loggedSuccess)
                    {
                        loggedSuccess = true;
                        Plugin.Log.LogInfo("[Build] Instant work hook active (obtaining timer shortened).");
                    }
                    return;
                }
            }
            if (!loggedFailure)
            {
                loggedFailure = true;
                Plugin.Log.LogWarning("[Build] Instant work: could not locate the obtaining timer; the game may have changed. Feature inactive.");
            }
        }
    }

    // ---------------------------------------------------------------------------------------------------------
    // Ignore Structural Stability (experimental, opt-in). Narrow hooks only; stability propagation math is untouched.
    // ---------------------------------------------------------------------------------------------------------

    /// <summary>Blueprints count as supported, so settlers (and "Complete All") will build them.</summary>
    [HarmonyPatch(typeof(BuildingsManagerMain), nameof(BuildingsManagerMain.HasStabilityToBuild))]
    internal static class StabilityHasSupportPatch
    {
        private static bool Prefix(ref bool __result)
        {
            if (!BuildFeatures.IgnoreStability)
            {
                return true;
            }
            __result = true;
            return false;
        }
    }

    /// <summary>Unsupported structures are not queued for collapse while the toggle is on.</summary>
    [HarmonyPatch(typeof(BuildingsManagerMain), nameof(BuildingsManagerMain.DestroyBuildingStabilityZero),
        typeof(int), typeof(int), typeof(int))]
    internal static class StabilityCollapsePatch
    {
        private static bool Prefix() => !BuildFeatures.IgnoreStability;
    }

    /// <summary>
    /// Player placement removes zero-stability blueprints right after StabilityManager.PlaceBlueprints, before the first
    /// one is put on the map. Only lookups inside that window are raised, so all other stability maths keep the real value.
    /// MouseUpSpawnInitializeBuildings itself must NOT be patched: rewriting it with Harmony breaks the exits of its
    /// nested using/foreach blocks, and every wall and floor is then placed twice.
    /// </summary>
    internal static class PlacementWindow
    {
        private static int openFrame = -1;
        public static bool IsOpen => openFrame == UnityEngine.Time.frameCount;
        public static void Open() => openFrame = BuildFeatures.IgnoreStability ? UnityEngine.Time.frameCount : -1;
        public static void Close() => openFrame = -1;
    }

    [HarmonyPatch(typeof(StabilityManager), nameof(StabilityManager.PlaceBlueprints))]
    internal static class PlacementWindowOpenPatch
    {
        private static void Postfix() => PlacementWindow.Open();
    }

    [HarmonyPatch(typeof(BuildingPlacementManager), "ObjectPlacedOnMap")]
    internal static class PlacementWindowClosePatch
    {
        private static void Prefix() => PlacementWindow.Close();
    }

    [HarmonyPatch(typeof(StabilityManager), nameof(StabilityManager.GetBlueprintStability), typeof(Vec3Int))]
    internal static class StabilityPlacementPatch
    {
        private static void Postfix(ref byte __result)
        {
            if (__result == 0 && PlacementWindow.IsOpen)
            {
                __result = 1;
            }
        }
    }
}
