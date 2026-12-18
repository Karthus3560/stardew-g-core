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
            public int Frame;
            public float Hop;
            public float HopAmp;
            public string Pose = "idle";
            public float PoseMs;
            /// <summary>Rod tip in sheet pixels while a fishing frame shows.</summary>
            public Vector2? RodTip;

            // pathfinding (JunimosPathing.cs)
            public List<Point>? Path;
            public Point PathGoal = new(-1, -1);
            public int PathTick = -1000;
            public bool PathFailed;
            public int StuckTicks;
            public Vector2? DirectTo; // no way on foot: jumped close, goes straight for this goal
            public float Speed;   // eased walking speed, pixels per tick
            public Vector2 Vel;   // last step, so turns are rounded
            public float Pace;    // eased step length, drives the walk animation
            public int FaceLock;

            // expressions (JunimosMoods.cs)
            public string? Mood;
            public float MoodMs;
            public int MoodCool;
            public string? NextMood;

            // personality
            public float SpeedMul = 1f;
            public float HopHeight = 10f;
            public int MixedColor;
            public Color RandomColor;
            public int RandomHue;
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
            public bool Ready;      // at the job, tool up
            public int WorkEvery = 30;
            public int SinceHit = 1000;
            public int TailTicks;   // finishing the last swing of a done job
            public string? TailPose;

            // show-off
            public Item? Held;
            public int HeldTicks;
            public int Emote = -1;
            public int EmoteTicks;
        }

        private readonly List<Junimo> crew = new();
        private GameLocation? crewLocation;
        private int lastVariedSetting = -1;
        private int meepCooldown;
        private int greetedTick = -10000;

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
            {
                this.Meep(location);
                if (Game1.ticks - this.greetedTick > 7200 || Game1.ticks < this.greetedTick)
                {
                    // a hello, but not through every door
                    this.greetedTick = Game1.ticks;
                    foreach (var j in this.crew.Where(j => j.Slot == 0 || Game1.random.NextBool(0.5)))
                    {
                        j.NextMood = "wave";
                        j.MoodCool = 25 + j.Slot * 12;
                    }
                }
            }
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
            }

            // freeze with the game (menus, dialogue, warps)
            if (!Context.IsPlayerFree)
            {
                foreach (var j in this.crew)
                {
                    j.Moving = false;
                    this.Animate(j);
                }
                return;
            }

            this.UpdateMoods(location, feet);
            this.UpdateFishing(location, feet);
            this.UpdateJobs(location, feet);

            float followMax = Math.Max(6f, player.getMovementSpeed() + 1.5f);
            for (int i = 0; i < this.crew.Count; i++)
            {
                var j = this.crew[i];
                if (j.TailTicks > 0 || this.HoldMood(j, feet))
                    Stand(j);
                else
                    this.Walk(location, j, i, feet, followMax);
                this.Animate(j);
            }
            this.SpreadOut();
        }

        private static void Stand(Junimo j)
        {
            j.Moving = false;
            j.Speed = 0f;
            j.Vel = Vector2.Zero;
        }

        /// <summary>One tick of walking: to the job or fishing spot, or after the player.</summary>
        private void Walk(GameLocation location, Junimo j, int slot, Vector2 feet, float followMax)
        {
            bool working = j.Job != null || j.Fish != null;
            Vector2 goal;
            float speed, stopAt;
            if (working)
            {
                goal = j.Fish?.Goal ?? j.Job!.Pixel;
                speed = WalkSpeed(j);
                stopAt = j.Fish != null ? 4f : j.Job!.Reach;
                // far away: hop through the spirit realm instead of a long walk
                if (Vector2.Distance(j.Pos, goal) > 16 * Game1.tileSize)
                    this.Jump(location, j, this.NearOpen(location, goal));
            }
            else
            {
                if (--j.WanderTicks <= 0)
                {
                    // while you stand around they stroll a little further
                    bool stroll = this.playerStill > 180;
                    int x = stroll ? 100 : 28, y = stroll ? 70 : 20;
                    j.WanderTicks = Game1.random.Next(200, 620);
                    j.Wander = new Vector2(Game1.random.Next(-x, x + 1), Game1.random.Next(-y, y + 1));
                }
                goal = this.FollowSpot(location, feet, slot, j.Wander);
                float gap = Vector2.Distance(j.Pos, goal);
                if (gap > 20 * Game1.tileSize)
                    this.Jump(location, j, goal); // left far behind (e.g. after a long job)
                speed = this.playerStill > 60 && gap < 4 * Game1.tileSize ? 1.5f * j.SpeedMul : Math.Clamp(gap / 14f, 1.2f, followMax);
                stopAt = 12f;
            }

            Vector2 delta = goal - j.Pos;
            float dist = delta.Length();
            bool was = j.Moving;
            j.Moving = dist > (working || was ? stopAt : stopAt + 26f);
            if (!j.Moving)
            {
                Stand(j);
                j.StuckTicks = 0;
                if (j.Fish is { Step: not FishStep.Walk and not FishStep.Carry } fishing)
                    FaceToward(j, fishing.Facing);
                else if (j.Job is { Kind: JobKind.CrabPot } potJob)
                    FaceToward(j, potJob.Tile * Game1.tileSize + new Vector2(32, 32) - j.Pos);
                else if (j.Job != null && dist > 1f)
                    FaceToward(j, delta);
                return;
            }

            bool direct = working && j.DirectTo == goal;
            if ((direct ? goal : this.NextWaypoint(location, j, goal, stopAt)) is not { } aim)
            {
                // no way there on foot
                Stand(j);
                j.StuckTicks++;
                if (working)
                    j.DirectTo = goal;
                if (working || dist > 4 * Game1.tileSize || j.StuckTicks > 240)
                    this.Jump(location, j, working ? this.NearOpen(location, goal) : goal);
                else if (j.StuckTicks == 40)
                    this.Express(j, "puzzled");
                return;
            }
            if (aim == j.Pos)
            {
                j.Moving = was; // waiting a tick or two for its turn to plan a route
                return;
            }

            bool final = aim == goal;
            Vector2 toAim = aim - j.Pos;
            float aimDist = Math.Max(0.01f, toAim.Length());
            j.Speed += (speed - j.Speed) * 0.2f;
            float go = Math.Min(Math.Max(j.Speed, 0.4f), final ? dist - stopAt + 0.5f : aimDist);
            Vector2 step = toAim / aimDist * go;
            if (!final || dist > stopAt + 24f)
            {
                // round the corners
                Vector2 soft = Vector2.Lerp(j.Vel, step, 0.3f);
                if (soft.LengthSquared() > 0.05f && this.CanStep(location, j.Pos, j.Pos + soft))
                    step = soft;
            }
            if (final && working && IsWater(location, j.Pos + step) && !this.Walkable(location, TileOf(j.Pos + step)) && !IsWater(location, goal))
            {
                // a job across water (e.g. a crab pot on the far shore): hop over instead of walking on it
                this.Jump(location, j, goal);
                return;
            }
            bool atJob = working && TileOf(j.Pos + step) == TileOf(goal);
            if (!direct && !atJob && !this.CanStep(location, j.Pos, j.Pos + step))
            {
                // slide along whatever is in the way, and plan again
                var alongX = new Vector2(step.X, 0);
                var alongY = new Vector2(0, step.Y);
                j.PathTick = -1000;
                if (Math.Abs(step.X) > 0.2f && this.CanStep(location, j.Pos, j.Pos + alongX))
                    step = alongX;
                else if (Math.Abs(step.Y) > 0.2f && this.CanStep(location, j.Pos, j.Pos + alongY))
                    step = alongY;
                else
                    step = Vector2.Zero;
                if (++j.StuckTicks > 120)
                {
                    if (working)
                        j.DirectTo = goal;
                    this.Jump(location, j, working ? this.NearOpen(location, goal) : goal);
                    return;
                }
            }
            else if (j.StuckTicks > 0)
                j.StuckTicks--;
            j.Vel = step;
            j.Pos += step;
            if (step != Vector2.Zero)
                TurnToward(j, step);
        }

        /// <summary>Poof here, poof there.</summary>
        private void Jump(GameLocation location, Junimo j, Vector2 to)
        {
            this.Poof(location, j.Pos, this.Tint(j));
            j.Pos = to;
            this.Poof(location, j.Pos, this.Tint(j));
            j.Path = null;
            j.PathFailed = false;
            j.StuckTicks = 0;
            Stand(j);
        }

        /// <summary>Two idle ones standing in each other drift apart.</summary>
        private void SpreadOut()
        {
            for (int a = 0; a < this.crew.Count; a++)
            {
                var j = this.crew[a];
                if (j.Moving || j.Job != null || j.Fish != null || j.Mood != null)
                    continue;
                for (int c = a + 1; c < this.crew.Count; c++)
                {
                    var o = this.crew[c];
                    if (o.Moving || Vector2.Distance(j.Pos, o.Pos) > 26f || !Game1.random.NextBool(0.02))
                        continue;
                    j.Wander = new Vector2(Game1.random.Next(40, 90) * (j.Pos.X < o.Pos.X ? -1 : 1), Game1.random.Next(-50, 51));
                    j.WanderTicks = Game1.random.Next(200, 500);
                }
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

        /// <summary>Facing while walking: only changes axis when the new direction clearly wins, so diagonals don't flicker.</summary>
        private static void TurnToward(Junimo j, Vector2 dir)
        {
            if (j.FaceLock > 0)
                j.FaceLock--;
            float x = Math.Abs(dir.X), y = Math.Abs(dir.Y);
            bool sideways = j.Facing is 1 or 3;
            if ((sideways ? y > x * 1.4f : x > y * 1.4f) && j.FaceLock == 0)
            {
                sideways = !sideways;
                j.FaceLock = 10;
            }
            if (sideways && x > 0.1f)
                j.Facing = dir.X > 0 ? 1 : 3;
            else if (!sideways && y > 0.1f)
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

        private void Animate(Junimo j)
        {
            float ms = (float)(Game1.currentGameTime?.ElapsedGameTime.TotalMilliseconds ?? 16.7);
            j.AnimMs += ms;
            j.Hop = (j.Hop + ms / 1000f * 9f) % (float)(Math.PI * 200);
            j.HopAmp += ((j.Moving ? 1f : 0f) - j.HopAmp) * 0.2f;
            j.Pace += ((j.Moving ? j.Vel.Length() : 0f) - j.Pace) * 0.2f;
            this.PickFrame(j, ms);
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
                RandomHue = Game1.random.Next(360),
                SpeedMul = OnByDefault(VariedKey) ? 0.75f + (float)Game1.random.NextDouble() * 0.55f : 1f,
                WanderTicks = Game1.random.Next(30, 200),
                Rest = 20 + slot * 8,
            };
            j.Pos = this.FollowSpot(location, feet, slot, j.Wander);
            j.MoodCool = Game1.random.Next(200, 900);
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
                layerDepth = (feet.Y + 4f) / 10000f,
            });
        }

        /// <summary>A happy emote (and maybe a sparkle and a meep).</summary>
        private void Cheer(GameLocation location, Junimo j, bool sparkle)
        {
            if (!this.Express(j, Game1.random.Choose("cheer", "laugh", "love", "dance")))
            {
                j.Emote = Game1.random.ChooseFrom(HappyEmotes);
                j.EmoteTicks = 75;
            }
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

        /// <summary>Depth in the game's sorted world step: the lower on screen the feet, the further in front.</summary>
        private static float DepthOf(Junimo j) => Math.Max(0f, j.Pos.Y / 10000f + j.Slot * 0.000001f);

        private void DrawCrew(SpriteBatch b)
        {
            if (this.crew.Count == 0 || this.crewLocation != Game1.currentLocation || !On(OnKey) || !CrewAllowed())
                return;

            if (!this.LoadSheet())
                return;
            var shadow = Game1.shadowTexture;
            double now = Game1.currentGameTime.TotalGameTime.TotalMilliseconds;
            var origin = new Vector2(this.sheet!.Feet[0], this.sheet.Feet[1]);

            foreach (var j in this.crew)
            {
                var src = this.FrameSource(j.Frame);
                // whole pixels, or the sprite shimmers while it walks
                Vector2 feet = Game1.GlobalToLocal(Game1.viewport, new Vector2((float)Math.Round(j.Pos.X), (float)Math.Round(j.Pos.Y)));
                float hop = (float)Math.Round(Math.Abs(Math.Sin(j.Hop)) * j.HopHeight * 0.3f * j.HopAmp);
                float depth = DepthOf(j);

                b.Draw(shadow, feet, shadow.Bounds, Color.White * 0.5f, 0f, new Vector2(shadow.Bounds.Center.X, shadow.Bounds.Center.Y),
                    3f - hop / 25f, SpriteEffects.None, Math.Max(0f, depth - 0.00002f));
                b.Draw(this.SheetFor(this.HueShift(j)), feet - new Vector2(0, hop), src, Color.White, 0f, origin, DrawScale,
                    j.Flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, depth);

                float top = 33 * DrawScale + 14 + hop;
                if (j.Held != null)
                {
                    var data = ItemRegistry.GetDataOrErrorItem(j.Held.QualifiedItemId);
                    float bob = (float)Math.Sin(now / 120.0 + j.Slot) * 3f;
                    float alpha = Math.Min(1f, j.HeldTicks / 15f);
                    b.Draw(data.GetTexture(), feet - new Vector2(0, top + bob), data.GetSourceRect(), Color.White * alpha, 0f,
                        new Vector2(8, 8), 2.5f, SpriteEffects.None, depth + 0.00002f);
                    top += 28;
                }
                if (j.Emote >= 0 && Game1.emoteSpriteSheet != null)
                {
                    int elapsed = 75 - j.EmoteTicks;
                    int index = j.Emote + Math.Min(3, elapsed / 5); // open the bubble, then hold its last frame
                    var sheet = Game1.emoteSpriteSheet;
                    var emoteSrc = new Rectangle(index * 16 % sheet.Width, index * 16 / sheet.Width * 16, 16, 16);
                    float alpha = Math.Min(1f, j.EmoteTicks / 10f);
                    b.Draw(sheet, feet - new Vector2(0, top + 12), emoteSrc, Color.White * alpha, 0f, new Vector2(8, 8), 3f, SpriteEffects.None, depth + 0.00003f);
                }
            }
        }
    }
}
