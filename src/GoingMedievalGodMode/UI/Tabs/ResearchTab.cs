using System.Collections.Generic;
using System.Linq;
using GoingMedievalGodMode.Features.Research;
using NSMedieval.Research;
using UnityEngine;

namespace GoingMedievalGodMode.UI.Tabs
{
    internal sealed class ResearchTab : ITab
    {
        private List<ResearchEntry> entries;
        private string search = string.Empty;
        private bool hideActivated = true;
        private Vector2 scroll;
        private string result;

        public string Title => "Research";

        public void Draw()
        {
            entries = entries != null && entries.Count > 0 && entries.All(e => e.Node != null) ? entries : ResearchFeatures.Entries();

            GUILayout.Label("Whole tree", Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            GUILayout.BeginHorizontal();
            var all = ResearchFeatures.DebugAllUnlocked;
            GUI.enabled = !all;
            if (GUILayout.Button("Unlock All Research", Styles.TabOn, GUILayout.Height(30)))
            {
                result = ResearchFeatures.UnlockAll() ? "Every research node is now active." : "Research is not available right now.";
            }
            GUI.enabled = all;
            if (GUILayout.Button("Revert Unlock-All", Styles.DangerButton, GUILayout.Height(30), GUILayout.Width(180)))
            {
                result = ResearchFeatures.RevertUnlockAll() ? "Reverted nodes that were unlocked by Unlock All." : "Nothing to revert.";
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.Label("Unlock All uses the game's own dev unlock and can be reverted this session. Single unlocks below " +
                            "are permanent, exactly like finishing the research normally.", Styles.MutedLabel);
            if (!string.IsNullOrEmpty(result))
            {
                GUILayout.Label(result, Styles.MutedLabel);
            }
            GUILayout.EndVertical();

            var activated = entries.Count(e => e.Node.IsActivated);
            GUILayout.Label($"Individual research ({activated} / {entries.Count} active)", Styles.SectionTitle);
            GUILayout.BeginHorizontal();
            search = GUILayout.TextField(search ?? string.Empty, 48, Styles.TextField, GUILayout.ExpandWidth(true));
            hideActivated = GUILayout.Toggle(hideActivated, " Hide active", Styles.Toggle, GUILayout.Width(110));
            if (GUILayout.Button("Refresh", Styles.Button, GUILayout.Width(70)))
            {
                entries = ResearchFeatures.Entries();
            }
            GUILayout.EndHorizontal();

            var term = (search ?? string.Empty).Trim().ToLowerInvariant();
            var shown = entries.Where(e => (!hideActivated || !e.Node.IsActivated) && (term.Length == 0 || e.Search.Contains(term))).ToList();

            scroll = GUILayout.BeginScrollView(scroll, Styles.Box, GUILayout.Height(Mathf.Max(180f, GodModeWindow.ContentHeight - 230f)));
            if (entries.Count == 0)
            {
                GUILayout.Label("Research data is not available yet — open the research screen once, then press Refresh.", Styles.MutedLabel);
            }
            else if (shown.Count == 0)
            {
                GUILayout.Label(term.Length > 0 ? "Nothing matches." : "Everything is already researched.", Styles.MutedLabel);
            }
            foreach (var entry in shown)
            {
                GUILayout.BeginHorizontal();
                var state = entry.Node.ResearchState;
                var color = state == ResearchState.Activated ? "#7fc76b" : state == ResearchState.Unlocked ? "#d9b35c" : "#a8a094";
                GUILayout.Label($"<color={color}>•</color> {entry.Name}", Rich(), GUILayout.ExpandWidth(true));
                GUILayout.Label(state == ResearchState.Unlocked ? "Available" : state.ToString(), Styles.MutedLabel, GUILayout.Width(80));
                GUI.enabled = state != ResearchState.Activated;
                if (GUILayout.Button("Unlock", Styles.Button, GUILayout.Width(70)))
                {
                    result = ResearchFeatures.Unlock(entry.Node) ? $"Unlocked {entry.Name}." : $"Could not unlock {entry.Name} (see log).";
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
        }

        private static GUIStyle rich;

        private static GUIStyle Rich() => rich ?? (rich = new GUIStyle(Styles.Label) { richText = true, wordWrap = false });
    }
}
