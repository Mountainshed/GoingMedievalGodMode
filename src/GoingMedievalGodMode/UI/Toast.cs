using UnityEngine;

namespace GoingMedievalGodMode.UI
{
    /// <summary>
    /// Short on-screen confirmation (e.g. after the interface hotkey). Drawn even while the interface is disabled,
    /// so switching it off by hotkey never leaves the player guessing.
    /// </summary>
    internal static class Toast
    {
        private const float Duration = 2.2f;
        private const float Fade = 0.4f;

        private static string message;
        private static float shownAt = -100f;
        private static GUIStyle style;

        public static void Show(string text)
        {
            message = text;
            shownAt = Time.unscaledTime;
        }

        /// <summary>Call from OnGUI with GUI.matrix already scaled.</summary>
        public static void Draw(float logicalWidth)
        {
            var age = Time.unscaledTime - shownAt;
            if (string.IsNullOrEmpty(message) || age > Duration)
            {
                return;
            }

            if (style == null || style.normal.background == null)
            {
                var bg = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                bg.SetPixel(0, 0, new Color(0.11f, 0.10f, 0.09f, 0.92f));
                bg.Apply();
                style = new GUIStyle(GUI.skin.box)
                {
                    fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true,
                    padding = new RectOffset(16, 16, 8, 8)
                };
                style.normal.background = bg;
                style.normal.textColor = Styles.Gold;
            }

            var alpha = age > Duration - Fade ? Mathf.Clamp01((Duration - age) / Fade) : 1f;
            var previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            var size = style.CalcSize(new GUIContent(message));
            GUI.Box(new Rect((logicalWidth - size.x) / 2f, 70f, size.x, size.y), message, style);
            GUI.color = previous;
        }
    }
}
