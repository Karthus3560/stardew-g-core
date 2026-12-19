using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Characters;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// Water reflections and rain puddles.
    ///
    /// Reflections: you, villagers, pets, horses, farm animals and monsters near water show upside down in it,
    /// rippling with the surface. Before the world is drawn (when the game draws its lighting too) the characters near
    /// water are drawn into a buffer; when the water is drawn, each one is copied back mirrored at its feet, one thin
    /// row at a time, only where there's water (a lake, a river or a puddle). No shaders: plain sprite drawing.
    ///
    /// Puddles: when it rains, puddles gather on dirt and stone paths, grow through the first hours of rain and dry up
    /// the morning after. They take the sky's colour (grey-blue by day, warm at dusk, dark at night, white in a
    /// lightning flash), raindrops ring them with ripples, and walking through one splashes.
    /// </summary>
    internal sealed partial class SpecialsModule
    {
        private const string ReflectKey = "specials.reflections";
        private const string PuddleKey = "specials.puddles";
        private static readonly string[] ReflectChoices = { "Off", "Soft", "Clear" };
        private const int Px = 4; // one sprite pixel at the game's 4x zoom

        private static SpecialsModule? reflectModule;
        private static RenderTarget2D? reflectTarget;
        /// <summary>This frame's characters to mirror: their box in the buffer (screen space); the bottom is the feet line.</summary>
        private static readonly List<Rectangle> reflectAreas = new();
        private static bool reflectReady;

        private static int ReflectMode => Math.Clamp(Val(ReflectKey, 1), 0, 2);
        private static bool PuddlesOn => Val(PuddleKey, 1) != 0 && !leadPuddles;

        private void PatchReflections(Harmony harmony)
        {
            reflectModule = this;
            this.TryPatch(ReflectKey, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(Game1), nameof(Game1.DrawWorld)),
                    prefix: new HarmonyMethod(typeof(SpecialsModule), nameof(DrawWorld_ReflectPrefix)));
                harmony.Patch(AccessTools.Method(typeof(GameLocation), nameof(GameLocation.drawWater)),
                    postfix: new HarmonyMethod(typeof(SpecialsModule), nameof(DrawWater_ReflectPostfix)));
            });
        }

        /************ puddles ************/

        /// <summary>
        /// One puddle: an organic blob made of a few overlapping circles (a metaball field), in art pixels (4 screen
        /// pixels each, like the game's own sprites). The field is cut at four levels, so the same puddle grows from
        /// a small splotch to its full shape as the rain goes on, and shrinks back pixel by pixel as it dries.
        /// </summary>
        private sealed class Puddle
        {
            public int Left, Top;       // world pixels of the art grid's corner
            public int W, H;            // art pixels
            public float[] Field = Array.Empty<float>();
            public float Opacity;       // some puddles are deeper, some barely a wet patch
            public int Seed;
            public Vector2[] Tiles = Array.Empty<Vector2>();
            public float Splash;        // seconds until the next splash ring may start
            public readonly Texture2D?[] Tex = new Texture2D?[Stages];
            public readonly List<(int From, int To)>[]?[] Spans = new List<(int, int)>[]?[Stages];

            public float X => this.Left + this.W * Px / 2f;
            public float Y => this.Top + this.H * Px / 2f;
            public bool In(int stage, int ax, int ay) => ax >= 0 && ay >= 0 && ax < this.W && ay < this.H && this.Field[ay * this.W + ax] > Threshold[stage];
        }

        private const int Stages = 4;
        /// <summary>Field cut-off per stage: high = small splotch, low = full puddle.</summary>
        private static readonly float[] Threshold = { 3.2f, 2.0f, 1.4f, 1.0f };

        private sealed class Ripple
        {
            public Vector2 At;      // world pixels
            public float Age, Life, Size;
            public Puddle? In;
        }

        private sealed class Drop
        {
            public Vector2 At, Vel; // world pixels
            public float Life;
        }

        private static string puddleLocation = "";
        private static uint puddleDay = uint.MaxValue;
        private static readonly List<Puddle> puddles = new();
        private static readonly List<Ripple> ripples = new();
        private static readonly List<Drop> drops = new();
        private static readonly Random fx = new();
        private static float wetness;
        private static double lastPuddleTime;

        private static int Stage => wetness > 0.78f ? 3 : wetness > 0.52f ? 2 : wetness > 0.28f ? 1 : 0;

        /// <summary>How full the puddles are now: 0 none, 1 full. Fills during rain, dries the morning after.</summary>
        private static float PuddleTarget(GameLocation location)
        {
            if (!PuddlesOn || !location.IsOutdoors)
                return 0f;
            int minutes = Utility.ConvertTimeToMinutes(Game1.timeOfDay) - Utility.ConvertTimeToMinutes(600);
            if (location.IsRainingHere())
                return Math.Clamp(0.45f + minutes / 150f, 0f, 1f);
            if (Game1.wasRainingYesterday && location.GetSeason() != Season.Winter)
                return Math.Clamp(1f - minutes / 300f, 0f, 1f); // dry by 11am
            return 0f;
        }

        private static bool PuddleGround(GameLocation location, int x, int y)
        {
            if (location.doesTileHaveProperty(x, y, "Diggable", "Back") == null)
            {
                string? type = location.doesTileHaveProperty(x, y, "Type", "Back");
                if (type is not ("Dirt" or "Stone"))
                    return false;
            }
            if (location.isWaterTile(x, y) || location.map?.GetLayer("Buildings")?.Tiles[x, y] != null)
                return false;
            return location.isTilePassable(new Vector2(x, y));
        }

        private static void ClearPuddles()
        {
            foreach (var p in puddles)
                foreach (var t in p.Tex)
                    t?.Dispose();
            puddles.Clear();
            ripples.Clear();
            drops.Clear();
        }

        /// <summary>Where today's puddles lie and what shape they take: picked once a day, the same for everyone.</summary>
        private static void FindPuddles(GameLocation location)
        {
            if (puddleLocation == location.NameOrUniqueName && puddleDay == Game1.stats.DaysPlayed)
                return;
            puddleLocation = location.NameOrUniqueName;
            puddleDay = Game1.stats.DaysPlayed;
            ClearPuddles();
            var back = location.map?.GetLayer("Back");
            if (back == null)
                return;
            var covered = new HashSet<Point>();
            foreach (var feature in location.largeTerrainFeatures)
            {
                var box = feature.getBoundingBox();
                for (int cx = box.Left / 64 - 1; cx <= box.Right / 64 + 1; cx++)
                    for (int cy = box.Top / 64 - 2; cy <= box.Bottom / 64; cy++)
                        covered.Add(new Point(cx, cy)); // and the crown above it
            }
            var rng = new Random(unchecked((int)Game1.uniqueIDForThisGame + (int)Game1.stats.DaysPlayed * 7919 + location.NameOrUniqueName.GetHashCode()));
            var taken = new HashSet<Point>();
            for (int y = 1; y < back.LayerHeight - 2; y++)
            {
                for (int x = 1; x < back.LayerWidth - 2; x++)
                {
                    if (rng.NextDouble() >= 0.075 || taken.Contains(new Point(x, y)) || covered.Contains(new Point(x, y)) || !PuddleGround(location, x, y))
                        continue;

                    // how big: a splash, a puddle, or a big one over a few tiles (if the ground there is open)
                    double roll = rng.NextDouble();
                    int tw = 1, th = 1;
                    if (roll > 0.72 && PuddleGround(location, x + 1, y) && PuddleGround(location, x, y + 1) && PuddleGround(location, x + 1, y + 1))
                    {
                        tw = 2; th = 2;
                        if (rng.NextDouble() < 0.4 && PuddleGround(location, x + 2, y) && PuddleGround(location, x + 2, y + 1))
                            tw = 3;
                    }
                    else if (roll > 0.42 && PuddleGround(location, x + 1, y))
                        tw = 2;
                    bool free = true;
                    for (int dx = 0; dx < tw && free; dx++)
                        for (int dy = 0; dy < th && free; dy++)
                            free = !taken.Contains(new Point(x + dx, y + dy)) && !covered.Contains(new Point(x + dx, y + dy));
                    if (!free)
                        continue;

                    var p = MakePuddle(rng, x, y, tw, th);
                    if (p == null)
                        continue;
                    puddles.Add(p);
                    for (int dx = -1; dx <= tw; dx++)
                        for (int dy = -1; dy <= th; dy++)
                            taken.Add(new Point(x + dx, y + dy));
                }
            }
        }

        private static Puddle? MakePuddle(Random rng, int tx, int ty, int tw, int th)
        {
            // each tile is 16 art pixels; the blob keeps a pixel of room on each side for its wet rim
            int w = tw * 16, h = th * 16;
            var balls = new List<(float X, float Y, float R)>();
            int count = tw * th == 1 ? rng.Next(2, 4) : rng.Next(3, 4 + tw * th);
            float maxR = tw * th == 1 ? 4.5f : 6.5f;
            for (int i = 0; i < count; i++)
            {
                float r = 2.2f + (float)rng.NextDouble() * (maxR - 2.2f);
                // squash flat a little: puddles seen from above in this game are wider than tall
                balls.Add((r + 1.5f + (float)rng.NextDouble() * Math.Max(0.1f, w - 2 * r - 3), r * 0.8f + 1.5f + (float)rng.NextDouble() * Math.Max(0.1f, h - 1.6f * r - 3), r));
            }
            var field = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float f = 0;
                    foreach (var (bx, by, r) in balls)
                    {
                        float dx = x + 0.5f - bx, dy = (y + 0.5f - by) * 1.25f;
                        f += r * r / Math.Max(0.25f, dx * dx + dy * dy);
                    }
                    // keep the outermost pixel ring free for the rim
                    if (x == 0 || y == 0 || x == w - 1 || y == h - 1)
                        f = 0;
                    field[y * w + x] = f;
                }
            }
            var p = new Puddle
            {
                Left = tx * 64,
                Top = ty * 64,
                W = w,
                H = h,
                Field = field,
                Opacity = 0.6f + (float)rng.NextDouble() * 0.4f,
                Seed = rng.Next(),
            };
            var tiles = new List<Vector2>();
            for (int dx = 0; dx < tw; dx++)
                for (int dy = 0; dy < th; dy++)
                    tiles.Add(new Vector2(tx + dx, ty + dy));
            p.Tiles = tiles.ToArray();
            return SpansOf(p, 3).Any(r => r.Count > 0) ? p : null;
        }

        /// <summary>The puddle's row spans (art pixels) at a stage, worked out once.</summary>
        private static List<(int From, int To)>[] SpansOf(Puddle p, int stage)
        {
            if (p.Spans[stage] is { } done)
                return done;
            var rows = new List<(int, int)>[p.H];
            for (int y = 0; y < p.H; y++)
            {
                rows[y] = new List<(int, int)>();
                int start = -1;
                for (int x = 0; x <= p.W; x++)
                {
                    bool inside = x < p.W && p.In(stage, x, y);
                    if (inside && start < 0)
                        start = x;
                    else if (!inside && start >= 0)
                    {
                        rows[y].Add((start, x));
                        start = -1;
                    }
                }
            }
            return p.Spans[stage] = rows;
        }

        /// <summary>
        /// Bake the puddle's look at a stage into one small white texture of four layers side by side, tinted when
        /// drawn: the wet rim around it, the water, its deeper middle and the light catching its upper edge.
        /// </summary>
        private static Texture2D PuddleTexture(Puddle p, int stage)
        {
            if (p.Tex[stage] is { IsDisposed: false } done)
                return done;
            int w = p.W, h = p.H;
            var px = new Color[w * 4 * h];
            void Put(int layer, int x, int y, float a) => px[y * w * 4 + layer * w + x] = Color.White * a;
            var rng = new Random(p.Seed + stage);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool inside = p.In(stage, x, y);
                    if (!inside)
                    {
                        // damp ground: next to the water, and a little speckled further out
                        int near = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                                if ((dx != 0 || dy != 0) && p.In(stage, x + dx, y + dy))
                                    near++;
                        if (near > 0)
                            Put(0, x, y, near >= 3 ? 1f : 0.6f);
                        else if (p.Field[y * w + x] > Threshold[stage] * 0.55f && rng.NextDouble() < 0.35)
                            Put(0, x, y, 0.35f);
                        continue;
                    }
                    Put(1, x, y, 1f);
                    // deeper where it's far from the edge
                    bool deep = true;
                    for (int dy = -2; dy <= 2 && deep; dy++)
                        for (int dx = -2; dx <= 2 && deep; dx++)
                            if (Math.Abs(dx) + Math.Abs(dy) <= 3 && !p.In(stage, x + dx, y + dy))
                                deep = false;
                    if (deep)
                        Put(2, x, y, 1f);
                    // light along the top edge, and on the left of each row
                    if (!p.In(stage, x, y - 1) && x < w * 0.7f)
                        Put(3, x, y, 1f);
                    else if (!p.In(stage, x - 1, y) && !deep && rng.NextDouble() < 0.5)
                        Put(3, x, y, 0.5f);
                }
            }
            var tex = new Texture2D(Game1.graphics.GraphicsDevice, w * 4, h);
            tex.SetData(px);
            return p.Tex[stage] = tex;
        }

        private static bool PuddleBlocked(GameLocation location, Puddle p)
        {
            foreach (var tile in p.Tiles)
                if (location.objects.ContainsKey(tile) || location.terrainFeatures.ContainsKey(tile))
                    return true;
            return false;
        }

        /// <summary>Whether a world point is on the puddle's water now.</summary>
        private static bool OnPuddle(Puddle p, float worldX, float worldY)
            => p.In(Stage, (int)Math.Floor((worldX - p.Left) / Px), (int)Math.Floor((worldY - p.Top) / Px));

        private static bool InPuddle(GameLocation location, Vector2 world, out Puddle? found)
        {
            found = null;
            if (wetness <= 0.05f)
                return false;
            foreach (var p in puddles)
            {
                if (world.X < p.Left || world.Y < p.Top || world.X >= p.Left + p.W * Px || world.Y >= p.Top + p.H * Px)
                    continue;
                if (OnPuddle(p, world.X, world.Y) && !PuddleBlocked(location, p))
                {
                    found = p;
                    return true;
                }
            }
            return false;
        }

        /// <summary>The colour the sky gives the puddles now.</summary>
        private static Color SkyColour(GameLocation location)
        {
            int t = Game1.timeOfDay;
            Color day = new(92, 132, 186), dusk = new(196, 120, 110), night = new(30, 42, 92);
            Color c = t < 1700 ? day
                : t < 1830 ? Color.Lerp(day, dusk, (Utility.ConvertTimeToMinutes(t) - 1020) / 90f)
                : t < 2000 ? Color.Lerp(dusk, night, (Utility.ConvertTimeToMinutes(t) - 1110) / 90f)
                : night;
            if (Game1.flashAlpha > 0)
                c = Color.Lerp(c, Color.White, Math.Clamp(Game1.flashAlpha, 0, 1) * 0.8f);
            return c;
        }

        /// <summary>Rain rings, splashes and the puddles' own movement, once a frame.</summary>
        private static void UpdatePuddles(GameLocation location, float dt, Rectangle view)
        {
            bool raining = location.IsRainingHere();
            int stage = Stage;
            foreach (var p in puddles)
            {
                if (!view.Contains((int)p.X, (int)p.Y) || PuddleBlocked(location, p))
                    continue;
                // raindrops: bigger puddles catch more
                if (raining && fx.NextDouble() < dt * (0.5 + p.W * p.H / 300.0) * (Game1.IsLightningHere(location) ? 1.8 : 1.0))
                {
                    int ay = fx.Next(p.H), ax = fx.Next(p.W);
                    if (p.In(stage, ax, ay))
                        ripples.Add(new Ripple { At = new Vector2(p.Left + ax * Px + 2, p.Top + ay * Px + 2), Life = 0.5f + (float)fx.NextDouble() * 0.3f, Size = 8 + (float)fx.NextDouble() * 8, In = p });
                }
                if (p.Splash > 0)
                    p.Splash -= dt;
            }

            // feet in a puddle: a ring at each step, and a splash when someone runs through
            void Wade(Character who, bool loud)
            {
                var feet = new Vector2(who.GetBoundingBox().Center.X, who.GetBoundingBox().Bottom - 4);
                if (!who.isMoving() || !InPuddle(location, feet, out var p) || p == null || p.Splash > 0)
                    return;
                bool running = who is Farmer f && f.running;
                p.Splash = running ? 0.22f : 0.34f;
                ripples.Add(new Ripple { At = feet, Life = 0.9f, Size = running ? 26 : 20, In = p });
                int n = running ? 5 : 2;
                for (int i = 0; i < n; i++)
                    drops.Add(new Drop { At = feet, Vel = new Vector2((float)(fx.NextDouble() * 2 - 1) * 90, -110 - (float)fx.NextDouble() * 90), Life = 0.45f });
                if (loud && running && fx.NextDouble() < 0.5)
                    location.localSound("slosh");
            }
            foreach (var farmer in location.farmers)
                Wade(farmer, farmer.IsLocalPlayer);
            foreach (var npc in location.characters)
                Wade(npc, false);
            foreach (var animal in location.animals.Values)
                Wade(animal, false);

            for (int i = ripples.Count - 1; i >= 0; i--)
                if ((ripples[i].Age += dt) >= ripples[i].Life)
                    ripples.RemoveAt(i);
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var d = drops[i];
                d.Vel.Y += 520 * dt;
                d.At += d.Vel * dt;
                if ((d.Life -= dt) <= 0)
                    drops.RemoveAt(i);
            }
            if (ripples.Count > 400)
                ripples.RemoveRange(0, ripples.Count - 400);
        }

        private static void DrawPuddles(SpriteBatch b, GameLocation location, Rectangle view)
        {
            var sky = SkyColour(location);
            float fill = Math.Min(1f, wetness * 1.3f);
            int stage = Stage;
            float t = (float)Game1.currentGameTime.TotalGameTime.TotalSeconds;
            Color rim = new Color(40, 28, 18), deep = Color.Lerp(sky, Color.Black, 0.28f), shine = Color.Lerp(sky, Color.White, 0.6f);
            foreach (var p in puddles)
            {
                if (p.Left > view.Right || p.Top > view.Bottom || p.Left + p.W * Px < view.Left || p.Top + p.H * Px < view.Top || PuddleBlocked(location, p))
                    continue;
                var tex = PuddleTexture(p, stage);
                var at = Game1.GlobalToLocal(Game1.viewport, new Vector2(p.Left, p.Top));
                at = new Vector2((float)Math.Round(at.X), (float)Math.Round(at.Y));
                float a = p.Opacity * fill;
                // the light on the surface breathes a little
                float glint = 0.55f + 0.2f * (float)Math.Sin(t * 1.3f + p.Seed % 100);
                b.Draw(tex, at, new Rectangle(0, 0, p.W, p.H), rim * (0.42f * fill), 0f, Vector2.Zero, Px, SpriteEffects.None, 0f);
                b.Draw(tex, at, new Rectangle(p.W, 0, p.W, p.H), sky * (0.78f * a), 0f, Vector2.Zero, Px, SpriteEffects.None, 0f);
                b.Draw(tex, at, new Rectangle(p.W * 2, 0, p.W, p.H), deep * (0.45f * a), 0f, Vector2.Zero, Px, SpriteEffects.None, 0f);
                b.Draw(tex, at, new Rectangle(p.W * 3, 0, p.W, p.H), shine * (glint * a), 0f, Vector2.Zero, Px, SpriteEffects.None, 0f);
            }
        }

        private static void DrawRipplesAndDrops(SpriteBatch b, GameLocation location)
        {
            var px = Game1.staminaRect;
            var light = Color.Lerp(SkyColour(location), Color.White, 0.7f);
            foreach (var r in ripples)
            {
                float k = r.Age / r.Life;
                float rx = 2 + r.Size * k, ry = rx * 0.45f;
                float alpha = (1 - k) * 0.7f * Math.Max(wetness, 0.3f);
                int n = Math.Clamp((int)(rx * 0.9f), 6, 22);
                for (int i = 0; i < n; i++)
                {
                    double ang = i * Math.PI * 2 / n;
                    var w = new Vector2(r.At.X + (float)Math.Cos(ang) * rx, r.At.Y + (float)Math.Sin(ang) * ry);
                    if (r.In != null && !OnPuddle(r.In, w.X, w.Y))
                        continue;
                    w = new Vector2((float)Math.Floor(w.X / Px) * Px, (float)Math.Floor(w.Y / Px) * Px);
                    var s = Game1.GlobalToLocal(Game1.viewport, w);
                    b.Draw(px, new Rectangle((int)s.X, (int)s.Y, Px, Px), light * alpha);
                }
            }
            foreach (var d in drops)
            {
                var s = Game1.GlobalToLocal(Game1.viewport, new Vector2((float)Math.Floor(d.At.X / Px) * Px, (float)Math.Floor(d.At.Y / Px) * Px));
                b.Draw(px, new Rectangle((int)s.X, (int)s.Y, Px, Px), light * Math.Clamp(d.Life * 2.5f, 0, 0.9f));
            }
        }

        /************ reflections ************/

        /// <summary>Whether a tile is water the reflection may show on.</summary>
        private static bool ReflectWater(GameLocation location, int x, int y)
        {
            var water = location.waterTiles;
            return water != null && x >= 0 && y >= 0 && x < water.waterTiles.GetLength(0) && y < water.waterTiles.GetLength(1) && water[x, y];
        }

        /// <summary>A character is worth drawing if there's water (or a puddle) within a few tiles below its feet.</summary>
        private static bool NearWater(GameLocation location, Rectangle box)
        {
            int left = box.Left / 64 - 1, right = box.Right / 64 + 1, top = box.Bottom / 64, bottom = top + 3;
            for (int x = left; x <= right; x++)
                for (int y = top; y <= bottom; y++)
                    if (!leadReflections && ReflectWater(location, x, y))
                        return true;
            if (wetness > 0.05f && puddleLocation == location.NameOrUniqueName)
            {
                foreach (var p in puddles)
                    if (p.Left + p.W * Px > box.Left - 32 && p.Left < box.Right + 32 && p.Top + p.H * Px > box.Bottom - 8 && p.Top < box.Bottom + 200)
                        return true;
            }
            return false;
        }

        private static void DrawWorld_ReflectPrefix(RenderTarget2D target_screen)
        {
            reflectReady = false;
            reflectAreas.Clear();
            if (reflectModule == null || !Context.IsWorldReady || Game1.currentLocation is not { } location || Game1.eventUp && Game1.CurrentEvent?.isFestival == true)
                return;
            Guard(reflectModule, ReflectKey, () =>
            {
                // puddles: today's spots, how full they are, and their movement
                double now = Game1.currentGameTime.TotalGameTime.TotalSeconds;
                float dt = (float)Math.Clamp(now - lastPuddleTime, 0, 0.1);
                lastPuddleTime = now;
                float target = PuddleTarget(location);
                if (target > 0 || wetness > 0)
                {
                    FindPuddles(location);
                    wetness += Math.Clamp(target - wetness, -dt * 0.2f, dt * 0.2f);
                    if (puddleLocation != location.NameOrUniqueName)
                        wetness = target;
                }
                var view = new Rectangle(Game1.viewport.X - 128, Game1.viewport.Y - 128, Game1.viewport.Width + 256, Game1.viewport.Height + 256);
                if (wetness > 0 && puddles.Count > 0 && !Game1.paused && !Game1.HostPaused)
                    UpdatePuddles(location, dt, view);

                if (ReflectMode == 0 || ((location.waterTiles == null || leadReflections) && (wetness <= 0.05f || puddles.Count == 0)))
                    return;

                // who stands near water on screen
                var drawers = new List<(Character Who, Rectangle Box)>();
                void Consider(Character? c)
                {
                    if (c == null || c is NPC { IsInvisible: true } || c is Farmer { hidden.Value: true })
                        return;
                    var box = c.GetBoundingBox();
                    if (view.Intersects(box) && NearWater(location, box))
                        drawers.Add((c, box));
                }
                foreach (var farmer in location.farmers)
                    Consider(farmer);
                foreach (var npc in location.characters)
                    Consider(npc);
                foreach (var animal in location.animals.Values)
                    Consider(animal);
                if (drawers.Count == 0)
                    return;

                var device = Game1.graphics.GraphicsDevice;
                int w = target_screen?.Width ?? device.PresentationParameters.BackBufferWidth;
                int h = target_screen?.Height ?? device.PresentationParameters.BackBufferHeight;
                if (reflectTarget == null || reflectTarget.IsDisposed || reflectTarget.Width != w || reflectTarget.Height != h)
                {
                    reflectTarget?.Dispose();
                    reflectTarget = new RenderTarget2D(device, w, h, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
                }

                // the same moment the game draws its lightmap: nothing of the world is on screen yet
                var previous = device.GetRenderTargets();
                device.SetRenderTarget(reflectTarget);
                device.Clear(Color.Transparent);
                var b = Game1.spriteBatch;
                b.Begin(SpriteSortMode.FrontToBack, BlendState.AlphaBlend, SamplerState.PointClamp);
                try
                {
                    foreach (var (who, box) in drawers)
                    {
                        if (who is Farmer farmer)
                            farmer.draw(b);
                        else if (who is FarmAnimal animal)
                            animal.draw(b);
                        else
                            who.draw(b);
                        var feet = Game1.GlobalToLocal(Game1.viewport, new Vector2(box.Center.X, box.Bottom));
                        int width = Math.Max(128, box.Width + 64), height = Math.Max(192, box.Height + 160);
                        reflectAreas.Add(new Rectangle((int)feet.X - width / 2, (int)feet.Y - height, width, height));
                    }
                }
                finally
                {
                    b.End();
                    device.SetRenderTargets(previous);
                }
                reflectReady = true;
            });
        }

        private static void DrawWater_ReflectPostfix(GameLocation __instance, SpriteBatch b)
        {
            if (reflectModule == null || __instance != Game1.currentLocation)
                return;
            Guard(reflectModule, ReflectKey, () =>
            {
                bool showPuddles = wetness > 0.02f && puddles.Count > 0 && puddleLocation == __instance.NameOrUniqueName;
                var view = new Rectangle(Game1.viewport.X - 64, Game1.viewport.Y - 64, Game1.viewport.Width + 128, Game1.viewport.Height + 128);
                if (showPuddles)
                    DrawPuddles(b, __instance, view);

                if (reflectReady && reflectTarget != null)
                {
                    float t = (float)Game1.currentGameTime.TotalGameTime.TotalSeconds;
                    float alpha = ReflectMode == 2 ? 0.78f : 0.52f;
                    var water = new Color(170, 200, 228) * alpha;   // a little blue: seen through the water
                    var puddle = new Color(200, 210, 225) * alpha;  // puddles are clearer, like a mirror
                    var spans = new List<(int From, int To, bool Puddle)>();
                    foreach (var area in reflectAreas)
                    {
                        int feetY = area.Bottom;
                        for (int k = 0; k * Px < area.Height; k++)
                        {
                            int destY = feetY + k * Px;
                            int srcY = feetY - (k + 1) * Px;
                            if (srcY < area.Top)
                                break;
                            float fade = 1f - 0.65f * k * Px / area.Height;
                            int worldY = destY + Game1.viewport.Y;

                            spans.Clear();
                            // water tiles along this row
                            if (__instance.waterTiles != null && !leadReflections)
                            {
                                int tileY = worldY / 64;
                                int x = area.Left;
                                while (x < area.Right)
                                {
                                    int tileX = (int)Math.Floor((x + Game1.viewport.X) / 64f);
                                    int edge = Math.Max(x + 1, Math.Min(area.Right, (tileX + 1) * 64 - Game1.viewport.X));
                                    if (ReflectWater(__instance, tileX, tileY))
                                        spans.Add((x, edge, false));
                                    x = edge;
                                }
                            }
                            // puddles along this row
                            if (showPuddles)
                            {
                                int stage = Stage;
                                foreach (var p in puddles)
                                {
                                    int ay = (int)Math.Floor((worldY - p.Top) / (float)Px);
                                    if (ay < 0 || ay >= p.H || p.Left - Game1.viewport.X > area.Right || p.Left + p.W * Px - Game1.viewport.X < area.Left)
                                        continue;
                                    foreach (var (sf, st) in SpansOf(p, stage)[ay])
                                    {
                                        int from = Math.Max(p.Left + sf * Px - Game1.viewport.X, area.Left);
                                        int to = Math.Min(p.Left + st * Px - Game1.viewport.X, area.Right);
                                        if (to > from && !PuddleBlocked(__instance, p))
                                            spans.Add((from, to, true));
                                    }
                                }
                            }
                            foreach (var (from, to, isPuddle) in spans)
                            {
                                // water ripples the image; a puddle only quivers when rain hits it
                                float wave = isPuddle
                                    ? (__instance.IsRainingHere() ? (float)Math.Sin(t * 9f + destY * 0.3f) * 1.2f : 0f)
                                    : (float)Math.Sin(t * 2.2f + destY * 0.09f) * 2.5f;
                                var src = new Rectangle(from, srcY, to - from, Px);
                                b.Draw(reflectTarget, new Vector2(from + wave, destY), src, (isPuddle ? puddle : water) * fade * (isPuddle ? Math.Min(1f, wetness * 1.8f) : 1f), 0f, Vector2.Zero, 1f, SpriteEffects.FlipVertically, 0f);
                            }
                        }
                    }
                }

                if (showPuddles)
                    DrawRipplesAndDrops(b, __instance);
            });
        }

        private IEnumerable<MenuOption> ReflectionRows()
        {
            yield return new ChoiceOption(ReflectKey, "Water reflections", ReflectChoices, () => ReflectMode, v => Set(ReflectKey, v))
            {
                Description = "You, villagers, pets, horses, farm animals and monsters show upside down in nearby water and rain puddles, rippling with the surface. Soft is faint, Clear is stronger.",
                Keywords = "water reflection reflect mirror lake river pond ripple graphics",
                Icon = "reflections",
                Available = () => this.IsPatched(ReflectKey) && !(leadReflections && leadPuddles),
            };
            yield return new ToggleOption(PuddleKey, "Rain puddles", () => Val(PuddleKey, 1) != 0, v => Set(PuddleKey, v ? 1 : 0))
            {
                Description = "When it rains, puddles gather on dirt and stone paths and dry up the morning after. They take the sky's colour, raindrops ring them with ripples, you splash through them, and they show reflections.",
                Keywords = "rain puddle puddles water wet weather splash reflection",
                Icon = "puddles",
                Available = () => this.IsPatched(ReflectKey) && !leadPuddles,
            };
        }
    }
}
