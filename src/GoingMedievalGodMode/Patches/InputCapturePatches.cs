using GoingMedievalGodMode.UI;
using HarmonyLib;
using NSMedieval;
using NSMedieval.Enums;
using NSMedieval.Manager;

namespace GoingMedievalGodMode.Patches
{
    /// <summary>
    /// Every world/camera input listener (selection, placement, scroll zoom, spawn points) asks
    /// GuiInputListener.IsMouseOverGui() before acting. Reporting "over GUI" while the pointer is on our
    /// window stops clicks, drags and scroll from reaching the map. In spawn-placement mode, left/right clicks
    /// anywhere are claimed too (scroll zoom and middle-mouse camera control keep working).
    /// </summary>
    [HarmonyPatch(typeof(GuiInputListener), nameof(GuiInputListener.IsMouseOverGui))]
    internal static class MouseOverGuiPatch
    {
        private static void Postfix(ref bool __result)
        {
            if (__result || UIState.BypassCapture)
            {
                return;
            }
            if (UIState.IsPointerOverModUI || (UIState.PlacementActive && UIState.PrimaryMouseActivity))
            {
                __result = true;
            }
        }
    }

    /// <summary>Suppress game hotkeys (camera WASD, speed, build shortcuts, ESC…) while typing in our text fields.</summary>
    [HarmonyPatch(typeof(KeybindingManager), nameof(KeybindingManager.ExecuteKeybindingEvent))]
    internal static class KeybindingExecutePatch
    {
        private static bool Prefix() => !UIState.KeyboardCaptured;
    }

    [HarmonyPatch(typeof(KeybindingManager), nameof(KeybindingManager.ExecuteKeybindingIntervalEvent))]
    internal static class KeybindingIntervalPatch
    {
        private static bool Prefix() => !UIState.KeyboardCaptured;
    }

    [HarmonyPatch(typeof(KeybindingManager), nameof(KeybindingManager.ExecuteKeybindingUpEvent))]
    internal static class KeybindingUpPatch
    {
        private static bool Prefix() => !UIState.KeyboardCaptured;
    }

    /// <summary>Polled bindings (IsKeybindingKeyDown / IsKeybindingKeyPressed) all funnel through ShouldProcessEvent.</summary>
    [HarmonyPatch(typeof(KeybindingManager), "ShouldProcessEvent", typeof(KeyInputEvent))]
    internal static class KeybindingPollPatch
    {
        private static bool Prefix(ref bool __result)
        {
            if (!UIState.KeyboardCaptured)
            {
                return true;
            }
            __result = false;
            return false;
        }
    }

    /// <summary>
    /// ESC closes our window first (matching how native panels consume ESC) instead of opening the game menu.
    /// </summary>
    [HarmonyPatch(typeof(GlobalKeybindingManager), "OnEscapeKey")]
    internal static class EscapeKeyPatch
    {
        private static bool Prefix()
        {
            if (GodModeHost.Instance != null && GodModeHost.Instance.HandleEscape())
            {
                return false;
            }
            return true;
        }
    }
}
