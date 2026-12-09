using System;
using System.Collections.Generic;
using StardewModdingAPI;

namespace FearAndHunger
{
    /// <summary>Translations keyed by the English text itself (i18n/default.json lists every key; a language file such as
    /// i18n/fr.json maps the same English keys to translated text). Text without a translation stays English.
    /// Regenerate default.json with <c>python tools/extract_i18n_fh.py</c> after changing any <c>Tr.T("...")</c> text.</summary>
    internal static class Tr
    {
        private static ITranslationHelper? helper;
        private static readonly Dictionary<string, string> Cache = new();

        public static void Init(IModHelper modHelper)
        {
            helper = modHelper.Translation;
            modHelper.Events.Content.LocaleChanged += (_, _) => Cache.Clear();
        }

        /// <summary>Marks English text for i18n/default.json without translating it yet: for lists of lines built at
        /// startup, which are translated with <see cref="T(string)"/> when one is picked (the language may not be known
        /// at startup, and it can change).</summary>
        public static string N(string english) => english;

        public static string T(string english)
        {
            if (helper == null || string.IsNullOrWhiteSpace(english))
                return english;
            if (Cache.TryGetValue(english, out string? done))
                return done;
            var translation = helper.Get(english);
            string text = translation.HasValue() ? translation.ToString() : english;
            if (Cache.Count > 5000)
                Cache.Clear();
            Cache[english] = text;
            return text;
        }

        /// <summary>Text with values in it: <c>{{name}}</c> tokens in the English (and in the translation) are replaced
        /// with the matching property of <paramref name="tokens"/>, e.g. <c>new { name = "Abigail" }</c>.</summary>
        public static string T(string english, object tokens)
        {
            if (helper != null && !string.IsNullOrWhiteSpace(english))
            {
                var translation = helper.Get(english, tokens);
                if (translation.HasValue())
                    return translation.ToString();
            }
            // no translation (or no helper yet): fill the English template ourselves
            string text = english;
            foreach (var prop in tokens.GetType().GetProperties())
                text = text.Replace("{{" + prop.Name + "}}", Convert.ToString(prop.GetValue(tokens)) ?? "", StringComparison.OrdinalIgnoreCase);
            return text;
        }
    }
}
