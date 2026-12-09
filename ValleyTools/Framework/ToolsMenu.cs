using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.BellsAndWhistles;
using StardewValley.Menus;

namespace ValleyTools.Framework
{
    /// <summary>A side panel a page can show next to its list (e.g. the teleport map preview).</summary>
    internal interface IPreviewPanel
    {
        void Update();
        void Draw(SpriteBatch b, Rectangle area, Point mouse);
        void Click(int x, int y, Rectangle area);
        void Dispose();
    }

    internal sealed class MenuPage
    {
        public MenuPage(string id, string name, string icon, Func<IEnumerable<MenuOption>> build)
        {
            this.Id = id;
            this.Name = name;
            this.Icon = icon;
            this.Build = build;
        }

        public string Id { get; }
        public string Name { get; }
        public string Icon { get; }
        public Func<IEnumerable<MenuOption>> Build { get; }
        public IPreviewPanel? Preview { get; init; }
        /// <summary>Shown as a tab down the window's left side instead of along the top.</summary>
        public bool Side { get; init; }
        public List<MenuOption> Options { get; } = new();
    }

    /// <summary>The Stardew G-Core window: page tabs along the top (like the game menu), search, favourites strip and a scrolling list of rows.</summary>
    internal sealed class ToolsMenu : IClickableMenu
    {
        private const int Pad = 44;
        private const int TabSize = 64;
        private const int TabGap = 8;
        private const int StarSize = 32;
        private const string FavouritesId = "favourites";

        private readonly ModEntry mod;
        private readonly List<MenuPage> pages;
        private readonly TextBox search;
        private readonly List<MenuOption> rows = new();
        private readonly List<(Rectangle Rect, MenuOption Option)> chips = new();

        private int pageIndex;
        private string lastQuery = "";
        private int scroll; // index of first visible row
        private int visibleCount;
        private int focus = -1;
        private MenuOption? held;
        private bool draggingThumb;
        private KeybindOption? capturing;
        private string? hoverText;
        private bool closing;
        private string? captureHint;
        /// <summary>The player clicked the search box; keep it focused until they leave it.</summary>
        private bool wantSearch;

        // layout
        private Rectangle content, header, favStrip, footer, list, previewArea, scrollUp, scrollDown, scrollTrack, searchRect;

        public ToolsMenu(ModEntry mod, List<MenuPage> pages, string? startPage)
        {
            this.mod = mod;
            this.pages = pages;
            this.search = new TextBox(Game1.content.Load<Texture2D>("LooseSprites\\textBox"), null, Game1.smallFont, Game1.textColor)
            {
                textLimit = 30,
            };
            this.BuildAll();
            int start = this.pages.FindIndex(p => p.Id == startPage);
            this.pageIndex = start >= 0 ? start : this.pages.FindIndex(p => p.Id != FavouritesId);
            if (this.pageIndex < 0)
                this.pageIndex = 0;
            this.Layout();
            this.RefreshRows();
            Game1.playSound("bigSelect");
        }

        public bool IsTyping => this.search.Selected || this.capturing != null;
        private MenuPage Page => this.pages[this.pageIndex];

        /// <summary>Id of the page on screen.</summary>
        public string CurrentPageId => this.Page.Id;
        private bool Searching => !string.IsNullOrWhiteSpace(this.search.Text);
        private IPreviewPanel? ActivePreview => this.Searching ? null : this.Page.Preview;

        /************ building ************/

        /// <summary>Rebuild every page's rows (after waypoints/presets change).</summary>
        public void BuildAll()
        {
            foreach (var page in this.pages)
            {
                page.Options.Clear();
                if (page.Id == FavouritesId)
                    continue;
                foreach (var option in page.Build())
                {
                    option.PageId = page.Id;
                    option.Icon ??= RowIcons.For(option.Id);
                    page.Options.Add(option);
                }
            }

            var fav = this.pages.FirstOrDefault(p => p.Id == FavouritesId);
            if (fav != null)
            {
                fav.Options.AddRange(this.FavouriteOptions());
                if (fav.Options.Count == 0)
                {
                    fav.Options.Add(new NoteOption("fav.none1", "No favourites yet."));
                    fav.Options.Add(new NoteOption("fav.none2", "Click the star at the end of any row to pin it here and to the strip above."));
                }
            }
        }

        public void Rebuild()
        {
            this.BuildAll();
            this.RefreshRows(keepScroll: true);
        }

        private IEnumerable<MenuOption> FavouriteOptions()
        {
            var all = this.pages.Where(p => p.Id != FavouritesId).SelectMany(p => p.Options).GroupBy(o => o.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            foreach (string id in this.mod.Config.Favourites)
            {
                if (all.TryGetValue(id, out var option))
                    yield return option;
            }
        }

        private void RefreshRows(bool keepScroll = false)
        {
            this.rows.Clear();
            string query = this.search.Text?.Trim() ?? "";
            if (query.Length > 0)
            {
                foreach (var page in this.pages.Where(p => p.Id != FavouritesId))
                {
                    var hits = page.Options.Where(o => o is not HeaderOption && o is not NoteOption && o.Matches(query)).ToList();
                    if (hits.Count == 0)
                        continue;
                    this.rows.Add(new HeaderOption(page.Name));
                    this.rows.AddRange(hits);
                }
                if (this.rows.Count == 0)
                    this.rows.Add(new NoteOption("search.none", $"Nothing matches \"{query}\"."));
            }
            else
                this.rows.AddRange(this.Page.Options);

            if (!keepScroll)
            {
                this.scroll = 0;
                this.focus = -1;
            }
            this.Layout();
            this.ClampScroll();
        }

        /************ layout ************/

        private void Layout()
        {
            var vp = Game1.uiViewport;
            int sideRoom = this.pages.Any(p => p.Side) ? TabSize : 0; // the left tab column
            this.width = Math.Min(1240, vp.Width - 64 - sideRoom);
            this.height = Math.Min(860, vp.Height - 150);
            this.xPositionOnScreen = (vp.Width - this.width + sideRoom) / 2;
            this.yPositionOnScreen = (vp.Height - this.height) / 2 + 48; // room for the tabs above
            this.initializeUpperRightCloseButton();

            int ix = this.xPositionOnScreen + Pad, iy = this.yPositionOnScreen + Pad - 4;
            int iw = this.width - Pad * 2, ih = this.height - Pad * 2 + 4;
            this.content = new Rectangle(ix, iy, iw, ih);
            this.header = new Rectangle(ix, iy, iw, 60);
            int searchWidth = Math.Min(400, iw / 2 - 40);
            this.searchRect = new Rectangle(this.content.Right - searchWidth - 24, iy + 6, searchWidth, 48);
            this.search.X = this.searchRect.X;
            this.search.Y = this.searchRect.Y;
            this.search.Width = searchWidth;
            this.favStrip = new Rectangle(ix, this.header.Bottom + 6, iw, 56);
            this.footer = new Rectangle(ix, this.content.Bottom - 30, iw, 30);
            this.content.Height -= 36; // footer line below the list

            int listTop = this.favStrip.Bottom + 14;
            int listWidth = this.content.Width - 56;
            if (this.ActivePreview != null)
            {
                int previewWidth = Math.Min(420, (int)(this.content.Width * 0.42f));
                this.previewArea = new Rectangle(this.content.Right - previewWidth, listTop, previewWidth, this.content.Bottom - listTop);
                listWidth = this.content.Width - previewWidth - 16 - 56;
            }
            else
                this.previewArea = Rectangle.Empty;

            this.list = new Rectangle(this.content.X, listTop, listWidth, this.content.Bottom - listTop);
            int sx = this.list.Right + 8;
            this.scrollUp = new Rectangle(sx, this.list.Y, 44, 48);
            this.scrollDown = new Rectangle(sx, this.list.Bottom - 48, 44, 48);
            this.scrollTrack = new Rectangle(sx + 10, this.scrollUp.Bottom + 4, 24, this.scrollDown.Y - this.scrollUp.Bottom - 8);
        }

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
        {
            base.gameWindowSizeChanged(oldBounds, newBounds);
            this.Layout();
        }

        /// <summary>Assign bounds to the rows that fit from the scroll position.</summary>
        private void PlaceRows()
        {
            int y = this.list.Y;
            this.visibleCount = 0;
            for (int i = 0; i < this.rows.Count; i++)
            {
                var row = this.rows[i];
                if (i < this.scroll || y + row.Height > this.list.Bottom)
                {
                    row.Bounds = Rectangle.Empty;
                    continue;
                }
                row.Bounds = new Rectangle(this.list.X, y, this.list.Width, row.Height);
                y += row.Height;
                this.visibleCount++;
            }
        }

        private int MaxScroll()
        {
            // the largest first-row index that still fills the list
            int h = 0;
            for (int i = this.rows.Count - 1; i >= 0; i--)
            {
                h += this.rows[i].Height;
                if (h > this.list.Height)
                    return i + 1;
            }
            return 0;
        }

        private void ClampScroll() => this.scroll = Math.Clamp(this.scroll, 0, this.MaxScroll());

        private Rectangle StarRect(MenuOption row) => new(row.Bounds.Right - StarSize - 8, row.Bounds.Center.Y - StarSize / 2, StarSize, StarSize);

        /// <summary>The visible part of a page tab: general pages sit on the top edge, feature pages down the left edge.</summary>
        private Rectangle TabRect(int i)
        {
            int slot = 0;
            for (int j = 0; j < i; j++)
            {
                if (this.pages[j].Side == this.pages[i].Side)
                    slot++;
            }
            if (this.pages[i].Side)
            {
                int side = this.SideEdge;
                return new(this.xPositionOnScreen - side + 4, this.yPositionOnScreen + 40 + slot * (side + TabGap), side, side);
            }
            int size = this.TabEdge;
            return new(this.xPositionOnScreen + 40 + slot * (size + TabGap), this.yPositionOnScreen - size + 4, size, size);
        }

        private int TopCount => this.pages.Count(p => !p.Side);
        private int SideCount => this.pages.Count(p => p.Side);

        /// <summary>Tabs shrink a little when there are many pages or the window is small.</summary>
        private int TabEdge => Math.Clamp((this.width - 80) / Math.Max(1, this.TopCount) - TabGap, 44, TabSize);
        private int SideEdge => Math.Clamp((this.height - 80) / Math.Max(1, this.SideCount) - TabGap, 40, TabSize);

        private Rectangle ThumbRect()
        {
            int max = this.MaxScroll();
            int thumbH = 40;
            float t = max == 0 ? 0 : this.scroll / (float)max;
            return new Rectangle(this.scrollTrack.X, this.scrollTrack.Y + (int)(t * (this.scrollTrack.Height - thumbH)), 24, thumbH);
        }

        /************ actions ************/

        private void SwitchPage(int index)
        {
            if (index < 0 || index >= this.pages.Count)
                return;
            this.pageIndex = index;
            this.search.Text = "";
            this.lastQuery = "";
            this.wantSearch = false;
            this.search.Selected = false;
            this.mod.Config.LastPage = this.Page.Id;
            if (this.Page.Id == FavouritesId)
                this.BuildAll();
            this.RefreshRows();
            Game1.playSound("smallSelect");
        }

        private void ToggleFavourite(MenuOption option)
        {
            var favs = this.mod.Config.Favourites;
            if (favs.Remove(option.Id))
                Game1.playSound("trashcan");
            else
            {
                favs.Add(option.Id);
                Game1.playSound("coin");
            }
            this.mod.SaveConfig();
            var fav = this.pages.FirstOrDefault(p => p.Id == FavouritesId);
            if (fav != null)
            {
                fav.Options.Clear();
                fav.Options.AddRange(this.FavouriteOptions());
                if (this.Page == fav && !this.Searching)
                    this.RefreshRows(keepScroll: true);
            }
        }

        private void GoToOption(MenuOption option)
        {
            int index = this.pages.FindIndex(p => p.Id == option.PageId);
            if (index < 0)
                return;
            this.SwitchPage(index);
            int row = this.rows.IndexOf(option);
            if (row >= 0)
            {
                this.scroll = row;
                this.ClampScroll();
                this.focus = row;
            }
        }

        public void StartCapture(KeybindOption option)
        {
            this.capturing = option;
            option.Capturing = true;
        }

        /// <summary>Right-click on a toggle: bind (or clear) a hotkey that flips it during play.</summary>
        private void StartToggleCapture(ToggleOption toggle)
        {
            var hotkeys = this.mod.Config.ToggleHotkeys;
            this.StartCapture(new KeybindOption("capture." + toggle.Id, toggle.Label, () => "", button =>
            {
                if (button.HasValue)
                    hotkeys[toggle.Id] = new StardewModdingAPI.Utilities.KeybindList(button.Value);
                else
                    hotkeys.Remove(toggle.Id);
                this.mod.OnHotkeysChanged();
            })
            { AllowClear = true });
            this.captureHint = $"Press a key for \"{toggle.Label}\" (Backspace clears, Esc cancels)";
        }

        private void EndCapture(SButton? button, bool clear = false)
        {
            if (this.capturing == null)
                return;
            var option = this.capturing;
            option.Capturing = false;
            this.capturing = null;
            this.captureHint = null;
            if (button.HasValue || (clear && option.AllowClear))
            {
                option.Set(clear ? null : button);
                this.mod.SaveConfig();
                Game1.playSound(clear ? "trashcan" : "money");
            }
            else
                Game1.playSound("cancel");
        }

        private void MoveFocus(int direction)
        {
            if (this.rows.Count == 0)
                return;
            int i = this.focus;
            do
            {
                i += direction;
            }
            while (i >= 0 && i < this.rows.Count && !this.rows[i].Focusable);
            if (i < 0 || i >= this.rows.Count)
                return;
            this.focus = i;
            if (this.focus < this.scroll)
                this.scroll = this.focus;
            this.PlaceRows();
            while (this.rows[this.focus].Bounds == Rectangle.Empty && this.scroll < this.focus)
            {
                this.scroll++;
                this.PlaceRows();
            }
            Game1.setMousePosition(this.rows[this.focus].FocusPoint, true);
            Game1.playSound("shiny4");
        }

        /************ input ************/

        public override bool overrideSnappyMenuCursorMovementBan() => true;

        public override void snapToDefaultClickableComponent()
        {
            // free cursor + our own row focus instead of vanilla snapping
        }

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            if (this.upperRightCloseButton != null && this.upperRightCloseButton.containsPoint(x, y))
            {
                this.exitThisMenu();
                return;
            }

            if (this.capturing != null)
            {
                this.EndCapture(null); // a mouse click cancels; mouse buttons would break normal play
                return;
            }

            // search box
            bool inSearch = this.searchRect.Contains(x, y);
            this.wantSearch = inSearch;
            this.search.Selected = inSearch;
            if (inSearch)
            {
                Game1.playSound("smallSelect");
                return;
            }

            // page tabs
            for (int i = 0; i < this.pages.Count; i++)
            {
                if (this.TabRect(i).Contains(x, y))
                {
                    this.SwitchPage(i);
                    return;
                }
            }

            // favourites strip
            foreach (var (rect, option) in this.chips)
            {
                if (!rect.Contains(x, y))
                    continue;
                if (!option.Enabled)
                    Game1.playSound("cancel");
                else if (!option.QuickActivate())
                    this.GoToOption(option);
                return;
            }

            // scrollbar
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

            // preview panel
            if (this.ActivePreview != null && this.previewArea.Contains(x, y))
            {
                this.ActivePreview.Click(x, y, this.previewArea);
                return;
            }

            // rows
            for (int i = 0; i < this.rows.Count; i++)
            {
                var row = this.rows[i];
                if (row.Bounds == Rectangle.Empty || !row.Bounds.Contains(x, y))
                    continue;
                this.focus = row.Focusable ? i : this.focus;
                if (row.Favouritable && this.StarRect(row).Contains(x, y))
                {
                    this.ToggleFavourite(row);
                    return;
                }
                if (!row.Focusable && row is not CustomOption)
                    return;
                if (!row.Enabled)
                {
                    Game1.playSound("cancel");
                    return;
                }
                this.held = row;
                row.OnClick(x, y);
                return;
            }
        }

        public override void leftClickHeld(int x, int y)
        {
            if (this.draggingThumb)
            {
                float t = (y - this.scrollTrack.Y) / (float)Math.Max(1, this.scrollTrack.Height);
                int target = (int)Math.Round(Math.Clamp(t, 0f, 1f) * this.MaxScroll());
                if (target != this.scroll)
                {
                    this.scroll = target;
                    Game1.playSound("shiny4");
                }
                return;
            }
            this.held?.OnHeld(x, y);
        }

        public override void releaseLeftClick(int x, int y)
        {
            this.draggingThumb = false;
            this.held?.OnRelease();
            this.held = null;
        }

        public override void receiveRightClick(int x, int y, bool playSound = true)
        {
            if (this.capturing != null)
            {
                this.EndCapture(null);
                return;
            }
            foreach (var row in this.rows)
            {
                if (row is ToggleOption toggle && row.Bounds != Rectangle.Empty && row.Bounds.Contains(x, y) && row.Enabled)
                {
                    Game1.playSound("bigSelect");
                    this.StartToggleCapture(toggle);
                    return;
                }
            }
        }

        public override void receiveScrollWheelAction(int direction) => this.Scroll(direction > 0 ? -1 : 1);

        private void Scroll(int delta)
        {
            int before = this.scroll;
            this.scroll += delta;
            this.ClampScroll();
            if (before != this.scroll)
                Game1.playSound("shiny4");
        }

        public override void receiveKeyPress(Keys key)
        {
            if (this.closing)
                return;
            if (this.capturing != null)
            {
                if (key == Keys.Escape)
                    this.EndCapture(null);
                else if (key is Keys.Back or Keys.Delete && this.capturing.AllowClear)
                    this.EndCapture(null, clear: true);
                else
                    this.EndCapture(key.ToSButton());
                return;
            }

            if (this.search.Selected)
            {
                if (key is Keys.Escape or Keys.Enter or Keys.Tab)
                {
                    this.wantSearch = false;
                    this.search.Selected = false;
                }
                return; // typed characters go to the text box, never close the menu
            }

            if (key == Keys.Escape || Game1.options.doesInputListContain(Game1.options.menuButton, key))
            {
                this.exitThisMenu();
                return;
            }

            switch (key)
            {
                case Keys.Up: this.MoveFocus(-1); break;
                case Keys.Down: this.MoveFocus(1); break;
                case Keys.Left: this.Focused?.OnAdjust(-1); break;
                case Keys.Right: this.Focused?.OnAdjust(1); break;
                case Keys.PageUp: this.SwitchPage(this.pageIndex - 1); break;
                case Keys.PageDown: this.SwitchPage(this.pageIndex + 1); break;
            }
        }

        private MenuOption? Focused => this.focus >= 0 && this.focus < this.rows.Count && this.rows[this.focus].Enabled ? this.rows[this.focus] : null;

        public override void receiveGamePadButton(Buttons button)
        {
            if (this.closing)
                return;
            if (this.capturing != null)
            {
                this.EndCapture(button == Buttons.B ? null : button.ToSButton());
                return;
            }

            switch (button)
            {
                case Buttons.LeftShoulder: this.SwitchPage(this.pageIndex - 1); break;
                case Buttons.RightShoulder: this.SwitchPage(this.pageIndex + 1); break;
                case Buttons.DPadUp: this.MoveFocus(-1); break;
                case Buttons.DPadDown: this.MoveFocus(1); break;
                case Buttons.DPadLeft: this.Focused?.OnAdjust(-1); break;
                case Buttons.DPadRight: this.Focused?.OnAdjust(1); break;
                case Buttons.Y:
                    if (this.focus >= 0 && this.focus < this.rows.Count && this.rows[this.focus].Favouritable)
                        this.ToggleFavourite(this.rows[this.focus]);
                    break;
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

        public override bool readyToClose() => this.capturing == null && !this.search.Selected;

        protected override void cleanupBeforeExit()
        {
            this.closing = true;
            this.wantSearch = false;
            this.search.Selected = false;
            foreach (var page in this.pages)
                page.Preview?.Dispose();
            this.mod.SaveConfig();
            base.cleanupBeforeExit();
        }

        public override void update(GameTime time)
        {
            base.update(time);
            // something in the game's click handling can drop the keyboard subscriber; take it back while the box is wanted
            if (this.wantSearch && !this.closing && (!this.search.Selected || Game1.keyboardDispatcher.Subscriber != this.search))
            {
                this.search.Selected = false;
                this.search.Selected = true;
            }
            string query = this.search.Text ?? "";
            if (query != this.lastQuery)
            {
                bool hadPreview = this.ActivePreview != null;
                this.lastQuery = query;
                this.RefreshRows();
                if (hadPreview != (this.ActivePreview != null))
                    this.Layout();
            }
            this.ActivePreview?.Update();
        }

        public override void performHoverAction(int x, int y)
        {
            this.hoverText = null;
            this.upperRightCloseButton?.tryHover(x, y);
            for (int i = 0; i < this.pages.Count; i++)
            {
                if (this.TabRect(i).Contains(x, y))
                {
                    this.hoverText = Tr.T(this.pages[i].Name);
                    return;
                }
            }
            foreach (var row in this.rows)
            {
                if (row is CustomOption custom && row.Bounds != Rectangle.Empty && row.Bounds.Contains(x, y))
                {
                    this.hoverText = custom.HoverText(x, y);
                    return;
                }
                if (row.Bounds != Rectangle.Empty && row.Bounds.Contains(x, y) && row.Description.Length > 0)
                {
                    this.hoverText = row.Enabled ? Tr.T(row.Description) : $"{Tr.T(row.Description)}\n({row.DisabledReason})";
                    if (row is ToggleOption && row.Enabled)
                        this.hoverText += "\n\n" + Tr.T("Right-click: set a hotkey to switch it during play.");
                    if (row.Favouritable && this.StarRect(row).Contains(x, y))
                        this.hoverText = this.mod.Config.Favourites.Contains(row.Id) ? Tr.T("Remove from favourites") : Tr.T("Add to favourites");
                }
            }
            foreach (var (rect, option) in this.chips)
            {
                if (rect.Contains(x, y))
                    this.hoverText = option.DisplayLabel + (option.Description.Length > 0 ? "\n" + Tr.T(option.Description) : "");
            }
        }

        /************ drawing ************/

        public override void draw(SpriteBatch b)
        {
            if (!Game1.options.showMenuBackground)
                b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.45f);
            else
                this.drawBackground(b);

            Point mouse = new(Game1.getMouseX(true), Game1.getMouseY(true));

            this.DrawTabs(b, mouse, selected: false);
            drawTextureBox(b, this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height, Color.White);
            this.DrawTabs(b, mouse, selected: true);

            this.DrawHeader(b);
            this.DrawFooter(b);
            this.DrawFavourites(b, mouse);
            this.DrawList(b, mouse);
            if (this.ActivePreview != null)
                this.ActivePreview.Draw(b, this.previewArea, mouse);

            this.upperRightCloseButton?.draw(b);

            if (this.hoverText != null && this.held == null)
                drawHoverText(b, Game1.parseText(this.hoverText, Game1.smallFont, 420), Game1.smallFont);

            this.drawMouse(b);
        }

        /// <summary>Tabs are mini wooden boxes tucked behind the window's top edge; the open page's tab sits in front and pops up.</summary>
        private void DrawTabs(SpriteBatch b, Point mouse, bool selected)
        {
            for (int i = 0; i < this.pages.Count; i++)
            {
                bool isCurrent = i == this.pageIndex && !this.Searching;
                if (isCurrent != selected)
                    continue;
                var rect = this.TabRect(i);
                bool hover = rect.Contains(mouse);
                int lift = isCurrent ? -8 : hover ? -4 : 0;
                Color tint = isCurrent ? Color.White : hover ? new Color(245, 230, 210) : new Color(205, 185, 165);
                int iconSize = rect.Width >= 60 ? 48 : 32;
                var iconTint = isCurrent || hover ? (Color?)null : Color.White * 0.85f;
                if (this.pages[i].Side)
                {
                    // the box runs right into the window so its right edge is hidden (or overlaps for the current tab)
                    drawTextureBox(b, rect.X + lift, rect.Y, rect.Width + (isCurrent ? 24 : 16), rect.Height, tint);
                    Ui.IconAt(b, this.pages[i].Icon, rect.X + lift + (rect.Width - iconSize) / 2 + 2, rect.Y + (rect.Height - iconSize) / 2, iconSize, iconTint);
                    continue;
                }
                // the box runs down into the window so its bottom edge is hidden (or overlaps for the current tab)
                drawTextureBox(b, rect.X, rect.Y + lift, rect.Width, rect.Height + (isCurrent ? 24 : 16), tint);
                Ui.IconAt(b, this.pages[i].Icon, rect.X + (rect.Width - iconSize) / 2, rect.Y + lift + (rect.Height - iconSize) / 2 + 2, iconSize, iconTint);
            }
        }

        private void DrawFooter(SpriteBatch b)
        {
            string role = !Context.IsMultiplayer ? "Single player" : Context.IsMainPlayer ? "Host" : "Farmhand: world options are locked";
            string text = $"Stardew G-Core  -  {this.mod.Config.OpenMenuKey} opens this menu  -  right-click a toggle to give it a hotkey  -  {role}";
            Ui.Text(b, Ui.Fit(text, this.footer.Width - 16), this.footer.X + 8, this.footer.Y + 2, Ui.Disabled);
        }

        private void DrawHeader(SpriteBatch b)
        {
            string title = Tr.T(this.Searching ? "Search results" : this.Page.Name);
            Utility.drawTextWithShadow(b, Ui.Fit(title, this.searchRect.X - this.header.X - 32, Game1.dialogueFont), Game1.dialogueFont, new Vector2(this.header.X + 12, this.header.Y + 8), Game1.textColor);

            this.search.Draw(b);
            if (string.IsNullOrEmpty(this.search.Text) && !this.search.Selected)
            {
                Ui.IconAt(b, "search", this.searchRect.Right - 44, this.searchRect.Y + 8, 32);
                Ui.Text(b, Ui.Fit("Search all options...", this.searchRect.Width - 72), this.searchRect.X + 16, this.searchRect.Y + 12, Ui.Disabled);
            }
        }

        private void DrawFavourites(SpriteBatch b, Point mouse)
        {
            this.chips.Clear();
            Ui.Fill(b, new Rectangle(this.favStrip.X, this.favStrip.Bottom + 4, this.favStrip.Width, 4), new Color(180, 120, 60) * 0.5f);
            Ui.IconAt(b, "star", this.favStrip.X + 4, this.favStrip.Y + 12, 32);

            if (this.captureHint != null)
            {
                Ui.Fill(b, this.favStrip, Ui.Highlight * 0.9f);
                Ui.TextMid(b, Ui.Fit(this.captureHint, this.favStrip.Width - 60), this.favStrip, 44);
                return;
            }

            var favs = this.FavouriteOptions().ToList();
            int x = this.favStrip.X + 44;
            if (favs.Count == 0)
            {
                Ui.TextMid(b, "Pin options with the star to get one-click shortcuts here.", this.favStrip, 44, Ui.Disabled);
                return;
            }

            foreach (var option in favs)
            {
                string text = Ui.Fit(option.DisplayLabel, 190);
                int w = Ui.ButtonWidth(text) + (option.Icon != null ? 40 : 0);
                if (x + w > this.favStrip.Right)
                    break;
                var rect = new Rectangle(x, this.favStrip.Y + 2, w, 48);
                bool? state = option.ChipState;
                Ui.Button(b, rect, text, rect.Contains(mouse), option.Enabled, state == true, option.Icon);
                this.chips.Add((rect, option));
                x += w + 8;
            }
        }

        private void DrawList(SpriteBatch b, Point mouse)
        {
            this.PlaceRows();
            for (int i = 0; i < this.rows.Count; i++)
            {
                var row = this.rows[i];
                if (row.Bounds == Rectangle.Empty)
                    continue;

                if (row.Focusable)
                {
                    if (i == this.focus)
                        Ui.Fill(b, row.Bounds, Ui.Highlight * 0.55f);
                    else if (row.Bounds.Contains(mouse))
                        Ui.Fill(b, row.Bounds, Ui.Highlight * 0.3f);
                    Ui.Fill(b, new Rectangle(row.Bounds.X + 8, row.Bounds.Bottom - 2, row.Bounds.Width - 16, 2), new Color(180, 120, 60) * 0.25f);
                }

                row.Draw(b, mouse);

                if (row.Favouritable)
                {
                    var star = this.StarRect(row);
                    bool isFav = this.mod.Config.Favourites.Contains(row.Id);
                    float alpha = isFav ? 1f : star.Contains(mouse) ? 0.9f : 0.45f;
                    Ui.IconAt(b, isFav ? "star" : "star_empty", star.X, star.Y, StarSize, Color.White * alpha);
                }
            }

            // scrollbar
            if (this.MaxScroll() > 0)
            {
                Ui.Sprite(b, Ui.ScrollUp, this.scrollUp.X, this.scrollUp.Y);
                Ui.Sprite(b, Ui.ScrollDown, this.scrollDown.X, this.scrollDown.Y);
                drawTextureBox(b, Game1.mouseCursors, Ui.SliderTrack, this.scrollTrack.X, this.scrollTrack.Y, this.scrollTrack.Width, this.scrollTrack.Height, Color.White, 4f, false, -1f);
                var thumb = this.ThumbRect();
                Ui.Sprite(b, Ui.ScrollThumb, thumb.X, thumb.Y);
            }
        }
    }
}
