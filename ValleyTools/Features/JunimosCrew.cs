using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Extensions;

namespace ValleyTools.Features
{
    /// <summary>The crew: spawning, following, walking, animation and drawing. Pure visuals, nothing here touches the save.</summary>
    internal sealed partial class JunimosModule
    {
        private const float Scale = 3f;
        private const int RainbowChoice = 7;
        private const int RandomChoice = 8;

        private static readonly string[] ColorChoices = { "Leaf", "Mint", "Sky", "Lilac", "Peach", "Honey", "Mixed", "Rainbow", "Random" };
        private static readonly Color[] Colors =
        {
            new(150, 230, 120), new(140, 240, 205), new(150, 205, 255), new(205, 170, 255), new(255, 185, 160), new(255, 222, 130),
        };

        /// <summary>Emote rows in Game1.emoteSpriteSheet (see Character.happyEmote etc.).</summary>
        private static readonly int[] HappyEmotes = { 32, 20, 56 };

        private sealed class Junimo
        {
            public int Slot;
            public Vector2 Pos; // world pixel under its feet
            public int Facing = 2;
            public bool Flip;
            public bool Moving;
            public float AnimMs;
            public int Frame = 8;
            public float Hop;

            // personality
            public float SpeedMul = 1f;
            public float HopHeight = 10f;
            public int MixedColor;
            public Color RandomColor;
            public Vector2 Wander;
            public int WanderTicks;

            // work
            public Job? Job;
            /// <summary>Set while this Junimo is one of the fishers.</summary>
            public FishState? Fish;
            public int JobTicks;
            public int Hits;
            public int WorkCooldown;
            public int Rest; // ticks before looking for the next job
            public int BonkTicks;

            // show-off
            public Item? Held;
            public int HeldTicks;
            public int Emote = -1;
            public int EmoteTicks;
        }

        private readonly List<Junimo> crew = new();
        private GameLocation? crewLocation;
        private Texture2D? texture;
        private int lastVariedSetting = -1;
        private int meepCooldown;

        private static bool CrewAllowed()
            => Context.IsWorldReady && Game1.player?.currentLocation != null && !Game1.eventUp && Game1.CurrentEvent == null
               && Game1.farmEvent == null && !Game1.isFestival();

        private Color Tint(Junimo j)
        {
            int choice = Val(ColorKey);
            if (choice >= 0 && choice < Colors.Length)
                return Colors[choice];
            if (choice == RandomChoice)
                return j.RandomColor;
            if (choice == RainbowChoice)
                return Color.Lerp(Utility.GetPrismaticColor(j.Slot), Color.White, 0.35f);
            return Colors[j.MixedColor % Colors.Length];
        }

        /************ update ************/

        private void UpdateCrew()
        {
            if (this.meepCooldown > 0)
                this.meepCooldown--;

            if (!On(OnKey) || !CrewAllowed())
            {
                // poof only when switched off in front of the player; events and warps just hide them
                this.DespawnAll(poof: !On(OnKey) && this.crewLocation == Game1.currentLocation);
                return;
            }

            var player = Game1.player;
            var location = player.currentLocation;
            Vector2 feet = player.getStandingPosition();

            if (this.crewLocation != location)
            {
                this.DespawnAll(poof: false);
                this.crewLocation = location;
                this.candidates.Clear();
                this.candidatesTick = -1000;
            }

            // crew size and pace changes
            int want = CrewSize;
            while (this.crew.Count > want)
            {
                var last = this.crew[^1];
                this.Poof(location, last.Pos, this.Tint(last));
                this.crew.RemoveAt(this.crew.Count - 1);
            }
            bool spawned = false;
            while (this.crew.Count < want)
            {
                this.crew.Add(this.Spawn(location, feet, this.crew.Count));
                spawned = true;
            }
            if (spawned)
                this.Meep(location);
            int varied = OnByDefault(VariedKey) ? 1 : 0;
            if (varied != this.lastVariedSetting)
            {
                this.lastVariedSetting = varied;
                foreach (var j in this.crew)
                    j.SpeedMul = varied == 1 ? 0.75f + (float)Game1.random.NextDouble() * 0.55f : 1f;
            }

            foreach (var j in this.crew)
            {
                if (j.HeldTicks > 0 && --j.HeldTicks == 0)
                    j.Held = null;
                if (j.EmoteTicks > 0 && --j.EmoteTicks == 0)
                    j.Emote = -1;
                if (j.BonkTicks > 0)
                    j.BonkTicks--;
            }

            // freeze with the game (menus, dialogue, warps)
            if (!Context.IsPlayerFree)
            {
                foreach (var j in this.crew)
                {
                    j.Moving = false;
                    Animate(j);
                }
                return;
            }

            this.UpdateFishing(location, feet);
            this.UpdateJobs(location, feet);

            float followMax = Math.Max(6f, player.getMovementSpeed() + 1.5f);
            for (int i = 0; i < this.crew.Count; i++)
            {
                var j = this.crew[i];
                Vector2 goal;
                float speed;
                float stopAt;
                if (j.Job != null || j.Fish != null)
                {
                    goal = j.Fish?.Goal ?? j.Job!.Pixel;
                    speed = WalkSpeed(j);
                    stopAt = j.Fish != null ? 4f : j.Job!.Reach;

                    // far away: hop through the spirit realm instead of a long walk
                    if (Vector2.Distance(j.Pos, goal) > 16 * Game1.tileSize)
                    {
                        this.Poof(location, j.Pos, this.Tint(j));
                        j.Pos = goal + new Vector2(Game1.random.Next(-40, 41), Game1.random.Next(20, 50));
                        if (IsWater(location, j.Pos))
                            j.Pos = goal; // never land in a pond
                        this.Poof(location, j.Pos, this.Tint(j));
                    }
                }
                else
                {
                    if (--j.WanderTicks <= 0)
                    {
                        j.WanderTicks = Game1.random.Next(120, 320);
                        j.Wander = new Vector2(Game1.random.Next(-28, 29), Game1.random.Next(-20, 21));
                    }
                    goal = feet + this.FollowOffset(i, player.FacingDirection) + j.Wander;
                    float gap = Vector2.Distance(j.Pos, goal);
                    if (gap > 20 * Game1.tileSize)
                    {
                        // left far behind (e.g. after a long job): pop back next to the player
                        j.Pos = goal;
                        this.Poof(location, j.Pos, this.Tint(j));
                    }
                    speed = Math.Clamp(gap / 14f, 1.2f, followMax);
                    stopAt = 16f;

                    // a rare happy moment while idling
                    if (!j.Moving && j.Emote < 0 && Game1.random.NextDouble() < 0.0006)
                        this.Cheer(location, j, sparkle: false);
                }

                Vector2 delta = goal - j.Pos;
                float dist = delta.Length();
                j.Moving = dist > stopAt;
                if (j.Moving)
                {
                    Vector2 step = delta / dist * Math.Min(speed, dist - stopAt + 0.5f);
                    if ((j.Job != null || j.Fish != null) && IsWater(location, j.Pos + step) && !IsWater(location, goal))
                    {
                        // a job across water (e.g. a crab pot on the far shore): hop over instead of walking on it
                        this.Poof(location, j.Pos, this.Tint(j));
                        j.Pos = goal;
                        this.Poof(location, j.Pos, this.Tint(j));
                        step = delta;
                    }
                    else
                        j.Pos += step;
                    FaceToward(j, step);
                }
                else if (j.Fish is { Step: not FishStep.Walk and not FishStep.Carry } fishing)
                    FaceToward(j, fishing.Facing);
                else if (j.Job is { Kind: JobKind.CrabPot } potJob)
                    FaceToward(j, potJob.Tile * Game1.tileSize + new Vector2(32, 32) - j.Pos);
                else if (j.Job != null && dist > 1f)
                    FaceToward(j, delta);
                Animate(j);
            }
        }

        private static bool IsWater(GameLocation location, Vector2 pixel)
        {
            int x = (int)Math.Floor(pixel.X / Game1.tileSize), y = (int)Math.Floor(pixel.Y / Game1.tileSize);
            return location.isTileOnMap(x, y) && location.isWaterTile(x, y);
        }

        /// <summary>A bright, soft colour with a random hue (each Junimo rolls its own when it appears).</summary>
        private static Color RandomPastel()
        {
            float h = (float)Game1.random.NextDouble() * 6f;
            float s = 0.35f + (float)Game1.random.NextDouble() * 0.35f;
            int i = (int)h % 6;
            float f = h - (int)h;
            float p = 1f - s, q = 1f - s * f, t = 1f - s * (1f - f);
            var (r, g, b) = i switch { 0 => (1f, t, p), 1 => (q, 1f, p), 2 => (p, 1f, t), 3 => (p, q, 1f), 4 => (t, p, 1f), _ => (1f, p, q) };
            return new Color(r, g, b);
        }

        /// <summary>Walking speed in pixels per tick.</summary>
        private static float WalkSpeed(Junimo j) => (1.6f + WorkSpeed * 0.45f) * j.SpeedMul;

        /// <summary>Ticks between two tool hits.</summary>
        private static int WorkInterval(Junimo j)
        {
            int speed = WorkSpeed;
            if (MatchTools && j.Job != null)
            {
                int level = ToolLevelFor(j.Job);
                if (level != int.MinValue)
                    speed = ToolSpeed(level);
            }
            return Math.Max(8, (int)Math.Round((64 - speed * 5) / j.SpeedMul));
        }

        private static void FaceToward(Junimo j, Vector2 dir)
        {
            if (Math.Abs(dir.X) > Math.Abs(dir.Y))
                j.Facing = dir.X > 0 ? 1 : 3;
            else
                j.Facing = dir.Y < 0 ? 0 : 2;
        }

        /// <summary>Where each idle Junimo trails: the first just behind and beside the player, the rest in a loose ring.</summary>
        private Vector2 FollowOffset(int slot, int facing)
        {
            if (slot == 0)
            {
                return facing switch
                {
                    0 => new Vector2(40, 36),
                    1 => new Vector2(-56, 12),
                    3 => new Vector2(56, 12),
                    _ => new Vector2(-48, -20),
                };
            }
            Vector2 behind = facing switch
            {
                0 => new Vector2(0, 1),
                1 => new Vector2(-1, 0),
                3 => new Vector2(1, 0),
                _ => new Vector2(0, -1),
            };
            float baseAngle = (float)Math.Atan2(behind.Y, behind.X);
            int ring = (slot - 1) / 5;
            float spread = ((slot - 1) % 5 - 2) * 0.55f;
            float radius = 90 + ring * 50;
            return new Vector2((float)Math.Cos(baseAngle + spread), (float)Math.Sin(baseAngle + spread)) * radius;
        }

        private static void Animate(Junimo j)
        {
            float ms = (float)(Game1.currentGameTime?.ElapsedGameTime.TotalMilliseconds ?? 16.7);
            j.AnimMs += ms;
            j.Flip = j.Facing == 3;
            if (j.Moving)
            {
                j.Hop += ms / 1000f * 9f;
                int start = j.Facing switch { 1 or 3 => 16, 0 => 32, _ => 0 };
                j.Frame = start + (int)(j.AnimMs / 60f) % 8;
            }
            else
            {
                j.Hop = 0f;
                j.Frame = 8 + (int)(j.AnimMs / 110f) % 4;
            }
            if (j.AnimMs > 100000f)
                j.AnimMs = 0f;
        }

        private Junimo Spawn(GameLocation location, Vector2 feet, int slot)
        {
            var j = new Junimo
            {
                Slot = slot,
                HopHeight = 6f + (float)Game1.random.NextDouble() * 8f,
                MixedColor = slot == 0 ? Game1.random.Next(Colors.Length) : (this.crew[0].MixedColor + slot) % Colors.Length,
                RandomColor = RandomPastel(),
                SpeedMul = OnByDefault(VariedKey) ? 0.75f + (float)Game1.random.NextDouble() * 0.55f : 1f,
                WanderTicks = Game1.random.Next(30, 200),
                Rest = 20 + slot * 8,
            };
            j.Pos = feet + this.FollowOffset(slot, Game1.player.FacingDirection);
            this.Poof(location, j.Pos, this.Tint(j));
            return j;
        }

        private void DespawnAll(bool poof)
        {
            if (this.crew.Count == 0)
            {
                this.crewLocation = null;
                return;
            }
            foreach (var j in this.crew)
            {
                if (j.Fish?.Catch is { } item && Game1.player?.currentLocation is { } here)
                    this.Give(here, item, golden: false); // never lose a catch
                j.Fish = null;
            }
            if (poof && this.crewLocation != null)
            {
                foreach (var j in this.crew)
                    this.Poof(this.crewLocation, j.Pos, this.Tint(j));
            }
            this.crew.Clear();
            this.crewLocation = null;
            this.candidates.Clear();
            this.lastVariedSetting = -1;
        }

        private void Poof(GameLocation location, Vector2 feet, Color tint, float scale = 0.75f)
        {
            location.temporarySprites.Add(new TemporaryAnimatedSprite(Game1.random.Choose(10, 11), feet - new Vector2(32, 48), tint)
            {
                scale = scale,
                alphaFade = 0.02f,
                layerDepth = 1f,
            });
        }

        /// <summary>A happy emote (and maybe a sparkle and a meep).</summary>
        private void Cheer(GameLocation location, Junimo j, bool sparkle)
        {
            j.Emote = Game1.random.ChooseFrom(HappyEmotes);
            j.EmoteTicks = 75;
            if (sparkle)
                this.Poof(location, j.Pos - new Vector2(0, 24), Color.White, 0.5f);
            this.Meep(location);
        }

        /// <summary>The Junimo sound, at most every few seconds however big the crew.</summary>
        private void Meep(GameLocation location)
        {
            if (this.meepCooldown > 0)
                return;
            this.meepCooldown = 240;
            location.localSound("junimoMeep1");
        }

        /************ drawing ************/

        private void DrawCrew(SpriteBatch b)
        {
            if (this.crew.Count == 0 || this.crewLocation != Game1.currentLocation || !On(OnKey) || !CrewAllowed())
                return;

            if (this.texture == null || this.texture.IsDisposed)
                this.texture = Game1.content.Load<Texture2D>("Characters\\Junimo");
            var tex = this.texture;
            int cols = Math.Max(1, tex.Width / 16);
            var shadow = Game1.shadowTexture;
            double now = Game1.currentGameTime.TotalGameTime.TotalMilliseconds;

            foreach (var j in this.crew.OrderBy(j => j.Pos.Y))
            {
                var src = new Rectangle(j.Frame % cols * 16, j.Frame / cols * 16, 16, 16);
                Vector2 feet = Game1.GlobalToLocal(Game1.viewport, j.Pos);
                float hop = j.Moving
                    ? Math.Abs((float)Math.Sin(j.Hop)) * j.HopHeight
                    : j.BonkTicks > 0 ? (float)Math.Sin(j.BonkTicks / 12f * Math.PI) * 8f : 0f;

                b.Draw(shadow, feet, shadow.Bounds, Color.White * 0.5f, 0f, new Vector2(shadow.Bounds.Center.X, shadow.Bounds.Center.Y),
                    2.6f - hop / 25f, SpriteEffects.None, 0.99f);
                b.Draw(tex, feet - new Vector2(0, hop), src, this.Tint(j), 0f, new Vector2(8, 15), Scale,
                    j.Flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0.991f);

                float top = 16 * Scale + 18 + hop;
                if (j.Held != null)
                {
                    var data = ItemRegistry.GetDataOrErrorItem(j.Held.QualifiedItemId);
                    float bob = (float)Math.Sin(now / 120.0 + j.Slot) * 3f;
                    float alpha = Math.Min(1f, j.HeldTicks / 15f);
                    b.Draw(data.GetTexture(), feet - new Vector2(0, top + bob), data.GetSourceRect(), Color.White * alpha, 0f,
                        new Vector2(8, 8), 2.5f, SpriteEffects.None, 0.992f);
                    top += 28;
                }
                if (j.Emote >= 0 && Game1.emoteSpriteSheet != null)
                {
                    int elapsed = 75 - j.EmoteTicks;
                    int index = j.Emote + Math.Min(3, elapsed / 5); // open the bubble, then hold its last frame
                    var sheet = Game1.emoteSpriteSheet;
                    var emoteSrc = new Rectangle(index * 16 % sheet.Width, index * 16 / sheet.Width * 16, 16, 16);
                    float alpha = Math.Min(1f, j.EmoteTicks / 10f);
                    b.Draw(sheet, feet - new Vector2(0, top + 12), emoteSrc, Color.White * alpha, 0f, new Vector2(8, 8), 3f, SpriteEffects.None, 0.993f);
                }
            }
        }
    }
}
