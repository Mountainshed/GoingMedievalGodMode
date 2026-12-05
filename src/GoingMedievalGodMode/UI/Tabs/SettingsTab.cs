using System.Linq;
using GoingMedievalGodMode.Config;
using GoingMedievalGodMode.Core;
using UnityEngine;

namespace GoingMedievalGodMode.UI.Tabs
{
    internal sealed class SettingsTab : ITab
    {
        private const string Ok = "#7fc76b";
        private const string Warn = "#d9b35c";
        private const string Bad = "#d9584d";

        private readonly GodModeWindow window;
        private bool showDiagnostics;

        private Hotkeys.Binding rebinding;
        private KeyCode pendingConfirm = KeyCode.None;
        private string rebindMessage;

        public SettingsTab(GodModeWindow window)
        {
            this.window = window;
        }

        public string Title => "Settings";

        /// <summary>True while waiting for the player to press a new hotkey (game hotkeys are suppressed meanwhile).</summary>
        public bool IsRebinding => rebinding != null;

        public void CancelRebind()
        {
            rebinding = null;
            pendingConfirm = KeyCode.None;
        }

        public void Draw()
        {
            DrawHotkeys();
            DrawInterface();
            DrawSafety();
            DrawDiagnostics();
        }

        private void DrawHotkeys()
        {
            GUILayout.Label("Hotkeys", Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            foreach (var binding in Hotkeys.All)
            {
                DrawHotkeyRow(binding);
            }
            if (!string.IsNullOrEmpty(rebindMessage))
            {
                GUILayout.Label(rebindMessage, Rich());
            }
            GUILayout.Label("Single keys only. Esc cancels a rebind. A key shared with a game action triggers both.", Styles.MutedLabel);
            GUILayout.EndVertical();
        }

        private void DrawHotkeyRow(Hotkeys.Binding binding)
        {
            var isThis = rebinding == binding;
            GUILayout.BeginHorizontal();
            GUILayout.Label(binding.Name, Styles.Label, GUILayout.Width(230));
            GUILayout.Label($"<b>{Hotkeys.Pretty(binding.Key)}</b>", Rich(), GUILayout.Width(110));
            var caption = isThis ? (pendingConfirm != KeyCode.None ? "Press again to confirm…" : "Press a key…") : "Rebind";
            if (GUILayout.Button(caption, isThis ? Styles.TabOn : Styles.Button, GUILayout.Width(190)))
            {
                if (isThis)
                {
                    CancelRebind();
                    rebindMessage = null;
                }
                else
                {
                    rebinding = binding;
                    pendingConfirm = KeyCode.None;
                    rebindMessage = $"<color={Warn}>Press the new key for \"{binding.Name}\"…</color>";
                }
            }
            GUILayout.EndHorizontal();

            var conflicts = Hotkeys.GameConflicts(binding.Key);
            if (conflicts.Count > 0)
            {
                GUILayout.Label($"<color={Warn}>   Also bound to game action: {string.Join(", ", conflicts)}</color>", Rich());
            }
        }

        private void DrawInterface()
        {
            GUILayout.Label("Interface", Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);

            var enabled = GUILayout.Toggle(ModConfig.EnableGodModeUI.Value, " God Mode Interface enabled", Styles.Toggle);
            if (enabled != ModConfig.EnableGodModeUI.Value)
            {
                ModConfig.EnableGodModeUI.Value = enabled;
            }
            GUILayout.Label($"Turning this off hides everything. Turn it back on with {Hotkeys.Pretty(ModConfig.ToggleInterfaceKey.Value)} " +
                            "or Options > Game > \"God Mode Interface\".", Styles.MutedLabel);

            ModConfig.ShowHudButton.Value = GUILayout.Toggle(ModConfig.ShowHudButton.Value, " Show \"God Mode\" HUD button", Styles.Toggle);
            if (!ModConfig.ShowHudButton.Value)
            {
                GUILayout.Label($"HUD button hidden. Open this window with {Hotkeys.Pretty(ModConfig.TogglePanelKey.Value)}.", Styles.MutedLabel);
            }

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"UI scale: {ModConfig.UIScale.Value:0.00}x", Styles.Label, GUILayout.Width(150));
            var scale = GUILayout.HorizontalSlider(ModConfig.UIScale.Value, 0.6f, 2.5f);
            if (!Mathf.Approximately(scale, ModConfig.UIScale.Value))
            {
                ModConfig.UIScale.Value = Mathf.Round(scale * 20f) / 20f;
            }
            if (GUILayout.Button("1x", Styles.Button, GUILayout.Width(40)))
            {
                ModConfig.UIScale.Value = 1f;
            }
            GUILayout.EndHorizontal();

            GUI.enabled = ModConfig.ShowHudButton.Value;
            GUILayout.BeginHorizontal();
            GUILayout.Label($"HUD button X: {ModConfig.HudButtonX.Value:0.00}", Styles.Label, GUILayout.Width(150));
            ModConfig.HudButtonX.Value = Round2(GUILayout.HorizontalSlider(ModConfig.HudButtonX.Value, 0f, 1f));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label($"HUD button Y: {ModConfig.HudButtonY.Value:0.00}", Styles.Label, GUILayout.Width(150));
            ModConfig.HudButtonY.Value = Round2(GUILayout.HorizontalSlider(ModConfig.HudButtonY.Value, 0f, 1f));
            GUILayout.EndHorizontal();
            GUI.enabled = true;

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Reset window position & size", Styles.Button))
            {
                window.ResetPosition();
            }
            if (GUILayout.Button("Reset HUD button position", Styles.Button))
            {
                ModConfig.HudButtonX.Value = (float)ModConfig.HudButtonX.DefaultValue;
                ModConfig.HudButtonY.Value = (float)ModConfig.HudButtonY.DefaultValue;
            }
            GUILayout.EndHorizontal();

            ModConfig.RememberLastTab.Value = GUILayout.Toggle(ModConfig.RememberLastTab.Value, " Remember last opened tab", Styles.Toggle);
            GUILayout.EndVertical();
        }

        private static void DrawSafety()
        {
            GUILayout.Label("Safety", Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            ModConfig.AutoDisableCheatsWhenHidden.Value = GUILayout.Toggle(ModConfig.AutoDisableCheatsWhenHidden.Value,
                " Auto-disable all cheats when the God Mode Interface is switched off", Styles.Toggle);
            GUILayout.Label("All settings are stored in BepInEx\\config — never in your save.", Styles.MutedLabel);
            GUILayout.EndVertical();
        }

        private void DrawDiagnostics()
        {
            showDiagnostics = GUILayout.Toggle(showDiagnostics, " Show patch diagnostics", Styles.Toggle);
            if (!showDiagnostics)
            {
                return;
            }
            GUILayout.BeginVertical(Styles.Box);
            foreach (var entry in SafeHarmony.Status.OrderBy(e => e.Key))
            {
                var color = entry.Value == SafeHarmony.PatchState.Applied ? Ok
                    : entry.Value == SafeHarmony.PatchState.Skipped ? Warn : Bad;
                GUILayout.Label($"<color={color}>{entry.Value}</color>  {entry.Key}", Rich());
            }
            GUILayout.EndVertical();
        }

        /// <summary>Consumes KeyDown events while rebinding. Returns true if the event was handled.</summary>
        public bool HandleRebindEvent(Event e)
        {
            if (rebinding == null || e.type != EventType.KeyDown || e.keyCode == KeyCode.None)
            {
                return false;
            }
            e.Use();
            var key = e.keyCode;
            var target = rebinding;

            if (key == KeyCode.Escape)
            {
                CancelRebind();
                rebindMessage = $"<color={Warn}>Rebind cancelled.</color>";
                return true;
            }

            var reason = Hotkeys.Reject(target, key);
            if (reason != null)
            {
                pendingConfirm = KeyCode.None;
                rebindMessage = $"<color={Bad}>{reason} Press a different key, or Esc to cancel.</color>";
                return true;
            }

            if (key == target.Key)
            {
                CancelRebind();
                rebindMessage = $"<color={Ok}>\"{target.Name}\" stays on {Hotkeys.Pretty(key)}.</color>";
                return true;
            }

            var conflicts = Hotkeys.GameConflicts(key);
            if (conflicts.Count > 0 && pendingConfirm != key)
            {
                pendingConfirm = key;
                rebindMessage = $"<color={Warn}>{Hotkeys.Pretty(key)} is also bound to: {string.Join(", ", conflicts)}. " +
                                $"Press {Hotkeys.Pretty(key)} again to use it anyway, or press another key.</color>";
                return true;
            }

            target.Entry.Value = key;
            Hotkeys.InvalidateCache();
            CancelRebind();
            rebindMessage = $"<color={Ok}>\"{target.Name}\" is now {Hotkeys.Pretty(key)}.</color>";
            Plugin.Log.LogInfo($"[Settings] Hotkey '{target.Name}' rebound to {key}" +
                               (conflicts.Count > 0 ? $" (shared with game: {string.Join(", ", conflicts)})" : ""));
            return true;
        }

        private static float Round2(float v) => Mathf.Round(v * 100f) / 100f;

        private static GUIStyle rich;

        private static GUIStyle Rich() => rich ?? (rich = new GUIStyle(Styles.Label) { richText = true });
    }
}
