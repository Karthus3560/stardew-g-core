using System;
using System.Collections.Generic;
using StardewModdingAPI;

namespace ValleyTools.Framework
{
    /// <summary>Translations keyed by the English text itself (i18n/default.json lists every key; a language file such as
    /// i18n/fr.json maps the same English keys to translated text). Text without a translation stays English.</summary>
    internal static class Tr
    {
        private static ITranslationHelper? helper;
        private static readonly Dictionary<string, string> Cache = new();

        public static void Init(IModHelper modHelper)
        {
            helper = modHelper.Translation;
            modHelper.Events.Content.LocaleChanged += (_, _) => Cache.Clear();
        }

        public static string T(string english)
        {
            if (helper == null || string.IsNullOrWhiteSpace(english))
                return english;
            if (Cache.TryGetValue(english, out string? done))
                return done;
            var translation = helper.Get(english);
            string text = translation.HasValue() ? translation.ToString() : english;
            if (string.Equals(text, english, System.StringComparison.OrdinalIgnoreCase))
                text = english; // the lookup ignores capitals, so "Green rain" could come back as "green rain"
            if (Cache.Count > 5000)
                Cache.Clear();
            Cache[english] = text;
            return text;
        }

        /// <summary>Text built from parts, such as $"Ready in {days} days". The translation key has numbered gaps instead of the
        /// values ("Ready in {0} days"), so a translator can put them in any order. Words handed in as a value are translated too.</summary>
        public static string F(FormattableString text)
        {
            object?[] args = text.GetArguments();
            for (int i = 0; i < args.Length; i++)
                if (args[i] is string word)
                    args[i] = T(word);
            string format = T(text.Format);
            try
            {
                return string.Format(format, args);
            }
            catch (FormatException) // a translation with a gap that doesn't exist
            {
                return string.Format(text.Format, args);
            }
        }
    }
}
