using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>The warrior's floor book: every tenth Skull Cavern floor as a wax seal, 300 floors to a page. Laid out on a 1280x720 sheet
    /// (pixel art at 4x) that's scaled down only when the window is smaller. Art: docs/warrior/floorbook.py.</summary>
    internal sealed class FloorBookMenu : IClickableMenu
    {
        public const int SheetW = 1280, SheetH = 720, SpineX = 640;
        public const int Step = 10, PageFloors = 300;
        private const int Cols = 5, Rows = 6, Seal = 80, CellW = 100, CellH = 78, GridTop = 136;

        private static readonly Rectangle BackCorner = new(52, 620, 56, 56), NextCorner = new(1172, 620, 56, 56);
        internal static readonly Rectangle Skull = new(36, 24, 10, 7);
        private static readonly Rectangle Curl = new(84, 0, 14, 14), Divider = new(0, 24, 80, 11), Stamp = new(0, 38, 24, 26);
        private static readonly Color Ink = new(74, 36, 48), Faded = new(150, 98, 70), Red = new(164, 52, 40), Cream = new(255, 246, 220);
        private static readonly Point Away = new(-999, -999);

        private readonly int deepest, lastStop;
        private readonly Action<int> go;
        private readonly PageTurn turn = new();
        private int spread;
        private float scale = 1f;

        /// <param name="lastStop">The deepest stop that can be picked.</param>
        public FloorBookMenu(int deepest, int lastStop, Action<int> go)
        {
            this.deepest = deepest;
            this.lastStop = lastStop;
            this.go = go;
            this.spread = this.SpreadOf(lastStop); // open where the deepest stop is
            this.Layout();
            this.turn.Open(b => this.DrawSpread(b, this.spread, Away));
            Game1.playSound("shwip");
            if (Game1.options.snappyMenus && Game1.options.gamepadControls)
                this.MovePad(0, 0);
        }

        internal static Texture2D Art(string name) => ModEntry.Instance.Helper.ModContent.Load<Texture2D>($"assets/warrior/{name}.png");
        internal static void Fill(SpriteBatch b, Rectangle r, Color c) => b.Draw(Game1.staminaRect, r, c);

        internal int Spread => this.spread;
        internal bool Turning => this.turn.Running;
        private int SpreadOf(int floor) => (floor - 1) / (PageFloors * 2);
        /// <summary>One past the last spread: the book ends with the spread that holds the next stop to earn.</summary>
        private int Spreads => this.SpreadOf(this.lastStop + Step) + 1;

        protected override void cleanupBeforeExit()
        {
            this.turn.Dispose();
            base.cleanupBeforeExit();
        }

        private void Layout()
        {
            int vw = Game1.uiViewport.Width, vh = Game1.uiViewport.Height;
            this.scale = Math.Min(1f, Math.Min(vw / (float)SheetW, vh / (float)SheetH));
            this.width = (int)(SheetW * this.scale);
            this.height = (int)(SheetH * this.scale);
            this.xPositionOnScreen = (vw - this.width) / 2;
            this.yPositionOnScreen = (vh - this.height) / 2;
            this.initializeUpperRightCloseButton();
            this.upperRightCloseButton.bounds.X = Math.Min(this.xPositionOnScreen + this.width - 20, vw - 52);
            this.upperRightCloseButton.bounds.Y = Math.Max(4, this.yPositionOnScreen - 20);
        }

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
        {
            this.turn.Finish();
            this.Layout();
        }

        private Point ToSheet(int x, int y) => new((int)((x - this.xPositionOnScreen) / this.scale), (int)((y - this.yPositionOnScreen) / this.scale));

        private static Rectangle SealRect(bool right, int index)
            => new((right ? 938 : 342) - Cols * CellW / 2 + index % Cols * CellW + (CellW - Seal) / 2, GridTop + index / Cols * CellH, Seal, Seal);

        private int FirstFloor(bool right) => this.spread * PageFloors * 2 + (right ? PageFloors : 0);

        /// <summary>The stop under a point of the sheet, or 0.</summary>
        private int StopAt(Point p)
        {
            for (int i = 0; i < Cols * Rows * 2; i++)
            {
                bool right = i >= Cols * Rows;
                var r = SealRect(right, i % (Cols * Rows));
                r.Inflate(-6, -4);
                if (r.Contains(p))
                    return this.FirstFloor(right) + (i % (Cols * Rows) + 1) * Step;
            }
            return 0;
        }

        /// <summary>Where a stop's seal is on screen (its spread has to be open).</summary>
        internal Point ScreenPoint(int floor)
        {
            int slot = (floor - 1) % (PageFloors * 2) / Step;
            var c = SealRect(slot >= Cols * Rows, slot % (Cols * Rows)).Center;
            return new Point(this.xPositionOnScreen + (int)(c.X * this.scale), this.yPositionOnScreen + (int)(c.Y * this.scale));
        }

        internal void GoTo(int target)
        {
            target = Math.Clamp(target, 0, this.Spreads - 1);
            if (target == this.spread)
                return;
            int from = this.spread;
            this.spread = target;
            this.turn.Turn(b => this.DrawSpread(b, from, Away), b => this.DrawSpread(b, target, Away), target - from);
            Game1.playSound("shwip");
        }

        /************ input ************/

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            if (this.upperRightCloseButton.containsPoint(x, y))
            {
                this.exitThisMenu();
                return;
            }
            var p = this.ToSheet(x, y);
            this.turn.Finish();
            if (NextCorner.Contains(p))
                this.GoTo(this.spread + 1);
            else if (BackCorner.Contains(p))
                this.GoTo(this.spread - 1);
            else if (this.StopAt(p) is > 0 and var floor)
            {
                if (floor > this.lastStop)
                {
                    Game1.playSound("cancel");
                    return;
                }
                Game1.playSound("smallSelect");
                this.exitThisMenuNoSound();
                this.go(floor);
            }
        }

        public override void receiveScrollWheelAction(int direction)
        {
            if (!this.turn.Running)
                this.GoTo(this.spread + (direction < 0 ? 1 : -1));
        }

        public override void receiveKeyPress(Keys key)
        {
            if (key == Keys.Escape || Game1.options.doesInputListContain(Game1.options.menuButton, key))
                this.exitThisMenu();
            else if (key is Keys.Left or Keys.A)
                this.GoTo(this.spread - 1);
            else if (key is Keys.Right or Keys.D)
                this.GoTo(this.spread + 1);
        }

        public override void receiveGamePadButton(Buttons button)
        {
            if (button is Buttons.LeftShoulder or Buttons.LeftTrigger)
                this.GoTo(this.spread - 1);
            else if (button is Buttons.RightShoulder or Buttons.RightTrigger)
                this.GoTo(this.spread + 1);
            else if (button is Buttons.DPadLeft or Buttons.LeftThumbstickLeft)
                this.MovePad(-1, 0);
            else if (button is Buttons.DPadRight or Buttons.LeftThumbstickRight)
                this.MovePad(1, 0);
            else if (button is Buttons.DPadUp or Buttons.LeftThumbstickUp)
                this.MovePad(0, -1);
            else if (button is Buttons.DPadDown or Buttons.LeftThumbstickDown)
                this.MovePad(0, 1);
        }

        /// <summary>With a controller the pointer steps from seal to seal.</summary>
        private void MovePad(int dx, int dy)
        {
            int at = this.StopAt(this.ToSheet(Game1.getMouseX(), Game1.getMouseY())), first = this.spread * PageFloors * 2;
            int slot = at > 0 ? (at - first) / Step - 1 : Math.Clamp((this.lastStop - first) / Step - 1, 0, Cols * Rows * 2 - 1);
            if (at > 0)
            {
                // the two pages read as one grid, ten wide
                int row = slot % (Cols * Rows) / Cols, col = slot % Cols + (slot >= Cols * Rows ? Cols : 0);
                col = Math.Clamp(col + dx, 0, Cols * 2 - 1);
                row = Math.Clamp(row + dy, 0, Rows - 1);
                slot = (col >= Cols ? Cols * Rows : 0) + row * Cols + col % Cols;
            }
            var p = this.ScreenPoint(first + (slot + 1) * Step);
            Game1.setMousePosition(p.X, p.Y, true);
        }

        public override bool overrideSnappyMenuCursorMovementBan() => true;

        /************ drawing ************/

        public override void draw(SpriteBatch b)
        {
            Fill(b, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black * 0.6f);
            b.End();
            b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null, null,
                Matrix.CreateScale(this.scale, this.scale, 1f) * Matrix.CreateTranslation(this.xPositionOnScreen, this.yPositionOnScreen, 0));
            var mouse = this.ToSheet(Game1.getMouseX(), Game1.getMouseY());
            string? hover = null;
            if (!this.turn.Running || !this.turn.Draw(b, () => { }))
            {
                this.DrawSpread(b, this.spread, mouse);
                if (this.spread < this.Spreads - 1)
                    DrawCorner(b, NextCorner, false, NextCorner.Contains(mouse));
                if (this.spread > 0)
                    DrawCorner(b, BackCorner, true, BackCorner.Contains(mouse));
                int floor = this.StopAt(mouse);
                if (floor > this.lastStop && floor <= this.lastStop + Step)
                    hover = string.Format(Tr.T("Reach floor {0} on foot to earn this one"), floor);
            }
            b.End();
            b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
            this.upperRightCloseButton.draw(b);
            if (hover != null)
                drawHoverText(b, hover, Game1.smallFont);
            this.drawMouse(b);
        }

        private void DrawSpread(SpriteBatch b, int index, Point mouse)
        {
            b.Draw(Art("book"), Vector2.Zero, null, Color.White, 0f, Vector2.Zero, 4f, SpriteEffects.None, 1f);
            this.DrawPage(b, 342, index * PageFloors * 2, false, mouse);
            this.DrawPage(b, 938, index * PageFloors * 2 + PageFloors, true, mouse);
        }

        private void DrawPage(SpriteBatch b, int cx, int first, bool right, Point mouse)
        {
            var bits = Art("bits");
            bool reached = first + Step <= this.lastStop + Step; // the page of the next stop counts
            Centre(b, Game1.dialogueFont, string.Format(Tr.T("Floors {0} to {1}"), first + 1, first + PageFloors), cx, 54, reached ? Ink : Faded);
            b.Draw(bits, new Vector2(cx - Divider.Width * 2, 98), Divider, Color.White, 0f, Vector2.Zero, 4f, SpriteEffects.None, 1f);
            if (!reached)
            {
                b.Draw(bits, new Vector2(cx - Stamp.Width * 4, 230), Stamp, Color.White * 0.8f, 0f, Vector2.Zero, 8f, SpriteEffects.None, 1f);
                Centre(b, Game1.smallFont, Tr.T("Nobody has come back from here yet."), cx, 470, Faded);
                return;
            }
            for (int i = 0; i < Cols * Rows; i++)
            {
                int floor = first + (i + 1) * Step;
                var r = SealRect(right, i);
                var hit = r;
                hit.Inflate(-6, -4);
                bool open = floor <= this.lastStop, hover = open && hit.Contains(mouse);
                int state = !open ? 3 : hover ? 1 : floor == this.lastStop ? 2 : 0;
                if (hover)
                    r.Offset(0, -4);
                if (open)
                    b.Draw(bits, new Rectangle(hit.X - 4, hit.Y + 4, Seal, Seal), new Rectangle(0, 0, 20, 20), new Color(50, 22, 30) * 0.25f);
                b.Draw(bits, r, new Rectangle(state * 20, 0, 20, 20), Color.White * (open ? 1f : 0.7f));
                Centre(b, Game1.smallFont, floor.ToString(), r.Center.X, r.Center.Y - 16, !open ? Faded * 0.75f : hover ? Ink : Cream);
            }
            if (right)
                return;
            string foot = string.Format(Tr.T("Deepest so far: {0}. Next stop opens at {1}."), this.deepest, this.lastStop + Step);
            Centre(b, Game1.smallFont, foot, cx, 618, Faded);
        }

        private static void Centre(SpriteBatch b, SpriteFont font, string text, int cx, int y, Color ink)
        {
            var size = font.MeasureString(text);
            float fit = Math.Min(1f, 500f / size.X);
            b.DrawString(font, text, new Vector2((int)(cx - size.X * fit / 2), y), ink, 0f, Vector2.Zero, fit, SpriteEffects.None, 1f);
        }

        private static void DrawCorner(SpriteBatch b, Rectangle at, bool left, bool hover)
        {
            int lift = hover ? 6 : 0;
            b.Draw(Art("bits"), new Vector2(at.X + (left ? lift : -lift), at.Y - lift), Curl, Color.White, 0f, Vector2.Zero, 4f, left ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 1f);
            int ax = left ? at.X + 8 + lift : at.X + 36 - lift, ay = at.Y + 38 - lift;
            for (int i = 0; i < 3; i++)
                Fill(b, new Rectangle(left ? ax + i * 4 : ax + 8 - i * 4, ay - i * 4, 4, 4 + i * 8), hover ? Red : Faded);
        }
    }
}
