using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using SObject = StardewValley.Object;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Fishing page, "Fish in the water": the fish you could catch here right now swim around under the surface, as soft shadows with their own colours. Rare fish (and, if you like, ones you've never caught) glow so they stand out.</summary>
    internal sealed partial class FishingModule
    {
        private const string KeyVisible = "fishing.visible";
        private const string KeyVisibleCount = "fishing.visible.count";
        private const string KeyVisibleGlow = "fishing.visible.glow";

        private static readonly string[] GlowChoices = { "Off", "Rare fish", "Rare and not yet caught" };

        private sealed class Swimmer
        {
            public string ItemId = "";
            public Tank Tank = null!;
            public bool Glow;
            public Color GlowColor;
            public Vector2 Pos;
            public Vector2 Vel;
            public float Scale;
            public float Alpha;
            public float Life;
            public float NextSwim;
            public int DartsLeft;
            public bool FacingLeft;
            public float Phase;
            /// <summary>The slowest it cruises between darts, in pixels per tick (the game's own per-fish value).</summary>
            public float MinVelocity;
            public int[]? Animation;
            public int AnimationFrame;
            public float FrameTime;
            public int Frame;
        }

        /// <summary>A fish's fish-tank sprite and animations (Data/AquariumFish), as the game's fish tanks use them; modded fish can bring theirs.</summary>
        private sealed class Tank
        {
            public Texture2D Texture = null!;
            public int First;
            public int[]? Idle, DartStart, DartHold, DartEnd;
            /// <summary>The tank's fish type ("fish", "eel", "cephalopod", "float", "ground", "crawl", "static", ...): how the body moves.</summary>
            public string Type = "fish";
            public bool Still => this.Type is "ground" or "crawl" or "front_crawl" or "static";
        }

        private const float MaxAlpha = 0.85f;
        private static readonly List<Swimmer> swimmers = new();
        private static readonly List<Point> waterSpots = new();
        private static readonly Dictionary<string, Tank?> tanks = new();
        private static Dictionary<string, string>? aquarium;
        private static GameLocation? swimLocation;
        private static Texture2D? glowTexture;
        private static readonly Random swimRandom = new();

        private static bool visibleBroken;
        private static bool VisibleOn => !visibleBroken && On(KeyVisible);

        private void HookVisibleFish(HarmonyLib.Harmony harmony)
        {
            // drawn just before the water surface, so the ripples and shimmer pass over the fish like real water
            this.TryPatch(KeyVisible, () => harmony.Patch(
                HarmonyLib.AccessTools.Method(typeof(GameLocation), nameof(GameLocation.drawWater)),
                prefix: new HarmonyLib.HarmonyMethod(typeof(FishingModule), nameof(DrawWater_Prefix))));
            // the glow of special fish is drawn over the water, so it shines through the surface
            if (!this.IsPatched(KeyVisible))
                return;
            ModEntry.Instance.Helper.Events.Display.RenderedWorld += (_, e) =>
            {
                if (VisibleOn && Context.IsWorldReady && Game1.currentLocation == swimLocation && !Game1.eventUp)
                    DrawGlows(e.SpriteBatch);
            };
        }

        private static void DrawGlows(SpriteBatch b)
        {
            if (glowTexture == null)
                return;
            float t = (float)Game1.currentGameTime.TotalGameTime.TotalSeconds;
            foreach (var s in swimmers)
            {
                if (!s.Glow || s.Alpha <= 0f)
                    continue;
                var screen = Game1.GlobalToLocal(Game1.viewport, s.Pos);
                float pulse = 0.75f + 0.25f * (float)Math.Sin(t * 2.4f + s.Phase);
                float size = s.Scale / 4f;
                b.Draw(glowTexture, screen, null, s.GlowColor * (0.45f * pulse * s.Alpha), 0f, new Vector2(32, 32), 1.9f * size, SpriteEffects.None, 0f);
                b.Draw(glowTexture, screen, null, Color.Lerp(s.GlowColor, Color.White, 0.5f) * (0.55f * pulse * s.Alpha), 0f, new Vector2(32, 32), 0.9f * size, SpriteEffects.None, 0f);
                if (((int)(t * 3 + s.Phase * 10)) % 9 == 0)
                    b.Draw(Game1.mouseCursors, screen + new Vector2(12, -18), new Rectangle(346, 400, 8, 8), Color.White * s.Alpha, 0f, new Vector2(4, 4), 2f, SpriteEffects.None, 0f);
            }
        }

        private static void DrawWater_Prefix(GameLocation __instance, SpriteBatch b)
        {
            if (!VisibleOn || !Context.IsWorldReady || __instance != Game1.currentLocation || Game1.eventUp || Game1.game1.takingMapScreenshot)
                return;
            try
            {
                UpdateAndDrawSwimmers(b, __instance);
            }
            catch (Exception ex)
            {
                visibleBroken = true; // off until the game restarts; the saved setting is left alone
                swimmers.Clear();
                Monitor.Log($"Show fish swimming stopped after an error (it will try again next time the game starts).\n{ex}", LogLevel.Warn);
            }
        }

        private static Tank? TankFor(string itemId)
        {
            if (tanks.TryGetValue(itemId, out var cached))
                return cached;
            Tank? tank = null;
            aquarium ??= DataLoader.AquariumFish(Game1.content);
            if (aquarium.TryGetValue(itemId, out string? raw))
            {
                try
                {
                    string[] fields = raw.Split('/');
                    string? texturePath = ArgUtility.Get(fields, 6, null, allowBlank: false);
                    var texture = Game1.content.Load<Texture2D>(texturePath ?? "LooseSprites\\AquariumFish");
                    int[]? Frames(int index)
                    {
                        string? raw = ArgUtility.Get(fields, index, null, allowBlank: false);
                        int[]? list = raw != null ? ArgUtility.SplitBySpace(raw).Select(int.Parse).ToArray() : null;
                        return list is { Length: > 0 } ? list : null;
                    }
                    tank = new Tank
                    {
                        Texture = texture,
                        First = int.Parse(fields[0]),
                        Idle = Frames(2),
                        DartStart = Frames(3),
                        DartHold = Frames(4),
                        DartEnd = Frames(5),
                        Type = ArgUtility.Get(fields, 1, "fish", allowBlank: false) ?? "fish",
                    };
                }
                catch
                {
                    tank = null;
                }
            }
            tanks[itemId] = tank;
            return tank;
        }

        private static bool OpenWater(GameLocation location, int x, int y)
        {
            if (!location.isWaterTile(x, y) || !location.isOpenWater(x, y))
                return false;
            return location.map.GetLayer("Buildings")?.Tiles[x, y] == null && location.map.GetLayer("Front")?.Tiles[x, y] == null;
        }

        /// <summary>Every open, fishable water tile in the location.</summary>
        private static void ScanWater(GameLocation location)
        {
            waterSpots.Clear();
            if (location.waterTiles == null || !location.canFishHere())
                return;
            var back = location.map.Layers[0];
            for (int x = 0; x < back.LayerWidth; x++)
                for (int y = 0; y < back.LayerHeight; y++)
                    if (OpenWater(location, x, y) && location.isTileFishable(x, y))
                        waterSpots.Add(new Point(x, y));
        }

        /// <summary>Roll the game's own catch for that water tile (so each spot shows the fish that really bite there now), keeping only fish with a tank sprite.</summary>
        private static Swimmer? SpawnAt(GameLocation location, Point spot, int glowMode, bool fadeIn)
        {
            var tile = new Vector2(spot.X, spot.Y);
            Item? item = location is Farm || location is StardewValley.Locations.MineShaft // not the volcano: its getFish hands out the island's fishing walnuts
                ? location.getFish(0f, "", 5, Game1.player, 0.0, tile)
                : GameLocation.GetFishFromLocationData(location.Name, tile, 5, Game1.player, false, false, location);
            if (item == null || item.Category != SObject.FishCategory)
                return null;
            var tank = TankFor(item.ItemId);
            if (tank == null)
                return null;

            bool rare = ItemContextTagManager.HasBaseTag(item.QualifiedItemId, "fish_legendary");
            if (!rare && DataLoader.Fish(Game1.content).TryGetValue(item.ItemId, out string? raw))
                rare = int.TryParse(ArgUtility.Get(raw.Split('/'), 1), out int difficulty) && difficulty >= 80;
            bool caught = Game1.player.fishCaught.ContainsKey(item.QualifiedItemId);
            // the fish tank's cruising speed: by the fish's movement style, then by its tank type
            float minVelocity = 0f;
            if (DataLoader.Fish(Game1.content).TryGetValue(item.ItemId, out string? fishData))
            {
                string[] f = fishData.Split('/');
                if (ArgUtility.Get(f, 1) != "trap")
                {
                    string behaviour = ArgUtility.Get(f, 2) ?? "";
                    minVelocity = behaviour == "dart" ? 0f : behaviour == "smooth" ? Utility.RandomFloat(0.5f, 0.6f) : Utility.RandomFloat(0.25f, 0.35f);
                }
            }
            float fishScale = 0.5f + (float)swimRandom.NextDouble() * 0.33f;
            if (tank.Type == "eel")
                minVelocity = Math.Clamp(fishScale, 0.3f, 0.4f);
            else if (tank.Type is "cephalopod" or "ground" or "crawl" or "front_crawl")
                minVelocity = 0f;
            bool facingLeft = swimRandom.Next(2) == 1;
            var swimmer = new Swimmer
            {
                ItemId = item.ItemId,
                Tank = tank,
                Glow = glowMode >= 1 && rare || glowMode == 2 && !caught,
                GlowColor = rare ? new Color(255, 190, 40) : new Color(215, 110, 255),
                Pos = new Vector2(spot.X * 64 + 32 + swimRandom.Next(-24, 24), spot.Y * 64 + 32 + swimRandom.Next(-20, 20)),
                Scale = 4f * fishScale,
                Alpha = fadeIn ? 0f : MaxAlpha,
                Life = 40f + (float)swimRandom.NextDouble() * 90f,
                NextSwim = Utility.RandomFloat(0.1f, 10f),
                FacingLeft = facingLeft,
                Vel = new Vector2((facingLeft ? -1f : 1f) * minVelocity, 0f),
                MinVelocity = minVelocity,
                Frame = tank.First,
                Phase = (float)swimRandom.NextDouble() * 6.28f,
            };
            if (tank.Idle != null)
                SetAnimation(swimmer, tank.Idle);
            return swimmer;
        }

        private static void UpdateAndDrawSwimmers(SpriteBatch b, GameLocation location)
        {
            int glowMode = Math.Clamp(Val(KeyVisibleGlow, 2), 0, 2);
            if (location != swimLocation)
            {
                swimLocation = location;
                swimmers.Clear();
                ScanWater(location);
            }
            if (waterSpots.Count == 0)
                return;

            // about one fish per five water tiles at the default, spread over the whole lake or river
            int wanted = Math.Min((int)(waterSpots.Count * Math.Clamp(Val(KeyVisibleCount, 4), 1, 10) * 0.05f), 400);
            bool firstFill = swimmers.Count == 0;
            for (int tries = 0; swimmers.Count < wanted && tries < (firstFill ? wanted * 3 : 3); tries++)
            {
                var swimmer = SpawnAt(location, waterSpots[swimRandom.Next(waterSpots.Count)], glowMode, fadeIn: !firstFill);
                if (swimmer != null)
                    swimmers.Add(swimmer);
            }

            float dt = (float)Game1.currentGameTime.ElapsedGameTime.TotalSeconds;
            float t = (float)Game1.currentGameTime.TotalGameTime.TotalSeconds;
            var view = new Rectangle(Game1.viewport.X - 128, Game1.viewport.Y - 128, Game1.viewport.Width + 256, Game1.viewport.Height + 256);
            glowTexture ??= MakeGlow();

            for (int i = swimmers.Count - 1; i >= 0; i--)
            {
                var s = swimmers[i];
                s.Life -= dt;
                s.Alpha = s.Life > 0 ? Math.Min(MaxAlpha, s.Alpha + dt * 0.6f) : s.Alpha - dt * 0.6f;
                if (s.Alpha <= 0f && s.Life <= 0)
                {
                    swimmers.RemoveAt(i);
                    continue;
                }

                SwimLikeTankFish(location, s, dt);
                if (!view.Contains((int)s.Pos.X, (int)s.Pos.Y))
                    continue;
                DrawLikeTankFish(b, s);
            }
        }

        private static void SetAnimation(Swimmer s, int[] frames)
        {
            if (s.Animation == frames)
                return;
            s.Animation = frames;
            s.AnimationFrame = 0;
            s.FrameTime = 0f;
            if (frames.Length > 0)
                s.Frame = frames[0];
        }

        /// <summary>
        /// The game's fish-tank swim (TankFish.Update): idle and dart animations at 0.125s a frame; every 6-12s one to
        /// three darts, then a long glide back down to the fish's cruising speed. Speeds are in pixels per tick, as in
        /// the game; open water stands in for the tank's walls.
        /// </summary>
        private static void SwimLikeTankFish(GameLocation location, Swimmer s, float dt)
        {
            var tank = s.Tank;
            float ticks = dt * 60f;

            if (s.Animation is { Length: > 0 })
            {
                s.FrameTime += dt;
                const float frameTime = 0.125f;
                if (s.FrameTime > frameTime)
                {
                    s.AnimationFrame += (int)(s.FrameTime / frameTime);
                    s.FrameTime %= frameTime;
                    if (s.AnimationFrame >= s.Animation.Length)
                    {
                        if (s.Animation == tank.Idle || s.Animation == tank.DartHold)
                        {
                            s.AnimationFrame %= s.Animation.Length;
                            s.Frame = s.Animation[s.AnimationFrame];
                        }
                        else if (s.Animation == tank.DartStart)
                            SetAnimation(s, tank.DartHold ?? tank.Idle ?? s.Animation);
                        else if (s.Animation == tank.DartEnd)
                            SetAnimation(s, tank.Idle ?? s.Animation);
                    }
                    else
                        s.Frame = s.Animation[s.AnimationFrame];
                }
            }

            if (tank.Type == "static")
                return;

            float vx = tank.Type is "crawl" or "front_crawl" ? Math.Clamp(s.Vel.X, -0.5f, 0.5f) : s.Vel.X;
            float nextX = s.Pos.X + vx * ticks;
            if (!OpenWater(location, (int)(nextX / 64), (int)(s.Pos.Y / 64)))
            {
                s.Vel.X *= -0.8f; // bump the bank and turn back
                s.FacingLeft = !s.FacingLeft;
            }
            else
                s.Pos.X = nextX;
            float nextY = s.Pos.Y + s.Vel.Y * ticks;
            if (!OpenWater(location, (int)(s.Pos.X / 64), (int)(nextY / 64)))
                s.Vel.Y *= -0.8f;
            else
                s.Pos.Y = nextY;

            float speed = s.Vel.Length();
            if (speed > s.MinVelocity)
            {
                float ease = tank.Type is "crawl" or "front_crawl" or "ground" ? 0.03f : 0.015f;
                speed = Utility.Lerp(speed, s.MinVelocity, 1f - (float)Math.Pow(1f - ease, ticks));
                if (speed < 0.0001f)
                    speed = 0f;
                s.Vel = speed > 0f ? Vector2.Normalize(s.Vel) * speed : Vector2.Zero;
                if (s.Animation == tank.DartHold && speed <= s.MinVelocity + 0.5f)
                {
                    if (tank.DartEnd != null)
                        SetAnimation(s, tank.DartEnd);
                    else if (tank.Idle != null)
                        SetAnimation(s, tank.Idle);
                }
            }

            s.NextSwim -= dt;
            if (s.NextSwim <= 0f)
            {
                if (s.DartsLeft == 0)
                {
                    s.DartsLeft = swimRandom.Next(1, 4);
                    s.NextSwim = tank.Type == "cephalopod" ? Utility.RandomFloat(2f, 5f) : Utility.RandomFloat(6f, 12f);
                    if (swimRandom.NextDouble() < 0.3)
                        s.FacingLeft = !s.FacingLeft;
                }
                else
                {
                    s.NextSwim = Utility.RandomFloat(0.1f, 0.5f);
                    s.DartsLeft--;
                    if (swimRandom.NextDouble() < 0.05)
                        s.FacingLeft = !s.FacingLeft;
                }
                if (tank.DartStart != null)
                    SetAnimation(s, tank.DartStart);
                else if (tank.DartHold != null)
                    SetAnimation(s, tank.DartHold);

                // the game's dart in a small tank (0.75); the tank's "up" is negative Y in the world
                float vxDart = s.FacingLeft ? -0.75f : 0.75f;
                float up;
                if (tank.Type == "cephalopod")
                    up = Utility.RandomFloat(0.5f, 0.75f);
                else if (tank.Type == "ground")
                {
                    vxDart *= 0.5f;
                    up = Utility.RandomFloat(0.25f, 0.5f);
                }
                else
                    up = Utility.RandomFloat(-0.5f, 0.5f);
                if (tank.Type is "crawl" or "front_crawl")
                    up = 0f;
                s.Vel = new Vector2(vxDart, -up);
            }
            if (tank.Type == "cephalopod")
            {
                float sink = s.Pos.Y + 0.2f * ticks; // squid sink slowly between pushes
                if (OpenWater(location, (int)(s.Pos.X / 64), (int)(sink / 64)))
                    s.Pos.Y = sink;
            }
        }

        /// <summary>
        /// The game's fish-tank draw (TankFish.Draw): a gentle bob, and for ordinary fish and eels the sprite drawn in
        /// thin upright strips, each pushed by a wave that grows toward the tail and with speed. The sprites face right.
        /// </summary>
        private static void DrawLikeTankFish(SpriteBatch b, Swimmer s)
        {
            var tank = s.Tank;
            float t = (float)Game1.currentGameTime.TotalGameTime.TotalSeconds;
            float scale = s.Scale / 4f;
            var effects = SpriteEffects.None;
            bool eel = tank.Type == "eel";
            int strip = eel ? 4 : 8;
            int step = strip;
            float startX = -12f;
            if (s.FacingLeft)
            {
                effects = SpriteEffects.FlipHorizontally;
                step = -step;
                startX = 12f - strip + 1f;
            }
            float bob = tank.Still || eel ? 0f : (float)Math.Sin(t * 1.25f + s.Pos.X / 32f) * 2f;
            int columns = Math.Max(1, tank.Texture.Width / 24);
            int sx = s.Frame % columns * 24;
            int sy = s.Frame / columns * 48;
            var color = Color.White * s.Alpha;

            if (tank.Still)
            {
                b.Draw(tank.Texture, Game1.GlobalToLocal(s.Pos + new Vector2(0f, bob) * 4f * scale), new Rectangle(sx, sy, 24, 24), color, 0f, new Vector2(12, 12), 4f * scale, effects, 0f);
                return;
            }
            if (tank.Type is "cephalopod" or "float")
            {
                float rotation = Math.Clamp(s.Vel.X, -0.5f, 0.5f);
                b.Draw(tank.Texture, Game1.GlobalToLocal(s.Pos + new Vector2(0f, bob) * 4f * scale), new Rectangle(sx, sy, 24, 24), color, rotation, new Vector2(12, 12), 4f * scale, effects, 0f);
                return;
            }

            float reach = eel ? 20f : 10f;
            for (int i = 0; i < 24 / strip; i++)
            {
                float weight = Math.Clamp(1f - i * strip / reach, 0f, 1f);
                float speed = Math.Clamp(s.Vel.Length(), 0.2f, 1f);
                float waveSpeed = 1f;
                float along = 0f;
                if (eel)
                {
                    weight = 1f;
                    speed = 1f;
                    waveSpeed = 0.1f;
                    along = s.FacingLeft ? -4f : 4f;
                }
                float wave = (float)Math.Sin(i * 20 + t * 25.0 * waveSpeed + along * s.Pos.X / 16f) * weight * speed;
                var at = Game1.GlobalToLocal(s.Pos + new Vector2(startX + i * step, bob + wave) * 4f * scale);
                b.Draw(tank.Texture, at, new Rectangle(sx + i * strip, sy, strip, 24), color, 0f, new Vector2(0, 12), 4f * scale, effects, 0f);
            }
        }

        /// <summary>A soft round glow, white in the middle and fading out, tinted when drawn.</summary>
        private static Texture2D MakeGlow()
        {
            const int size = 64;
            var tex = new Texture2D(Game1.graphics.GraphicsDevice, size, size);
            var data = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f)) / (size / 2f);
                    data[y * size + x] = Color.White * Math.Clamp(1f - d, 0f, 1f);
                }
            tex.SetData(data);
            return tex;
        }

        private IEnumerable<MenuOption> VisibleFishRows()
        {
            yield return new ToggleOption(KeyVisible, "Show fish swimming", () => VisibleOn, v => Set(KeyVisible, v ? 1 : 0))
            {
                Description = "The fish you could catch here right now swim under the surface as soft shadows. Only fish that really bite here show: season, time of day, weather and your fishing level all count, modded fish too. The Fish finder lists the same fish as icons.",
                Keywords = "visible fish swimming water see shadows where catch",
                Icon = "visiblefish",
                Available = () => this.IsPatched(KeyVisible),
            };
            yield return Slider(KeyVisibleCount, "How many fish", 1, 10, 4, v => Tr.F($"{v * 5}% of the water"),
                "How busy the water is: at 20% about one fish swims in every five water tiles, over the whole lake, river or sea.",
                "visible fish amount count school", icon: "fishschool", available: () => VisibleOn);
            yield return new ChoiceOption(KeyVisibleGlow, "Glow", GlowChoices, () => Math.Clamp(Val(KeyVisibleGlow, 2), 0, 2), v => Set(KeyVisibleGlow, v))
            {
                Description = "Rare fish (legendary or very hard to catch) shine with a soft gold glow. Rare and not yet caught: fish missing from your collection also glow, in soft violet.",
                Keywords = "rare fish glow shine legendary sparkle uncaught collection",
                Icon = "rareglow",
                Available = () => VisibleOn,
            };
        }
    }
}
