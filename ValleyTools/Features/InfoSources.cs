using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.GameData.Crops;
using StardewValley.GameData.FruitTrees;
using StardewValley.GameData.Locations;
using StardewValley.GameData.Machines;
using StardewValley.Menus;
using StardewValley.TokenizableStrings;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>
    /// Info page: where things come from. Fish (place, season, time, weather), crops, fruit, wild forage, animals, machines
    /// and recipes, read from the game's own data, so modded content is included. Shared by Lookup, the bundle notes and the fish finder.
    /// </summary>
    internal sealed partial class InfoModule
    {
        private const string KeyBundleItems = "info.bundleitems";
        private const string KeyNoSpoilers = "info.lookup.nospoilers";

        /// <summary>A switch that is on until the player turns it off.</summary>
        private static bool On2(string key) => Val(key, 1) != 0;

        private static bool NoSpoilers => On(KeyNoSpoilers);

        private static ToggleOption LookupSpoilersRow() => new(KeyNoSpoilers, "Lookup without spoilers", () => NoSpoilers, v => Set(KeyNoSpoilers, v ? 1 : 0))
        {
            Description = "Lookup keeps two things to itself: where to learn recipes you don't know yet, and what villagers' events you haven't seen need. It only says that there are some.",
            Keywords = "lookup spoiler spoilers hide recipe event heart events secret where learn",
            Icon = IconOr("nospoilers", "eye"),
        };

        /************ fish ************/

        /// <summary>One place a fish bites: the location, the part of its water, and the seasons (null: any).</summary>
        internal sealed record FishPlace(string Location, string Part, List<Season>? Seasons, SpawnFishData Spawn);

        /// <summary>The seasons a spawn rule allows, from its season field and its LOCATION_SEASON or SEASON condition; null when any season will do.</summary>
        private static List<Season>? SeasonsOf(Season? field, string? condition)
        {
            var allowed = field.HasValue ? new List<Season> { field.Value } : null;
            foreach (string part in (condition ?? "").Split(','))
            {
                string[] words = ArgUtility.SplitBySpaceQuoteAware(part.Trim());
                if (words.Length < 2)
                    continue;
                string key = words[0].TrimStart('!').ToUpperInvariant();
                if (key is not ("SEASON" or "LOCATION_SEASON"))
                    continue;
                var named = words.Skip(key == "SEASON" ? 1 : 2).Where(w => Enum.TryParse<Season>(w, true, out _)).Select(w => Enum.Parse<Season>(w, true)).ToList();
                if (named.Count == 0)
                    continue;
                if (words[0].StartsWith('!'))
                    named = Enum.GetValues<Season>().Except(named).ToList();
                allowed = allowed == null ? named : allowed.Intersect(named).ToList();
            }
            return allowed is { Count: 4 } ? null : allowed;
        }

        private static string LocationTitle(string key, LocationData? data)
        {
            try
            {
                string? shown = data?.DisplayName != null ? TokenParser.ParseText(data.DisplayName) : null;
                shown = !string.IsNullOrWhiteSpace(shown) ? shown : Game1.getLocationFromName(key)?.DisplayName;
                return string.IsNullOrWhiteSpace(shown) || shown == key ? TeleportFeatures.Prettify(key) : shown;
            }
            catch
            {
                return TeleportFeatures.Prettify(key);
            }
        }

        /// <summary>Which side of the map a rectangle of tiles lies on, or nothing when it covers most of it.</summary>
        private static string SideOfMap(string locationKey, Rectangle area)
        {
            var layer = Game1.getLocationFromName(locationKey)?.Map?.Layers.FirstOrDefault();
            if (layer == null)
                return "";
            int w = layer.LayerWidth, h = layer.LayerHeight;
            area = Rectangle.Intersect(area, new Rectangle(0, 0, w, h));
            if (area.IsEmpty || area.Width > w * 0.7f && area.Height > h * 0.7f)
                return "";
            int Third(int center, int size) => center < size / 3 ? 0 : center < size * 2 / 3 ? 1 : 2;
            int x = area.Width > w * 0.7f ? 1 : Third(area.Center.X, w), y = area.Height > h * 0.7f ? 1 : Third(area.Center.Y, h);
            return (y, x) switch
            {
                (0, 0) => Tr.T("in the north-west"),
                (0, 1) => Tr.T("in the north"),
                (0, 2) => Tr.T("in the north-east"),
                (1, 0) => Tr.T("in the west"),
                (1, 2) => Tr.T("in the east"),
                (2, 0) => Tr.T("in the south-west"),
                (2, 1) => Tr.T("in the south"),
                (2, 2) => Tr.T("in the south-east"),
                _ => Tr.T("in the middle"),
            };
        }

        /// <summary>The part of the water a spawn rule asks for: the fishing area's name and the side of the map.</summary>
        internal static string PartOfWater(string locationKey, LocationData? data, SpawnFishData spawn)
        {
            var parts = new List<string>();
            Rectangle? spot = spawn.BobberPosition ?? spawn.PlayerPosition;
            if (spawn.FishAreaId != null && data?.FishAreas != null && data.FishAreas.TryGetValue(spawn.FishAreaId, out var area))
            {
                string? name = null;
                try
                {
                    name = area.DisplayName != null ? TokenParser.ParseText(area.DisplayName) : null;
                }
                catch
                {
                    // a token from a missing mod
                }
                parts.Add(string.IsNullOrWhiteSpace(name) ? TeleportFeatures.Prettify(spawn.FishAreaId) : name!);
                spot ??= area.Position;
            }
            if (spot is { } r && SideOfMap(locationKey, r) is { Length: > 0 } side)
                parts.Add(side);
            return string.Join(", ", parts);
        }

        /// <summary>Fish the mines pick by floor in code, not in the location data.</summary>
        private static readonly Dictionary<string, string> MineFish = new()
        {
            ["158"] = "The Mines, floor 20",
            ["161"] = "The Mines, floor 60",
            ["162"] = "The Mines, floor 100",
        };

        internal static List<FishPlace> FishPlaces(Item fish)
        {
            var places = new List<FishPlace>();
            foreach (var (key, location) in DataLoader.Locations(Game1.content))
            {
                if (key is "Default" or "fishingGame" or "Temp" || location?.Fish == null)
                    continue;
                foreach (var spawn in location.Fish)
                {
                    if (spawn == null || !(spawn.ItemId == fish.QualifiedItemId || spawn.ItemId == fish.ItemId || (spawn.RandomItemId?.Contains(fish.QualifiedItemId) ?? false)))
                        continue;
                    var place = new FishPlace(LocationTitle(key, location), PartOfWater(key, location, spawn), SeasonsOf(spawn.Season, spawn.Condition), spawn);
                    int same = places.FindIndex(p => p.Location == place.Location && p.Part == place.Part);
                    if (same < 0)
                        places.Add(place);
                    else
                        places[same] = places[same] with { Seasons = places[same].Seasons == null || place.Seasons == null ? null : places[same].Seasons!.Union(place.Seasons).OrderBy(s => (int)s).ToList() };
                }
            }
            return places;
        }

        private static string PlacesText(Item fish, List<FishPlace> places, int max)
        {
            if (places.Count == 0)
                return MineFish.TryGetValue(fish.ItemId, out string? floor) ? Tr.T(floor) : "";
            bool sameSeasons = places.Select(p => SeasonsText(p.Seasons)).Distinct().Count() == 1;
            var texts = places.GroupBy(p => p.Location).Select(g =>
            {
                var inside = g.Select(p =>
                {
                    string season = sameSeasons || p.Seasons == null ? "" : SeasonsText(p.Seasons);
                    return p.Part.Length > 0 && season.Length > 0 ? $"{p.Part}: {season}" : p.Part + season;
                }).Where(t => t.Length > 0).Distinct().ToList();
                return inside.Count == 0 ? g.Key : $"{g.Key} ({string.Join("; ", inside)})";
            }).ToList();
            return string.Join(", ", texts.Take(max)) + (texts.Count > max ? $" +{texts.Count - max}" : "");
        }

        /// <summary>The seasons a fish bites somewhere, or "" when its places differ (they say it themselves) or it isn't fished.</summary>
        private static string FishSeasons(List<FishPlace> places)
        {
            if (places.Count == 0)
                return "";
            if (places.Any(p => p.Seasons == null))
                return places.All(p => p.Seasons == null) ? Tr.T("All year") : "";
            return SeasonsText(places.SelectMany(p => p.Seasons!).Distinct().OrderBy(s => (int)s));
        }

        private static string[]? FishFields(string itemId)
            => DataLoader.Fish(Game1.content).TryGetValue(itemId, out string? raw) ? raw.Split('/') : null;

        private static string FishTimes(string[] f)
        {
            var times = ArgUtility.SplitBySpace(ArgUtility.Get(f, 5) ?? "");
            var spans = new List<string>();
            for (int i = 0; i + 1 < times.Length; i += 2)
            {
                if (int.TryParse(times[i], out int a) && int.TryParse(times[i + 1], out int b))
                    spans.Add(a <= 600 && b >= 2600 ? Tr.T("Any time") : $"{Game1.getTimeOfDayString(a)} - {Game1.getTimeOfDayString(b)}");
            }
            return string.Join(", ", spans);
        }

        private static string FishWeather(string[] f)
            => ArgUtility.Get(f, 7) switch { "sunny" => Tr.T("sun"), "rainy" => Tr.T("rain"), _ => Tr.T("any weather") };

        /// <summary>How hard the catch is, in words: the number the game uses, and how the fish moves.</summary>
        internal static string FishDifficulty(string[] f)
        {
            if (!int.TryParse(ArgUtility.Get(f, 1), out int n))
                return "";
            string word = n < 30 ? Tr.T("Easy") : n < 55 ? Tr.T("Medium") : n < 80 ? Tr.T("Hard") : Tr.T("Very hard");
            string moves = ArgUtility.Get(f, 2) switch
            {
                "dart" => Tr.T("darts around"),
                "smooth" => Tr.T("moves smoothly"),
                "floater" => Tr.T("likes to rise"),
                "sinker" => Tr.T("likes to sink"),
                "mixed" => Tr.T("moves in every way"),
                _ => "",
            };
            return $"{word} ({n})" + (moves.Length > 0 ? $", {moves}" : "");
        }

        /// <summary>What makes this fish bite more often: distance from the shore, bait, tackle, level.</summary>
        internal static List<string> FishTips(Item fish, string[] f, SpawnFishData? spawn, int depth = -1)
        {
            var tips = new List<string>();
            int wanted = int.TryParse(ArgUtility.Get(f, 9), out int d) ? d : 0;
            wanted = Math.Max(wanted, spawn?.MinDistanceFromShore ?? 0);
            if (wanted > 1 && depth < wanted)
                tips.Add($"{Tr.T("Cast far out")}: {wanted}+ {Tr.T("tiles from land")}");
            if (spawn is { MaxDistanceFromShore: > -1 } && (depth < 0 || depth > spawn.MaxDistanceFromShore))
                tips.Add($"{Tr.T("Stay close to land")}: {spawn.MaxDistanceFromShore} {Tr.T("tiles at most")}");
            if (spawn?.RequireMagicBait == true)
                tips.Add(Tr.T("Needs Magic Bait"));
            else if (spawn?.IsBossFish != true)
                tips.Add(Tr.T("Targeted Bait made from this fish"));
            float chance = float.TryParse(ArgUtility.Get(f, 10), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float c) ? c : 1f;
            if (Math.Min(chance + Game1.player.FishingLevel / 50f, 0.9f) < 0.25f)
                tips.Add(Tr.T("Curiosity Lure on an Iridium Rod"));
            if (int.TryParse(ArgUtility.Get(f, 12), out int level) && Game1.player.FishingLevel < level)
                tips.Add($"{Tr.T("Needs fishing level")} {level}");
            else if (Game1.player.FishingLevel < 10)
                tips.Add(Tr.T("A higher fishing level"));
            return tips;
        }

        /************ everything else ************/

        /// <summary>The seeds that grow into the item, with their seasons.</summary>
        private static List<(string SeedId, CropData Data)> SeedsFor(Item item)
            => item.TypeDefinitionId != "(O)" ? new() : Game1.cropData
                .Where(p => p.Value?.HarvestItemId != null && ItemRegistry.QualifyItemId(p.Value.HarvestItemId) == item.QualifiedItemId)
                .Select(p => ("(O)" + p.Key, p.Value)).ToList();

        private static List<(string SaplingId, FruitTreeData Data)> SaplingsFor(Item item)
            => item.TypeDefinitionId != "(O)" ? new() : Game1.fruitTreeData
                .Where(p => p.Value?.Fruit != null && p.Value.Fruit.Any(f => f.ItemId != null && ItemRegistry.QualifyItemId(f.ItemId) == item.QualifiedItemId))
                .Select(p => ("(O)" + p.Key, p.Value)).ToList();

        /// <summary>Where the item lies on the ground: "Spring: Pelican Town, Mountain".</summary>
        private static List<string> ForageText(Item item)
        {
            var bySeason = new Dictionary<string, List<string>>();
            foreach (var (key, location) in DataLoader.Locations(Game1.content))
            {
                if (location?.Forage == null || key == "Default")
                    continue;
                foreach (var spawn in location.Forage)
                {
                    if (spawn == null || !(spawn.ItemId == item.QualifiedItemId || spawn.ItemId == item.ItemId || (spawn.RandomItemId?.Contains(item.QualifiedItemId) ?? false)))
                        continue;
                    string season = SeasonsText(SeasonsOf(spawn.Season, spawn.Condition));
                    if (season.Length == 0)
                        season = Tr.T("All year");
                    if (!bySeason.TryGetValue(season, out var list))
                        bySeason[season] = list = new List<string>();
                    string name = LocationTitle(key, location);
                    if (!list.Contains(name))
                        list.Add(name);
                }
            }
            return bySeason.Select(p => $"{p.Key}: {string.Join(", ", p.Value.Take(5))}" + (p.Value.Count > 5 ? $" +{p.Value.Count - 5}" : "")).ToList();
        }

        /// <summary>The farm animals that give the item.</summary>
        private static List<string> AnimalsGiving(Item item)
            => item.TypeDefinitionId != "(O)" ? new() : Game1.farmAnimalData.Values
                .Where(a => a != null && (a.ProduceItemIds ?? new()).Concat(a.DeluxeProduceItemIds ?? new()).Any(p => p.ItemId != null && ItemRegistry.QualifyItemId(p.ItemId) == item.QualifiedItemId))
                .Select(a =>
                {
                    try
                    {
                        return TokenParser.ParseText(a.DisplayName);
                    }
                    catch
                    {
                        return "";
                    }
                }).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();

        /// <summary>The game writes flavoured goods (Wine, Jelly, Roe...) as FLAVORED_ITEM queries; these are the items they become.</summary>
        private static readonly Dictionary<string, string> FlavoredIds = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Wine"] = "(O)348", ["Jelly"] = "(O)344", ["Pickle"] = "(O)342", ["Juice"] = "(O)350", ["Roe"] = "(O)812", ["AgedRoe"] = "(O)447",
            ["Honey"] = "(O)340", ["Bait"] = "(O)SpecificBait", ["DriedFruit"] = "(O)DriedFruit", ["DriedMushroom"] = "(O)DriedMushrooms", ["SmokedFish"] = "(O)SmokedFish",
        };

        private static bool OutputIs(MachineItemOutput output, Item item)
        {
            bool Same(string? id)
            {
                if (string.IsNullOrWhiteSpace(id))
                    return false;
                if (id.StartsWith("FLAVORED_ITEM ", StringComparison.OrdinalIgnoreCase))
                    return FlavoredIds.TryGetValue(ArgUtility.SplitBySpaceAndGet(id, 1) ?? "", out string? real) && real == item.QualifiedItemId;
                return !id.Contains(' ') && ItemRegistry.QualifyItemId(id) == item.QualifiedItemId;
            }
            return Same(output.ItemId) || (output.RandomItemId?.Any(Same) ?? false);
        }

        /// <summary>Tags that stand for a whole kind of item, in plain words.</summary>
        private static readonly Dictionary<string, string> KindTags = new()
        {
            ["category_vegetable"] = "Any vegetable",
            ["category_fruits"] = "Any fruit",
            ["category_greens"] = "Any forage",
            ["category_flowers"] = "Any flower",
            ["category_fish"] = "Any fish",
            ["category_egg"] = "Any egg",
            ["category_milk"] = "Any milk",
            ["category_seeds"] = "Any seeds",
            ["category_gem"] = "Any gem",
            ["category_minerals"] = "Any mineral",
            ["edible_mushroom"] = "Any edible mushroom",
        };

        /// <summary>A machine that makes the item, and what it takes: one entry per ingredient, plus anything used up along with it (coal).</summary>
        private sealed record MadeBy(string MachineId, List<LookupChip> From, List<LookupChip> Also);

        private static List<MadeBy> MachinesMaking(Item item)
        {
            var result = new List<MadeBy>();
            string? flavour = (item as SObject)?.preservedParentSheetIndex.Value;
            foreach (var (machineId, machine) in DataLoader.Machines(Game1.content))
            {
                if (machine?.OutputRules == null)
                    continue;
                var from = new List<LookupChip>();
                void Take(LookupChip? chip)
                {
                    if (chip != null && from.All(c => c.Name != chip.Name))
                        from.Add(chip);
                }
                foreach (var rule in machine.OutputRules)
                {
                    if (rule?.OutputItem == null)
                        continue;
                    // the Seed Maker's rules are code: seeds come from the crop they grow into
                    if (rule.OutputItem.Any(o => o.OutputMethod?.Contains("OutputSeedMaker") == true) && Game1.cropData.TryGetValue(item.ItemId, out var seedOf) && item.TypeDefinitionId == "(O)")
                    {
                        Take(ItemChip(seedOf.HarvestItemId));
                        continue;
                    }
                    if (rule.Triggers == null || !rule.OutputItem.Any(o => OutputIs(o, item)))
                        continue;
                    foreach (var trigger in rule.Triggers)
                    {
                        if (!trigger.Trigger.HasFlag(MachineOutputTrigger.ItemPlacedInMachine))
                            continue;
                        string count = trigger.RequiredCount > 1 ? $" x{trigger.RequiredCount}" : "";
                        LookupChip? Counted(LookupChip? chip) => chip == null ? null : chip with { Name = chip.Name + count };
                        if (!string.IsNullOrWhiteSpace(trigger.RequiredItemId))
                        {
                            Take(Counted(ItemChip(trigger.RequiredItemId)));
                            continue;
                        }
                        var tags = trigger.RequiredTags?.Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
                        if (tags == null || tags.All(t => t.StartsWith('!')))
                            continue;
                        // Ancient Fruit Wine: the fruit itself
                        if (!string.IsNullOrEmpty(flavour) && flavour != "-1" && ItemChip("(O)" + flavour) is { } own)
                        {
                            Take(Counted(own));
                            continue;
                        }
                        string? kind = tags.FirstOrDefault(KindTags.ContainsKey);
                        if (kind != null)
                        {
                            Take(new LookupChip(Tr.T(KindTags[kind]) + count));
                            continue;
                        }
                        foreach (string id in ItemsWithTags(tags))
                            Take(Counted(ItemChip(id)));
                    }
                }
                if (from.Count == 0)
                    continue;
                var also = (machine.AdditionalConsumedItems ?? new())
                    .Select(a => ItemChip(a.ItemId) is { } chip ? chip with { Name = $"+ {chip.Name}" + (a.RequiredCount > 1 ? $" x{a.RequiredCount}" : "") } : null)
                    .Where(c => c != null).Select(c => c!).ToList();
                result.Add(new MadeBy(machineId, from, also));
            }
            return result;
        }

        private static readonly Dictionary<string, List<string>> tagItems = new();

        /// <summary>Every object with all of these tags (kept, since a full search reads every object).</summary>
        private static List<string> ItemsWithTags(List<string> tags)
        {
            string key = string.Join(",", tags);
            if (tagItems.TryGetValue(key, out var cached))
                return cached;
            var found = new List<string>();
            foreach (string id in Game1.objectData.Keys)
            {
                try
                {
                    if (tags.All(t => t.StartsWith('!') ? !ItemContextTagManager.DoesTagMatch(t[1..], ItemContextTagManager.GetBaseContextTags("(O)" + id)) : ItemContextTagManager.DoesTagMatch(t, ItemContextTagManager.GetBaseContextTags("(O)" + id))))
                        found.Add("(O)" + id);
                }
                catch
                {
                    // modded object with broken tags
                }
            }
            return tagItems[key] = found;
        }

        /************ recipes ************/

        /// <summary>The five mastery rewards that teach recipes; the game keeps these in code.</summary>
        private static readonly Dictionary<string, string> MasteryRecipes = new()
        {
            ["Statue Of Blessings"] = "Farming", ["Heavy Furnace"] = "Mining", ["Statue Of The Dwarf King"] = "Mining", ["Mystic Tree Seed"] = "Foraging",
            ["Treasure Totem"] = "Foraging", ["Challenge Bait"] = "Fishing", ["Anvil"] = "Combat", ["Mini-Forge"] = "Combat",
        };

        /// <summary>Every way the game's data gives to learn a recipe: levels, letters from friends, the TV, shops, mail, events and mastery.</summary>
        internal static List<string> RecipeSources(string name, bool cooking)
        {
            var found = new List<string>();
            void Add(string text)
            {
                if (!found.Contains(text))
                    found.Add(text);
            }

            var all = cooking ? CraftingRecipe.cookingRecipes : CraftingRecipe.craftingRecipes;
            string[] fields = all.TryGetValue(name, out string? raw) ? raw.Split('/') : Array.Empty<string>();
            string[] rule = ArgUtility.SplitBySpace(ArgUtility.Get(fields, cooking ? 3 : 4) ?? "");
            if (rule.Length >= 3 && rule[0] == "f" && int.TryParse(rule[2], out int hearts))
                Add($"{Tr.T("In a letter from")} {Game1.getCharacterFromName(rule[1])?.displayName ?? rule[1]}, {hearts} {Tr.T("hearts")}");
            else if (rule.Length >= 2)
            {
                int at = rule[0] == "s" ? 1 : 0;
                int skill = rule.Length > at + 1 ? Farmer.getSkillNumberFromName(rule[at]) : -1;
                if (skill >= 0 && int.TryParse(rule[at + 1], out int level))
                    Add($"{Farmer.getSkillDisplayNameFromIndex(skill)}, {Tr.T("level")} {level}");
            }

            if (!cooking && MasteryRecipes.TryGetValue(name, out string? mastery))
                Add($"{Tr.T("Mastery")}: {Farmer.getSkillDisplayNameFromIndex(Farmer.getSkillNumberFromName(mastery))}");

            if (cooking)
            {
                foreach (var (week, show) in DataLoader.Tv_CookingChannel(Game1.content))
                {
                    if (show.Split('/')[0] != name || !int.TryParse(week, out int n) || n < 1)
                        continue;
                    int day = n * 7 - 1; // the show runs every Sunday, starting in the first week
                    Add($"{Tr.T("The Queen of Sauce on TV")}: {Utility.getSeasonNameFromNumber(day / 28 % 4)} {day % 28 + 1}, {Tr.T("year")} {day / 112 + 1} ({Tr.T("again every two years, reruns on Wednesdays")})");
                }
            }

            string? product = null;
            try
            {
                product = new CraftingRecipe(name, cooking).createItem()?.QualifiedItemId;
            }
            catch
            {
                // broken modded recipe
            }
            foreach (var (shopId, shop) in DataLoader.Shops(Game1.content))
            {
                foreach (var sale in shop?.Items ?? new())
                {
                    if (sale is not { IsRecipe: true } || string.IsNullOrWhiteSpace(sale.ItemId))
                        continue;
                    if (sale.ObjectInternalName != name && (product == null || ItemRegistry.QualifyItemId(sale.ItemId) != product))
                        continue;
                    string? owner = shop!.Owners?.Select(o => o.Name).FirstOrDefault(o => o != null && Game1.getCharacterFromName(o) != null);
                    string seller = owner != null ? Game1.getCharacterFromName(owner)!.displayName : TeleportFeatures.Prettify(shopId);
                    string price = sale.TradeItemId != null && ItemRegistry.GetData(sale.TradeItemId) is { } trade ? $"{Math.Max(1, sale.TradeItemAmount)} {trade.DisplayName}" : sale.Price > 0 ? $"{sale.Price:N0}g" : "";
                    Add($"{Tr.T("Sold by")} {seller}" + (price.Length > 0 ? $" ({price})" : ""));
                }
            }

            string kind = cooking ? "cookingRecipe" : "craftingRecipe";
            string mailName = Regex.Escape(name).Replace("\\ ", "[ _]");
            var inMail = new Regex($@"%item {kind} {mailName}\s*%%", RegexOptions.IgnoreCase);
            if (rule.FirstOrDefault() != "f" && DataLoader.Mail(Game1.content).Values.Any(m => m != null && inMail.IsMatch(m)))
                Add(Tr.T("In a letter"));

            var inEvent = new Regex($@"add{(cooking ? "Cooking" : "Crafting")}Recipe ""?{Regex.Escape(name)}""?\s*(/|$)", RegexOptions.IgnoreCase);
            foreach (var location in Game1.locations)
            {
                try
                {
                    if (location.TryGetLocationEvents(out _, out var events) && events != null && events.Values.Any(e => e != null && inEvent.IsMatch(e)))
                        Add($"{Tr.T("In an event at")} {location.DisplayName}");
                }
                catch
                {
                    // modded location with broken event data
                }
            }
            return found;
        }

        /************ bundle items ************/

        private static Item? BundleHovered(JunimoNoteMenu note)
        {
            if (!note.specificBundlePage && !Game1.player.hasOrWillReceiveMail("canReadJunimoText"))
                return null;
            int mx = Game1.getMouseX(ui_scale: true), my = Game1.getMouseY(ui_scale: true);
            return note.specificBundlePage ? note.ingredientList.FirstOrDefault(i => i.bounds.Contains(mx, my))?.item : null;
        }

        private string? sourceCardItem;
        private List<CardLine> sourceCard = new();

        private void DrawSourceCard(SpriteBatch b, Item item, IClickableMenu menu)
        {
            string key = item.QualifiedItemId + "#" + (item as SObject)?.preservedParentSheetIndex.Value;
            if (this.sourceCardItem != key)
            {
                this.sourceCardItem = key;
                this.sourceCard = SourceLines(item);
            }
            if (this.sourceCard.Count == 0)
                return;
            DrawCard(b, this.sourceCard);
            menu.drawMouse(b);
        }

        /// <summary>Where the item comes from, as card lines.</summary>
        private static List<CardLine> SourceLines(Item item)
        {
            var lines = new List<CardLine>();
            void Add(string icon, string text, Color color)
            {
                if (string.IsNullOrWhiteSpace(text))
                    return;
                bool first = true;
                foreach (string part in Game1.parseText(text, Game1.smallFont, 520).Split('\n'))
                {
                    lines.Add(new CardLine(first ? icon : "", part.TrimEnd('\r'), color));
                    first = false;
                }
            }

            var fish = FishFields(item.ItemId);
            if (fish != null && item.TypeDefinitionId == "(O)")
            {
                if (ArgUtility.Get(fish, 1) == "trap")
                    Add("fish", Tr.T("In a crab pot") + " · " + (ArgUtility.Get(fish, 4) == "ocean" ? Tr.T("sea water") : Tr.T("fresh water")), ShipColor);
                else
                {
                    var places = FishPlaces(item);
                    Add("season", FishSeasons(places), SeedColor);
                    Add("time", $"{FishTimes(fish)} · {FishWeather(fish)}", PriceColor);
                    Add("pin", PlacesText(item, places, 5), ShipColor);
                }
                return lines;
            }

            foreach (var (seed, data) in SeedsFor(item).Take(2))
                Add(IconOr("seedbag", "sprout"), $"{ItemRegistry.GetData(seed)?.DisplayName}: {SeasonsText(data.Seasons)}", SeedColor);
            foreach (var (sapling, data) in SaplingsFor(item).Take(2))
                Add("treeinfo", $"{ItemRegistry.GetData(sapling)?.DisplayName}: {SeasonsText(data.Seasons)}", SeedColor);
            foreach (string wild in ForageText(item))
                Add("leaf", $"{Tr.T("Wild")}, {wild}", SeedColor);
            var animals = AnimalsGiving(item);
            if (animals.Count > 0)
                Add("animals", $"{Tr.T("From")}: {string.Join(", ", animals.Take(4))}", MuseumColor);
            foreach (var made in MachinesMaking(item).Take(3))
                Add("machines", $"{ItemRegistry.GetData(made.MachineId)?.DisplayName}: {string.Join(", ", made.From.Take(4).Select(c => c.Name))}" + (made.From.Count > 4 ? $" +{made.From.Count - 4}" : ""), ArtisanColor);
            if (lines.Count == 0)
            {
                foreach (bool cooking in new[] { true, false })
                {
                    foreach (string name in (cooking ? CraftingRecipe.cookingRecipes : CraftingRecipe.craftingRecipes).Keys)
                    {
                        try
                        {
                            var recipe = new CraftingRecipe(name, cooking);
                            if (!recipe.itemToProduce.Any(id => (recipe.bigCraftable ? "(BC)" + id : ItemRegistry.QualifyItemId(id)) == item.QualifiedItemId))
                                continue;
                            Add(cooking ? "cookpot" : "chestcraft", $"{Tr.T("Made from")}: {string.Join(", ", recipe.recipeList.Select(r => recipe.getNameFromIndex(r.Key) + (r.Value > 1 ? $" x{r.Value}" : "")))}", PriceColor);
                            break;
                        }
                        catch
                        {
                            // broken modded recipe
                        }
                    }
                }
            }
            if (lines.Count == 0)
                Add("info", item.getDescription()?.Replace("\n", " ").Trim() ?? "", Game1.textColor);
            return lines;
        }
    }
}
