using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.ItemTypeDefinitions;
using StardewValley.Menus;
using SObject = StardewValley.Object;

namespace ValleyTools.Framework
{
    /// <summary>
    /// The Stardew G-Core item spawner: a shelf list on the left, a grid of every item in the game on the right
    /// and a counter along the bottom for quality and amount. Click an item to put it in the backpack.
    /// </summary>
    internal sealed class ItemSpawnerMenu : IClickableMenu
    {
        private const int Pad = 44;
        private const int Slot = 64;
        private const int Cell = 72;
        private const int MaxAmount = 999;

        /// <summary>One entry of the item list (the real item is only created when it scrolls into view).</summary>
        private sealed class Entry
        {
            public Entry(ParsedItemData data, int shelf)
            {
                this.Data = data;
                this.Shelf = shelf;
                this.Name = data.DisplayName ?? data.InternalName ?? data.ItemId;
            }

            public ParsedItemData Data { get; }
            public int Shelf { get; }
            public string Name { get; }
            public Item? Sample { get; set; }
            public bool SampleFailed { get; set; }
        }

        private sealed record Shelf(string Name, string IconItem);

        private static readonly Shelf[] Shelves =
        {
            new("Everything", "(O)74"),
            new("Farm & forage", "(O)24"),
            new("Seeds", "(O)472"),
            new("Fishing", "(O)128"),
            new("Gems & ores", "(O)66"),
            new("Food & artisan", "(O)348"),
            new("Resources", "(O)388"),
            new("Machines", "(BC)12"),
            new("Tools & weapons", "(W)4"),
            new("Rings & trinkets", "(O)529"),
            new("Clothing", "(H)0"),
            new("Furniture & decor", "(F)0"),
            new("Other", "(O)102"),
        };

        private static readonly string[] QualityNames = { "Normal quality", "Silver quality", "Gold quality", "Iridium quality" };
        private static readonly int[] QualityValues = { SObject.lowQuality, SObject.medQuality, SObject.highQuality, SObject.bestQuality };
        private static readonly int[] QuickAmounts = { 1, 10, 100, MaxAmount };

        /// <summary>The menu to return to when this one closes (our tools menu).</summary>
        private readonly IClickableMenu? previous;
        private readonly List<Entry> all = new();
        private readonly List<Entry> shown = new();
        private readonly Item?[] shelfIcons = new Item?[Shelves.Length];
        private readonly TextBox search;

        private int shelf;
        private int quality;
        private int amount = 1;
        private int scrollRow;
        private int focus = -1;
        private string lastQuery = "";
        private bool wantSearch;
        private bool draggingThumb;
        private bool closing;
        private Entry? hovered;
        private string? hoverText;
        private Entry? flashed;
        private int flashTicks;

        // layout
        private Rectangle header, searchRect, sidebar, grid, footer, scrollUp, scrollDown, scrollTrack, amountBox, minusRect, plusRect;
        private readonly Rectangle[] shelfRects = new Rectangle[Shelves.Length];
        private readonly Rectangle[] qualityRects = new Rectangle[4];
        private readonly Rectangle[] quickRects = new Rectangle[QuickAmounts.Length];
        private int columns = 1, visibleRows = 1, gridLeft;

        public ItemSpawnerMenu(IClickableMenu? previous)
        {
            this.previous = previous;
            this.search = new TextBox(Game1.content.Load<Texture2D>("LooseSprites\\textBox"), null, Game1.smallFont, Game1.textColor)
            {
                textLimit = 30,
            };
            if (previous != null)
            {
                this.exitFunction = () =>
                {
                    if (Game1.activeClickableMenu == null)
                        Game1.activeClickableMenu = previous;
                };
            }

            this.LoadItems();
            for (int i = 0; i < Shelves.Length; i++)
                this.shelfIcons[i] = TryCreate(Shelves[i].IconItem);
            this.Layout();
            this.Refresh();
            Game1.playSound("bigSelect");
        }

        public bool IsTyping => this.search.Selected;

        /************ items ************/

        private void LoadItems()
        {
            foreach (var type in ItemRegistry.ItemTypes)
            {
                IEnumerable<string> ids;
                try
                {
                    ids = type.GetAllIds().ToList();
                }
                catch (Exception ex)
                {
                    ModEntry.Instance.LogOnce("spawner.type." + type.Identifier, $"Item spawner skipped item type {type.Identifier}: {ex.Message}");
                    continue;
                }

                foreach (string id in ids)
                {
                    try
                    {
                        var data = type.GetData(id);
                        if (data == null || data.IsErrorItem)
                            continue;
                        this.all.Add(new Entry(data, ShelfOf(data)));
                    }
                    catch
                    {
                        // a broken item from a content pack: leave it out
                    }
                }
            }
        }

        /// <summary>Which shelf an item sits on (0 is "Everything").</summary>
        private static int ShelfOf(ParsedItemData data)
        {
            switch (data.ItemType.Identifier)
            {
                case "(BC)": return 7;
                case "(T)":
                case "(W)": return 8;
                case "(TR)": return 9;
                case "(H)":
                case "(B)":
                case "(S)":
                case "(P)": return 10;
                case "(F)":
                case "(WP)":
                case "(FL)":
                case "(M)": return 11;
            }
            return data.Category switch
            {
                SObject.VegetableCategory or SObject.FruitsCategory or SObject.flowersCategory or SObject.GreensCategory
                    or SObject.MilkCategory or SObject.EggCategory or SObject.meatCategory or SObject.sellAtPierresAndMarnies => 1,
                SObject.SeedsCategory or SObject.fertilizerCategory => 2,
                SObject.FishCategory or SObject.sellAtFishShopCategory or SObject.baitCategory or SObject.tackleCategory or SObject.junkCategory => 3,
                SObject.GemCategory or SObject.mineralsCategory or SObject.metalResources => 4,
                SObject.artisanGoodsCategory or SObject.syrupCategory or SObject.CookingCategory or SObject.ingredientsCategory => 5,
                SObject.buildingResources or SObject.monsterLootCategory or SObject.CraftingCategory => 6,
                SObject.ringCategory => 9,
                SObject.furnitureCategory => 11,
                _ => 12,
            };
        }

        /// <summary>Quality only matters for things that are sold or eaten by quality.</summary>
        private static bool TakesQuality(ParsedItemData data)
        {
            if (data.ItemType.Identifier != "(O)")
                return false;
            return data.Category is SObject.VegetableCategory or SObject.FruitsCategory or SObject.flowersCategory or SObject.GreensCategory
                or SObject.MilkCategory or SObject.EggCategory or SObject.meatCategory or SObject.sellAtPierresAndMarnies
                or SObject.FishCategory or SObject.artisanGoodsCategory or SObject.syrupCategory;
        }

        private static Item? TryCreate(string qualifiedId, int amount = 1, int quality = 0)
        {
            try
            {
                return ItemRegistry.Create(qualifiedId, amount, quality, allowNull: true);
            }
            catch
            {
                return null;
            }
        }

        private Item? SampleOf(Entry entry)
        {
            if (entry.Sample == null && !entry.SampleFailed)
            {
                entry.Sample = TryCreate(entry.Data.QualifiedItemId);
                entry.SampleFailed = entry.Sample == null;
            }
            if (entry.Sample != null && TakesQuality(entry.Data))
                entry.Sample.Quality = QualityValues[this.quality];
            return entry.Sample;
        }

        private void Refresh(bool keepScroll = false)
        {
            string query = this.search.Text?.Trim() ?? "";
            this.shown.Clear();
            foreach (var entry in this.all)
            {
                if (this.shelf != 0 && entry.Shelf != this.shelf)
                    continue;
                if (query.Length > 0
                    && !entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                    && !(entry.Data.InternalName?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false))
                    continue;
                this.shown.Add(entry);
            }
            if (!keepScroll)
            {
                this.scrollRow = 0;
                this.focus = -1;
            }
            this.ClampScroll();
        }

        /************ spawning ************/

        private void Spawn(Entry entry, int count)
        {
            var player = Game1.player;
            if (player == null)
                return;
            int q = TakesQuality(entry.Data) ? QualityValues[this.quality] : 0;
            var item = TryCreate(entry.Data.QualifiedItemId, 1, q);
            if (item == null)
            {
                Game1.playSound("cancel");
                return;
            }
            item.Stack = Math.Clamp(count, 1, Math.Max(1, item.maximumStackSize()));
            int stack = item.Stack;

            var left = player.addItemToInventory(item);
            if (left != null && left.Stack > 0)
            {
                Game1.createItemDebris(left, player.getStandingPosition(), player.FacingDirection, player.currentLocation);
                Game1.playSound("throwDownITem");
                Game1.showGlobalMessage(left.Stack == stack ? "Backpack full: dropped at your feet." : "Backpack full: the rest was dropped at your feet.");
            }
            else
                Game1.playSound("coin");

            this.flashed = entry;
            this.flashTicks = 18;
        }

        /************ layout ************/

        private void Layout()
        {
            var vp = Game1.uiViewport;
            this.width = Math.Min(1280, vp.Width - 64);
            this.height = Math.Min(880, vp.Height - 64);
            this.xPositionOnScreen = (vp.Width - this.width) / 2;
            this.yPositionOnScreen = (vp.Height - this.height) / 2;
            this.initializeUpperRightCloseButton();

            var inner = new Rectangle(this.xPositionOnScreen + Pad, this.yPositionOnScreen + Pad - 4, this.width - Pad * 2, this.height - Pad * 2 + 4);
            this.header = new Rectangle(inner.X, inner.Y, inner.Width, 60);
            int searchWidth = Math.Min(420, inner.Width / 2 - 40);
            this.searchRect = new Rectangle(inner.Right - searchWidth - 24, inner.Y + 6, searchWidth, 48);
            this.search.X = this.searchRect.X;
            this.search.Y = this.searchRect.Y;
            this.search.Width = searchWidth;

            this.footer = new Rectangle(inner.X, inner.Bottom - 64, inner.Width, 64);
            int bodyTop = this.header.Bottom + 16;
            int bodyBottom = this.footer.Y - 16;

            // shelves
            int sideWidth = Math.Clamp(inner.Width / 4, 200, 270);
            this.sidebar = new Rectangle(inner.X, bodyTop, sideWidth, bodyBottom - bodyTop);
            int shelfHeight = Math.Clamp((this.sidebar.Height + 4) / Shelves.Length - 4, 30, 48);
            for (int i = 0; i < Shelves.Length; i++)
                this.shelfRects[i] = new Rectangle(this.sidebar.X, this.sidebar.Y + i * (shelfHeight + 4), sideWidth, shelfHeight);

            // grid + scrollbar
            this.grid = new Rectangle(this.sidebar.Right + 20, bodyTop, inner.Right - (this.sidebar.Right + 20) - 56, bodyBottom - bodyTop);
            this.columns = Math.Max(1, this.grid.Width / Cell);
            this.visibleRows = Math.Max(1, this.grid.Height / Cell);
            this.gridLeft = this.grid.X + (this.grid.Width - this.columns * Cell) / 2;
            int sx = this.grid.Right + 8;
            this.scrollUp = new Rectangle(sx, this.grid.Y, 44, 48);
            this.scrollDown = new Rectangle(sx, this.grid.Bottom - 48, 44, 48);
            this.scrollTrack = new Rectangle(sx + 10, this.scrollUp.Bottom + 4, 24, this.scrollDown.Y - this.scrollUp.Bottom - 8);

            // footer: quality, then amount
            int x = this.footer.X + 8;
            int cy = this.footer.Center.Y;
            x += (int)Ui.Measure("Quality").X + 16;
            for (int i = 0; i < 4; i++)
            {
                this.qualityRects[i] = new Rectangle(x, cy - 26, 52, 52);
                x += 56;
            }
            x += 32 + (int)Ui.Measure("Amount").X + 16;
            this.minusRect = new Rectangle(x, cy - 16, 28, 32);
            x += 36;
            this.amountBox = new Rectangle(x, cy - 24, 80, 48);
            x += 88;
            this.plusRect = new Rectangle(x, cy - 16, 28, 32);
            x += 44;
            for (int i = 0; i < QuickAmounts.Length; i++)
            {
                int w = Ui.ButtonWidth(AmountText(QuickAmounts[i]));
                this.quickRects[i] = new Rectangle(x, cy - 24, w, 48);
                x += w + 6;
            }

            this.ClampScroll();
        }

        private static string AmountText(int value) => value >= MaxAmount ? "Max" : value.ToString();

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
        {
            base.gameWindowSizeChanged(oldBounds, newBounds);
            this.Layout();
        }

        private int TotalRows => (this.shown.Count + this.columns - 1) / this.columns;
        private int MaxScroll => Math.Max(0, this.TotalRows - this.visibleRows);
        private void ClampScroll() => this.scrollRow = Math.Clamp(this.scrollRow, 0, this.MaxScroll);

        private Rectangle SlotRect(int index)
        {
            int row = index / this.columns - this.scrollRow;
            int col = index % this.columns;
            return new Rectangle(this.gridLeft + col * Cell + (Cell - Slot) / 2, this.grid.Y + row * Cell + (Cell - Slot) / 2, Slot, Slot);
        }

        private bool IsVisible(int index)
        {
            int row = index / this.columns;
            return row >= this.scrollRow && row < this.scrollRow + this.visibleRows;
        }

        private int SlotAt(int x, int y)
        {
            if (!this.grid.Contains(x, y))
                return -1;
            int start = this.scrollRow * this.columns;
            int end = Math.Min(this.shown.Count, start + this.visibleRows * this.columns);
            for (int i = start; i < end; i++)
            {
                if (this.SlotRect(i).Contains(x, y))
                    return i;
            }
            return -1;
        }

        private Rectangle ThumbRect()
        {
            int max = this.MaxScroll;
            const int thumbH = 40;
            float t = max == 0 ? 0 : this.scrollRow / (float)max;
            return new Rectangle(this.scrollTrack.X, this.scrollTrack.Y + (int)(t * (this.scrollTrack.Height - thumbH)), 24, thumbH);
        }

        /************ actions ************/

        private void SetShelf(int index)
        {
            index = (index % Shelves.Length + Shelves.Length) % Shelves.Length;
            if (index == this.shelf)
                return;
            this.shelf = index;
            this.Refresh();
            Game1.playSound("smallSelect");
        }

        private void SetQuality(int index)
        {
            index = Math.Clamp(index, 0, 3);
            if (index == this.quality)
                return;
            this.quality = index;
            Game1.playSound("drumkit6");
        }

        private void SetAmount(int value)
        {
            value = Math.Clamp(value, 1, MaxAmount);
            if (value == this.amount)
                return;
            this.amount = value;
            Game1.playSound("smallSelect");
        }

        private void Scroll(int delta)
        {
            int before = this.scrollRow;
            this.scrollRow += delta;
            this.ClampScroll();
            if (before != this.scrollRow)
                Game1.playSound("shiny4");
        }

        /// <summary>Gamepad/arrow keys: move a highlight over the grid and park the cursor on it.</summary>
        private void MoveFocus(int delta)
        {
            if (this.shown.Count == 0)
                return;
            int first = this.scrollRow * this.columns;
            int target = this.focus < 0 || !this.IsVisible(this.focus) ? first : Math.Clamp(this.focus + delta, 0, this.shown.Count - 1);
            this.focus = target;
            int row = target / this.columns;
            if (row < this.scrollRow)
                this.scrollRow = row;
            else if (row >= this.scrollRow + this.visibleRows)
                this.scrollRow = row - this.visibleRows + 1;
            this.ClampScroll();
            Game1.setMousePosition(this.SlotRect(target).Center, true);
            Game1.playSound("shiny4");
        }

        /************ input ************/

        public override bool overrideSnappyMenuCursorMovementBan() => true;

        public override void snapToDefaultClickableComponent()
        {
            // free cursor plus our own grid focus
        }

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            if (this.upperRightCloseButton != null && this.upperRightCloseButton.containsPoint(x, y))
            {
                this.exitThisMenu();
                return;
            }

            bool inSearch = this.searchRect.Contains(x, y);
            this.wantSearch = inSearch;
            this.search.Selected = inSearch;
            if (inSearch)
            {
                Game1.playSound("smallSelect");
                return;
            }

            for (int i = 0; i < Shelves.Length; i++)
            {
                if (this.shelfRects[i].Contains(x, y))
                {
                    this.SetShelf(i);
                    return;
                }
            }

            for (int i = 0; i < 4; i++)
            {
                if (this.qualityRects[i].Contains(x, y))
                {
                    this.SetQuality(i);
                    return;
                }
            }

            bool shift = Game1.oldKBState.IsKeyDown(Keys.LeftShift) || Game1.oldKBState.IsKeyDown(Keys.RightShift);
            if (this.minusRect.Contains(x, y))
            {
                this.SetAmount(this.amount - (shift ? 10 : 1));
                return;
            }
            if (this.plusRect.Contains(x, y))
            {
                this.SetAmount(this.amount == 1 && shift ? 10 : this.amount + (shift ? 10 : 1));
                return;
            }
            for (int i = 0; i < QuickAmounts.Length; i++)
            {
                if (this.quickRects[i].Contains(x, y))
                {
                    this.SetAmount(QuickAmounts[i]);
                    return;
                }
            }

            if (this.MaxScroll > 0)
            {
                if (this.scrollUp.Contains(x, y))
                {
                    this.Scroll(-1);
                    return;
                }
                if (this.scrollDown.Contains(x, y))
                {
                    this.Scroll(1);
                    return;
                }
                if (new Rectangle(this.scrollTrack.X - 8, this.scrollTrack.Y, this.scrollTrack.Width + 16, this.scrollTrack.Height).Contains(x, y))
                {
                    this.draggingThumb = true;
                    this.leftClickHeld(x, y);
                    return;
                }
            }

            int slot = this.SlotAt(x, y);
            if (slot >= 0)
            {
                this.focus = slot;
                this.Spawn(this.shown[slot], this.amount);
            }
        }

        public override void receiveRightClick(int x, int y, bool playSound = true)
        {
            int slot = this.SlotAt(x, y);
            if (slot >= 0)
            {
                this.focus = slot;
                this.Spawn(this.shown[slot], 1);
            }
        }

        public override void leftClickHeld(int x, int y)
        {
            if (!this.draggingThumb)
                return;
            float t = (y - this.scrollTrack.Y) / (float)Math.Max(1, this.scrollTrack.Height);
            int target = (int)Math.Round(Math.Clamp(t, 0f, 1f) * this.MaxScroll);
            if (target != this.scrollRow)
            {
                this.scrollRow = target;
                Game1.playSound("shiny4");
            }
        }

        public override void releaseLeftClick(int x, int y)
        {
            this.draggingThumb = false;
        }

        public override void receiveScrollWheelAction(int direction)
        {
            Point mouse = new(Game1.getMouseX(true), Game1.getMouseY(true));
            if (this.sidebar.Contains(mouse))
                this.SetShelf(this.shelf + (direction > 0 ? -1 : 1));
            else if (this.amountBox.Contains(mouse) || this.minusRect.Contains(mouse) || this.plusRect.Contains(mouse))
                this.SetAmount(this.amount + (direction > 0 ? 1 : -1));
            else
                this.Scroll(direction > 0 ? -1 : 1);
        }

        public override void receiveKeyPress(Keys key)
        {
            if (this.closing)
                return;
            if (this.search.Selected)
            {
                if (key is Keys.Escape or Keys.Enter or Keys.Tab)
                {
                    this.wantSearch = false;
                    this.search.Selected = false;
                }
                return; // typed letters go to the search box, never close the menu
            }

            if (key == Keys.Escape || Game1.options.doesInputListContain(Game1.options.menuButton, key))
            {
                this.exitThisMenu();
                return;
            }

            switch (key)
            {
                case Keys.Left: this.MoveFocus(-1); break;
                case Keys.Right: this.MoveFocus(1); break;
                case Keys.Up: this.MoveFocus(-this.columns); break;
                case Keys.Down: this.MoveFocus(this.columns); break;
                case Keys.PageUp: this.SetShelf(this.shelf - 1); break;
                case Keys.PageDown: this.SetShelf(this.shelf + 1); break;
                case Keys.Enter:
                    if (this.focus >= 0 && this.focus < this.shown.Count)
                        this.Spawn(this.shown[this.focus], this.amount);
                    break;
            }
        }

        public override void receiveGamePadButton(Buttons button)
        {
            if (this.closing)
                return;
            switch (button)
            {
                case Buttons.LeftShoulder: this.SetShelf(this.shelf - 1); break;
                case Buttons.RightShoulder: this.SetShelf(this.shelf + 1); break;
                case Buttons.LeftTrigger: this.SetQuality(this.quality - 1); break;
                case Buttons.RightTrigger: this.SetQuality(this.quality + 1); break;
                case Buttons.DPadLeft: this.MoveFocus(-1); break;
                case Buttons.DPadRight: this.MoveFocus(1); break;
                case Buttons.DPadUp: this.MoveFocus(-this.columns); break;
                case Buttons.DPadDown: this.MoveFocus(this.columns); break;
                case Buttons.Y:
                    {
                        int next = Array.FindIndex(QuickAmounts, a => a > this.amount);
                        this.SetAmount(next < 0 ? QuickAmounts[0] : QuickAmounts[next]);
                        break;
                    }
                case Buttons.B:
                    if (this.search.Selected)
                    {
                        this.wantSearch = false;
                        this.search.Selected = false;
                    }
                    else
                        this.exitThisMenu();
                    break;
            }
        }

        public override bool readyToClose() => !this.search.Selected;

        protected override void cleanupBeforeExit()
        {
            this.closing = true;
            this.wantSearch = false;
            this.search.Selected = false;
            base.cleanupBeforeExit();
        }

        public override void update(GameTime time)
        {
            base.update(time);
            // the game's click handling can drop the keyboard subscriber; take it back while the box is wanted
            if (this.wantSearch && !this.closing && (!this.search.Selected || Game1.keyboardDispatcher.Subscriber != this.search))
            {
                this.search.Selected = false;
                this.search.Selected = true;
            }
            string query = this.search.Text ?? "";
            if (query != this.lastQuery)
            {
                this.lastQuery = query;
                this.Refresh();
            }
            if (this.flashTicks > 0 && --this.flashTicks == 0)
                this.flashed = null;
        }

        public override void performHoverAction(int x, int y)
        {
            this.upperRightCloseButton?.tryHover(x, y);
            this.hovered = null;
            this.hoverText = null;

            int slot = this.SlotAt(x, y);
            if (slot >= 0)
            {
                this.hovered = this.shown[slot];
                return;
            }
            for (int i = 0; i < 4; i++)
            {
                if (this.qualityRects[i].Contains(x, y))
                    this.hoverText = QualityNames[i] + "\nApplies to crops, forage, fish, animal products and artisan goods.";
            }
            if (this.minusRect.Contains(x, y) || this.plusRect.Contains(x, y))
                this.hoverText = "Shift-click: change by 10";
            if (this.amountBox.Contains(x, y))
                this.hoverText = "How many to add with a left-click. Items that don't stack always come one at a time.";
        }

        /************ drawing ************/

        public override void draw(SpriteBatch b)
        {
            if (!Game1.options.showMenuBackground)
                b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.45f);
            else
                this.drawBackground(b);

            Point mouse = new(Game1.getMouseX(true), Game1.getMouseY(true));
            drawTextureBox(b, this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height, Color.White);

            this.DrawHeader(b);
            this.DrawShelves(b, mouse);
            this.DrawGrid(b, mouse);
            this.DrawFooter(b, mouse);

            this.upperRightCloseButton?.draw(b);

            if (this.hovered != null)
            {
                var item = this.SampleOf(this.hovered);
                if (item != null)
                    drawToolTip(b, item.getDescription(), item.DisplayName, item);
                else
                    drawHoverText(b, this.hovered.Name, Game1.smallFont);
            }
            else if (this.hoverText != null)
                drawHoverText(b, Game1.parseText(this.hoverText, Game1.smallFont, 420), Game1.smallFont);

            this.drawMouse(b);
        }

        private void DrawHeader(SpriteBatch b)
        {
            Ui.IconAt(b, "spawner", this.header.X + 4, this.header.Y + 6, 48);
            string title = Ui.Fit("Item Spawner", this.searchRect.X - this.header.X - 220, Game1.dialogueFont);
            Utility.drawTextWithShadow(b, title, Game1.dialogueFont, new Vector2(this.header.X + 64, this.header.Y + 8), Game1.textColor);
            string count = this.shown.Count == 1 ? "1 item" : $"{this.shown.Count} items";
            float titleWidth = Game1.dialogueFont.MeasureString(title).X;
            int countX = this.header.X + 64 + (int)titleWidth + 20;
            if (countX + Ui.Measure(count).X < this.searchRect.X - 16)
                Ui.Text(b, count, countX, this.header.Y + 20, Ui.Disabled);

            this.search.Draw(b);
            if (string.IsNullOrEmpty(this.search.Text) && !this.search.Selected)
            {
                Ui.IconAt(b, "search", this.searchRect.Right - 44, this.searchRect.Y + 8, 32);
                Ui.Text(b, Ui.Fit("Find an item...", this.searchRect.Width - 72), this.searchRect.X + 16, this.searchRect.Y + 12, Ui.Disabled);
            }

            Ui.Fill(b, new Rectangle(this.header.X, this.header.Bottom + 4, this.header.Width, 4), new Color(180, 120, 60) * 0.5f);
        }

        private void DrawShelves(SpriteBatch b, Point mouse)
        {
            for (int i = 0; i < Shelves.Length; i++)
            {
                var r = this.shelfRects[i];
                bool current = i == this.shelf;
                bool hover = r.Contains(mouse);
                Color tint = current ? new Color(170, 230, 140) : hover ? Color.Wheat : Color.White;
                drawTextureBox(b, Game1.mouseCursors, Ui.ButtonBox, r.X, r.Y, r.Width, r.Height, tint, 4f, false, -1f);

                int iconSize = Math.Min(40, r.Height - 6);
                int textX = r.X + 12;
                var icon = this.shelfIcons[i];
                if (icon != null)
                {
                    // drawInMenu centres the sprite on location + (32, 32) whatever the scale, so aim the 64px box's centre at the icon slot's centre
                    float scale = iconSize / 64f;
                    var centre = new Vector2(r.X + 8 + iconSize / 2f, r.Center.Y);
                    icon.drawInMenu(b, centre - new Vector2(32, 32), scale, 1f, 0.9f, StackDrawType.Hide, Color.White, false);
                    textX = r.X + 12 + iconSize;
                }
                string text = Ui.Fit(Shelves[i].Name, r.Right - textX - 10);
                Ui.TextMid(b, text, r, textX - r.X);
            }
        }

        private void DrawGrid(SpriteBatch b, Point mouse)
        {
            if (this.shown.Count == 0)
            {
                string text = string.IsNullOrWhiteSpace(this.search.Text) ? "Nothing on this shelf." : $"No item matches \"{this.search.Text.Trim()}\".";
                Ui.Text(b, Ui.Fit(text, this.grid.Width - 20), this.grid.X + 12, this.grid.Y + 12, Ui.Disabled);
                return;
            }

            var slotSource = Game1.getSourceRectForStandardTileSheet(Game1.menuTexture, 10);
            int start = this.scrollRow * this.columns;
            int end = Math.Min(this.shown.Count, start + this.visibleRows * this.columns);
            for (int i = start; i < end; i++)
            {
                var entry = this.shown[i];
                var r = this.SlotRect(i);
                bool hover = r.Contains(mouse);
                Color slotTint = entry == this.flashed ? new Color(170, 230, 140) : hover || i == this.focus ? Ui.Highlight : Color.White;
                b.Draw(Game1.menuTexture, r, slotSource, slotTint);

                var item = this.SampleOf(entry);
                if (item != null)
                {
                    try
                    {
                        float scale = hover ? 1.08f : 1f;
                        var at = new Vector2(r.X - (scale - 1f) * 32f, r.Y - (scale - 1f) * 32f);
                        item.drawInMenu(b, at, scale, 1f, 0.9f, StackDrawType.Draw, Color.White, true);
                    }
                    catch
                    {
                        entry.Sample = null;
                        entry.SampleFailed = true;
                    }
                }
                else
                    Ui.TextMid(b, "?", r, 26, Ui.Disabled);
            }

            if (this.MaxScroll > 0)
            {
                Ui.Sprite(b, Ui.ScrollUp, this.scrollUp.X, this.scrollUp.Y);
                Ui.Sprite(b, Ui.ScrollDown, this.scrollDown.X, this.scrollDown.Y);
                drawTextureBox(b, Game1.mouseCursors, Ui.SliderTrack, this.scrollTrack.X, this.scrollTrack.Y, this.scrollTrack.Width, this.scrollTrack.Height, Color.White, 4f, false, -1f);
                var thumb = this.ThumbRect();
                Ui.Sprite(b, Ui.ScrollThumb, thumb.X, thumb.Y);
            }
        }

        private void DrawFooter(SpriteBatch b, Point mouse)
        {
            Ui.Fill(b, new Rectangle(this.footer.X, this.footer.Y - 8, this.footer.Width, 4), new Color(180, 120, 60) * 0.5f);

            // quality
            Ui.TextMid(b, "Quality", this.footer, 8);
            for (int i = 0; i < 4; i++)
            {
                var r = this.qualityRects[i];
                bool current = i == this.quality;
                Color tint = current ? new Color(170, 230, 140) : r.Contains(mouse) ? Color.Wheat : Color.White;
                drawTextureBox(b, Game1.mouseCursors, Ui.ButtonBox, r.X, r.Y, r.Width, r.Height, tint, 4f, false, -1f);
                var star = QualityValues[i] switch
                {
                    SObject.bestQuality => new Rectangle(346, 392, 8, 8),
                    SObject.highQuality => new Rectangle(346, 400, 8, 8),
                    _ => new Rectangle(338, 400, 8, 8),
                };
                // normal quality shows a dark outline of a star
                Ui.Sprite(b, star, r.Center.X - 16, r.Center.Y - 16, 4f, i == 0 ? Color.Black * 0.3f : null);
            }

            // amount
            int ax = this.qualityRects[3].Right + 32;
            Ui.TextMid(b, "Amount", new Rectangle(ax, this.footer.Y, 200, this.footer.Height), 0);
            Ui.Sprite(b, Ui.MinusBtn, this.minusRect.X, this.minusRect.Y, 4f, this.amount > 1 ? null : Color.Gray);
            drawTextureBox(b, Game1.mouseCursors, Ui.ButtonBox, this.amountBox.X, this.amountBox.Y, this.amountBox.Width, this.amountBox.Height, Color.White, 4f, false, -1f);
            string value = this.amount.ToString();
            var size = Ui.Measure(value);
            Ui.Text(b, value, this.amountBox.Center.X - (int)(size.X / 2), this.amountBox.Y + (int)((this.amountBox.Height - size.Y) / 2) + 2);
            Ui.Sprite(b, Ui.PlusBtn, this.plusRect.X, this.plusRect.Y, 4f, this.amount < MaxAmount ? null : Color.Gray);
            for (int i = 0; i < QuickAmounts.Length; i++)
            {
                var r = this.quickRects[i];
                Ui.Button(b, r, AmountText(QuickAmounts[i]), r.Contains(mouse), true, this.amount == QuickAmounts[i]);
            }

            // hint
            int hintX = this.quickRects[^1].Right + 24;
            int hintWidth = this.footer.Right - hintX;
            if (hintWidth > 120)
            {
                string hint = Game1.options.gamepadControls
                    ? "A: add   X: add one   LB/RB: shelf   LT/RT: quality   Y: amount"
                    : "Left-click: add   Right-click: add one";
                var lines = Game1.parseText(hint, Game1.smallFont, hintWidth).Split('\n');
                int lineHeight = (int)Ui.Measure("Ay").Y;
                int y = this.footer.Center.Y - lines.Length * lineHeight / 2;
                foreach (string line in lines.Take(2))
                {
                    Ui.Text(b, line, hintX, y, Ui.Disabled);
                    y += lineHeight;
                }
            }
        }
    }
}
