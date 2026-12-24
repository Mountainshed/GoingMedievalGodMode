using System.Collections.Generic;
using System.Linq;
using GoingMedievalGodMode.Config;
using GoingMedievalGodMode.Core;
using GoingMedievalGodMode.UI.Tabs;
using UnityEngine;
using static GoingMedievalGodMode.Core.Lang;

namespace GoingMedievalGodMode.UI
{
    /// <summary>Draggable, collapsible, tabbed IMGUI window. Drawn inside a GUI.matrix scaled by UIState.Scale.</summary>
    internal sealed class GodModeWindow
    {
        private const int WindowId = 0x6D0D;
        private const float HeaderHeight = 30f;
        private const float MinWidth = 640f;
        private const float MinHeight = 420f;
        private const float GripSize = 18f;

        /// <summary>Approximate height available to the active tab (window minus header, status bar and tab strip).</summary>
        public static float ContentHeight { get; private set; } = 500f;

        private List<ITab> tabs;
        private SettingsTab settingsTab;
        private Rect rect;
        private Vector2 scroll;
        private int currentTab;
        private bool collapsed;
        private bool positionDirty;
        private bool sizeDirty;
        private GUIStyle gripStyle;

        public GodModeWindow()
        {
            CreateTabs();
            currentTab = ModConfig.RememberLastTab.Value ? Mathf.Clamp(ModConfig.LastTab.Value, 0, tabs.Count - 1) : 0;
            rect = new Rect(ModConfig.WindowX.Value, ModConfig.WindowY.Value, ModConfig.WindowWidth.Value, ModConfig.WindowHeight.Value);
        }

        /// <summary>
        /// Hides the window and starts with fresh tabs. Tabs cache live game objects (research nodes, settlers), which
        /// belong to one loaded colony and must never be reused for the next one.
        /// </summary>
        public void ResetForSceneChange()
        {
            Hide();
            CreateTabs();
        }

        /// <summary>Fresh tabs also show their names and lists in the current language.</summary>
        public void CreateTabs()
        {
            settingsTab?.CancelRebind();
            settingsTab = new SettingsTab(this);
            tabs = new List<ITab>
            {
                new BuildTab(),
                new SpawnTab(),
                new SettlersTab(),
                new ResearchTab(),
                new WorldTab(),
                settingsTab,
            };
        }

        public bool Visible { get; private set; }

        public Rect Rect => collapsed ? new Rect(rect.x, rect.y, rect.width, HeaderHeight) : rect;

        public bool IsRebindingKey => settingsTab.IsRebinding;

        public void Show()
        {
            Visible = true;
            if (!ModConfig.RememberLastTab.Value)
            {
                currentTab = 0;
            }
        }

        public void Hide()
        {
            Visible = false;
            settingsTab.CancelRebind();
            GUIUtility.keyboardControl = 0;
            SavePositionIfDirty();
        }

        public void Toggle()
        {
            if (Visible)
            {
                Hide();
            }
            else
            {
                Show();
            }
        }

        public void ResetPosition()
        {
            rect.x = -1f;
            rect.y = -1f;
            rect.width = (float)ModConfig.WindowWidth.DefaultValue;
            rect.height = (float)ModConfig.WindowHeight.DefaultValue;
            positionDirty = true;
            sizeDirty = true;
            SavePositionIfDirty();
        }

        /// <summary>Called from OnGUI with GUI.matrix already scaled.</summary>
        public void OnGUI(float logicalWidth, float logicalHeight)
        {
            if (!Visible)
            {
                return;
            }

            if (settingsTab.HandleRebindEvent(Event.current))
            {
                return;
            }

            rect.width = Mathf.Clamp(rect.width, MinWidth, Mathf.Max(MinWidth, logicalWidth - 20f));
            rect.height = Mathf.Clamp(rect.height, MinHeight, Mathf.Max(MinHeight, logicalHeight - 20f));
            if (rect.x < 0f || rect.y < 0f)
            {
                rect.x = (logicalWidth - rect.width) / 2f;
                rect.y = (logicalHeight - rect.height) / 2f;
            }

            var drawn = GUI.Window(WindowId, Rect, DrawWindow, GUIContent.none, Styles.Window);
            if (drawn.x != rect.x || drawn.y != rect.y)
            {
                rect.x = drawn.x;
                rect.y = drawn.y;
                positionDirty = true;
            }

            // Keep the header reachable on any resolution / scale change.
            rect.x = Mathf.Clamp(rect.x, 0f, Mathf.Max(0f, logicalWidth - rect.width));
            rect.y = Mathf.Clamp(rect.y, 0f, Mathf.Max(0f, logicalHeight - HeaderHeight));

            if (Event.current.rawType == EventType.MouseUp)
            {
                SavePositionIfDirty();
            }
        }

        private void DrawWindow(int id)
        {
            // Resize input is handled before the content so the corner grip always wins the click.
            if (!collapsed)
            {
                HandleResizeGrip();
            }
            ContentHeight = Mathf.Max(200f, rect.height - 125f);

            Safe.Run("Window.Draw", () =>
            {
                DrawHeader();
                if (!collapsed)
                {
                    DrawStatusBar();
                    DrawTabs();
                    scroll = GUILayout.BeginScrollView(scroll, false, false);
                    tabs[currentTab].Draw();
                    GUILayout.EndScrollView();
                }
            });

            if (!collapsed)
            {
                if (gripStyle == null)
                {
                    gripStyle = new GUIStyle(Styles.MutedLabel) { alignment = TextAnchor.LowerRight, fontSize = 14, fontStyle = FontStyle.Bold };
                }
                GUI.Label(new Rect(rect.width - GripSize - 2f, rect.height - GripSize - 2f, GripSize, GripSize), "//", gripStyle);
            }

            GUI.DragWindow(new Rect(0, 0, rect.width - 70f, HeaderHeight));
        }

        private void HandleResizeGrip()
        {
            var grip = new Rect(rect.width - GripSize - 2f, rect.height - GripSize - 2f, GripSize + 2f, GripSize + 2f);
            var e = Event.current;
            var controlId = GUIUtility.GetControlID(FocusType.Passive);
            switch (e.GetTypeForControl(controlId))
            {
                case EventType.MouseDown:
                    if (e.button == 0 && grip.Contains(e.mousePosition))
                    {
                        GUIUtility.hotControl = controlId;
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == controlId)
                    {
                        rect.width = Mathf.Max(MinWidth, rect.width + e.delta.x);
                        rect.height = Mathf.Max(MinHeight, rect.height + e.delta.y);
                        sizeDirty = true;
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == controlId)
                    {
                        GUIUtility.hotControl = 0;
                        SavePositionIfDirty();
                        e.Use();
                    }
                    break;
            }
        }

        private void DrawHeader()
        {
            GUILayout.BeginHorizontal(Styles.Header, GUILayout.Height(HeaderHeight));
            GUILayout.Label(T("GOD MODE"), Styles.Title, GUILayout.ExpandWidth(true));
            if (GUILayout.Button(collapsed ? "+" : "-", Styles.Button, GUILayout.Width(28)))
            {
                collapsed = !collapsed;
            }
            if (GUILayout.Button("X", Styles.DangerButton, GUILayout.Width(28)))
            {
                Hide();
            }
            GUILayout.EndHorizontal();
        }

        private void DrawStatusBar()
        {
            var active = CheatRegistry.Active.ToList();
            GUILayout.BeginHorizontal(Styles.Box);
            if (Features.Spawn.Spawner.PlacementActive)
            {
                GUILayout.Label(T("Placing: {0}", Features.Spawn.Spawner.PlacementLabel.Shown), Styles.Badge, GUILayout.ExpandWidth(false));
            }
            if (active.Count == 0)
            {
                GUILayout.Label(T("No god-mode toggles active"), Styles.MutedLabel, GUILayout.ExpandWidth(true));
            }
            else
            {
                foreach (var cheat in active)
                {
                    GUILayout.Label(T(cheat.Badge), Styles.Badge, GUILayout.ExpandWidth(false));
                }
                GUILayout.FlexibleSpace();
            }

            GUI.enabled = active.Count > 0;
            if (GUILayout.Button(T("Disable All Active Toggles"), Styles.DangerButton, GUILayout.Width(200)))
            {
                CheatRegistry.DisableAll();
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private void DrawTabs()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Space(4);
            for (var i = 0; i < tabs.Count; i++)
            {
                if (GUILayout.Button(tabs[i].Title, i == currentTab ? Styles.TabOn : Styles.TabOff, GUILayout.Height(28)))
                {
                    if (currentTab != i)
                    {
                        currentTab = i;
                        scroll = Vector2.zero;
                        GUIUtility.keyboardControl = 0;
                        ModConfig.LastTab.Value = i;
                    }
                }
            }
            GUILayout.Space(4);
            GUILayout.EndHorizontal();
        }

        private void SavePositionIfDirty()
        {
            if (positionDirty)
            {
                positionDirty = false;
                ModConfig.WindowX.Value = Mathf.Round(rect.x);
                ModConfig.WindowY.Value = Mathf.Round(rect.y);
            }
            if (sizeDirty)
            {
                sizeDirty = false;
                ModConfig.WindowWidth.Value = Mathf.Round(rect.width);
                ModConfig.WindowHeight.Value = Mathf.Round(rect.height);
            }
        }
    }
}
