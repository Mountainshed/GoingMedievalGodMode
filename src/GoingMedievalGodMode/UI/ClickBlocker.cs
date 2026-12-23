using UnityEngine;
using UnityEngine.UI;

namespace GoingMedievalGodMode.UI
{
    /// <summary>
    /// IMGUI does not stop the game's own (uGUI) buttons underneath from reacting to the same click or hover.
    /// Invisible raycast targets on a top-most canvas cover our window and HUD button so they do.
    /// Lives under the mod's hidden host object; nothing here is ever saved.
    /// </summary>
    internal sealed class ClickBlocker
    {
        private readonly RectTransform window;
        private readonly RectTransform hudButton;

        public ClickBlocker(Transform host)
        {
            var root = new GameObject("GodMode_ClickBlocker") { hideFlags = HideFlags.HideAndDontSave };
            root.transform.SetParent(host, false);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            root.AddComponent<GraphicRaycaster>();
            window = CreateArea(root.transform, "Window");
            hudButton = CreateArea(root.transform, "HudButton");
        }

        /// <summary>Call once per frame after UIState has been updated.</summary>
        public void Update()
        {
            Place(window, UIState.WindowVisible, UIState.WindowRect);
            Place(hudButton, UIState.HudVisible, UIState.HudRect);
        }

        private static RectTransform CreateArea(Transform parent, string name)
        {
            var area = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            area.transform.SetParent(parent, false);
            var image = area.AddComponent<Image>();
            image.color = Color.clear;
            image.raycastTarget = true;
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            area.SetActive(false);
            return rect;
        }

        private static void Place(RectTransform area, bool visible, Rect logical)
        {
            if (area.gameObject.activeSelf != visible)
            {
                area.gameObject.SetActive(visible);
            }
            if (visible)
            {
                var scale = UIState.Scale;
                area.anchoredPosition = new Vector2(logical.x, -logical.y) * scale;
                area.sizeDelta = logical.size * scale;
            }
        }
    }
}
