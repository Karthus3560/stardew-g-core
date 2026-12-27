using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace ValleyTools.Framework
{
    /// <summary>One thing in a lookup list: an item or a villager, with a name; clicking it opens its own page.</summary>
    internal sealed record LookupChip(string Name, Item? Item = null, NPC? Npc = null, Func<LookupPage?>? Open = null, bool Owned = false, bool Faded = false, bool Wide = false);

    /// <summary>One line of a lookup page: plain text, or a row of chips.</summary>
    internal sealed class LookupField
    {
        public LookupField(string label, string text, string? icon = null)
        {
            this.Label = label;
            this.Text = text;
            this.Icon = icon;
        }

        public LookupField(string label, IEnumerable<LookupChip> chips, string? icon = null, int more = 0)
        {
            this.Label = label;
            this.Chips = chips.ToList();
            this.Icon = icon;
            this.More = more;
        }

        public string Label { get; }
        public string? Text { get; }
        public List<LookupChip>? Chips { get; }
        public string? Icon { get; }
        /// <summary>How many chips were left out ("+N more").</summary>
        public int More { get; }
    }

    /// <summary>Everything the Lookup window shows about one thing.</summary>
    internal sealed class LookupPage
    {
        public string Title { get; set; } = "";
        public string Subtitle { get; set; } = "";
        public Item? Item { get; set; }
        public NPC? Portrait { get; set; }
        /// <summary>Custom picture for the header (animals, monsters); drawn into the given box.</summary>
        public Action<SpriteBatch, Rectangle>? Picture { get; set; }
        public string? Icon { get; set; }
        public List<LookupField> Fields { get; } = new();

        public void Add(string label, string? text, string? icon = null)
        {
            if (!string.IsNullOrWhiteSpace(text))
                this.Fields.Add(new LookupField(label, text!, icon));
        }

        public void Add(string label, IEnumerable<LookupChip> chips, string? icon = null, int cap = 60, int more = 0)
        {
            var list = chips.ToList();
            if (list.Count == 0)
                return;
            more += Math.Max(0, list.Count - cap);
            this.Fields.Add(new LookupField(label, list.Take(cap), icon, more));
        }
    }

    /// <summary>The Lookup window: a picture and title, then labelled lines; chips open their own page, Back returns.</summary>
    internal sealed class LookupMenu : IClickableMenu
    {
        private const int Pad = 36;
        private const int HeaderHeight = 128;
        private const int LabelWidth = 230;
        private const int TextLine = 38;
        private const int ChipLine = 48;
        private const int ChipIcon = 36;

        private sealed class Row
        {
            public int Height;
            public string? Label;
            public string? Icon;
            public string? Text;
            public List<(LookupChip Chip, int X, int Width)>? Chips;
            public string? More;
        }

        private readonly Stack<LookupPage> back = new();
        private LookupPage page;
        private readonly List<Row> rows = new();
        private Rectangle body, backButton;
        private int scroll;
        private int visibleRows;
        private LookupChip? hovered;
        private bool backHovered;

        public LookupMenu(LookupPage page, IClickableMenu? previous)
        {
            this.page = page;
            if (previous != null)
            {
                this.exitFunction = () =>
                {
                    if (Game1.activeClickableMenu == null)
                        Game1.activeClickableMenu = previous;
                };
            }
            this.Layout();
            Game1.playSound("bigSelect");
        }

        /************ layout ************/

        private void Layout()
        {
            var vp = Game1.uiViewport;
            this.width = Math.Min(1040, vp.Width - 64);
            this.height = Math.Min(820, vp.Height - 48);
            this.xPositionOnScreen = (vp.Width - this.width) / 2;
            this.yPositionOnScreen = (vp.Height - this.height) / 2;
            this.initializeUpperRightCloseButton();
            this.body = new Rectangle(this.xPositionOnScreen + Pad, this.yPositionOnScreen + Pad + HeaderHeight + 12, this.width - Pad * 2, this.height - Pad * 2 - HeaderHeight - 12 - 56);
            int bw = Ui.ButtonWidth("Back");
            this.backButton = new Rectangle(this.xPositionOnScreen + Pad, this.yPositionOnScreen + this.height - Pad - 44, bw, 44);
            this.BuildRows();
        }

        private void BuildRows()
        {
            this.rows.Clear();
            this.scroll = 0;
            var font = Game1.smallFont;
            int valueWidth = this.body.Width - LabelWidth - 16;
            foreach (var field in this.page.Fields)
            {
                bool first = true;
                if (field.Text != null)
                {
                    string text = Game1.parseText(Tr.T(field.Text), font, valueWidth);
                    foreach (string line in text.Split('\n'))
                    {
                        this.rows.Add(new Row { Height = TextLine, Label = first ? Tr.T(field.Label) : null, Icon = first ? field.Icon : null, Text = line });
                        first = false;
                    }
                }
                else if (field.Chips != null)
                {
                    var row = new Row { Height = ChipLine, Label = Tr.T(field.Label), Icon = field.Icon, Chips = new() };
                    int x = 0;
                    foreach (var chip in field.Chips)
                    {
                        int w = ChipIcon + 10 + (int)Math.Min(font.MeasureString(chip.Name).X, chip.Wide ? valueWidth - ChipIcon - 40 : 260) + 24;
                        if (x > 0 && x + w > valueWidth)
                        {
                            this.rows.Add(row);
                            row = new Row { Height = ChipLine, Chips = new() };
                            x = 0;
                        }
                        row.Chips.Add((chip, x, w));
                        x += w + 8;
                    }
                    if (field.More > 0)
                        row.More = $"+{field.More}";
                    this.rows.Add(row);
                }
                if (this.rows.Count > 0)
                    this.rows[^1].Height += 6; // a little air between fields
            }
            this.visibleRows = this.CountVisible(0);
        }

        /// <summary>How many rows fit from <paramref name="start"/>.</summary>
        private int CountVisible(int start)
        {
            int h = 0, n = 0;
            for (int i = start; i < this.rows.Count; i++)
            {
                if (h + this.rows[i].Height > this.body.Height)
                    break;
                h += this.rows[i].Height;
                n++;
            }
            return Math.Max(1, n);
        }

        private int MaxScroll()
        {
            // the last start row that still fills the page down to the end
            int h = 0;
            for (int i = this.rows.Count - 1; i >= 0; i--)
            {
                h += this.rows[i].Height;
                if (h > this.body.Height)
                    return i + 1;
            }
            return 0;
        }

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
        {
            base.gameWindowSizeChanged(oldBounds, newBounds);
            this.Layout();
        }

        private void Scroll(int delta)
        {
            int next = Math.Clamp(this.scroll + delta, 0, this.MaxScroll());
            if (next != this.scroll)
            {
                this.scroll = next;
                Game1.playSound("shiny4");
            }
        }

        private void Show(LookupPage next)
        {
            this.back.Push(this.page);
            this.page = next;
            this.BuildRows();
            Game1.playSound("smallSelect");
        }

        private bool GoBack()
        {
            if (this.back.Count == 0)
                return false;
            this.page = this.back.Pop();
            this.BuildRows();
            Game1.playSound("smallSelect");
            return true;
        }

        /************ input ************/

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            base.receiveLeftClick(x, y, playSound); // close button
            if (this.back.Count > 0 && this.backButton.Contains(x, y))
            {
                this.GoBack();
                return;
            }
            var chip = this.ChipAt(x, y);
            var next = chip?.Open?.Invoke();
            if (next != null)
                this.Show(next);
        }

        public override void receiveRightClick(int x, int y, bool playSound = true)
        {
            if (!this.GoBack())
                this.exitThisMenu();
        }

        public override void receiveScrollWheelAction(int direction) => this.Scroll(direction > 0 ? -1 : 1);

        public override void receiveKeyPress(Keys key)
        {
            if (key == Keys.Escape || Game1.options.doesInputListContain(Game1.options.menuButton, key))
            {
                this.exitThisMenu();
                return;
            }
            switch (key)
            {
                case Keys.Up: this.Scroll(-1); break;
                case Keys.Down: this.Scroll(1); break;
                case Keys.PageUp: this.Scroll(-this.visibleRows); break;
                case Keys.PageDown: this.Scroll(this.visibleRows); break;
                case Keys.Back: this.GoBack(); break;
            }
        }

        public override void receiveGamePadButton(Buttons button)
        {
            switch (button)
            {
                case Buttons.DPadUp: case Buttons.LeftThumbstickUp: this.Scroll(-1); break;
                case Buttons.DPadDown: case Buttons.LeftThumbstickDown: this.Scroll(1); break;
                case Buttons.LeftShoulder: this.Scroll(-this.visibleRows); break;
                case Buttons.RightShoulder: this.Scroll(this.visibleRows); break;
                case Buttons.B:
                    if (!this.GoBack())
                        this.exitThisMenu();
                    break;
            }
        }

        public override void performHoverAction(int x, int y)
        {
            this.upperRightCloseButton?.tryHover(x, y);
            this.hovered = this.ChipAt(x, y);
            this.backHovered = this.back.Count > 0 && this.backButton.Contains(x, y);
        }

        private LookupChip? ChipAt(int x, int y)
        {
            if (!this.body.Contains(x, y))
                return null;
            int ry = this.body.Y;
            int vx = this.body.X + LabelWidth + 16;
            for (int i = this.scroll; i < this.rows.Count; i++)
            {
                var row = this.rows[i];
                if (ry + row.Height > this.body.Bottom)
                    break;
                if (y >= ry && y < ry + row.Height && row.Chips != null)
                {
                    foreach (var (chip, cx, w) in row.Chips)
                    {
                        if (x >= vx + cx && x < vx + cx + w)
                            return chip;
                    }
                }
                ry += row.Height;
            }
            return null;
        }

        /************ drawing ************/

        private static readonly Color LabelColor = new(120, 70, 30);
        private static readonly Color SubColor = new(110, 85, 60);

        public override void draw(SpriteBatch b)
        {
            if (!Game1.options.showMenuBackground)
                b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.45f);
            else
                this.drawBackground(b);
            drawTextureBox(b, this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height, Color.White);

            this.DrawHeader(b);
            this.DrawBody(b);

            if (this.back.Count > 0)
                Ui.Button(b, this.backButton, "Back", this.backHovered);
            if (this.MaxScroll() > 0)
            {
                string where = $"{this.scroll + 1}-{Math.Min(this.rows.Count, this.scroll + this.CountVisible(this.scroll))} / {this.rows.Count}";
                string hint = where + "   (" + Tr.T("scroll for more") + ")";
                var size = Ui.Measure(hint);
                Utility.drawTextWithShadow(b, hint, Game1.smallFont, new Vector2(this.xPositionOnScreen + this.width - Pad - size.X, this.backButton.Y + 8), Ui.Disabled);
            }

            this.upperRightCloseButton?.draw(b);
            if (this.hovered != null)
            {
                string tip = this.hovered.Name;
                if (this.hovered.Open != null)
                    tip += "\n" + Tr.T("Click to look it up.");
                drawHoverText(b, tip, Game1.smallFont);
            }
            this.drawMouse(b);
        }

        private void DrawHeader(SpriteBatch b)
        {
            var pic = new Rectangle(this.xPositionOnScreen + Pad, this.yPositionOnScreen + Pad, HeaderHeight - 16, HeaderHeight - 16);
            Ui.Fill(b, pic, Color.Wheat * 0.45f);
            if (this.page.Portrait?.Portrait != null)
                b.Draw(this.page.Portrait.Portrait, pic, new Rectangle(0, 0, 64, 64), Color.White);
            else if (this.page.Item != null)
                this.page.Item.drawInMenu(b, new Vector2(pic.Center.X - 32, pic.Center.Y - 32), 1.5f, 1f, 0.9f, StackDrawType.Hide);
            else if (this.page.Picture != null)
                this.page.Picture(b, pic);
            else if (this.page.Icon != null)
                Ui.IconAt(b, this.page.Icon, pic.X + 8, pic.Y + 8, pic.Width - 16);

            int tx = pic.Right + 24;
            int maxW = this.xPositionOnScreen + this.width - Pad - 60 - tx;
            string title = Ui.Fit(this.page.Title, maxW, Game1.dialogueFont);
            Utility.drawTextWithShadow(b, title, Game1.dialogueFont, new Vector2(tx, pic.Y + 10), Game1.textColor);
            if (this.page.Subtitle.Length > 0)
                Utility.drawTextWithShadow(b, Ui.Fit(this.page.Subtitle, maxW), Game1.smallFont, new Vector2(tx, pic.Y + 66), SubColor);
            int ly = this.yPositionOnScreen + Pad + HeaderHeight - 4;
            for (int x = this.xPositionOnScreen + Pad; x < this.xPositionOnScreen + this.width - Pad; x += 16)
                Ui.Fill(b, new Rectangle(x, ly, 8, 3), LabelColor * 0.4f);
        }

        private void DrawBody(SpriteBatch b)
        {
            if (this.rows.Count == 0)
            {
                Ui.Text(b, "Nothing more to know.", this.body.X + 8, this.body.Y + 8, Ui.Disabled);
                return;
            }
            int y = this.body.Y;
            int vx = this.body.X + LabelWidth + 16;
            for (int i = this.scroll; i < this.rows.Count; i++)
            {
                var row = this.rows[i];
                if (y + row.Height > this.body.Bottom)
                    break;
                if (row.Label != null)
                {
                    int lx = this.body.X;
                    if (row.Icon != null && Mod.Icons.ContainsKey(row.Icon))
                    {
                        Ui.IconAt(b, row.Icon, lx, y + 3, 30);
                        lx += 38;
                    }
                    Utility.drawTextWithShadow(b, Ui.Fit(row.Label, LabelWidth - (lx - this.body.X)), Game1.smallFont, new Vector2(lx, y + 4), LabelColor);
                }
                if (row.Text != null)
                    Utility.drawTextWithShadow(b, row.Text, Game1.smallFont, new Vector2(vx, y + 4), Game1.textColor);
                if (row.Chips != null)
                {
                    foreach (var (chip, cx, w) in row.Chips)
                        this.DrawChip(b, chip, new Rectangle(vx + cx, y, w, ChipLine - 6));
                    if (row.More != null)
                    {
                        int mx = vx + (row.Chips.Count > 0 ? row.Chips[^1].X + row.Chips[^1].Width + 12 : 0);
                        Utility.drawTextWithShadow(b, row.More, Game1.smallFont, new Vector2(mx, y + 8), Ui.Disabled);
                    }
                }
                y += row.Height;
            }
        }

        private void DrawChip(SpriteBatch b, LookupChip chip, Rectangle r)
        {
            Color back = chip == this.hovered ? Ui.Highlight * 0.7f : chip.Owned ? new Color(170, 210, 120) * 0.55f : Color.Wheat * 0.4f;
            Ui.Fill(b, r, back);
            float fade = chip.Faded ? 0.45f : 1f;
            int iy = r.Y + (r.Height - ChipIcon) / 2;
            if (chip.Item != null)
                chip.Item.drawInMenu(b, new Vector2(r.X + 4 + ChipIcon / 2 - 32, iy + ChipIcon / 2 - 32), ChipIcon / 64f, fade, 0.9f, StackDrawType.Hide);
            else if (chip.Npc != null)
            {
                var tex = chip.Npc.Sprite?.Texture;
                if (tex != null)
                    b.Draw(tex, new Rectangle(r.X + 4, iy, ChipIcon, ChipIcon), new Rectangle(0, 3, 16, 16), Color.White * fade);
            }
            string name = Ui.Fit(chip.Name, r.Width - ChipIcon - 24);
            Utility.drawTextWithShadow(b, name, Game1.smallFont, new Vector2(r.X + ChipIcon + 12, r.Y + (r.Height - 32) / 2 + 2), Game1.textColor * fade);
        }

        private static ModEntry Mod => ModEntry.Instance;
    }
}
