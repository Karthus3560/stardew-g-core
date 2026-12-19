using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Inventories;
using StardewValley.Objects;
using StardewValley.Tools;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Crafting Menu page: which group a recipe belongs to, and where every recipe sits on the crafting page.
    /// The real page and the preview use the same code, so they can't differ.</summary>
    internal sealed partial class CraftMenuModule
    {
        /// <summary>One group of recipes: its id in the settings, name, icon (assets/) and cell colour.</summary>
        internal sealed record Group(string Id, string Name, string Icon, Color Colour);

        internal const string AllTab = "all", PinnedGroup = "pinned", HiddenTab = "hidden", SearchTab = "search", UnknownGroup = "c.unknown";

        private static readonly Group All = new(AllTab, "All recipes", "cg_all", new Color(230, 180, 110));
        private static readonly Group Pinned = new(PinnedGroup, "Pinned", "cg_pinned", new Color(236, 178, 50));
        private static readonly Group HiddenRecipes = new(HiddenTab, "Hidden", "cg_hidden", new Color(150, 140, 130));
        private static readonly Group SearchButton = new(SearchTab, "Search", "search", new Color(230, 180, 110));

        private static readonly Group[] CraftGroups =
        {
            new("machines", "Machines", "cg_machines", new Color(105, 140, 200)),
            new("storage", "Storage", "cg_storage", new Color(176, 112, 60)),
            new("farming", "Farming", "cg_farming", new Color(105, 170, 75)),
            new("fishing", "Fishing", "cg_fishing", new Color(70, 165, 205)),
            new("combat", "Combat & Rings", "cg_combat", new Color(205, 85, 75)),
            new("food", "Food & Camping", "cg_food", new Color(225, 140, 60)),
            new("paths", "Fences & Paths", "cg_paths", new Color(150, 135, 110)),
            new("lighting", "Lighting", "cg_lighting", new Color(240, 205, 80)),
            new("decor", "Decor & Signs", "cg_decor", new Color(200, 125, 190)),
            new("totems", "Totems & Travel", "cg_totems", new Color(130, 105, 205)),
            new("other", "Other", "cg_other", new Color(140, 140, 150)),
        };

        private static readonly Group[] CookGroups =
        {
            new("c.luck", "Luck & speed", "cg_luck", new Color(105, 170, 75)),
            new("c.farm", "Farming & foraging", "cg_farming", new Color(180, 160, 70)),
            new("c.fish", "Fishing", "cg_fishing", new Color(70, 165, 205)),
            new("c.fight", "Mining & combat", "cg_combat", new Color(205, 85, 75)),
            new("c.meal", "Other meals", "cg_food", new Color(225, 140, 60)),
            new(UnknownGroup, "Not learned yet", "cg_hidden", new Color(150, 140, 130)),
        };

        /// <summary>Game items whose data doesn't say clearly what they're for.</summary>
        private static readonly Dictionary<string, string> Known = new()
        {
            ["(BC)275"] = "storage", // hopper
            ["(BC)62"] = "farming", ["(O)297"] = "farming", ["(O)BlueGrassStarter"] = "farming", ["(O)872"] = "farming", ["(BC)239"] = "farming", // garden pot, grass, fairy dust, farm computer
            ["(O)710"] = "fishing", // crab pot
            ["(O)441"] = "combat", // explosive ammo
            ["(O)926"] = "food", ["(O)TentKit"] = "food", ["(O)879"] = "food", // cookout kit, tent kit, monster musk
            ["(O)325"] = "paths", // gate
            ["(BC)152"] = "lighting", ["(BC)153"] = "lighting", ["(O)746"] = "lighting", // lamp-posts, jack-o-lantern
            ["(BC)MiniForge"] = "machines",
            ["(O)464"] = "decor", ["(O)463"] = "decor", // flute and drum blocks
            ["(BC)71"] = "totems", ["(BC)238"] = "totems", ["(BC)StatueOfBlessings"] = "totems", ["(BC)StatueOfTheDwarfKing"] = "totems", // staircase, mini-obelisk, the two daily-blessing statues
        };

        private static Group[] GroupsOf(bool cooking) => cooking ? CookGroups : CraftGroups;

        /************ tab sets ************/

        /// <summary>Tab sets: which groups share another group's tab. Value 3 is the player's own choice (<see cref="CraftMenuConfig.NoTab"/>).</summary>
        private static readonly string[] SetModes = { "7 tabs", "5 tabs", "All 11 tabs", "My own" };
        private const int OwnSet = 3;
        private static readonly string[][] SetMerged =
        {
            new[] { "storage", "food", "lighting", "totems" },
            new[] { "storage", "fishing", "food", "paths", "lighting", "totems" },
            Array.Empty<string>(),
        };

        /// <summary>Where a group's recipes go when it has no tab: the first of these that has one, else the last group (Other, Other meals).</summary>
        private static readonly Dictionary<string, string[]> Nearest = new()
        {
            ["machines"] = new[] { "storage", "farming" },
            ["storage"] = new[] { "machines", "decor" },
            ["farming"] = new[] { "fishing", "machines" },
            ["fishing"] = new[] { "farming" },
            ["combat"] = new[] { "food" },
            ["food"] = new[] { "combat" },
            ["paths"] = new[] { "decor", "lighting" },
            ["lighting"] = new[] { "decor", "paths" },
            ["decor"] = new[] { "lighting", "paths" },
            ["c.farm"] = new[] { "c.fish" },
            ["c.fish"] = new[] { "c.farm" },
        };

        private static int TabSet => Math.Clamp(Val(KeySet), 0, OwnSet);

        /// <summary>The group that takes in everything without a place. It always has a tab.</summary>
        private static string LastGroup(bool cooking) => cooking ? "c.meal" : "other";

        internal static bool HasTab(string id)
            => id is "other" or "c.meal" or UnknownGroup || !(TabSet == OwnSet ? Layout.NoTab : (IEnumerable<string>)SetMerged[TabSet]).Contains(id);

        /// <summary>The group whose tab a group's recipes are under.</summary>
        internal static string TabOf(string id, bool cooking)
        {
            if (HasTab(id))
                return id;
            return (Nearest.TryGetValue(id, out var near) ? near.FirstOrDefault(HasTab) : null) ?? LastGroup(cooking);
        }

        /// <summary>The names of the groups that share this one's tab, for its hover text.</summary>
        private static string AlsoHere(string id, bool cooking)
        {
            var names = GroupsOf(cooking).Where(g => g.Id != id && !HasTab(g.Id) && TabOf(g.Id, cooking) == id).Select(g => Tr.T(g.Name)).ToList();
            return names.Count == 0 ? "" : "\n+ " + string.Join("\n+ ", names);
        }

        /// <summary>Switch the tab set. "My own" starts from the set in use, until the player has changed a tab there.</summary>
        private static void UseSet(int set)
        {
            if (set == OwnSet && TabSet != OwnSet && !Layout.OwnTabs)
            {
                Layout.NoTab.Clear();
                Layout.NoTab.AddRange(SetMerged[TabSet]);
            }
            Set(KeySet, set);
        }

        internal static Group FindGroup(string id, bool cooking) => id switch
        {
            AllTab => All,
            PinnedGroup => Pinned,
            HiddenTab => HiddenRecipes,
            SearchTab => SearchButton,
            _ => GroupsOf(cooking).FirstOrDefault(g => g.Id == id) ?? GroupsOf(cooking)[^1],
        };

        /// <summary>The groups in the player's order. Recipes not learned yet always come last.</summary>
        internal static List<Group> OrderedGroups(bool cooking)
        {
            var order = Layout.Groups;
            return GroupsOf(cooking)
                .Select((g, i) => (Group: g, At: order.IndexOf(g.Id), I: i))
                .OrderBy(g => g.Group.Id == UnknownGroup)
                .ThenBy(g => g.At < 0 ? int.MaxValue : g.At)
                .ThenBy(g => g.I)
                .Select(g => g.Group)
                .ToList();
        }

        /************ what a recipe is ************/

        /// <summary>The automatic group per recipe key (a recipe's item is made once to look at it). Cleared each day and when the language changes.</summary>
        private static readonly Dictionary<string, string> autoGroups = new();

        internal static string Key(string recipe, bool cooking) => (cooking ? "c:" : "r:") + recipe;

        /// <summary>The group whose tab a recipe is under.</summary>
        internal static string GroupOf(CraftingRecipe recipe, bool cooking) => TabOf(OwnGroupOf(recipe, cooking), cooking);

        private static string OwnGroupOf(CraftingRecipe recipe, bool cooking)
        {
            string key = Key(recipe.name, cooking);
            if (cooking && !Game1.player.cookingRecipes.ContainsKey(recipe.name))
                return UnknownGroup;
            if (Layout.Moved.TryGetValue(key, out string? moved) && GroupsOf(cooking).Any(g => g.Id == moved))
                return moved;
            if (!autoGroups.TryGetValue(key, out string? group))
            {
                try
                {
                    var item = recipe.createItem();
                    group = cooking ? CookGroup(item) : CraftGroup(item);
                }
                catch (Exception ex)
                {
                    Mod.LogOnce("craftgroup-" + key, $"Couldn't tell what '{recipe.name}' makes, so it's listed with the rest: {ex.Message}", StardewModdingAPI.LogLevel.Trace);
                    group = cooking ? "c.meal" : "other";
                }
                autoGroups[key] = group;
            }
            return group;
        }

        private static string CraftGroup(Item item)
        {
            if (Known.TryGetValue(item.QualifiedItemId, out string? known))
                return known;
            if (item is Ring or MeleeWeapon or Slingshot or Boots || item.HasContextTag("bomb_item"))
                return "combat";
            if (item is Furniture or Wallpaper)
                return "decor";
            if (item is Chest || item.HasContextTag("swappable_chest"))
                return "storage";
            if (item.HasContextTag("totem_item"))
                return "totems";
            switch (item.Category)
            {
                case SObject.baitCategory:
                case SObject.tackleCategory:
                    return "fishing";
                case SObject.fertilizerCategory:
                case SObject.SeedsCategory:
                    return "farming";
                case -24: // floors and paths
                    return "paths";
            }
            if (item is not SObject obj)
                return "other";
            if (obj.IsSprinkler() || obj.IsScarecrow())
                return "farming";
            if (DataLoader.Fences(Game1.content).ContainsKey(obj.ItemId) && !obj.bigCraftable.Value)
                return "paths";
            if (obj.HasContextTag("is_machine") || obj.HasContextTag("tapper_item"))
                return "machines";
            if (obj.HasContextTag("light_source") || obj.HasContextTag("torch_item") || obj.HasContextTag("campfire_item"))
                return "lighting";
            if (obj.HasContextTag("potion_item") || (!obj.bigCraftable.Value && obj.Edibility > 0))
                return "food";
            return obj.bigCraftable.Value ? "decor" : "other";
        }

        private static string CookGroup(Item item)
        {
            if (item is SObject dish)
            {
                float luck = 0, farm = 0, fish = 0, fight = 0;
                foreach (var buff in dish.GetFoodOrDrinkBuffs())
                {
                    var e = buff.effects;
                    luck += e.LuckLevel.Value + e.Speed.Value;
                    farm += e.FarmingLevel.Value + e.ForagingLevel.Value;
                    fish += e.FishingLevel.Value;
                    fight += e.MiningLevel.Value + e.CombatLevel.Value + e.Attack.Value + e.Defense.Value;
                }
                if (luck > 0)
                    return "c.luck";
                if (fish > 0)
                    return "c.fish";
                if (farm > 0)
                    return "c.farm";
                if (fight > 0)
                    return "c.fight";
            }
            return "c.meal";
        }

        /************ order ************/

        /// <summary>One recipe the page can show.</summary>
        internal sealed class Entry
        {
            public CraftingRecipe Recipe = null!;
            public string Key = "";
            public string Group = "";
            /// <summary>Place in the list the game (or another mod) gave the page.</summary>
            public int Index;
            public bool Ready, Pinned, Hidden;
        }

        /// <summary>One filled place in the page's grid: a recipe, or a group's label.</summary>
        internal sealed record Cell(int Page, int Col, int Row, string Group, Entry? Entry)
        {
            public int Rows => this.Entry?.Recipe.bigCraftable == true ? 2 : 1;
        }

        internal sealed class Arrangement
        {
            public readonly List<Cell> Cells = new();
            /// <summary>The tabs to offer, in order (All, Pinned, the groups that have recipes, and Hidden in the preview).</summary>
            public readonly List<(Group Group, int Count)> Tabs = new();
            public string Tab = AllTab;
            public int Pages = 1;
            public bool Empty => this.Cells.Count == 0;
        }

        /// <summary>The recipes the page was going to show, with everything we need to sort them. Nothing is dropped here.</summary>
        internal static List<Entry> Entries(IEnumerable<string> names, bool cooking)
            => Entries(names.Select(n => (Name: n, Recipe: TryRecipe(n, cooking)!)).Where(r => r.Recipe != null), cooking, null, false);

        private static readonly HashSet<string> broken = new();

        /// <summary>A recipe, or null if another mod's data for it is broken (so one bad recipe can't stop the page).</summary>
        private static CraftingRecipe? TryRecipe(string name, bool cooking)
        {
            try
            {
                var recipe = new CraftingRecipe(name, cooking);
                recipe.GetItemData(useFirst: true);
                return recipe;
            }
            catch (Exception ex)
            {
                if (broken.Add(Key(name, cooking)))
                    Monitor.Log($"The recipe '{name}' can't be read, so the Crafting Menu page leaves it out: {ex.Message}", LogLevel.Warn);
                return null;
            }
        }

        private static List<Entry> Entries(IEnumerable<(string Name, CraftingRecipe Recipe)> recipes, bool cooking, List<IInventory>? containers, bool ready)
        {
            bool free = CookingModule.IsFreeFor(cooking);
            var pinned = Layout.Pinned.ToHashSet();
            var hidden = Layout.Hidden.ToHashSet();
            IList<Item>? stock = null;
            if (ready && containers != null)
                stock = containers.Where(c => c != null).SelectMany(c => c).ToList();
            var list = new List<Entry>();
            foreach (var (name, recipe) in recipes)
            {
                string key = Key(name, cooking);
                string group = GroupOf(recipe, cooking);
                list.Add(new Entry
                {
                    Recipe = recipe,
                    Key = key,
                    Group = group,
                    Index = list.Count,
                    Pinned = group != UnknownGroup && pinned.Contains(key),
                    Hidden = hidden.Contains(key),
                    Ready = ready && group != UnknownGroup && (free || recipe.doesFarmerHaveIngredientsInInventory(stock)),
                });
            }
            return list;
        }

        private static IEnumerable<Entry> Sorted(IEnumerable<Entry> entries, int sort, bool readyFirst)
        {
            var list = entries.OrderBy(e => readyFirst && !e.Ready);
            switch (sort)
            {
                case 1:
                    list = list.ThenBy(e => e.Recipe.bigCraftable);
                    break;
                case 2:
                    list = list.ThenBy(e => !e.Recipe.bigCraftable);
                    break;
                case 3:
                    list = list.ThenBy(e => e.Recipe.DisplayName, StringComparer.CurrentCultureIgnoreCase);
                    break;
                case 4:
                    list = list.ThenByDescending(TimesMade);
                    break;
                case MyOrder:
                    var order = new Dictionary<string, int>();
                    foreach (string key in Layout.Order)
                        order.TryAdd(key, order.Count);
                    list = list.ThenBy(e => order.TryGetValue(e.Key, out int at) ? at : int.MaxValue);
                    break;
            }
            return list.ThenBy(e => e.Index);
        }

        private static int TimesMade(Entry e)
        {
            if (!e.Recipe.isCookingRecipe)
                return e.Recipe.timesCrafted;
            return Game1.player.recipesCooked.TryGetValue(e.Recipe.getIndexOfMenuView(), out int times) ? times : 0;
        }

        /// <summary>The recipes of every group in their order (pinned ones under Pinned too, in the order they were pinned).</summary>
        private static Dictionary<string, List<Entry>> ByGroup(List<Entry> entries)
        {
            int sort = Val(KeySort), ready = Val(KeyReady);
            var result = new Dictionary<string, List<Entry>>();
            foreach (var group in entries.Where(e => !e.Hidden && (ready != 2 || e.Ready)).GroupBy(e => e.Group))
                result[group.Key] = Sorted(group, sort, ready == 1).ToList();
            var pins = entries.Where(e => e.Pinned && !e.Hidden && (ready != 2 || e.Ready)).OrderBy(e => Layout.Pinned.IndexOf(e.Key)).ToList();
            if (pins.Count > 0)
                result[PinnedGroup] = pins;
            return result;
        }

        /// <summary>Decide where every recipe goes.</summary>
        /// <param name="entries">The page's recipes.</param>
        /// <param name="cooking">Cooking or crafting page.</param>
        /// <param name="tab">The tab that's open.</param>
        /// <param name="query">What's typed in the search field, or null when it's closed.</param>
        /// <param name="stripRow">The top row is taken (tabs or the search field).</param>
        /// <param name="preview">Also offer the Hidden tab.</param>
        internal static Arrangement Arrange(List<Entry> entries, bool cooking, string tab, string? query, bool stripRow, bool preview)
        {
            var result = new Arrangement();
            var groups = ByGroup(entries);
            var order = OrderedGroups(cooking);

            result.Tabs.Add((All, groups.Where(g => g.Key != PinnedGroup).Sum(g => g.Value.Count)));
            if (groups.TryGetValue(PinnedGroup, out var pins))
                result.Tabs.Add((Pinned, pins.Count));
            foreach (var group in order)
            {
                if (groups.TryGetValue(group.Id, out var list))
                    result.Tabs.Add((group, list.Count));
            }
            var hidden = entries.Where(e => e.Hidden).ToList();
            if (preview && hidden.Count > 0)
                result.Tabs.Add((HiddenRecipes, hidden.Count));
            result.Tab = result.Tabs.Any(t => t.Group.Id == tab) ? tab : AllTab;

            // what to show, group by group
            var show = new List<(string Group, List<Entry> Entries)>();
            int labels = 0;
            if (!string.IsNullOrWhiteSpace(query))
            {
                var hits = order.Where(g => groups.ContainsKey(g.Id)).SelectMany(g => groups[g.Id])
                    .Where(e => e.Group != UnknownGroup && e.Recipe.DisplayName.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase)).ToList();
                show.Add((AllTab, hits));
            }
            else if (result.Tab == HiddenTab)
                show.Add((HiddenTab, hidden));
            else if (result.Tab != AllTab)
                show.Add((result.Tab, groups[result.Tab]));
            else
            {
                labels = Val(KeyLabels, LabelsNewRow);
                if (pins != null)
                    show.Add((PinnedGroup, pins));
                foreach (var group in order)
                {
                    if (groups.TryGetValue(group.Id, out var list))
                        show.Add((group.Id, list.Where(e => !e.Pinned).ToList())); // pinned ones are already at the top
                }
            }

            var grid = new Placer(stripRow ? 1 : 0);
            foreach (var (group, list) in show.Where(s => s.Entries.Count > 0))
                grid.Add(result, group, list, labels);
            result.Pages = result.Cells.Count == 0 ? 1 : result.Cells.Max(c => c.Page) + 1;
            return result;
        }

        /// <summary>Fills the page grid from left to right and top to bottom, like the game does; big craftables take two rows.</summary>
        private sealed class Placer
        {
            public const int Cols = 10, Rows = 4;
            private readonly int top;
            private bool[,] used = new bool[Cols, Rows];
            private int page, col, row;

            public Placer(int top)
            {
                this.top = this.row = top;
            }

            private void NewPage()
            {
                this.page++;
                this.col = 0;
                this.row = this.top;
                this.used = new bool[Cols, Rows];
            }

            /// <summary>Move on to the next free place for a recipe, starting a new page when this one is full.</summary>
            private void Seek(bool big, int firstCol)
            {
                this.col = Math.Max(this.col, firstCol);
                while (this.used[this.col, this.row] || (big && (this.row + 1 >= Rows || this.used[this.col, this.row + 1])))
                {
                    if (++this.col < Cols)
                        continue;
                    this.col = firstCol;
                    if (++this.row >= Rows)
                    {
                        this.NewPage();
                        this.col = firstCol;
                    }
                }
            }

            private void Put(Arrangement result, string group, Entry? entry, int c, int r)
            {
                var cell = new Cell(this.page, c, r, group, entry);
                result.Cells.Add(cell);
                for (int i = 0; i < cell.Rows; i++)
                    this.used[c, r + i] = true;
            }

            /// <summary>Go to the start of the first completely empty row.</summary>
            private void EmptyRow(bool big)
            {
                for (int r = this.top; r < Rows; r++)
                {
                    bool free = true;
                    for (int below = r; below < Rows && free; below++)
                        for (int c = 0; c < Cols && free; c++)
                            free = !this.used[c, below];
                    if (!free || (big && r + 1 >= Rows))
                        continue;
                    this.row = r;
                    this.col = 0;
                    return;
                }
                this.NewPage();
            }

            public void Add(Arrangement result, string group, List<Entry> entries, int labels)
            {
                int firstCol = 0;
                if (labels == LabelsNewRow)
                {
                    // the first column is the group's: its icon, and nothing else below it
                    this.EmptyRow(entries[0].Recipe.bigCraftable);
                    this.Put(result, group, null, 0, this.row);
                    firstCol = 1;
                }
                else if (labels == LabelsInline)
                {
                    // the label and its first recipe stay on the same page
                    this.Seek(false, 0);
                    var (p, c, r, grid) = (this.page, this.col, this.row, (bool[,])this.used.Clone());
                    this.used[c, r] = true;
                    this.Seek(entries[0].Recipe.bigCraftable, 0);
                    if (this.page == p)
                        (this.used, this.col, this.row) = (grid, c, r);
                    this.Put(result, group, null, this.col, this.row);
                }
                int shown = this.page;
                foreach (var entry in entries)
                {
                    this.Seek(entry.Recipe.bigCraftable, firstCol);
                    if (this.page != shown)
                    {
                        shown = this.page;
                        if (labels == LabelsNewRow)
                            this.Put(result, group, null, 0, this.row); // the group goes on: repeat its icon
                    }
                    this.Put(result, group, entry, this.col, this.row);
                }
            }
        }

        /************ the player's changes ************/

        /// <summary>Switch to "My order", starting from the order on screen now, so a first drag changes only what was dragged.</summary>
        private static void StartMyOrder(bool cooking)
        {
            if (Val(KeySort) == MyOrder)
                return;
            foreach (bool kind in new[] { false, true })
            {
                var entries = Entries(AllNames(kind), kind);
                var sorted = OrderedGroups(kind).SelectMany(g => Sorted(entries.Where(e => e.Group == g.Id), Val(KeySort), false)).Select(e => e.Key).ToList();
                var known = sorted.ToHashSet();
                Layout.Order.RemoveAll(known.Contains);
                Layout.Order.AddRange(sorted);
            }
            Set(KeySort, MyOrder);
        }

        /// <summary>Put a recipe right before or after another one (and into its group).</summary>
        internal static void MoveNextTo(string key, string target, string group, bool after, bool cooking)
        {
            if (key == target)
                return;
            if (group == PinnedGroup)
            {
                Layout.Pinned.Remove(key);
                int pin = Layout.Pinned.IndexOf(target);
                Layout.Pinned.Insert(pin < 0 ? Layout.Pinned.Count : pin + (after ? 1 : 0), key);
                return;
            }
            StartMyOrder(cooking);
            MoveToGroup(key, group, cooking);
            var order = Layout.Order;
            foreach (string missing in new[] { target, key })
                if (!order.Contains(missing))
                    order.Add(missing);
            order.Remove(key);
            order.Insert(order.IndexOf(target) + (after ? 1 : 0), key);
        }

        /// <summary>Move a recipe to another group (back to its own one forgets the move).</summary>
        internal static void MoveToGroup(string key, string group, bool cooking)
        {
            if (group == UnknownGroup || GroupsOf(cooking).All(g => g.Id != group))
                return;
            var recipe = new CraftingRecipe(key[2..], cooking);
            if (GroupOf(recipe, cooking) == group)
                return; // already there, maybe from a group that shares this tab
            Layout.Moved.Remove(key);
            if (GroupOf(recipe, cooking) != group)
                Layout.Moved[key] = group;
        }

        internal static void TogglePin(string key)
        {
            if (!Layout.Pinned.Remove(key))
                Layout.Pinned.Add(key);
        }

        internal static void SetHidden(string key, bool hide)
        {
            Layout.Hidden.RemoveAll(k => k == key);
            if (hide)
                Layout.Hidden.Add(key);
        }

        /// <summary>Put a group where another one is (drag), the rest shift along.</summary>
        internal static void MoveGroup(string id, string target, bool cooking)
        {
            var ids = OrderedGroups(cooking).Select(g => g.Id).ToList();
            int from = ids.IndexOf(id), to = ids.IndexOf(target);
            if (from < 0 || to < 0 || from == to)
                return;
            ids.RemoveAt(from);
            ids.Insert(to, id);
            Layout.Groups.RemoveAll(ids.Contains);
            Layout.Groups.AddRange(ids);
        }

        private static IEnumerable<string> AllNames(bool cooking)
            => (cooking ? CraftingRecipe.cookingRecipes : CraftingRecipe.craftingRecipes)?.Keys ?? Enumerable.Empty<string>();
    }
}
