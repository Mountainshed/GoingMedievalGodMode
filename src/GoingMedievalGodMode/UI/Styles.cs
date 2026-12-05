using UnityEngine;

namespace GoingMedievalGodMode.UI
{
    /// <summary>Lazily-built IMGUI styles with a dark parchment-gold palette that sits well over the game HUD.</summary>
    internal static class Styles
    {
        public static readonly Color Gold = new Color(0.86f, 0.70f, 0.36f);
        public static readonly Color Text = new Color(0.93f, 0.90f, 0.84f);
        public static readonly Color Muted = new Color(0.66f, 0.63f, 0.58f);
        public static readonly Color Danger = new Color(0.85f, 0.35f, 0.30f);
        public static readonly Color Active = new Color(0.45f, 0.78f, 0.42f);

        private static bool built;

        public static GUIStyle Window, Header, Title, TabOn, TabOff, Button, DangerButton, Badge, Label, MutedLabel,
            SectionTitle, HudButton, HudButtonActive, Box, TextField, Toggle;

        public static void Ensure()
        {
            if (built && Window?.normal.background != null)
            {
                return;
            }
            built = true;

            var bg = Tex(new Color(0.11f, 0.10f, 0.09f, 0.96f));
            var header = Tex(new Color(0.18f, 0.15f, 0.11f, 1f));
            var panel = Tex(new Color(0.15f, 0.14f, 0.12f, 1f));
            var btn = Tex(new Color(0.24f, 0.21f, 0.17f, 1f));
            var btnHover = Tex(new Color(0.33f, 0.28f, 0.20f, 1f));
            var btnActive = Tex(new Color(0.45f, 0.36f, 0.20f, 1f));
            var danger = Tex(new Color(0.45f, 0.17f, 0.14f, 1f));
            var dangerHover = Tex(new Color(0.60f, 0.22f, 0.18f, 1f));
            var badge = Tex(new Color(0.22f, 0.35f, 0.20f, 1f));
            var field = Tex(new Color(0.07f, 0.07f, 0.06f, 1f));

            Window = new GUIStyle(GUI.skin.box) { padding = new RectOffset(0, 0, 0, 8), border = new RectOffset(1, 1, 1, 1) };
            Window.normal.background = bg;

            Header = new GUIStyle { padding = new RectOffset(10, 6, 4, 4) };
            Header.normal.background = header;

            Title = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            Title.normal.textColor = Gold;

            Button = MakeButton(btn, btnHover, btnActive, Text);
            DangerButton = MakeButton(danger, dangerHover, dangerHover, Text);
            TabOff = MakeButton(panel, btnHover, btnActive, Muted);
            TabOff.fontStyle = FontStyle.Bold;
            TabOn = MakeButton(btnActive, btnActive, btnActive, Color.white);
            TabOn.fontStyle = FontStyle.Bold;

            Badge = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(6, 6, 2, 2), margin = new RectOffset(2, 2, 3, 3)
            };
            Badge.normal.background = badge;
            Badge.normal.textColor = Color.white;

            Label = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
            Label.normal.textColor = Text;

            MutedLabel = new GUIStyle(Label) { fontSize = 12 };
            MutedLabel.normal.textColor = Muted;

            SectionTitle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, margin = new RectOffset(4, 4, 10, 4) };
            SectionTitle.normal.textColor = Gold;

            Box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(8, 8, 6, 8), margin = new RectOffset(6, 6, 4, 4) };
            Box.normal.background = panel;

            TextField = new GUIStyle(GUI.skin.textField) { fontSize = 13, padding = new RectOffset(6, 6, 4, 4) };
            TextField.normal.background = field;
            TextField.focused.background = field;
            TextField.hover.background = field;
            TextField.normal.textColor = Text;
            TextField.focused.textColor = Color.white;

            Toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 13 };
            Toggle.normal.textColor = Text;
            Toggle.onNormal.textColor = Active;
            Toggle.hover.textColor = Color.white;
            Toggle.onHover.textColor = Active;

            HudButton = MakeButton(header, btnHover, btnActive, Gold);
            HudButton.fontStyle = FontStyle.Bold;
            HudButton.fontSize = 13;
            HudButtonActive = MakeButton(badge, btnHover, btnActive, Color.white);
            HudButtonActive.fontStyle = FontStyle.Bold;
            HudButtonActive.fontSize = 13;
        }

        private static GUIStyle MakeButton(Texture2D normal, Texture2D hover, Texture2D active, Color text)
        {
            var s = new GUIStyle(GUI.skin.button)
            {
                fontSize = 13, padding = new RectOffset(8, 8, 4, 4), margin = new RectOffset(3, 3, 3, 3),
                border = new RectOffset(0, 0, 0, 0)
            };
            s.normal.background = normal;
            s.hover.background = hover;
            s.active.background = active;
            s.focused.background = normal;
            s.onNormal.background = active;
            s.onHover.background = active;
            s.normal.textColor = text;
            s.hover.textColor = Color.white;
            s.active.textColor = Color.white;
            s.onNormal.textColor = Color.white;
            return s;
        }

        private static Texture2D Tex(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }
    }
}
