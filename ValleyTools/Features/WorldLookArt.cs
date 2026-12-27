using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// The tree themes' pictures, read when a tree first needs them. assets/trees/{theme}/ holds one file per tree:
    /// wild trees ("tree1_spring") have the game's 144x160 sheet, then 20 frames of 48x96, then 20 mossy frames if the tree has any;
    /// fruit trees ("apple") have their 432x80 row of the game's sheet, then 20 frames of 48x80 for each season.
    /// Every frame becomes a whole sheet laid out like the game's, so the game's own drawing code works on it unchanged.
    /// </summary>
    internal static class TreeArt
    {
        private const int Frames = 20, Cell = 48, WildW = 144, WildH = 160, WildTop = 96, FruitW = 432, FruitH = 720, FruitRow = 80;
        private static readonly string[] Folders = { "", "deepwood", "hollowmere", "honeywood", "lullaby", "otherworld", "windborne" };

        /// <summary>Sheet for saplings, stumps and falling trees: laid out just like the game's.</summary>
        public const int NotStanding = -1;
        /// <summary>Sheet for a full-grown tree that doesn't move.</summary>
        public const int Still = Frames;

        private static ModEntry Mod => ModEntry.Instance;

        /// <summary>Wild tree sheets by theme and the game's sheet name: [0] not standing, [1..20] the frames, [21] still. Null: this theme has no such sheet.</summary>
        private static readonly Dictionary<(int Theme, string Sheet), Lazy<Texture2D>[]?> wild = new();
        /// <summary>The fruit tree sheet with every picked look in its row: [0] not standing, [1..20] the frames, [21] still.</summary>
        private static Texture2D[]? fruit;
        private static bool fruitMoves;
        private static Dictionary<string, int>? speeds;

        /// <summary>Sheet names come with either slash ("TerrainFeatures\tree1_spring").</summary>
        public static bool SameName(string? a, string b) => a != null && a.Replace('/', '\\').Equals(b.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase);

        /// <summary>The animation frame for a tree here. Neighbours are a few frames apart, so a grove moves like wind passes through it.</summary>
        public static int Frame(int theme, int kind, Vector2 tile)
        {
            speeds ??= Mod.Helper.ModContent.Load<Dictionary<string, int>>("assets/trees/ticks.json");
            if (!speeds.TryGetValue(Folders[theme] + "/" + WorldLookModule.Kinds[kind].Key, out int ticks) || ticks < 1)
                ticks = 10;
            double now = (Game1.currentGameTime?.TotalGameTime.TotalMilliseconds ?? 0) * 60 / 1000 / ticks;
            return (int)(((long)now + (int)tile.X * 3 + (int)tile.Y * 5) % Frames + Frames) % Frames;
        }

        /// <summary>A wild tree's sheet for a frame, <see cref="Still"/> or <see cref="NotStanding"/>. Null when the theme doesn't have this sheet.</summary>
        public static Lazy<Texture2D>? Wild(int theme, string? textureName, int frame)
        {
            if (textureName == null)
                return null;
            string name = textureName[(textureName.LastIndexOfAny(new[] { '\\', '/' }) + 1)..].ToLowerInvariant();
            if (!wild.TryGetValue((theme, name), out var sheets))
                wild[(theme, name)] = sheets = LoadWild(theme, name);
            return sheets?[frame + 1];
        }

        private static IRawTextureData? Read(int theme, string file)
        {
            string path = $"assets/trees/{Folders[theme]}/{file}.png";
            return System.IO.File.Exists(System.IO.Path.Combine(Mod.Helper.DirectoryPath, path)) ? Mod.Helper.ModContent.Load<IRawTextureData>(path) : null;
        }

        private static void Copy(IRawTextureData from, int sx, int sy, Color[] to, int toWidth, int dx, int dy, int w, int h)
        {
            for (int y = 0; y < h; y++)
                Array.Copy(from.Data, (sy + y) * from.Width + sx, to, (dy + y) * toWidth + dx, w);
        }

        private static Texture2D Make(Color[] data, int w, int h)
        {
            var texture = new Texture2D(Game1.graphics.GraphicsDevice, w, h) { Name = "K4rthus.StardewGCore/tree" };
            texture.SetData(data);
            return texture;
        }

        private static Lazy<Texture2D>[]? LoadWild(int theme, string name)
        {
            // only the sheets we ship: a mod's or the green rain's sheet has no file and keeps its own look
            if (Read(theme, name) is not { } raw)
                return null;
            bool moss = raw.Height >= WildH + WildTop * 2;
            var sheets = new Lazy<Texture2D>[Frames + 2];
            var data = new Color[WildW * WildH];
            Copy(raw, 0, 0, data, WildW, 0, 0, WildW, WildH);
            for (int i = 0; i <= Frames; i++)
            {
                if (i > 0)
                {
                    Copy(raw, (i - 1) * Cell, WildH, data, WildW, 0, 0, Cell, WildTop);
                    Copy(raw, (i - 1) * Cell, WildH, data, WildW, Cell, 0, Cell, WildTop); // the game's picture for "has a seed"
                    Copy(raw, (i - 1) * Cell, moss ? WildH + WildTop : WildH, data, WildW, Cell * 2, 0, Cell, WildTop);
                }
                var texture = Make(data, WildW, WildH);
                sheets[i] = new Lazy<Texture2D>(texture);
                _ = sheets[i].Value;
            }
            sheets[Still + 1] = sheets[0];
            return sheets;
        }

        /// <summary>The fruit tree sheet for a frame, <see cref="Still"/> or <see cref="NotStanding"/>.</summary>
        public static Texture2D? Fruit(int[] picks, int frame)
        {
            bool moves = frame is >= 0 and < Frames;
            if (fruit == null || moves && !fruitMoves)
                MakeFruit(picks, moves);
            return fruit![frame + 1];
        }

        private static void MakeFruit(int[] picks, bool moves)
        {
            // A sapling may have been drawn this very frame with the sheets made so far: keep those and only add the moving ones.
            // Letting go of a sheet here would show it as a black box, since the game draws everything at the end of the frame.
            var rows = new List<(int Row, IRawTextureData Raw)>();
            for (int i = 0; i < picks.Length; i++)
                if (picks[i] != 0 && WorldLookModule.Kinds[i] is { Row: >= 0 } kind && Read(picks[i], kind.Key) is { } raw)
                    rows.Add((kind.Row, raw));
            var sheets = fruit ?? new Texture2D[Frames + 2];
            bool more = fruit != null;
            var data = new Color[FruitW * FruitH];
            foreach (var (row, raw) in rows)
                Copy(raw, 0, 0, data, FruitW, 0, row * FruitRow, FruitW, FruitRow);
            if (!more)
                sheets[0] = Make(data, FruitW, FruitH);
            // the game draws a standing tree's stump over the foot of its trunk, which shows as a line: our trees have their whole foot already
            for (int y = 0; y < FruitH; y++)
                Array.Clear(data, y * FruitW + 8 * Cell, Cell);
            if (!more)
                sheets[Still + 1] = Make(data, FruitW, FruitH);
            for (int i = 1; moves && i <= Frames; i++)
            {
                foreach (var (row, raw) in rows)
                    for (int season = 0; season < 4; season++)
                        Copy(raw, (i - 1) * Cell, FruitRow * (season + 1), data, FruitW, (4 + season) * Cell, row * FruitRow, Cell, FruitRow);
                sheets[i] = Make(data, FruitW, FruitH);
            }
            fruit = sheets;
            fruitMoves = moves;
            if (more)
                return;
            fruitSpots.Clear();
            foreach (var (row, raw) in rows)
                for (int season = 0; season < 4; season++)
                    fruitSpots[(row, season)] = FindSpots(raw, season == 3 ? 0 : season); // bare winter branches: where the leaves were
        }

        private static readonly Dictionary<(int Row, int Season), Point[]> fruitSpots = new();

        /// <summary>Where the game (first three) and "Fruit a tree can hold" (the rest) hang fruit, in the tree's own pixels.</summary>
        private static readonly Point[] UsualSpots =
        {
            new(4, 14), new(25, 3), new(18, 27), new(8, 26), new(33, 21), new(16, 10), new(2, 14), new(37, 7), new(21, 24), new(11, 2), new(28, 0), new(1, 24),
        };

        public static Point[] FruitSpots(int kind, int season)
            => fruitSpots.TryGetValue((WorldLookModule.Kinds[kind].Row, season), out var spots) ? spots : UsualSpots;

        /// <summary>The spots nearest to the usual ones where this tree really has leaves behind the fruit, a little apart from each other.</summary>
        private static Point[] FindSpots(IRawTextureData raw, int season)
        {
            const int size = 16, edge = 2; // a fruit fills about the middle 12 of its 16 pixels
            var sum = new int[Cell + 1, FruitRow + 1]; // solid pixels above and left of each point
            for (int y = 0; y < FruitRow; y++)
                for (int x = 0; x < Cell; x++)
                    sum[x + 1, y + 1] = sum[x, y + 1] + sum[x + 1, y] - sum[x, y] + (raw.Data[y * raw.Width + (4 + season) * Cell + x].A > 0 ? 1 : 0);
            int full = (size - edge * 2) * (size - edge * 2);
            var spots = new Point[UsualSpots.Length];
            for (int i = 0; i < spots.Length; i++)
            {
                float best = float.MaxValue;
                for (int y = 0; y <= FruitRow / 2; y++)
                    for (int x = 0; x <= Cell - size; x++)
                    {
                        int l = x + edge, t = y + edge, r = x + size - edge, d = y + size - edge;
                        int gaps = full - (sum[r, d] - sum[l, d] - sum[r, t] + sum[l, t]);
                        float score = Vector2.Distance(new(x, y), UsualSpots[i].ToVector2()) + gaps * 1.5f;
                        for (int k = 0; k < i; k++)
                            score += Math.Max(0, 11 - Vector2.Distance(new(x, y), spots[k].ToVector2())) * 3;
                        if (score < best)
                            (best, spots[i]) = (score, new Point(x, y));
                    }
            }
            return spots;
        }

        private static void DropFruit()
        {
            if (fruit != null)
                foreach (var texture in fruit)
                    texture?.Dispose();
            fruit = null;
        }

        /// <summary>Other looks were picked: let go of what no tree shows any more. Only between frames.</summary>
        public static void Changed(int[] picks)
        {
            DropFruit();
            var used = new HashSet<int>(picks);
            foreach (var key in new List<(int Theme, string Sheet)>(wild.Keys))
            {
                if (used.Contains(key.Theme))
                    continue;
                if (wild[key] is { } sheets)
                    foreach (var sheet in sheets)
                        sheet.Value.Dispose();
                wild.Remove(key);
            }
        }
    }
}
