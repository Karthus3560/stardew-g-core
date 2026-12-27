using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Crafting Menu page: the game's crafting (and cooking) page sorted into groups, with tabs, labels, search and pins.
    /// The recipe data is never touched: the page's own list is only laid out differently, so recipes from other mods always show.</summary>
    internal sealed partial class CraftMenuModule : FeatureModule
    {
        internal const string KeyCraft = "craftmenu.on", KeyCook = "craftmenu.cooking";
        private const string KeySet = "craftmenu.set", KeyTabs = "craftmenu.tabs", KeyLabels = "craftmenu.labels", KeyCells = "craftmenu.cells", KeySearch = "craftmenu.search",
            KeySort = "craftmenu.sort", KeyReady = "craftmenu.ready", KeyOpen = "craftmenu.open";
        private const string LayoutPatch = "craftmenu.layout";

        private const int TabsNone = 0, TabsBeside = 1, TabsInside = 2;
        private const int LabelsInline = 1, LabelsNewRow = 2;
        private const int CellsSlots = 1, CellsColours = 2;
        private const int MyOrder = 5;

        private static readonly string[] TabModes = { "None", "Beside the menu", "Inside the menu" };
        private static readonly string[] LabelModes = { "None", "Icon", "Icon, new row" };
        private static readonly string[] CellModes = { "None", "Slots", "Group colours" };
        private static readonly string[] SortModes = { "Game order", "Small first", "Big first", "Name", "Most made", "My order" };
        private static readonly string[] ReadyModes = { "No change", "First", "Only these" };
        private static readonly string[] OpenModes = { "All recipes", "Last tab" };
        private static readonly string[] MenuNames = { "Crafting", "Cooking" };
        private static readonly string[] PreviewModes = { "My recipes", "Every recipe" };

        private static CraftMenuModule instance = null!;
        private static CraftMenuConfig Layout => Mod.Config.CraftMenu;

        public override string Id => "craftmenu";
        public override string Name => "Crafting Menu";
        public override string Icon => Mod.Icons.ContainsKey("craftmenu") ? "craftmenu" : "hammer";

        public CraftMenuModule()
        {
            instance = this;
        }

        public override IPreviewPanel? CreatePreview() => new CraftMenuPreview();

        /************ the page's state ************/

        /// <summary>What we know about one open crafting page. Pages without one are the game's own.</summary>
        internal sealed class PageState
        {
            public string Tab = AllTab;
            public Arrangement Plan = new();
            public readonly List<(Group Group, int Count, ClickableComponent Button)> Tabs = new();
            public bool Beside;
            public TextBox? Box;
            public bool SearchOpen, Typing;
            /// <summary>The controller's on-screen keyboard was opened for the search field.</summary>
            public bool ScreenKeys;
            public string LastText = "";
            /// <summary>Drawn small on the G-Core page, not used for crafting.</summary>
            public bool Preview;
            public bool EveryRecipe;

            public string? Query => this.SearchOpen ? this.Box?.Text ?? "" : null;
        }

        private static readonly ConditionalWeakTable<CraftingPage, PageState> States = new();

        /// <summary>Set while the G-Core page makes its preview: the next crafting page gets this state.</summary>
        private static PageState? previewState;

        /// <summary>The tab that was open last, for crafting and for cooking.</summary>
        private static readonly PerScreen<string[]> lastTab = new(() => new[] { Layout.LastTab, Layout.LastCookTab });

        private static readonly PerScreen<PageState?> typing = new();

        private static MethodInfo layoutRecipes = null!, getRecipes = null!, updateButtons = null!;
        private static MethodInfo? pageY;

        /// <summary>Opened on its own (kitchen, Workbench) instead of inside the game menu.</summary>
        private static readonly AccessTools.FieldRef<CraftingPage, bool> Standalone = AccessTools.FieldRefAccess<CraftingPage, bool>("_standaloneMenu");

        private const int TabIds = 7300;

        private static PageState? StateOf(IClickableMenu? menu)
            => menu is CraftingPage page && States.TryGetValue(page, out var state) ? state : null;

        private static CraftingPage? OpenPage()
        {
            var menu = Game1.activeClickableMenu;
            if (menu is GameMenu game)
                menu = game.GetCurrentPage();
            return menu as CraftingPage;
        }

        private static int GridX(CraftingPage page) => page.xPositionOnScreen + IClickableMenu.spaceToClearSideBorder + IClickableMenu.borderWidth - 16;

        private static int GridY(CraftingPage page)
            => pageY?.Invoke(page, null) is int y ? y : page.yPositionOnScreen + IClickableMenu.spaceToClearTopBorder + IClickableMenu.borderWidth - 16;

        /************ hooks ************/

        public override void Patch(Harmony harmony)
        {
            this.PatchExtras(harmony);
            this.TryPatch(LayoutPatch, () =>
            {
                var type = typeof(CraftingPage);
                MethodInfo Need(Type t, string name) => AccessTools.Method(t, name) ?? throw new InvalidOperationException($"{t.Name}.{name} not found.");
                HarmonyMethod Mine(string name) => new(typeof(CraftMenuModule), name);
                layoutRecipes = Need(type, "layoutRecipes");
                getRecipes = Need(type, "GetRecipesToDisplay");
                updateButtons = Need(type, "_UpdateCurrentPageButtons");
                pageY = AccessTools.Method(type, "craftingPageY");

                harmony.Patch(layoutRecipes, prefix: Mine(nameof(Layout_Prefix)), postfix: Mine(nameof(Layout_Postfix)));
                harmony.Patch(Need(typeof(IClickableMenu), "drawHorizontalPartition"), postfix: Mine(nameof(Partition_Postfix)));
                harmony.Patch(Need(typeof(IClickableMenu), nameof(IClickableMenu.populateClickableComponentList)), postfix: Mine(nameof(Populate_Postfix)));
                harmony.Patch(Need(type, nameof(CraftingPage.receiveLeftClick)), prefix: Mine(nameof(LeftClick_Prefix)));
                harmony.Patch(Need(type, nameof(CraftingPage.receiveRightClick)), prefix: Mine(nameof(RightClick_Prefix)));
                harmony.Patch(Need(type, nameof(CraftingPage.performHoverAction)), postfix: Mine(nameof(Hover_Postfix)));
                harmony.Patch(Need(type, nameof(CraftingPage.receiveKeyPress)), prefix: Mine(nameof(Key_Prefix)));
                harmony.Patch(Need(type, nameof(CraftingPage.snapToDefaultClickableComponent)), prefix: Mine(nameof(Snap_Prefix)));
                harmony.Patch(Need(typeof(GameMenu), nameof(GameMenu.receiveKeyPress)), prefix: Mine(nameof(GameMenuKey_Prefix)));
                harmony.Patch(Need(typeof(GameMenu), nameof(GameMenu.changeTab)), postfix: Mine(nameof(ChangeTab_Postfix)));
            });
        }

        public override void DayStarted() => autoGroups.Clear();

        public override void Update(uint ticks)
        {
            // typing in the search field: keep the keyboard while it's open, let go when the page closes
            var state = typing.Value;
            if (state?.Box == null)
                return;
            if (state.ScreenKeys && Game1.textEntry == null)
                state.ScreenKeys = state.Typing = false; // the on-screen keyboard was closed: the controller goes back to the recipes
            var page = OpenPage();
            if (page == null || StateOf(page) != state || !state.Typing)
            {
                state.Box.Selected = false;
                state.Typing = false;
                typing.Value = null;
            }
            else if (Game1.textEntry == null && Game1.keyboardDispatcher.Subscriber != state.Box)
            {
                state.Box.Selected = false;
                state.Box.Selected = true;
            }
            if (page != null && StateOf(page) == state && state.Box.Text != state.LastText)
            {
                state.LastText = state.Box.Text;
                page.currentCraftingPage = 0;
                Relayout(page);
            }
        }

        /************ laying the page out ************/

        private static bool Wanted(CraftingPage page)
            => page.GetType() == typeof(CraftingPage) && (previewState != null || On(page.cooking ? KeyCook : KeyCraft));

        /// <summary>Before the game makes its grid: whether we arrange this page. The preview can show recipes that aren't learned yet.</summary>
        private static void Layout_Prefix(CraftingPage __instance, ref List<string> playerRecipes)
        {
            if (!instance.IsPatched(LayoutPatch) || !Context.IsWorldReady)
                return;
            if (!States.TryGetValue(__instance, out var state))
            {
                if (!Wanted(__instance))
                    return;
                state = previewState ?? new PageState { Tab = Val(KeyOpen) == 1 ? lastTab.Value[__instance.cooking ? 1 : 0] : AllTab };
                States.Add(__instance, state);
            }
            if (!state.Preview || !state.EveryRecipe)
                return;
            var names = playerRecipes;
            Guard(instance, LayoutPatch, () => names = names.Concat(AllNames(__instance.cooking).Except(names).Where(n => TryRecipe(n, __instance.cooking) != null)).ToList());
            playerRecipes = names;
        }

        /// <summary>The game (and mods with their own kinds of recipes, like SpaceCore) made the recipes: put the same ones at our places.
        /// If anything goes wrong the game's own grid stays.</summary>
        private static void Layout_Postfix(CraftingPage __instance, List<string> playerRecipes)
        {
            if (!instance.IsPatched(LayoutPatch) || StateOf(__instance) is not { } state)
                return;
            bool done = false;
            Guard(instance, LayoutPatch, () =>
            {
                Build(__instance, state, playerRecipes);
                done = true;
            });
            if (!done)
                States.Remove(__instance);
        }

        private static void Build(CraftingPage page, PageState state, List<string> names)
        {
            // beside the window if the screen has room there (after our own buttons), else in the top row
            var made = page.pagesOfCraftingRecipes.SelectMany(p => p).ToList();
            var looks = new Dictionary<CraftingRecipe, ClickableTextureComponent>(made.Count);
            foreach (var (button, recipe) in made)
                looks[recipe] = button;
            var entries = Entries(made.Select((m, i) => (made.Count == names.Count ? names[i] : m.Value.name, m.Value)), page.cooking, page._materialContainers, Val(KeyReady) != 0);
            int mode = Math.Clamp(Val(KeyTabs, TabsBeside), 0, 2);
            bool searchButton = Val(KeySearch, 1) != 0;
            int windowX = state.Preview ? (Game1.uiViewport.Width - page.width) / 2 : page.xPositionOnScreen;
            bool room = windowX >= (Standalone(page) || !(Mod.Config.ShowGameMenuButton || Mod.Config.ShowBoardButtons) ? 44 : 124);
            state.Beside = mode != TabsInside && room;
            bool strip = (mode != TabsNone && !state.Beside) || state.SearchOpen;

            var plan = Arrange(entries, page.cooking, state.Tab, state.Query, strip, state.Preview);

            // the same buttons the game makes, at our places
            int x0 = GridX(page), y0 = GridY(page);
            var pages = new List<Dictionary<ClickableTextureComponent, CraftingRecipe>>();
            for (int i = 0; i < plan.Pages; i++)
                pages.Add(new());
            int n = 0;
            foreach (var cell in plan.Cells)
            {
                if (cell.Entry is not { } entry)
                    continue;
                var recipe = entry.Recipe;
                var look = looks[recipe];
                pages[cell.Page].Add(new ClickableTextureComponent("", new Rectangle(x0 + cell.Col * 72, y0 + cell.Row * 72, 64, recipe.bigCraftable ? 128 : 64), null,
                    look.hoverText, look.texture, look.sourceRect, 4f)
                {
                    myID = 200 + ++n,
                    rightNeighborID = -99998,
                    leftNeighborID = -99998,
                    upNeighborID = -99998,
                    downNeighborID = -99998,
                    fullyImmutable = true,
                    region = CraftingPage.region_craftingSelectionArea,
                }, recipe);
            }

            state.Plan = plan;
            state.Tab = plan.Tab;
            PlaceTabs(page, state, mode, searchButton && (room || mode != TabsNone));
            if (state.Beside && state.Tabs.Count > 0)
            {
                // controller: left from the first recipe in a row goes to the nearest tab
                foreach (var buttons in pages)
                {
                    foreach (var row in buttons.Keys.GroupBy(c => c.bounds.Y))
                    {
                        var first = row.MinBy(c => c.bounds.X)!;
                        if (!buttons.Keys.Any(c => c.bounds.X < first.bounds.X && c.bounds.Y < first.bounds.Y && c.bounds.Bottom > first.bounds.Y))
                            first.leftNeighborID = state.Tabs.MinBy(t => Math.Abs(t.Button.bounds.Center.Y - first.bounds.Center.Y)).Button.myID;
                    }
                }
            }
            page.pagesOfCraftingRecipes.Clear();
            page.pagesOfCraftingRecipes.AddRange(pages);
            page.currentCraftingPage = Math.Clamp(page.currentCraftingPage, 0, pages.Count - 1);
        }

        /// <summary>The tab buttons: a column at the window's left edge, or a strip in the grid's top row.</summary>
        private static void PlaceTabs(CraftingPage page, PageState state, int mode, bool search)
        {
            state.Tabs.Clear();
            var tabs = mode == TabsNone ? new List<(Group Group, int Count)>() : state.Plan.Tabs.ToList();
            if (search)
                tabs.Add((SearchButton, 0));
            if (tabs.Count == 0)
                return;
            int top = page.yPositionOnScreen + 84, height = page.height - 100;
            int step = state.Beside ? Math.Min(56, height / tabs.Count) : Math.Min(64, 720 / tabs.Count);
            int size = step - 3;
            for (int i = 0; i < tabs.Count; i++)
            {
                var bounds = state.Beside
                    ? new Rectangle(page.xPositionOnScreen + 20 - 52, top + i * step, 52, size)
                    : new Rectangle(GridX(page) + i * step, GridY(page) + (64 - size) / 2, size, size);
                int before = i == 0 ? -1 : TabIds + i - 1, after = i == tabs.Count - 1 ? -1 : TabIds + i + 1;
                state.Tabs.Add((tabs[i].Group, tabs[i].Count, new ClickableComponent(bounds, tabs[i].Group.Id)
                {
                    myID = TabIds + i,
                    region = TabIds,
                    upNeighborID = state.Beside ? before : -99998,
                    downNeighborID = state.Beside ? after : -99998,
                    leftNeighborID = state.Beside ? -1 : before,
                    rightNeighborID = state.Beside ? -99998 : after < 0 ? -99998 : after,
                    fullyImmutable = true,
                }));
            }
        }

        /// <summary>How much room our tabs take left of a page (the G-Core buttons move over by this much).</summary>
        internal static int TabRoom(IClickableMenu? page)
            => StateOf(page) is { Beside: true, Tabs.Count: > 0 } ? 24 : 0;

        /// <summary>Sort the open page again after a change.</summary>
        private static void Relayout(CraftingPage page)
        {
            int snapped = page.currentlySnappedComponent?.myID ?? -1;
            var names = (List<string>)getRecipes.Invoke(page, null)!;
            page.pagesOfCraftingRecipes.Clear();
            layoutRecipes.Invoke(page, new object[] { names });
            if (page.pagesOfCraftingRecipes.Count > 1 && page.upButton == null)
            {
                // the game only makes the arrows when the page opens with more than one page of recipes
                int x = page.xPositionOnScreen + 800, y = GridY(page);
                page.upButton = new ClickableTextureComponent(new Rectangle(x, y, 64, 64), Game1.mouseCursors, Game1.getSourceRectForStandardTileSheet(Game1.mouseCursors, 12), 0.8f)
                { myID = 88, downNeighborID = 89, rightNeighborID = 106, leftNeighborID = -99998 };
                page.downButton = new ClickableTextureComponent(new Rectangle(x, y + 224, 64, 64), Game1.mouseCursors, Game1.getSourceRectForStandardTileSheet(Game1.mouseCursors, 11), 0.8f)
                { myID = 89, upNeighborID = 88, rightNeighborID = 106, leftNeighborID = -99998 };
            }
            page.currentCraftingPage = Math.Clamp(page.currentCraftingPage, 0, page.pagesOfCraftingRecipes.Count - 1);
            page.hoverRecipe = null;
            updateButtons.Invoke(page, null);
            if (Game1.activeClickableMenu is GameMenu game && game.GetCurrentPage() == page)
                game.AddTabsToClickableComponents(page);
            if (Game1.options.SnappyMenus && snapped >= 0)
                page.currentlySnappedComponent = page.getComponentWithID(snapped) ?? page.currentlySnappedComponent;
        }

        private static void ChangeTab_Postfix(GameMenu __instance)
        {
            // things may have moved in the backpack since the page was sorted
            if (Val(KeyReady) == 0 || __instance.GetCurrentPage() is not CraftingPage page || StateOf(page) == null)
                return;
            Guard(instance, LayoutPatch, () => Relayout(page));
        }

        private static void Populate_Postfix(IClickableMenu __instance)
        {
            if (StateOf(__instance) is { } state)
                __instance.allClickableComponents?.AddRange(state.Tabs.Select(t => t.Button));
        }

        /// <summary>The game snaps to the page's first recipe, and there may be none (an empty search).</summary>
        private static bool Snap_Prefix(CraftingPage __instance)
        {
            if (previewState != null)
                return false;
            if (StateOf(__instance) is not { } state || __instance.pagesOfCraftingRecipes.Count == 0
                || __instance.pagesOfCraftingRecipes[Math.Min(__instance.currentCraftingPage, __instance.pagesOfCraftingRecipes.Count - 1)].Count > 0)
                return true;
            __instance.currentlySnappedComponent = state.Tabs.Select(t => t.Button).FirstOrDefault() ?? __instance.getComponentWithID(0);
            __instance.snapCursorToCurrentSnappedComponent();
            return false;
        }

        /************ clicks, keys, hover ************/

        private static bool LeftClick_Prefix(CraftingPage __instance, int x, int y)
            => StateOf(__instance) is not { } state || !ClickTab(__instance, state, x, y);

        private static bool RightClick_Prefix(CraftingPage __instance, int x, int y)
            => StateOf(__instance) is not { } state || !(state.Tabs.Any(t => t.Button.bounds.Contains(x, y)) || (state.SearchOpen && SearchField(__instance, state).Contains(x, y)));

        private static bool ClickTab(CraftingPage page, PageState state, int x, int y)
        {
            bool used = false;
            Guard(instance, LayoutPatch, () =>
            {
                if (state.SearchOpen && SearchField(page, state).Contains(x, y))
                {
                    StartTyping(state);
                    used = true;
                    return;
                }
                if (state.Typing)
                    state.Typing = false; // clicked elsewhere: the keyboard goes back to the game
                foreach (var (group, _, button) in state.Tabs)
                {
                    if (!button.bounds.Contains(x, y) || (state.SearchOpen && !state.Beside && group.Id != SearchTab))
                        continue;
                    used = true;
                    if (group.Id == SearchTab)
                        ToggleSearch(page, state);
                    else
                        OpenTab(page, state, group.Id);
                    return;
                }
            });
            return used;
        }

        private static void OpenTab(CraftingPage page, PageState state, string tab)
        {
            CloseSearch(state);
            state.Tab = tab;
            lastTab.Value[page.cooking ? 1 : 0] = tab;
            if (Val(KeyOpen) == 1)
            {
                if (page.cooking)
                    Layout.LastCookTab = tab;
                else
                    Layout.LastTab = tab;
                Mod.SaveConfig();
            }
            page.currentCraftingPage = 0;
            Game1.playSound("smallSelect");
            Relayout(page);
        }

        private static void ToggleSearch(CraftingPage page, PageState state)
        {
            if (state.SearchOpen)
                CloseSearch(state);
            else
            {
                state.Box ??= new TextBox(Game1.content.Load<Texture2D>("LooseSprites\\textBox"), null, Game1.smallFont, Game1.textColor) { textLimit = 24 };
                state.Box.Text = state.LastText = "";
                state.SearchOpen = true;
                StartTyping(state);
            }
            page.currentCraftingPage = 0;
            Game1.playSound("smallSelect");
            Relayout(page);
        }

        private static void CloseSearch(PageState state)
        {
            state.SearchOpen = state.Typing = false;
            if (state.Box != null)
            {
                state.Box.Selected = false;
                state.Box.Text = state.LastText = "";
            }
        }

        private static void StartTyping(PageState state)
        {
            if (state.Box == null)
                return;
            typing.Value = state;
            state.Typing = true;
            state.Box.Selected = true;
            if (Game1.options.gamepadControls && !Game1.lastCursorMotionWasMouse)
            {
                Game1.showTextEntry(state.Box);
                state.ScreenKeys = true;
            }
        }

        /// <summary>The search field in the grid's top row (left of the search button when the tabs are there too).</summary>
        private static Rectangle SearchField(CraftingPage page, PageState state)
        {
            int right = GridX(page) + 712;
            if (!state.Beside && state.Tabs.Count > 0)
                right = Math.Min(right, state.Tabs[^1].Button.bounds.X - 8);
            return new Rectangle(GridX(page), GridY(page) + 8, right - GridX(page), 48);
        }

        /// <summary>Typing must not press the game's menu keys (E would close the menu).</summary>
        private static bool GameMenuKey_Prefix(GameMenu __instance, Keys key)
            => __instance.GetCurrentPage() is not CraftingPage page || !UseKey(page, key);

        private static bool Key_Prefix(CraftingPage __instance, Keys key) => !UseKey(__instance, key);

        /// <summary>Keys for the search field, and P to pin. Returns whether the key was used up.</summary>
        private static bool UseKey(CraftingPage page, Keys key)
        {
            if (StateOf(page) is not { } state)
                return false;
            if (state.Typing)
            {
                if (key is Keys.Escape or Keys.Enter)
                {
                    Guard(instance, LayoutPatch, () =>
                    {
                        if (key == Keys.Escape)
                            ToggleSearch(page, state);
                        else
                            state.Typing = false; // keep the results
                    });
                }
                return Game1.textEntry == null;
            }
            if (key != Keys.P || page.hoverRecipe == null || Game1.options.doesInputListContain(Game1.options.menuButton, key))
                return false;
            Guard(instance, LayoutPatch, () =>
            {
                string id = Key(page.hoverRecipe.name, page.cooking);
                TogglePin(id);
                Game1.playSound(Layout.Pinned.Contains(id) ? "coin" : "dwop");
                Mod.SaveConfig();
                Relayout(page);
            });
            return true;
        }

        private static void Hover_Postfix(CraftingPage __instance, int x, int y)
        {
            if (StateOf(__instance) is not { } state)
                return;
            string? text = HoverText(__instance, state, x, y);
            if (text != null)
                __instance.hoverText = text;
        }

        /// <summary>The name under the cursor for tabs and group labels.</summary>
        private static string? HoverText(CraftingPage page, PageState state, int x, int y)
        {
            foreach (var (group, count, button) in state.Tabs)
            {
                if (button.bounds.Contains(x, y) && !(state.SearchOpen && !state.Beside && group.Id != SearchTab))
                    return group.Id == SearchTab ? Tr.T(state.SearchOpen ? "Close search" : "Search recipes") : $"{Tr.T(group.Name)} ({count})" + AlsoHere(group.Id, page.cooking);
            }
            foreach (var cell in state.Plan.Cells)
            {
                if (cell.Entry == null && cell.Page == page.currentCraftingPage && CellBounds(page, cell).Contains(x, y))
                    return Tr.T(FindGroup(cell.Group, page.cooking).Name);
            }
            return null;
        }

        /************ drawing ************/

        private static Rectangle CellBounds(CraftingPage page, Cell cell)
            => new(GridX(page) + cell.Col * 72, GridY(page) + cell.Row * 72, 64, cell.Rows * 72 - 8);

        /// <summary>The page draws its divider after its window and before the recipes: the moment for everything that goes under them.</summary>
        private static void Partition_Postfix(IClickableMenu __instance, SpriteBatch b)
        {
            if (__instance is not CraftingPage page || StateOf(page) is not { } state)
                return;
            Guard(instance, LayoutPatch, () => DrawUnder(page, state, b));
        }

        private static void DrawUnder(CraftingPage page, PageState state, SpriteBatch b)
        {
            int cells = Val(KeyCells, CellsColours);
            foreach (var cell in state.Plan.Cells)
            {
                if (cell.Page != page.currentCraftingPage)
                    continue;
                var r = CellBounds(page, cell);
                var group = FindGroup(cell.Group, page.cooking);
                if (cell.Entry == null)
                {
                    Almanac.Box(b, new Rectangle(r.X - 1, r.Y - 1, 66, 66), 10, 3, Color.Lerp(group.Colour, new Color(255, 236, 190), 0.45f), Color.Lerp(group.Colour, new Color(90, 45, 20), 0.5f));
                    Ui.IconAt(b, group.Icon, r.X + 8, r.Y + 8, 48);
                    continue;
                }
                if (cells == CellsColours)
                {
                    var own = cell.Entry.Group == cell.Group || cell.Group is PinnedGroup or HiddenTab ? group : FindGroup(cell.Entry.Group, page.cooking);
                    Almanac.RoundRect(b, new Rectangle(r.X - 2, r.Y - 2, 68, r.Height + 4), 10, own.Colour * 0.26f);
                }
                else if (cells == CellsSlots)
                    b.Draw(Game1.menuTexture, r, Game1.getSourceRectForStandardTileSheet(Game1.menuTexture, 10), Color.White * 0.8f);
            }
            if (state.Plan.Empty)
            {
                string text = state.SearchOpen && state.LastText.Length > 0 ? Tr.T("No recipe has that in its name.") : Val(KeyReady) == 2 ? Tr.T("Nothing you can craft right now. (G-Core shows only recipes you have the materials for.)") : Tr.T("No recipes here.");
                text = Game1.parseText(Tr.T(text), Game1.smallFont, 680);
                Utility.drawTextWithShadow(b, text, Game1.smallFont, new Vector2(GridX(page) + 12, GridY(page) + 88), Game1.textColor);
            }

            foreach (var (group, _, button) in state.Tabs)
            {
                bool search = group.Id == SearchTab;
                if (state.SearchOpen && !state.Beside && !search)
                    continue; // the search field is in their place
                bool open = search ? state.SearchOpen : !state.SearchOpen && group.Id == state.Tab;
                var r = button.bounds;
                if (state.Beside && open)
                {
                    r.X -= 8;
                    r.Width += 8;
                }
                Almanac.Box(b, r, 8, 3, open ? new Color(255, 232, 180) : new Color(236, 182, 108), new Color(110, 52, 18));
                if (!search)
                    Ui.Fill(b, state.Beside ? new Rectangle(r.X + 5, r.Y + 6, 4, r.Height - 12) : new Rectangle(r.X + 6, r.Bottom - 8, r.Width - 12, 4), group.Colour);
                int icon = Math.Min(48, Math.Min(r.Width, r.Height) - 8);
                icon = icon >= 48 ? 48 : icon >= 32 ? 32 : icon;
                Ui.IconAt(b, group.Icon, r.Center.X - icon / 2 + (state.Beside ? 2 : 0), r.Center.Y - icon / 2 - (state.Beside ? 0 : 1), icon);
            }

            if (state.SearchOpen && state.Box != null)
            {
                var field = SearchField(page, state);
                state.Box.X = field.X;
                state.Box.Y = field.Y;
                state.Box.Width = field.Width;
                state.Box.Height = field.Height;
                state.Box.Draw(b);
                if (state.LastText.Length == 0)
                    Ui.Text(b, "Type a recipe's name", field.X + 24, field.Y + 12, Ui.Disabled);
            }
        }
    }
}
