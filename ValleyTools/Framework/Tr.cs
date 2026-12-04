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
            if (Cache.Count > 5000)
                Cache.Clear();
            Cache[english] = text;
            return text;
        }
    }
}
