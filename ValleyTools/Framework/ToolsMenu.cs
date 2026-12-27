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
    /// <summary>A panel a page can show with its rows (e.g. the teleport map preview): beside the list in Classic, the whole
    /// left page in the Book's spread. <see cref="ToolsMenu.BookTheme"/> tells it which look to draw.</summary>
    internal interface IPreviewPanel
    {
        void Update();
        void Draw(SpriteBatch b, Rectangle area, Point mouse);
        /// <summary>Handle a click inside the panel. Returns the id of a row whose favourite the menu should toggle, else null.</summary>
        string? Click(int x, int y, Rectangle area);
        /// <summary>Tooltip for the point (null for none).</summary>
        string? HoverText(int x, int y);
        void Dispose();
        /// <summary>Classic look: the widest the panel may get.</summary>
        int ClassicWidth => 420;
        /// <summary>The mouse button is still down after a click inside the panel (the point may have left it).</summary>
        void Held(int x, int y) { }
        /// <summary>The mouse button went up after a click inside the panel.</summary>
        void Released(int x, int y) { }
        /// <summary>The wheel turned over the panel. Returns whether the panel used it.</summary>
        bool Scroll(int direction) => false;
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
        /// <summary>Shown as a tab down the window's left side (Classic) or a ribbon down the book's right edge (Book) instead of along the top.</summary>
        public bool Side { get; init; }
        public List<MenuOption> Options { get; } = new();
    }

    /// <summary>The Stardew G-Core window. Two looks share all the input code (see <see cref="ModConfig.MenuTheme"/>):
    /// Classic: page tabs along the top (like the game menu), search, favourites strip and a scrolling list of rows.
    /// Book: an open farmer's almanac with page ribbons along the top and right edge and two equal pages. The search and the
    /// chapter title head the left page. The page's sections (a header and its rows) are shared out between the two pages,
    /// balanced by height and never split, and each page scrolls on its own (a page with a preview panel shows a big picture
    /// on the left and its rows on the right instead). Rows that opt in (<see cref="MenuOption.Tileable"/>) are laid out as a
    /// grid of tiles. Small windows fall back to a narrow title page with all the rows on the right page.</summary>
    internal sealed class ToolsMenu : IClickableMenu
    {
        // the classic window
        private const int Pad = 44;
        private const int TabSize = 64;
        private const int TabGap = 8;

        private const int StarSize = 32;
        private const string FavouritesId = "favourites";

        // the book
        private const int CoverRadius = 22;
        private const int CoverEdge = 6;
        /// <summary>Outline plus the wooden margin around the pages.</summary>
        private const int CoverInset = 20;
        private const int SpineWidth = 14;
        /// <summary>How far the open page's ribbon sticks up out of the book (others a little less).</summary>
        private const int RibbonRise = 60;
        /// <summary>How far the open side ribbon sticks out of the book's right edge.</summary>
        private const int SideOut = 58;
        private const int RibbonGap = 6;
        private const double TurnMs = 380;
        /// <summary>Space between a page's edge and its text.</summary>
        private const int PageMargin = 18;
        /// <summary>Room for the scrollbar at the right page's outer edge (mirrored as margin on the left page).</summary>
        private const int ScrollRoom = 52;
        /// <summary>Narrowest column that still gets the two-page spread; below it the book falls back to one page of rows.</summary>
        private const int MinColumnWidth = 600;
        /// <summary>Room the clock, gold box and energy bars take at the right edge of the screen.</summary>
        private const int HudRoom = 320;
        /// <summary>The slim "Bookmarked" line under the title, shown only when the left column keeps this much height.</summary>
        private const int BookmarkHeight = 44;
        private const int BookmarkSlot = 40;
        private const int MinLeftColumn = 300;
        // grid tiles (rows with MenuOption.Tileable)
        private const int TileMinWidth = 180;
        private const int TileHeight = 112;
        private const int TileGap = 10;
        private const int MaxTileColumns = 3;
        /// <summary>How much taller than half the spread the left page may get before the next section goes to the right page.</summary>
        private const int BalanceSlack = 48;

        private readonly ModEntry mod;
        private readonly List<MenuPage> pages;
        private readonly TextBox search;
        private readonly List<MenuOption> rows = new();
        /// <summary>Favourites strip (Classic) / bookmarked slots on the left page (Book).</summary>
        private readonly List<(Rectangle Rect, MenuOption Option)> chips = new();
        private readonly List<MenuOption> favCache = new();

        /// <summary>A favourite chip pressed but not yet released: it acts on release.</summary>
        private MenuOption? chipPressed;

        /// <summary>The picture panel the mouse went down on, until the button is released.</summary>
        private IPreviewPanel? previewHeld;

        /// <summary>The Favourites page's Edit mode: the rows themselves are dragged into a new order (saved when it ends).</summary>
        private bool favEdit;
        private bool favEditChanged;
        /// <summary>The favourite row being dragged in Edit mode, and where on it it was picked up.</summary>
        private MenuOption? favDrag;
        private Point favGrab;
        private Rectangle favDragHome;
        /// <summary>The row was picked up with a click or A and released in place: it rides along until the next click or A
        /// (the d-pad, stick or arrow keys move it one place at a time; B or Escape puts everything back).</summary>
        private bool favCarry;
        private Point favPressAt;
        private List<string>? favBefore;
        /// <summary>Where the cursor was put after the last d-pad move, so auto-scroll waits until the mouse itself moves.</summary>
        private Point? favLiveMouse;
        private int favScrollTick;
        private readonly int[] tabSlot;
        private readonly Rectangle[] tabRects;
        private readonly int topCount;
        private readonly int sideCount;

        private int pageIndex;
        private string lastQuery = "";
        private int scroll; // Classic: index of the first visible row (the Book scrolls each page on its own, see panes)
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

        // page turn
        private double turnStart = -1;
        private bool turnForward;

        // cached text (rebuilt when the page, search or layout changes, not every frame)
        private string titleText = "", chapterText = "", resultsText = "", placeholder = "";
        private bool titleSprite;
        private int titleWidth, spriteTextHeight;
        private string favEmptyText = "", favMore = "", roleText = "", bookmarkLabel = "";
        private int bookmarkLabelWidth;
        private string footMid = "", footPrevText = "", footNextText = "", footHint = "";
        private int footMidX;
        private string? searchShownFor;
        private string searchShown = "";
        private int searchShownWidth;

        // layout (classic)
        private Rectangle content, header, favStrip;

        // layout (book)
        private Rectangle book, leftPage, rightPage, spine;
        private Rectangle titleRect, resultsRect, bookmarkRect, roleRect;
        /// <summary>Book: the left page's footer (empty in the one-page fallback); <see cref="footer"/> is the right page's.</summary>
        private Rectangle footerLeft;
        private Rectangle footPrev, footNext;
        /// <summary>Book: two equal pages (else the narrow fallback: a title page and every row on the right page).</summary>
        private bool twoPages;

        // book pages: the rows cut into lines (one row, or one line of grid tiles), shared out between the two pages by section;
        // each page has its own list of lines, scroll position (in lines) and scrollbar
        private readonly Pane[] panes = { new(), new() };
        /// <summary>Every line in reading order, before they are shared out between the pages.</summary>
        private readonly List<Line> allLines = new();
        /// <summary>The line each row sits on, counted within its own page.</summary>
        private readonly List<int> rowLine = new();
        /// <summary>Rows before this index are on the left page, the rest on the right page.</summary>
        private int splitRow;
        private int tileCols = 1, tileWidth;
        private bool placeValid;
        /// <summary>The page whose scrollbar thumb is being dragged (-1 for none).</summary>
        private int dragPane = -1;

        // layout (both)
        private Rectangle searchRect, previewArea, footer, list, scrollUp, scrollDown, scrollTrack;
        private int topRibbonWidth, sideRibbonHeight;

        /// <summary>One line of a book page: a single row, or up to <see cref="tileCols"/> grid tiles side by side.</summary>
        private readonly record struct Line(int First, int Count, int Height, bool Tiles, bool Header);

        /// <summary>Book: one page's list (empty on a picture page or the fallback's title page).</summary>
        private sealed class Pane
        {
            public Rectangle Area, Up, Down, Track;
            public readonly List<Line> Lines = new();
            /// <summary>First line shown.</summary>
            public int Scroll;
            /// <summary>Largest useful <see cref="Scroll"/> (0 when everything fits, so no scrollbar).</summary>
            public int Max;
            /// <summary>The scroll the rows were last given bounds for.</summary>
            public int Placed = -1;
            /// <summary>The page's rows: [FirstRow, EndRow).</summary>
            public int FirstRow, EndRow;

            public bool HasRows => this.EndRow > this.FirstRow;
            public bool CanScroll => this.Max > 0;
        }

        public ToolsMenu(ModEntry mod, List<MenuPage> pages, string? startPage)
        {
            this.mod = mod;
            this.pages = pages;
            BookTheme = mod.Config.MenuTheme == 1;
            this.search = new TextBox(Game1.content.Load<Texture2D>("LooseSprites\\textBox"), null, Game1.smallFont, Game1.textColor)
            {
                textLimit = 30,
            };
            this.tabSlot = new int[pages.Count];
            this.tabRects = new Rectangle[pages.Count];
            for (int i = 0; i < pages.Count; i++)
                this.tabSlot[i] = pages[i].Side ? this.sideCount++ : this.topCount++;
            this.BuildAll();
            int start = this.pages.FindIndex(p => p.Id == startPage);
            this.pageIndex = start >= 0 ? start : this.pages.FindIndex(p => p.Id != FavouritesId);
            if (this.pageIndex < 0)
                this.pageIndex = 0;
            this.Layout();
            this.RefreshRows();
            Game1.playSound("bigSelect");
        }

        public bool IsTyping => this.search.Selected || this.capturing != null || TextInputOption.Active != null;
        private MenuPage Page => this.pages[this.pageIndex];

        /// <summary>Id of the page on screen.</summary>
        public string CurrentPageId => this.Page.Id;
        private bool Searching => !string.IsNullOrWhiteSpace(this.search.Text);
        private IPreviewPanel? ActivePreview => this.Searching ? null : this.Page.Preview;
        private bool Turning => this.turnStart >= 0;
        private static double Now => Game1.currentGameTime?.TotalGameTime.TotalMilliseconds ?? 0;

        /// <summary>Whether the open menu uses the Book look (else Classic). Rows check this when they draw.</summary>
        internal static bool BookTheme { get; private set; }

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
                    option.Icon = RowIcons.Override(option.Id) ?? option.Icon ?? RowIcons.For(option.Id);
                    page.Options.Add(option);
                }
            }

            var fav = this.pages.FirstOrDefault(p => p.Id == FavouritesId);
            if (fav != null)
            {
                this.FillFavouritesPage(fav);
                if (fav.Options.Count == 0)
                {
                    fav.Options.Add(new NoteOption("fav.none1", "No favourites yet."));
                    fav.Options.Add(new NoteOption("fav.none2", "Click the star at the end of any row to pin it here and to the strip above.")
                    {
                        DynamicLabel = () => BookTheme ? "Click the star on any row to bookmark it." : "Click the star at the end of any row to pin it here and to the strip above.",
                    });
                }
            }
            this.RefreshFavCache();
        }

        public void Rebuild()
        {
            this.BuildAll();
            this.RefreshRows(keepScroll: true);
        }

        /// <summary>The Favourites page: an Edit button (once there are two to order), then every favourite in order.</summary>
        private void FillFavouritesPage(MenuPage fav)
        {
            fav.Options.Clear();
            var list = this.FavouriteOptions().ToList();
            if (list.Count > 1)
            {
                fav.Options.Add(new ActionsOption("fav.edit", "Order",
                    new ActionsOption.Act(() => Tr.T(this.favEdit ? "Done" : "Edit order"), this.ToggleFavEdit))
                {
                    NoStar = true,
                    PageId = FavouritesId,
                    Icon = "star",
                    DynamicLabel = () => this.favEdit ? "Drag the rows into a new order" : "Order",
                });
            }
            fav.Options.AddRange(list);
        }

        private bool OnFavouritesPage => this.pages.Count > 0 && this.Page.Id == FavouritesId;

        private bool FavEditing => this.favEdit && !this.Searching && this.Page.Id == FavouritesId;

        private void ToggleFavEdit()
        {
            if (this.favEdit)
                this.EndFavEdit();
            else
            {
                this.favEdit = true;
                this.favEditChanged = false;
                Game1.playSound("bigSelect");
            }
        }

        /// <summary>Leave Edit mode and keep the new order.</summary>
        private void EndFavEdit()
        {
            if (!this.favEdit)
                return;
            this.favEdit = false;
            this.ClearFavDrag();
            if (this.favEditChanged)
            {
                this.mod.SaveConfig();
                Game1.playSound("coin");
            }
            else
                Game1.playSound("smallSelect");
            this.favEditChanged = false;
        }

        /// <summary>Where a dragged favourite would land: the favourite row nearest the cursor, before or after it.</summary>
        private (MenuOption? Row, bool After) FavDropTarget(Point mouse)
        {
            MenuOption? best = null;
            float bestDist = float.MaxValue;
            foreach (var row in this.rows)
            {
                if (row.Bounds == Rectangle.Empty || row == this.favDrag || !this.favCache.Contains(row))
                    continue;
                var r = row.Bounds;
                float dx = Math.Max(0, Math.Max(r.X - mouse.X, mouse.X - r.Right));
                float dy = Math.Max(0, Math.Max(r.Y - mouse.Y, mouse.Y - r.Bottom));
                float d = dx * 4 + dy; // stay on the page you point at
                if (d < bestDist)
                {
                    bestDist = d;
                    best = row;
                }
            }
            return (best, best != null && mouse.Y > best.Bounds.Center.Y);
        }

        /// <summary>Drop the dragged favourite before or after another one; the rest shift along.</summary>
        private void DropFavRow(Point mouse)
        {
            var option = this.favDrag;
            this.ClearFavDrag();
            var (target, after) = this.FavDropTarget(mouse);
            if (option == null || target == null)
                return;
            var favs = this.mod.Config.Favourites;
            int from = favs.IndexOf(option.Id);
            if (from < 0 || favs.IndexOf(target.Id) < 0)
                return;
            favs.RemoveAt(from);
            int at = favs.IndexOf(target.Id) + (after ? 1 : 0);
            favs.Insert(at, option.Id);
            if (at == from)
            {
                Game1.playSound("smallSelect");
                return;
            }
            this.favEditChanged = true;
            Game1.playSound("stoneStep");
            this.RefreshFavourites();
        }

        private void ClearFavDrag()
        {
            this.favDrag = null;
            this.favCarry = false;
            this.favBefore = null;
            this.favLiveMouse = null;
        }

        /// <summary>A click or A while a row rides along: on its own place it stays there, anywhere else it goes where it points.</summary>
        private void FinishCarry(int x, int y)
        {
            var row = this.favDrag;
            if (row != null && row.Bounds.Contains(x, y) || this.favLiveMouse == new Point(x, y))
            {
                this.ClearFavDrag();
                Game1.playSound("stoneStep");
                return;
            }
            this.DropFavRow(new Point(x, y));
        }

        /// <summary>B or Escape while a row is picked up: every move since it was picked up is undone.</summary>
        private void CancelCarry()
        {
            if (this.favBefore != null)
            {
                var favs = this.mod.Config.Favourites;
                favs.Clear();
                favs.AddRange(this.favBefore);
                this.RefreshFavourites();
            }
            this.ClearFavDrag();
            Game1.playSound("cancel");
        }

        /// <summary>D-pad, stick or arrow keys with a row picked up: swap it with the favourite above or below, and keep it in view.</summary>
        private void MoveCarried(int direction)
        {
            var row = this.favDrag;
            if (row == null)
                return;
            int k = this.favCache.IndexOf(row);
            int to = k + direction;
            if (k < 0 || to < 0 || to >= this.favCache.Count)
            {
                Game1.playSound("cancel");
                return;
            }
            var favs = this.mod.Config.Favourites;
            int a = favs.IndexOf(row.Id), b = favs.IndexOf(this.favCache[to].Id);
            if (a < 0 || b < 0)
                return;
            (favs[a], favs[b]) = (favs[b], favs[a]); // swap only these two, so favourites hidden right now keep their places
            this.favEditChanged = true;
            this.RefreshFavourites();

            int i = this.rows.IndexOf(row);
            if (i < 0)
                return;
            this.focus = i;
            if (BookTheme)
            {
                this.ScrollIntoView(i);
                this.placeValid = false;
                this.EnsurePlaced();
            }
            else
            {
                if (i < this.scroll)
                    this.scroll = i;
                this.PlaceRows();
                while (row.Bounds == Rectangle.Empty && this.scroll < i)
                {
                    this.scroll++;
                    this.PlaceRows();
                }
            }
            if (row.Bounds != Rectangle.Empty)
            {
                this.favDragHome = row.Bounds;
                var at = new Point(row.Bounds.X + this.favGrab.X, row.Bounds.Y + Math.Clamp(this.favGrab.Y, 0, row.Bounds.Height - 1));
                Game1.setMousePosition(at, true);
                this.favLiveMouse = at;
            }
            Game1.playSound("shiny4");
        }

        /// <summary>Rebuild the Favourites page, its strip / bookmarks and (when it is open) its rows.</summary>
        private void RefreshFavourites()
        {
            var fav = this.pages.FirstOrDefault(p => p.Id == FavouritesId);
            if (fav != null)
            {
                this.FillFavouritesPage(fav);
                if (this.Page == fav && !this.Searching)
                    this.RefreshRows(keepScroll: true);
            }
            this.RefreshFavCache();
            if (BookTheme)
                this.RefreshPageCaches();
        }

        /// <summary>Edit mode: while a row is dragged near the top or bottom of the list, the list scrolls.</summary>
        private void FavAutoScroll()
        {
            if (this.favDrag == null || ++this.favScrollTick % 6 != 0)
                return;
            int x = Game1.getMouseX(true), y = Game1.getMouseY(true);
            if (this.favLiveMouse is { } still)
            {
                if (still == new Point(x, y))
                    return;
                this.favLiveMouse = null; // the mouse took over
            }
            if (BookTheme)
            {
                int p = this.PaneAt(x, y);
                var area = this.panes[p].Area;
                if (y < area.Y + 36)
                    this.ScrollPane(p, -1);
                else if (y > area.Bottom - 36)
                    this.ScrollPane(p, 1);
                return;
            }
            if (y < this.list.Y + 36)
                this.Scroll(-1);
            else if (y > this.list.Bottom - 36)
                this.Scroll(1);
        }

        /// <summary>Edit mode drawing: a grip on each favourite, a gap marker where the dragged one will land, and the dragged row under the cursor.</summary>
        private void DrawFavEdit(SpriteBatch b, Point mouse)
        {
            if (!this.FavEditing)
                return;
            foreach (var row in this.rows)
            {
                if (row.Bounds == Rectangle.Empty || !this.favCache.Contains(row))
                    continue;
                var r = row.Bounds;
                if (row == this.favDrag)
                {
                    Ui.Fill(b, r, Color.Black * 0.18f); // its old place
                    continue;
                }
                for (int k = 0; k < 3; k++)
                    Ui.Fill(b, new Rectangle(r.X + 3, r.Center.Y - 9 + k * 8, 8, 3), new Color(150, 95, 45) * (r.Contains(mouse) ? 1f : 0.6f));
            }
            if (this.favDrag == null)
                return;
            var (target, after) = this.FavDropTarget(mouse);
            if (target != null)
            {
                var t = target.Bounds;
                Ui.Fill(b, new Rectangle(t.X + 4, (after ? t.Bottom : t.Y) - 3, t.Width - 8, 6), Ui.Highlight);
            }
            // the row itself, following the cursor
            var original = this.favDrag.Bounds;
            var home = original;
            if (home == Rectangle.Empty)
                home = this.favDragHome; // scrolled out of view: keep the size it had when picked up
            var moved = new Rectangle(home.X, mouse.Y - this.favGrab.Y, home.Width, home.Height);
            Ui.Fill(b, new Rectangle(moved.X + 6, moved.Y + 6, moved.Width, moved.Height), Color.Black * 0.25f);
            Ui.Fill(b, moved, BookTheme ? Almanac.Paper : new Color(255, 236, 190));
            Ui.Fill(b, new Rectangle(moved.X, moved.Y, moved.Width, 3), Ui.Highlight);
            Ui.Fill(b, new Rectangle(moved.X, moved.Bottom - 3, moved.Width, 3), Ui.Highlight);
            this.favDrag.Bounds = moved;
            try
            {
                this.favDrag.Draw(b, mouse);
            }
            finally
            {
                this.favDrag.Bounds = original;
            }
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

        private void RefreshFavCache()
        {
            this.favCache.Clear();
            this.favCache.AddRange(this.FavouriteOptions());
        }

        private void RefreshRows(bool keepScroll = false)
        {
            this.rows.Clear();
            string query = this.search.Text?.Trim() ?? "";
            if (query.Length > 0)
            {
                foreach (var page in this.pages.Where(p => p.Id != FavouritesId))
                {
                    // each hit is shown under "<tab icon> Tab › Section", so you can see where it lives
                    string? section = null, shownSection = null;
                    bool shownAny = false;
                    foreach (var option in page.Options)
                    {
                        if (option is HeaderOption h)
                        {
                            section = h.Label;
                            continue;
                        }
                        if (option is NoteOption || !option.Matches(query))
                            continue;
                        if (!shownAny || shownSection != section)
                        {
                            this.rows.Add(new HeaderOption(page.Name, page.Icon, section));
                            shownSection = section;
                            shownAny = true;
                        }
                        this.rows.Add(option);
                    }
                }
                if (this.rows.Count == 0)
                    this.rows.Add(new NoteOption("search.none", Tr.F($"Nothing matches \"{query}\".")));
            }
            else
                this.rows.AddRange(this.Page.Options);

            if (!keepScroll)
            {
                this.scroll = 0;
                this.focus = -1;
                foreach (var pane in this.panes)
                    pane.Scroll = 0;
            }
            this.Layout();
            this.ClampScroll();
        }

        /************ layout ************/

        private void Layout()
        {
            if (BookTheme)
                this.LayoutBook();
            else
                this.LayoutClassic();
        }

        /// <summary>Classic: one wooden window with tabs above it (and down its left side), header, favourites strip, list and footer.</summary>
        private void LayoutClassic()
        {
            var vp = Game1.uiViewport;
            int sideRoom = this.pages.Any(p => p.Side) ? TabSize : 0; // the left tab column
            this.width = Math.Min(1440, vp.Width - 64 - sideRoom);
            this.height = Math.Min(960, vp.Height - 150);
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
            // the Favourites page lists the favourites itself: no shortcut strip above that list
            this.favStrip = new Rectangle(ix, this.header.Bottom + 6, iw, this.OnFavouritesPage ? 0 : 56);
            this.footer = new Rectangle(ix, this.content.Bottom - 30, iw, 30);
            this.content.Height -= 36; // footer line below the list

            int listTop = this.favStrip.Bottom + 14;
            int listWidth = this.content.Width - 56;
            if (this.ActivePreview != null)
            {
                int previewWidth = Math.Min(this.ActivePreview.ClassicWidth, (int)(this.content.Width * 0.42f));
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

        /// <summary>Book: the cover, two equal pages with the spine in the middle, the search and title at the top of the left page,
        /// then each page's list with its own scrollbar inside the page's outer edge, and a footer under each page.
        /// Too narrow for two columns: the old split (a narrow title page, every row on the right page).</summary>
        private void LayoutBook()
        {
            var vp = Game1.uiViewport;
            int sideRoom = this.sideCount > 0 ? SideOut + 6 : 0; // the right-edge ribbons
            // big screens get a wider book, so each page's labels and buttons have room to be read in full;
            // the extra width stops short of the clock and energy bars, which the game draws over menus
            int full = vp.Width - 64 - sideRoom;
            int clearOfHud = full - HudRoom;
            this.width = Math.Min(1440, full);
            if (clearOfHud > this.width)
                this.width = Math.Min(1840, clearOfHud);
            this.height = Math.Min(960, vp.Height - 140);
            this.xPositionOnScreen = (vp.Width - this.width - sideRoom) / 2;
            if (this.width > 1440)
                this.xPositionOnScreen = Math.Max(32, Math.Min(this.xPositionOnScreen, vp.Width - HudRoom - sideRoom - this.width));
            this.yPositionOnScreen = (vp.Height - this.height) / 2 + 24; // room for the ribbons above
            this.initializeUpperRightCloseButton();

            // the open book: wooden cover, two pages and a spine
            this.book = new Rectangle(this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height);
            var inside = new Rectangle(this.book.X + CoverInset, this.book.Y + CoverInset, this.book.Width - CoverInset * 2, this.book.Height - CoverInset * 2);
            int pageWidth = (inside.Width - SpineWidth) / 2;
            int colWidth = pageWidth - PageMargin * 2 - ScrollRoom;
            this.twoPages = colWidth >= MinColumnWidth;
            this.previewArea = this.resultsRect = this.bookmarkRect = this.roleRect = this.footerLeft = Rectangle.Empty;
            this.panes[0].Area = Rectangle.Empty;

            if (this.twoPages)
            {
                this.spine = new Rectangle(this.book.X + this.book.Width / 2 - SpineWidth / 2, inside.Y, SpineWidth, inside.Height);
                this.leftPage = new Rectangle(this.spine.X - pageWidth, inside.Y, pageWidth, inside.Height);
                this.rightPage = new Rectangle(this.spine.Right, inside.Y, pageWidth, inside.Height);
                int top = inside.Y + 16;
                this.footer = new Rectangle(this.rightPage.X + PageMargin, inside.Bottom - 16 - 30, pageWidth - PageMargin * 2, 30);
                this.footerLeft = new Rectangle(this.leftPage.X + PageMargin, this.footer.Y, this.footer.Width, this.footer.Height);
                int colBottom = this.footer.Y - 12;
                this.list = new Rectangle(this.rightPage.X + PageMargin, top, colWidth, colBottom - top);

                // the left page mirrors the right one: its column ends as far from the spine as the right one starts
                bool picture = this.ActivePreview != null;
                int lx = picture ? this.leftPage.X + 24 : this.leftPage.Right - PageMargin - colWidth;
                int lw = picture ? pageWidth - 48 : colWidth;
                this.searchRect = new Rectangle(lx, top, lw, 48);
                this.titleRect = new Rectangle(lx, this.searchRect.Bottom + 12, lw, 60);
                int bodyTop = this.titleRect.Bottom + 8;
                if (picture)
                {
                    // a big picture page for the preview; the rows all go on the right page
                    this.previewArea = new Rectangle(lx, bodyTop, lw, Math.Max(0, colBottom - bodyTop));
                }
                else
                {
                    if (!this.OnFavouritesPage && colBottom - bodyTop - BookmarkHeight - 8 >= MinLeftColumn)
                    {
                        this.bookmarkRect = new Rectangle(lx, bodyTop, lw, BookmarkHeight);
                        bodyTop = this.bookmarkRect.Bottom + 8;
                    }
                    this.panes[0].Area = new Rectangle(lx, bodyTop, colWidth, Math.Max(0, colBottom - bodyTop));
                }
            }
            else
            {
                int pagesWidth = inside.Width - SpineWidth;
                int leftWidth = Math.Clamp((int)(pagesWidth * 0.26f), 250, 360);
                if (pagesWidth - leftWidth < 760) // small windows: keep the rows roomy, narrow the title page
                    leftWidth = Math.Max(220, pagesWidth - 760);
                this.leftPage = new Rectangle(inside.X, inside.Y, leftWidth, inside.Height);
                this.spine = new Rectangle(this.leftPage.Right, inside.Y, SpineWidth, inside.Height);
                this.rightPage = new Rectangle(this.spine.Right, inside.Y, inside.Right - this.spine.Right, inside.Height);

                // left page: search, chapter title, then the preview panel or the number of search matches
                var li = new Rectangle(this.leftPage.X + 22, this.leftPage.Y + 18, this.leftPage.Width - 44, this.leftPage.Height - 36);
                this.searchRect = new Rectangle(li.X, li.Y, li.Width, 48);
                this.titleRect = new Rectangle(li.X, this.searchRect.Bottom + 12, li.Width, 60);
                int bodyTop = this.titleRect.Bottom + 8;
                int bottom = li.Bottom;
                if (Context.IsMultiplayer)
                {
                    this.roleRect = new Rectangle(li.X, li.Bottom - 26, li.Width, 26);
                    bottom = this.roleRect.Y - 6;
                }
                if (this.ActivePreview != null)
                    this.previewArea = new Rectangle(li.X - 6, bodyTop, li.Width + 12, Math.Max(0, bottom - bodyTop));
                else if (this.Searching)
                    this.resultsRect = new Rectangle(li.X, bodyTop, li.Width, 32);

                // right page: the rows, the scrollbar inside the page edge, and the page footer
                var ri = new Rectangle(this.rightPage.X + PageMargin, this.rightPage.Y + 16, this.rightPage.Width - PageMargin * 2, this.rightPage.Height - 32);
                this.footer = new Rectangle(ri.X, ri.Bottom - 30, ri.Width, 30);
                this.list = new Rectangle(ri.X, ri.Y, ri.Width - ScrollRoom, this.footer.Y - 12 - ri.Y);
            }
            this.search.X = this.searchRect.X;
            this.search.Y = this.searchRect.Y;
            this.search.Width = this.searchRect.Width;

            // the right page's list starts at the top of the page; its scrollbar sits at the page's right edge,
            // the left page's at that page's left edge
            this.panes[1].Area = this.list;
            SetScrollbar(this.panes[1], this.list.Right + 8);
            if (!this.panes[0].Area.IsEmpty)
                SetScrollbar(this.panes[0], this.panes[0].Area.X - 8 - 44);
            else
                this.panes[0].Up = this.panes[0].Down = this.panes[0].Track = Rectangle.Empty;

            this.LayoutTabs();
            this.BuildLines();
            this.RefreshPageCaches();
        }
        /// <summary>Ribbons: general pages stick up from the top edge (stopping short of the close button), feature pages out of the right edge.</summary>
        private void LayoutTabs()
        {
            int topRoom = this.book.Width - 40 - 72;
            this.topRibbonWidth = Math.Max(16, Math.Min(60, topRoom / Math.Max(1, this.topCount) - RibbonGap));
            int sideRoom = this.book.Height - 60 - 24;
            this.sideRibbonHeight = Math.Max(16, Math.Min(56, sideRoom / Math.Max(1, this.sideCount) - RibbonGap));
            for (int i = 0; i < this.pages.Count; i++)
            {
                int slot = this.tabSlot[i];
                this.tabRects[i] = this.pages[i].Side
                    ? new Rectangle(this.book.Right - 4, this.book.Y + 60 + slot * (this.sideRibbonHeight + RibbonGap), SideOut + 4, this.sideRibbonHeight)
                    : new Rectangle(this.book.X + 40 + slot * (this.topRibbonWidth + RibbonGap), this.book.Y - RibbonRise, this.topRibbonWidth, RibbonRise + 4);
            }
        }

        /// <summary>Recompute the left page's text and click areas and the footers (page, search or layout changed).</summary>
        private void RefreshPageCaches()
        {
            bool searching = this.Searching;

            int results = 0;
            if (searching)
            {
                foreach (var row in this.rows)
                {
                    if (row is not HeaderOption && row is not NoteOption)
                        results++;
                }
            }
            this.resultsText = results == 1 ? Tr.T("1 match") : string.Format(Tr.T("{0} matches"), results);

            // chapter title: the game's SpriteText when it fits, else the dialogue font; on the spread the match count sits beside "Search results"
            string title = Tr.T(searching ? "Search results" : this.Page.Name);
            this.chapterText = searching ? (this.twoPages ? this.resultsText : "") : string.Format(Tr.T("Chapter {0}"), this.pageIndex + 1);
            int chapterWidth = this.chapterText.Length > 0 ? (int)Game1.smallFont.MeasureString(this.chapterText).X + 16 : 0;
            int spriteWidth = SpriteText.getWidthOfString(title);
            this.spriteTextHeight = SpriteText.getHeightOfString(title);
            if (spriteWidth <= this.titleRect.Width)
            {
                // the pixel title wins over the small "Chapter N" label (the footer still says "page N of M")
                if (spriteWidth + chapterWidth > this.titleRect.Width)
                    this.chapterText = "";
                this.titleSprite = true;
                this.titleText = title;
                this.titleWidth = spriteWidth;
            }
            else
            {
                this.titleSprite = false;
                if (this.titleRect.Width - chapterWidth < 160)
                {
                    this.chapterText = "";
                    chapterWidth = 0;
                }
                this.titleText = Ui.Fit(title, this.titleRect.Width - chapterWidth, Game1.dialogueFont);
                this.titleWidth = (int)Game1.dialogueFont.MeasureString(this.titleText).X;
            }
            this.placeholder = Ui.Fit("Search all options...", this.searchRect.Width - 64);
            this.searchShownFor = null;

            // bookmarked (favourite) slots: one slim line under the title
            this.chips.Clear();
            this.favMore = "";
            this.favEmptyText = "";
            if (!this.bookmarkRect.IsEmpty)
            {
                this.bookmarkLabel = Tr.T("Bookmarked");
                this.bookmarkLabelWidth = (int)Game1.smallFont.MeasureString(this.bookmarkLabel).X;
                int x0 = this.bookmarkRect.X + this.bookmarkLabelWidth + 14;
                int room = Math.Max(0, this.bookmarkRect.Right - x0);
                int fits = Math.Min(this.favCache.Count, (room + 6) / (BookmarkSlot + 6));
                if (fits < this.favCache.Count)
                    fits = Math.Max(0, Math.Min(fits, (room - 44 + 6) / (BookmarkSlot + 6))); // leave room for "+N"
                int y = this.bookmarkRect.Y + (this.bookmarkRect.Height - BookmarkSlot) / 2 - 2;
                for (int k = 0; k < fits; k++)
                    this.chips.Add((new Rectangle(x0 + k * (BookmarkSlot + 6), y, BookmarkSlot, BookmarkSlot), this.favCache[k]));
                if (this.favCache.Count > fits)
                    this.favMore = "+" + (this.favCache.Count - fits);
                if (this.favCache.Count == 0)
                    this.favEmptyText = Ui.Fit("Pin options with the star to get one-click shortcuts here.", room);
            }

            string role = !Context.IsMultiplayer ? "Single player" : Context.IsMainPlayer ? "Host" : "Farmhand: world options are locked";

            // footer: "< previous   page N of M   next >" (spread: previous and the page number under the left page, next under the right)
            this.footMid = string.Format(Tr.T("page {0} of {1}"), this.pageIndex + 1, this.pages.Count);
            int midWidth = (int)Game1.smallFont.MeasureString(this.footMid).X;
            var prevFooter = this.twoPages ? this.footerLeft : this.footer;
            this.footMidX = prevFooter.Center.X - midWidth / 2;
            int side = Math.Max(0, (prevFooter.Width - midWidth) / 2 - 40);
            int nextSide = this.twoPages ? this.footer.Width / 2 - 40 : side;
            this.footPrevText = this.pageIndex > 0 && side > 40 ? Ui.Fit(this.pages[this.pageIndex - 1].Name, side) : "";
            this.footNextText = this.pageIndex < this.pages.Count - 1 && nextSide > 40 ? Ui.Fit(this.pages[this.pageIndex + 1].Name, nextSide) : "";
            int prevWidth = (int)Game1.smallFont.MeasureString(this.footPrevText).X;
            int nextWidth = (int)Game1.smallFont.MeasureString(this.footNextText).X;
            this.footPrev = this.footPrevText.Length > 0 ? new Rectangle(prevFooter.X, prevFooter.Y, 20 + prevWidth, prevFooter.Height) : Rectangle.Empty;
            this.footNext = this.footNextText.Length > 0 ? new Rectangle(this.footer.Right - 20 - nextWidth, this.footer.Y, 20 + nextWidth, this.footer.Height) : Rectangle.Empty;
            this.footHint = Ui.Fit(Tr.F($"{this.mod.Config.OpenMenuKey} opens this menu  -  right-click a toggle to give it a hotkey  -  {role}"), this.footer.Width - 8);

            // multiplayer role: under the title page (fallback) or at the start of the right page's footer (spread)
            if (!Context.IsMultiplayer)
                this.roleText = "";
            else if (this.twoPages)
                this.roleText = Ui.Fit(role, this.footer.Width - (this.footNext.IsEmpty ? 0 : this.footNext.Width + 24) - 8);
            else
                this.roleText = Ui.Fit(role, this.roleRect.Width);
        }

        private static void SetScrollbar(Pane pane, int x)
        {
            pane.Up = new Rectangle(x, pane.Area.Y, 44, 48);
            pane.Down = new Rectangle(x, pane.Area.Bottom - 48, 44, 48);
            pane.Track = new Rectangle(x + 10, pane.Up.Bottom + 4, 24, Math.Max(0, pane.Down.Y - pane.Up.Bottom - 8));
        }

        /// <summary>Book: cut the rows into lines (a row is one line; a run of <see cref="MenuOption.Tileable"/> rows becomes lines of
        /// grid tiles when at least two tiles fit across a column), share the lines out between the two pages and work out each
        /// page's scroll range. Called whenever the rows or the layout change.</summary>
        private void BuildLines()
        {
            var left = this.panes[0];
            var right = this.panes[1];
            this.allLines.Clear();
            this.rowLine.Clear();
            left.Lines.Clear();
            right.Lines.Clear();

            int colWidth = right.Area.Width;
            this.tileCols = Math.Clamp((colWidth + TileGap) / (TileMinWidth + TileGap), 1, MaxTileColumns);
            this.tileWidth = (colWidth - (this.tileCols - 1) * TileGap) / this.tileCols;
            bool grid = this.tileCols >= 2;

            int i = 0;
            while (i < this.rows.Count)
            {
                var row = this.rows[i];
                if (grid && row.Tileable)
                {
                    int first = i;
                    while (i < this.rows.Count && i - first < this.tileCols && this.rows[i].Tileable)
                    {
                        this.rows[i].AsTile = true;
                        i++;
                    }
                    this.allLines.Add(new Line(first, i - first, TileHeight + TileGap, true, false));
                    continue;
                }
                row.AsTile = false;
                this.allLines.Add(new Line(i, 1, row.Height, false, row is HeaderOption));
                i++;
            }

            // share the lines out: [0, split) on the left page, the rest on the right
            int split = this.SplitLine();
            this.splitRow = split < this.allLines.Count ? this.allLines[split].First : this.rows.Count;
            for (int l = 0; l < this.allLines.Count; l++)
            {
                var pane = l < split ? left : right;
                var line = this.allLines[l];
                pane.Lines.Add(line);
                for (int k = 0; k < line.Count; k++)
                    this.rowLine.Add(pane.Lines.Count - 1);
            }
            left.FirstRow = 0;
            left.EndRow = right.FirstRow = this.splitRow;
            right.EndRow = this.rows.Count;
            foreach (var pane in this.panes)
            {
                pane.Max = MaxScrollOf(pane);
                pane.Scroll = Math.Clamp(pane.Scroll, 0, pane.Max);
                pane.Placed = -1;
            }
            this.placeValid = false;
        }

        /// <summary>Book: the first line that goes on the right page. Whole sections (a header and its rows; rows before the first
        /// header count as one) go on the left page in order while the left page stays about half of the spread, counting the
        /// search and title above its list; the rest go on the right. A page with a single section keeps it on the left page when
        /// it fits there, else shares it line by line so both pages are used. 0 when the left page has no list.</summary>
        private int SplitLine()
        {
            int n = this.allLines.Count;
            var left = this.panes[0];
            if (left.Area.IsEmpty || n == 0)
                return 0;

            int total = 0, sections = 0;
            for (int l = 0; l < n; l++)
            {
                total += this.allLines[l].Height;
                if (l == 0 || this.allLines[l].Header)
                    sections++;
            }
            // the left page's list is shorter by the search and title; count that space as already filled
            int offset = Math.Max(0, this.panes[1].Area.Height - left.Area.Height);
            int half = (total + offset) / 2;

            if (sections <= 1)
            {
                if (total <= left.Area.Height)
                    return n;
                int used = offset, line = 0;
                while (line < n - 1 && used + this.allLines[line].Height <= half)
                    used += this.allLines[line++].Height;
                return Math.Max(1, line);
            }

            int split = this.SectionEnd(0);
            int height = offset + this.LinesHeight(0, split);
            while (split < n)
            {
                int end = this.SectionEnd(split);
                if (end >= n)
                    break; // the last section always goes on the right page
                int sectionHeight = this.LinesHeight(split, end);
                if (height + sectionHeight > half + BalanceSlack)
                    break;
                height += sectionHeight;
                split = end;
            }
            return split;
        }

        /// <summary>Book: the line after the section that starts at <paramref name="start"/> (the next header, or the end).</summary>
        private int SectionEnd(int start)
        {
            int l = start + 1;
            while (l < this.allLines.Count && !this.allLines[l].Header)
                l++;
            return l;
        }

        private int LinesHeight(int from, int to)
        {
            int h = 0;
            for (int l = from; l < to; l++)
                h += this.allLines[l].Height;
            return h;
        }

        /// <summary>Book: the first line from which the rest of the page's lines fit in its list.</summary>
        private static int MaxScrollOf(Pane pane)
        {
            int h = 0;
            for (int l = pane.Lines.Count - 1; l >= 0; l--)
            {
                h += pane.Lines[l].Height;
                if (h > pane.Area.Height)
                    return Math.Min(l + 1, pane.Lines.Count - 1);
            }
            return 0;
        }

        /// <summary>Book: give the rows on both pages their bounds (only when a scroll, the rows or the layout changed). Rows
        /// scrolled out of their page get empty bounds, so they are neither drawn nor clickable.</summary>
        private void EnsurePlaced()
        {
            if (this.placeValid && this.panes[0].Placed == this.panes[0].Scroll && this.panes[1].Placed == this.panes[1].Scroll)
                return;
            foreach (var row in this.rows)
                row.Bounds = Rectangle.Empty;
            foreach (var pane in this.panes)
            {
                pane.Placed = pane.Scroll;
                if (pane.Area.IsEmpty)
                    continue;
                int y = pane.Area.Y;
                for (int l = pane.Scroll; l < pane.Lines.Count; l++)
                {
                    var ln = pane.Lines[l];
                    if (y + ln.Height > pane.Area.Bottom && l > pane.Scroll)
                        break;
                    if (ln.Tiles)
                    {
                        for (int k = 0; k < ln.Count; k++)
                            this.rows[ln.First + k].Bounds = new Rectangle(pane.Area.X + k * (this.tileWidth + TileGap), y, this.tileWidth, TileHeight);
                    }
                    else
                        this.rows[ln.First].Bounds = new Rectangle(pane.Area.X, y, pane.Area.Width, ln.Height);
                    y += ln.Height;
                }
            }
            this.placeValid = true;
        }

        /// <summary>Book: the page (0 left, 1 right) a row is on.</summary>
        private int PaneOf(int row) => row < this.splitRow ? 0 : 1;

        private int LineOfRow(int row) => row >= 0 && row < this.rowLine.Count ? this.rowLine[row] : 0;

        /// <summary>Book: the first row shown on the left page (or the right page when the left one has no list).</summary>
        private int TopRowBook()
        {
            var pane = this.panes[0].HasRows ? this.panes[0] : this.panes[1];
            return pane.Lines.Count > 0 ? pane.Lines[Math.Clamp(pane.Scroll, 0, pane.Lines.Count - 1)].First : 0;
        }

        /// <summary>Book: scroll the page that holds the row so the row is at its top (or as near as the page allows).</summary>
        private void ScrollToRow(int row)
        {
            if (row < 0 || row >= this.rows.Count)
                return;
            var pane = this.panes[this.PaneOf(row)];
            pane.Scroll = Math.Clamp(this.LineOfRow(row), 0, pane.Max);
        }

        /// <summary>Book: scroll the page that holds the row just enough to show it whole.</summary>
        private void ScrollIntoView(int row)
        {
            if (row < 0 || row >= this.rows.Count)
                return;
            var pane = this.panes[this.PaneOf(row)];
            int line = this.LineOfRow(row);
            if (line < pane.Scroll)
                pane.Scroll = line;
            else
            {
                int h = 0;
                for (int l = pane.Scroll; l <= line && l < pane.Lines.Count; l++)
                    h += pane.Lines[l].Height;
                while (pane.Scroll < line && h > pane.Area.Height)
                    h -= pane.Lines[pane.Scroll++].Height;
            }
            pane.Scroll = Math.Clamp(pane.Scroll, 0, Math.Max(pane.Max, 0));
        }

        /// <summary>Book: the page under the point that has a list, else the page with a list (the right one if both have).</summary>
        private int PaneAt(int x, int y)
        {
            if (this.panes[0].HasRows && this.leftPage.Contains(x, y))
                return 0;
            if (this.panes[1].HasRows && this.rightPage.Contains(x, y))
                return 1;
            if (this.leftPage.Contains(x, y) || this.rightPage.Contains(x, y))
                return this.panes[1].HasRows ? 1 : 0;
            return this.focus >= 0 && this.focus < this.rows.Count ? this.PaneOf(this.focus) : this.panes[1].HasRows ? 1 : 0;
        }

        private void ScrollPane(int index, int delta)
        {
            var pane = this.panes[index];
            int before = pane.Scroll;
            pane.Scroll = Math.Clamp(pane.Scroll + delta, 0, pane.Max);
            if (before != pane.Scroll)
                Game1.playSound("shiny4");
        }

        private static Rectangle ThumbRect(Pane pane)
        {
            const int thumbH = 40;
            float t = pane.Max == 0 ? 0 : pane.Scroll / (float)pane.Max;
            return new Rectangle(pane.Track.X, pane.Track.Y + (int)(t * (pane.Track.Height - thumbH)), 24, thumbH);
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
            bool full = false;
            for (int i = 0; i < this.rows.Count; i++)
            {
                var row = this.rows[i];
                // once a row doesn't fit, the list is full: a shorter row further down (a note) mustn't drop into the gap out of order
                full |= i >= this.scroll && y + row.Height > this.list.Bottom;
                if (i < this.scroll || full)
                {
                    row.Bounds = Rectangle.Empty;
                    continue;
                }
                row.Bounds = new Rectangle(this.list.X, y, this.list.Width, row.Height);
                y += row.Height;
                this.visibleCount++;
            }
        }

        /// <summary>Classic: the scroll range of the list (the Book keeps one per page, see <see cref="Pane.Max"/>).</summary>
        private int MaxScroll() => this.ClassicMaxScroll();

        private int ClassicMaxScroll()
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

        private void ClampScroll()
        {
            if (BookTheme)
            {
                foreach (var pane in this.panes)
                    pane.Scroll = Math.Clamp(pane.Scroll, 0, pane.Max);
                return;
            }
            this.scroll = Math.Clamp(this.scroll, 0, this.MaxScroll());
        }

        /// <summary>The favourite star at the end of a row. Grid tiles have none (the Book's picture page has the bookmark button).</summary>
        private Rectangle StarRect(MenuOption row) => new(row.Bounds.Right - StarSize - 8, row.Bounds.Center.Y - StarSize / 2, StarSize, StarSize);

        /// <summary>Whether a row shows its favourite star right now.</summary>
        private static bool HasStar(MenuOption row) => row.Favouritable && !row.AsTile;

        /// <summary>The clickable area of a page's tab. Classic: the visible part of the tab; general pages sit on the top edge,
        /// feature pages down the left edge. Book: the page's ribbon.</summary>
        private Rectangle TabRect(int i)
        {
            if (BookTheme)
                return this.tabRects[i];
            int slot = this.tabSlot[i];
            if (this.pages[i].Side)
            {
                int side = this.SideEdge;
                return new(this.xPositionOnScreen - side + 4, this.yPositionOnScreen + this.SideTop + slot * this.SideStep, side, Math.Min(side, this.SideStep));
            }
            int size = this.TabEdge;
            return new(this.xPositionOnScreen + this.TopLeft + slot * this.TopStep, this.yPositionOnScreen - size + 4, Math.Min(size, this.TopStep), size);
        }

        /// <summary>Classic tabs shrink a little when there are many pages or the window is small.</summary>
        private int TabEdge => Math.Clamp((this.width - 80) / Math.Max(1, this.topCount) - TabGap, 44, TabSize);
        private int SideEdge => Math.Clamp((this.height - 80) / Math.Max(1, this.sideCount) - TabGap, SideMin, TabSize);

        private bool TopFits => this.topCount * (44 + TabGap) <= this.width - 80;
        private int TopLeft => this.TopFits ? 40 : 16;
        private int TopStep => this.TopFits ? this.TabEdge + TabGap : Math.Min(44 + TabGap, (this.width - 72) / Math.Max(1, this.topCount));

        /// <summary>The smallest box the side tabs are drawn as.</summary>
        private const int SideMin = 40;
        /// <summary>Whether the side tabs fit the window with gaps between them. If not, they use the window's whole height and overlap as much as needed.</summary>
        private bool SideFits => this.sideCount * (SideMin + TabGap) <= this.height - 80;
        private int SideTop => this.SideFits ? 40 : 20;
        private int SideStep => this.SideFits ? this.SideEdge + TabGap : Math.Min(SideMin + TabGap, (this.height - 40) / Math.Max(1, this.sideCount));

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
            int old = this.pageIndex;
            if (index != old)
                this.EndFavEdit();
            this.pageIndex = index;
            TextInputOption.Active?.Stop();
            this.search.Text = "";
            this.lastQuery = "";
            this.wantSearch = false;
            this.search.Selected = false;
            this.mod.Config.LastPage = this.Page.Id;
            if (this.Page.Id == FavouritesId)
                this.BuildAll();
            if ((old >= 0 && old < this.pages.Count && this.pages[old].Id == FavouritesId) != this.OnFavouritesPage)
                this.Layout(); // the favourites strip comes and goes with the Favourites page
            this.RefreshRows();
            if (index != old && BookTheme && this.mod.Config.MenuAnimations)
            {
                // turn the page: forward flips the right page over to the left, back the other way
                this.turnStart = Now;
                this.turnForward = index > old;
                Game1.playSound("shwip");
            }
            else
                Game1.playSound("smallSelect");
        }

        private void ToggleFavourite(MenuOption option) => this.ToggleFavourite(option.Id);

        private void ToggleFavourite(string id)
        {
            var favs = this.mod.Config.Favourites;
            if (favs.Remove(id))
                Game1.playSound("trashcan");
            else
            {
                favs.Add(id);
                Game1.playSound("coin");
            }
            this.mod.SaveConfig();
            if (this.mod.Config.Favourites.Count < 2)
                this.EndFavEdit();
            this.RefreshFavourites();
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
                // Book: scroll the page that holds the row
                if (BookTheme)
                    this.ScrollToRow(row);
                else
                    this.scroll = row;
                this.ClampScroll();
                this.focus = row;
            }
        }

        /// <summary>The menu style setting changed: lay the window out in the new look at once, keeping the page, search, scroll and focus.</summary>
        public void ApplyTheme()
        {
            bool book = this.mod.Config.MenuTheme == 1;
            if (book == BookTheme)
                return;
            // Classic scrolls one list by rows, the Book each page by lines: keep the same first row (Book to Classic: the focused
            // row if there is one, else the left page's first row) and scroll the Book page that holds it
            bool hasFocus = this.focus >= 0 && this.focus < this.rows.Count;
            int firstRow = BookTheme ? (hasFocus ? this.focus : this.TopRowBook()) : this.scroll;
            BookTheme = book;
            this.turnStart = -1;
            // drop the old look's click areas; Book rebuilds its own in Layout, Classic its favourites strip on the next draw
            this.chips.Clear();
            this.footPrev = this.footNext = Rectangle.Empty;
            this.Layout(); // section headers change height between the looks
            if (book)
            {
                this.ScrollToRow(firstRow);
                if (hasFocus)
                    this.ScrollIntoView(this.focus);
            }
            else
                this.scroll = firstRow;
            this.placeValid = false;
            this.ClampScroll();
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
            this.captureHint = Tr.F($"Press a key for \"{toggle.Label}\" (Backspace clears, Esc cancels)");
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
            if (BookTheme)
            {
                this.MoveFocusBook(direction);
                return;
            }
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

        /// <summary>Book: up/down moves the focus within its page (a whole line of tiles in a grid) and scrolls that page to keep it
        /// in view. A focus that was scrolled out of view starts again from the rows the page shows.</summary>
        private void MoveFocusBook(int direction)
        {
            if (this.rows.Count == 0)
                return;
            this.EnsurePlaced();
            int i;
            if (this.focus < 0 || this.focus >= this.rows.Count)
                i = this.VisibleFocus(this.PaneAt(Game1.getMouseX(true), Game1.getMouseY(true)), direction);
            else if (this.rows[this.focus].Bounds.IsEmpty)
                i = this.VisibleFocus(this.PaneOf(this.focus), direction);
            else
                i = this.NextFocus(this.focus, direction);
            if (i >= 0)
                this.SetFocusBook(i);
        }

        /// <summary>Book: the next focusable row up or down on the same page (-1 at the page's end).</summary>
        private int NextFocus(int from, int direction)
        {
            var pane = this.panes[this.PaneOf(from)];
            int lo = pane.FirstRow, hi = pane.EndRow;
            int i = from;
            if (this.rows[from].AsTile)
            {
                // the run of tiles this one belongs to (on this page); its lines start at the run's first tile
                int runStart = from, runEnd = from + 1;
                while (runStart > lo && this.rows[runStart - 1].AsTile)
                    runStart--;
                while (runEnd < hi && this.rows[runEnd].AsTile)
                    runEnd++;
                int target = from + direction * this.tileCols;
                if (target >= runStart && target < runEnd)
                    return target;
                if (direction > 0)
                {
                    // a shorter last line below: go to its last tile
                    if ((from - runStart) / this.tileCols < (runEnd - 1 - runStart) / this.tileCols)
                        return runEnd - 1;
                    i = runEnd - 1;
                }
                else
                    i = runStart;
            }
            do
            {
                i += direction;
            }
            while (i >= lo && i < hi && !this.rows[i].Focusable);
            return i >= lo && i < hi ? i : -1;
        }

        /// <summary>Book: the first (down) or last (up) focusable row a page shows right now; if it shows none, the page's first
        /// focusable row from its scroll position on. Tries the other page when this one has nothing to focus.</summary>
        private int VisibleFocus(int paneIndex, int direction)
        {
            for (int attempt = 0; attempt < 2; attempt++, paneIndex = 1 - paneIndex)
            {
                var pane = this.panes[paneIndex];
                if (!pane.HasRows)
                    continue;
                int found = -1;
                for (int r = pane.FirstRow; r < pane.EndRow; r++)
                {
                    if (this.rows[r].Focusable && !this.rows[r].Bounds.IsEmpty)
                    {
                        found = r;
                        if (direction > 0)
                            break;
                    }
                }
                if (found >= 0)
                    return found;
                int start = pane.Lines.Count > 0 ? pane.Lines[Math.Clamp(pane.Scroll, 0, pane.Lines.Count - 1)].First : pane.FirstRow;
                for (int r = start; r < pane.EndRow; r++)
                {
                    if (this.rows[r].Focusable)
                        return r;
                }
                for (int r = pane.FirstRow; r < start; r++)
                {
                    if (this.rows[r].Focusable)
                        return r;
                }
            }
            return -1;
        }

        /// <summary>Book: focus a row, scroll its page to show it, and move the cursor onto it.</summary>
        private void SetFocusBook(int i)
        {
            this.focus = i;
            this.ScrollIntoView(i);
            this.EnsurePlaced();
            var row = this.rows[i];
            row.OnFocused();
            Game1.setMousePosition(row.FocusPoint, true);
            Game1.playSound("shiny4");
        }

        /// <summary>Book: left/right towards the other page moves the focus to the nearest row it shows.</summary>
        private void JumpPage(int fromPane, int direction)
        {
            int target = fromPane == 0 && direction > 0 ? 1 : fromPane == 1 && direction < 0 ? 0 : -1;
            if (target < 0 || !this.panes[target].HasRows)
                return;
            var pane = this.panes[target];
            var from = this.rows[this.focus].Bounds.Center;
            int best = -1;
            long bestScore = long.MaxValue;
            for (int r = pane.FirstRow; r < pane.EndRow; r++)
            {
                var row = this.rows[r];
                if (!row.Focusable || row.Bounds.IsEmpty)
                    continue;
                var c = row.Bounds.Center;
                long score = Math.Abs(c.Y - from.Y) * 4096L + Math.Abs(c.X - from.X);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = r;
                }
            }
            if (best < 0)
                best = this.VisibleFocus(target, 1);
            if (best >= 0 && this.PaneOf(best) == target)
                this.SetFocusBook(best);
        }

        /// <summary>Gamepad/keyboard left or right: adjust the focused row. Book: move between the tiles of a grid line, and from a
        /// grid edge or any row that doesn't use left/right (sliders, steppers and choices do) on to the other page.</summary>
        private void Adjust(int direction)
        {
            if (!BookTheme)
            {
                this.Focused?.OnAdjust(direction);
                return;
            }
            if (this.focus < 0 || this.focus >= this.rows.Count)
                return;
            this.EnsurePlaced();
            var row = this.rows[this.focus];
            int paneIndex = this.PaneOf(this.focus);
            if (row.Bounds.IsEmpty)
            {
                // the focus was scrolled away: pick it up again on its page first
                int i = this.VisibleFocus(paneIndex, 1);
                if (i >= 0)
                    this.SetFocusBook(i);
                return;
            }
            if (row.AsTile)
            {
                var line = this.panes[paneIndex].Lines[this.LineOfRow(this.focus)];
                int k = this.focus - line.First + direction;
                if (k >= 0 && k < line.Count)
                    this.SetFocusBook(line.First + k);
                else
                    this.JumpPage(paneIndex, direction);
                return;
            }
            bool twoLists = this.panes[0].HasRows && this.panes[1].HasRows;
            if (!twoLists || row.UsesLeftRight || (row is ActionsOption actions && actions.CanStep(direction)))
                this.Focused?.OnAdjust(direction);
            else
                this.JumpPage(paneIndex, direction);
        }

        /************ input ************/

        public override bool overrideSnappyMenuCursorMovementBan() => true;

        public override void snapToDefaultClickableComponent()
        {
            // free cursor + our own row focus instead of vanilla snapping
        }

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            if (this.favDrag != null)
            {
                if (this.favCarry)
                    this.FinishCarry(x, y);
                return; // held: the game repeats A as clicks, the release drops it
            }
            if (this.upperRightCloseButton != null && this.upperRightCloseButton.containsPoint(x, y))
            {
                this.exitThisMenu();
                return;
            }
            if (TextInputOption.Active is { } typing && !typing.Bounds.Contains(x, y))
                typing.Stop();
            if (BookTheme)
                this.EnsurePlaced();

            // a click during a page turn just finishes it
            if (this.Turning)
            {
                this.turnStart = -1;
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

            // page tabs / ribbons
            for (int i = 0; i < this.pages.Count; i++)
            {
                if (this.TabRect(i).Contains(x, y))
                {
                    this.SwitchPage(i);
                    return;
                }
            }

            if (BookTheme)
            {
                // footer: previous / next page
                if (!this.Searching && this.captureHint == null)
                {
                    if (this.footPrev.Contains(x, y))
                    {
                        this.SwitchPage(this.pageIndex - 1);
                        return;
                    }
                    if (this.footNext.Contains(x, y))
                    {
                        this.SwitchPage(this.pageIndex + 1);
                        return;
                    }
                }
            }

            // favourites strip (Classic) / bookmarked slots (Book)
            foreach (var (rect, option) in this.chips)
            {
                if (!rect.Contains(x, y))
                    continue;
                // act on release (like a button)
                this.chipPressed = option;
                return;
            }

            // scrollbar (Book: one on each page that needs one)
            if (BookTheme)
            {
                for (int p = 0; p < this.panes.Length; p++)
                {
                    var pane = this.panes[p];
                    if (!pane.CanScroll)
                        continue;
                    if (pane.Up.Contains(x, y))
                    {
                        this.ScrollPane(p, -1);
                        return;
                    }
                    if (pane.Down.Contains(x, y))
                    {
                        this.ScrollPane(p, 1);
                        return;
                    }
                    if (new Rectangle(pane.Track.X - 8, pane.Track.Y, pane.Track.Width + 16, pane.Track.Height).Contains(x, y))
                    {
                        this.draggingThumb = true;
                        this.dragPane = p;
                        this.leftClickHeld(x, y);
                        return;
                    }
                }
            }
            else if (this.scrollUp.Contains(x, y))
            {
                this.Scroll(-1);
                return;
            }
            else if (this.scrollDown.Contains(x, y))
            {
                this.Scroll(1);
                return;
            }
            else if (new Rectangle(this.scrollTrack.X - 8, this.scrollTrack.Y, this.scrollTrack.Width + 16, this.scrollTrack.Height).Contains(x, y))
            {
                this.draggingThumb = true;
                this.leftClickHeld(x, y);
                return;
            }

            // preview panel
            if (this.ActivePreview != null && this.previewArea.Contains(x, y))
            {
                this.previewHeld = this.ActivePreview;
                string? favourite = this.ActivePreview.Click(x, y, this.previewArea);
                if (favourite != null)
                    this.ToggleFavourite(favourite);
                return;
            }

            // rows
            for (int i = 0; i < this.rows.Count; i++)
            {
                var row = this.rows[i];
                if (row.Bounds == Rectangle.Empty || !row.Bounds.Contains(x, y))
                    continue;
                this.focus = row.Focusable ? i : this.focus;
                if (this.FavEditing && this.favCache.Contains(row) && !(HasStar(row) && this.StarRect(row).Contains(x, y)))
                {
                    // Edit mode: pick the row up instead of using it
                    this.favDrag = row;
                    this.favGrab = new Point(x - row.Bounds.X, y - row.Bounds.Y);
                    this.favDragHome = row.Bounds;
                    this.favScrollTick = 0;
                    this.favCarry = false;
                    this.favPressAt = new Point(x, y);
                    this.favBefore = this.mod.Config.Favourites.ToList();
                    this.favLiveMouse = null;
                    Game1.playSound("pickUpItem");
                    return;
                }
                if (HasStar(row) && this.StarRect(row).Contains(x, y))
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
            if (this.draggingThumb && BookTheme)
            {
                if (this.dragPane < 0)
                    return;
                var pane = this.panes[this.dragPane];
                float pt = (y - pane.Track.Y) / (float)Math.Max(1, pane.Track.Height);
                int to = (int)Math.Round(Math.Clamp(pt, 0f, 1f) * pane.Max);
                if (to != pane.Scroll)
                {
                    pane.Scroll = to;
                    Game1.playSound("shiny4");
                }
                return;
            }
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
            if (this.chipPressed != null || this.favDrag != null)
                return;
            this.previewHeld?.Held(x, y);
            this.held?.OnHeld(x, y);
        }

        public override void releaseLeftClick(int x, int y)
        {
            if (this.previewHeld is { } panel)
            {
                this.previewHeld = null;
                panel.Released(x, y);
                return;
            }
            if (this.chipPressed != null)
            {
                var option = this.chipPressed;
                this.chipPressed = null;
                if (!option.Enabled)
                    Game1.playSound("cancel");
                else if (!option.QuickActivate())
                    this.GoToOption(option);
                return;
            }
            if (this.favDrag != null)
            {
                if (!this.favCarry && Math.Abs(x - this.favPressAt.X) + Math.Abs(y - this.favPressAt.Y) < 10)
                    this.favCarry = true; // a tap: keep it picked up, the next click or A drops it
                else if (!this.favCarry)
                    this.DropFavRow(new Point(x, y));
                return;
            }
            this.draggingThumb = false;
            this.dragPane = -1;
            this.held?.OnRelease();
            this.held = null;
        }

        public override void receiveRightClick(int x, int y, bool playSound = true)
        {
            if (BookTheme)
                this.EnsurePlaced();
            if (this.Turning)
            {
                this.turnStart = -1;
                return;
            }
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

        public override void receiveScrollWheelAction(int direction)
        {
            if (this.ActivePreview != null && this.previewArea.Contains(Game1.getMouseX(true), Game1.getMouseY(true)) && this.ActivePreview.Scroll(direction))
                return;
            // Book: the wheel scrolls the page under the cursor
            if (BookTheme)
                this.ScrollPane(this.PaneAt(Game1.getMouseX(true), Game1.getMouseY(true)), direction > 0 ? -1 : 1);
            else
                this.Scroll(direction > 0 ? -1 : 1);
        }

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

            if (TextInputOption.Active is { } input)
            {
                input.Key(key);
                return; // typed characters go to the row's text box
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

            if (this.FavEditing && this.FavKey(key))
                return;

            if (key == Keys.Escape || Game1.options.doesInputListContain(Game1.options.menuButton, key))
            {
                this.exitThisMenu();
                return;
            }

            if ((key == Keys.Enter || Game1.options.doesInputListContain(Game1.options.actionButton, key)) && this.ActivateFocusedTile())
                return;

            switch (key)
            {
                case Keys.Up: this.MoveFocus(-1); break;
                case Keys.Down: this.MoveFocus(1); break;
                case Keys.Left: this.Adjust(-1); break;
                case Keys.Right: this.Adjust(1); break;
                case Keys.PageUp: this.SwitchPage(this.pageIndex - 1); break;
                case Keys.PageDown: this.SwitchPage(this.pageIndex + 1); break;
            }
        }

        /// <summary>Edit order with the keyboard: Enter picks up the focused favourite and drops it, the arrows move it, Escape undoes.</summary>
        private bool FavKey(Keys key)
        {
            bool action = key == Keys.Enter || Game1.options.doesInputListContain(Game1.options.actionButton, key);
            if (this.favDrag != null && this.favCarry)
            {
                if (key == Keys.Up || Game1.options.doesInputListContain(Game1.options.moveUpButton, key))
                    this.MoveCarried(-1);
                else if (key == Keys.Down || Game1.options.doesInputListContain(Game1.options.moveDownButton, key))
                    this.MoveCarried(1);
                else if (key == Keys.Escape || Game1.options.doesInputListContain(Game1.options.menuButton, key))
                    this.CancelCarry();
                else if (action)
                {
                    this.ClearFavDrag();
                    Game1.playSound("stoneStep");
                }
                return true; // nothing else while a row is picked up
            }
            if (action && this.focus >= 0 && this.focus < this.rows.Count && this.favCache.Contains(this.rows[this.focus]) && !this.rows[this.focus].Bounds.IsEmpty)
            {
                var row = this.rows[this.focus];
                this.favDrag = row;
                this.favCarry = true;
                this.favGrab = new Point(Math.Min(200, row.Bounds.Width / 3), row.Bounds.Height / 2);
                this.favDragHome = row.Bounds;
                this.favBefore = this.mod.Config.Favourites.ToList();
                var at = new Point(row.Bounds.X + this.favGrab.X, row.Bounds.Y + this.favGrab.Y);
                Game1.setMousePosition(at, true);
                this.favLiveMouse = at;
                Game1.playSound("pickUpItem");
                return true;
            }
            return false;
        }

        /// <summary>Book: the action key or A on a focused grid tile runs it (a location tile teleports). False if no tile has the focus.</summary>
        private bool ActivateFocusedTile()
        {
            if (!BookTheme || this.Focused is not { AsTile: true } row || row.Bounds.IsEmpty)
                return false;
            row.QuickActivate();
            return true;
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

            if (this.favDrag != null && this.favCarry)
            {
                switch (button)
                {
                    case Buttons.DPadUp:
                    case Buttons.LeftThumbstickUp:
                        this.MoveCarried(-1);
                        return;
                    case Buttons.DPadDown:
                    case Buttons.LeftThumbstickDown:
                        this.MoveCarried(1);
                        return;
                    case Buttons.B:
                        this.CancelCarry();
                        return;
                    case Buttons.A:
                        return; // the game sends A as a click too, which drops it
                    default:
                        return; // no page switching or adjusting while a row is picked up
                }
            }

            switch (button)
            {
                case Buttons.LeftShoulder: this.SwitchPage(this.pageIndex - 1); break;
                case Buttons.RightShoulder: this.SwitchPage(this.pageIndex + 1); break;
                case Buttons.DPadUp: this.MoveFocus(-1); break;
                case Buttons.DPadDown: this.MoveFocus(1); break;
                case Buttons.DPadLeft: this.Adjust(-1); break;
                case Buttons.DPadRight: this.Adjust(1); break;
                case Buttons.A:
                    // the cursor must still be on the focused tile (A also clicks where the cursor is)
                    if (this.Focused is { AsTile: true } tile && tile.Bounds.Contains(Game1.getMouseX(true), Game1.getMouseY(true)))
                        this.ActivateFocusedTile();
                    break;
                case Buttons.Y:
                    if (this.focus >= 0 && this.focus < this.rows.Count && this.rows[this.focus].Favouritable)
                        this.ToggleFavourite(this.rows[this.focus]);
                    break;
                case Buttons.B:
                    if (TextInputOption.Active is { } input)
                        input.Stop();
                    else if (this.search.Selected)
                    {
                        this.wantSearch = false;
                        this.search.Selected = false;
                    }
                    else
                        this.exitThisMenu();
                    break;
            }
        }

        public override bool readyToClose() => this.capturing == null && !this.search.Selected && TextInputOption.Active == null && !(this.favDrag != null && this.favCarry);

        protected override void cleanupBeforeExit()
        {
            this.favEdit = false; // the order is saved just below
            this.ClearFavDrag();
            this.closing = true;
            TextInputOption.Active?.Stop();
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
            if (TextInputOption.Active is { } input)
            {
                if (this.closing || !this.rows.Contains(input))
                    input.Stop();
                else
                    input.Update();
            }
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
            if (this.favDrag != null && !this.FavEditing)
                this.ClearFavDrag();
            this.FavAutoScroll();
        }

        public override void performHoverAction(int x, int y)
        {
            this.hoverText = null;
            this.upperRightCloseButton?.tryHover(x, y);
            if (BookTheme)
                this.EnsurePlaced();
            for (int i = 0; i < this.pages.Count; i++)
            {
                if (this.TabRect(i).Contains(x, y))
                {
                    this.hoverText = Tr.T(this.pages[i].Name);
                    return;
                }
            }
            if (this.ActivePreview != null && this.previewArea.Contains(x, y))
            {
                this.hoverText = this.ActivePreview.HoverText(x, y);
                if (this.hoverText != null)
                    return;
            }
            foreach (var row in this.rows)
            {
                if (row is CustomOption custom && row.Bounds != Rectangle.Empty && row.Bounds.Contains(x, y))
                {
                    this.hoverText = custom.HoverText(x, y);
                    return;
                }
                if (row is NoteOption { Cut: true } note && row.Bounds.Contains(x, y))
                {
                    this.hoverText = note.DisplayLabel; // a shortened note: show all of it
                    return;
                }
                if (row.Bounds != Rectangle.Empty && row.Bounds.Contains(x, y) && row.Description.Length > 0)
                {
                    this.hoverText = row.Enabled ? Tr.T(row.Description) : $"{Tr.T(row.Description)}\n({row.DisabledReason})";
                    if (row is ToggleOption && row.Enabled)
                        this.hoverText += "\n\n" + (row is ToggleOption { HotkeyOpens: not null }
                            ? Tr.T("While this is on, the key in its name opens it. Right-click: set one more key that opens it.")
                            : Tr.T("Right-click: set a hotkey to switch it during play."));
                    if (HasStar(row) && this.StarRect(row).Contains(x, y))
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
            if (BookTheme)
                this.DrawBook(b, mouse);
            else
                this.DrawClassic(b, mouse);

            this.upperRightCloseButton?.draw(b);

            this.DrawFavEdit(b, mouse);
            if (this.favDrag == null && this.hoverText != null && this.held == null)
                drawHoverText(b, Game1.parseText(this.hoverText, Game1.smallFont, 420), Game1.smallFont);

            this.drawMouse(b);
        }

        /************ drawing: classic ************/

        private void DrawClassic(SpriteBatch b, Point mouse)
        {
            this.DrawTabs(b, mouse, selected: false);
            drawTextureBox(b, this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height, Color.White);
            this.DrawTabs(b, mouse, selected: true);

            this.DrawHeader(b);
            this.DrawFooterClassic(b);
            this.DrawFavourites(b, mouse);
            this.DrawList(b, mouse);
            if (this.ActivePreview != null)
                this.ActivePreview.Draw(b, this.previewArea, mouse);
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
                    drawTextureBox(b, rect.X + lift, rect.Y, rect.Width + (isCurrent ? 24 : 16), Math.Max(SideMin, rect.Height), tint);
                    if (rect.Height < 36)
                        iconSize = 24;
                    Ui.IconAt(b, this.pages[i].Icon, rect.X + lift + (rect.Width - iconSize) / 2 + 2, rect.Y + (Math.Max(SideMin, rect.Height) - iconSize) / 2, iconSize, iconTint);
                    continue;
                }
                // the box runs down into the window so its bottom edge is hidden (or overlaps for the current tab)
                if (rect.Width < 36)
                    iconSize = 24;
                int box = Math.Max(SideMin, rect.Width);
                drawTextureBox(b, rect.X, rect.Y + lift, box, rect.Height + (isCurrent ? 24 : 16), tint);
                Ui.IconAt(b, this.pages[i].Icon, rect.X + (box - iconSize) / 2, rect.Y + lift + (rect.Height - iconSize) / 2 + 2, iconSize, iconTint);
            }
        }


        private void DrawFooterClassic(SpriteBatch b)
        {
            string role = !Context.IsMultiplayer ? "Single player" : Context.IsMainPlayer ? "Host" : "Farmhand: world options are locked";
            string text = Tr.F($"Stardew G-Core  -  {this.mod.Config.OpenMenuKey} opens this menu  -  right-click a toggle to give it a hotkey  -  {role}");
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
            if (this.favStrip.Height == 0)
            {
                // no strip on the Favourites page: a hotkey prompt shows over the top of the list for the moment it's needed
                if (this.captureHint != null)
                {
                    var hint = new Rectangle(this.favStrip.X, this.favStrip.Y, this.favStrip.Width, 56);
                    Ui.Fill(b, hint, Ui.Highlight * 0.95f);
                    Ui.TextMid(b, Ui.Fit(this.captureHint, hint.Width - 24), hint, 12);
                }
                return;
            }
            Ui.Fill(b, new Rectangle(this.favStrip.X, this.favStrip.Bottom + 4, this.favStrip.Width, 4), new Color(180, 120, 60) * 0.5f);
            Ui.IconAt(b, "star", this.favStrip.X + 4, this.favStrip.Y + 12, 32);

            if (this.captureHint != null)
            {
                Ui.Fill(b, this.favStrip, Ui.Highlight * 0.9f);
                Ui.TextMid(b, Ui.Fit(this.captureHint, this.favStrip.Width - 60), this.favStrip, 44);
                return;
            }

            var favs = this.favCache;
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

        /************ drawing: book ************/

        private void DrawBook(SpriteBatch b, Point mouse)
        {
            // hard drop shadow, then the wooden cover
            Almanac.RoundRect(b, new Rectangle(this.book.X, this.book.Y + 10, this.book.Width, this.book.Height), CoverRadius, Almanac.Shadow);
            Almanac.Box(b, this.book, CoverRadius, CoverEdge, Almanac.Cover, Almanac.Outline);
            // ribbons sit between the cover and the pages
            this.DrawRibbons(b, mouse);
            this.DrawPages(b);

            this.DrawLeftPage(b, mouse);
            this.DrawSpread(b, mouse);
            this.DrawFooterBook(b, mouse);
            if (this.ActivePreview != null)
                this.ActivePreview.Draw(b, this.previewArea, mouse);
            if (this.Turning)
                this.DrawTurn(b);
        }

        private static int RibbonIcon(int room) => room >= 32 ? 32 : room >= 24 ? 24 : 16;

        /// <summary>Bookmark ribbons: tan, outlined, rounded at the free end; the open page's is cream and sticks out furthest.</summary>
        private void DrawRibbons(SpriteBatch b, Point mouse)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < this.pages.Count; i++)
                {
                    bool current = i == this.pageIndex && !this.Searching;
                    if (current != (pass == 1))
                        continue;
                    var hit = this.tabRects[i];
                    bool hover = !current && hit.Contains(mouse);
                    Color fill = current ? Almanac.Paper : hover ? Almanac.RibbonHover : Almanac.Ribbon;
                    if (this.pages[i].Side)
                    {
                        int reach = current ? SideOut : hover ? SideOut - 6 : SideOut - 12;
                        int left = this.rightPage.Right - 6; // tucked under the page
                        var r = new Rectangle(left, hit.Y, this.book.Right + reach - left, hit.Height);
                        Almanac.Box(b, r, 10, 4, fill, Almanac.Outline, Almanac.Corners.Right);
                        int icon = RibbonIcon(hit.Height - 10);
                        Ui.IconAt(b, this.pages[i].Icon, this.book.Right + (reach - icon) / 2 - 1, hit.Y + (hit.Height - icon) / 2, icon);
                    }
                    else
                    {
                        int rise = current ? RibbonRise : hover ? RibbonRise - 6 : RibbonRise - 12;
                        var r = new Rectangle(hit.X, this.book.Y - rise, hit.Width, rise + CoverInset + 6);
                        Almanac.Box(b, r, 10, 4, fill, Almanac.Outline, Almanac.Corners.Top);
                        int icon = RibbonIcon(hit.Width - 12);
                        Ui.IconAt(b, this.pages[i].Icon, hit.X + (hit.Width - icon) / 2, this.book.Y - rise + 9, icon);
                    }
                }
            }
        }

        /// <summary>The two cream pages, the dark spine between them, and a soft gutter shadow on each side of it.</summary>
        private void DrawPages(SpriteBatch b)
        {
            Almanac.Box(b, this.leftPage, 10, 4, Almanac.Paper, Almanac.Outline);
            Almanac.Box(b, this.rightPage, 10, 4, Almanac.Paper, Almanac.Outline);
            for (int k = 0; k < 4; k++)
            {
                float alpha = 0.035f * (k + 1);
                Ui.Fill(b, new Rectangle(this.leftPage.Right - 4 - (4 - k) * 6, this.leftPage.Y + 4, 6, this.leftPage.Height - 8), Almanac.Outline * alpha);
                Ui.Fill(b, new Rectangle(this.rightPage.X + 4 + (3 - k) * 6, this.rightPage.Y + 4, 6, this.rightPage.Height - 8), Almanac.Outline * alpha);
            }
            var s = new Rectangle(this.spine.X - 2, this.spine.Y, this.spine.Width + 4, this.spine.Height);
            Ui.Fill(b, s, Almanac.Outline);
            Ui.Fill(b, new Rectangle(s.X + 3, s.Y + 4, s.Width - 6, s.Height - 8), Almanac.Spine);
        }

        private void DrawLeftPage(SpriteBatch b, Point mouse)
        {
            // search: an outlined strip on the page with a magnifier
            Almanac.Box(b, this.searchRect, 10, 3, Almanac.Paper, Almanac.StripEdge);
            Ui.IconAt(b, "search", this.searchRect.X + 10, this.searchRect.Y + 8, 32);
            int tx = this.searchRect.X + 50;
            string query = this.search.Text ?? "";
            if (query.Length == 0 && !this.search.Selected)
                Almanac.Small(b, this.placeholder, tx, this.searchRect.Y + 11, Almanac.Muted);
            else
            {
                if (!ReferenceEquals(query, this.searchShownFor))
                {
                    // keep the end of a long query visible
                    this.searchShownFor = query;
                    string shown = query;
                    int room = this.searchRect.Right - 16 - tx;
                    while (shown.Length > 0 && Game1.smallFont.MeasureString(shown).X > room)
                        shown = shown[1..];
                    this.searchShown = shown;
                    this.searchShownWidth = (int)Game1.smallFont.MeasureString(shown).X;
                }
                Utility.drawTextWithShadow(b, this.searchShown, Game1.smallFont, new Vector2(tx, this.searchRect.Y + 11), Game1.textColor);
                if (this.search.Selected && Now % 1000 >= 500)
                    Ui.Fill(b, new Rectangle(tx + this.searchShownWidth + 2, this.searchRect.Y + 10, 4, 28), Almanac.Outline);
            }

            // chapter title
            if (this.titleSprite)
                SpriteText.drawString(b, this.titleText, this.titleRect.X, this.titleRect.Y + (this.titleRect.Height - this.spriteTextHeight) / 2 + 2);
            else
            {
                float h = Game1.dialogueFont.MeasureString("Ay").Y;
                Utility.drawTextWithShadow(b, this.titleText, Game1.dialogueFont, new Vector2(this.titleRect.X, this.titleRect.Y + (this.titleRect.Height - h) / 2), Almanac.Outline);
            }
            if (this.chapterText.Length > 0)
            {
                int cx = this.titleRect.X + this.titleWidth + 14, cy = this.titleRect.Bottom - 34;
                Almanac.Small(b, this.chapterText, cx, cy, Almanac.Rust);
                Almanac.Small(b, this.chapterText, cx + 1, cy, Almanac.Rust);
            }

            if (!this.resultsRect.IsEmpty)
                Utility.drawTextWithShadow(b, this.resultsText, Game1.smallFont, new Vector2(this.resultsRect.X, this.resultsRect.Y + 2), Almanac.Rust);

            // bookmarked: one slim line of favourites under the title
            if (!this.bookmarkRect.IsEmpty)
            {
                var r = this.bookmarkRect;
                int ly = r.Y + (r.Height - 28) / 2;
                Almanac.Small(b, this.bookmarkLabel, r.X, ly, Almanac.Rust);
                Almanac.Small(b, this.bookmarkLabel, r.X + 1, ly, Almanac.Rust);
                if (this.favEmptyText.Length > 0)
                    Almanac.Small(b, this.favEmptyText, r.X + this.bookmarkLabelWidth + 14, ly, Almanac.Muted);
                foreach (var (rect, option) in this.chips)
                {
                    bool enabled = option.Enabled;
                    Almanac.Box(b, rect, 8, option.ChipState == true ? 3 : 2, rect.Contains(mouse) ? Almanac.RowHover : Almanac.Paper, option.ChipState == true ? Almanac.Check : Almanac.StripEdge);
                    Ui.IconAt(b, option.Icon ?? "star", rect.X + (rect.Width - 32) / 2, rect.Y + (rect.Height - 32) / 2, 32, enabled ? null : Color.Gray * 0.7f);
                }
                if (this.favMore.Length > 0)
                {
                    int mx = this.chips.Count > 0 ? this.chips[^1].Rect.Right + 8 : r.X + this.bookmarkLabelWidth + 14;
                    Almanac.Small(b, this.favMore, mx, ly, Almanac.Muted);
                }
                Almanac.DashedH(b, r.X, r.Bottom + 2, r.Width, 2, Almanac.Dash);
            }

            if (this.roleText.Length > 0 && !this.roleRect.IsEmpty)
                Almanac.Small(b, this.roleText, this.roleRect.X, this.roleRect.Y + 2, Context.IsMainPlayer ? Almanac.Muted : Almanac.Rust);
        }

        /// <summary>Footers: the spread puts "< previous  page N of M" under the left page and "next >" under the right one
        /// (the one-page fallback puts all of it under the right page).</summary>
        private void DrawFooterBook(SpriteBatch b, Point mouse)
        {
            Almanac.DashedH(b, this.footer.X, this.footer.Y - 6, this.footer.Width, 2, Almanac.Dash);
            if (!this.footerLeft.IsEmpty)
                Almanac.DashedH(b, this.footerLeft.X, this.footerLeft.Y - 6, this.footerLeft.Width, 2, Almanac.Dash);
            if (this.captureHint != null)
            {
                var r = new Rectangle(this.footer.X - 4, this.footer.Y - 2, this.footer.Width + 8, this.footer.Height + 4);
                Almanac.RoundRect(b, r, 8, Ui.Highlight);
                Ui.TextMid(b, Ui.Fit(this.captureHint, r.Width - 24), r, 12);
                return;
            }
            int ty = this.footer.Y + 2;
            if (this.Searching)
            {
                Almanac.Small(b, this.footHint, this.footer.X + 4, ty, Almanac.Muted);
                return;
            }
            Almanac.Small(b, this.footMid, this.footMidX, ty, Almanac.Muted);
            if (this.twoPages && this.roleText.Length > 0)
                Almanac.Small(b, this.roleText, this.footer.X + 4, ty, Context.IsMainPlayer ? Almanac.Muted : Almanac.Rust);
            if (!this.footPrev.IsEmpty)
            {
                Color c = this.footPrev.Contains(mouse) ? Almanac.Rust : Almanac.Muted;
                Almanac.Triangle(b, this.footPrev.X, this.footPrev.Center.Y, 14, true, c);
                Almanac.Small(b, this.footPrevText, this.footPrev.X + 18, ty, c);
            }
            if (!this.footNext.IsEmpty)
            {
                Color c = this.footNext.Contains(mouse) ? Almanac.Rust : Almanac.Muted;
                Almanac.Small(b, this.footNextText, this.footNext.X, ty, c);
                Almanac.Triangle(b, this.footNext.Right - 7, this.footNext.Center.Y, 14, false, c);
            }
        }

        /// <summary>The rows on both pages: plain rows with a dashed rule under them, grid tiles as outlined cards (the picked one with a
        /// thick rust edge), then the stars and each page's scrollbar.</summary>
        private void DrawSpread(SpriteBatch b, Point mouse)
        {
            this.EnsurePlaced();
            for (int i = 0; i < this.rows.Count; i++)
            {
                var row = this.rows[i];
                if (row.Bounds == Rectangle.Empty)
                    continue;

                if (row.AsTile)
                {
                    bool picked = row.Highlighted;
                    Color fill = i == this.focus ? Almanac.RowFocus : row.Bounds.Contains(mouse) ? Almanac.RowHover : picked ? Almanac.Chip : Almanac.Paper;
                    Almanac.Box(b, row.Bounds, 10, picked ? 4 : 2, fill, picked ? Almanac.Rust : Almanac.StripEdge);
                }
                else if (row.Focusable)
                {
                    if (i == this.focus)
                        Almanac.RoundRect(b, row.Bounds, 10, Almanac.RowFocus);
                    else if (row.Bounds.Contains(mouse))
                        Almanac.RoundRect(b, row.Bounds, 10, Almanac.RowHover);
                    Almanac.DashedH(b, row.Bounds.X + 8, row.Bounds.Bottom - 2, row.Bounds.Width - 16, 2, Almanac.Dash);
                }

                row.Draw(b, mouse);

                if (HasStar(row))
                {
                    var star = this.StarRect(row);
                    bool isFav = this.mod.Config.Favourites.Contains(row.Id);
                    float alpha = isFav ? 1f : star.Contains(mouse) ? 0.9f : 0.45f;
                    Ui.IconAt(b, isFav ? "star" : "star_empty", star.X, star.Y, StarSize, Color.White * alpha);
                }
            }

            // a scrollbar inside each page's outer edge, only when its list doesn't fit
            foreach (var pane in this.panes)
            {
                if (!pane.CanScroll)
                    continue;
                Ui.Sprite(b, Ui.ScrollUp, pane.Up.X, pane.Up.Y);
                Ui.Sprite(b, Ui.ScrollDown, pane.Down.X, pane.Down.Y);
                drawTextureBox(b, Game1.mouseCursors, Ui.SliderTrack, pane.Track.X, pane.Track.Y, pane.Track.Width, pane.Track.Height, Color.White, 4f, false, -1f);
                var thumb = ThumbRect(pane);
                Ui.Sprite(b, Ui.ScrollThumb, thumb.X, thumb.Y);
            }
        }

        /************ drawing: classic list, book page turn ************/

        /// <summary>Classic: the scrolling list of rows (the Book draws its spread in <see cref="DrawSpread"/>).</summary>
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

        /// <summary>The page turn: a blank sheet hinged on the spine, squeezed 1 → 0 over one page and 0 → 1 over the other (cubic ease-in-out).
        /// The new page is already drawn underneath; any click finishes it early.</summary>
        private void DrawTurn(SpriteBatch b)
        {
            float t = (float)((Now - this.turnStart) / TurnMs);
            if (t >= 1f || t < 0f)
            {
                this.turnStart = -1;
                return;
            }
            float e = t < 0.5f ? 4f * t * t * t : 1f - MathF.Pow(-2f * t + 2f, 3f) / 2f;
            float c = MathF.Cos(e * MathF.PI); // 1 → -1
            bool onRight = this.turnForward ? c > 0f : c < 0f;
            float frac = Math.Abs(c);
            var page = onRight ? this.rightPage : this.leftPage;
            int w = (int)(page.Width * frac);
            if (w < 4)
                return;
            var sheet = onRight ? new Rectangle(page.X, page.Y, w, page.Height) : new Rectangle(page.Right - w, page.Y, w, page.Height);
            Almanac.TurningSheet(b, sheet, page, onRight, 1f - frac);
        }
    }
}
