using System.Linq;
using GoingMedievalGodMode.Config;
using GoingMedievalGodMode.Core;
using GoingMedievalGodMode.Features.Build;
using GoingMedievalGodMode.Features.Spawn;
using UnityEngine;
using UnityEngine.SceneManagement;
using static GoingMedievalGodMode.Core.Lang;

namespace GoingMedievalGodMode.UI
{
    /// <summary>
    /// Lives on the mod's own hidden DontDestroyOnLoad GameObject. Owns the HUD button, the window and the hotkeys.
    /// </summary>
    internal sealed class GodModeHost : MonoBehaviour
    {
        private const float HudWidth = 112f;
        private const float HudHeight = 30f;
        private const int GuiDepth = -1000; // draw above other IMGUI overlays

        private GodModeWindow window;
        private ClickBlocker clickBlocker;
        private bool hudContext;
        private string lastContextReason = "init";

        public static GodModeHost Instance { get; private set; }

        /// <summary>Interface switched on and the player is on the colony map with the HUD up.</summary>
        private bool DrawAllowed => ModConfig.EnableGodModeUI.Value && hudContext;

        private bool HudButtonAllowed => DrawAllowed && ModConfig.ShowHudButton.Value;

        private void Awake()
        {
            Instance = this;
            window = new GodModeWindow();
            clickBlocker = Safe.Run("Host.ClickBlocker", () => new ClickBlocker(transform));
            ModConfig.EnableGodModeUI.SettingChanged += (_, __) => OnInterfaceEnabledChanged(ModConfig.EnableGodModeUI.Value);
            ModConfig.ShowHudButton.SettingChanged += (_, __) =>
                Plugin.Log.LogInfo($"[HUD] HUD button {(ModConfig.ShowHudButton.Value ? "shown" : "hidden")}");
            SceneManager.activeSceneChanged += (_, __) => Safe.Run("Host.SceneChanged", () =>
            {
                window.ResetForSceneChange();
                // Switch toggles off through their own setters first: some game managers outlive a scene change and
                // would otherwise keep a native flag (e.g. x1000 production) for the next colony.
                CheatRegistry.DisableAll();
                BuildFeatures.ResetRuntimeState();
                Features.Settlers.SettlerFeatures.ResetRuntimeState();
                Features.World.WorldFeatures.ResetRuntimeState();
                Spawner.ResetRuntimeState();
                ItemCatalog.Invalidate();
            });
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            Safe.Run("Host.Language", FollowLanguage);
            Safe.Run("Host.Update", () =>
            {
                hudContext = Game.IsHudContext(out var reason);
                var reasonText = hudContext ? "active" : reason;
                if (reasonText != lastContextReason)
                {
                    Plugin.Log.LogInfo($"[HUD] Gameplay HUD context: {reasonText}");
                    lastContextReason = reasonText;
                }

                UIState.HudVisible = HudButtonAllowed;
                UIState.WindowVisible = DrawAllowed && window.Visible;
                if (!UIState.WindowVisible)
                {
                    UIState.KeyboardCaptured = false;
                }

                HandleHotkeys();
                BuildFeatures.Tick();
                Features.Settlers.SettlerFeatures.Tick();
                Features.World.WorldFeatures.Tick();
                Spawner.Tick(DrawAllowed);
            });
            Safe.Run("Host.ClickBlocker.Update", () => clickBlocker?.Update());
        }

        /// <summary>The player can change the game's language at any time. Done here, between two drawings of the window.</summary>
        private void FollowLanguage()
        {
            var language = Game.Language;
            if (language != null && Use(language))
            {
                Hotkeys.InvalidateCache();
                ItemCatalog.Invalidate();
                window.CreateTabs();
                Plugin.Log.LogInfo($"[Language] The game is set to {language}.");
            }
        }

        private void HandleHotkeys()
        {
            if (window.IsRebindingKey || Hotkeys.IsTypingInGameTextField())
            {
                return;
            }

            // Interface on/off works everywhere (main menu included) so the player can always get the mod back.
            if (KeyPressed(ModConfig.ToggleInterfaceKey.Value))
            {
                var enable = !ModConfig.EnableGodModeUI.Value;
                ModConfig.EnableGodModeUI.Value = enable;
                Toast.Show(enable
                    ? T("God Mode Interface <color=#7fc76b>ON</color>  ({0} opens the window)", GameNames.Key(ModConfig.TogglePanelKey.Value))
                    : T("God Mode Interface <color=#d9584d>OFF</color>  ({0} to turn back on)", GameNames.Key(ModConfig.ToggleInterfaceKey.Value)));
                return;
            }

            if (DrawAllowed && KeyPressed(ModConfig.TogglePanelKey.Value))
            {
                window.Toggle();
            }
        }

        /// <summary>Hotkey press, ignored while typing in our own text fields (function keys still work).</summary>
        private static bool KeyPressed(KeyCode key)
        {
            if (key == KeyCode.None || !Input.GetKeyDown(key))
            {
                return false;
            }
            var isFunctionKey = key >= KeyCode.F1 && key <= KeyCode.F15;
            return !UIState.KeyboardCaptured || isFunctionKey;
        }

        private void OnGUI()
        {
            Safe.Run("Host.OnGUI", () =>
            {
                var scale = UIState.Scale;
                var previousMatrix = GUI.matrix;
                GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
                var logicalWidth = Screen.width / scale;
                var logicalHeight = Screen.height / scale;
                GUI.depth = GuiDepth;

                try
                {
                    Toast.Draw(logicalWidth);
                    if (DrawAllowed)
                    {
                        Styles.Ensure();
                        DrawGodModeUI(logicalWidth, logicalHeight);
                    }
                }
                finally
                {
                    GUI.matrix = previousMatrix;
                }
            });
        }

        private void DrawGodModeUI(float logicalWidth, float logicalHeight)
        {
            if (ModConfig.ShowHudButton.Value)
            {
                DrawHudButton(logicalWidth, logicalHeight);
            }

            // Clicking anywhere outside our window releases text-field focus so game hotkeys work again.
            var e = Event.current;
            if (e.rawType == EventType.MouseDown && !window.Rect.Contains(e.mousePosition))
            {
                GUIUtility.keyboardControl = 0;
            }
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape && GUIUtility.keyboardControl != 0 && window.Visible)
            {
                GUIUtility.keyboardControl = 0;
                e.Use();
            }

            window.OnGUI(logicalWidth, logicalHeight);

            UIState.WindowRect = window.Rect;
            UIState.WindowVisible = window.Visible;
            UIState.KeyboardCaptured = window.Visible && (GUIUtility.keyboardControl != 0 || window.IsRebindingKey);

            if (Spawner.PlacementActive)
            {
                DrawPlacementCursor(e.mousePosition);
            }
        }

        private static GUIStyle cursorStyle;

        private static void DrawPlacementCursor(Vector2 mouse)
        {
            if (UIState.IsPointerOverModUI)
            {
                return;
            }
            if (cursorStyle == null)
            {
                cursorStyle = new GUIStyle(Styles.Badge) { fontSize = 12, alignment = TextAnchor.MiddleLeft, richText = true };
            }
            var text = T("+ Spawn {0}   <color=#d9d2c3>click · right-click / Esc to stop</color>", Spawner.PlacementLabel.Shown);
            var size = cursorStyle.CalcSize(new GUIContent(text));
            GUI.Label(new Rect(mouse.x + 18f, mouse.y + 14f, size.x, size.y), text, cursorStyle);
        }

        private void DrawHudButton(float logicalWidth, float logicalHeight)
        {
            var x = Mathf.Clamp01(ModConfig.HudButtonX.Value) * (logicalWidth - HudWidth);
            var y = Mathf.Clamp01(ModConfig.HudButtonY.Value) * (logicalHeight - HudHeight);
            var rect = new Rect(x, y, HudWidth, HudHeight);
            UIState.HudRect = rect;

            var activeCount = CheatRegistry.Active.Count();
            var label = activeCount > 0 ? T("God Mode ({0})", activeCount) : T("God Mode");
            var style = activeCount > 0 || window.Visible ? Styles.HudButtonActive : Styles.HudButton;
            if (GUI.Button(rect, label, style))
            {
                window.Toggle();
            }
        }

        /// <summary>Called from the ESC Harmony patch. Returns true when we consumed the key.</summary>
        public bool HandleEscape()
        {
            if (Spawner.PlacementActive)
            {
                Spawner.CancelPlacement();
                return true;
            }
            if (!DrawAllowed || !window.Visible)
            {
                return false;
            }
            window.Hide();
            return true;
        }

        private void OnInterfaceEnabledChanged(bool enabled)
        {
            Safe.Run("Host.InterfaceToggle", () =>
            {
                Plugin.Log.LogInfo($"[HUD] God Mode Interface {(enabled ? "enabled" : "disabled")}");
                if (enabled)
                {
                    return;
                }
                window.Hide();
                UIState.HudVisible = false;
                UIState.WindowVisible = false;
                UIState.KeyboardCaptured = false;

                if (ModConfig.AutoDisableCheatsWhenHidden.Value)
                {
                    CheatRegistry.DisableAll();
                }
                else if (CheatRegistry.Active.Any())
                {
                    Plugin.Log.LogWarning("[HUD] Interface hidden while god-mode toggles are still active: " +
                                          string.Join(", ", CheatRegistry.Active.Select(c => c.Id)));
                }
            });
        }
    }
}
