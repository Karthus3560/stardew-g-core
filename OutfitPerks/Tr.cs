using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using StardewModdingAPI;

namespace OutfitPerks
{
    /// <summary>Translations keyed by the English text itself (i18n/default.json lists every key; a language file such as
    /// i18n/fr.json maps the same English keys to translated text). Text without a translation stays English.
    /// Templates use SMAPI tokens, e.g. "+{{value}} {{stat}}".</summary>
    internal static class Tr
    {
        private static ITranslationHelper? helper;
        private static readonly Dictionary<string, string> Cache = new();
        private static readonly Regex Token = new(@"\{\{\s*(\w+)\s*\}\}", RegexOptions.Compiled);

        /// <summary>Raised after the game language changes (after the cache is cleared).</summary>
        public static event Action? Changed;

        public static void Init(IModHelper modHelper)
        {
            helper = modHelper.Translation;
            modHelper.Events.Content.LocaleChanged += (_, _) =>
            {
                Cache.Clear();
                Changed?.Invoke();
            };
        }

        /// <summary>Marks English text as translatable without translating it (for names stored as data, such as set names,
        /// that are translated later with <see cref="T(string)"/>). tools/extract_i18n_op.py collects these too.</summary>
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

        public static string T(string english, object tokens)
        {
            if (helper != null && !string.IsNullOrWhiteSpace(english))
            {
                var translation = helper.Get(english, tokens);
                if (translation.HasValue())
                    return translation.ToString();
            }
            // no translation (or not set up yet): fill the English template ourselves
            return Token.Replace(english, m =>
            {
                var prop = tokens.GetType().GetProperty(m.Groups[1].Value,
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.IgnoreCase);
                return prop?.GetValue(tokens)?.ToString() ?? m.Value;
            });
        }
    }
}
