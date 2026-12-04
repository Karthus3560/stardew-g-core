using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>How a planner row is marked at its end.</summary>
    internal enum MissingState
    {
        /// <summary>Still to do and doable now (red dot).</summary>
        Todo,
        /// <summary>Still to do, but something is in the way (orange dot).</summary>
        Blocked,
        /// <summary>Done (green check).</summary>
        Done,
        /// <summary>Plain information (no mark).</summary>
        Info,
    }

    /// <summary>An informational planner row: the game's own sprite, a name, one detail line and a done/not-done mark.</summary>
    internal sealed class MissingRow : MenuOption
    {
        private static readonly Color TodoColour = new(200, 50, 40);
        private static readonly Color BlockedColour = new(230, 140, 30);
        private static readonly Color NowColour = new(40, 120, 30);

        private readonly string detail;
        private readonly MissingState state;
        private readonly Func<bool>? now;
        private readonly string nowText;

        /// <param name="id">Row id (must be unique on the page).</param>
        /// <param name="icon">"item:(O)id", "portrait:Name" or one of our icon names.</param>
        /// <param name="title">Main line.</param>
        /// <param name="detail">Small second line.</param>
        /// <param name="state">The mark at the row end.</param>
        /// <param name="tip">Hover text (defaults to the detail line).</param>
        /// <param name="now">Optional live check drawn as a green note after the title (e.g. "biting now").</param>
        /// <param name="nowText">Text shown when <paramref name="now"/> is true.</param>
        public MissingRow(string id, string? icon, string title, string detail, MissingState state, string? tip = null, Func<bool>? now = null, string nowText = "now")
            : base(id, title)
        {
            this.Icon = icon;
            this.detail = detail;
            this.state = state;
            this.now = now;
            this.nowText = nowText;
            this.Description = tip ?? detail;
            this.Keywords = "missing planner season " + detail;
        }

        public override int Height => 72;
        public override bool Favouritable => false;

        protected override void DrawLabel(SpriteBatch b, bool enabled)
        {
            var bounds = this.Bounds;
            bool done = this.state == MissingState.Done;
            if (this.Icon != null)
                Ui.IconAt(b, this.Icon, bounds.X + 14, bounds.Center.Y - 24, 48, done ? Color.White * 0.55f : null);

            int left = bounds.X + LabelX;
            int right = this.ControlRight - 44;
            int width = Math.Max(40, right - left);
            const float titleScale = 0.7f;

            // title (dialogue font), then an optional green "now" note
            string title = this.DisplayLabel;
            string? live = null;
            try
            {
                if (this.now != null && !done && this.now())
                    live = this.nowText;
            }
            catch
            {
                live = null;
            }
            int liveWidth = live != null ? (int)Game1.smallFont.MeasureString(live).X + 16 : 0;
            title = Ui.Fit(title, Math.Max(20, width - liveWidth), Game1.dialogueFont, titleScale);
            var titlePos = new Vector2(left, bounds.Y + 6);
            Utility.drawTextWithShadow(b, title, Game1.dialogueFont, titlePos, done ? Ui.Disabled : Game1.textColor, titleScale);
            if (live != null)
            {
                float tw = Game1.dialogueFont.MeasureString(title).X * titleScale;
                Utility.drawTextWithShadow(b, live, Game1.smallFont, new Vector2(left + tw + 12, bounds.Y + 12), NowColour);
            }

            // detail line (small font)
            string text = Ui.Fit(this.detail, width);
            Utility.drawTextWithShadow(b, text, Game1.smallFont, new Vector2(left, bounds.Y + 40), Ui.Disabled);
        }

        protected override void DrawControl(SpriteBatch b, Point mouse, bool enabled)
        {
            int x = this.ControlRight - 32;
            int cy = this.Bounds.Center.Y;
            switch (this.state)
            {
                case MissingState.Done:
                    // the game's green OK check
                    b.Draw(Game1.mouseCursors, new Rectangle(x, cy - 16, 32, 32), Game1.getSourceRectForStandardTileSheet(Game1.mouseCursors, 46), Color.White);
                    break;
                case MissingState.Todo:
                case MissingState.Blocked:
                    Color c = this.state == MissingState.Todo ? TodoColour : BlockedColour;
                    // a small round-ish dot: a plus of two rectangles
                    Ui.Fill(b, new Rectangle(x + 8, cy - 6, 16, 12), c);
                    Ui.Fill(b, new Rectangle(x + 10, cy - 8, 12, 16), c);
                    Ui.Fill(b, new Rectangle(x + 11, cy - 5, 4, 4), Color.White * 0.45f);
                    break;
            }
        }

        public override Point FocusPoint => new(this.ControlRight - 16, this.Bounds.Center.Y);
    }
}
