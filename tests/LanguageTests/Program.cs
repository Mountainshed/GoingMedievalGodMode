using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using GoingMedievalGodMode.Core;
using GoingMedievalGodMode.Core.Languages;

internal static class Program
{
    private const string Literal = @"""((?:[^""\\\r\n]|\\.)*)""";

    /// <summary>Files whose text players never see in the game: settings file comments, the log, and Harmony status.</summary>
    private static readonly HashSet<string> NotShown = new HashSet<string>
    {
        "ModConfig.cs", "Plugin.cs", "Safe.cs", "SafeHarmony.cs", "SessionLog.cs",
    };

    /// <summary>
    /// Words in the code that are not text for players: names of game fields, objects, settings and IDs. A new text that is
    /// neither translated nor listed here fails the test.
    /// </summary>
    private static readonly HashSet<string> Internal = new HashSet<string>
    {
        // Core
        "Chinese", "MainScene", "Hidden", "events", "upEvents", "intervalEvents", "ON", "off", "None",
        "not in gameplay scene", "game not started", "player hid UI", "in-game menu open", "world map visible", "photo mode",
        " (hidden binding, unverified outside gameplay)", "Duplicate cheat id '{cheat.Id}'",
        "material ", "skill_name_", "quality_", "general_", "weather_", "keycode_", "ctrl_", "keybinding_group_",
        // Game objects, fields and methods
        "OnResearchActivated", "OnResearchDeactivated", "instancesById", "speeds", "harvestPhase", "cutPhase", "totalTime",
        "OnTickEvent", "OnHealthDepleted", "OnBloodDepleted", "ObjectPlacedOnMap", "ShouldProcessEvent", "OnEscapeKey",
        "workerNamesToggle", "GodModeInterfaceRow", "GodModeHudButtonRow", "Locali", "Tooltip",
        "GodMode_ClickBlocker", "Window", "HudButton", "init", "active",
        "InfoEvent", "GameOverEvent", "GameOverSecondMapEvent", "EndGameEvent", "AmbushEvent", "AttackCampEvent", "ShowTradeDealLocationEvent",
        "game_event_", "game_", "_event", "_raid", " Visit", "ShakedownEvent", "Raid", "Trader", "Visitor", "Worker", "Beggar", "Envoy",
        "Mercenar", "Refuge", "Runaway", "Faction", "Intelectual", "Intellectual",
        "enemy_carcass", "human_carcass", "Carcass", "Trophy", "Melee", "Weapon", "Ammo", "Armor", "Warfare", "Apparel", "Books",
        "Skillbooks", "Grandbook", "Food", "Meal", "Water", "Fodder", "MaterialUnrefined", "Seeds", "MaterialManufactured", "Textiles", "Coin",
    };

    private static int failed;

    private static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        var code = Directory.GetFiles(SourceFolder(), "*.cs", SearchOption.AllDirectories)
            .Where(f => !Regex.IsMatch(f, @"[\\/](bin|obj|Languages)[\\/]"))
            .ToDictionary(f => Path.GetFileName(f), f => File.ReadAllText(f));
        var used = code.Values.SelectMany(c => Regex.Matches(c, @"\b(?:T|N|new Phrase)\(" + Literal)).Select(m => Unescape(m.Groups[1].Value)).ToHashSet();
        var chinese = SimplifiedChinese.Texts;

        Test("every text of the mod has a Chinese translation", () =>
        {
            var missing = used.Where(t => !chinese.ContainsKey(t)).ToList();
            Is(used.Count > 250 && missing.Count == 0, $"{used.Count} texts, missing: {string.Join(" | ", missing)}");
        });
        Test("no translation is left over", () => None(chinese.Keys.Where(k => !used.Contains(k))));
        Test("translations keep the numbers and names that are filled in", () =>
            None(chinese.Where(p => Slots(p.Key) != Slots(p.Value) || p.Value.Trim().Length == 0).Select(p => p.Key)));
        Test("translations keep the colours and bold text", () => None(chinese.Where(p => Tags(p.Key) != Tags(p.Value)).Select(p => p.Key)));
        Test("translations are Chinese", () =>
            None(chinese.Where(p => Regex.IsMatch(p.Key, "[A-Za-z]{3,}") && !Regex.IsMatch(p.Value, @"[\u4e00-\u9fff]")).Select(p => p.Key)));
        Test("translations use the game's word for settlers and colonies", () =>
            None(chinese.Where(p => Regex.IsMatch(p.Value, "定居者|殖民者|殖民地|村民")).Select(p => p.Key)));

        Test("no visible text bypasses the translation", () => None(code.Where(f => !NotShown.Contains(f.Key)).SelectMany(f => Untranslated(f.Value).Select(t => $"{f.Key}: {t}"))));
        Test("the check above notices untranslated text", () =>
        {
            Same("Hello there", Untranslated("GUILayout.Label(\"Hello there\", Styles.Label);").Single(), "plain");
            Same("Found {n} item(s)", Untranslated("result = n > 0 ? $\"Found {n} item(s)\" : T(\"Nothing\");").Single(), "with a value");
            Is(!Untranslated("Plugin.Log.LogInfo($\"[X] Found {(a ? \"one\" : \"two\")} (x)\"); // \"note\"").Any(), "log and comments are ignored");
        });
        Test("translated text is never put together from pieces", () =>
            None(code.SelectMany(f => Regex.Matches(f.Value, @"\b(?:T|N|new Phrase)\(" + Literal + @"\s*\+").Select(m => $"{f.Key}: {m.Value}"))));

        Test("every event name can be translated", () => None(EventNames.Labels.Values.Where(v => !chinese.ContainsKey(v))));

        Test("the mod follows the game's language, and other languages stay English", () =>
        {
            var changes = 0;
            Action count = () => changes++;
            Lang.Changed += count;
            Is(Lang.Use("Chinese") && !Lang.Use("Chinese") && Lang.IsTranslated, "only a real change counts");
            Same("建造", Lang.T("Build"), "Chinese");
            Same("not translated", Lang.T("not translated"), "fallback");
            foreach (var other in new[] { "French", "Japanese", null, "English" })
            {
                Is(Lang.Use(other) && !Lang.IsTranslated, other);
                Same("Build", Lang.T("Build"), $"{other} shows English");
            }
            Lang.Changed -= count;
            Same(5, changes, "changes");
        });
        Test("messages are Chinese on screen and English in the log", () =>
        {
            var message = new Phrase("Spawned {0} × {1} ({2})", 3, Phrase.Name("Cow", "牛"), new Phrase("tame"));
            Same("Spawned 3 × 牛 (tame)", message.Shown, "English screen");
            Lang.Use("Chinese");
            Same("已生成 3 × 牛（家养）", message.Shown, "Chinese screen");
            Same("Spawned 3 × Cow (tame)", message.ToString(), "log");
            Lang.Use("English");
        });
        Test("every translation can be filled in", () =>
        {
            Lang.Use("Chinese");
            foreach (var key in chinese.Keys.Where(k => k.Contains("{0")))
            {
                Lang.T(key, 1, 2, 3, 4, 5, 6);
            }
            Lang.Use("English");
        });

        Console.WriteLine(failed == 0 ? "All tests passed." : $"{failed} test(s) FAILED.");
        return failed;
    }

    /// <summary>Texts in the code with words in them that are not marked for translation, not logged and not known internals.</summary>
    private static IEnumerable<string> Untranslated(string code)
    {
        // Comments and log lines first, then everything already marked, then error keys.
        code = Regex.Replace(code, @"^\s*///?.*$", "", RegexOptions.Multiline);
        code = Regex.Replace(code, @";\s*//.*$", ";", RegexOptions.Multiline);
        code = Regex.Replace(code, @"Plugin\.Log\??\.Log\w+\((?:.|\n)*?\);[ \t]*(?=\r?$|//)", ";", RegexOptions.Multiline);
        code = Regex.Replace(code, @"\b(?:T|N|new Phrase)\(" + Literal, "(");
        code = Regex.Replace(code, @"\{ """ + @"game_\w+"",", "{");
        code = Regex.Replace(code, @"Safe\.Run\(\$?" + Literal, "(");
        code = Regex.Replace(code, @"new DelegateCheat\(" + Literal, "(");
        return Regex.Matches(code, Literal).Select(m => m.Groups[1].Value)
            .Where(t => !Internal.Contains(t))
            .Where(t => Regex.IsMatch(Regex.Replace(Regex.Replace(t, @"\{[^}]*\}", ""), @"</?\w+(=[^>]*)?>?|#[0-9a-f]{6}", ""), "[A-Za-z]{3,}"));
    }

    private static string Unescape(string literal) => Regex.Replace(literal, @"\\(.)", "$1");

    private static string Slots(string text) =>
        string.Join(" ", Regex.Matches(text, @"\{\d+(:[^}]*)?\}").Select(m => m.Value).Distinct().OrderBy(v => v));

    private static string Tags(string text) => string.Join(" ", Regex.Matches(text, "<[^>]+>").Select(m => m.Value));

    private static string SourceFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var source = Path.Combine(dir.FullName, "src", "GoingMedievalGodMode");
            if (Directory.Exists(source))
            {
                return source;
            }
        }
        throw new Exception("the src folder was not found");
    }

    private static void Test(string name, Action test)
    {
        try
        {
            test();
            Console.WriteLine("ok    " + name);
        }
        catch (Exception e)
        {
            failed++;
            Console.WriteLine($"FAIL  {name}: {e.Message}");
        }
    }

    private static void Is(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception(message);
        }
    }

    private static void None(IEnumerable<string> problems)
    {
        var list = problems.ToList();
        Is(list.Count == 0, string.Join(" | ", list));
    }

    private static void Same(object expected, object actual, string what) => Is(Equals(expected, actual), $"{what}: expected '{expected}', got '{actual}'");
}
