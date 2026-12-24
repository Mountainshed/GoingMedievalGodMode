using System.Collections.Generic;
using GoingMedievalGodMode.Features.Spawn;
using NSMedieval.Controllers;
using NSMedieval.Enums;
using NSMedieval.State;
using NSMedieval.StatsSystem;
using NSMedieval.UI.Utils;
using UnityEngine;
using static GoingMedievalGodMode.Core.Lang;

namespace GoingMedievalGodMode.Core
{
    /// <summary>
    /// Names of game things that the English window builds from their IDs. In a translated language the game's own word is
    /// used instead, so the window says the same as the rest of the game.
    /// </summary>
    internal static class GameNames
    {
        /// <summary>Key bindings the game does not list in its options, so it has no word for them.</summary>
        private static readonly string[] HiddenActions =
        {
            N("Report"), N("Select Next Worker"), N("Multiselect"), N("Dev Tools"), N("Game Speed Dev"), N("Quicksave"),
            N("Escape"), N("Left Shift"), N("Left Control"), N("Left Alt"),
        };

        private static readonly Dictionary<string, string> Cache = new Dictionary<string, string>();

        static GameNames()
        {
            Changed += Cache.Clear;
        }

        public static string Skill(SkillType skill) => FromGame("skill_name_" + skill, ItemCatalog.Prettify(skill.ToString()));

        public static string Quality(ProductQuality quality) => FromGame("quality_" + quality, quality.ToString());

        public static string Season(string id) => string.IsNullOrEmpty(id) ? "?" : FromGame("general_" + id, ItemCatalog.Prettify(id));

        public static string Weather(string id) => FromGame("weather_" + id, ItemCatalog.Prettify(id));

        public static string Key(KeyCode key) => FromGame("keycode_" + key, Hotkeys.Pretty(key));

        public static string KeyAction(KeyInputEvent action, string english) => FromGame("ctrl_" + action, english);

        public static string KeyGroup(string group) => FromGame("keybinding_group_" + group, group);

        public static string Material(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return T("Default");
            }
            var english = ItemCatalog.Prettify(id);
            if (!IsTranslated)
            {
                return english;
            }
            if (!Cache.TryGetValue("material " + id, out var name))
            {
                name = Safe.Run("GameNames.Material", () => ResourceUtils.GetLocalizedMaterialName(id), null);
                Cache["material " + id] = name = string.IsNullOrWhiteSpace(name) ? english : name.Trim();
            }
            return name;
        }

        private static string FromGame(string key, string english)
        {
            if (!IsTranslated)
            {
                return english;
            }
            if (!Cache.TryGetValue(key, out var name))
            {
                if (!Game.TryGet<LocalizationController>(out var loc))
                {
                    return T(english);
                }
                name = Safe.Run("GameNames.FromGame", () => loc.GetText(key), null);
                Cache[key] = name = string.IsNullOrWhiteSpace(name) || name == key ? T(english) : name.Trim();
            }
            return name;
        }
    }
}
