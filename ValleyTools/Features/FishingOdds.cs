using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Tools;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// Fish finder details: the chance that the next bite is each fish, from where the bobber floats (or would land), how hard it is,
    /// where in the area it bites and what makes it bite more often. The chance comes from asking the game for a catch many times,
    /// a few per tick, with its own rules (bait, tackle, luck, depth, other mods), and nothing in the world changes.
    /// </summary>
    internal sealed partial class FishingModule
    {
        private const string KeyFinderOdds = "fishing.finderodds";
        private const int RollsPerTick = 6;
        private const int RollsWanted = 900;
        private const int RollsToShow = 120;

        private static bool FinderOdds => Val(KeyFinderOdds, 1) != 0;

        private static ToggleOption FinderOddsRow() => new(KeyFinderOdds, "Chances and tips", () => FinderOdds, v => Set(KeyFinderOdds, v))
        {
            Description = "The fish finder shows how likely each fish is on the next bite. Point at a fish for how hard it is, where here it bites, until when, and how to improve your chance. The numbers follow your bobber, bait, tackle, level and luck; before you cast, they count for the water in front of you.",
            Keywords = "fish finder chance odds percent difficulty where area bait tackle tips improve goby",
            Icon = Mod.Icons.ContainsKey("fishodds") ? "fishodds" : "dice",
            Available = () => On(KeyFinder),
        };

        private static string oddsKey = "";
        private static int oddsRolls;
        private static readonly Dictionary<string, int> oddsHits = new();
        /// <summary>The last finished picture, shown while a new one is being counted.</summary>
        private static Dictionary<string, float> odds = new();
        private static Vector2 oddsTile;
        private static int oddsDepth;
        private static bool oddsBroken;

        /// <summary>Where the bobber is, or where a cast from here would land: the farthest open water ahead within reach, else the nearest water.</summary>
        private static Vector2? CastTile(GameLocation location, Farmer who)
        {
            if (who.CurrentTool is FishingRod { isFishing: true } rod)
                return new Vector2((int)(rod.bobber.X / 64f), (int)(rod.bobber.Y / 64f));
            var step = Utility.getTranslatedVector2(Vector2.Zero, who.FacingDirection, 1f);
            for (int d = 6; d >= 1; d--)
            {
                var at = who.Tile + step * d;
                if (OpenWater(location, (int)at.X, (int)at.Y))
                    return at;
            }
            Vector2? best = null;
            float bestDistance = 9f;
            for (int x = -8; x <= 8; x++)
            {
                for (int y = -8; y <= 8; y++)
                {
                    var at = who.Tile + new Vector2(x, y);
                    float distance = Vector2.Distance(at, who.Tile);
                    if (distance < bestDistance && OpenWater(location, (int)at.X, (int)at.Y))
                        (best, bestDistance) = (at, distance);
                }
            }
            return best;
        }

        /// <summary>Count some more catches; called every tick while the finder is on screen.</summary>
        private static void CountOdds(GameLocation location, uint ticks)
        {
            if (oddsBroken || !FinderOdds)
                return;
            var who = Game1.player;
            if (oddsKey.Length == 0 || ticks % 15 == 0)
            {
                var tile = CastTile(location, who);
                if (tile == null)
                {
                    odds = new();
                    oddsKey = "";
                    return;
                }
                var rod = who.CurrentTool as FishingRod;
                string key = $"{location.NameOrUniqueName}|{tile}|{Game1.timeOfDay}|{rod?.QualifiedItemId}|{rod?.GetBait()?.QualifiedItemId}{rod?.GetBait()?.preservedParentSheetIndex.Value}|{string.Join(",", rod?.GetTackleQualifiedItemIDs() ?? new())}|{who.FishingLevel}|{who.LuckLevel}";
                if (key != oddsKey)
                {
                    if (!oddsKey.StartsWith(location.NameOrUniqueName + "|", StringComparison.Ordinal))
                        odds = new();
                    oddsKey = key;
                    oddsTile = tile.Value;
                    oddsDepth = FishingRod.distanceToLand((int)tile.Value.X, (int)tile.Value.Y, location);
                    oddsRolls = 0;
                    oddsHits.Clear();
                }
            }
            if (oddsRolls >= RollsWanted)
                return;

            var savedRandom = Game1.random;
            var held = who.CurrentTool as FishingRod;
            bool wasFishing = held?.isFishing ?? false;
            try
            {
                Game1.random = new Random(oddsRolls * 7919 + (int)Game1.stats.DaysPlayed);
                if (held != null)
                    held.isFishing = true; // the game only counts bait and tackle on a rod that is fishing
                for (int i = 0; i < RollsPerTick; i++)
                {
                    // like the game, but without the parts of getFish that hand out walnuts (every island map, the volcano too) or empty a fish pond
                    Item? item = location is Farm or MineShaft && !location.buildings.Any(b => b.occupiesTile(oddsTile))
                        ? location.getFish(0f, held?.GetBait()?.QualifiedItemId ?? "", oddsDepth, who, 0.0, oddsTile)
                        : GameLocation.GetFishFromLocationData(location.Name, oddsTile, oddsDepth, who, false, false, location);
                    oddsRolls++;
                    if (item != null)
                        oddsHits[item.QualifiedItemId] = oddsHits.GetValueOrDefault(item.QualifiedItemId) + 1;
                }
            }
            catch (Exception ex)
            {
                oddsBroken = true;
                Monitor.Log($"The fish finder's chances were switched off until restart: {ex}", StardewModdingAPI.LogLevel.Warn);
            }
            finally
            {
                Game1.random = savedRandom;
                if (held != null)
                    held.isFishing = wasFishing;
            }
            if (oddsRolls >= RollsToShow && (oddsRolls % 60 < RollsPerTick || oddsRolls >= RollsWanted))
                odds = oddsHits.ToDictionary(p => p.Key, p => p.Value / (float)oddsRolls);
        }

        /// <summary>"12%", "under 1%", or null while it's being counted.</summary>
        private static string? OddsText(string id)
        {
            if (!FinderOdds || oddsBroken || odds.Count == 0)
                return null;
            float chance = odds.GetValueOrDefault(id);
            return chance <= 0f ? "0%" : chance < 0.01f ? "<1%" : $"{Math.Round(chance * 100)}%";
        }

        private static string FinderTip(FinderFish fish)
        {
            var lines = new List<string> { Tr.T(fish.Caught ? "Caught before" : "Not caught yet") };
            if (!FinderOdds)
                return lines[0];
            if (OddsText(fish.QualifiedId) is { } chance)
                lines.Add($"{Tr.T("Chance on the next bite")}: {chance}");
            if (!DataLoader.Fish(Game1.content).TryGetValue(fish.Data.ItemId, out string? raw))
                return string.Join("\n", lines);
            string[] f = raw.Split('/');
            if (InfoModule.FishDifficulty(f) is { Length: > 0 } hard)
                lines.Add($"{Tr.T("Difficulty")}: {hard}");

            // until when it bites today
            string[] times = ArgUtility.SplitBySpace(ArgUtility.Get(f, 5) ?? "");
            for (int i = 0; i + 1 < times.Length; i += 2)
                if (int.TryParse(times[i], out int from) && int.TryParse(times[i + 1], out int to) && Game1.timeOfDay >= from && Game1.timeOfDay < to && to < 2600)
                    lines.Add($"{Tr.T("Bites until")} {Game1.getTimeOfDayString(to)}");

            var location = Game1.currentLocation;
            var data = location.GetData();
            var spawn = data?.Fish?.FirstOrDefault(s => s != null && (s.ItemId == fish.QualifiedId || s.ItemId == fish.Data.ItemId || s.RandomItemId?.Contains(fish.QualifiedId) == true));
            if (spawn != null)
            {
                var parts = data!.Fish.Where(s => s != null && (s.ItemId == fish.QualifiedId || s.ItemId == fish.Data.ItemId))
                    .Select(s => InfoModule.PartOfWater(location.Name, data, s)).Distinct().ToList();
                if (parts.Count > 0 && parts.All(p => p.Length > 0))
                    lines.Add($"{Tr.T("Where here")}: {string.Join("; ", parts)}");
            }
            foreach (string tip in InfoModule.FishTips(ItemRegistry.Create(fish.QualifiedId), f, spawn, oddsKey.Length > 0 ? oddsDepth : -1))
                lines.Add("- " + tip);
            return string.Join("\n", lines.Select(l => Game1.parseText(l, Game1.smallFont, 560)));
        }
    }
}
