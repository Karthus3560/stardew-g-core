using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Extensions;

namespace FearAndHunger
{
    /// <summary>Hunger, thirst and sanity bars beside the energy (and health) bar, in the game's own frame.</summary>
    internal static class Hud
    {
        private const float Px = 0.625f;          // the energy bar's pixels per point at 270 max energy
        private const int Fill = (int)(270 * Px); // 168

        public static void Draw(SpriteBatch b)
        {
            var c = ModEntry.Instance.Config;
            var bars = new List<(float value, Color color, string icon, string name)>();
            if (c.Hunger)
                bars.Add((Needs.Hunger, new Color(230, 150, 50), "hunger", Tr.T("Hunger")));
            if (c.Thirst)
                bars.Add((Needs.Thirst, new Color(70, 160, 240), "thirst", Tr.T("Thirst")));
            if (c.Sanity)
                bars.Add((Needs.Sanity, new Color(170, 90, 220), "sanity", Tr.T("Sanity")));
            if (bars.Count == 0)
                return;

            var safe = Game1.graphics.GraphicsDevice.Viewport.GetTitleSafeArea();
            float x = safe.Right - 48 - 8 - 56 - (Game1.showingHealth ? 56 : 0);
            float y = safe.Bottom - 224 - 16;
            int mx = Game1.getOldMouseX(), my = Game1.getOldMouseY();
            string? hover = null;

            foreach (var bar in bars)
            {
                var at = new Vector2(x, y);
                float shake = bar.value < 10 ? (float)Math.Sin(Game1.currentGameTime.TotalGameTime.TotalMilliseconds / 60.0) * 1.5f : 0;
                at.X += shake;
                b.Draw(Game1.mouseCursors, at, new Rectangle(256, 408, 12, 16), Color.White, 0f, Vector2.Zero, 4f, SpriteEffects.None, 1f);
                b.Draw(Game1.mouseCursors, new Rectangle((int)at.X, (int)at.Y + 64, 48, 224 - 128), new Rectangle(256, 424, 12, 16), Color.White);
                b.Draw(Game1.mouseCursors, new Vector2(at.X, at.Y + 224 - 64), new Rectangle(256, 448, 12, 16), Color.White, 0f, Vector2.Zero, 4f, SpriteEffects.None, 1f);

                int h = (int)(Math.Clamp(bar.value, 0, 100) / 100f * Fill);
                var fill = new Rectangle((int)at.X + 12, (int)at.Y + 48 + Fill - h, 24, h);
                var col = bar.value < 25 ? Color.Lerp(Color.Red, bar.color, bar.value / 25f) : bar.color;
                b.Draw(Game1.staminaRect, fill, col);
                fill.Height = Math.Min(4, h);
                b.Draw(Game1.staminaRect, fill, new Color(Math.Max(0, col.R - 50), Math.Max(0, col.G - 50), Math.Max(0, col.B - 50)));

                // cover the energy bar's "E" (top of the frame) with this bar's icon
                b.Draw(Game1.staminaRect, new Rectangle((int)at.X + 8, (int)at.Y + 8, 32, 36), new Color(220, 140, 75));
                if (ModEntry.Instance.Icon(bar.icon) is { } icon)
                    b.Draw(icon, new Rectangle((int)at.X + 6, (int)at.Y + 8, 36, 36), Color.White);

                if (mx >= at.X && mx < at.X + 48 && my >= at.Y && my < at.Y + 224)
                    hover = Tr.T("{{name}} {{value}}%", new { name = bar.name, value = (int)Math.Round(bar.value) });
                x -= 56;
            }

            if (hover != null)
                Game1.drawWithBorder(hover, Color.Black * 0f, Color.White, new Vector2(x + 40 - Game1.dialogueFont.MeasureString(hover).X, y + 64));
        }
    }
}
