using ValleyTools.Framework;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.GameData.GarbageCans;

namespace ValleyTools.Features
{
    /// <summary>Info page: what's in a town trash can today, and how likely a find is with your luck. Only looks: the can stays unsearched and the day's roll stays the same.</summary>
    internal sealed partial class InfoModule
    {
        private const string KeyTrash = "info.trash";

        /// <summary>1 was the old on/off switch's "on", so it stays the one with everything.</summary>
        private static readonly string[] TrashModes = { "Off", "Contents and odds", "Contents only", "Odds only" };

        private static bool HoverRowsOn => HoverOn && (On(KeyCrops) || On(KeyMachines) || On(KeyTrash) || Val(KeyTrees, 1) != 0);

        /// <summary>The can's id if this tile (or the one below: cans are two tiles tall) is a trash can.</summary>
        private static string? TrashCanAt(GameLocation location, Vector2 tile)
        {
            for (int down = 0; down <= 1; down++)
            {
                string? action = location.doesTileHaveProperty((int)tile.X, (int)tile.Y + down, "Action", "Buildings");
                if (action == null || !action.StartsWith("Garbage ", StringComparison.Ordinal))
                    continue;
                string? id = ArgUtility.Get(ArgUtility.SplitBySpace(action), 1);
                return id switch // the game's old numbers
                {
                    "0" => "JodiAndKent",
                    "1" => "EmilyAndHaley",
                    "2" => "Mayor",
                    "3" => "Museum",
                    "4" => "Blacksmith",
                    "5" => "Saloon",
                    "6" => "Evelyn",
                    "7" => "JojaMart",
                    _ => string.IsNullOrWhiteSpace(id) ? null : id,
                };
            }
            return null;
        }

        private void DescribeTrashCan(GameLocation location, string id)
        {
            this.hoverTitle = Tr.T("Trash can");
            var lines = new List<string>();
            if (Game1.netWorldState.Value.CheckedGarbage.Contains(id))
                lines.Add(Tr.T("Already searched today"));
            else if (Val(KeyTrash) != 3)
            {
                var item = PeekTrash(location, id);
                lines.Add(item == null ? Tr.T("Empty today") : item.Stack > 1 ? Tr.F($"Inside: {item.DisplayName} x{item.Stack}") : Tr.F($"Inside: {item.DisplayName}"));
                string? price = item == null ? null : PriceLine(item.QualifiedItemId, item.Stack);
                if (price != null)
                    lines.Add(price);
            }
            if (Val(KeyTrash) != 2)
                lines.AddRange(OwnDice(() => TrashOdds(location, id)));
            this.hoverText = string.Join("\n", lines);
        }

        /// <summary>The game's own roll for this can: each can has its own dice for the day.</summary>
        private static Item? PeekTrash(GameLocation location, string id)
            => OwnDice(() =>
            {
                location.TryGetGarbageItem(id, Game1.player.DailyLuck, out var item, out _, out _, _ => { });
                return item;
            });

        /// <summary>Put the game's shared dice aside meanwhile, so looking changes nothing.</summary>
        private static T OwnDice<T>(Func<T> look)
        {
            var random = Game1.random;
            Game1.random = new Random(1);
            try
            {
                return look();
            }
            finally
            {
                Game1.random = random;
            }
        }

        private static readonly Regex TrashRoll = new(@"^\s*(!?)(?:SYNCED_RANDOM\s+\S+\s+\S+|RANDOM)\s+([\d.]+)(\s+@addDailyLuck)?\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>The chance that all of an entry's conditions pass: its dice rolls multiplied, or 0 if anything else it needs isn't so today. Null when it has no dice.</summary>
        private static float? EntryChance(GameLocation location, string? condition, float luck)
        {
            float chance = 1f;
            bool dice = false;
            foreach (string part in (condition ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var roll = TrashRoll.Match(part);
                if (roll.Success && float.TryParse(roll.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float p))
                {
                    p = Math.Clamp(p + (roll.Groups[3].Success ? luck : 0f), 0f, 1f);
                    chance *= roll.Groups[1].Length > 0 ? 1f - p : p;
                    dice = true;
                }
                else if (!GameStateQuery.CheckConditions(part.Trim(), location))
                    return 0f;
            }
            return dice ? chance : null;
        }

        /// <summary>The odds on any day like today: today's luck and the trash book count like they do in the game.</summary>
        private static List<string> TrashOdds(GameLocation location, string id)
        {
            var lines = new List<string>();
            var data = DataLoader.GarbageCans(Game1.content);
            data.GarbageCans.TryGetValue(id, out GarbageCanEntryData? can);
            float normal = can is { BaseChance: > 0f } ? can.BaseChance : data.DefaultBaseChance;
            float luck = (float)Game1.player.DailyLuck;
            bool book = Game1.player.stats.Get("Book_Trash") != 0;
            float chance = Math.Clamp(normal + luck + (book ? 0.2f : 0f), 0f, 1f);

            lines.Add(Tr.F($"Chance of a find: {Percent(chance)}"));
            string detail = Tr.F($"Normally {Percent(normal)}, luck {Signed(luck)}");
            lines.Add(book ? Tr.F($"{detail}, book +20%") : detail);

            // what only this can has, like the saloon's dish of the day
            float left = 1f;
            foreach (var entry in can?.Items ?? new List<GarbageCanItemData>())
            {
                if (EntryChance(location, entry.Condition, luck) is not { } p)
                    continue;
                string? name = entry.ItemId == "DISH_OF_THE_DAY" ? Game1.dishOfTheDay?.DisplayName
                    : entry.ItemId != null && !entry.ItemId.Contains(' ') ? ItemRegistry.GetData(entry.ItemId)?.DisplayName
                    : null;
                float odds = left * p * (entry.IgnoreBaseChance ? 1f : chance);
                left *= 1f - p;
                if (name != null && odds > 0f)
                    lines.Add($"{name}: {Percent(odds)}");
            }
            return lines;
        }

        private static string Percent(float value) => (value * 100f).ToString(value is > 0f and < 0.1f ? "0.#" : "0", CultureInfo.InvariantCulture) + "%";

        private static string Signed(float value)
        {
            string text = (Math.Abs(value) * 100f).ToString("0.#", CultureInfo.InvariantCulture);
            return (value < 0f && text != "0" ? "-" : "+") + text + "%";
        }
    }
}
