using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using GoingMedievalGodMode.Core;
using GoingMedievalGodMode.UI;
using NSMedieval;
using NSMedieval.Manager;
using NSMedieval.Model;
using NSMedieval.State;
using NSMedieval.View;
using NSMedieval.Village;
using UnityEngine;
using static GoingMedievalGodMode.Core.Lang;

namespace GoingMedievalGodMode.Features.Spawn
{
    /// <summary>
    /// Spawns vanilla resource piles through the game's own ResourcePileManager (the same path the native
    /// "spawnResource" dev command uses). Nothing custom is attached to the piles, so saves stay vanilla.
    /// </summary>
    internal static class Spawner
    {
        public const int MaxAmount = 5000;
        public const int MaxEquipmentAmount = 100;

        /// <summary>What a map click does while placement mode is on (items, settlers, animals...).</summary>
        private static System.Func<Vector3, bool> placementAction;

        private static SelectableObjectController hookedSelection;
        private static SelectableObject selected;

        public static bool PlacementActive => UIState.PlacementActive;
        public static Phrase PlacementLabel { get; private set; }
        public static Phrase LastMessage { get; private set; }

        public static int ClampAmount(Resource res, int amount)
        {
            var max = res != null && res.HasQuality ? MaxEquipmentAmount : MaxAmount;
            return Mathf.Clamp(amount, 1, max);
        }

        public static bool Spawn(Resource res, int amount, Vector3 position)
        {
            LastMessage = null;
            var ok = Safe.Run("Spawn.Pile", () => SpawnInternal(res, amount, position), false);
            if (!ok && LastMessage == null)
            {
                LastMessage = new Phrase("Spawn failed — see the God Mode session log.");
            }
            Report(ok);
            return ok;
        }

        /// <summary>Every spawn outcome is shown on screen and written to the session log (failures included).</summary>
        private static void Report(bool ok)
        {
            if (LastMessage == null)
            {
                return;
            }
            Toast.Show($"<color={(ok ? "#7fc76b" : "#d9584d")}>{LastMessage.Shown}</color>");
            if (ok)
            {
                Plugin.Log.LogInfo($"[Spawn] {LastMessage}");
            }
            else
            {
                Plugin.Log.LogWarning($"[Spawn] FAILED: {LastMessage}");
            }
        }

        private static void Fail(Phrase message)
        {
            LastMessage = message;
            Report(false);
        }

        private static bool SpawnInternal(Resource res, int amount, Vector3 position)
        {
            if (res == null)
            {
                LastMessage = new Phrase("Pick an item first.");
                return false;
            }
            if (VillageManager.ActiveVillage?.Map == null || !Game.TryGet<ResourcePileManager>(out var piles))
            {
                LastMessage = new Phrase("No active colony map.");
                return false;
            }

            amount = ClampAmount(res, amount);
            var name = ItemCatalog.PhraseFor(res);

            if (!string.IsNullOrEmpty(res.BuildingBlueprintID))
            {
                if (Game.TryGet<GlobalSaveController>(out var save) && save.IsBuildingLocked(res.BuildingBlueprintID))
                {
                    LastMessage = new Phrase("{0} is locked in this game (research or DLC required).", name);
                    return false;
                }
                // Structure piles are single objects; quantity does not apply (matches native behaviour).
                piles.SpawnPile(res, position + Vector3.up * 0.1f, res.GetID());
                amount = 1;
            }
            else
            {
                SpawnPile(piles, new ResourceInstance(res, amount), position);
            }

            LastMessage = new Phrase("Spawned {0} × {1} ({2}) at {3:0},{4:0},{5:0}", amount, name, res.GetID(), position.x, position.y, position.z);
            return true;
        }

        // The game adds optional parameters to this method between versions (1.3 added skipSpawnParticles). A compiled
        // call names every parameter, so it would only work on the version it was built against. Looked up instead.
        private static readonly MethodInfo SpawnPileMethod = typeof(ResourcePileManager)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(m =>
            {
                var p = m.GetParameters();
                return m.Name == nameof(ResourcePileManager.SpawnPile) && p.Length >= 2 && p[0].ParameterType == typeof(ResourceInstance) &&
                       p[1].ParameterType == typeof(Vector3) && p.Skip(2).All(x => x.HasDefaultValue);
            });

        /// <summary>Calls the game's own SpawnPile, leaving every optional parameter at the game's default.</summary>
        private static void SpawnPile(ResourcePileManager piles, ResourceInstance resource, Vector3 position)
        {
            if (SpawnPileMethod == null)
            {
                throw new System.MissingMethodException(nameof(ResourcePileManager), nameof(ResourcePileManager.SpawnPile));
            }
            var args = SpawnPileMethod.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : null).ToArray();
            args[0] = resource;
            args[1] = position;
            try
            {
                SpawnPileMethod.Invoke(piles, args);
            }
            catch (TargetInvocationException e) when (e.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(e.InnerException).Throw(); // log the game's own error, not the wrapper
            }
        }

        // ----- Placement mode -----

        public static void BeginPlacement(Resource res, int amount, Phrase label)
        {
            if (res == null)
            {
                Fail(new Phrase("Pick an item first."));
                return;
            }
            var count = ClampAmount(res, amount);
            BeginPlacement(new Phrase("{0} × {1}", count, label), point => Spawn(res, count, point), res.GetID());
        }

        /// <summary>Generic cursor placement: each left click on open ground runs <paramref name="action"/>.</summary>
        public static void BeginPlacement(Phrase label, System.Func<Vector3, bool> action, string logId = null)
        {
            if (action == null)
            {
                return;
            }
            placementAction = action;
            PlacementLabel = label;
            UIState.PlacementActive = true;
            LastMessage = new Phrase("Click the map to spawn. Right-click or Esc to stop.");
            Toast.Show(T("Placing {0} — click the map  ·  right-click / Esc to stop", label.Shown));
            Plugin.Log.LogInfo($"[Spawn] Placement mode: {label}" + (logId != null ? $" ({logId})" : ""));
        }

        /// <summary>Runs an arbitrary spawn action at the camera centre, with the same feedback as item spawns.</summary>
        public static bool RunAtCameraCenter(System.Func<Vector3, bool> action)
        {
            if (!TryRaycast(new Vector3(Screen.width / 2f, Screen.height / 2f, 0f), out var point))
            {
                Fail(new Phrase("Camera centre is not over the ground — point the camera at the map."));
                return false;
            }
            return action(point);
        }

        /// <summary>Lets other features report through the spawner's toast + log channel.</summary>
        public static void ReportExternal(bool ok, Phrase message)
        {
            LastMessage = message;
            Report(ok);
        }

        public static void CancelPlacement(Phrase reason = null)
        {
            if (!UIState.PlacementActive)
            {
                return;
            }
            UIState.PlacementActive = false;
            placementAction = null;
            LastMessage = reason ?? new Phrase("Placement stopped.");
        }

        /// <summary>Per-frame placement handling (host Update, before the game sees the click thanks to the input patch).</summary>
        public static void Tick(bool drawAllowed)
        {
            EnsureSelectionHook();
            if (!UIState.PlacementActive)
            {
                return;
            }
            if (!drawAllowed)
            {
                CancelPlacement();
                return;
            }
            if (Input.GetMouseButtonDown(1))
            {
                CancelPlacement();
                return;
            }
            if (!Input.GetMouseButtonDown(0) || UIState.IsPointerOverModUI)
            {
                return;
            }
            if (IsOverGameUI())
            {
                Fail(new Phrase("Click landed on a game panel — click open ground on the map."));
                return;
            }
            if (TryRaycast(Input.mousePosition, out var point))
            {
                var action = placementAction;
                Safe.Run("Spawn.PlacementAction", () => { action?.Invoke(point); });
            }
            else
            {
                Fail(new Phrase("No ground under the cursor."));
            }
        }

        public static bool SpawnAtCameraCenter(Resource res, int amount) =>
            RunAtCameraCenter(point => Spawn(res, amount, point));

        public static bool HasSelection => selected != null;

        public static bool SpawnAtSelection(Resource res, int amount)
        {
            if (selected == null)
            {
                Fail(new Phrase("Select a settler, building or object on the map first."));
                return false;
            }
            return Spawn(res, amount, selected.transform.position);
        }

        public static bool TryRaycast(Vector3 screenPosition, out Vector3 point)
        {
            point = default;
            var gameplay = Game.TryGet<CameraManager>(out var cameras) ? cameras.GameplayCamera : null;
            foreach (var camera in new[] { gameplay, Camera.main })
            {
                if (camera == null || !camera.isActiveAndEnabled)
                {
                    continue;
                }
                if (Physics.Raycast(camera.ScreenPointToRay(screenPosition), out var hit, float.PositiveInfinity, CombatUtils.RaycastMask))
                {
                    point = hit.point;
                    return true;
                }
            }
            Plugin.Log.LogInfo($"[Spawn] Raycast missed at screen {screenPosition} (gameplay camera: {(gameplay != null ? gameplay.name : "none")}, main: {(Camera.main != null ? Camera.main.name : "none")}, mask: {CombatUtils.RaycastMask})");
            return false;
        }

        /// <summary>Asks the game's own UI hit-test (bypassing our capture) whether a native panel is under the cursor.</summary>
        private static bool IsOverGameUI()
        {
            UIState.BypassCapture = true;
            try
            {
                return GuiInputListener.IsMouseOverGui();
            }
            finally
            {
                UIState.BypassCapture = false;
            }
        }

        private static void EnsureSelectionHook()
        {
            if (!Game.TryGet<SelectableObjectController>(out var controller) || controller == hookedSelection)
            {
                return;
            }
            hookedSelection = controller;
            selected = null;
            controller.OnSelectedEvent += obj => selected = obj;
            controller.OnDeSelectedEvent += obj =>
            {
                if (obj == selected)
                {
                    selected = null;
                }
            };
            controller.DeselectAllEvent += () => selected = null;
        }

        public static void ResetRuntimeState()
        {
            CancelPlacement();
            selected = null;
            LastMessage = null;
        }
    }
}
