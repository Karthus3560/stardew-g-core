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
    /// <summary>Search every chest in the world (fridges and the shared Junimo chest once) and list where an item is and how many.</summary>
    internal sealed class ChestFinderMenu : IClickableMenu
    {
        private sealed record Hit(Item Sample, string Name, int Count, string Place);

        private const int Pad = 32;
        private const int LineHeight = 56;

        private readonly List<Hit> all = new();
        private readonly List<Hit> shown = new();
        private readonly TextBox search;
        private Rectangle searchRect, list;
        private int scroll;
        private int visibleLines = 1;
        private string lastQuery = "";
        private bool wantSearch = true;
        private bool closing;
        private Hit? hovered;

        public ChestFinderMenu(IClickableMenu? previous)
        {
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
            this.Collect();
            this.Layout();
            this.Refresh();
            Game1.playSound("bigSelect");
        }

        /************ data ************/

        private void Collect()
        {
            var seen = new HashSet<object>();
            Utility.ForEachLocation(location =>
            {
                foreach (var (tile, chest, fridge) in PlayerExtrasModule.ChestsIn(location))
                {
                    var items = chest.GetItemsForPlayer();
                    if (!seen.Add(items))
                        continue; // the Junimo chests share one inventory
                    string place = chest.SpecialChestType == Chest.SpecialChestTypes.JunimoChest
                        ? Tr.T("Junimo chests")
                        : $"{PlaceName(location)}{(fridge ? " (" + Tr.T("fridge") + ")" : "")} [{(int)tile.X}, {(int)tile.Y}]";
                    // one line per item kind per chest
                    foreach (var group in items.Where(i => i != null).GroupBy(i => i.QualifiedItemId + "|" + i.DisplayName))
                    {
                        var first = group.First();
                        this.all.Add(new Hit(first, first.DisplayName, group.Sum(i => i.Stack), place));
                    }
                }
                return true;
            });
            this.all.Sort((a, b) =>
            {
                int c = string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
                return c != 0 ? c : string.Compare(a.Place, b.Place, StringComparison.CurrentCultureIgnoreCase);
            });
        }

        private static string PlaceName(GameLocation location)
        {
            string name = location.DisplayName;
            return string.IsNullOrWhiteSpace(name) ? location.NameOrUniqueName : name;
        }

        private void Refresh()
        {
            string query = (this.search.Text ?? "").Trim();
            this.shown.Clear();
            foreach (var hit in this.all)
            {
                if (query.Length == 0 || hit.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) || hit.Place.Contains(query, StringComparison.CurrentCultureIgnoreCase))
                    this.shown.Add(hit);
            }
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
        }

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
        {
            base.gameWindowSizeChanged(oldBounds, newBounds);
            this.Layout();
        }

        private void Scroll(int delta)
        {
            int max = Math.Max(0, this.shown.Count - this.visibleLines);
            this.scroll = Math.Clamp(this.scroll + delta, 0, max);
        }

        /************ input ************/

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            base.receiveLeftClick(x, y, playSound); // close button
            if (this.closing)
                return;
            bool onSearch = this.searchRect.Contains(x, y);
            this.wantSearch = onSearch;
            this.search.Selected = onSearch;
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
            if (query != this.lastQuery)
            {
                this.lastQuery = query;
                this.Refresh();
            }
        }

        public override void performHoverAction(int x, int y)
        {
            this.upperRightCloseButton?.tryHover(x, y);
            this.hovered = null;
            if (!this.list.Contains(x, y))
                return;
            int i = this.scroll + (y - this.list.Y) / LineHeight;
            if (i >= 0 && i < this.shown.Count && (y - this.list.Y) / LineHeight < this.visibleLines)
                this.hovered = this.shown[i];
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
            StardewValley.BellsAndWhistles.SpriteText.drawString(b, Tr.T("Find in chests"), inner.X + 8, inner.Y + 12);
            this.search.Draw(b);
            if (string.IsNullOrEmpty(this.search.Text) && !this.search.Selected)
                Ui.Text(b, "Type an item name...", this.searchRect.X + 16, this.searchRect.Y + 12, Ui.Disabled);

            if (this.shown.Count == 0)
            {
                string empty = this.all.Count == 0 ? "Your chests are empty." : "Not in any chest.";
                Ui.Text(b, empty, this.list.X + 16, this.list.Y + 16, Ui.Disabled);
            }

            for (int line = 0; line < this.visibleLines; line++)
            {
                int i = this.scroll + line;
                if (i >= this.shown.Count)
                    break;
                var hit = this.shown[i];
                var row = new Rectangle(this.list.X, this.list.Y + line * LineHeight, this.list.Width, LineHeight - 4);
                if (hit == this.hovered)
                    Ui.Fill(b, row, Ui.Highlight * 0.35f);
                else if (line % 2 == 1)
                    Ui.Fill(b, row, Color.Wheat * 0.25f);
                hit.Sample.drawInMenu(b, new Vector2(row.X + 4, row.Y - 6), 0.75f, 1f, 0.9f, StackDrawType.Hide);
                int nameWidth = (int)(row.Width * 0.45f);
                Ui.TextMid(b, Ui.Fit(hit.Name, nameWidth - 70), row, 64);
                string count = "x" + hit.Count.ToString("N0");
                Ui.TextMid(b, count, row, nameWidth);
                Ui.TextMid(b, Ui.Fit(hit.Place, row.Width - nameWidth - 110), row, nameWidth + 90, new Color(90, 60, 30));
            }

            if (this.shown.Count > this.visibleLines)
                Ui.Text(b, $"{this.scroll + 1}-{Math.Min(this.shown.Count, this.scroll + this.visibleLines)} / {this.shown.Count}   ({Tr.T("scroll for more")})", inner.X + 8, inner.Bottom - 28, Ui.Disabled);

            this.upperRightCloseButton?.draw(b);
            if (this.hovered != null)
                drawHoverText(b, $"{this.hovered.Name} x{this.hovered.Count:N0}\n{this.hovered.Place}", Game1.smallFont);
            this.drawMouse(b);
        }
    }
}
