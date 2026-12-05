using GoingMedievalGodMode.Core;
using GoingMedievalGodMode.UI;
using NSMedieval;
using NSMedieval.Manager;
using NSMedieval.Model;
using NSMedieval.State;
using NSMedieval.View;
using NSMedieval.Village;
using UnityEngine;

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
        public static string PlacementLabel { get; private set; }
        public static string LastMessage { get; private set; }

        public static int ClampAmount(Resource res, int amount)
        {
            var max = res != null && res.HasQuality ? MaxEquipmentAmount : MaxAmount;
            return Mathf.Clamp(amount, 1, max);
        }

        public static bool Spawn(Resource res, int amount, Vector3 position)
        {
            LastMessage = null;
            var ok = Safe.Run("Spawn.Pile", () => SpawnInternal(res, amount, position), false);
            if (!ok && string.IsNullOrEmpty(LastMessage))
            {
                LastMessage = "Spawn failed — see the God Mode session log.";
            }
            Report(ok);
            return ok;
        }

        /// <summary>Every spawn outcome is shown on screen and written to the session log (failures included).</summary>
        private static void Report(bool ok)
        {
            if (string.IsNullOrEmpty(LastMessage))
            {
                return;
            }
            Toast.Show(ok ? $"<color=#7fc76b>{LastMessage}</color>" : $"<color=#d9584d>{LastMessage}</color>");
            if (ok)
            {
                Plugin.Log.LogInfo($"[Spawn] {LastMessage}");
            }
            else
            {
                Plugin.Log.LogWarning($"[Spawn] FAILED: {LastMessage}");
            }
        }

        private static void Fail(string message)
        {
            LastMessage = message;
            Report(false);
        }

        private static bool SpawnInternal(Resource res, int amount, Vector3 position)
        {
            if (res == null)
            {
                LastMessage = "Pick an item first.";
                return false;
            }
            if (VillageManager.ActiveVillage?.Map == null || !Game.TryGet<ResourcePileManager>(out var piles))
            {
                LastMessage = "No active colony map.";
                return false;
            }

            amount = ClampAmount(res, amount);
            var name = ItemCatalog.Prettify(res.GetID());

            if (!string.IsNullOrEmpty(res.BuildingBlueprintID))
            {
                if (Game.TryGet<GlobalSaveController>(out var save) && save.IsBuildingLocked(res.BuildingBlueprintID))
                {
                    LastMessage = $"{name} is locked in this game (research or DLC required).";
                    return false;
                }
                // Structure piles are single objects; quantity does not apply (matches native behaviour).
                piles.SpawnPile(res, position + Vector3.up * 0.1f, res.GetID());
                amount = 1;
            }
            else
            {
                piles.SpawnPile(new ResourceInstance(res, amount), position);
            }

            LastMessage = $"Spawned {amount} × {name} ({res.GetID()}) at {position.x:0},{position.y:0},{position.z:0}";
            return true;
        }

        // ----- Placement mode -----

        public static void BeginPlacement(Resource res, int amount, string label)
        {
            if (res == null)
            {
                Fail("Pick an item first.");
                return;
            }
            var count = ClampAmount(res, amount);
            BeginPlacement($"{count} × {label}", point => Spawn(res, count, point), res.GetID());
        }

        /// <summary>Generic cursor placement: each left click on open ground runs <paramref name="action"/>.</summary>
        public static void BeginPlacement(string label, System.Func<Vector3, bool> action, string logId = null)
        {
            if (action == null)
            {
                return;
            }
            placementAction = action;
            PlacementLabel = label;
            UIState.PlacementActive = true;
            LastMessage = "Click the map to spawn. Right-click or Esc to stop.";
            Toast.Show($"Placing {PlacementLabel} — click the map  ·  right-click / Esc to stop");
            Plugin.Log.LogInfo($"[Spawn] Placement mode: {label}" + (logId != null ? $" ({logId})" : ""));
        }

        /// <summary>Runs an arbitrary spawn action at the camera centre, with the same feedback as item spawns.</summary>
        public static bool RunAtCameraCenter(System.Func<Vector3, bool> action)
        {
            if (!TryRaycast(new Vector3(Screen.width / 2f, Screen.height / 2f, 0f), out var point))
            {
                Fail("Camera centre is not over the ground — point the camera at the map.");
                return false;
            }
            return action(point);
        }

        /// <summary>Lets other features report through the spawner's toast + log channel.</summary>
        public static void ReportExternal(bool ok, string message)
        {
            LastMessage = message;
            Report(ok);
        }

        public static void CancelPlacement(string reason = null)
        {
            if (!UIState.PlacementActive)
            {
                return;
            }
            UIState.PlacementActive = false;
            placementAction = null;
            LastMessage = reason ?? "Placement stopped.";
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
                Fail("Click landed on a game panel — click open ground on the map.");
                return;
            }
            if (TryRaycast(Input.mousePosition, out var point))
            {
                var action = placementAction;
                Safe.Run("Spawn.PlacementAction", () => { action?.Invoke(point); });
            }
            else
            {
                Fail("No ground under the cursor.");
            }
        }

        public static bool SpawnAtCameraCenter(Resource res, int amount)
        {
            if (!TryRaycast(new Vector3(Screen.width / 2f, Screen.height / 2f, 0f), out var point))
            {
                Fail("Camera centre is not over the ground — point the camera at the map.");
                return false;
            }
            return Spawn(res, amount, point);
        }

        public static bool HasSelection => selected != null;

        public static string SelectionName => selected != null ? selected.name : null;

        public static bool SpawnAtSelection(Resource res, int amount)
        {
            if (selected == null)
            {
                Fail("Select a settler, building or object on the map first.");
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
