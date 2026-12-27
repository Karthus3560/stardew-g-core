using ValleyTools.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.GameData.Locations;
using StardewValley.ItemTypeDefinitions;
using StardewValley.Locations;
using StardewValley.TokenizableStrings;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>A fish that can bite in the planned season.</summary>
    internal sealed class MissingFish
    {
        public ParsedItemData Data = null!;
        public readonly List<string> Places = new();
        /// <summary>Start/end pairs from Data/Fish (empty = any time).</summary>
        public int[] Times = Array.Empty<int>();
        /// <summary>"sunny", "rainy" or "both".</summary>
        public string Weather = "both";
        /// <summary>A spawn rule asks for rain (e.g. a WEATHER query).</summary>
        public bool RainByRule;
        /// <summary>Fishing level from Data/Fish.</summary>
        public int DataLevel;
        /// <summary>Lowest level any spawn rule asks for.</summary>
        public int SpawnLevel = int.MaxValue;
        public int Difficulty;
        /// <summary>At least one spawn rule lets the Training Rod catch it.</summary>
        public bool TrainingRodOk;
        /// <summary>Every spawn rule needs Magic Bait.</summary>
        public bool NeedsMagicBait = true;

        public int Level => Math.Max(this.DataLevel, this.SpawnLevel == int.MaxValue ? 0 : this.SpawnLevel);
    }

    internal sealed class MissingCrop
    {
        public ParsedItemData Seed = null!;
        public ParsedItemData Harvest = null!;
        public int GrowDays;
        public int RegrowDays;
        /// <summary>Also grows in the season after, so it won't die at the season change.</summary>
        public bool Continues;
        /// <summary>Shops selling the seed in the planned season.</summary>
        public readonly List<string> SoldAt = new();
        /// <summary>Shops that sell it in some other season or under other conditions.</summary>
        public readonly List<string> SoldElsewhen = new();
    }

    internal sealed class MissingForage
    {
        public ParsedItemData Data = null!;
        public readonly List<string> Places = new();
    }

    internal sealed class MissingBirthday
    {
        public string Name = "";
        public string DisplayName = "";
        public int Day;
    }

    internal sealed class MissingFestival
    {
        public string Name = "";
        public int Start;
        public int End;
        public bool Locked;
    }

    /// <summary>
    /// Everything the planner page lists for one season, read from the game data (modded content included).
    /// Built once per day and season choice; player progress (caught, shipped...) is checked when the rows are built.
    /// </summary>
    internal sealed class MissingCatalog
    {
        /// <summary>Queries that describe *when* (time, weather, day) or roll dice: not used to decide *whether*.</summary>
        private static readonly HashSet<string> WhenKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "DAY_OF_MONTH", "DAY_OF_WEEK", "DAYS_PLAYED", "LOCATION_SEASON", "SEASON", "SEASON_DAY", "WEATHER", "LOCATION_WEATHER", "TIME",
            "RANDOM", "SYNCED_RANDOM", "SYNCED_CHOICE", "SYNCED_SUMMER_RAIN_RANDOM", "SYNCED_DAY_RANDOM",
            "IS_FESTIVAL_DAY", "IS_PASSIVE_FESTIVAL_OPEN", "IS_PASSIVE_FESTIVAL_TODAY",
        };

        /// <summary>Trash, seaweed and algae.</summary>
        private static readonly HashSet<string> NotFish = new() { "152", "153", "157", "167", "168", "169", "170", "171", "172" };

        /// <summary>Wild/mixed seeds: their harvest is random, so they're left out.</summary>
        private static readonly HashSet<string> MixedSeeds = new() { "495", "496", "497", "498", "770", "MixedFlowerSeeds" };

        /// <summary>Locations without a game location object (generated or temporary maps).</summary>
        private static readonly Dictionary<string, string> PlaceNames = new()
        {
            ["UndergroundMine"] = "The Mines",
            ["Submarine"] = "Night Market submarine",
            ["BeachNightMarket"] = "Night Market",
            ["DesertFestival"] = "Desert Festival",
        };

        /// <summary>Festival maps that only exist in one season.</summary>
        private static readonly Dictionary<string, Season> OnlyIn = new()
        {
            ["Submarine"] = Season.Winter,
            ["BeachNightMarket"] = Season.Winter,
            ["DesertFestival"] = Season.Spring,
        };

        private static readonly Dictionary<string, string> ShopNames = new()
        {
            ["SeedShop"] = "Pierre's",
            ["Joja"] = "JojaMart",
            ["Sandy"] = "the Oasis",
            ["Traveler"] = "the Traveling Cart",
            ["IslandTrade"] = "the Island Trader",
            ["DesertTrade"] = "the Desert Trader",
            ["FishShop"] = "Willy's",
            ["AnimalShop"] = "Marnie's",
            ["Raccoon"] = "the Raccoon",
            ["Dwarf"] = "the Dwarf",
            ["VolcanoShop"] = "the Volcano shop",
            ["Krobus"] = "Krobus",
            ["Saloon"] = "the Saloon",
        };

        public Season Season { get; private set; }
        public bool ThisSeason { get; private set; }
        /// <summary>Last day a crop planted today (or on day 1 next season) can still be planted for.</summary>
        public int DaysLeft { get; private set; }

        public readonly List<MissingFish> Fish = new();
        public readonly List<MissingCrop> Crops = new();
        public readonly List<MissingForage> Forage = new();
        public readonly List<MissingBirthday> Birthdays = new();
        public readonly List<MissingFestival> Festivals = new();

        /// <summary>Qualified item id to a short "how to get it" line for every seasonal item above.</summary>
        public readonly Dictionary<string, string> Seasonal = new();

        /// <summary>Qualified ids of museum artifacts and minerals.</summary>
        public readonly List<string> Artifacts = new();
        public readonly List<string> Minerals = new();
        /// <summary>Unqualified ids that count for the shipping collection.</summary>
        public readonly List<string> Shippable = new();

        public static Season Next(Season s) => (Season)(((int)s + 1) % 4);

        public static string SeasonName(Season s)
        {
            string name = Utility.getSeasonNameFromNumber((int)s);
            return string.IsNullOrWhiteSpace(name) ? s.ToString() : name;
        }

        public static MissingCatalog Create(Season season, bool thisSeason)
        {
            var catalog = new MissingCatalog
            {
                Season = season,
                ThisSeason = thisSeason,
                DaysLeft = thisSeason ? Math.Max(0, 28 - Game1.dayOfMonth) : 27,
            };
            catalog.Step("fish", catalog.ReadFish);
            catalog.Step("crops", catalog.ReadCrops);
            catalog.Step("forage", catalog.ReadForage);
            catalog.Step("birthdays", catalog.ReadBirthdays);
            catalog.Step("festivals", catalog.ReadFestivals);
            catalog.Step("collections", catalog.ReadCollections);
            return catalog;
        }

        private void Step(string what, Action read)
        {
            try
            {
                read();
            }
            catch (Exception ex)
            {
                ModEntry.Instance.LogOnce("missing-" + what, $"Season planner couldn't read the {what}: {ex.Message}", LogLevel.Trace);
            }
        }

        /************ locations ************/

        /// <summary>Every Data/Locations entry that applies to this save, with its location (null for generated maps) and name.</summary>
        private static IEnumerable<(string Key, LocationData Data, GameLocation? Location, string Place)> Locations()
        {
            var farmData = GameLocation.GetData("Farm");
            foreach (var pair in Game1.locationData)
            {
                string key = pair.Key;
                var data = pair.Value;
                if (data == null || key == "Default" || key == "Temp" || key == "fishingGame")
                    continue;
                GameLocation? location;
                if (key.StartsWith("Farm_", StringComparison.Ordinal))
                {
                    if (!ReferenceEquals(data, farmData))
                        continue;
                    location = Game1.getFarm();
                }
                else
                    location = Game1.getLocationFromName(key);
                yield return (key, data, location, PlaceName(key, data, location));
            }
        }

        private static string PlaceName(string key, LocationData data, GameLocation? location)
        {
            if (PlaceNames.TryGetValue(key, out string? known))
                return known;
            try
            {
                if (!string.IsNullOrWhiteSpace(data.DisplayName))
                {
                    string parsed = TokenParser.ParseText(data.DisplayName);
                    if (!string.IsNullOrWhiteSpace(parsed))
                        return parsed;
                }
                if (location != null && !string.IsNullOrWhiteSpace(location.DisplayName))
                    return location.DisplayName;
            }
            catch
            {
                // fall back to the key
            }
            return Regex.Replace(key, "(?<=[a-z])(?=[A-Z0-9])", " ");
        }

        /// <summary>The season a location has when the world is in <paramref name="season"/> (Ginger Island is always summer, etc.).</summary>
        private static Season LocationSeason(GameLocation? location, Season season)
        {
            if (location == null)
                return season;
            try
            {
                string[] parts = location.GetMapPropertySplitBySpaces("SeasonOverride");
                if (parts.Length > 0 && Enum.TryParse(parts[0], true, out Season fixedSeason))
                    return fixedSeason;
            }
            catch
            {
                // no map loaded
            }
            return season;
        }

        /************ conditions ************/

        /// <summary>Check the SEASON / LOCATION_SEASON / passive festival parts of a condition against the planned season.</summary>
        private static bool SeasonAllows(string? condition, Season worldSeason, Season locationSeason)
        {
            if (string.IsNullOrWhiteSpace(condition))
                return true;
            foreach (var query in GameStateQuery.Parse(condition))
            {
                if (query.Error != null || query.Query == null || query.Query.Length == 0)
                    continue;
                string key = query.Query[0];
                int first;
                Season season;
                if (key.Equals("SEASON", StringComparison.OrdinalIgnoreCase))
                {
                    first = 1;
                    season = worldSeason;
                }
                else if (key.Equals("LOCATION_SEASON", StringComparison.OrdinalIgnoreCase))
                {
                    first = 2;
                    season = locationSeason;
                }
                else if (key.Equals("IS_PASSIVE_FESTIVAL_OPEN", StringComparison.OrdinalIgnoreCase) || key.Equals("IS_PASSIVE_FESTIVAL_TODAY", StringComparison.OrdinalIgnoreCase))
                {
                    // SquidFest, Trout Derby...: only in that festival's season
                    if (!query.Negated && query.Query.Length > 1 && DataLoader.PassiveFestivals(Game1.content).TryGetValue(query.Query[1], out var festival)
                        && festival != null && festival.Season != worldSeason)
                        return false;
                    continue;
                }
                else
                    continue;
                string want = Utility.getSeasonKey(season);
                bool match = false;
                for (int i = first; i < query.Query.Length; i++)
                {
                    if (query.Query[i].Equals(want, StringComparison.OrdinalIgnoreCase))
                    {
                        match = true;
                        break;
                    }
                }
                if (match == query.Negated)
                    return false;
            }
            return true;
        }

        private static bool HasSeasonQuery(string? condition)
        {
            if (string.IsNullOrWhiteSpace(condition))
                return false;
            return GameStateQuery.Parse(condition).Any(q => q.Error == null && q.Query?.Length > 0
                && (q.Query[0].Equals("SEASON", StringComparison.OrdinalIgnoreCase) || q.Query[0].Equals("LOCATION_SEASON", StringComparison.OrdinalIgnoreCase)));
        }

        /// <summary>A condition asks for rain (WEATHER ... Rain).</summary>
        private static bool AsksForRain(string? condition)
        {
            if (string.IsNullOrWhiteSpace(condition))
                return false;
            return GameStateQuery.Parse(condition).Any(q => q.Error == null && !q.Negated && q.Query?.Length > 2
                && (q.Query[0].Equals("WEATHER", StringComparison.OrdinalIgnoreCase) || q.Query[0].Equals("LOCATION_WEATHER", StringComparison.OrdinalIgnoreCase))
                && q.Query.Skip(2).Any(w => w.Equals("Rain", StringComparison.OrdinalIgnoreCase) || w.Equals("Storm", StringComparison.OrdinalIgnoreCase))
                && !q.Query.Skip(2).Any(w => w.Equals("Sun", StringComparison.OrdinalIgnoreCase)));
        }

        /// <summary>Everything except time, weather, season and dice (e.g. a special order or a mail flag).</summary>
        private static bool OtherPartsAllow(string? condition, GameLocation? location)
        {
            if (string.IsNullOrWhiteSpace(condition))
                return true;
            try
            {
                return GameStateQuery.CheckConditions(condition, location, null, null, null, null, WhenKeys);
            }
            catch
            {
                return true;
            }
        }

        private static IEnumerable<string> DirectIds(GenericSpawnItemDataLike spawn)
        {
            if (!string.IsNullOrWhiteSpace(spawn.ItemId))
                yield return spawn.ItemId.Trim();
            if (spawn.RandomItemId != null)
            {
                foreach (string id in spawn.RandomItemId)
                {
                    if (!string.IsNullOrWhiteSpace(id))
                        yield return id.Trim();
                }
            }
        }

        /// <summary>The two id fields every spawn/shop entry has (item queries with spaces are skipped by the callers).</summary>
        private readonly record struct GenericSpawnItemDataLike(string? ItemId, List<string>? RandomItemId);

        /************ fish ************/

        private void ReadFish()
        {
            var fishData = DataLoader.Fish(Game1.content);
            var byId = new Dictionary<string, MissingFish>();

            foreach (var (key, data, location, place) in Locations())
            {
                if (data.Fish == null || data.Fish.Count == 0)
                    continue;
                if (location == null && !PlaceNames.ContainsKey(key))
                    continue;
                if (OnlyIn.TryGetValue(key, out Season only) && only != this.Season)
                    continue;
                Season here = LocationSeason(location, this.Season);
                foreach (var spawn in data.Fish)
                {
                    if (spawn == null || (spawn.Season.HasValue && spawn.Season.Value != here))
                        continue;
                    if (!SeasonAllows(spawn.Condition, this.Season, here) || !OtherPartsAllow(spawn.Condition, location ?? Game1.currentLocation))
                        continue;
                    foreach (string raw in DirectIds(new(spawn.ItemId, spawn.RandomItemId)))
                    {
                        if (raw.Contains(' '))
                            continue; // item queries (another location's fish, secret notes...)
                        var item = ItemRegistry.GetData(raw);
                        if (item == null || item.IsErrorItem || item.GetItemTypeId() != "(O)" || item.Category != SObject.FishCategory || NotFish.Contains(item.ItemId))
                            continue;
                        if (!fishData.TryGetValue(item.ItemId, out string? rawFish))
                            continue;
                        string[] fields = rawFish.Split('/');
                        if (ArgUtility.Get(fields, 1) == "trap")
                            continue; // crab pot catches

                        if (!byId.TryGetValue(item.QualifiedItemId, out var fish))
                        {
                            fish = NewFish(item, fields);
                            fish.RainByRule = true;
                            byId[item.QualifiedItemId] = fish;
                            this.Fish.Add(fish);
                        }
                        if (!fish.Places.Contains(place))
                            fish.Places.Add(place);
                        fish.SpawnLevel = Math.Min(fish.SpawnLevel, spawn.MinFishingLevel);
                        fish.NeedsMagicBait &= spawn.RequireMagicBait;
                        fish.TrainingRodOk |= spawn.CanUseTrainingRod ?? fish.Difficulty < 50;
                        fish.RainByRule &= AsksForRain(spawn.Condition);
                    }
                }
            }

            // the mines pick their fish in code, by floor
            foreach (var (id, where) in new[] { ("(O)158", "The Mines, floor 20"), ("(O)161", "The Mines, floor 60"), ("(O)162", "The Mines, floor 100") })
            {
                var item = ItemRegistry.GetData(id);
                if (item == null || !fishData.TryGetValue(item.ItemId, out string? rawFish))
                    continue;
                if (byId.TryGetValue(id, out var known))
                {
                    known.Places.Add(where);
                    known.SpawnLevel = 0;
                    known.NeedsMagicBait = false;
                    known.RainByRule = false;
                    continue;
                }
                var fish = NewFish(item, rawFish.Split('/'));
                fish.Places.Add(where);
                fish.NeedsMagicBait = false;
                fish.SpawnLevel = 0;
                fish.TrainingRodOk = fish.Difficulty < 50;
                byId[id] = fish;
                this.Fish.Add(fish);
            }

            foreach (var fish in this.Fish)
                this.AddSeasonal(fish.Data.QualifiedItemId, "Fish: " + JoinPlaces(fish.Places, 2));
        }

        private static MissingFish NewFish(ParsedItemData item, string[] fields)
        {
            var fish = new MissingFish
            {
                Data = item,
                Weather = ArgUtility.Get(fields, 7) ?? "both",
                DataLevel = int.TryParse(ArgUtility.Get(fields, 12), out int level) ? level : 0,
                Difficulty = int.TryParse(ArgUtility.Get(fields, 1), out int difficulty) ? difficulty : 0,
            };
            var times = new List<int>();
            string[] spans = ArgUtility.SplitBySpace(ArgUtility.Get(fields, 5) ?? "");
            for (int i = 0; i + 1 < spans.Length; i += 2)
            {
                if (int.TryParse(spans[i], out int start) && int.TryParse(spans[i + 1], out int end))
                {
                    times.Add(start);
                    times.Add(end);
                }
            }
            fish.Times = times.ToArray();
            return fish;
        }

        /************ crops ************/

        private void ReadCrops()
        {
            // seed id -> (shop, condition)
            var stock = new Dictionary<string, List<(string Shop, string? Condition)>>();
            foreach (var shop in DataLoader.Shops(Game1.content))
            {
                if (shop.Value?.Items == null)
                    continue;
                foreach (var entry in shop.Value.Items)
                {
                    if (entry == null || entry.IsRecipe)
                        continue;
                    foreach (string raw in DirectIds(new(entry.ItemId, entry.RandomItemId)))
                    {
                        if (raw.Contains(' '))
                            continue;
                        string id = ItemRegistry.QualifyItemId(raw) ?? raw;
                        if (!stock.TryGetValue(id, out var list))
                            stock[id] = list = new();
                        list.Add((shop.Key, entry.Condition));
                    }
                }
            }

            Season next = Next(this.Season);
            foreach (var pair in DataLoader.Crops(Game1.content))
            {
                var data = pair.Value;
                if (data?.Seasons == null || !data.Seasons.Contains(this.Season) || MixedSeeds.Contains(pair.Key) || string.IsNullOrWhiteSpace(data.HarvestItemId))
                    continue;
                var seed = ItemRegistry.GetData(pair.Key);
                var harvest = ItemRegistry.GetData(data.HarvestItemId);
                if (seed == null || harvest == null || seed.IsErrorItem || harvest.IsErrorItem)
                    continue;
                var crop = new MissingCrop
                {
                    Seed = seed,
                    Harvest = harvest,
                    GrowDays = data.DaysInPhase?.Sum() ?? 0,
                    RegrowDays = data.RegrowDays,
                    Continues = data.Seasons.Contains(next),
                };
                if (stock.TryGetValue(seed.QualifiedItemId, out var sellers))
                {
                    foreach (var (shop, condition) in sellers)
                    {
                        string name = ShopName(shop);
                        bool now = SeasonAllows(condition, this.Season, this.Season) && OtherPartsAllow(condition, null);
                        var target = now ? crop.SoldAt : crop.SoldElsewhen;
                        if (!target.Contains(name))
                            target.Add(name);
                    }
                    crop.SoldElsewhen.RemoveAll(crop.SoldAt.Contains);
                }
                this.Crops.Add(crop);
                this.AddSeasonal(harvest.QualifiedItemId, Tr.F($"Crop: {seed.DisplayName}, {crop.GrowDays} days"));
            }
        }

        private static string ShopName(string id)
        {
            if (ShopNames.TryGetValue(id, out string? name))
                return name;
            string text = id.StartsWith("Festival_", StringComparison.Ordinal) ? id["Festival_".Length..] : id;
            text = text.Replace('_', ' ');
            return Regex.Replace(text, "(?<=[a-z])(?=[A-Z])", " ");
        }

        /************ forage ************/

        private void ReadForage()
        {
            var byId = new Dictionary<string, MissingForage>();
            foreach (var (key, data, location, place) in Locations())
            {
                if (data.Forage == null || data.Forage.Count == 0)
                    continue;
                if (location == null && !PlaceNames.ContainsKey(key))
                    continue;
                if (OnlyIn.TryGetValue(key, out Season only) && only != this.Season)
                    continue;
                Season here = LocationSeason(location, this.Season);
                foreach (var spawn in data.Forage)
                {
                    // only seasonal forage: year-round finds aren't season goals
                    if (spawn == null || (!spawn.Season.HasValue && !HasSeasonQuery(spawn.Condition)))
                        continue;
                    if ((spawn.Season.HasValue && spawn.Season.Value != here) || !SeasonAllows(spawn.Condition, this.Season, here))
                        continue;
                    if (!OtherPartsAllow(spawn.Condition, location ?? Game1.currentLocation))
                        continue;
                    foreach (string raw in DirectIds(new(spawn.ItemId, spawn.RandomItemId)))
                    {
                        if (raw.Contains(' '))
                            continue;
                        var item = ItemRegistry.GetData(raw);
                        if (item == null || item.IsErrorItem || item.GetItemTypeId() != "(O)")
                            continue;
                        if (!byId.TryGetValue(item.QualifiedItemId, out var forage))
                        {
                            forage = new MissingForage { Data = item };
                            byId[item.QualifiedItemId] = forage;
                            this.Forage.Add(forage);
                        }
                        if (!forage.Places.Contains(place))
                            forage.Places.Add(place);
                    }
                }
            }
            foreach (var forage in this.Forage)
                this.AddSeasonal(forage.Data.QualifiedItemId, "Forage: " + JoinPlaces(forage.Places, 2));
        }

        /************ villagers and festivals ************/

        private void ReadBirthdays()
        {
            foreach (var pair in Game1.characterData)
            {
                var data = pair.Value;
                if (data?.BirthSeason != this.Season || data.BirthDay < 1 || data.BirthDay > 28)
                    continue;
                var npc = Game1.getCharacterFromName(pair.Key);
                if (npc == null || !npc.CanSocialize)
                    continue;
                this.Birthdays.Add(new MissingBirthday { Name = pair.Key, DisplayName = npc.displayName ?? pair.Key, Day = data.BirthDay });
            }
            this.Birthdays.Sort((a, b) => a.Day.CompareTo(b.Day));
        }

        private void ReadFestivals()
        {
            string prefix = Utility.getSeasonKey(this.Season);
            foreach (var pair in DataLoader.Festivals_FestivalDates(Game1.content))
            {
                if (!pair.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !int.TryParse(pair.Key[prefix.Length..], out int day))
                    continue;
                this.Festivals.Add(new MissingFestival { Name = pair.Value, Start = day, End = day });
            }
            foreach (var pair in DataLoader.PassiveFestivals(Game1.content))
            {
                var data = pair.Value;
                if (data == null || data.Season != this.Season)
                    continue;
                string name = pair.Key;
                try
                {
                    if (!string.IsNullOrWhiteSpace(data.DisplayName))
                        name = TokenParser.ParseText(data.DisplayName);
                }
                catch
                {
                    // keep the id
                }
                this.Festivals.Add(new MissingFestival
                {
                    Name = name,
                    Start = data.StartDay,
                    End = Math.Max(data.StartDay, data.EndDay),
                    Locked = !OtherPartsAllow(data.Condition, null),
                });
            }
            this.Festivals.Sort((a, b) => a.Start.CompareTo(b.Start));
        }

        /************ collections ************/

        private void ReadCollections()
        {
            foreach (var item in ItemRegistry.GetObjectTypeDefinition().GetAllData())
            {
                if (item == null || item.IsErrorItem)
                    continue;
                if (LibraryMuseum.IsItemSuitableForDonation(item.QualifiedItemId, checkDonatedItems: false))
                    (item.ObjectType == "Arch" ? this.Artifacts : this.Minerals).Add(item.QualifiedItemId);
                if (item.Category != -7 && item.Category != -2 && SObject.isPotentialBasicShipped(item.ItemId, item.Category, item.ObjectType))
                    this.Shippable.Add(item.ItemId);
            }
        }

        /************ helpers ************/

        private void AddSeasonal(string qualifiedId, string how)
        {
            if (!this.Seasonal.ContainsKey(qualifiedId))
                this.Seasonal[qualifiedId] = how;
        }

        public static string JoinPlaces(List<string> places, int max)
        {
            if (places.Count <= max)
                return string.Join(", ", places);
            return string.Join(", ", places.Take(max)) + Tr.F($" +{places.Count - max} more");
        }

        /// <summary>"6:00 am - 7:00 pm" style text for Data/Fish time spans.</summary>
        public static string TimeText(int[] times)
        {
            if (times.Length < 2)
                return Tr.T("any time");
            var parts = new List<string>();
            for (int i = 0; i + 1 < times.Length; i += 2)
            {
                if (times[i] <= 600 && times[i + 1] >= 2600)
                    return Tr.T("any time");
                parts.Add($"{Game1.getTimeOfDayString(times[i])}-{Game1.getTimeOfDayString(times[i + 1])}");
            }
            return string.Join(", ", parts);
        }
    }
}
