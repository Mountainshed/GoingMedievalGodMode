using System;
using System.Collections.Generic;
using System.Linq;
using GoingMedievalGodMode.Core.Languages;

namespace GoingMedievalGodMode.Core
{
    /// <summary>
    /// The mod's own text in the language the game is set to. The English text in the code is the key, so a text without a
    /// translation (or a language without a table) simply stays English. The log is always English. No game types, so it can
    /// be tested outside the game.
    /// </summary>
    internal static class Lang
    {
        private static IReadOnlyDictionary<string, string> table;
        private static string gameLanguage;

        /// <summary>Raised on the main thread after the game's language changed.</summary>
        public static event Action Changed;

        /// <summary>False while the mod shows its English text.</summary>
        public static bool IsTranslated => table != null;

        /// <summary>Follows the game's language, given by the game's own name for it. True if it is a different one than before.</summary>
        public static bool Use(string language)
        {
            if (language == gameLanguage)
            {
                return false;
            }
            gameLanguage = language;
            // "Chinese" is the game's Simplified Chinese. Community languages, such as Traditional Chinese, carry longer names.
            var chinese = language != null && language.IndexOf("Chinese", StringComparison.OrdinalIgnoreCase) >= 0;
            table = chinese ? SimplifiedChinese.Texts : null;
            Changed?.Invoke();
            return true;
        }

        public static string T(string english) => table != null && table.TryGetValue(english, out var text) ? text : english;

        public static string T(string english, params object[] args) => string.Format(T(english), args);

        /// <summary>Marks a text that is stored in English and translated with T when it is drawn. Returns it unchanged.</summary>
        public static string N(string english) => english;
    }

    /// <summary>
    /// A text that is both logged and shown: ToString gives English for the log, Shown the player's language. A Phrase can be
    /// filled into another Phrase.
    /// </summary>
    internal sealed class Phrase
    {
        private readonly string english;
        private readonly string shown;
        private readonly object[] args;

        public Phrase(string english, params object[] args)
        {
            this.english = english;
            this.args = args;
        }

        private Phrase(string english, string shown)
        {
            this.english = english;
            this.shown = shown;
        }

        /// <summary>A name that comes from the game: one text for the log, one for the screen.</summary>
        public static Phrase Name(string english, string shown) => new Phrase(english, shown);

        public string Shown => shown ?? Lang.T(english, args.Select(a => a is Phrase p ? p.Shown : a).ToArray());

        public override string ToString() => shown != null ? english : string.Format(english, args);
    }
}
