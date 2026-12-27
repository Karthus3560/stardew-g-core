using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace ValleyTools.Framework
{
    /// <summary>Drawing helpers that reuse the game's own UI sprites so the menu looks native.</summary>
    internal static class Ui
    {
        // Source rectangles in Game1.mouseCursors (the sprites the vanilla options page uses).
        public static readonly Rectangle PanelBox = new(384, 373, 18, 18);
        public static readonly Rectangle ButtonBox = new(432, 439, 9, 9);
        public static readonly Rectangle CheckOn = new(236, 425, 9, 9);
        public static readonly Rectangle CheckOff = new(227, 425, 9, 9);
        public static readonly Rectangle SliderTrack = new(403, 383, 6, 6);
        public static readonly Rectangle SliderKnob = new(420, 441, 10, 6);
        public static readonly Rectangle MinusBtn = new(177, 345, 7, 8);
        public static readonly Rectangle PlusBtn = new(184, 345, 7, 8);
        public static readonly Rectangle ArrowLeft = new(352, 495, 12, 11);
        public static readonly Rectangle ArrowRight = new(365, 495, 12, 11);
        public static readonly Rectangle ScrollUp = new(421, 459, 11, 12);
        public static readonly Rectangle ScrollDown = new(421, 472, 11, 12);
        public static readonly Rectangle ScrollThumb = new(435, 463, 6, 10);

        public static readonly Color Highlight = new(255, 210, 132);
        public static readonly Color Disabled = new(150, 130, 110);

        /// <summary>Row labels use the game's dialogue font, a bit smaller (like the vanilla options page).</summary>
        public const float LabelScale = 0.8f;
        /// <summary>The smallest a long row label is drawn before it's cut.</summary>
        public const float SmallLabelScale = 0.58f;

        public static Texture2D? Icon(string name) => ModEntry.Instance.Icons.TryGetValue(name, out var t) ? t : null;

        public static void Panel(SpriteBatch b, Rectangle r, Color? tint = null)
            => IClickableMenu.drawTextureBox(b, Game1.mouseCursors, PanelBox, r.X, r.Y, r.Width, r.Height, tint ?? Color.White, 4f, false, -1f);

        public static void Fill(SpriteBatch b, Rectangle r, Color c) => b.Draw(Game1.staminaRect, r, c);

        public static Vector2 Measure(string text, SpriteFont? font = null) => (font ?? Game1.smallFont).MeasureString(text);

        public static void Text(SpriteBatch b, string text, int x, int y, Color? color = null, SpriteFont? font = null)
            => Utility.drawTextWithShadow(b, Tr.T(text), font ?? Game1.smallFont, new Vector2(x, y), color ?? Game1.textColor);

        /// <summary>Draw text vertically centred in a rectangle, at its left edge plus an offset.</summary>
        public static void TextMid(SpriteBatch b, string text, Rectangle r, int dx, Color? color = null, SpriteFont? font = null)
        {
            text = Tr.T(text);
            var size = Measure(text, font);
            Text(b, text, r.X + dx, r.Y + (int)((r.Height - size.Y) / 2) + 2, color, font);
        }

        /// <summary>Shorten text with "..." until it fits the width.</summary>
        public static string Fit(string text, int width, SpriteFont? font = null, float scale = 1f)
        {
            text = Tr.T(text);
            if (Measure(text, font).X * scale <= width)
                return text;
            while (text.Length > 1 && Measure(text + "...", font).X * scale > width)
                text = text[..^1];
            return text.TrimEnd() + "...";
        }

        /// <summary>A row label: dialogue font, fitted to the width, vertically centred.</summary>
        public static void Label(SpriteBatch b, string text, Rectangle r, int dx, int maxWidth, Color? color = null)
        {
            text = Tr.T(text);
            float wide = Measure(text, Game1.dialogueFont).X, scale = LabelScale;
            if (wide * scale > maxWidth) // a long name gets smaller letters first, and is only cut when that's not enough
                scale = System.Math.Max(SmallLabelScale, maxWidth / wide);
            text = Fit(text, maxWidth + 1, Game1.dialogueFont, scale);
            float h = Game1.dialogueFont.MeasureString("Ay").Y * scale;
            Utility.drawTextWithShadow(b, text, Game1.dialogueFont, new Vector2(r.X + dx, r.Y + (r.Height - h) / 2 + 2), color ?? Game1.textColor, scale);
        }

        public static int ButtonWidth(string text) => (int)Measure(Tr.T(text)).X + 32;

        public static void Button(SpriteBatch b, Rectangle r, string text, bool hovered, bool enabled = true, bool active = false, string? icon = null)
        {
            Color tint = !enabled ? Color.Gray : active ? new Color(170, 230, 140) : hovered ? Color.Wheat : Color.White;
            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, ButtonBox, r.X, r.Y, r.Width, r.Height, tint, 4f, false, -1f);
            int left = r.X;
            int width = r.Width;
            if (icon != null && (Icon(icon) != null || icon.StartsWith("portrait:") || icon.StartsWith("item:")))
            {
                IconAt(b, icon, r.X + 10, r.Center.Y - 16, 32, enabled ? null : Color.Gray);
                left += 40;
                width -= 40;
            }
            text = Fit(Tr.T(text), width - 20);
            var size = Measure(text);
            Text(b, text, left + (int)((width - size.X) / 2), r.Y + (int)((r.Height - size.Y) / 2) + 2, enabled ? Game1.textColor : Disabled);
        }

        public static void Sprite(SpriteBatch b, Rectangle source, int x, int y, float scale = 4f, Color? tint = null, Texture2D? texture = null)
            => b.Draw(texture ?? Game1.mouseCursors, new Vector2(x, y), source, tint ?? Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);

        /// <summary>Draw one of our icons at a pixel size (48 = full, 32 or less uses the small cut).</summary>
        public static void IconAt(SpriteBatch b, string name, int x, int y, int size = 48, Color? tint = null)
        {
            if (GameIcons.TryDraw(b, name, new Rectangle(x, y, size, size), tint ?? Color.White))
                return;
            var tex = (size <= 32 ? Icon(name + "_s") : null) ?? Icon(name);
            if (tex != null)
                b.Draw(tex, new Rectangle(x, y, size, size), null, tint ?? Color.White, 0f, Vector2.Zero, SpriteEffects.None, 1f);
        }

        public static bool IsHost => !Context.IsMultiplayer || Context.IsMainPlayer;
    }
}
