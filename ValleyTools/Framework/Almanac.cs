using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace ValleyTools.Framework
{
    /// <summary>Colours and small drawing helpers for the "farmer's almanac" look of the menu (plain rectangles, no textures).</summary>
    internal static class Almanac
    {
        public static readonly Color Cover = new(122, 74, 34);       // #7a4a22
        public static readonly Color Outline = new(59, 36, 18);      // #3b2412
        public static readonly Color Shadow = new(42, 25, 12);       // #2a190c
        public static readonly Color Paper = new(252, 211, 142);
        public static readonly Color Spine = new(90, 52, 22);        // #5a3416
        public static readonly Color Ribbon = new(226, 180, 110);    // #e2b46e
        public static readonly Color RibbonHover = new(238, 200, 138);
        public static readonly Color StripEdge = new(178, 112, 50);
        public static readonly Color Slot = new(246, 196, 120);
        public static readonly Color SlotEdge = new(138, 90, 46);    // #8a5a2e
        public static readonly Color Rust = new(160, 70, 27);        // #a0461b
        public static readonly Color Muted = new(120, 82, 44);
        public static readonly Color Leader = new(205, 140, 70);
        public static readonly Color Dash = new(222, 160, 90);
        public static readonly Color RowHover = new(247, 192, 108);
        public static readonly Color RowFocus = new(240, 178, 92);
        public static readonly Color Check = new(46, 125, 50);       // #2e7d32
        public static readonly Color BoxOn = new(232, 247, 214);     // #e8f7d6
        public static readonly Color BoxOff = new(255, 232, 190);
        public static readonly Color Chip = new(255, 224, 166);
        public static readonly Color Gold = new(255, 211, 77);       // #ffd34d
        public static readonly Color Fill = new(214, 160, 84);

        [Flags]
        public enum Corners
        {
            None = 0,
            TopLeft = 1,
            TopRight = 2,
            BottomLeft = 4,
            BottomRight = 8,
            Top = TopLeft | TopRight,
            Bottom = BottomLeft | BottomRight,
            Left = TopLeft | BottomLeft,
            Right = TopRight | BottomRight,
            All = Top | Bottom,
        }

        /// <summary>A filled rectangle with rounded corners, drawn as a few vertical strips.</summary>
        public static void RoundRect(SpriteBatch b, Rectangle r, int radius, Color c, Corners corners = Corners.All)
        {
            if (r.Width <= 0 || r.Height <= 0)
                return;
            radius = Math.Min(radius, Math.Min(r.Width, r.Height) / 2);
            if (radius <= 1 || corners == Corners.None)
            {
                Ui.Fill(b, r, c);
                return;
            }
            Ui.Fill(b, new Rectangle(r.X + radius, r.Y, r.Width - radius * 2, r.Height), c);
            Column(b, r, radius, c, true, (corners & Corners.TopLeft) != 0, (corners & Corners.BottomLeft) != 0);
            Column(b, r, radius, c, false, (corners & Corners.TopRight) != 0, (corners & Corners.BottomRight) != 0);
        }

        private static void Column(SpriteBatch b, Rectangle r, int radius, Color c, bool left, bool top, bool bottom)
        {
            const int step = 2;
            for (int i = 0; i < radius; i += step)
            {
                int w = Math.Min(step, radius - i);
                float dx = radius - (i + w / 2f);
                int inset = (int)Math.Round(radius - Math.Sqrt(Math.Max(0f, radius * radius - dx * dx)));
                int x = left ? r.X + i : r.Right - i - w;
                int y0 = r.Y + (top ? inset : 0);
                int y1 = r.Bottom - (bottom ? inset : 0);
                if (y1 > y0)
                    Ui.Fill(b, new Rectangle(x, y0, w, y1 - y0), c);
            }
        }

        /// <summary>An outlined rounded box.</summary>
        public static void Box(SpriteBatch b, Rectangle r, int radius, int border, Color fill, Color edge, Corners corners = Corners.All)
        {
            RoundRect(b, r, radius, edge, corners);
            var inner = new Rectangle(r.X + border, r.Y + border, r.Width - border * 2, r.Height - border * 2);
            RoundRect(b, inner, Math.Max(0, radius - border), fill, corners);
        }

        /// <summary>A straight line of any angle (one stretched pixel).</summary>
        public static void Line(SpriteBatch b, Vector2 from, Vector2 to, float thickness, Color c)
        {
            Vector2 d = to - from;
            float angle = (float)Math.Atan2(d.Y, d.X);
            b.Draw(Game1.staminaRect, from, null, c, angle, new Vector2(0f, 0.5f), new Vector2(d.Length(), thickness), SpriteEffects.None, 1f);
        }

        /// <summary>A horizontal dashed rule.</summary>
        public static void DashedH(SpriteBatch b, int x, int y, int width, int thickness, Color c, int dash = 10, int gap = 6)
        {
            int right = x + width;
            for (int dx = x; dx < right; dx += dash + gap)
                Ui.Fill(b, new Rectangle(dx, y, Math.Min(dash, right - dx), thickness), c);
        }

        /// <summary>A small solid triangle pointing left or right, vertically centred on <paramref name="cy"/>.</summary>
        public static void Triangle(SpriteBatch b, int x, int cy, int height, bool pointLeft, Color c)
        {
            int w = height / 2;
            for (int i = 0; i < w; i += 2)
            {
                // i = distance from the tip
                int half = (int)Math.Round(height / 2f * (i + 2) / w);
                int sx = pointLeft ? x + i : x + w - i - 2;
                Ui.Fill(b, new Rectangle(sx, cy - half, 2, half * 2), c);
            }
        }

        /// <summary>A hand-drawn check box: dark outline, green tick when on.</summary>
        public static void CheckBox(SpriteBatch b, Rectangle r, bool on, bool enabled, bool hover)
        {
            float a = enabled ? 1f : 0.45f;
            Box(b, r, 6, 4, (on ? BoxOn : hover && enabled ? Chip : BoxOff) * a, Outline * a);
            if (!on)
                return;
            float sx = r.Width / 40f, sy = r.Height / 40f;
            var p1 = new Vector2(r.X + 9 * sx, r.Y + 20 * sy);
            var p2 = new Vector2(r.X + 17 * sx, r.Y + 28 * sy);
            var p3 = new Vector2(r.X + 31 * sx, r.Y + 11 * sy);
            Line(b, p1, p2, 5f, Check * a);
            Line(b, p2 + new Vector2(-1.5f, 1.5f), p3, 5f, Check * a);
        }

        /// <summary>A dark value tag with gold text (slider values). Returns its width.</summary>
        public static int ValueTag(SpriteBatch b, string text, int x, int cy, int maxWidth, bool enabled)
        {
            if (maxWidth < 30)
                return 0;
            text = Ui.Fit(text, maxWidth - 20);
            var size = Game1.smallFont.MeasureString(text);
            int w = (int)size.X + 20;
            float a = enabled ? 1f : 0.5f;
            RoundRect(b, new Rectangle(x, cy - 18, w, 36), 8, Outline * a);
            b.DrawString(Game1.smallFont, text, new Vector2(x + 10, cy - size.Y / 2 + 2), Gold * a);
            return w;
        }

        /// <summary>Plain (unshadowed) small text, already translated.</summary>
        public static void Small(SpriteBatch b, string text, int x, int y, Color c, float scale = 1f)
            => b.DrawString(Game1.smallFont, text, new Vector2(x, y), c, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);

        /// <summary>The sheet of a page turn: a blank page squeezed to <paramref name="sheet"/>, shaded by how far it is lifted (0 = flat, 1 = upright).</summary>
        public static void TurningSheet(SpriteBatch b, Rectangle sheet, Rectangle page, bool freeEdgeRight, float lift)
        {
            // shadow the sheet throws on the page beneath, just past its free edge
            int sw = (int)(10 + 28 * lift);
            for (int k = 0; k < 4; k++)
            {
                int w = sw / 4;
                int x = freeEdgeRight ? sheet.Right + k * w : sheet.X - (k + 1) * w;
                var strip = Rectangle.Intersect(new Rectangle(x, page.Y + 4, w, page.Height - 8), page);
                if (strip.Width > 0)
                    Ui.Fill(b, strip, Outline * (0.22f * (0.35f + lift) * (4 - k) / 4f));
            }

            Box(b, sheet, 6, 3, Paper, Outline, freeEdgeRight ? Corners.Right : Corners.Left);
            if (sheet.Width > 40)
            {
                for (int y = sheet.Y + 72; y < sheet.Bottom - 40; y += 36)
                    Ui.Fill(b, new Rectangle(sheet.X + 16, y, sheet.Width - 32, 2), Leader * 0.45f);
            }
            // darker towards the free edge as the sheet stands up
            const int strips = 6;
            for (int k = 0; k < strips; k++)
            {
                int x0 = sheet.X + 3 + (sheet.Width - 6) * k / strips;
                int x1 = sheet.X + 3 + (sheet.Width - 6) * (k + 1) / strips;
                int idx = freeEdgeRight ? k : strips - 1 - k;
                float alpha = 0.34f * lift * (idx + 1) / strips;
                if (x1 > x0)
                    Ui.Fill(b, new Rectangle(x0, sheet.Y + 3, x1 - x0, sheet.Height - 6), Outline * alpha);
            }
        }
    }
}
