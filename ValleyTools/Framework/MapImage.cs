using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace ValleyTools.Framework
{
    /// <summary>Draws a whole location from the game's own tilesheets into a texture (used by Teleport and the farm planner).</summary>
    internal static class MapImage
    {
        private static readonly Dictionary<string, Texture2D?> Sheets = new();

        private static Texture2D? Sheet(xTile.Tiles.TileSheet sheet)
        {
            string source = sheet.ImageSource ?? "";
            if (Sheets.TryGetValue(source, out var cached) && cached is not { IsDisposed: true })
                return cached;
            Texture2D? texture = null;
            foreach (string path in new[] { source, "Maps/" + source })
            {
                try
                {
                    texture = Game1.content.Load<Texture2D>(path.Replace('\\', '/').Replace(".png", ""));
                    break;
                }
                catch
                {
                    // try the next form of the path
                }
            }
            Sheets[source] = texture;
            return texture;
        }

        /// <summary>Render <paramref name="loc"/> no bigger than maxW x maxH pixels. <paramref name="cell"/> is the size of one tile
        /// in the image. Null if it can't be drawn (the caller logs).</summary>
        public static RenderTarget2D? Render(GameLocation loc, int maxW, int maxH, out float cell, out int tilesWide, out int tilesHigh)
        {
            cell = 0;
            tilesWide = tilesHigh = 0;
            var device = Game1.graphics.GraphicsDevice;
            var previous = device.GetRenderTargets();
            RenderTarget2D? image = null;
            try
            {
                var map = loc.Map;
                var back = map.GetLayer("Back");
                int tw = back.LayerWidth, th = back.LayerHeight;
                tilesWide = tw;
                tilesHigh = th;
                float scale = Math.Min(1f, Math.Min(maxW / (tw * 16f), maxH / (th * 16f)));
                cell = 16f * scale;
                int w = Math.Max(1, (int)(tw * cell)), h = Math.Max(1, (int)(th * cell));

                image = new RenderTarget2D(device, w, h);
                device.SetRenderTarget(image);
                device.Clear(Color.Transparent);
                using var batch = new SpriteBatch(device);
                batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
                foreach (string layerId in new[] { "Back", "Buildings", "Front", "AlwaysFront" })
                {
                    var layer = map.GetLayer(layerId);
                    if (layer == null)
                        continue;
                    for (int x = 0; x < layer.LayerWidth; x++)
                    {
                        for (int y = 0; y < layer.LayerHeight; y++)
                        {
                            var tile = layer.Tiles[x, y];
                            if (tile?.TileSheet == null)
                                continue;
                            var texture = Sheet(tile.TileSheet);
                            if (texture == null)
                                continue;
                            var src = tile.TileSheet.GetTileImageBounds(tile.TileIndex);
                            int x0 = (int)(x * cell), y0 = (int)(y * cell);
                            var dest = new Rectangle(x0, y0, Math.Max(1, (int)((x + 1) * cell) - x0), Math.Max(1, (int)((y + 1) * cell) - y0));
                            batch.Draw(texture, dest, new Rectangle(src.X, src.Y, src.Width, src.Height), Color.White);
                        }
                    }
                }
                batch.End();
                return image;
            }
            catch
            {
                image?.Dispose();
                throw;
            }
            finally
            {
                if (previous.Length == 0)
                    device.SetRenderTarget(null);
                else
                    device.SetRenderTargets(previous);
            }
        }
    }
}
