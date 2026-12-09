using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.BellsAndWhistles;
using StardewValley.Menus;

namespace FearAndHunger
{
    /// <summary>
    /// "How it works", as pictures: each page is a grid of cards, each card a picture (a game item, one of our icons
    /// or a monster), a big number in green (good) or red (bad), and a few words.
    /// Opens from the title Settings page and from F7 > Add-ons.
    /// </summary>
    internal sealed class Guide : IClickableMenu
    {
        /// <summary>img: "icon:name", "item:(O)395", "mon:crimson", "heart" or "coin". tone: 1 good, -1 bad, 0 neutral.</summary>
        private sealed record Card(string Img, string Big, string Small, int Tone);

        private sealed record Page(string Title, string Icon, string Caption, Card[] Cards);

        private static Card G(string img, string big, string small) => new(img, big, small, 1);
        private static Card B(string img, string big, string small) => new(img, big, small, -1);
        private static Card N(string img, string big, string small) => new(img, big, small, 0);

        /// <summary>Built each time the guide opens, so the text is in the current language.</summary>
        private static Page[] Pages()
        {
            var c = ModEntry.Instance.Config;
            string diff = c.Difficulty switch { 0 => Tr.T("Gentle: drains are x0.65"), 2 => Tr.T("Harsh: drains are x1.4"), _ => Tr.T("Normal difficulty") };
            return new[]
            {
                new Page(Tr.T("Fear and Hunger"), "logo", Tr.T("Three bars sit next to your energy. Point at one to see its value."), new[]
                {
                    N("icon:hunger", Tr.T("Hunger"), Tr.T("eat real meals")),
                    N("icon:thirst", Tr.T("Thirst"), Tr.T("carry clean water")),
                    N("icon:sanity", Tr.T("Sanity"), Tr.T("rest, eat, see people")),
                    B("mon:crimson", "30%", Tr.T("below this, they hunt you")),
                }),
                new Page(Tr.T("Hunger"), "hunger", diff, new[]
                {
                    B("icon:test", "-3", Tr.T("every hour")),
                    B("icon:sleep", "-12", Tr.T("overnight")),
                    G("item:(O)194", "+30%", Tr.T("of the food's energy")),
                    G("item:(O)201", "+10", Tr.T("big meals, extra")),
                    G("coin", Tr.T("price"), Tr.T("food with no energy")),
                    B("icon:hunger", "0%", Tr.T("-2 health every 10 min")),
                }),
                new Page(Tr.T("Thirst"), "thirst", Tr.T("Pierre sells the bottle for 2g."), new[]
                {
                    G("icon:bottle_clean", "+22", Tr.T("a sip of clean water")),
                    B("icon:bottle_dirty", "-6", Tr.T("sanity, dirty water")),
                    N("icon:well", Tr.T("Clean"), Tr.T("well, sink, fountain")),
                    N("icon:wave", Tr.T("Dirty"), Tr.T("river, lake, sea")),
                    G("item:(O)395", "+25", Tr.T("drinks")),
                    G("item:(O)199", "+12", Tr.T("soups")),
                    G("item:(O)613", "+6", Tr.T("fruit")),
                    B("icon:test", "-4", Tr.T("every hour")),
                }),
                new Page(Tr.T("What takes sanity"), "sanity", Tr.T("Per hour, unless it says otherwise."), new[]
                {
                    B("icon:test", "-0.9", Tr.T("always")),
                    B("icon:sleep", "-1.2", Tr.T("after 8pm, more after 12")),
                    B("item:(O)535", "-1.8", Tr.T("mines and caves")),
                    B("item:(O)681", "-0.6", Tr.T("rain (storm -1.2)")),
                    B("icon:hunger", "-1.5", Tr.T("hunger under 20%")),
                    B("icon:thirst", "-1.8", Tr.T("thirst under 20%")),
                    B("mon:shade", "-7", Tr.T("a minute in their sight")),
                    B("mon:crimson", "-5", Tr.T("a bite, plus health")),
                }),
                new Page(Tr.T("What gives it back"), "sleep", Tr.T("Rest, food, people and animals. Nothing else."), new[]
                {
                    G("icon:sleep", "+45", Tr.T("sleep in your bed")),
                    G("heart", "+4", Tr.T("talk to someone (+7 partner)")),
                    G("heart", "+2", Tr.T("per hour near people")),
                    G("item:(O)176", "+1.5", Tr.T("pet a farm animal")),
                    G("heart", "+5", Tr.T("pet your cat or dog")),
                    G("item:(O)220", "+9", Tr.T("comfort food")),
                    G("item:(O)614", "+8", Tr.T("warm drinks")),
                    G("item:(O)773", "+30", Tr.T("Life Elixir")),
                }),
                new Page(Tr.T("As your mind slips"), "sanity", Tr.T("Sanity 0% won't kill you. Health 0% does: you wake at the clinic."), new[]
                {
                    N("icon:test", "90%", Tr.T("music slows, world darkens")),
                    N("mon:gore", "80%", Tr.T("the prophet warns you")),
                    B("mon:crimson", "35%", Tr.T("they rise, scream, vanish")),
                    B("icon:sleep", "30%", Tr.T("blink, and they move")),
                    B("icon:sanity", "40%", Tr.T("fear slows you down")),
                    B("mon:shade", "30%", Tr.T("they hunt you")),
                    B("mon:pale", "20%", Tr.T("your heart pounds")),
                    B("mon:crimson", "0%", Tr.T("half speed, 4 hunters")),
                }),
                new Page(Tr.T("The monsters"), "monster_icon", Tr.T("Walls, fences and trees stop them. They never die."), new[]
                {
                    N("mon:crimson", Tr.T("Crimson"), Tr.T("the common one")),
                    N("mon:shade", Tr.T("Shade"), Tr.T("fast, night, indoors")),
                    N("mon:pale", Tr.T("Pale"), Tr.T("slow, bites hardest")),
                    G("mon:gore", Tr.T("Prophet"), Tr.T("only warns you. Don't get close.")),
                    B("item:(W)0", "+20%", Tr.T("speed each time you hit one")),
                    G("icon:sanity", "45%+", Tr.T("get above this and they leave")),
                }),
                new Page(Tr.T("Food from other mods"), "test", Tr.T("Any food from any mod works."), new[]
                {
                    G("item:(O)194", "30%", Tr.T("of its energy = hunger")),
                    G("coin", Tr.T("price"), Tr.T("pricier = more sanity")),
                    G("item:(O)395", "+20-30", Tr.T("anything marked a drink")),
                    G("item:(O)199", "+12", Tr.T("soups and sauces")),
                    G("item:(O)223", "+2", Tr.T("sweets and baked goods")),
                    B("item:(O)420", "-6", Tr.T("poisonous food")),
                }),
            };
        }

        private readonly Page[] pages;
        private int page;
        private readonly Action? onClose;
        private Rectangle prev, next, close;
        private readonly Dictionary<string, Item?> items = new();

        public Guide(Action? onClose = null)
            : base(0, 0, 0, 0, false)
        {
            this.pages = Pages();
            this.onClose = onClose;
            this.Center();
        }

        private void Center()
        {
            this.width = Math.Min(1120, Game1.uiViewport.Width - 60);
            this.height = Math.Min(700, Game1.uiViewport.Height - 70);
            this.xPositionOnScreen = Game1.uiViewport.Width / 2 - this.width / 2;
            this.yPositionOnScreen = Game1.uiViewport.Height / 2 - this.height / 2 + 16;
        }

        private Item? GetItem(string id)
        {
            if (!this.items.TryGetValue(id, out var item))
            {
                try { item = ItemRegistry.Create(id); } catch { item = null; }
                this.items[id] = item;
            }
            return item;
        }

        /// <summary>Draw a card's picture, fitted inside the box.</summary>
        private void DrawImage(SpriteBatch b, string img, Rectangle box)
        {
            if (img.StartsWith("icon:") && ModEntry.Instance.Icon(img[5..]) is { } icon)
                b.Draw(icon, box, Color.White);
            else if (img.StartsWith("item:") && this.GetItem(img[5..]) is { } item)
                item.drawInMenu(b, new Vector2(box.Center.X - 32, box.Center.Y - 32), box.Width / 64f, 1f, 0.9f, StackDrawType.Hide, Color.White, false);
            else if (img.StartsWith("mon:"))
            {
                string kind = img[4..];
                var tex = ModEntry.Instance.Icon(kind == "gore" ? "gore_crawler" : "monster_" + kind);
                if (tex == null)
                    return;
                // first idle frame, cropped to the body
                var src = kind == "gore" ? new Rectangle(0, 4, 64, 60) : new Rectangle(22, 2 * 128 + 34, 90, 94);
                float k = Math.Min(box.Width * 1.25f / src.Width, box.Height * 1.25f / src.Height);
                var size = new Vector2(src.Width * k, src.Height * k);
                b.Draw(tex, new Rectangle((int)(box.Center.X - size.X / 2), (int)(box.Bottom + 8 - size.Y), (int)size.X, (int)size.Y), src, Color.White);
            }
            else if (img == "heart")
                b.Draw(Game1.mouseCursors, new Rectangle(box.Center.X - 28, box.Center.Y - 24, 56, 48), new Rectangle(211, 428, 7, 6), Color.White);
            else if (img == "coin")
                b.Draw(Game1.mouseCursors, new Rectangle(box.Center.X - 27, box.Center.Y - 30, 54, 60), new Rectangle(193, 373, 9, 10), Color.White);
        }

        public override void draw(SpriteBatch b)
        {
            int x = this.xPositionOnScreen, y = this.yPositionOnScreen, mx = Game1.getMouseX(), my = Game1.getMouseY();
            b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.45f);
            drawTextureBox(b, x, y, this.width, this.height, Color.White);
            var p = this.pages[this.page];
            SpriteText.drawStringWithScrollCenteredAt(b, Tr.T("How it works"), x + this.width / 2, y - 28);

            if (ModEntry.Instance.Icon(p.Icon) is { } icon)
                b.Draw(icon, new Rectangle(x + 40, y + 36, 52, 52), Color.White);
            b.DrawString(Game1.dialogueFont, p.Title, new Vector2(x + 106, y + 38), Game1.textColor);
            b.DrawString(Game1.smallFont, p.Caption, new Vector2(x + 44, y + 100), Game1.textColor * 0.65f);

            // the cards
            int cols = 4, gap = 16;
            int top = y + 146, bottom = y + this.height - 96;
            int rows = (p.Cards.Length + cols - 1) / cols;
            int cw = (this.width - 88 - gap * (cols - 1)) / cols;
            int ch = Math.Min(196, (bottom - top - gap * (rows - 1)) / Math.Max(1, rows));
            for (int i = 0; i < p.Cards.Length; i++)
            {
                var card = p.Cards[i];
                int r = i / cols, col = i % cols;
                int inRow = Math.Min(cols, p.Cards.Length - r * cols);
                int rowX = x + 44 + (this.width - 88 - (inRow * cw + (inRow - 1) * gap)) / 2;   // centre short rows
                var box = new Rectangle(rowX + col * (cw + gap), top + r * (ch + gap), cw, ch);
                var tint = card.Tone > 0 ? new Color(120, 190, 110) : card.Tone < 0 ? new Color(210, 110, 100) : new Color(220, 190, 140);
                b.Draw(Game1.staminaRect, box, new Color(255, 240, 205) * 0.7f);
                b.Draw(Game1.staminaRect, new Rectangle(box.X, box.Y, box.Width, 6), tint);

                int img = Math.Min(72, ch - 96);
                this.DrawImage(b, card.Img, new Rectangle(box.Center.X - img / 2, box.Y + 16, img, img));

                var bigColor = card.Tone > 0 ? new Color(30, 120, 40) : card.Tone < 0 ? new Color(175, 30, 30) : Game1.textColor;
                float bs = Game1.dialogueFont.MeasureString(card.Big).X > cw - 16 ? 0.7f : 0.9f;
                var bsz = Game1.dialogueFont.MeasureString(card.Big) * bs;
                b.DrawString(Game1.dialogueFont, card.Big, new Vector2(box.Center.X - bsz.X / 2, box.Y + 20 + img), bigColor, 0f, Vector2.Zero, bs, SpriteEffects.None, 1f);

                string small = Game1.parseText(card.Small, Game1.smallFont, (int)((cw - 16) / 0.85f));
                float sy = box.Y + 24 + img + bsz.Y;
                foreach (string line in small.Split('\n'))
                {
                    var lsz = Game1.smallFont.MeasureString(line) * 0.85f;
                    b.DrawString(Game1.smallFont, line, new Vector2(box.Center.X - lsz.X / 2, sy), Game1.textColor * 0.8f, 0f, Vector2.Zero, 0.85f, SpriteEffects.None, 1f);
                    sy += lsz.Y;
                }
            }

            // page dots, arrows, close
            int cy = y + this.height - 64;
            for (int i = 0; i < this.pages.Length; i++)
                b.Draw(Game1.staminaRect, new Rectangle(x + this.width / 2 - this.pages.Length * 14 + i * 28, cy + 4, 16, 16), i == this.page ? new Color(200, 90, 40) : new Color(150, 110, 70) * 0.5f);
            this.prev = new Rectangle(x + 40, cy - 8, 48, 44);
            this.next = new Rectangle(x + this.width - 88, cy - 8, 48, 44);
            if (this.page > 0)
                b.Draw(Game1.mouseCursors, new Vector2(this.prev.X, this.prev.Y), new Rectangle(352, 495, 12, 11), Color.White * (this.prev.Contains(mx, my) ? 1f : 0.8f), 0f, Vector2.Zero, 4f, SpriteEffects.None, 1f);
            if (this.page < this.pages.Length - 1)
                b.Draw(Game1.mouseCursors, new Vector2(this.next.X, this.next.Y), new Rectangle(365, 495, 12, 11), Color.White * (this.next.Contains(mx, my) ? 1f : 0.8f), 0f, Vector2.Zero, 4f, SpriteEffects.None, 1f);
            string pg = $"{this.page + 1} / {this.pages.Length}";
            b.DrawString(Game1.smallFont, pg, new Vector2(x + this.width / 2 - Game1.smallFont.MeasureString(pg).X / 2, cy + 26), Game1.textColor * 0.6f);
            this.close = new Rectangle(x + this.width - 68, y + 12, 48, 48);
            b.Draw(Game1.mouseCursors, new Vector2(this.close.X, this.close.Y), new Rectangle(337, 494, 12, 12), Color.White, 0f, Vector2.Zero, 4f, SpriteEffects.None, 1f);
            this.drawMouse(b);
        }

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            if (this.close.Contains(x, y))
                this.Close();
            else if (this.prev.Contains(x, y))
                this.Turn(-1);
            else if (this.next.Contains(x, y) || new Rectangle(this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height).Contains(x, y))
                this.Turn(1);
        }

        private void Turn(int dir)
        {
            int to = Math.Clamp(this.page + dir, 0, this.pages.Length - 1);
            if (to == this.page)
                return;
            this.page = to;
            Game1.playSound("shwip");
        }

        public override void receiveKeyPress(Keys key)
        {
            if (key is Keys.Escape || Game1.options.doesInputListContain(Game1.options.menuButton, key))
                this.Close();
            else if (key is Keys.Left or Keys.A)
                this.Turn(-1);
            else if (key is Keys.Right or Keys.D)
                this.Turn(1);
        }

        public override void receiveScrollWheelAction(int direction) => this.Turn(direction > 0 ? -1 : 1);

        private void Close()
        {
            Game1.playSound("bigDeSelect");
            if (this.onClose != null)
                this.onClose();
            else
                this.exitThisMenu(false);
        }

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) => this.Center();

        /// <summary>Open from the title screen (on top of the settings page) or in game (on top of whatever menu is open).</summary>
        public static void Open()
        {
            if (Game1.activeClickableMenu is TitleMenu)
            {
                var back = TitleMenu.subMenu;
                TitleMenu.subMenu = new Guide(() => TitleMenu.subMenu = back);
                return;
            }
            var before = Game1.activeClickableMenu;
            Game1.activeClickableMenu = new Guide(() => Game1.activeClickableMenu = before);
        }
    }
}
