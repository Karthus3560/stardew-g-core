using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;

namespace ValleyTools.Framework
{
    /// <summary>The parts of Cloudy Skies' API G-Core uses (Weather Wonders and other weather packs are built on it).</summary>
    public interface ICloudySkiesApi
    {
        IEnumerable<ICloudySkiesWeather> GetAllCustomWeather();
    }

    public interface ICloudySkiesWeather
    {
        string Id { get; }
        string DisplayName { get; }
    }

    /// <summary>Custom weather types added by other mods through Cloudy Skies (Weather Wonders' mist, heatwave, muddy rain and so on).</summary>
    internal static class CustomWeather
    {
        public const string CloudySkiesId = "leclair.cloudyskies";

        private static ICloudySkiesApi? api;
        private static bool looked;

        /// <summary>Every custom weather as (id, readable name), or nothing when Cloudy Skies isn't installed.</summary>
        public static List<(string Id, string Name)> All()
        {
            var list = new List<(string, string)>();
            try
            {
                if (!looked)
                {
                    looked = true;
                    api = ModEntry.Instance.Helper.ModRegistry.GetApi<ICloudySkiesApi>(CloudySkiesId);
                }
                if (api == null)
                    return list;
                foreach (var w in api.GetAllCustomWeather())
                {
                    if (string.IsNullOrWhiteSpace(w?.Id))
                        continue;
                    string name = "";
                    try
                    {
                        name = StardewValley.TokenizableStrings.TokenParser.ParseText(w.DisplayName ?? "") ?? "";
                    }
                    catch
                    {
                        // keep the fallback below
                    }
                    if (string.IsNullOrWhiteSpace(name) || name.Contains("no translation") || name.StartsWith("["))
                        name = Features.TeleportFeatures.Prettify(w.Id);
                    list.Add((w.Id, name));
                }

                // some packs reuse a plain name (Weather Wonders' Blood, Blue and Harvest Moon all call themselves "Sunny"):
                // those get the readable end of their id instead, so every choice in the menu is different
                var taken = new HashSet<string>(new[] { "Sunny", "Rain", "Storm", "Windy", "Snow", "Green rain" }, StringComparer.CurrentCultureIgnoreCase);
                var clash = list.GroupBy(p => p.Item2, StringComparer.CurrentCultureIgnoreCase).Where(g => g.Count() > 1 || taken.Contains(g.Key)).Select(g => g.Key).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
                for (int i = 0; i < list.Count; i++)
                {
                    if (clash.Contains(list[i].Item2))
                    {
                        string id = list[i].Item1;
                        string tail = id.Substring(Math.Max(id.LastIndexOf('_'), id.LastIndexOf('.')) + 1);
                        list[i] = (id, Features.TeleportFeatures.Prettify(tail));
                    }
                }
            }
            catch (Exception ex)
            {
                ModEntry.Instance.LogOnce("cloudyskies", "Couldn't read custom weather from Cloudy Skies: " + ex.Message);
            }
            return list.OrderBy(p => p.Item2, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        /// <summary>The readable name of a custom weather id, or null if it isn't one.</summary>
        public static string? NameOf(string id) => All().FirstOrDefault(p => p.Id == id).Name;
    }
}
