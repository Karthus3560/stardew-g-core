using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace ValleyTools.Framework
{
    /// <summary>
    /// Icons that exist in the game are drawn from the game's own sprites (read from the player's game at runtime),
    /// so they look exactly like they do in game. Everything else falls back to our assets/ pngs.
    /// </summary>
    internal static class GameIcons
    {
        /// <summary>Our icon name to a qualified item id whose sprite replaces it.</summary>
        private static readonly Dictionary<string, string> Items = new()
        {
        };

        /// <summary>In-game Junimo colours (green first, like the Community Center ones).</summary>
        private static readonly Color JunimoGreen = new(150, 230, 120);
        private static readonly Color JunimoYellow = new(255, 222, 130);
        private static readonly Color JunimoBlue = new(150, 205, 255);

        private static readonly HashSet<string> Failed = new();
        private static readonly Dictionary<string, (Texture2D Texture, int Tick)> Portraits = new();

        /// <summary>Draw <paramref name="name"/> from the game's sprites into the square. False if it isn't a game icon.</summary>
        public static bool TryDraw(SpriteBatch b, string name, Rectangle box, Color tint)
        {
            if (Failed.Contains(name))
                return false;
            try
            {
                if (name.StartsWith("portrait:", StringComparison.Ordinal))
                    return DrawPortrait(b, name["portrait:".Length..], box, tint);
                if (name.StartsWith("item:", StringComparison.Ordinal))
                {
                    // "item:(O)194": any item's own sprite (recipe rows, animal produce...)
                    var item = ItemRegistry.GetData(name["item:".Length..]);
                    if (item == null)
                        return false;
                    Fit(b, item.GetTexture(), item.GetSourceRect(), box, Multiply(tint, ClothingColour(item.QualifiedItemId)));
                    return true;
                }
                if (Items.TryGetValue(name, out string? id) && StardewModdingAPI.Context.IsGameLaunched)
                {
                    var data = ItemRegistry.GetData(id);
                    if (data == null)
                    {
                        Failed.Add(name);
                        return false;
                    }
                    Fit(b, data.GetTexture(), data.GetSourceRect(), box, tint);
                    return true;
                }
            }
            catch
            {
                Failed.Add(name); // missing texture etc.: use our png from now on
            }
            return false;
        }

        /// <summary>Pants are stored grey and dyed when drawn: use the colour the game gives a new pair.</summary>
        private static Color ClothingColour(string qualifiedId)
        {
            if (!qualifiedId.StartsWith("(P)", StringComparison.Ordinal))
                return Color.White;
            if (!PantsColours.TryGetValue(qualifiedId, out var colour))
            {
                colour = Color.White;
                if (DataLoader.Pants(Game1.content).TryGetValue(qualifiedId[3..], out var data))
                    colour = Utility.StringToColor(data.DefaultColor) ?? Color.White;
                PantsColours[qualifiedId] = colour;
            }
            return colour;
        }

        private static readonly Dictionary<string, Color> PantsColours = new();

        private static Color Multiply(Color a, Color b) => new(a.R * b.R / 255, a.G * b.G / 255, a.B * b.B / 255, a.A * b.A / 255);

        /// <summary>The idle Junimo frame (Characters/Junimo, frame 8), feet at <paramref name="feet"/>.</summary>
        private static void DrawJunimo(SpriteBatch b, Vector2 feet, float scale, Color color, bool flip = false)
        {
            var tex = Game1.content.Load<Texture2D>("Characters\\Junimo");
            int cols = Math.Max(1, tex.Width / 16);
            var src = new Rectangle(8 % cols * 16, 8 / cols * 16, 16, 16);
            b.Draw(tex, feet, src, color, 0f, new Vector2(8, 16), scale, flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 1f);
        }

        /// <summary>A villager's neutral portrait (the first 64x64 frame), as the game's dialogue box shows it.</summary>
        private static bool DrawPortrait(SpriteBatch b, string npcName, Rectangle box, Color tint)
        {
            if (!Portraits.TryGetValue(npcName, out var cached) || Game1.ticks - cached.Tick > 600 || cached.Texture.IsDisposed)
            {
                var npc = Game1.getCharacterFromName(npcName);
                Texture2D? tex = null;
                try
                {
                    tex = npc?.Portrait;
                    // not a villager: a portrait image (a shop owner's custom portrait, for example)
                    if (tex == null && npc == null && (npcName.Contains('/') || npcName.Contains('\\')) && Game1.content.DoesAssetExist<Texture2D>(npcName))
                        tex = Game1.content.Load<Texture2D>(npcName);
                }
                catch
                {
                    // some NPCs have no portrait
                }
                if (tex == null)
                    return false;
                cached = (tex, Game1.ticks);
                Portraits[npcName] = cached;
            }
            b.Draw(cached.Texture, box, new Rectangle(0, 0, 64, 64), tint);
            return true;
        }

        /// <summary>Scale a sprite to fit the box, keeping its shape, centred.</summary>
        private static void Fit(SpriteBatch b, Texture2D tex, Rectangle src, Rectangle box, Color tint)
        {
            float scale = Math.Min(box.Width / (float)src.Width, box.Height / (float)src.Height);
            var size = new Vector2(src.Width, src.Height) * scale;
            var pos = new Vector2(box.X + (box.Width - size.X) / 2f, box.Y + (box.Height - size.Y) / 2f);
            b.Draw(tex, pos, src, tint, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
        }
    }
}
