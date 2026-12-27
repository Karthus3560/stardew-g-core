using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;
using ValleyTools.Features;

namespace ValleyTools.Framework
{
    /// <summary>Every storage chest in one list: click one to open it, wherever you are.</summary>
    internal sealed class ChestListMenu : IClickableMenu
    {
        private const int Pad = 32;
        private const int LineHeight = 72;
        private const int RenameWidth = 144;

        private readonly List<ChestPlace> all;
        private readonly List<ChestPlace> shown = new();
        private readonly TextBox search;
        private readonly ToolsMenu? back;
        private Rectangle searchRect, list, binButton;
        private int scroll;
        private int visibleLines = 1;
        private static string lastQuery = "";
        private static int lastScroll;
        private bool wantSearch;
        private bool closing;
        private bool renameHovered;
        private ChestPlace? hovered;

        public ChestListMenu(ToolsMenu? back)
        {
            this.back = back;
            this.search = new TextBox(Game1.content.Load<Texture2D>("LooseSprites\\textBox"), null, Game1.smallFont, Game1.textColor)
            {
                textLimit = 30,
                Text = lastQuery,
            };
            if (back != null)
            {
                this.exitFunction = () =>
                {
                    if (Game1.activeClickableMenu == null)
                        Game1.activeClickableMenu = back;
                };
            }
            this.all = PlayerExtrasModule.AllChests();
            this.Layout();
            int at = lastScroll;
            this.Refresh();
            this.Scroll(at);
            Game1.playSound("bigSelect");
        }

        private void Refresh()
        {
            string query = (this.search.Text ?? "").Trim();
            bool Has(string text) => text.Contains(query, StringComparison.CurrentCultureIgnoreCase);
            this.shown.Clear();
            this.shown.AddRange(this.all.Where(c => query.Length == 0 || Has(c.Name) || Has(c.PlaceName) || c.Chest.GetItemsForPlayer().Any(i => i != null && Has(i.DisplayName))));
            this.scroll = 0;
        }

        /************ layout ************/

        private void Layout()
        {
            var vp = Game1.uiViewport;
            this.width = Math.Min(960, vp.Width - 64);
            this.height = Math.Min(760, vp.Height - 64);
            this.xPositionOnScreen = (vp.Width - this.width) / 2;
            this.yPositionOnScreen = (vp.Height - this.height) / 2;
            this.initializeUpperRightCloseButton();

            var inner = new Rectangle(this.xPositionOnScreen + Pad, this.yPositionOnScreen + Pad, this.width - Pad * 2, this.height - Pad * 2);
            int searchWidth = Math.Min(420, inner.Width / 2);
            this.searchRect = new Rectangle(inner.Right - searchWidth - 24, inner.Y + 6, searchWidth, 48);
            this.search.X = this.searchRect.X;
            this.search.Y = this.searchRect.Y;
            this.search.Width = searchWidth;
            this.list = new Rectangle(inner.X, inner.Y + 76, inner.Width, inner.Height - 76 - 40);
            this.visibleLines = Math.Max(1, this.list.Height / LineHeight);
            this.binButton = PlayerExtrasModule.Bin != null ? new Rectangle(inner.Right - 260, inner.Bottom - 36, 252, 48) : Rectangle.Empty;
        }

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
        {
            base.gameWindowSizeChanged(oldBounds, newBounds);
            this.Layout();
        }

        private void Scroll(int delta)
        {
            int max = Math.Max(0, this.shown.Count - this.visibleLines);
            lastScroll = this.scroll = Math.Clamp(this.scroll + delta, 0, max);
        }

        /************ input ************/

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            base.receiveLeftClick(x, y, playSound); // close button
            if (this.closing)
                return;
            if (this.binButton.Contains(x, y))
            {
                this.wantSearch = this.search.Selected = false;
                PlayerExtrasModule.OpenBin();
                return;
            }
            bool onSearch = this.searchRect.Contains(x, y);
            this.wantSearch = onSearch;
            this.search.Selected = onSearch;
            this.performHoverAction(x, y);
            if (this.hovered == null)
                return;
            if (this.renameHovered)
            {
                var back = this.back;
                PlayerExtrasModule.RenameChest(this.hovered, () => Game1.activeClickableMenu = new ChestListMenu(back));
                return;
            }
            this.wantSearch = false;
            PlayerExtrasModule.OpenChest(this.hovered, true);
        }

        public override void receiveScrollWheelAction(int direction) => this.Scroll(direction > 0 ? -1 : 1);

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
                return; // typed letters go to the search box
            }
            if (key == Keys.Escape || Game1.options.doesInputListContain(Game1.options.menuButton, key))
            {
                this.exitThisMenu();
                return;
            }
            switch (key)
            {
                case Keys.Up: this.Scroll(-1); break;
                case Keys.Down: this.Scroll(1); break;
                case Keys.PageUp: this.Scroll(-this.visibleLines); break;
                case Keys.PageDown: this.Scroll(this.visibleLines); break;
            }
        }

        public override void receiveGamePadButton(Buttons button)
        {
            if (this.closing)
                return;
            switch (button)
            {
                case Buttons.DPadUp: case Buttons.LeftThumbstickUp: this.Scroll(-1); break;
                case Buttons.DPadDown: case Buttons.LeftThumbstickDown: this.Scroll(1); break;
                case Buttons.LeftShoulder: this.Scroll(-this.visibleLines); break;
                case Buttons.RightShoulder: this.Scroll(this.visibleLines); break;
                case Buttons.Y:
                    this.wantSearch = true;
                    this.search.Selected = true;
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
            if (this.wantSearch && !this.closing && (!this.search.Selected || Game1.keyboardDispatcher.Subscriber != this.search))
            {
                this.search.Selected = false;
                this.search.Selected = true;
            }
            string query = this.search.Text ?? "";
            if (query != lastQuery)
            {
                lastQuery = query;
                this.Refresh();
            }
        }

        public override void performHoverAction(int x, int y)
        {
            this.upperRightCloseButton?.tryHover(x, y);
            this.hovered = null;
            this.renameHovered = false;
            if (!this.list.Contains(x, y))
                return;
            int i = this.scroll + (y - this.list.Y) / LineHeight;
            if (i >= 0 && i < this.shown.Count && (y - this.list.Y) / LineHeight < this.visibleLines)
            {
                this.hovered = this.shown[i];
                this.renameHovered = x >= this.list.Right - RenameWidth;
            }
        }

        /************ drawing ************/

        public override void draw(SpriteBatch b)
        {
            if (!Game1.options.showMenuBackground)
                b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.45f);
            else
                this.drawBackground(b);

            drawTextureBox(b, this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height, Color.White);

            var inner = new Rectangle(this.xPositionOnScreen + Pad, this.yPositionOnScreen + Pad, this.width - Pad * 2, this.height - Pad * 2);
            StardewValley.BellsAndWhistles.SpriteText.drawString(b, Tr.T("All chests"), inner.X + 8, inner.Y + 12);
            this.search.Draw(b);
            if (string.IsNullOrEmpty(this.search.Text) && !this.search.Selected)
                Ui.Text(b, "Chest, place or item...", this.searchRect.X + 16, this.searchRect.Y + 12, Ui.Disabled);

            if (this.shown.Count == 0)
                Ui.Text(b, this.all.Count == 0 ? "You have no chests yet." : "No chest matches.", this.list.X + 16, this.list.Y + 16, Ui.Disabled);

            for (int line = 0; line < this.visibleLines && this.scroll + line < this.shown.Count; line++)
            {
                var place = this.shown[this.scroll + line];
                var row = new Rectangle(this.list.X, this.list.Y + line * LineHeight, this.list.Width, LineHeight - 4);
                bool hover = place == this.hovered;
                if (hover)
                    Ui.Fill(b, row, Ui.Highlight * 0.35f);
                else if (line % 2 == 1)
                    Ui.Fill(b, row, Color.Wheat * 0.25f);

                place.Chest.drawInMenu(b, new Vector2(row.X, row.Y), 0.8f, 1f, 0.9f, StackDrawType.Hide);
                int nameWidth = (int)(row.Width * 0.4f);
                var upper = new Rectangle(row.X, row.Y + 4, row.Width, 32);
                Ui.TextMid(b, Ui.Fit(place.Name, nameWidth - 76), upper, 72);
                Ui.TextMid(b, Ui.Fit(place.PlaceName, nameWidth - 76), new Rectangle(row.X, row.Y + 34, row.Width, 30), 72, new Color(120, 85, 50));

                var items = place.Chest.GetItemsForPlayer();
                int filled = items.Count(i => i != null);
                string count = filled.ToString("N0");
                int right = row.Right - RenameWidth - 12;
                int countX = right - (int)Ui.Measure(count).X;
                Ui.TextMid(b, count, row, countX - row.X, new Color(90, 60, 30));
                int x = row.X + nameWidth;
                foreach (var item in items)
                {
                    if (item == null)
                        continue;
                    if (x + 44 > countX - 8)
                        break;
                    item.drawInMenu(b, new Vector2(x - 10, row.Y + 2), 0.6f, 1f, 0.9f, StackDrawType.Hide, Color.White, false);
                    x += 44;
                }
                Ui.Button(b, new Rectangle(row.Right - RenameWidth, row.Y + 10, RenameWidth - 8, 48), "Rename", hover && this.renameHovered);
            }

            if (this.shown.Count > this.visibleLines)
                Ui.Text(b, $"{this.scroll + 1}-{Math.Min(this.shown.Count, this.scroll + this.visibleLines)} / {this.shown.Count}   ({Tr.T("scroll for more")})", inner.X + 8, inner.Bottom - 28, Ui.Disabled);

            if (this.binButton != Rectangle.Empty)
                Ui.Button(b, this.binButton, "Shipping bin", this.binButton.Contains(Game1.getMouseX(ui_scale: true), Game1.getMouseY(ui_scale: true)));

            this.upperRightCloseButton?.draw(b);
            this.drawMouse(b);
        }
    }
}
