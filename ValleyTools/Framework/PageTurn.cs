using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>The floor book's moving paper (from the Onionling codex). Each sheet is hinged on the spine and bent like real paper: it's cut into upright strips, each strip
    /// tilted a little less than the one nearer the spine, and the strips are laid end to end, so the free edge trails behind and the part
    /// that stands up looks bigger. Both faces carry the real pages (pictures of the spreads before and after).</summary>
    internal sealed class PageTurn : IDisposable
    {
        private const double TurnMs = 560, OpenMs = 620, Stagger = 85;

        /// <summary>One side of a sheet: a texture and the part that shows, the way round it reads.</summary>
        private readonly record struct Face(Texture2D Texture, Rectangle Source);
        private sealed record Sheet(Face Front, Face Back, Rectangle Area, float Bend, double Delay, double Length);

        private readonly List<Sheet> sheets = new();
        private RenderTarget2D? before, after;
        private double start = -1;
        private bool forward, opening;

        public bool Running => this.start >= 0;
        private static double Now => Game1.currentGameTime?.TotalGameTime.TotalMilliseconds ?? 0;

        // each page's paper on the 1280x720 sheet
        private static readonly Rectangle LeftPage = new(52, 36, 580, 640), RightPage = new(648, 36, 580, 640);
        private static readonly Rectangle Cover = new(FloorBookMenu.SpineX, 8, 624, 696);

        /// <summary>Start a turn from one spread to another; a jump of several spreads takes a few blank leaves along.</summary>
        public bool Turn(Action<SpriteBatch> drawOld, Action<SpriteBatch> drawNew, int steps)
        {
            this.Finish();
            if (!Snapshot(ref this.before, drawOld) || !Snapshot(ref this.after, drawNew))
                return false;
            this.forward = steps > 0;
            this.opening = false;
            // a sheet's front lies on the right, its back on the left
            var right = new Face(this.forward ? this.before! : this.after!, RightPage);
            var left = new Face(this.forward ? this.after! : this.before!, LeftPage);
            int leaves = Math.Min(4, Math.Abs(steps));
            for (int i = 0; i < leaves; i++)
            {
                // sheet 0 moves first: the topmost one on the side the turn starts from
                bool hasRight = this.forward ? i == 0 : i == leaves - 1, hasLeft = this.forward ? i == leaves - 1 : i == 0;
                this.sheets.Add(new Sheet(hasRight ? right : Blank(false), hasLeft ? left : Blank(true), RightPage, 1.05f, i * Stagger, TurnMs));
            }
            this.start = Now;
            return true;
        }

        /// <summary>The closed book swings open on a spread.</summary>
        public bool Open(Action<SpriteBatch> drawNew)
        {
            this.Finish();
            if (!Snapshot(ref this.after, drawNew))
                return false;
            this.forward = this.opening = true;
            var cover = FloorBookMenu.Art("cover");
            this.sheets.Add(new Sheet(new Face(cover, new Rectangle(0, 0, 156, 174)), new Face(cover, new Rectangle(156, 0, 156, 174)), Cover, 0f, 120, OpenMs));
            this.sheets.Add(new Sheet(Blank(false), Blank(true), RightPage, 0.9f, 330, TurnMs));
            this.sheets.Add(new Sheet(Blank(false), new Face(this.after!, LeftPage), RightPage, 0.9f, 430, TurnMs));
            this.start = Now;
            return true;
        }

        private Face Blank(bool left) => new(FloorBookMenu.Art("book"), left ? new Rectangle(13, 9, 145, 160) : new Rectangle(162, 9, 145, 160));

        public void Finish()
        {
            this.start = -1;
            this.sheets.Clear();
        }

        /// <summary>Draw the turn in place of the book. False when it's over.</summary>
        /// <param name="ribbons">Drawn on the open book, under the moving paper.</param>
        public bool Draw(SpriteBatch b, Action ribbons)
        {
            double t = Now - this.start;
            if (!this.Running || this.after!.IsContentLost || t < 0 || t >= this.sheets.Max(s => s.Delay + s.Length))
            {
                this.Finish();
                return false;
            }

            float shift = 0;
            if (this.opening)
            {
                // the closed book lies in the middle and slides over as it opens
                float e = Ease((float)Math.Clamp((t - 60) / (OpenMs + 60), 0, 1));
                shift = -(1 - e) * 316;
                DrawHalf(b, this.after, false, shift);
            }
            else
            {
                DrawHalf(b, this.forward ? this.before! : this.after, true, 0);
                DrawHalf(b, this.forward ? this.after : this.before!, false, 0);
                ribbons();
            }

            // angles from lying on the right (0) to lying on the left (pi)
            var posed = this.sheets.Select((s, i) =>
            {
                float p = Ease((float)Math.Clamp((t - s.Delay) / s.Length, 0, 1));
                return (Sheet: s, Angle: (this.forward ? p : 1 - p) * MathF.PI, Order: this.forward ? i : -i);
            }).ToList();
            // on the right the first sheet of the book lies on top; on the left the last one does
            foreach (var s in posed.Where(s => s.Angle < MathF.PI / 2).OrderByDescending(s => s.Order))
                DrawSheet(b, s.Sheet, s.Angle, shift);
            foreach (var s in posed.Where(s => s.Angle >= MathF.PI / 2).OrderBy(s => s.Order))
                DrawSheet(b, s.Sheet, s.Angle, shift);
            return true;
        }

        private static float Ease(float t) => t < 0.5f ? 2 * t * t : 1 - MathF.Pow(-2 * t + 2, 2) / 2;

        private static void DrawHalf(SpriteBatch b, Texture2D spread, bool left, float shift)
        {
            var src = left ? new Rectangle(0, 0, FloorBookMenu.SpineX, 720) : new Rectangle(FloorBookMenu.SpineX - 8, 0, 648, 720);
            b.Draw(spread, new Vector2(src.X + shift, 0), src, Color.White);
        }

        private static void DrawSheet(SpriteBatch b, Sheet s, float angle, float shift)
        {
            const int strips = 29;
            float stand = MathF.Sin(angle), w = s.Area.Width, gap = s.Area.X - FloorBookMenu.SpineX, ds = w / strips;
            float x = FloorBookMenu.SpineX + shift + gap * MathF.Cos(angle), z = 0;
            // while turning back the sheet bends the other way: the free edge always trails
            float Tilt(int i) => angle - s.Bend * stand * (i + 0.5f) / strips;

            // how far the sheet reaches, for the shadow it throws on the page below
            float reach = x;
            for (int i = 0; i < strips; i++)
                reach += ds * MathF.Cos(Tilt(i));
            bool right = reach >= FloorBookMenu.SpineX + shift;
            if (stand > 0.02f && (right || s.Bend > 0)) // there's nothing yet under the opening cover to throw a shadow on
            {
                var page = right ? RightPage : LeftPage;
                page.Offset((int)shift, 0);
                for (int k = 0; k < 6; k++)
                {
                    int sw = (int)(7 + 10 * stand), sx = (int)(right ? reach + k * sw : reach - (k + 1) * sw);
                    var band = Rectangle.Intersect(new Rectangle(sx, page.Y + 4, sw, page.Height - 8), page);
                    if (band.Width > 0)
                        FloorBookMenu.Fill(b, band, new Color(50, 22, 30) * (0.24f * (1 - k / 6f) * Math.Min(1, stand * 1.6f)));
                }
            }

            for (int i = 0; i < strips; i++)
            {
                float tilt = Tilt(i), from = x, to = x + ds * MathF.Cos(tilt);
                z += ds * MathF.Sin(tilt);
                x = to;
                bool front = to >= from;
                var face = front ? s.Front : s.Back;
                int x0 = (int)MathF.Round(Math.Min(from, to)), x1 = (int)MathF.Round(Math.Max(from, to));
                if (x1 <= x0)
                    continue;
                int h = (int)(s.Area.Height * (1 + 0.13f * z / w)); // nearer the eye is bigger
                int y = s.Area.Y + (int)((s.Area.Height - h) * 0.62f);
                int a = face.Source.Width * i / strips, c = face.Source.Width * (i + 1) / strips;
                var src = new Rectangle(front ? face.Source.X + a : face.Source.Right - c, face.Source.Y, c - a, face.Source.Height);
                // light comes from the upper left: the front darkens as it stands up, the back catches it
                float steep = MathF.Sin(tilt), light = 1 - (front ? 0.34f : 0.16f) * steep * steep;
                b.Draw(face.Texture, new Rectangle(x0, y, x1 - x0, h), src, new Color(light, light * 0.985f, light * 0.96f));
            }
        }

        /// <summary>Photograph a spread. Only called while the game updates, never while it draws, so switching targets is safe.</summary>
        private static bool Snapshot(ref RenderTarget2D? target, Action<SpriteBatch> draw)
        {
            var device = Game1.graphics.GraphicsDevice;
            var previous = device.GetRenderTargets();
            try
            {
                if (target == null || target.IsDisposed || target.IsContentLost)
                {
                    target?.Dispose();
                    target = new RenderTarget2D(device, FloorBookMenu.SheetW, FloorBookMenu.SheetH, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
                }
                device.SetRenderTarget(target);
                device.Clear(Color.Transparent);
                using var b = new SpriteBatch(device);
                b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
                draw(b);
                b.End();
                return true;
            }
            catch (Exception ex)
            {
                // no turn then: the new spread just appears
                ModEntry.Instance.LogOnce("page-turn", "The floor book's pages can't turn on this computer, so they just change: " + ex);
                return false;
            }
            finally
            {
                device.SetRenderTargets(previous);
            }
        }

        public void Dispose()
        {
            this.Finish();
            this.before?.Dispose();
            this.after?.Dispose();
            this.before = this.after = null;
        }
    }
}
