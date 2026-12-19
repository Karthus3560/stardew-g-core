using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Crafting Menu page: the live preview. It's the game's real crafting page drawn onto a picture, so it always looks like
    /// the one in the game. Recipes and tabs can be dragged on it.</summary>
    internal sealed partial class CraftMenuModule
    {
        internal sealed class CraftMenuPreview : IPreviewPanel
        {
            // the page is drawn at full size on a picture this big: tabs on the left, without the trash can
            private const int PageWidth = 880, PageHeight = 680, Left = 56, Top = -72, FullWidth = Left + PageWidth - 4, FullHeight = PageHeight + Top + 8;

            private static readonly Color Mark = new(190, 50, 30);

            /// <summary>Turn to the page with the picked recipe on the next redraw.</summary>
            public static bool Reveal;

            private CraftingPage? page;
            private PageState? state;
            private RenderTarget2D? full, small;
            private Point wantSize;
            private string drawn = "";
            private Rectangle picture;
            private int pageIndex;
            private bool failed;

            // dragging
            private string? dragRecipe, dragTab;
            private Point pressed;
            private bool moved;

            public int ClassicWidth => 640;

            /// <summary>Shown by <see cref="CraftMenuEditor"/> instead of beside the rows.</summary>
            private readonly bool big;

            /// <summary>The buttons under the picture, as drawn last.</summary>
            private readonly List<(Rectangle Bounds, Action Run)> buttons = new();

            public CraftMenuPreview(bool big = false)
            {
                this.big = big;
            }

            /// <summary>Everything the picture depends on.</summary>
            private string Signature()
                => string.Join(',', changes, showCooking, showEvery, previewTab, Val(KeySet), Val(KeyTabs, TabsBeside), Val(KeyLabels, LabelsNewRow), Val(KeyCells, CellsColours),
                    Val(KeySearch, 1), Val(KeySort), Val(KeyReady), Game1.uiViewport.Width, this.wantSize, this.pageIndex);

            public void Update()
            {
                if (this.failed || !Context.IsWorldReady || !instance.IsPatched(LayoutPatch) || this.wantSize.X < 80 || this.wantSize.Y < 80)
                    return;
                if (this.Signature() == this.drawn && this.small is { IsDisposed: false, IsContentLost: false } && !Reveal)
                    return;
                try
                {
                    this.Render();
                    this.drawn = this.Signature();
                }
                catch (Exception ex)
                {
                    this.failed = true;
                    Monitor.Log($"The crafting menu preview couldn't be drawn:\n{ex}", LogLevel.Warn);
                }
            }

            /// <summary>Make a real crafting page with our layout. It's never put on screen.</summary>
            private void MakePage()
            {
                previewState = this.state = new PageState { Preview = true, EveryRecipe = showEvery, Tab = previewTab };
                try
                {
                    this.page = new CraftingPage(Left, Top, PageWidth, PageHeight, showCooking, false, new List<StardewValley.Inventories.IInventory>());
                }
                finally
                {
                    previewState = null;
                }
                previewTab = this.state.Tab;
            }

            private void Render()
            {
                this.MakePage();
                if (Reveal)
                {
                    Reveal = false;
                    Cell? Find() => this.state!.Plan.Cells.FirstOrDefault(c => c.Entry?.Key == picked);
                    if (Find() == null && previewTab != AllTab)
                    {
                        previewTab = AllTab;
                        this.MakePage();
                    }
                    if (Find() is { } cell)
                        this.pageIndex = cell.Page;
                }
                var page = this.page!;
                this.pageIndex = Math.Clamp(this.pageIndex, 0, page.pagesOfCraftingRecipes.Count - 1);
                page.currentCraftingPage = this.pageIndex;

                var device = Game1.graphics.GraphicsDevice;
                var before = device.GetRenderTargets();
                var gameBatch = Game1.spriteBatch;
                using var batch = new SpriteBatch(device);
                try
                {
                    if (this.full is null or { IsDisposed: true })
                        this.full = new RenderTarget2D(device, FullWidth, FullHeight, true, SurfaceFormat.Color, DepthFormat.None);
                    device.SetRenderTarget(this.full);
                    device.Clear(Color.Transparent);
                    Game1.spriteBatch = batch; // the window's frame is drawn with the game's own batch
                    batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
                    Game1.drawDialogueBox(Left, Top, PageWidth, PageHeight, speaker: false, drawOnlyBox: true);
                    page.draw(batch);
                    batch.End();

                    // a smooth smaller copy, the size it's shown at
                    float scale = Math.Min(1f, Math.Min(this.wantSize.X / (float)FullWidth, this.wantSize.Y / (float)FullHeight));
                    var size = new Point((int)(FullWidth * scale), (int)(FullHeight * scale));
                    if (this.small is null or { IsDisposed: true } || this.small.Width != size.X || this.small.Height != size.Y)
                    {
                        this.small?.Dispose();
                        this.small = new RenderTarget2D(device, size.X, size.Y, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
                    }
                    device.SetRenderTarget(this.small);
                    device.Clear(Color.Transparent);
                    batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);
                    batch.Draw(this.full, new Rectangle(0, 0, size.X, size.Y), Color.White);
                    batch.End();
                }
                finally
                {
                    Game1.spriteBatch = gameBatch;
                    if (before.Length == 0)
                        device.SetRenderTarget(null);
                    else
                        device.SetRenderTargets(before);
                }
            }

            /************ where things are ************/

            private float Scale => this.picture.Width / (float)FullWidth;

            private Point ToPage(int x, int y) => new((int)((x - this.picture.X) / this.Scale), (int)((y - this.picture.Y) / this.Scale));

            private Rectangle ToScreen(Rectangle r)
                => new(this.picture.X + (int)(r.X * this.Scale), this.picture.Y + (int)(r.Y * this.Scale), (int)(r.Width * this.Scale), (int)(r.Height * this.Scale));

            private Rectangle OnScreen(Cell cell) => this.ToScreen(Grown(CellBounds(this.page!, cell)));

            /// <summary>A cell with half of the gap around it, so there's no dead space between recipes.</summary>
            private static Rectangle Grown(Rectangle r) => new(r.X - 4, r.Y - 4, r.Width + 8, r.Height + 8);

            private Cell? CellAt(int x, int y)
            {
                if (this.page == null || this.state == null || !this.picture.Contains(x, y))
                    return null;
                var p = this.ToPage(x, y);
                return this.state.Plan.Cells.FirstOrDefault(c => c.Page == this.page.currentCraftingPage && Grown(CellBounds(this.page, c)).Contains(p));
            }

            private string? TabAt(int x, int y)
            {
                if (this.state == null || !this.picture.Contains(x, y))
                    return null;
                var p = this.ToPage(x, y);
                foreach (var (group, _, button) in this.state.Tabs)
                    if (button.bounds.Contains(p))
                        return group.Id;
                return null;
            }

            private static bool IsGroup(string tab) => tab != UnknownGroup && GroupsOf(showCooking).Any(g => g.Id == tab);

            /// <summary>The tab a dragged recipe can be dropped on.</summary>
            private string? DropTab(int x, int y)
                => this.TabAt(x, y) is { } tab && (tab is PinnedGroup or HiddenTab || IsGroup(tab)) ? tab : null;

            /// <summary>The recipe a dragged one can be dropped beside.</summary>
            private Cell? DropCell(int x, int y)
                => this.CellAt(x, y) is { Entry: { } entry } cell && entry.Key != this.dragRecipe && cell.Group is not (UnknownGroup or HiddenTab) ? cell : null;

            private int ArrowAt(int x, int y)
            {
                if (this.page?.upButton == null || !this.picture.Contains(x, y))
                    return 0;
                var p = this.ToPage(x, y);
                return this.page.upButton.bounds.Contains(p) ? -1 : this.page.downButton.bounds.Contains(p) ? 1 : 0;
            }

            /************ drawing ************/

            public void Draw(SpriteBatch b, Rectangle area, Point mouse)
            {
                bool book = ToolsMenu.BookTheme && !this.big;
                if (!book)
                    Ui.Panel(b, area);
                int pad = book ? 4 : 18;
                int below = book ? 150 : 108; // the narrow book page has the button under the text
                this.wantSize = new Point(area.Width - pad * 2, area.Height - pad * 2 - below);
                string problem = !Context.IsWorldReady ? "Load a save to see the preview." : this.failed || !instance.IsPatched(LayoutPatch) ? "No preview available" : "";
                if (problem.Length > 0 || this.small == null || this.page == null || this.state == null)
                {
                    Ui.TextMid(b, problem, new Rectangle(area.X, area.Y + pad, area.Width, 60), 24, Ui.Disabled);
                    this.picture = Rectangle.Empty;
                    this.buttons.Clear();
                    if (problem.Length == 0 && !this.big && this.wantSize.Y < 100) // no room for a picture on a very small screen
                        this.Button(b, mouse, area.Center.X + Ui.ButtonWidth("Full size") / 2, area.Center.Y - 24, "Full size", CraftMenuEditor.Open);
                    return;
                }

                int free = Math.Max(0, this.wantSize.Y - this.small.Height);
                this.picture = new Rectangle(area.Center.X - this.small.Width / 2, area.Y + pad + Math.Min(40, free / 3), this.small.Width, this.small.Height);
                b.Draw(this.small, this.picture, Color.White);

                foreach (var cell in this.state.Plan.Cells)
                {
                    if (cell.Page == this.page.currentCraftingPage && cell.Entry != null && cell.Entry.Key == picked)
                        Frame(b, this.OnScreen(cell));
                }
                if (this.moved)
                    this.DrawDrag(b, mouse);

                // under the picture: what it is, what you can do, and the buttons
                int ty = this.picture.Bottom + 10, tx = area.X + pad + 8, right = area.Right - pad - 8;
                bool on = On(showCooking ? KeyCook : KeyCraft);
                string note = on ? book ? "Your menu now" : "This is how your menu looks." : "Switched off. This is how it would look.";
                this.buttons.Clear();
                if (this.big)
                {
                    right = this.Button(b, mouse, right, ty + 42, "Done", CraftMenuEditor.Close);
                    if (picked != null)
                    {
                        right = this.Button(b, mouse, right, ty + 42, Layout.Hidden.Contains(picked) ? "Show again" : "Hide", () => SetHidden(picked, !Layout.Hidden.Contains(picked)));
                        right = this.Button(b, mouse, right, ty + 42, Layout.Pinned.Contains(picked) ? "Unpin" : "Pin", () => TogglePin(picked));
                    }
                }
                else
                {
                    int edge = this.Button(b, mouse, right, ty + (book ? 94 : 42), "Full size", CraftMenuEditor.Open);
                    if (!book)
                        right = edge;
                }
                int width = area.Right - pad - 8 - tx;
                Ui.Text(b, Ui.Fit(note, width), tx, ty, on ? new Color(40, 110, 30) : new Color(170, 60, 30));
                Ui.Text(b, Ui.Fit($"{Tr.T("Page")} {this.pageIndex + 1}/{this.page.pagesOfCraftingRecipes.Count}", right - tx), tx, ty + 30, Ui.Disabled);
                Ui.Text(b, Ui.Fit(this.big ? "Drag recipes and tabs to move them." : book ? "Drag to move." : "Drag to move things.", right - tx), tx, ty + 60, Ui.Disabled);
            }

            /// <summary>Draw one button ending at <paramref name="right"/>. Returns where the next one ends.</summary>
            private int Button(SpriteBatch b, Point mouse, int right, int y, string text, Action run)
            {
                int width = Ui.ButtonWidth(text);
                var r = new Rectangle(right - width, y, width, 48);
                Ui.Button(b, r, text, r.Contains(mouse));
                this.buttons.Add((r, run));
                return r.X - 10;
            }

            private void DrawDrag(SpriteBatch b, Point mouse)
            {
                if (this.dragRecipe != null)
                {
                    if (this.DropCell(mouse.X, mouse.Y) is { } cell)
                    {
                        // the gap it will drop into
                        var r = this.OnScreen(cell);
                        Ui.Fill(b, new Rectangle((mouse.X > r.Center.X ? r.Right : r.X) - 3, r.Y, 6, r.Height), Mark);
                    }
                    else if (this.DropTab(mouse.X, mouse.Y) is { } tab)
                        this.FrameTab(b, tab);
                    var data = new CraftingRecipe(this.dragRecipe[2..], showCooking).GetItemData(useFirst: true);
                    var source = data.GetSourceRect();
                    float s = 4f * this.Scale;
                    b.Draw(data.GetTexture(), new Vector2(mouse.X - source.Width * s / 2, mouse.Y - source.Height * s / 2), source, Color.White * 0.9f, 0f, Vector2.Zero, s, SpriteEffects.None, 1f);
                }
                else if (this.dragTab != null)
                {
                    if (this.TabAt(mouse.X, mouse.Y) is { } tab && IsGroup(tab))
                        this.FrameTab(b, tab);
                    Ui.IconAt(b, FindGroup(this.dragTab, showCooking).Icon, mouse.X - 24, mouse.Y - 24, 48, Color.White * 0.9f);
                }
            }

            private void FrameTab(SpriteBatch b, string tab) => Frame(b, this.ToScreen(this.state!.Tabs.First(t => t.Group.Id == tab).Button.bounds));

            private static void Frame(SpriteBatch b, Rectangle r)
            {
                const int w = 3;
                Ui.Fill(b, new Rectangle(r.X, r.Y, r.Width, w), Mark);
                Ui.Fill(b, new Rectangle(r.X, r.Bottom - w, r.Width, w), Mark);
                Ui.Fill(b, new Rectangle(r.X, r.Y, w, r.Height), Mark);
                Ui.Fill(b, new Rectangle(r.Right - w, r.Y, w, r.Height), Mark);
            }

            /************ mouse ************/

            public string? Click(int x, int y, Rectangle area)
            {
                this.dragRecipe = this.dragTab = null;
                this.moved = false;
                this.pressed = new Point(x, y);
                foreach (var (bounds, run) in this.buttons)
                {
                    if (!bounds.Contains(x, y))
                        continue;
                    Game1.playSound("smallSelect");
                    run();
                    Changed(true);
                    return null;
                }
                int step = this.ArrowAt(x, y);
                if (step != 0)
                {
                    this.Turn(step);
                    return null;
                }
                if (this.TabAt(x, y) is { } tab)
                {
                    if (tab == SearchTab)
                        return null; // only searches in the real menu
                    if (IsGroup(tab))
                        this.dragTab = tab; // opens when the button comes up, unless it was dragged
                    else
                        this.OpenTab(tab);
                    return null;
                }
                if (this.CellAt(x, y)?.Entry is { } entry && entry.Group != UnknownGroup)
                {
                    picked = this.dragRecipe = entry.Key;
                    Game1.playSound("smallSelect");
                }
                return null;
            }

            private void OpenTab(string tab)
            {
                previewTab = tab;
                this.pageIndex = 0;
                Game1.playSound("smallSelect");
            }

            public void Held(int x, int y)
            {
                if (this.moved || (this.dragRecipe == null && this.dragTab == null) || Math.Abs(x - this.pressed.X) + Math.Abs(y - this.pressed.Y) <= 12)
                    return;
                this.moved = true;
                Game1.playSound("pickUpItem");
            }

            public void Released(int x, int y)
            {
                if (!this.moved && this.dragTab != null)
                    this.OpenTab(this.dragTab);
                bool changed = this.moved && (this.dragTab != null ? this.DropOnTab(x, y) : this.dragRecipe != null && this.DropRecipe(this.dragRecipe, x, y));
                this.dragRecipe = this.dragTab = null;
                this.moved = false;
                if (!changed)
                    return;
                Game1.playSound("stoneStep");
                Changed(true);
            }

            private bool DropOnTab(int x, int y)
            {
                if (this.TabAt(x, y) is not { } target || target == this.dragTab || !IsGroup(target))
                    return false;
                MoveGroup(this.dragTab!, target, showCooking);
                return true;
            }

            private bool DropRecipe(string recipe, int x, int y)
            {
                if (this.DropTab(x, y) is { } tab)
                {
                    SetHidden(recipe, tab == HiddenTab);
                    if (tab == PinnedGroup && !Layout.Pinned.Contains(recipe))
                        TogglePin(recipe);
                    else if (IsGroup(tab))
                        MoveToGroup(recipe, tab, showCooking);
                    return true;
                }
                if (this.DropCell(x, y) is not { Entry: { } target } cell)
                    return false;
                SetHidden(recipe, false);
                MoveNextTo(recipe, target.Key, cell.Group, x > this.OnScreen(cell).Center.X, showCooking);
                return true;
            }

            public bool Scroll(int direction)
            {
                this.Turn(direction > 0 ? -1 : 1);
                return true;
            }

            private void Turn(int step)
            {
                int to = Math.Clamp(this.pageIndex + step, 0, Math.Max(0, (this.page?.pagesOfCraftingRecipes.Count ?? 1) - 1));
                if (to == this.pageIndex)
                    return;
                this.pageIndex = to;
                Game1.playSound("shwip");
            }

            public string? HoverText(int x, int y)
            {
                if (this.moved || this.page == null || this.state == null || !this.picture.Contains(x, y))
                    return null;
                if (this.CellAt(x, y)?.Entry is { } entry)
                    return entry.Group == UnknownGroup ? "???" : entry.Recipe.DisplayName + "\n" + Tr.T(FindGroup(entry.Group, showCooking).Name);
                var p = this.ToPage(x, y);
                return CraftMenuModule.HoverText(this.page, this.state, p.X, p.Y);
            }

            public void Dispose()
            {
                this.full?.Dispose();
                this.small?.Dispose();
                this.full = this.small = null;
                this.page = null;
            }
        }

        /// <summary>The preview over the whole screen, as big as the real menu, for arranging things comfortably. Closing it goes back to G-Core.</summary>
        internal sealed class CraftMenuEditor : IClickableMenu
        {
            private readonly CraftMenuPreview preview = new(big: true);

            public static void Open()
            {
                Game1.activeClickableMenu?.exitThisMenuNoSound();
                Game1.activeClickableMenu = new CraftMenuEditor();
            }

            public static void Close()
            {
                if (Game1.activeClickableMenu is not CraftMenuEditor editor)
                    return;
                editor.exitThisMenuNoSound();
                Mod.SaveConfig();
                Mod.OpenMenuAt("craftmenu");
            }

            public CraftMenuEditor()
            {
                this.Place();
            }

            private void Place()
            {
                var screen = Game1.uiViewport;
                this.width = Math.Min(980, screen.Width - 16);
                this.height = Math.Min(766, screen.Height - 16);
                this.xPositionOnScreen = (screen.Width - this.width) / 2;
                this.yPositionOnScreen = (screen.Height - this.height) / 2;
            }

            private Rectangle Area => new(this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height);

            public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) => this.Place();

            public override void update(GameTime time) => this.preview.Update();

            public override void receiveLeftClick(int x, int y, bool playSound = true) => this.preview.Click(x, y, this.Area);

            public override void leftClickHeld(int x, int y) => this.preview.Held(x, y);

            public override void releaseLeftClick(int x, int y) => this.preview.Released(x, y);

            public override void receiveScrollWheelAction(int direction) => this.preview.Scroll(direction);

            public override void receiveKeyPress(Microsoft.Xna.Framework.Input.Keys key)
            {
                if (key == Microsoft.Xna.Framework.Input.Keys.Escape || Game1.options.doesInputListContain(Game1.options.menuButton, key))
                    Close();
            }

            public override void receiveGamePadButton(Microsoft.Xna.Framework.Input.Buttons button)
            {
                if (button == Microsoft.Xna.Framework.Input.Buttons.B)
                    Close();
                else if (button is Microsoft.Xna.Framework.Input.Buttons.LeftShoulder or Microsoft.Xna.Framework.Input.Buttons.RightShoulder)
                    this.preview.Scroll(button == Microsoft.Xna.Framework.Input.Buttons.LeftShoulder ? 1 : -1);
            }

            protected override void cleanupBeforeExit()
            {
                this.preview.Dispose();
                base.cleanupBeforeExit();
            }

            public override void draw(SpriteBatch b)
            {
                var screen = Game1.uiViewport;
                Ui.Fill(b, new Rectangle(0, 0, screen.Width, screen.Height), Color.Black * 0.55f);
                var mouse = new Point(Game1.getMouseX(true), Game1.getMouseY(true));
                this.preview.Draw(b, this.Area, mouse);
                string? text = this.preview.HoverText(mouse.X, mouse.Y);
                if (text != null)
                    drawHoverText(b, text, Game1.smallFont);
                this.drawMouse(b);
            }
        }
    }
}
