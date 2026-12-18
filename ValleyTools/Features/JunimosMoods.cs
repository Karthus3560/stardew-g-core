using System;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Extensions;

namespace ValleyTools.Features
{
    /// <summary>What the Onionlings feel: short expressions (wave, laugh, dance, sneeze, sad, proud and so on) picked from what is
    /// happening around them, and the long rests (sitting, sleeping) when you stand still. Pure visuals.</summary>
    internal sealed partial class JunimosModule
    {
        private static readonly float[] Turns = { 0f, 0.7f, -0.7f, 1.4f, -1.4f, 2.2f, -2.2f, 3.14f };

        private Vector2 lastFeet;
        private int playerStill;
        private int playerWalk;
        private int followFacing = 2;
        private int lastHealth = -1;
        private int startleCooldown;

        private static bool Resting(Junimo j) => j.Mood is "sit" or "sleep";

        /// <summary>Play an expression for a number of rounds. Workers are left alone; fishers and walkers only stop when forced.</summary>
        private bool Express(Junimo j, string pose, int rounds = 1, bool force = false)
        {
            if (!this.LoadSheet() || !this.sheet!.Poses.TryGetValue(pose, out var dirs) || !dirs.TryGetValue("down", out var frames))
                return false;
            if (j.Job != null || (!force && (j.Fish != null || j.Moving)))
                return false;
            j.Mood = pose;
            j.MoodMs = Resting(j) ? float.MaxValue : TotalMs(frames) * rounds;
            j.Pose = ""; // start from its first frame
            j.MoodCool = Game1.random.Next(360, 1300);
            return true;
        }

        /// <summary>Whether an Onionling stays where it is for its expression. Walking off ends it; a sleeper wakes with a start.</summary>
        private bool HoldMood(Junimo j, Vector2 feet)
        {
            if (j.Mood == null)
                return false;
            if (j.Fish != null)
                return true;
            float gap = Vector2.Distance(j.Pos, feet);
            if (gap <= (Resting(j) ? 4 : 6) * Game1.tileSize)
                return true;
            bool asleep = j.Mood == "sleep";
            j.Mood = null;
            return asleep && gap < 5 * Game1.tileSize && this.Express(j, "surprise", force: true);
        }

        /// <summary>Once per tick while the game runs: track the player and let the idle ones do something.</summary>
        private void UpdateMoods(GameLocation location, Vector2 feet)
        {
            var player = Game1.player;
            bool moved = Vector2.Distance(feet, this.lastFeet) > 0.5f;
            this.lastFeet = feet;
            this.playerStill = moved || player.UsingTool ? 0 : this.playerStill + 1;
            this.playerWalk = moved ? this.playerWalk + 1 : 0;
            if (this.playerWalk > 8)
                this.followFacing = player.FacingDirection; // turning on the spot doesn't send the crew running around you

            float ms = (float)Game1.currentGameTime.ElapsedGameTime.TotalMilliseconds;
            foreach (var j in this.crew)
            {
                j.SinceHit++;
                if (j.TailTicks > 0)
                    j.TailTicks--;
                else if (j.Mood != null && (j.MoodMs -= ms) <= 0f)
                    j.Mood = null;
            }

            // you got hurt, or lightning struck: they jump
            if (this.startleCooldown > 0)
                this.startleCooldown--;
            bool hurt = this.lastHealth > 0 && player.health < this.lastHealth;
            this.lastHealth = player.health;
            bool flash = Game1.isLightning && location.IsOutdoors && Game1.flashAlpha > 0.5f;
            if ((hurt || flash) && this.startleCooldown == 0)
            {
                this.startleCooldown = 300;
                foreach (var j in this.crew)
                {
                    if (j.Job == null && j.Fish == null && Game1.random.NextBool(0.65))
                        this.Express(j, "surprise", force: true);
                }
            }

            foreach (var j in this.crew)
            {
                if (j.Job != null || j.Fish != null || j.Moving || j.Mood != null || j.TailTicks > 0 || --j.MoodCool > 0)
                    continue;
                string pose = j.NextMood ?? this.PickMood(location, j, feet);
                bool caught = j.NextMood != null;
                j.NextMood = null;
                if (!this.Express(j, pose))
                    continue;
                if (pose == "yawn" && this.playerStill > 400)
                {
                    j.NextMood = "sleep";
                    j.MoodCool = 30;
                }
                if (caught || pose is not ("dance" or "laugh" or "yawn"))
                    continue;
                // catching: the ones next to it may join in
                foreach (var o in this.crew)
                {
                    if (o != j && o.Job == null && o.Fish == null && o.Mood == null && o.NextMood == null
                        && Vector2.Distance(o.Pos, j.Pos) < 150f && Game1.random.NextBool(0.45))
                    {
                        o.NextMood = pose;
                        o.MoodCool = Game1.random.Next(5, 35);
                    }
                }
            }
        }

        private string PickMood(GameLocation location, Junimo j, Vector2 feet)
        {
            var rng = Game1.random;
            bool late = Game1.timeOfDay >= 2200;
            if ((this.playerStill > 1500 || (late && this.playerStill > 480)) && rng.NextBool(0.6))
                return "yawn"; // sleep comes after it
            if (this.playerStill > 420 && rng.NextBool(0.4))
                return "sit";
            if (location.IsOutdoors && (location.IsWinterHere() || location.IsRainingHere()) && rng.NextBool(0.35))
                return rng.NextBool(0.6) ? "shiver" : "sneeze";
            if (late && rng.NextBool(0.4))
                return "yawn";
            if (Game1.player.health < Game1.player.maxHealth / 4 && rng.NextBool(0.5))
                return "sad";
            return rng.Next(100) switch
            {
                < 30 => "look",
                < 44 => "dance",
                < 57 => "laugh",
                < 68 => Vector2.Distance(j.Pos, feet) < 260f ? "wave" : "look",
                < 76 => "love",
                < 84 => "proud",
                < 91 => "cheer",
                < 96 => "sneeze",
                _ => "puzzled",
            };
        }

        /// <summary>How a job ended: a big one may earn a "phew" or a proud look.</summary>
        private void AfterJob(GameLocation location, Junimo j, Job job, int hits)
        {
            double r = Game1.random.NextDouble();
            if (job.Kind is JobKind.Tree or JobKind.Clump || hits >= 8)
            {
                if (r < 0.25)
                    this.Express(j, "phew");
                else if (r < 0.38)
                    this.Express(j, "proud");
                else if (r < 0.48)
                    this.Cheer(location, j, sparkle: true);
            }
            else if (job.Kind == JobKind.Harvest && r < 0.05)
                this.Express(j, "love");
            else if (r < 0.04)
                this.Cheer(location, j, sparkle: true);
        }

        /// <summary>How a catch feels: love for a rare one, sad for trash or one that got away.</summary>
        private void AfterCatch(GameLocation location, Junimo j, Item? item)
        {
            var rng = Game1.random;
            if (item == null)
            {
                if (rng.NextBool(0.5))
                    this.Express(j, rng.NextBool(0.5) ? "sad" : "puzzled", force: true);
            }
            else if (IsRare(item))
            {
                this.Express(j, "love", 2, force: true);
                this.Meep(location);
            }
            else if (IsTrash(item))
            {
                if (rng.NextBool(0.7))
                    this.Express(j, "sad", force: true);
            }
            else if (rng.NextBool(0.2))
                this.Express(j, rng.NextBool(0.5) ? "proud" : "cheer", force: true);
        }

        /************ where they stand ************/

        /// <summary>An open spot around the player for a follower: its own place in the group, turned or pulled in when
        /// something is in the way, so nobody heads for a car, a bush or the far side of a fence.</summary>
        private Vector2 FollowSpot(GameLocation location, Vector2 feet, int slot, Vector2 wander)
        {
            Vector2 want = this.FollowOffset(slot, this.followFacing) + wander;
            float len = want.Length();
            if (len < 1f)
                return feet;
            want /= len;
            float best = 0f;
            Vector2 spot = feet;
            foreach (float a in Turns)
            {
                float cos = (float)Math.Cos(a), sin = (float)Math.Sin(a);
                var dir = new Vector2(want.X * cos - want.Y * sin, want.X * sin + want.Y * cos);
                float open = this.OpenReach(location, feet, dir, len);
                if (open <= best + 4f)
                    continue;
                best = open;
                spot = feet + dir * open;
                if (open >= len * 0.95f)
                    break;
            }
            return spot;
        }

        /// <summary>How far one can walk from here in a direction before something blocks the way.</summary>
        private float OpenReach(GameLocation location, Vector2 from, Vector2 dir, float max)
        {
            Point start = TileOf(from);
            var side = new Vector2(-dir.Y, dir.X) * 10f;
            float good = 0f;
            bool Open(Vector2 q)
            {
                Point t = TileOf(q);
                return t == start || this.Walkable(location, t);
            }
            for (float s = Math.Min(8f, max); ; s = Math.Min(s + 8f, max))
            {
                Vector2 p = from + dir * s;
                if (!Open(p) || !Open(p + side) || !Open(p - side))
                    return good;
                good = s;
                if (s >= max)
                    return max;
            }
        }

        /// <summary>The walkable spot closest to a goal, on its own tile or one next to it; the goal itself when there is none.</summary>
        private Vector2 NearOpen(GameLocation location, Vector2 goal)
        {
            Point g = TileOf(goal);
            if (this.Walkable(location, g))
                return goal;
            Vector2 best = goal;
            float bestDist = float.MaxValue;
            foreach (var s in Steps)
            {
                var t = new Point(g.X + s.X, g.Y + s.Y);
                float d = Vector2.Distance(Center(t), goal);
                if (d < bestDist && this.Walkable(location, t))
                {
                    bestDist = d;
                    best = Center(t);
                }
            }
            return best;
        }

        /// <summary>Whether a step keeps it off blocked tiles (one already stuck inside something may walk out).</summary>
        private bool CanStep(GameLocation location, Vector2 from, Vector2 to)
        {
            Point a = TileOf(from), b = TileOf(to);
            return a == b || this.Walkable(location, b) || !this.Walkable(location, a);
        }
    }
}
