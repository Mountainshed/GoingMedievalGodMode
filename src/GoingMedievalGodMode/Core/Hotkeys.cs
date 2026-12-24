using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using BepInEx.Configuration;
using GoingMedievalGodMode.Config;
using HarmonyLib;
using NSMedieval;
using NSMedieval.Enums;
using NSMedieval.Manager;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static GoingMedievalGodMode.Core.Lang;

namespace GoingMedievalGodMode.Core
{
    /// <summary>
    /// The mod's single-key hotkeys plus conflict detection against each other and the player's live game keybindings.
    /// </summary>
    internal static class Hotkeys
    {
        internal sealed class Binding
        {
            public Binding(string name, ConfigEntry<KeyCode> entry)
            {
                Name = name;
                Entry = entry;
            }

            public string Name { get; }
            public ConfigEntry<KeyCode> Entry { get; }
            public KeyCode Key => Entry.Value;
        }

        private const string HiddenGroup = "Hidden";
        private const float CacheSeconds = 2f;

        private static readonly Dictionary<KeyCode, (float time, List<Phrase> conflicts)> ConflictCache =
            new Dictionary<KeyCode, (float, List<Phrase>)>();

        private static List<Binding> all;

        public static IReadOnlyList<Binding> All => all;

        public static void Init()
        {
            var panel = new Binding(N("Open / close window"), ModConfig.TogglePanelKey);
            var toggleInterface = new Binding(N("God Mode Interface on / off"), ModConfig.ToggleInterfaceKey);
            all = new List<Binding> { panel, toggleInterface };

            // A hand-edited config could put both actions on one key; keep the interface toggle usable.
            if (panel.Key == toggleInterface.Key && panel.Key != KeyCode.None)
            {
                var fallback = panel.Key == KeyCode.F9 ? KeyCode.F11 : KeyCode.F9;
                Plugin.Log.LogWarning($"[Hotkeys] TogglePanelKey and ToggleInterfaceKey are both {panel.Key}; " +
                                      $"resetting ToggleInterfaceKey to {fallback}.");
                ModConfig.ToggleInterfaceKey.Value = fallback;
            }
        }

        /// <summary>Hard validation: returns a reason the key cannot be used for <paramref name="target"/>, or null.</summary>
        public static string Reject(Binding target, KeyCode key)
        {
            if (key == KeyCode.None)
            {
                return T("No key detected.");
            }
            if (key == KeyCode.Escape)
            {
                return T("Escape is reserved (it closes windows and cancels actions).");
            }
            if (key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6)
            {
                return T("Mouse buttons cannot be used as hotkeys.");
            }
            var clash = all.FirstOrDefault(b => b != target && b.Key == key);
            if (clash != null)
            {
                return T("{0} is already used by God Mode \"{1}\".", GameNames.Key(key), T(clash.Name));
            }
            return null;
        }

        /// <summary>
        /// Game actions currently bound to <paramref name="key"/>. Bindings in the game's "Hidden" group only count
        /// when the game actually listens to them (e.g. F8 = Quicksave is bound but unused; F10 = Report is live).
        /// </summary>
        public static List<Phrase> GameConflicts(KeyCode key)
        {
            if (key == KeyCode.None)
            {
                return new List<Phrase>();
            }
            if (ConflictCache.TryGetValue(key, out var cached) && Time.unscaledTime - cached.time < CacheSeconds)
            {
                return cached.conflicts;
            }

            var result = Safe.Run("Hotkeys.GameConflicts", () => ComputeGameConflicts(key), new List<Phrase>());
            ConflictCache[key] = (Time.unscaledTime, result);
            return result;
        }

        public static void InvalidateCache() => ConflictCache.Clear();

        private static List<Phrase> ComputeGameConflicts(KeyCode key)
        {
            var result = new List<Phrase>();
            if (!Game.TryGet<GlobalSaveController>(out var save) || save.GlobalSettings?.Keybindings == null)
            {
                return result;
            }

            var listened = ListenedEvents();
            foreach (var kb in save.GlobalSettings.Keybindings)
            {
                if (kb == null || (kb.PrimaryKey != key && kb.AlternativeKey != key))
                {
                    continue;
                }
                var hidden = kb.Group == HiddenGroup;
                if (hidden && listened != null && !listened.Contains(kb.KeyInputEvent))
                {
                    continue; // bound in data, but nothing in the game reacts to it
                }
                var english = Pretty(kb.KeyInputEvent.ToString());
                var shown = GameNames.KeyAction(kb.KeyInputEvent, english);
                if (hidden && listened == null)
                {
                    english += " (hidden binding, unverified outside gameplay)";
                    shown += " " + T("(hidden binding, unverified outside gameplay)");
                }
                else if (!hidden && !string.IsNullOrEmpty(kb.Group))
                {
                    english += $" ({kb.Group})";
                    shown += $" ({GameNames.KeyGroup(kb.Group)})";
                }
                result.Add(Phrase.Name(english, shown));
            }
            return result;
        }

        /// <summary>Events with registered callbacks in KeybindingManager, or null when it is not available.</summary>
        private static HashSet<KeyInputEvent> ListenedEvents()
        {
            if (!Game.TryGet<KeybindingManager>(out var manager))
            {
                return null;
            }
            var set = new HashSet<KeyInputEvent>();
            var traverse = Traverse.Create(manager);
            foreach (var field in new[] { "events", "upEvents", "intervalEvents" })
            {
                if (traverse.Field(field).GetValue() is System.Collections.IDictionary dict)
                {
                    foreach (var k in dict.Keys)
                    {
                        if (k is Keybinding binding)
                        {
                            set.Add(binding.KeyInputEvent);
                        }
                    }
                }
            }
            return set;
        }

        /// <summary>True while a game (uGUI) text input has focus, e.g. renaming a settler or a stockpile.</summary>
        public static bool IsTypingInGameTextField()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null)
            {
                return false;
            }
            var tmp = selected.GetComponent<TMP_InputField>();
            if (tmp != null && tmp.isFocused)
            {
                return true;
            }
            var legacy = selected.GetComponent<InputField>();
            return legacy != null && legacy.isFocused;
        }

        public static string Pretty(KeyCode key) => key == KeyCode.None ? "None" : Pretty(key.ToString());

        private static string Pretty(string identifier) => Regex.Replace(identifier, "(?<=[a-z])(?=[A-Z0-9])", " ");
    }
}
