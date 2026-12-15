using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Tools;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>"What Am I Missing?": a season planner listing the fish, crops, forage, birthdays, festivals, bundle items, recipes and collections still open.</summary>
    internal sealed class MissingModule : FeatureModule
    {
        /// <summary>0 = this season, 1 = next season.</summary>
        private const string KeySeason = "missing.season";
        private const string KeyShowDone = "missing.showdone";
        /// <summary>The Fishing page's "Any fish, any time" setting.</summary>
        private const string KeyAnyFish = "fishing.anyseason";

        private static MissingCatalog? catalog;
        private static string catalogKey = "";

        public override string Id => "missing";
        public override string Name => "What Am I Missing?";
        public override string Icon => IconOr("missing", "search");
        public override bool TopTab => true;

        private static string IconOr(string wanted, string fallback)
            => Mod.Icons.ContainsKey(wanted) ? wanted : fallback;

        public override void DayStarted()
        {
            catalog = null;
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            if (!Context.IsWorldReady || Game1.player == null)
                return new MenuOption[] { new NoteOption("missing.noworld", "Load a save to see what's left to do this season.") };

            var rows = new List<MenuOption>();
            Season now = Game1.season;
            Season next = MissingCatalog.Next(now);
            rows.Add(new ChoiceOption(KeySeason, "Plan for",
                new[] { $"{MissingCatalog.SeasonName(now)} (now)", $"{MissingCatalog.SeasonName(next)} (next)" },
                () => Math.Clamp(Val(KeySeason), 0, 1),
                v => { Set(KeySeason, v); Mod.RebuildMenu(); })
            {
                Description = "Which season to list: what's left this season, or what to get ready for next season.",
                Keywords = "missing planner season next",
                Icon = "season",
            });
            rows.Add(new ToggleOption(KeyShowDone, "Show done items", () => On(KeyShowDone), v => { Set(KeyShowDone, v); Mod.RebuildMenu(); })
            {
                Description = "Also list the things you've already done (caught, shipped, gifted...), marked with a green check.",
                Keywords = "missing planner done completed hide",
                Icon = "eye",
            });

            MissingCatalog data;
            try
            {
                data = GetCatalog();
            }
            catch (Exception ex)
            {
                Monitor.Log($"Season planner failed to read the game data: {ex}", LogLevel.Warn);
                rows.Add(new NoteOption("missing.error", "Couldn't read the game data. See the SMAPI log."));
                return rows;
            }

            rows.Add(new NoteOption("missing.summary", data.ThisSeason
                ? $"{MissingCatalog.SeasonName(data.Season)} {Game1.dayOfMonth}, year {Game1.year}: {28 - Game1.dayOfMonth} days left this season."
                : $"Next season: {MissingCatalog.SeasonName(data.Season)}. Plan ahead so you're ready on day 1."));

            bool showDone = On(KeyShowDone);
            this.Section(rows, "fish", () => FishRows(data), (done, all) => $"Fish {done}/{all} caught", showDone, "No fish found for this season.",
                On(KeyAnyFish) ? "\"Any fish, any time\" is on: weather, time and season don't matter, every fish can bite." : null);
            this.Section(rows, "crops", () => CropRows(data), (done, all) => $"Crops {done}/{all} shipped", showDone, "No crops grow this season.",
                data.ThisSeason ? $"{data.DaysLeft} days left to plant. The Greenhouse and Ginger Island ignore seasons." : "Plant on day 1 and you have 27 days of growing.");
            this.Section(rows, "forage", () => ForageRows(data), (done, all) => $"Forage {done}/{all} shipped", showDone, "No seasonal forage this season.");
            this.Section(rows, "birthdays", () => BirthdayRows(data), (done, all) => $"Birthdays {done}/{all} done", showDone, "No birthdays this season.");
            this.Section(rows, "festivals", () => FestivalRows(data), (done, all) => $"Festivals {all - done} to come", showDone, "No festivals this season.");
            this.Section(rows, "bundles", () => BundleRows(data), (done, all) => $"Bundle items {all - done} needed", showDone, "No seasonal bundle items left.",
                BundlesClosedReason());
            this.Section(rows, "recipes", () => RecipeRows(data), (done, all) => $"Recipes {done}/{all} made", showDone, "No known recipes use this season's ingredients.");
            this.Section(rows, "collections", () => CollectionRows(data), (done, all) => $"Collections {done}/{all} complete", true, "");
            return rows;
        }

        /// <summary>Add a header with a count, then the rows (not done first; done ones only if asked).</summary>
        private void Section(List<MenuOption> rows, string id, Func<List<(MissingRow Row, bool Done, int Order)>> make, Func<int, int, string> header, bool showDone, string emptyText, string? note = null)
        {
            List<(MissingRow Row, bool Done, int Order)> items;
            try
            {
                items = make();
            }
            catch (Exception ex)
            {
                Mod.LogOnce("missing-rows-" + id, $"Season planner couldn't list the {id}: {ex.Message}", LogLevel.Trace);
                return;
            }

            int done = items.Count(i => i.Done);
            rows.Add(new HeaderOption(header(done, items.Count)));
            if (note != null)
                rows.Add(new NoteOption($"missing.{id}.note", note));
            if (items.Count == 0)
            {
                if (emptyText.Length > 0)
                    rows.Add(new NoteOption($"missing.{id}.empty", emptyText));
                return;
            }
            var shown = items
                .Where(i => showDone || !i.Done)
                .OrderBy(i => i.Done)
                .ThenBy(i => i.Order)
                .ThenBy(i => i.Row.Label, StringComparer.CurrentCultureIgnoreCase)
                .Select(i => i.Row)
                .ToList();
            if (shown.Count == 0)
                rows.Add(new NoteOption($"missing.{id}.alldone", "All done here. Turn on \"Show done items\" to see them."));
            rows.AddRange(shown);
        }

        private static MissingCatalog GetCatalog()
        {
            bool thisSeason = Val(KeySeason) == 0;
            Season season = thisSeason ? Game1.season : MissingCatalog.Next(Game1.season);
            string key = $"{Game1.uniqueIDForThisGame}/{Game1.Date.TotalDays}/{(int)season}/{thisSeason}";
            if (catalog == null || catalogKey != key)
            {
                catalog = MissingCatalog.Create(season, thisSeason);
                catalogKey = key;
            }
            return catalog;
        }

        /************ fish ************/

        private static List<(MissingRow, bool, int)> FishRows(MissingCatalog data)
        {
            var list = new List<(MissingRow, bool, int)>();
            var player = Game1.player;
            bool anyFish = On(KeyAnyFish);
            var rods = player.Items.OfType<FishingRod>().ToList();
            bool onlyTraining = rods.Count > 0 && rods.All(r => r.QualifiedItemId == "(T)TrainingRod");

            foreach (var fish in data.Fish)
            {
                bool caught = player.fishCaught.ContainsKey(fish.Data.QualifiedItemId);
                var blockers = new List<string>();
                if (player.FishingLevel < fish.Level)
                    blockers.Add($"needs fishing level {fish.Level}");
                if (rods.Count == 0)
                    blockers.Add("no fishing rod in your bag");
                else if (onlyTraining && !fish.TrainingRodOk)
                    blockers.Add("too hard for the Training Rod");
                if (fish.NeedsMagicBait && !anyFish)
                    blockers.Add("needs Magic Bait");

                string when = anyFish ? "any time" : WhenText(fish);
                string where = MissingCatalog.JoinPlaces(fish.Places, 2);
                string detail = $"{where} | {when}";
                if (blockers.Count > 0)
                    detail += " | " + string.Join(", ", blockers);
                string tip = $"Where: {string.Join(", ", fish.Places)}\nWhen: {when}\nDifficulty: {fish.Difficulty}"
                    + (fish.Level > 0 ? $"\nFishing level: {fish.Level}" : "")
                    + (caught ? "\nCaught before." : "\nNot caught yet.")
                    + (blockers.Count > 0 ? "\nBlocked: " + string.Join(", ", blockers) + "." : "")
                    + (anyFish ? "\n\"Any fish, any time\" is on." : "");

                Func<bool>? biting = data.ThisSeason && !anyFish ? () => BitingNow(fish) : null;
                var state = caught ? MissingState.Done : blockers.Count > 0 ? MissingState.Blocked : MissingState.Todo;
                var row = new MissingRow("missing.fish." + fish.Data.QualifiedItemId, "item:" + fish.Data.QualifiedItemId, fish.Data.DisplayName, detail, state, tip, biting, "biting now");
                list.Add((row, caught, blockers.Count > 0 ? 1 : 0));
            }
            return list;
        }

        private static string WhenText(MissingFish fish)
        {
            string time = MissingCatalog.TimeText(fish.Times);
            string weather = fish.RainByRule || fish.Weather == "rainy" ? "rain only" : fish.Weather == "sunny" ? "sun only" : "any weather";
            return $"{time}, {weather}";
        }

        /// <summary>The time and today's weather match (cheap: called while drawing).</summary>
        private static bool BitingNow(MissingFish fish)
        {
            bool inTime = fish.Times.Length < 2;
            for (int i = 0; i + 1 < fish.Times.Length; i += 2)
            {
                if (Game1.timeOfDay >= fish.Times[i] && Game1.timeOfDay < fish.Times[i + 1])
                {
                    inTime = true;
                    break;
                }
            }
            if (!inTime)
                return false;
            bool rain = Game1.isRaining;
            if ((fish.Weather == "rainy" || fish.RainByRule) && !rain)
                return false;
            return !(fish.Weather == "sunny" && rain);
        }

        /************ crops ************/

        private static List<(MissingRow, bool, int)> CropRows(MissingCatalog data)
        {
            var list = new List<(MissingRow, bool, int)>();
            foreach (var crop in data.Crops)
            {
                bool shipped = Game1.player.basicShipped.ContainsKey(crop.Harvest.ItemId);
                bool tooLate = !crop.Continues && crop.GrowDays > data.DaysLeft;

                string grow = $"{crop.GrowDays} days" + (crop.RegrowDays > 0 ? $", regrows every {crop.RegrowDays}" : "");
                string sold = crop.SoldAt.Count > 0 ? "sold at " + string.Join(", ", crop.SoldAt)
                    : crop.SoldElsewhen.Count > 0 ? "not sold now (" + string.Join(", ", crop.SoldElsewhen) + " at other times)"
                    : "not sold in shops";
                string late = tooLate ? $"too late: needs {crop.GrowDays} days, {data.DaysLeft} left" : crop.Continues ? "keeps growing next season" : "";
                string detail = $"{crop.Seed.DisplayName}: {grow} | {sold}" + (late.Length > 0 ? " | " + late : "");
                string tip = $"Seeds: {crop.Seed.DisplayName}\nGrows in {crop.GrowDays} days" + (crop.RegrowDays > 0 ? $", then every {crop.RegrowDays} days" : "")
                    + $"\n{char.ToUpper(sold[0])}{sold[1..]}."
                    + (late.Length > 0 ? $"\n{char.ToUpper(late[0])}{late[1..]}." : "")
                    + (shipped ? "\nShipped before." : "\nNever shipped.");

                var state = shipped ? MissingState.Done : tooLate ? MissingState.Blocked : MissingState.Todo;
                var row = new MissingRow("missing.crop." + crop.Seed.QualifiedItemId, "item:" + crop.Harvest.QualifiedItemId, crop.Harvest.DisplayName, detail, state, tip);
                list.Add((row, shipped, tooLate ? 1 : 0));
            }
            return list;
        }

        /************ forage ************/

        private static List<(MissingRow, bool, int)> ForageRows(MissingCatalog data)
        {
            var list = new List<(MissingRow, bool, int)>();
            foreach (var forage in data.Forage)
            {
                bool shipped = Game1.player.basicShipped.ContainsKey(forage.Data.ItemId);
                string detail = "Found in: " + MissingCatalog.JoinPlaces(forage.Places, 3);
                string tip = $"Found in: {string.Join(", ", forage.Places)}\n" + (shipped ? "Shipped before." : "Never shipped.");
                var row = new MissingRow("missing.forage." + forage.Data.QualifiedItemId, "item:" + forage.Data.QualifiedItemId, forage.Data.DisplayName, detail,
                    shipped ? MissingState.Done : MissingState.Todo, tip);
                list.Add((row, shipped, 0));
            }
            return list;
        }

        /************ villagers ************/

        private static List<(MissingRow, bool, int)> BirthdayRows(MissingCatalog data)
        {
            var list = new List<(MissingRow, bool, int)>();
            string season = MissingCatalog.SeasonName(data.Season);
            foreach (var birthday in data.Birthdays)
            {
                Game1.player.friendshipData.TryGetValue(birthday.Name, out var friendship);
                bool met = friendship != null;
                bool given = false;
                bool passed = false;
                bool today = false;
                if (data.ThisSeason)
                {
                    today = birthday.Day == Game1.dayOfMonth;
                    passed = birthday.Day < Game1.dayOfMonth;
                    if (friendship?.LastGiftDate != null)
                        given = friendship.LastGiftDate.TotalDays == new WorldDate(Game1.year, data.Season, birthday.Day).TotalDays;
                }

                string status = given ? "birthday gift given"
                    : passed ? "missed"
                    : today ? "today!"
                    : data.ThisSeason ? $"in {birthday.Day - Game1.dayOfMonth} days"
                    : $"day {birthday.Day}";
                if (!met && !given)
                    status += " (not met yet)";
                string detail = $"{season} {birthday.Day} | {status}";
                string tip = $"{birthday.DisplayName}'s birthday is {season} {birthday.Day}. Gifts count 8 times on birthdays.";
                var sameDay = data.Birthdays.Where(o => o.Day == birthday.Day && o.Name != birthday.Name).Select(o => o.DisplayName).ToList();
                if (sameDay.Count > 0)
                    tip += $" Same day as {string.Join(" and ", sameDay)}.";
                var state = given ? MissingState.Done : passed ? MissingState.Info : met ? MissingState.Todo : MissingState.Blocked;
                var row = new MissingRow("missing.bday." + birthday.Name, "portrait:" + birthday.Name, $"{birthday.DisplayName}'s birthday", detail, state, tip);
                list.Add((row, given || passed, birthday.Day));
            }
            return list;
        }

        private static List<(MissingRow, bool, int)> FestivalRows(MissingCatalog data)
        {
            var list = new List<(MissingRow, bool, int)>();
            string season = MissingCatalog.SeasonName(data.Season);
            foreach (var festival in data.Festivals)
            {
                bool over = data.ThisSeason && festival.End < Game1.dayOfMonth;
                bool on = data.ThisSeason && festival.Start <= Game1.dayOfMonth && festival.End >= Game1.dayOfMonth;
                string dates = festival.End > festival.Start ? $"{season} {festival.Start}-{festival.End}" : $"{season} {festival.Start}";
                string status = over ? "over" : on ? "today" : data.ThisSeason ? $"in {festival.Start - Game1.dayOfMonth} days" : "";
                if (festival.Locked)
                    status = (status.Length > 0 ? status + ", " : "") + "not unlocked yet";
                string detail = status.Length > 0 ? $"{dates} | {status}" : dates;
                var row = new MissingRow("missing.fest." + festival.Name + festival.Start, IconOr("festival", "calendar"), festival.Name, detail,
                    over ? MissingState.Done : MissingState.Info);
                list.Add((row, over, festival.Start));
            }
            return list;
        }

        /************ bundles ************/

        private static string? BundlesClosedReason()
        {
            var host = Game1.MasterPlayer;
            if (host.mailReceived.Contains("JojaMember"))
                return "You went with Joja: there are no Community Center bundles.";
            if (host.hasCompletedCommunityCenter())
                return "The Community Center is restored.";
            return null;
        }

        private static List<(MissingRow, bool, int)> BundleRows(MissingCatalog data)
        {
            var list = new List<(MissingRow, bool, int)>();
            if (BundlesClosedReason() != null)
                return list;
            foreach (var bundle in BundleInfo.ReadAll())
            {
                for (int i = 0; i < bundle.Ingredients.Count; i++)
                {
                    var ingredient = bundle.Ingredients[i];
                    if (int.TryParse(ingredient.Id, out int n) && n < 0)
                        continue; // gold or "any item of a category"
                    string id = ItemRegistry.QualifyItemId(ingredient.Id) ?? ingredient.Id;
                    if (!data.Seasonal.TryGetValue(id, out string? how))
                        continue;
                    bool done = ingredient.Done || bundle.Complete;
                    string detail = $"{bundle.Name} ({bundle.RoomName}) | {how}";
                    string tip = $"For the {bundle.Name} bundle in the {bundle.RoomName}.\n{how}" + (done ? "\nAlready in the bundle." : "");
                    var row = new MissingRow($"missing.bundle.{bundle.Index}.{i}", ingredient.Icon, ingredient.Text, detail,
                        done ? MissingState.Done : MissingState.Todo, tip);
                    list.Add((row, done, 0));
                }
            }
            return list;
        }

        /************ recipes ************/

        private static List<(MissingRow, bool, int)> RecipeRows(MissingCatalog data)
        {
            var list = new List<(MissingRow, bool, int)>();
            var player = Game1.player;

            var cooking = DataLoader.CookingRecipes(Game1.content);
            foreach (string name in player.cookingRecipes.Keys.ToList())
            {
                if (!cooking.TryGetValue(name, out string? raw))
                    continue;
                string[] fields = raw.Split('/');
                string output = ArgUtility.SplitBySpaceAndGet(ArgUtility.Get(fields, 2), 0) ?? "";
                var item = ItemRegistry.GetData(output);
                if (item == null)
                    continue;
                bool made = player.recipesCooked.ContainsKey(item.ItemId);
                AddRecipe(list, data, "cook", name, item, ArgUtility.Get(fields, 0), made, "Cooking");
            }

            var crafting = DataLoader.CraftingRecipes(Game1.content);
            foreach (var pair in player.craftingRecipes.Pairs.ToList())
            {
                if (!crafting.TryGetValue(pair.Key, out string? raw))
                    continue;
                string[] fields = raw.Split('/');
                string output = ArgUtility.SplitBySpaceAndGet(ArgUtility.Get(fields, 2), 0) ?? "";
                bool big = ArgUtility.Get(fields, 3) == "true";
                var item = ItemRegistry.GetData((big ? "(BC)" : "(O)") + output) ?? ItemRegistry.GetData(output);
                if (item == null)
                    continue;
                AddRecipe(list, data, "craft", pair.Key, item, ArgUtility.Get(fields, 0), pair.Value > 0, "Crafting");
            }
            return list;
        }

        private static void AddRecipe(List<(MissingRow, bool, int)> list, MissingCatalog data, string kind, string name, StardewValley.ItemTypeDefinitions.ParsedItemData item, string? ingredients, bool made, string label)
        {
            string[] tokens = ArgUtility.SplitBySpace(ingredients ?? "");
            var seasonal = new List<string>();
            for (int i = 0; i + 1 < tokens.Length; i += 2)
            {
                if (int.TryParse(tokens[i], out int n) && n < 0)
                    continue;
                string id = ItemRegistry.QualifyItemId(tokens[i]) ?? tokens[i];
                if (data.Seasonal.ContainsKey(id))
                {
                    string ingredientName = ItemRegistry.GetDataOrErrorItem(id).DisplayName;
                    if (!seasonal.Contains(ingredientName))
                        seasonal.Add(ingredientName);
                }
            }
            if (seasonal.Count == 0)
                return;
            string detail = $"{label} | in season: {string.Join(", ", seasonal)}";
            string tip = $"{label} recipe you know but haven't made yet.\nSeasonal ingredients: {string.Join(", ", seasonal)}." + (made ? "\nMade before." : "");
            var row = new MissingRow($"missing.{kind}.{name}", "item:" + item.QualifiedItemId, item.DisplayName, detail, made ? MissingState.Done : MissingState.Todo, tip);
            list.Add((row, made, 0));
        }

        /************ collections ************/

        private static List<(MissingRow, bool, int)> CollectionRows(MissingCatalog data)
        {
            var list = new List<(MissingRow, bool, int)>();
            var donated = new HashSet<string>(Game1.netWorldState.Value.MuseumPieces.Values.Select(v => "(O)" + v));

            int artifacts = data.Artifacts.Count(donated.Contains);
            int minerals = data.Minerals.Count(donated.Contains);
            int shipped = data.Shippable.Count(id => Game1.player.basicShipped.ContainsKey(id));

            Add("artifacts", "item:(O)96", "Museum artifacts", artifacts, data.Artifacts.Count, "donated", "Artifacts still to give to Gunther at the museum.");
            Add("minerals", "item:(O)80", "Museum minerals", minerals, data.Minerals.Count, "donated", "Minerals still to give to Gunther at the museum.");
            Add("shipping", IconOr("shopbag", "chest"), "Shipping collection", shipped, data.Shippable.Count, "shipped", "Items still to put in the shipping bin at least once.");
            return list;

            void Add(string id, string icon, string title, int done, int total, string verb, string tip)
            {
                bool complete = total > 0 && done >= total;
                string detail = $"{done} of {total} {verb}" + (complete ? "" : $", {total - done} to go");
                list.Add((new MissingRow("missing.coll." + id, icon, title, detail, complete ? MissingState.Done : MissingState.Todo, tip), complete, 0));
            }
        }
    }
}
