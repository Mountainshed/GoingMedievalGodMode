using GoingMedievalGodMode.Config;
using UnityEngine;

namespace GoingMedievalGodMode.UI
{
    /// <summary>
    /// Shared UI state read by the input-capture Harmony patches. All rects are in logical (unscaled) GUI space.
    /// </summary>
    internal static class UIState
    {
        public static bool HudVisible;
        public static Rect HudRect;

        public static bool WindowVisible;
        public static Rect WindowRect;

        /// <summary>True while one of our IMGUI text fields owns keyboard focus.</summary>
        public static bool KeyboardCaptured;

        /// <summary>"Spawn at cursor" mode: left/right clicks on the map belong to the mod, not the game.</summary>
        public static bool PlacementActive;

        /// <summary>Set while the mod itself asks the game's UI hit-test, so our capture patch stays out of the way.</summary>
        public static bool BypassCapture;

        /// <summary>Left/right mouse button pressed, held or released this frame (middle button stays with the camera).</summary>
        public static bool PrimaryMouseActivity =>
            Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButtonUp(0) || Input.GetMouseButtonUp(1);

        public static float Scale => Mathf.Clamp(ModConfig.UIScale?.Value ?? 1f, 0.6f, 2.5f);

        /// <summary>Mouse position converted to logical GUI space (top-left origin, divided by UI scale).</summary>
        public static Vector2 MouseGuiPosition
        {
            get
            {
                var m = Input.mousePosition;
                return new Vector2(m.x, Screen.height - m.y) / Scale;
            }
        }

        public static bool IsPointerOverModUI
        {
            get
            {
                if (!HudVisible && !WindowVisible)
                {
                    return false;
                }
                var p = MouseGuiPosition;
                return (WindowVisible && WindowRect.Contains(p)) || (HudVisible && HudRect.Contains(p));
            }
        }
    }
}
