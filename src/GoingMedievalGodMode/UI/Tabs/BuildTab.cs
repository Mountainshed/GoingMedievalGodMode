using GoingMedievalGodMode.Core;
using GoingMedievalGodMode.Features.Build;
using UnityEngine;

namespace GoingMedievalGodMode.UI.Tabs
{
    internal sealed class BuildTab : ITab
    {
        private string lastResult;

        public string Title => "Build";

        public void Draw()
        {
            GUILayout.Label("Construction", Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            CheatToggle(BuildFeatures.InstantBuildCheat, "Instant Build",
                "Placed blueprints finish immediately (native dev mode). Side effect: deconstructing is also instant and gives NO material refund while this is on.");
            CheatToggle(BuildFeatures.FreeBuildCheat, "Free Building",
                "Construction needs no materials; settlers skip hauling and build straight away.");
            CheatToggle(BuildFeatures.InstantDeconstructCheat, "Instant Deconstruct",
                "Deconstruct orders complete immediately with the normal material refund.");
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Complete All Active Blueprints", Styles.Button, GUILayout.Width(260)))
            {
                var count = BuildFeatures.CompleteAllBlueprints();
                lastResult = count > 0
                    ? $"Completing {count} blueprint(s). Unsupported ones are retried as lower floors finish."
                    : "No player blueprints found on this map.";
            }
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(lastResult))
            {
                GUILayout.Label(lastResult, Styles.MutedLabel);
            }
            GUILayout.EndVertical();

            GUILayout.Label("Mining & Terrain", Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            CheatToggle(BuildFeatures.InstantMiningCheat, "Instant Mining & Digging",
                "Settlers finish dig orders the moment they reach them. Stone, ore and XP are produced as normal.");
            CheatToggle(BuildFeatures.InstantTerraformCheat, "Instant Terraform",
                "Dig orders remove terrain on the spot with no settler and NO yield (native dev mode). Also lifts the map-edge dig limit; use with care near borders.");
            GUILayout.EndVertical();

            GUILayout.Label("Plants", Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            CheatToggle(BuildFeatures.InstantHarvestCheat, "Instant Harvest & Chop",
                "Settlers finish chopping, harvesting and vegetation cutting instantly on arrival. Logs and crops drop as normal.");
            CheatToggle(BuildFeatures.InstantClearCheat, "Instant Clear (no yield)",
                "Chop / cut orders remove plants immediately without a settler and WITHOUT any yield (native dev mode).");
            GUILayout.EndVertical();

            GUILayout.Label("Experimental", Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            CheatToggle(BuildFeatures.IgnoreStabilityCheat, "Ignore Structural Stability",
                "Build without support and stop unsupported structures from collapsing.");
            GUILayout.Label("<color=#d9584d><b>Save risk:</b></color> stability is recalculated when the game changes nearby " +
                            "structures or reloads. Anything built unsupported may collapse later — especially after turning this " +
                            "off or uninstalling the mod. Save before using it.", Rich());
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
