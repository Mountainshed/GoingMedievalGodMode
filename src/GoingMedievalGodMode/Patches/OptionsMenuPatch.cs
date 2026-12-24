using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using GoingMedievalGodMode.Config;
using GoingMedievalGodMode.Core;
using HarmonyLib;
using NSMedieval.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GoingMedievalGodMode.Core.Lang;

namespace GoingMedievalGodMode.Patches
{
    /// <summary>
    /// Adds native-looking toggles to Options > Game by cloning the existing "Show worker names" row.
    /// The clones are runtime-only UI objects (never serialized) bound to BepInEx config entries in both
    /// directions. The game's own GlobalSettings are never touched.
    /// </summary>
    [HarmonyPatch(typeof(GameOptionsView), nameof(GameOptionsView.Show))]
    internal static class OptionsMenuPatch
    {
        private static void Postfix(GameOptionsView __instance)
        {
            Safe.Run("OptionsMenu", () => OptionsToggleInjector.EnsureRows(__instance));
        }
    }

    internal static class OptionsToggleInjector
    {
        private const string TemplateField = "workerNamesToggle";

        private sealed class RowSpec
        {
            public RowSpec(string objectName, string label, ConfigEntry<bool> entry, ConfigEntry<bool> dependsOn = null)
            {
                ObjectName = objectName;
                Label = label;
                Entry = entry;
                DependsOn = dependsOn;
            }

            public string ObjectName { get; }
            public string Label { get; }
            public ConfigEntry<bool> Entry { get; }

            /// <summary>Row is greyed out (not interactable) while this entry is false.</summary>
            public ConfigEntry<bool> DependsOn { get; }

            public Toggle Toggle { get; set; }
            public TMP_Text Text { get; set; }
        }

        private static List<RowSpec> rows;
        private static bool warnedMissingTemplate;

        private static List<RowSpec> Rows => rows ?? (rows = BuildSpecs());

        private static List<RowSpec> BuildSpecs()
        {
            var specs = new List<RowSpec>
            {
                new RowSpec("GodModeInterfaceRow", N("God Mode Interface"), ModConfig.EnableGodModeUI),
                new RowSpec("GodModeHudButtonRow", N("God Mode HUD Button"), ModConfig.ShowHudButton, ModConfig.EnableGodModeUI),
            };

            // Config -> UI sync, whatever changed the value (Settings tab, hotkey, config file).
            ModConfig.EnableGodModeUI.SettingChanged += (_, __) => SyncAll();
            ModConfig.ShowHudButton.SettingChanged += (_, __) => SyncAll();
            Lang.Changed += ShowTexts;
            return specs;
        }

        public static void EnsureRows(GameOptionsView view)
        {
            Transform insertAfter = null;
            foreach (var spec in Rows)
            {
                if (spec.Toggle == null)
                {
                    spec.Toggle = CreateRow(view, spec, insertAfter);
                    if (spec.Toggle == null)
                    {
                        return;
                    }
                }
                insertAfter = RowOf(spec.Toggle);
            }
            SyncAll();
        }

        private static void ShowTexts()
        {
            Safe.Run("OptionsMenu.Texts", () =>
            {
                foreach (var spec in Rows.Where(r => r.Text != null))
                {
                    spec.Text.text = T(spec.Label);
                }
            });
        }

        private static void SyncAll()
        {
            Safe.Run("OptionsMenu.Sync", () =>
            {
                foreach (var spec in Rows)
                {
                    if (spec.Toggle == null)
                    {
                        continue;
                    }
                    spec.Toggle.SetIsOnWithoutNotify(spec.Entry.Value);
                    spec.Toggle.interactable = spec.DependsOn == null || spec.DependsOn.Value;
                }
            });
        }

        private static Toggle CreateRow(GameOptionsView view, RowSpec spec, Transform insertAfter)
        {
            var template = Traverse.Create(view).Field<Toggle>(TemplateField).Value;
            if (template == null)
            {
                if (!warnedMissingTemplate)
                {
                    warnedMissingTemplate = true;
                    Plugin.Log.LogWarning($"[OptionsMenu] Template field '{TemplateField}' not found on GameOptionsView; " +
                                          "Options toggles are unavailable (use the Settings tab or config file instead).");
                }
                return null;
            }

            var templateRow = RowOf(template);
            var container = templateRow.parent;
            var anchor = insertAfter != null ? insertAfter : templateRow;

            var existing = container != null ? container.Find(spec.ObjectName) : null;
            var clone = existing != null ? existing.gameObject : Object.Instantiate(templateRow.gameObject, container, false);
            clone.name = spec.ObjectName;
            clone.transform.SetSiblingIndex(anchor.GetSiblingIndex() + 1);

            // Remove localization / tooltip behaviours inherited from the template so they cannot overwrite our label.
            foreach (var component in clone.GetComponentsInChildren<Component>(true))
            {
                if (component == null)
                {
                    continue;
                }
                var typeName = component.GetType().Name;
                if (typeName.Contains("Locali") || typeName.Contains("Tooltip"))
                {
                    Object.DestroyImmediate(component);
                }
            }

            var labels = clone.GetComponentsInChildren<TMP_Text>(true);
            if (labels.Length > 0)
            {
                spec.Text = labels[0];
                spec.Text.text = T(spec.Label);
            }
            else
            {
                Plugin.Log.LogWarning($"[OptionsMenu] No TMP label found in cloned row '{spec.ObjectName}'; it will be unlabeled.");
            }

            var toggle = clone.GetComponentInChildren<Toggle>(true);
            if (toggle == null)
            {
                Object.Destroy(clone);
                Plugin.Log.LogWarning($"[OptionsMenu] Cloned row '{spec.ObjectName}' has no Toggle component; aborting injection.");
                return null;
            }

            // Fresh event: drops any persistent listeners copied from the template (runtime listeners are not cloned).
            toggle.onValueChanged = new Toggle.ToggleEvent();
            var entry = spec.Entry;
            toggle.onValueChanged.AddListener(value =>
            {
                if (entry.Value == value)
                {
                    return;
                }
                entry.Value = value;
                Plugin.Log.LogInfo($"[OptionsMenu] '{spec.Label}' set to {value} from Options menu");
            });
            clone.SetActive(true);

            Plugin.Log.LogInfo($"[OptionsMenu] Injected '{spec.Label}' toggle into Options > Game");
            return toggle;
        }

        /// <summary>
        /// Each native toggle sits in its own row (GameOptionsView hides devToolsToggle via its parent).
        /// Falls back to the toggle itself if a layout change ever makes the parent the whole list.
        /// </summary>
        private static Transform RowOf(Toggle toggle)
        {
            var parent = toggle.transform.parent;
            return parent != null && parent.GetComponentsInChildren<Toggle>(true).Length == 1 ? parent : toggle.transform;
        }
    }
}
