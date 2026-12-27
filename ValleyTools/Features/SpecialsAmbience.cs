using System;
using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.TerrainFeatures;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// A living world: wind gusts that sway grass, crops, bushes and trees; seasonal leaves, petals, pollen and snow motes
    /// drifting on the wind; sun rays on clear days; fireflies on summer nights; and fruit trees that sometimes drop a
    /// fruit in a gust. Everything but the dropped fruit is only drawn on your screen.
    /// </summary>
    internal sealed partial class SpecialsModule
    {
        private const string WindKey = "specials.wind";
        private const string SeasonFxKey = "specials.seasonfx";
        private const string RaysKey = "specials.sunrays";
        private const string FliesKey = "specials.fireflies";
        private const string FruitFallKey = "specials.fruitfall";

        private static readonly string[] WindChoices = { "Off", "Calm", "Gentle", "Breezy", "Windy", "Stormy" };
        private static readonly float[] WindPower = { 0f, 0.35f, 0.6f, 1f, 1.45f, 2f };

        private static int WindLevel => Math.Clamp(Val(WindKey, 2), 0, WindChoices.Length - 1);
        private static bool SeasonFxOn => Val(SeasonFxKey, 1) != 0 && !leadPetals;
        private static bool RaysOn => Val(RaysKey, 1) != 0 && !leadRays;
        private static bool FliesOn => Val(FliesKey, 1) != 0 && !leadFlies;
        private static bool FruitFallOn => Val(FruitFallKey, 1) != 0;

        private static readonly Random Rng = new();
        private static float R(float min, float max) => min + (float)Rng.NextDouble() * (max - min);

        /************ wind ************/

        private sealed class Gust
        {
            public float Front;
            public int Dir;
            public float Speed;
            public float Strength;
            public bool PassedPlayer;
        }

        private static Gust? gust;
        private static int gustTimer = 120;
        private static int windDir = 1;
        private static float windNow;
        private static readonly HashSet<string> fruitDropped = new();

        private static readonly AccessTools.FieldRef<Grass, float> GrassMaxShake = AccessTools.FieldRefAccess<Grass, float>("maxShake");
        private static readonly Action<Grass, float, float, bool> GrassShake = AccessTools.MethodDelegate<Action<Grass, float, float, bool>>(AccessTools.Method(typeof(Grass), "shake"));
        private static readonly AccessTools.FieldRef<Bush, float> BushMaxShake = AccessTools.FieldRefAccess<Bush, float>("maxShake");
        private static readonly AccessTools.FieldRef<Bush, bool> BushShakeLeft = AccessTools.FieldRefAccess<Bush, bool>("shakeLeft");

        /// <summary>Whether this place gets weather effects at all (outdoors, and not the desert, volcano or mines).</summary>
        private static bool AliveHere(GameLocation? loc)
            => loc != null && loc.IsOutdoors && !(loc.Name is "Desert" or "SkullCave" or "Caldera" or "SandyHouse") && !loc.Name.StartsWith("Volcano") && loc is not StardewValley.Locations.MineShaft;

        /// <summary>How windy it is here and now, 0 to about 3.</summary>
        private static float WindStrength(GameLocation loc)
        {
            int level = WindLevel;
            if (level == 0 || !AliveHere(loc))
                return 0f;
            float s = WindPower[level];
            s *= loc.GetSeason() switch
            {
                Season.Spring => 0.85f,
                Season.Summer => 0.65f,
                Season.Fall => 1f,
                _ => 0.8f,
            };
            if (Game1.isDebrisWeather)
                s *= 1.6f;
            else if (Game1.IsLightningHere(loc))
                s *= 1.5f;
            else if (Game1.IsRainingHere(loc))
                s *= 1.2f;
            return s;
        }

        private static void UpdateWind(GameLocation loc)
        {
            float s = WindStrength(loc);
            float target = s * (gust != null ? 0.9f + gust.Strength : 0.35f);
            windNow += (target - windNow) * 0.02f;
            if (s <= 0f)
            {
                gust = null;
                return;
            }

            if (gust == null && --gustTimer <= 0)
            {
                if (Rng.NextDouble() < 0.08)
                    windDir = -windDir;
                var view = Game1.viewport;
                gust = new Gust
                {
                    Dir = windDir,
                    Front = windDir > 0 ? view.X - 128 : view.X + view.Width + 128,
                    Speed = R(7f, 12f) * (0.85f + 0.2f * s),
                    Strength = s * R(0.6f, 1.15f),
                };
                gustTimer = (int)(R(300f, 720f) / Math.Max(0.5f, s));
            }
            if (gust == null)
                return;

            float before = gust.Front;
            gust.Front += gust.Dir * gust.Speed;
            float lo = Math.Min(before, gust.Front), hi = Math.Max(before, gust.Front);
            var v = Game1.viewport;
            int firstCol = (int)Math.Floor(lo / 64f), lastCol = (int)Math.Floor(hi / 64f);
            int top = v.Y / 64 - 2, bottom = (v.Y + v.Height) / 64 + 6;
            if (lastCol - firstCol <= 2)
            {
                for (int x = firstCol; x <= lastCol; x++)
                {
                    for (int y = top; y <= bottom; y++)
                    {
                        if (loc.terrainFeatures.TryGetValue(new Vector2(x, y), out var feature))
                            Sway(loc, feature, gust);
                    }
                }
                foreach (var feature in loc.largeTerrainFeatures)
                {
                    if (feature is Bush bush)
                    {
                        float bx = bush.Tile.X * 64f + 32f;
                        if (bx >= lo && bx < hi)
                            Sway(loc, bush, gust);
                    }
                }
            }

            // a rustle as it passes you
            float px = Game1.player.StandingPixel.X;
            if (!gust.PassedPlayer && px >= lo && px < hi)
            {
                gust.PassedPlayer = true;
                if (gust.Strength > 0.55f && Rng.NextDouble() < 0.3)
                    Game1.playSound("leafrustle");
            }

            if ((gust.Dir > 0 && gust.Front > v.X + v.Width + 256) || (gust.Dir < 0 && gust.Front < v.X - 256))
                gust = null;
        }

        private static void Sway(GameLocation loc, TerrainFeature feature, Gust g)
        {
            bool left = g.Dir < 0;
            float s = Math.Min(2.4f, g.Strength);
            if (leadWind)
            {
                // Radiance sways the plants; the gust still knocks fruit down
                if (feature is FruitTree laden && !laden.stump.Value && !laden.falling.Value)
                    MaybeDropFruit(loc, laden, g);
                return;
            }
            switch (feature)
            {
                case Grass grass when GrassMaxShake(grass) == 0f:
                    GrassShake(grass, MathF.PI / 8f * s * R(0.35f, 0.7f), MathF.PI / 80f * R(0.8f, 1.2f), left);
                    break;
                case HoeDirt dirt when dirt.crop != null && dirt.getMaxShake() == 0f:
                    dirt.shake(MathF.PI / 8f * s * R(0.22f, 0.45f), MathF.PI / 80f, left);
                    break;
                case Tree tree when tree.maxShake == 0f && !tree.stump.Value && !tree.falling.Value && tree.growthStage.Value >= 1:
                    tree.maxShake = (tree.growthStage.Value >= 5 ? MathF.PI / 200f : MathF.PI / 90f) * s * R(0.7f, 1.2f);
                    if (Context.IsMainPlayer)
                        tree.shakeLeft.Value = left;
                    tree.NeedsUpdate = true;
                    if (tree.growthStage.Value >= 5 && SeasonFxOn)
                        CanopyBurst(loc, tree.Tile, (int)(s * R(1f, 4f)));
                    break;
                case FruitTree fruit when fruit.maxShake == 0f && !fruit.stump.Value && !fruit.falling.Value:
                    fruit.maxShake = (fruit.growthStage.Value >= 4 ? MathF.PI / 200f : MathF.PI / 90f) * s * R(0.7f, 1.2f);
                    if (Context.IsMainPlayer)
                        fruit.shakeLeft.Value = left;
                    fruit.NeedsUpdate = true;
                    if (fruit.growthStage.Value >= 4 && SeasonFxOn)
                        CanopyBurst(loc, fruit.Tile, (int)(s * R(0f, 2.5f)));
                    MaybeDropFruit(loc, fruit, g);
                    break;
                case Bush bush when BushMaxShake(bush) == 0f && bush.size.Value != Bush.walnutBush:
                    BushMaxShake(bush) = MathF.PI / 170f * s * R(0.7f, 1.2f);
                    BushShakeLeft(bush) = left;
                    bush.NeedsUpdate = true;
                    break;
            }
        }

        /// <summary>Now and then a gust knocks one ripe fruit off a fruit tree (once per tree a day).</summary>
        private static void MaybeDropFruit(GameLocation loc, FruitTree tree, Gust g)
        {
            if (!FruitFallOn || !Context.IsMainPlayer || tree.fruit.Count == 0 || Rng.NextDouble() > 0.06 * Math.Min(1.5f, g.Strength))
                return;
            string key = $"{loc.NameOrUniqueName}:{tree.Tile.X},{tree.Tile.Y}";
            if (!fruitDropped.Add(key))
                return;
            var item = tree.fruit[tree.fruit.Count - 1];
            tree.fruit.RemoveAt(tree.fruit.Count - 1);
            var from = new Vector2(tree.Tile.X * 64f + 32f + R(-40f, 40f), tree.Tile.Y * 64f - 128f);
            MakeDrops(() => Game1.createItemDebris(item, from, g.Dir > 0 ? 1 : 3, loc, (int)(tree.Tile.Y * 64f + 48f)));
        }

        /************ drifting leaves, petals, pollen, snow ************/

        private enum MoteKind { Leaf, Petal, Pollen, Fluff, Snow }

        private sealed class Mote
        {
            public MoteKind Kind;
            public Vector2 Pos;
            public Vector2 Vel;
            public float Rot, Spin, Phase, PhaseSpeed, GroundY, Fade = 1f;
            public Color Colour;
            public int Landed, Life;
        }

        private static readonly List<Mote> motes = new();
        private const int MaxMotes = 180;
        private static readonly List<Vector2> canopies = new();
        private static int canopyScan;

        private static readonly Color[] FallLeaves = { new(214, 96, 36), new(232, 150, 40), new(176, 58, 32), new(204, 170, 58), new(150, 84, 40), new(226, 120, 52) };
        private static readonly Color[] SpringPetals = { new(255, 182, 206), new(255, 214, 230), new(255, 250, 250), new(250, 160, 196) };
        private static readonly Color[] SummerPetals = { new(255, 214, 64), new(250, 232, 110), new(255, 196, 48), new(255, 240, 160) };
        private static readonly Color SpringLeaf = new(150, 206, 90);
        private static readonly Color SummerLeaf = new(108, 170, 70);

        private static Color Pick(Color[] set) => set[Rng.Next(set.Length)];

        private static void SpawnMote(MoteKind kind, Vector2 pos, Color colour, float groundY)
        {
            if (motes.Count >= MaxMotes)
                return;
            motes.Add(new Mote
            {
                Kind = kind,
                Pos = pos,
                Vel = new Vector2(R(-0.3f, 0.3f), kind is MoteKind.Pollen or MoteKind.Fluff ? R(-0.25f, 0.15f) : R(0.3f, 0.8f)),
                Rot = R(0f, MathF.Tau),
                Spin = R(-0.06f, 0.06f),
                Phase = R(0f, MathF.Tau),
                PhaseSpeed = R(0.03f, 0.07f),
                GroundY = groundY,
                Colour = colour,
                Life = kind is MoteKind.Pollen or MoteKind.Fluff ? (int)R(360f, 900f) : 2400,
            });
        }

        /// <summary>Some leaves or petals blown off a tree's canopy.</summary>
        private static void CanopyBurst(GameLocation loc, Vector2 tile, int count)
        {
            var season = loc.GetSeason();
            for (int i = 0; i < count; i++)
            {
                var pos = new Vector2(tile.X * 64f + R(-64f, 128f), tile.Y * 64f - R(140f, 260f));
                float ground = tile.Y * 64f + R(-24f, 200f);
                switch (season)
                {
                    case Season.Fall:
                        SpawnMote(MoteKind.Leaf, pos, Pick(FallLeaves), ground);
                        break;
                    case Season.Spring:
                        SpawnMote(Rng.NextDouble() < 0.6 ? MoteKind.Petal : MoteKind.Leaf, pos, Rng.NextDouble() < 0.6 ? Pick(SpringPetals) : SpringLeaf, ground);
                        break;
                    case Season.Summer:
                        if (Rng.NextDouble() < 0.5)
                            SpawnMote(MoteKind.Leaf, pos, SummerLeaf, ground);
                        else
                            SpawnMote(MoteKind.Petal, pos, Pick(SummerPetals), ground);
                        break;
                }
            }
        }

        private static void UpdateMotes(GameLocation loc)
        {
            var v = Game1.viewport;
            if (SeasonFxOn && AliveHere(loc))
            {
                // the trees on screen, a few times a second
                if (--canopyScan <= 0)
                {
                    canopyScan = 30;
                    canopies.Clear();
                    foreach (var pair in loc.terrainFeatures.Pairs)
                    {
                        if ((pair.Value is Tree { growthStage.Value: >= 5, stump.Value: false } || pair.Value is FruitTree { growthStage.Value: >= 4, stump.Value: false })
                            && pair.Key.X * 64 > v.X - 192 && pair.Key.X * 64 < v.X + v.Width + 128 && pair.Key.Y * 64 > v.Y && pair.Key.Y * 64 < v.Y + v.Height + 320)
                            canopies.Add(pair.Key);
                    }
                }

                var season = loc.GetSeason();
                bool rain = Game1.IsRainingHere(loc);
                bool snow = Game1.IsSnowingHere(loc);
                float gustBoost = gust != null ? 1f : 0f;
                Vector2 Edge(out float ground)
                {
                    // from the top, or the side the wind comes from
                    Vector2 p = Rng.NextDouble() < 0.6
                        ? new Vector2(v.X + R(-200f, v.Width + 200f) - windDir * 200f, v.Y - 32f)
                        : new Vector2(windDir > 0 ? v.X - 32f : v.X + v.Width + 32f, v.Y + R(0f, v.Height * 0.7f));
                    ground = p.Y + R(240f, v.Height + 64f);
                    return p;
                }

                switch (season)
                {
                    case Season.Fall:
                        if (Rng.NextDouble() < 0.05 + 0.2 * gustBoost * windNow)
                        {
                            if (canopies.Count > 0 && Rng.NextDouble() < 0.7)
                                CanopyBurst(loc, canopies[Rng.Next(canopies.Count)], 1);
                            else
                            {
                                var p = Edge(out float g);
                                SpawnMote(MoteKind.Leaf, p, Pick(FallLeaves), g);
                            }
                        }
                        break;
                    case Season.Spring when !rain:
                        if (Rng.NextDouble() < 0.025 + 0.08 * gustBoost * windNow)
                        {
                            if (canopies.Count > 0 && Rng.NextDouble() < 0.5)
                                CanopyBurst(loc, canopies[Rng.Next(canopies.Count)], 1);
                            else
                            {
                                var p = Edge(out float g);
                                SpawnMote(MoteKind.Petal, p, Pick(SpringPetals), g);
                            }
                        }
                        break;
                    case Season.Summer when !rain && Game1.timeOfDay < 1900:
                        if (Rng.NextDouble() < 0.03 + 0.07 * gustBoost * windNow)
                        {
                            var p = Edge(out float g);
                            SpawnMote(MoteKind.Petal, p, Pick(SummerPetals), g);
                        }
                        // pollen and dandelion fluff floating in the warm air
                        if (Rng.NextDouble() < 0.035)
                        {
                            var p = new Vector2(v.X + R(0f, v.Width), v.Y + R(0f, v.Height));
                            if (Rng.NextDouble() < 0.3)
                                SpawnMote(MoteKind.Fluff, p, Color.White, float.MaxValue);
                            else
                                SpawnMote(MoteKind.Pollen, p, new Color(255, 240, 150), float.MaxValue);
                        }
                        break;
                    case Season.Winter when !snow && !rain:
                        if (Rng.NextDouble() < 0.06)
                        {
                            var p = Edge(out float g);
                            SpawnMote(MoteKind.Snow, p, new Color(240, 246, 255), g);
                        }
                        break;
                }
            }

            // move them
            float windX = windDir * (0.25f + 2.4f * windNow);
            for (int i = motes.Count - 1; i >= 0; i--)
            {
                var m = motes[i];
                m.Phase += m.PhaseSpeed;
                if (m.Landed > 0)
                {
                    // settled on the ground: lie there a while, then fade
                    m.Landed++;
                    int stay = m.Kind == MoteKind.Snow ? 70 : 260;
                    if (m.Landed > stay)
                        m.Fade -= 0.02f;
                }
                else
                {
                    float drag = m.Kind switch { MoteKind.Leaf => 0.025f, MoteKind.Snow => 0.02f, _ => 0.035f };
                    m.Vel.X += (windX * (m.Kind == MoteKind.Leaf ? 1f : 1.2f) - m.Vel.X) * drag;
                    float fall = m.Kind switch { MoteKind.Leaf => 0.95f, MoteKind.Petal => 0.6f, MoteKind.Snow => 0.55f, MoteKind.Fluff => -0.12f, _ => 0.05f };
                    m.Vel.Y += (fall - m.Vel.Y) * 0.02f;
                    float flutter = m.Kind switch { MoteKind.Leaf => 1.1f, MoteKind.Petal => 0.8f, MoteKind.Snow => 0.45f, _ => 0.35f };
                    m.Pos += m.Vel + new Vector2(MathF.Sin(m.Phase) * flutter, MathF.Cos(m.Phase * 0.7f) * flutter * 0.3f);
                    m.Rot += m.Spin + windX * 0.004f;
                    if (m.Pos.Y >= m.GroundY)
                    {
                        m.Landed = 1;
                        m.Pos.Y = m.GroundY;
                        if (SettleMote(loc, m))
                            m.Fade = 0f;
                    }
                    if (--m.Life <= 60)
                        m.Fade = m.Life / 60f;
                }
                bool gone = m.Fade <= 0f
                    || m.Pos.X < v.X - 400 || m.Pos.X > v.X + v.Width + 400 || m.Pos.Y > v.Y + v.Height + 200 || m.Pos.Y < v.Y - 400;
                if (gone)
                    motes.RemoveAt(i);
            }
        }

        /************ fireflies ************/

        private sealed class Firefly
        {
            public Vector2 Pos, Home, Vel;
            public float Phase, Blink;
        }

        private static readonly List<Firefly> flies = new();

        private static bool FireflyTime(GameLocation loc)
            => FliesOn && AliveHere(loc) && loc.GetSeason() == Season.Summer && Game1.timeOfDay >= 1900 && !Game1.IsRainingHere(loc);

        private static void UpdateFireflies(GameLocation loc)
        {
            var v = Game1.viewport;
            if (!FireflyTime(loc))
            {
                flies.Clear();
                return;
            }
            int want = 12; // a few soft lights, not a swarm
            if (flies.Count < want && Rng.NextDouble() < 0.05)
            {
                // near greenery if there's some on screen
                Vector2 home = new(v.X + R(0f, v.Width), v.Y + R(0f, v.Height));
                if (canopies.Count > 0 && Rng.NextDouble() < 0.5)
                {
                    var t = canopies[Rng.Next(canopies.Count)];
                    home = new Vector2(t.X * 64f + R(-96f, 160f), t.Y * 64f + R(-160f, 64f));
                }
                flies.Add(new Firefly { Pos = home, Home = home, Phase = R(0f, MathF.Tau), Blink = R(0.012f, 0.03f) });
            }
            for (int i = flies.Count - 1; i >= 0; i--)
            {
                var f = flies[i];
                f.Phase += f.Blink;
                var pull = (f.Home - f.Pos) * 0.0015f;
                f.Vel += pull + new Vector2(R(-0.06f, 0.06f), R(-0.06f, 0.06f));
                f.Vel *= 0.97f;
                f.Pos += f.Vel;
                if (f.Pos.X < v.X - 300 || f.Pos.X > v.X + v.Width + 300 || f.Pos.Y < v.Y - 300 || f.Pos.Y > v.Y + v.Height + 300)
                    flies.RemoveAt(i);
            }
        }

        /************ drawing ************/

        private static Texture2D? leafTex, petalTex, dotTex, fluffTex, glowTex, beamTex;

        private static Texture2D Sprite(string[] rows)
        {
            int h = rows.Length, w = rows[0].Length;
            var data = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    data[y * w + x] = rows[y][x] switch
                    {
                        '#' => Color.White,
                        '+' => new Color(200, 200, 200),
                        '.' => new Color(150, 150, 150),
                        _ => Color.Transparent,
                    };
                }
            }
            var tex = new Texture2D(Game1.graphics.GraphicsDevice, w, h);
            tex.SetData(data);
            return tex;
        }

        private static Texture2D Soft(int w, int h, Func<float, float, float> alpha)
        {
            var data = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float a = Math.Clamp(alpha((x + 0.5f) / w, (y + 0.5f) / h), 0f, 1f);
                    data[y * w + x] = Color.White * a;
                }
            var tex = new Texture2D(Game1.graphics.GraphicsDevice, w, h);
            tex.SetData(data);
            return tex;
        }

        private static void EnsureTextures()
        {
            if (leafTex != null)
                return;
            leafTex = Sprite(new[]
            {
                "  ##  ",
                " #++# ",
                "#+.+##",
                " ##+# ",
                "   .  ",
            });
            petalTex = Sprite(new[]
            {
                " # ",
                "#+#",
                " # ",
            });
            dotTex = Sprite(new[] { "#" });
            fluffTex = Sprite(new[]
            {
                "# # #",
                " ### ",
                "##+##",
                " ### ",
                "# . #",
            });
            glowTex = Soft(32, 32, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f)) * 2f;
                return MathF.Pow(Math.Max(0f, 1f - d), 2f);
            });
            beamTex = Soft(32, 128, (x, y) =>
            {
                float across = MathF.Sin(x * MathF.PI);
                return across * across * MathF.Pow(1f - y, 1.4f);
            });
        }

        /// <summary>How lit the outdoors is, for tinting drifting things at dusk and night.</summary>
        private static float OutdoorLight(GameLocation loc)
        {
            int time = Game1.timeOfDay;
            int dusk = Game1.getStartingToGetDarkTime(loc), dark = Game1.getTrulyDarkTime(loc);
            float light = time <= dusk ? 1f : time >= dark ? 0.4f : MathHelper.Lerp(1f, 0.4f, (Utility.ConvertTimeToMinutes(time) - Utility.ConvertTimeToMinutes(dusk)) / (float)Math.Max(1, Utility.ConvertTimeToMinutes(dark) - Utility.ConvertTimeToMinutes(dusk)));
            if (Game1.IsRainingHere(loc))
                light *= 0.85f;
            return light;
        }

        /// <summary>Adds light: our colours are already multiplied by their strength, so no second alpha pass.</summary>
        private static readonly BlendState AddLight = new()
        {
            ColorSourceBlend = Blend.One,
            ColorDestinationBlend = Blend.One,
            AlphaSourceBlend = Blend.One,
            AlphaDestinationBlend = Blend.One,
        };

        private static void DrawAmbience(SpriteBatch b)
        {
            var loc = Game1.currentLocation;
            if (loc == null || Game1.game1.takingMapScreenshot)
                return;
            EnsureTextures();
            float light = OutdoorLight(loc);

            foreach (var m in motes)
            {
                var screen = Game1.GlobalToLocal(Game1.viewport, m.Pos);
                var colour = new Color((int)(m.Colour.R * light), (int)(m.Colour.G * light), (int)(m.Colour.B * light)) * Math.Clamp(m.Fade, 0f, 1f);
                switch (m.Kind)
                {
                    case MoteKind.Leaf:
                        // tumbling: squash one way as it turns over
                        float flip = m.Landed > 0 ? 0.8f : 0.3f + 0.7f * Math.Abs(MathF.Cos(m.Phase * 0.8f));
                        b.Draw(leafTex, screen, null, colour, m.Rot, new Vector2(3f, 2.5f), new Vector2(4f, 4f * flip), SpriteEffects.None, 0f);
                        break;
                    case MoteKind.Petal:
                        float pf = m.Landed > 0 ? 0.8f : 0.4f + 0.6f * Math.Abs(MathF.Cos(m.Phase));
                        b.Draw(petalTex, screen, null, colour, m.Rot, new Vector2(1.5f, 1.5f), new Vector2(3f, 3f * pf), SpriteEffects.None, 0f);
                        break;
                    case MoteKind.Snow:
                        b.Draw(petalTex, screen, null, colour * 0.9f, 0f, new Vector2(1.5f, 1.5f), 2f, SpriteEffects.None, 0f);
                        break;
                    case MoteKind.Fluff:
                        b.Draw(fluffTex, screen, null, colour * 0.85f, m.Rot * 0.3f, new Vector2(2.5f, 2.5f), 2f, SpriteEffects.None, 0f);
                        break;
                    default:
                        float twinkle = 0.55f + 0.45f * MathF.Sin(m.Phase * 2f);
                        b.Draw(dotTex, screen, null, colour * twinkle, 0f, Vector2.Zero, 3f, SpriteEffects.None, 0f);
                        break;
                }
            }

            float rayAlpha = 0f, angle = 0f;
            Color rayColour = Color.White;
            bool rays = RaysOn && AliveHere(loc) && RaysVisible(loc, out rayAlpha, out rayColour, out angle);
            if (flies.Count == 0 && !rays)
                return;

            // glow is added light
            b.End();
            b.Begin(SpriteSortMode.Deferred, AddLight, SamplerState.LinearClamp, null, null);
            if (rays)
                DrawRays(b, rayAlpha, rayColour, angle);
            foreach (var f in flies)
            {
                float a = Math.Clamp(MathF.Sin(f.Phase) * 1.6f, 0f, 1f);
                if (a <= 0f)
                    continue;
                var screen = Game1.GlobalToLocal(Game1.viewport, f.Pos);
                b.Draw(glowTex, screen, null, new Color(190, 255, 110) * (0.32f * a), 0f, new Vector2(16f, 16f), 1.8f, SpriteEffects.None, 0f);
                b.Draw(glowTex, screen, null, new Color(255, 255, 210) * (0.75f * a), 0f, new Vector2(16f, 16f), 0.38f, SpriteEffects.None, 0f);
            }
            b.End();
            b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);
        }

        /************ sun rays ************/

        private static bool RaysVisible(GameLocation loc, out float alpha, out Color colour, out float angle)
        {
            alpha = 0f;
            colour = Color.White;
            angle = 0f;
            var season = loc.GetSeason();
            if (season == Season.Winter || Game1.IsRainingHere(loc) || Game1.IsSnowingHere(loc) || Game1.IsLightningHere(loc) || Game1.IsGreenRainingHere(loc))
                return false;
            float hours = Utility.ConvertTimeToMinutes(Game1.timeOfDay) / 60f + Game1.gameTimeInterval / (float)Math.Max(1, Game1.realMilliSecondsPerGameTenMinutes) / 6f;
            if (hours < 6.2f || hours > 18.6f)
                return false;
            static float Bell(float x, float mid, float width) => MathF.Exp(-(x - mid) * (x - mid) / (2f * width * width));
            float curve = 0.3f + 0.7f * Math.Max(Bell(hours, 8.3f, 1.4f), Bell(hours, 16.8f, 1.3f));
            // fade in after dawn and out before dusk
            curve *= Math.Clamp((hours - 6.2f) / 0.8f, 0f, 1f) * Math.Clamp((18.6f - hours) / 0.8f, 0f, 1f);
            alpha = curve * season switch { Season.Summer => 0.26f, Season.Spring => 0.22f, _ => 0.22f };
            colour = season switch
            {
                Season.Spring => new Color(255, 246, 220),
                Season.Summer => new Color(255, 236, 180),
                _ => new Color(255, 200, 130),
            };
            // the sun comes from the east in the morning and the west in the afternoon
            angle = MathHelper.Lerp(0.55f, -0.55f, Math.Clamp((hours - 6.5f) / 12f, 0f, 1f));
            return alpha > 0.01f;
        }

        private static void DrawRays(SpriteBatch b, float alpha, Color colour, float angle)
        {
            var v = Game1.viewport;
            double t = Game1.currentGameTime.TotalGameTime.TotalSeconds;
            for (int i = 0; i < 6; i++)
            {
                float seed = i * 1.618f;
                float x = v.Width * ((i + 0.3f) / 5.5f) + MathF.Sin((float)t * 0.05f + seed) * 90f - angle * v.Height * 0.5f;
                float width = 90f + 140f * (0.5f + 0.5f * MathF.Sin(seed * 3.1f));
                float pulse = 0.65f + 0.35f * MathF.Sin((float)t * (0.18f + i * 0.03f) + seed * 2f);
                float length = v.Height * 1.5f;
                b.Draw(beamTex, new Vector2(x, -40f), null, colour * (alpha * pulse), angle, new Vector2(16f, 0f), new Vector2(width / 32f, length / 128f), SpriteEffects.None, 0f);
            }
        }

        /************ wiring ************/

        private static readonly AccessTools.FieldRef<SpriteBatch, bool> BatchBegun = AccessTools.FieldRefAccess<SpriteBatch, bool>("_beginCalled");
        private static bool BatchOpen(SpriteBatch b) => BatchBegun(b);

        private void PatchAmbience()
        {
            var events = Mod.Helper.Events;
            events.GameLoop.ReturnedToTitle += (_, _) =>
            {
                // nothing of a closed save should linger into the next one
                motes.Clear();
                canopies.Clear();
                flies.Clear();
                fruitDropped.Clear();
                litterByPlace.Clear();
                litter = null;
                roofPixels.Clear();
            };
            events.GameLoop.UpdateTicked += (_, _) =>
            {
                if (!Context.IsWorldReady || Game1.currentLocation is not { } loc)
                    return;
                if (Game1.paused || Game1.HostPaused)
                    return;
                try
                {
                    UpdateWind(loc);
                    UpdateMotes(loc);
                    UpdateFireflies(loc);
                    UpdateLitter(loc);
                }
                catch (Exception ex)
                {
                    Monitor.LogOnce($"Living world: an effect failed and was skipped.\n{ex}", LogLevel.Warn);
                }
            };
            events.Player.Warped += (_, e) =>
            {
                if (e.IsLocalPlayer)
                {
                    motes.Clear();
                    flies.Clear();
                    gust = null;
                    canopyScan = 0;
                    litter = null;
                }
            };
            events.GameLoop.DayStarted += (_, _) =>
            {
                fruitDropped.Clear();
                litterByPlace.Clear();
                litter = null;
                windDir = Rng.NextDouble() < 0.5 ? -1 : 1;
            };
            events.Display.RenderedStep += (_, e) =>
            {
                if (e.Step != StardewValley.Mods.RenderSteps.World_Background || !Context.IsWorldReady || litter == null || litter.Count == 0)
                    return;
                try
                {
                    // the ground ones lie under grass, people and everything else
                    bool open = BatchOpen(e.SpriteBatch);
                    if (!open)
                        e.SpriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
                    DrawLitter(e.SpriteBatch, roofs: false);
                    if (!open)
                        e.SpriteBatch.End();
                }
                catch (Exception ex)
                {
                    Monitor.LogOnce($"Living world: drawing fallen leaves failed and was skipped.\n{ex}", LogLevel.Warn);
                }
            };
            events.Display.RenderedWorld += (_, e) =>
            {
                if (!Context.IsWorldReady)
                    return;
                try
                {
                    DrawLitter(e.SpriteBatch, roofs: true);
                    DrawAmbience(e.SpriteBatch);
                }
                catch (Exception ex)
                {
                    Monitor.LogOnce($"Living world: drawing failed and was skipped.\n{ex}", LogLevel.Warn);
                }
            };
        }

        private IEnumerable<MenuOption> AmbienceRows()
        {
            yield return new ChoiceOption(WindKey, "Wind", WindChoices, () => WindLevel, v => Set(WindKey, v))
            {
                Description = "Gusts sweep across the land now and then, swaying grass, crops, bushes and trees as they pass. Pick how strong, from Calm to Stormy. Autumn and windy days blow harder, summer is calmer. Works on its own; the other effects can stay off.",
                Keywords = "wind gust breeze sway grass trees crops alive weather",
                Icon = "wind",
            };
            yield return new ToggleOption(SeasonFxKey, "Seasons in the air", () => Val(SeasonFxKey, 1) != 0, v => Set(SeasonFxKey, v ? 1 : 0))
            {
                Description = "Autumn leaves drift off the trees and settle on the ground, spring has pink petals, summer yellow petals, pollen and dandelion fluff, and winter soft snow motes. They ride the wind.",
                Keywords = "leaves falling autumn fall petals spring summer pollen snow particles cozy",
                Icon = "fallingleaves",
                Available = () => !leadPetals,
            };
            yield return this.LitterRow();
            yield return new ToggleOption(RaysKey, "Sun rays", () => Val(RaysKey, 1) != 0, v => Set(RaysKey, v ? 1 : 0))
            {
                Description = "Soft beams of sunlight on clear days, strongest in the morning and late afternoon, slanting with the sun. Golden in autumn, none in winter or rain.",
                Keywords = "sun rays light beams sunshine god rays cozy",
                Icon = "sunrays",
                Available = () => !leadRays,
            };
            yield return new ToggleOption(FliesKey, "Fireflies", () => Val(FliesKey, 1) != 0, v => Set(FliesKey, v ? 1 : 0))
            {
                Description = "On dry summer nights, fireflies blink and drift around the trees and grass.",
                Keywords = "fireflies firefly summer night glow lights",
                Icon = "fireflies",
                Available = () => !leadFlies,
            };
            yield return new ToggleOption(FruitFallKey, "Fruit falls in the wind", () => FruitFallOn, v => Set(FruitFallKey, v ? 1 : 0))
            {
                Description = "Now and then a gust knocks one ripe fruit off a fruit tree onto the ground for you to pick up (at most one per tree a day). Needs Wind on.",
                Keywords = "fruit tree drop fall wind apple orange",
                Icon = "fruitfall",
                Available = () => WindLevel > 0,
            };
        }
    }
}
