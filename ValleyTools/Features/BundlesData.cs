using ValleyTools.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.Locations;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>One item slot of a bundle.</summary>
    internal sealed record BundleIngredient(string Id, int Stack, int Quality, bool Done)
    {
        /// <summary>Item sprite icon name, if it's a real item.</summary>
        public string? Icon
        {
            get
            {
                if (int.TryParse(this.Id, out int n) && n < 0)
                    return null;
                var data = ItemRegistry.GetData(this.Id);
                return data != null ? "item:" + data.QualifiedItemId : null;
            }
        }

        public string Text
        {
            get
            {
                if (int.TryParse(this.Id, out int n) && n < 0)
                {
                    if (n == -1)
                        return $"{this.Stack:N0}g";
                    string category = SObject.GetCategoryDisplayName(n);
                    return Tr.F($"any {(string.IsNullOrEmpty(category) ? "item" : category)}") + (this.Stack > 1 ? $" x{this.Stack}" : "");
                }
                string name = ItemRegistry.GetDataOrErrorItem(this.Id).DisplayName;
                string quality = this.Quality switch
                {
                    1 => Tr.T("silver "),
                    2 => Tr.T("gold "),
                    >= 3 => Tr.T("iridium "),
                    _ => "",
                };
                return quality + name + (this.Stack > 1 ? $" x{this.Stack}" : "");
            }
        }
    }

    /// <summary>One Community Center bundle, read from this save's bundle data (so remixed bundles work).</summary>
    internal sealed class BundleInfo
    {
        /// <summary>Area order used by the game's own Junimo note pages.</summary>
        public static readonly int[] AreaOrder = { 1, 0, 2, 3, 5, 4, 6 };

        private static readonly string[] ColourNames = { "Green", "Purple", "Orange", "Yellow", "Red", "Blue", "Teal" };

        public int Index { get; init; }
        public int Area { get; init; }
        public string Name { get; init; } = "";
        public int Colour { get; init; }
        public int Slots { get; init; }
        public string RewardData { get; init; } = "";
        public List<BundleIngredient> Ingredients { get; init; } = new();

        public string ColourName => this.Colour >= 0 && this.Colour < ColourNames.Length ? ColourNames[this.Colour] : "Green";
        public int DoneCount => this.Ingredients.Count(i => i.Done);
        public bool Complete => this.DoneCount >= this.Slots;

        public string RoomName => RoomDisplayName(this.Area);

        public string? Icon => (this.Ingredients.FirstOrDefault(i => !i.Done) ?? this.Ingredients.FirstOrDefault())?.Icon;

        public string MissingText
        {
            get
            {
                if (this.Complete)
                    return "Nothing missing.";
                var missing = this.Ingredients.Where(i => !i.Done).Select(i => i.Text).ToList();
                int need = this.Slots - this.DoneCount;
                string list = string.Join(", ", missing);
                return need < missing.Count ? Tr.F($"Needs {need} more of: {list}.") : Tr.F($"Missing: {list}.");
            }
        }

        public string RewardText
        {
            get
            {
                if (string.IsNullOrWhiteSpace(this.RewardData))
                    return "";
                try
                {
#pragma warning disable CS0618 // the game reads bundle rewards with this same method
                    var item = Utility.getItemFromStandardTextDescription(this.RewardData, Game1.player);
#pragma warning restore CS0618
                    if (item == null)
                        return "";
                    return item.Stack > 1 ? $"{item.DisplayName} x{item.Stack}" : item.DisplayName;
                }
                catch
                {
                    return "";
                }
            }
        }

        public static string RoomDisplayName(int area)
        {
            try
            {
                string name = CommunityCenter.getAreaDisplayNameFromNumber(area);
                if (!string.IsNullOrWhiteSpace(name))
                    return name;
            }
            catch
            {
                // fall back to the internal name
            }
            return CommunityCenter.getAreaNameFromNumber(area);
        }

        /// <summary>All bundles of the current save, in the game's page order.</summary>
        public static List<BundleInfo> ReadAll()
        {
            var list = new List<BundleInfo>();
            var world = Game1.netWorldState.Value;
            foreach (var pair in world.BundleData)
            {
                try
                {
                    string[] key = pair.Key.Split('/');
                    int area = CommunityCenter.getAreaNumberFromName(key[0]);
                    if (area < 0 || key.Length < 2 || !int.TryParse(key[1], out int index))
                        continue;
                    string[] fields = pair.Value.Split('/');
                    string[] tokens = ArgUtility.SplitBySpace(ArgUtility.Get(fields, 2) ?? "");
                    world.Bundles.TryGetValue(index, out bool[] flags);
                    var ingredients = new List<BundleIngredient>();
                    for (int i = 0; i + 2 < tokens.Length; i += 3)
                    {
                        int slot = i / 3;
                        bool done = flags != null && slot < flags.Length && flags[slot];
                        ingredients.Add(new BundleIngredient(tokens[i], ParseInt(tokens[i + 1], 1), ParseInt(tokens[i + 2], 0), done));
                    }
                    string display = ArgUtility.Get(fields, 6);
                    list.Add(new BundleInfo
                    {
                        Index = index,
                        Area = area,
                        Name = string.IsNullOrWhiteSpace(display) ? fields[0] : display,
                        Colour = ParseInt(ArgUtility.Get(fields, 3), 0),
                        Slots = Math.Min(ingredients.Count, ParseInt(ArgUtility.Get(fields, 4), ingredients.Count)),
                        RewardData = ArgUtility.Get(fields, 1) ?? "",
                        Ingredients = ingredients,
                    });
                }
                catch (Exception ex)
                {
                    ModEntry.Instance.LogOnce("bundle-" + pair.Key, $"Skipped bundle '{pair.Key}': {ex.Message}");
                }
            }
            return list
                .OrderBy(b => Array.IndexOf(AreaOrder, b.Area) is int o && o >= 0 ? o : 99)
                .ThenBy(b => b.Index)
                .ToList();
        }

        private static int ParseInt(string? text, int fallback)
            => int.TryParse(text, out int value) ? value : fallback;
    }
}
