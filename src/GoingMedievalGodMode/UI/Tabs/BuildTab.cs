using GoingMedievalGodMode.Core;
using GoingMedievalGodMode.Features.Build;
using UnityEngine;
using static GoingMedievalGodMode.Core.Lang;

namespace GoingMedievalGodMode.UI.Tabs
{
    internal sealed class BuildTab : ITab
    {
        private Phrase lastResult;

        public string Title => T("Build");

        public void Draw()
        {
            GUILayout.Label(T("Construction"), Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            CheatToggle(BuildFeatures.InstantBuildCheat, T("Instant Build"),
                T("Placed blueprints finish immediately (native dev mode). Side effect: deconstructing is also instant and gives NO material refund while this is on."));
            CheatToggle(BuildFeatures.FreeBuildCheat, T("Free Building"),
                T("Construction needs no materials; settlers skip hauling and build straight away."));
            CheatToggle(BuildFeatures.InstantDeconstructCheat, T("Instant Deconstruct"),
                T("Deconstruct orders complete immediately with the normal material refund."));
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(T("Complete All Active Blueprints"), Styles.Button, GUILayout.Width(260)))
            {
                var count = BuildFeatures.CompleteAllBlueprints();
                lastResult = count > 0
                    ? new Phrase("Completing {0} blueprint(s). Unsupported ones are retried as lower floors finish.", count)
                    : new Phrase("No player blueprints found on this map.");
            }
            GUILayout.EndHorizontal();
            if (lastResult != null)
            {
                GUILayout.Label(lastResult.Shown, Styles.MutedLabel);
            }
            GUILayout.EndVertical();

            GUILayout.Label(T("Mining & Terrain"), Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            CheatToggle(BuildFeatures.InstantMiningCheat, T("Instant Mining & Digging"),
                T("Settlers finish dig orders the moment they reach them. Stone, ore and XP are produced as normal."));
            CheatToggle(BuildFeatures.InstantTerraformCheat, T("Instant Terraform"),
                T("Dig orders remove terrain on the spot with no settler and NO yield (native dev mode). Also lifts the map-edge dig limit; use with care near borders."));
            GUILayout.EndVertical();

            GUILayout.Label(T("Plants"), Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            CheatToggle(BuildFeatures.InstantHarvestCheat, T("Instant Harvest & Chop"),
                T("Settlers finish chopping, harvesting and vegetation cutting instantly on arrival. Logs and crops drop as normal."));
            CheatToggle(BuildFeatures.InstantClearCheat, T("Instant Clear (no yield)"),
                T("Chop / cut orders remove plants immediately without a settler and WITHOUT any yield (native dev mode)."));
            GUILayout.EndVertical();

            GUILayout.Label(T("Experimental"), Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            CheatToggle(BuildFeatures.IgnoreStabilityCheat, T("Ignore Structural Stability"),
                T("Build without support and stop unsupported structures from collapsing."));
            GUILayout.Label(T("<color=#d9584d><b>Save risk:</b></color> stability is recalculated when the game changes nearby structures or reloads. Anything built unsupported may collapse later — especially after turning this off or uninstalling the mod. Save before using it."), Rich());
            GUILayout.EndVertical();
        }

        internal static void CheatToggle(ICheat cheat, string label, string help)
        {
            if (cheat == null)
            {
                return;
            }
            var active = cheat.IsActive;
            var now = GUILayout.Toggle(active, " " + label, Styles.Toggle);
            if (now != active)
            {
                cheat.SetActive(now);
            }
            GUILayout.Label(help, Styles.MutedLabel);
            GUILayout.Space(2);
        }

        private static GUIStyle rich;

        private static GUIStyle Rich() => rich ?? (rich = new GUIStyle(Styles.MutedLabel) { richText = true });
    }
}
