using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.Monsters;
using StardewValley.Tools;

namespace FearAndHunger
{
    /// <summary>
    /// What a slipping mind does. Everything here is drawn by the mod, never a real game monster,
    /// so nothing can end up in a save file.
    ///   under 70%  warnings in the chat, then worse; monsters push up out of the ground, stare, scream, sink back
    ///   30% and less  they climb out and hunt you: a slow, creeping chase, and a real bite when they reach you
    ///   you can hit them, but they never die: every hit makes them angrier, faster and louder
    ///   the longer one stays on screen, the more sanity it eats. Sanity 0 doesn't kill you; health 0 does.
    /// They only appear on open ground, and walls, fences, trees and furniture stop them.
    /// </summary>
    internal static class Shadows
    {
        private static Random R => Game1.random;
        private static ModConfig C => ModEntry.Instance.Config;

        /************ monster types ************/

        private sealed class Kind
        {
            public string Sheet = "";
            public bool Gore;            // the 64x64 Gore Crawler strip; the others are 128x128 sheets
            public float Scale = 1.5f, Speed = 95, Drain = 5;
            public int Damage = 6;
        }

        private static readonly Dictionary<string, Kind> Kinds = new()
        {
            ["crimson"] = new Kind { Sheet = "monster_crimson", Scale = 1.5f, Speed = 95, Damage = 6, Drain = 5 },
            ["shade"] = new Kind { Sheet = "monster_shade", Scale = 1.5f, Speed = 118, Damage = 4, Drain = 7 },
            ["pale"] = new Kind { Sheet = "monster_pale", Scale = 2f, Speed = 72, Damage = 10, Drain = 6 },
            ["gore"] = new Kind { Sheet = "gore_crawler", Gore = true, Scale = 2f, Speed = 85, Damage = 7, Drain = 6 },
        };

        // rows of the 128x128 sheets (see tools/fh_monster.py)
        private const int RowSit = 0, RowStand = 1, RowIdle = 2, RowWalk = 3, RowAttack = 5, RowHurt = 7;
        private static readonly int[] RowLen = { 12, 8, 12, 15, 15, 8, 11, 6, 10 };

        private sealed class Mon
        {
            public string Kind = "";
            public Vector2 Pos, Push;
            public string State = "pool";
            public float T, Anim, Pool, Hold, Cool, Walk = 1.5f, GrowlIn = 4, Flash;
            public int Rage;
            public bool Hunter, Dead, Right, Struck, Prophet;
            public string? Speech;     // a bloody bubble above its head
            public float SpeechT;
            public float Life;
        }

        private sealed class Bit
        {
            public Vector2 Pos, Vel;
            public float Life;
            public Color Color;
        }

        private static readonly List<Mon> Mons = new();
        private static readonly List<Bit> Bits = new();
        private static readonly Dictionary<string, float> NpcCooldown = new();
        private static Texture2D? vignette, blob;
        private static float riseTimer = 6, huntTimer = 4, heartTimer = 1, voiceTimer = 20, screamTimer = 15, villagerTimer = 3, sky;
        private static float prophetTimer = 20, blink, blinkLen = 0.35f, scare, dark;
        private static int scareFrame, scareLayout;
        private static bool scareFlip, blinkMoved;
        private static Texture2D? lid;
        private static bool swinging;
        private static ICue? dread;
        private static bool musicReset;

        /************ update ************/

        public static void Update(float dt)
        {
            float s = Needs.Sanity;
            if (!(C.Enabled && C.Sanity))
            {
                if (Mons.Count > 0)
                    Clear();
                StopDread();
                if (!musicReset) { ResetMusic(); musicReset = true; }
                dark = 0; sky = 0;
                return;
            }
            musicReset = false;
            UpdateDread(s);
            bool paused = Game1.eventUp || Game1.isFestival() || Game1.activeClickableMenu != null || !Context.IsPlayerFree || Game1.killScreen;
            if (paused)
                return;

            var feet = Game1.player.getStandingPosition();

            // they push up out of the ground and watch
            if (C.Hallucinations && s < 35)
            {
                riseTimer -= dt;
                if (riseTimer <= 0)
                {
                    riseTimer = 22 - (35 - s) / 35 * 12 + (float)R.NextDouble() * 6;
                    if (Mons.Count(m => !m.Hunter && !m.Prophet) < (s <= 30 ? 2 : 1))
                        Peek();
                }
            }

            // the God of Flesh: a prophet, not a hunter. He shows up more the further you slip, to warn you.
            if (C.Hallucinations && s < 80)
            {
                prophetTimer -= dt;
                if (prophetTimer <= 0)
                {
                    prophetTimer = 25 + s * 0.8f + (float)R.NextDouble() * 20;
                    if (!Mons.Any(m => m.Prophet))
                        Prophet();
                }
            }

            // the hunt
            if (C.ShadowAttacks && s <= 30)
            {
                int cap = 1 + (int)((30 - s) / 10);
                huntTimer -= dt;
                if (huntTimer <= 0)
                {
                    huntTimer = 8 + s * 0.4f + (float)R.NextDouble() * 6;
                    if (Mons.Count(m => m.Hunter) < cap)
                        Spawn(null);
                }
            }

            // signs, then voices
            if (C.Messages && s < 70)
            {
                voiceTimer -= dt;
                if (voiceTimer <= 0)
                {
                    voiceTimer = s >= 50 ? 70 + (float)R.NextDouble() * 40 : s >= 25 ? 40 + (float)R.NextDouble() * 30 : 14 + (float)R.NextDouble() * 20;
                    Voice();
                }
            }
            if (s <= 20)
            {
                heartTimer -= dt;
                if (heartTimer <= 0)
                {
                    heartTimer = 0.55f + s * 0.03f;
                    Game1.playSound("fh_heart");
                }
            }
            if (s <= 45)
            {
                screamTimer -= dt;
                if (screamTimer <= 0)
                {
                    screamTimer = s <= 20 ? 14 + (float)R.NextDouble() * 16 : 35 + (float)R.NextDouble() * 30;
                    Game1.playSound(s <= 20 ? R.Choose("fh_scream", "fh_sting", "fh_growl", "fh_laugh", "fh_moan") : R.Choose("fh_sting", "fh_growl", "fh_moan"));
                }
            }

            CheckSwing(feet);
            foreach (var m in Mons.ToList())
                UpdateMon(m, dt, feet);
            Mons.RemoveAll(m => m.Dead);

            // the longer they stay in sight, the more of you they take
            float seen = 0;
            foreach (var m in Mons)
                if (m.State is not ("pool" or "hide") && Utility.isOnScreen(m.Pos, 32))
                    seen += m.Prophet ? 0 : m.Hunter ? 0.12f : 0.06f;
            if (seen > 0)
                Needs.AddSanity(-seen * dt * C.Rate);

            foreach (var b in Bits)
            {
                b.Life -= dt;
                b.Pos += b.Vel * dt;
                b.Vel.Y += 300 * dt;
            }
            Bits.RemoveAll(b => b.Life <= 0);

            UpdateDarkness(dt, s);

            villagerTimer -= dt;
            if (villagerTimer <= 0)
            {
                villagerTimer = 2.5f;
                if (C.VillagerReactions)
                    VillagersNotice(false);
            }
        }

        /************ where things may appear, and what ************/

        /// <summary>The monsters that belong in this place.</summary>
        private static string PickKind()
        {
            var loc = Game1.currentLocation;
            bool deep = loc is StardewValley.Locations.MineShaft or StardewValley.Locations.VolcanoDungeon || loc?.Name is "SkullCave" or "Sewer" or "BugLand" or "WitchSwamp";
            bool night = Game1.timeOfDay >= 1800;
            var pool = new List<string>();
            if (deep)
                pool.AddRange(new[] { "crimson", "shade", "shade", "pale" });
            else if (loc?.IsOutdoors == true)
            {
                pool.AddRange(new[] { "crimson", "crimson", "shade", "pale" });
                if (night)
                    pool.AddRange(new[] { "shade", "shade", "pale" });
            }
            else
                pool.AddRange(new[] { "shade", "shade", "crimson" }); // indoors: things that hide in corners
            return R.Choose(pool.ToArray());
        }

        private static bool IsBig(Mon m) => m.Kind is "pale" or "gore";

        private static Rectangle Box(Vector2 feet, bool big) => big
            ? new Rectangle((int)feet.X - 26, (int)feet.Y - 20, 52, 32)
            : new Rectangle((int)feet.X - 20, (int)feet.Y - 14, 40, 24);

        /// <summary>Would something solid (a wall, fence, tree, rock, furniture, building, water) be in the way?</summary>
        private static bool Blocked(Vector2 feet, bool big)
        {
            var loc = Game1.currentLocation;
            if (loc == null)
                return true;
            int tx = (int)feet.X / 64, ty = (int)feet.Y / 64;
            if (!loc.isTileOnMap(new Vector2(tx, ty)) || loc.isWaterTile(tx, ty))
                return true;
            try
            {
                return loc.isCollidingPosition(Box(feet, big), Game1.viewport, false, 0, false, null, false, false, true, true);
            }
            catch
            {
                return !loc.isTilePassable(new Vector2(tx, ty));
            }
        }

        /// <summary>A free, open tile on screen, some tiles away from the player.</summary>
        private static Vector2? OpenSpot(float minTiles, float maxTiles, bool big)
        {
            var loc = Game1.currentLocation;
            if (loc == null)
                return null;
            var me = Game1.player.Tile;
            var vp = Game1.viewport;
            for (int i = 0; i < 60; i++)
            {
                double a = R.NextDouble() * Math.PI * 2;
                float d = minTiles + (float)R.NextDouble() * (maxTiles - minTiles);
                var tile = new Vector2((int)Math.Round(me.X + Math.Cos(a) * d), (int)Math.Round(me.Y + Math.Sin(a) * d * 0.7));
                var pos = tile * 64 + new Vector2(32, 44);
                if (pos.X < vp.X + 64 || pos.X > vp.X + vp.Width - 64 || pos.Y < vp.Y + 200 || pos.Y > vp.Y + vp.Height - 8)
                    continue;
                if (!loc.isTileOnMap(tile) || loc.isWaterTile((int)tile.X, (int)tile.Y) || !loc.isTilePassable(tile))
                    continue;
                if (loc.IsTileOccupiedBy(tile) || Blocked(pos, big))
                    continue;
                if (Mons.Any(m => Vector2.Distance(m.Pos, pos) < 128))
                    continue;
                return pos;
            }
            return null;
        }

        /// <summary>Move, sliding along walls. False when it couldn't move at all.</summary>
        private static bool Move(Mon m, Vector2 delta)
        {
            bool big = IsBig(m);
            if (delta == Vector2.Zero)
                return true;
            if (!Blocked(m.Pos + delta, big)) { m.Pos += delta; return true; }
            if (delta.X != 0 && !Blocked(m.Pos + new Vector2(delta.X, 0), big)) { m.Pos.X += delta.X; return true; }
            if (delta.Y != 0 && !Blocked(m.Pos + new Vector2(0, delta.Y), big)) { m.Pos.Y += delta.Y; return true; }
            return false;
        }

        /************ spawning ************/

        /// <summary>One comes up out of the ground, stares, maybe screams, and goes back down.</summary>
        public static void Peek()
        {
            string kind = PickKind();
            if (OpenSpot(4, 9, kind is "pale" or "gore") is not { } pos)
                return;
            var m = new Mon { Kind = kind, Pos = pos, Hold = 1 + (float)R.NextDouble() * 1.2f, Right = Game1.player.getStandingPosition().X > pos.X };
            Mons.Add(m);
            if (Needs.Sanity <= 50 && R.NextDouble() < 0.4 && C.Messages)
                SayLine(m, Tiers[Needs.Sanity >= 25 ? 1 : 2].lines);
        }

        /// <summary>The God of Flesh steps out of nowhere, says his piece, and is gone. He never attacks.</summary>
        public static void Prophet()
        {
            if (Mons.Any(m => m.Prophet))
                return;
            if (OpenSpot(3, 6, true) is not { } pos)
                return;
            Mons.Add(new Mon { Kind = "gore", Pos = pos, Prophet = true, State = "appear", Hold = 5 + (float)R.NextDouble() * 2, Right = Game1.player.getStandingPosition().X > pos.X });
            if (R.NextDouble() < 0.5)
                Game1.playSound("fh_sting");
        }

        private static readonly string[] ProphetCalm = { Tr.N("I am only a warning, child."), Tr.N("Mind yourself, child."), Tr.N("Eat. Sleep. Stay among people."), Tr.N("Something stirs under your farm."), Tr.N("Don't wander alone at night.") };
        private static readonly string[] ProphetUneasy = { Tr.N("They're waking up beneath you."), Tr.N("Rest, child. Before they come."), Tr.N("Go home. Talk to someone."), Tr.N("I can smell your fear."), Tr.N("You are slipping, kid.") };
        private static readonly string[] ProphetLate = { Tr.N("I told you, kid."), Tr.N("I warned you."), Tr.N("They are already here."), Tr.N("Too late to run. Go to sleep."), Tr.N("Did you listen? No."), Tr.N("I told you. I TOLD you.") };

        private static string ProphetLine()
        {
            float s = Needs.Sanity;
            if (C.Hunger && Needs.Hunger < 25 && R.NextDouble() < 0.5) return Tr.N("Eat, child. Your body is failing you.");
            if (C.Thirst && Needs.Thirst < 25 && R.NextDouble() < 0.5) return Tr.N("Drink. Clean water, child.");
            if (Game1.timeOfDay >= 2200 && R.NextDouble() < 0.5) return Tr.N("Go to sleep, kid.");
            return R.Choose(s < 30 ? ProphetLate : s < 60 ? ProphetUneasy : ProphetCalm);
        }

        private static void UpdateProphet(Mon m, float d)
        {
            switch (m.State)
            {
                case "appear":   // flickers into being
                    if (m.T > 0.4f) { Go(m, "preach"); SayLine(m, new[] { ProphetLine() }); m.SpeechT = 4.5f; }
                    break;
                case "preach":
                    m.Hold -= 1f / 60f;
                    if (d < 130) { Scare(m); break; }
                    if (m.T > 2.6f && m.Speech == null && m.Hold > 1.5f) { SayLine(m, new[] { ProphetLine() }); m.SpeechT = 3.5f; }
                    if (m.Hold <= 0) Go(m, "vanish");
                    break;
                case "vanish":
                    if (m.T > 0.4f) m.Dead = true;
                    break;
            }
        }

        /// <summary>Come too close and he screams in your face, then he's gone.</summary>
        private static void Scare(Mon m)
        {
            scare = 0.75f;
            scareFrame = R.Choose(1, 2, 4, 5, 6, 7);
            scareLayout = R.Next(5);
            scareFlip = R.NextDouble() < 0.5;
            Game1.playSound(R.Choose("fh_scream", "fh_roar"));
            Game1.hitShakeTimer = 400;
            Burst(m.Pos + new Vector2(0, -50), 24, new Color(120, 10, 20));
            m.Dead = true;
            Needs.AddSanity(-3);
        }

        /// <summary>One climbs out and hunts you.</summary>
        public static void Spawn(string? kind)
        {
            if (kind == "gore")
            {
                Prophet();
                return;
            }
            kind ??= PickKind();
            if (OpenSpot(5, 8.5f, kind is "pale" or "gore") is { } pos)
                Mons.Add(new Mon { Kind = kind, Pos = pos, Hunter = true, Life = 40 + (float)R.NextDouble() * 20, Right = Game1.player.getStandingPosition().X > pos.X });
        }

        /************ behaviour ************/

        private static float Speed(Mon m) => Kinds[m.Kind].Speed * (1 + 0.2f * m.Rage);

        private static void Go(Mon m, string state)
        {
            m.State = state;
            m.T = 0;
        }

        private static void UpdateMon(Mon m, float dt, Vector2 feet)
        {
            var k = Kinds[m.Kind];
            m.T += dt;
            m.Anim += dt;
            m.Flash = Math.Max(0, m.Flash - dt);
            if (m.SpeechT > 0 && (m.SpeechT -= dt) <= 0)
                m.Speech = null;
            m.Cool = Math.Max(0, m.Cool - dt);
            if (m.Push != Vector2.Zero)
            {
                if (!Move(m, m.Push * dt))
                    m.Push = Vector2.Zero;
                m.Push *= (float)Math.Pow(0.02, dt);
                if (m.Push.Length() < 10)
                    m.Push = Vector2.Zero;
            }
            var to = feet - m.Pos;
            float d = Math.Max(1, to.Length());
            if (m.State is not ("hide" or "pool") && Math.Abs(to.X) > 8)
                m.Right = to.X > 0;
            if (m.Prophet)
            {
                UpdateProphet(m, d);
                return;
            }

            switch (m.State)
            {
                case "pool":   // the ground darkens
                    float poolT = m.Hunter ? 0.7f : 0.35f;
                    m.Pool = Math.Min(1, m.T / poolT);
                    if (m.T > poolT)
                    {
                        if (m.Hunter) { Go(m, "rise"); Game1.playSound("fh_rise"); }
                        else { Go(m, "peekup"); if (R.NextDouble() < 0.5) Game1.playSound("fh_rise"); }
                    }
                    break;

                // a watcher: just the head and shoulders, quick up, a look, quick down
                case "peekup":
                    if (m.T > 0.35f) Go(m, "peek");
                    break;
                case "peek":
                    m.Hold -= dt;
                    if (d < 170) { Go(m, "peekdown"); break; }
                    if (m.Hold <= 0)
                    {
                        if (R.NextDouble() < 0.85) { Go(m, "peekroar"); Game1.playSound(R.Choose("fh_scream", "fh_roar")); }
                        else Go(m, "peekdown");
                    }
                    break;
                case "peekroar":
                    if (m.T > 0.8f) Go(m, "peekdown");
                    break;
                case "peekdown":
                    if (m.T > 0.25f)
                    {
                        m.Pool -= dt * 3;
                        if (m.Pool <= 0) m.Dead = true;
                    }
                    break;

                case "rise":   // climbs up out of it
                    if (m.T > 1.3f)
                    {
                        if (m.Hunter) { Go(m, "chase"); Game1.playSound("fh_roar"); }
                        else Go(m, "stare");
                    }
                    break;

                case "stare":  // a watcher: looks at you, sometimes screams, then goes
                    m.Pool = Math.Max(0.4f, m.Pool - dt);
                    m.Hold -= dt;
                    if (d < 150) { Go(m, "hide"); break; }
                    if (m.Hold <= 0)
                    {
                        if (Needs.Sanity <= 45 && R.NextDouble() < 0.6) { Go(m, "roar"); Game1.playSound("fh_scream"); }
                        else Go(m, "hide");
                    }
                    break;

                case "roar":
                    if (m.T > 1.2f) Go(m, "hide");
                    break;

                case "chase":  // a slow, creeping hunt: walk, stop and stare, walk again
                    m.Pool = Math.Max(0, m.Pool - dt);
                    m.Life -= dt;
                    m.GrowlIn -= dt;
                    if (m.GrowlIn <= 0)
                    {
                        m.GrowlIn = 6 + (float)R.NextDouble() * 8 - m.Rage;
                        if (Utility.isOnScreen(m.Pos, 64))
                            Game1.playSound("fh_growl");
                    }
                    if ((m.Life <= 0 && m.Rage == 0) || Needs.Sanity > 45 || d > 64 * 16) { Go(m, "hide"); break; }
                    float reach = IsBig(m) ? 92 : 78;
                    if (d < reach && m.Cool <= 0) { Go(m, "windup"); break; }
                    m.Walk -= dt;
                    if (m.Walk > 0 || m.Rage > 1)
                        Move(m, to / d * Speed(m) * dt);
                    else if (m.Walk < (m.Rage == 0 ? -0.9f : -0.4f))
                        m.Walk = 1.2f + (float)R.NextDouble() * 1.4f;   // done staring, moving again
                    break;

                case "windup": // rears back
                    if (m.T == dt && R.NextDouble() < 0.3) Game1.playSound("fh_roar");
                    float wind = Math.Max(0.2f, 0.5f - m.Rage * 0.06f);
                    if (m.T > wind) { Go(m, "strike"); m.Struck = false; }
                    break;

                case "strike":
                    if (!m.Struck && m.T > 0.12f)
                    {
                        m.Struck = true;
                        if (d < (IsBig(m) ? 104 : 90))
                            Bite(m, k);
                    }
                    if (m.T > 0.4f) { Go(m, "chase"); m.Cool = 1.1f; m.Walk = 1; }
                    break;

                case "hurt":
                    if (m.T > 0.45f) { Go(m, "chase"); m.Walk = 2; m.Cool = 0.3f; }
                    break;

                case "hide":   // back down into the ground
                    m.Pool = Math.Min(1, m.Pool + dt * 2);
                    if (m.T > 1.1f)
                    {
                        m.Pool -= dt * 3;
                        if (m.T > 1.6f) m.Dead = true;
                    }
                    break;
            }
        }

        private static void Bite(Mon m, Kind k)
        {
            Burst(Game1.player.getStandingPosition(), 18, new Color(120, 10, 20));
            Game1.playSound("fh_hit");
            Hurt(k.Damage + m.Rage, k.Drain);
            if (R.NextDouble() < 0.35 && C.Messages)
                SayLine(m, Tiers[2].lines);
            NearbyNpcsGasp();
        }

        /// <summary>Says something in a bloody bubble above its head (instead of the chat). The lines are English
        /// (marked with Tr.N); the one picked is translated here, then "@" becomes the player's name.</summary>
        private static void SayLine(Mon m, string[] lines)
        {
            m.Speech = Tr.T(R.Choose(lines)).Replace("@", Game1.player.Name);
            m.SpeechT = 3.2f;
        }

        /// <summary>Real damage: it can kill you, like any monster.</summary>
        private static void Hurt(int health, float sanity)
        {
            var p = Game1.player;
            p.takeDamage(health, true, null);
            Game1.hitShakeTimer = 250;
            Needs.AddSanity(-sanity);
        }

        /************ fighting back (it doesn't work) ************/

        private static void CheckSwing(Vector2 feet)
        {
            var p = Game1.player;
            bool now = p.UsingTool && p.CurrentTool is MeleeWeapon;
            if (now && !swinging)
            {
                var facing = p.FacingDirection switch { 0 => new Vector2(0, -1), 1 => new Vector2(1, 0), 2 => new Vector2(0, 1), _ => new Vector2(-1, 0) };
                var at = feet + facing * 56;
                foreach (var m in Mons.Where(m => m.State is not ("pool" or "hide")).ToList())
                    if (Vector2.Distance(at, m.Pos + new Vector2(0, -24)) < 100)
                    {
                        if (m.Prophet)
                        {
                            if (m.State != "vanish") { SayLine(m, new[] { Tr.N("You can't cut a warning, kid.") }); Go(m, "vanish"); Game1.playSound("fh_laugh"); }
                        }
                        else
                            Struck(m, facing);
                    }
            }
            swinging = now;
        }

        private static readonly string[][] Taunts =
        {
            new[] { Tr.N("that tickles"), Tr.N("you think you can hurt us, kid?"), Tr.N("again. do it again."), Tr.N("we felt that. we liked it.") },
            new[] { Tr.N("you think you can kill us, kid?"), Tr.N("you can't get rid of us"), Tr.N("we were here before your farm"), Tr.N("every swing makes us hungrier") },
            new[] { Tr.N("YOU THINK YOU CAN GET RID OF US?"), Tr.N("WE DON'T DIE, @"), Tr.N("WE WILL WEAR YOUR SKIN"), Tr.N("RUN. RUN. RUN.") },
        };

        private static void Struck(Mon m, Vector2 dir)
        {
            m.Rage = Math.Min(5, m.Rage + 1);
            m.Hunter = true;                  // hitting a watcher makes it hunt you
            m.Life = Math.Max(m.Life, 30);
            m.Push = dir * 380;
            m.Flash = 0.3f;
            Go(m, "hurt");
            Burst(m.Pos + new Vector2(0, -40), 14, Kinds[m.Kind].Gore || m.Kind == "crimson" ? new Color(110, 10, 22) : new Color(30, 20, 44));
            Game1.playSound("hitEnemy");
            DelayedAction.functionAfterDelay(() => Game1.playSound(m.Rage >= 3 ? R.Choose("fh_scream", "fh_roar") : R.Choose("fh_roar", "fh_growl")), 120);
            if (C.Messages)
            {
                SayLine(m, Taunts[Math.Min(2, (m.Rage - 1) / 2)]);
            }
            NearbyNpcsGasp();
        }

        private static void Burst(Vector2 at, int n, Color color)
        {
            for (int i = 0; i < n; i++)
                Bits.Add(new Bit
                {
                    Pos = at - new Vector2(0, (float)R.NextDouble() * 40),
                    Vel = new Vector2(((float)R.NextDouble() - 0.5f) * 220, -(float)R.NextDouble() * 160),
                    Life = 0.4f + (float)R.NextDouble() * 0.5f,
                    Color = color,
                });
        }

        /************ voices, villagers ************/

        private static readonly (string who, Color color, string[] lines)[] Tiers =
        {
            // 70..50: a warning, still on your side
            (Tr.N("a voice"), new Color(160, 160, 190), new[]
            {
                Tr.N("don't let yourself get scared."), Tr.N("stay calm, child."), Tr.N("eat something warm. talk to someone."),
                Tr.N("something is watching the farm."), Tr.N("stay in the light."), Tr.N("don't stay out after dark."),
                Tr.N("go home and rest, child."), Tr.N("you haven't spoken to anyone in a while."), Tr.N("drink clean water."),
            }),
            // 50..25: something else is talking now
            (Tr.N("???"), new Color(190, 120, 200), new[]
            {
                Tr.N("it's getting closer"), Tr.N("did you hear that?"), Tr.N("they know your name"), Tr.N("don't look at the ground"),
                Tr.N("@... come here"), Tr.N("the ground is soft here"), Tr.N("who's that behind you?"), Tr.N("you're not alone out here"),
                Tr.N("they only come when you're tired"), Tr.N("listen. under your feet."),
            }),
            // under 25: threats
            (Tr.N("???"), new Color(228, 82, 74), new[]
            {
                Tr.N("we see you"), Tr.N("you can't stay awake forever"), Tr.N("your bottle is empty"), Tr.N("they can't hear you"),
                Tr.N("one more step"), Tr.N("don't look behind you"), Tr.N("we are hungry too"), Tr.N("the lights go out soon"), Tr.N("closer"),
                Tr.N("why did you leave me here"), Tr.N("it's cold down here"), Tr.N("they're under the floor"), Tr.N("@"), Tr.N("@... @..."),
                Tr.N("count the shadows"), Tr.N("we were farmers once"), Tr.N("don't sleep"),
            }),
        };

        private static readonly string[] Others = { Tr.N("a child"), Tr.N("Mother"), Tr.N("Grandpa"), Tr.N("someone"), Tr.N("it") };

        public static void Voice()
        {
            float s = Needs.Sanity;
            var tier = Tiers[s >= 50 ? 0 : s >= 25 ? 1 : 2];
            string who = Tr.T(s < 25 && R.NextDouble() < 0.4 ? R.Choose(Others) : tier.who);
            string line = Tr.T(R.Choose(tier.lines)).Replace("@", Game1.player.Name);
            Game1.chatBox?.addMessage($"{who}: {line}", tier.color);
            if (s < 50)
                Game1.playSound(R.Choose("fh_ghost", "fh_whisper", "fh_voices"));
            else
                Game1.playSound("fh_whisper");
        }

        private static readonly Dictionary<string, string[]> NpcLines = new()
        {
            ["sky"] = new[] { Tr.N("The sky just went dark..."), Tr.N("What's going on?!"), Tr.N("Is it an eclipse?"), Tr.N("Everyone, get inside!"), Tr.N("The lights... they keep flickering.") },
            ["you"] = new[] { Tr.N("Are you okay, @?"), Tr.N("@, you're white as a ghost."), Tr.N("Who are you running from?!"), Tr.N("@, there's nothing there!"), Tr.N("You look pale, @. Get some rest."), Tr.N("Drink some water, @. Please."), Tr.N("Come sit with me a while, @.") },
            ["sound"] = new[] { Tr.N("Did you see that?!"), Tr.N("What was that?!"), Tr.N("Did something just... move?"), Tr.N("I heard something."), Tr.N("What's happening?!"), Tr.N("@, what are you swinging at?!") },
        };

        private static bool CanTalk(NPC n) => n is not Monster && n.IsVillager && n.CanSocialize && !n.IsInvisible;

        private static bool Say(NPC npc, string kind)
        {
            if (NpcCooldown.TryGetValue(npc.Name, out float until) && until > Game1.currentGameTime.TotalGameTime.TotalSeconds)
                return false;
            NpcCooldown[npc.Name] = (float)Game1.currentGameTime.TotalGameTime.TotalSeconds + 18;
            npc.showTextAboveHead(Tr.T(R.Choose(NpcLines[kind])).Replace("@", Game1.player.Name));
            npc.faceTowardFarmerForPeriod(3000, 4, false, Game1.player);
            if (R.NextDouble() < 0.5)
                npc.doEmote(R.NextDouble() < 0.5 ? 8 : 28);
            return true;
        }

        private static void NearbyNpcsGasp()
        {
            if (!C.VillagerReactions)
                return;
            foreach (var n in Game1.currentLocation.characters.Where(CanTalk).Where(n => Vector2.Distance(n.Tile, Game1.player.Tile) < 12).Take(3))
                if (R.NextDouble() < 0.6)
                    Say(n, "sound");
        }

        public static bool VillagersNotice(bool force)
        {
            var who = Game1.player;
            float s = Needs.Sanity;
            bool low = s < 50 || (C.Hunger && Needs.Hunger < 15) || (C.Thirst && Needs.Thirst < 15);
            if (!force && (!low || R.NextDouble() > 0.4))
                return false;
            var npcs = who.currentLocation?.characters.Where(CanTalk).OrderBy(n => Vector2.Distance(n.Tile, who.Tile)).ToList();
            if (npcs == null || npcs.Count == 0)
                return false;
            var near = npcs.FirstOrDefault(n => Vector2.Distance(n.Tile, who.Tile) <= (force ? 14 : 4));
            if (!force && s <= 20 && who.currentLocation!.IsOutdoors && R.NextDouble() < 0.6)
            {
                var any = npcs.Where(n => Utility.isOnScreen(n.Position, 0)).OrderBy(_ => R.Next()).FirstOrDefault();
                return any != null && Say(any, "sky");
            }
            return near != null && Say(near, "you");
        }

        /************ failing light, dread ************/

        private static void UpdateDarkness(float dt, float s)
        {
            bool weird = C.Hallucinations && s <= 25 && Game1.currentLocation?.IsOutdoors == true;
            sky += ((weird ? 1 : 0) - sky) * Math.Min(1, dt * 0.6f);
            // the world gets darker as your mind goes: up to 40% darker at 0%
            float want = C.Hallucinations ? 0.4f * Math.Clamp((85 - s) / 85f, 0, 1) : 0;
            dark += (want - dark) * Math.Min(1, dt * 0.5f);
            // now and then you blink, slow and heavy, and when your eyes open they've moved
            if (blink > 0)
            {
                blink = Math.Max(0, blink - dt);
                if (!blinkMoved && blink < blinkLen * 0.5f)
                {
                    blinkMoved = true;
                    Teleport();
                }
            }
            else if (C.Hallucinations && s <= 30 && R.NextDouble() < dt * (s <= 10 ? 0.1 : 0.05))
            {
                blinkLen = 0.3f + (float)R.NextDouble() * 0.25f;
                blink = blinkLen;
                blinkMoved = false;
            }
            scare = Math.Max(0, scare - dt);
        }

        /// <summary>While your eyes are shut, everything out there moves somewhere else.</summary>
        private static void Teleport()
        {
            foreach (var m in Mons.Where(m => m.State is not ("pool" or "hide" or "vanish" or "peekdown")))
            {
                bool big = IsBig(m);
                var spot = m.Hunter ? OpenSpot(2.5f, 5.5f, big) : OpenSpot(3, 8, big);
                if (spot is not { } pos)
                    continue;
                m.Pos = pos;
                m.Push = Vector2.Zero;
                m.Pool = m.Hunter ? 0 : Math.Max(m.Pool, 0.6f);
                m.Right = Game1.player.getStandingPosition().X > pos.X;
            }
        }

        /// <summary>A low, slow, muffled bed of the monster sounds under the music, louder as sanity falls.</summary>
        private static void UpdateDread(float s)
        {
            // the valley's own music slows and drops in pitch as sanity falls (from 90%)
            try
            {
                if (Game1.currentSong is { } song)
                {
                    float target = C.Music && s < 90 && Context.IsWorldReady ? -0.75f * (float)Math.Pow((90 - s) / 90f, 1.1) : 0f;
                    if (Math.Abs(song.Pitch - target) > 0.002f)
                        song.Pitch += (target - song.Pitch) * 0.02f;
                }
            }
            catch { }
            bool want = C.Music && s < 55 && !Game1.eventUp && Context.IsWorldReady;
            if (!want)
            {
                StopDread();
                return;
            }
            try
            {
                if (dread == null || dread.IsStopped)
                {
                    dread = Game1.soundBank.GetCue("fh_dread");
                    dread.Play();
                }
                dread.Volume = Math.Clamp(0.25f + (55 - s) / 55f * 0.75f, 0, 1);
            }
            catch
            {
                dread = null;
            }
        }

        /// <summary>Put the valley's music back to normal speed.</summary>
        public static void ResetMusic()
        {
            try { if (Game1.currentSong is { } song) song.Pitch = 0; } catch { }
        }

        public static void StopDread()
        {
            try { dread?.Stop(AudioStopOptions.AsAuthored); } catch { }
            dread = null;
        }

        /************ draw ************/

        private static Texture2D? Tex(string name) => ModEntry.Instance.Icon(name);

        private static void Rect(SpriteBatch b, Vector2 world, int w, int h, Color c)
        {
            var l = Game1.GlobalToLocal(Game1.viewport, world);
            b.Draw(Game1.staminaRect, new Rectangle((int)l.X, (int)l.Y, w, h), c);
        }

        public static void DrawWorld(SpriteBatch b)
        {
            if (!(C.Enabled && C.Sanity))
                return;
            var vp = Game1.viewport;

            // the world gets darker (the monsters drawn after this don't)
            if (dark > 0.005f)
                b.Draw(Game1.staminaRect, new Rectangle(0, 0, vp.Width, vp.Height), new Color(6, 2, 10) * dark);
            if (sky > 0.01f)
                b.Draw(Game1.staminaRect, new Rectangle(0, 0, vp.Width, vp.Height), new Color(16, 8, 40) * (sky * 0.3f));

            foreach (var m in Mons.OrderBy(m => m.Pos.Y))
                DrawMon(b, m);
            foreach (var m in Mons.Where(m => m.Speech != null))
                DrawSpeech(b, m);
            foreach (var bit in Bits)
                Rect(b, bit.Pos, 8, 8, bit.Color * Math.Min(1, bit.Life * 2));
        }

        /// <summary>How much of a watcher is out of the ground: nothing at 0, head and half the body at 1.</summary>
        private static float Peak(Mon m, float t)
        {
            float top = Kinds[m.Kind].Gore ? 0.1f : 0.3f, half = Kinds[m.Kind].Gore ? 0.6f : 0.68f;
            t = 1 - (1 - t) * (1 - t);   // ease out: pops up fast
            return top + (half - top) * t;
        }

        /// <summary>Which frame (row, col) and how much of it is above ground.</summary>
        private static (int row, int col, float reveal) Frame(Mon m)
        {
            int Loop(int row, float fps) => (int)(m.Anim * fps) % RowLen[row];
            switch (m.State)
            {
                case "rise":
                {
                    float t = Math.Clamp(m.T / 1.3f, 0, 1);
                    return (t < 0.25f ? RowSit : RowStand, t < 0.25f ? Loop(RowSit, 8) : Math.Min(7, (int)((t - 0.25f) / 0.75f * 8)), 0.35f + t * 0.65f);
                }
                case "hide":
                {
                    float t = Math.Clamp(m.T / 1.1f, 0, 1);   // stand-up played backwards, sinking
                    return (RowStand, Math.Max(0, 7 - (int)(t * 8)), 1 - t * 0.7f);
                }
                case "roar":
                    return (RowAttack, Math.Min(3, (int)(m.T * 8)), 1);
                case "peekup":
                    return (RowIdle, Loop(RowIdle, 8), Peak(m, Math.Clamp(m.T / 0.35f, 0, 1)));
                case "peek":
                    return (RowIdle, Loop(RowIdle, 8), Peak(m, 1));
                case "peekroar":
                    return (RowAttack, Math.Min(3, (int)(m.T * 10)), Peak(m, 1));
                case "peekdown":
                    return (RowIdle, Loop(RowIdle, 8), Peak(m, 1 - Math.Clamp(m.T / 0.25f, 0, 1)));
                case "windup":
                    return (RowAttack, Math.Min(3, (int)(m.T / Math.Max(0.2f, 0.5f - m.Rage * 0.06f) * 4)), 1);
                case "strike":
                    return (RowAttack, Math.Min(7, 4 + (int)(m.T / 0.1f)), 1);
                case "hurt":
                    return (RowHurt, Math.Min(5, (int)(m.T / 0.075f)), 1);
                case "chase" when m.Walk > 0 || m.Rage > 1:
                    return (RowWalk, Loop(RowWalk, 10 * (1 + 0.2f * m.Rage)), 1);
                default:
                    return (RowIdle, Loop(RowIdle, 8), 1);
            }
        }

        private static void DrawMon(SpriteBatch b, Mon m)
        {
            var k = Kinds[m.Kind];
            if (m.Pool > 0)
            {
                float r = (IsBig(m) ? 46 : 36) * m.Pool;
                for (int yy = -2; yy <= 2; yy++)
                {
                    int w = (int)Math.Round(r * Math.Sqrt(1 - Math.Pow(yy / 2.6, 2)));
                    Rect(b, m.Pos + new Vector2(-w, yy * 5), 2 * w, 5, new Color(14, 6, 22) * (0.85f * Math.Min(1, m.Pool * 1.5f)));
                }
            }
            if (m.State == "pool")
                return;
            var tex = Tex(k.Sheet);
            if (tex == null)
                return;

            var (row, col, reveal) = Frame(m);
            Rectangle src;
            Vector2 origin;
            bool flip;
            if (k.Gore)
            {
                // one 64x64 strip: idle, speak1, speak2, atk1-3, damage1-2 (faces left)
                int g = m.State switch
                {
                    "roar" => 1 + (int)(m.T * 6) % 2,
                    "windup" => 3,
                    "strike" => 4 + Math.Min(1, (int)(m.T / 0.15f)),
                    "hurt" => 6 + Math.Min(1, (int)(m.T / 0.2f)),
                    "chase" => new[] { 0, 1, 2, 1 }[(int)(m.Anim / 0.22f) % 4],
                    "preach" => m.Speech != null ? 1 + (int)(m.Anim / 0.3f) % 2 : 0,
                    _ => 0,
                };
                int h = (int)(64 * Math.Clamp(reveal, 0, 1));
                src = new Rectangle(g * 64, 0, 64, h);   // the rest of it is still under the dirt
                origin = new Vector2(32, h - 2);
                flip = m.Right;
            }
            else
            {
                int h = (int)(128 * Math.Clamp(reveal, 0, 1));
                src = new Rectangle(col * 128, row * 128, 128, h);
                origin = new Vector2(62, h - 1);
                flip = m.Right;
            }
            if (src.Height <= 0)
                return;

            // shadow on the ground
            Rect(b, m.Pos + new Vector2(IsBig(m) ? -36 : -28, -4), IsBig(m) ? 72 : 56, 8, Color.Black * 0.3f);

            var local = Game1.GlobalToLocal(Game1.viewport, m.Pos);
            if (m.State is "windup" or "hurt")
                local.X += ((float)R.NextDouble() - 0.5f) * 6;
            var tint = m.Flash > 0 && (int)(m.Flash * 30) % 2 == 0 ? new Color(255, 120, 120) : Color.White;
            if (m.Prophet && m.State is "appear" or "vanish")
            {
                float f = m.State == "appear" ? m.T / 0.4f : 1 - m.T / 0.4f;
                tint *= R.NextDouble() < 0.35 ? 0.1f : Math.Clamp(f, 0.2f, 1f);   // flickers in and out
            }
            if (m.Rage >= 3 && m.State is "chase" or "windup" or "strike")
                tint = Color.Lerp(tint, new Color(255, 90, 90), 0.25f + 0.1f * (float)Math.Sin(m.Anim * 12));
            float depth = Math.Clamp(m.Pos.Y / 10000f, 0, 1);
            b.Draw(tex, new Vector2((int)local.X, (int)local.Y), src, tint, 0f, origin, k.Scale, flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, depth);

            // a lip of dirt in front while it's coming up or going down
            if (m.State is "rise" or "hide" or "peekup" or "peek" or "peekroar" or "peekdown")
                Rect(b, m.Pos + new Vector2(IsBig(m) ? -40 : -32, -6), IsBig(m) ? 80 : 64, 8, new Color(30, 20, 26) * 0.95f);
        }

        /// <summary>A dark red, dripping speech bubble above the monster.</summary>
        private static void DrawSpeech(SpriteBatch b, Mon m)
        {
            var k = Kinds[m.Kind];
            string text = m.Speech!;
            var font = Game1.smallFont;
            var size = font.MeasureString(text);
            float headY = k.Gore ? 64 * k.Scale * 0.85f : 128 * k.Scale * 0.72f;
            if (m.State is "peekup" or "peek" or "peekroar" or "peekdown")
                headY *= 0.45f;
            var at = Game1.GlobalToLocal(Game1.viewport, m.Pos - new Vector2(0, headY + 24));
            float pop = Math.Min(1, (3.2f - m.SpeechT) * 8);
            int w = (int)((size.X + 28) * pop), h = (int)(size.Y + 16);
            if (w < 8)
                return;
            int x = (int)at.X - w / 2, y = (int)at.Y - h;
            float shake = m.Rage >= 3 ? ((float)R.NextDouble() - 0.5f) * 3 : 0;
            x += (int)shake;
            var blood = new Color(110, 6, 14);
            var dark = new Color(40, 0, 4);
            float fade = Math.Min(1, m.SpeechT * 2);
            // body, border, tail
            b.Draw(Game1.staminaRect, new Rectangle(x - 3, y - 3, w + 6, h + 6), dark * fade);
            b.Draw(Game1.staminaRect, new Rectangle(x, y, w, h), blood * fade);
            b.Draw(Game1.staminaRect, new Rectangle(x + 4, y + 3, w - 8, 3), new Color(170, 30, 36) * fade);
            for (int i = 0; i < 4; i++)
                b.Draw(Game1.staminaRect, new Rectangle((int)at.X - 8 + i * 2 + (int)shake, y + h + i * 3, 16 - i * 4, 3), blood * fade);
            // drips that grow while it talks
            float age = 3.2f - m.SpeechT;
            for (int i = 0; i < 5; i++)
            {
                int dx = x + 10 + (int)((w - 20) * ((i * 37 % 100) / 100f));
                int len = (int)Math.Min(6 + (i * 13 % 18), age * (8 + i * 5));
                b.Draw(Game1.staminaRect, new Rectangle(dx, y + h, 4, len), blood * fade);
                b.Draw(Game1.staminaRect, new Rectangle(dx - 1, y + h + len, 6, 4), blood * fade);
            }
            if (pop >= 1)
                b.DrawString(font, text, new Vector2(x + 14, y + 9), new Color(255, 214, 200) * fade);
        }

        /// <summary>A soft vignette that only starts under 50%.</summary>
        public static void DrawScreen(SpriteBatch b)
        {
            if (!(C.Enabled && C.Sanity) || !C.Hallucinations)
                return;
            int W = Game1.uiViewport.Width, H = Game1.uiViewport.Height;
            if (Needs.Sanity < 50)
            {
                vignette ??= MakeVignette();
                float k = (50 - Needs.Sanity) / 50f;
                float beat = Needs.Sanity <= 20 ? (float)Math.Pow(Math.Max(0, Math.Sin(Game1.currentGameTime.TotalGameTime.TotalSeconds * Math.PI * 2 * 1.1)), 16) * 0.08f : 0;
                b.Draw(vignette, new Rectangle(0, 0, W, H), Color.White * (0.18f + k * 0.32f + beat));
            }

            // a blink: eyelids close from the top and bottom, then open again
            if (blink > 0)
            {
                float t = 1 - blink / blinkLen;
                float c = (float)Math.Sin(Math.PI * t);
                int half = (int)(H / 2f * c * 1.08f);
                lid ??= MakeLid();
                var col = new Color(8, 2, 6);
                b.Draw(Game1.staminaRect, new Rectangle(0, 0, W, half), col);
                b.Draw(lid, new Rectangle(0, half, W, 70), null, col, 0f, Vector2.Zero, SpriteEffects.None, 1f);
                b.Draw(Game1.staminaRect, new Rectangle(0, H - half, W, half), col);
                b.Draw(lid, new Rectangle(0, H - half - 70, W, 70), null, col, 0f, Vector2.Zero, SpriteEffects.FlipVertically, 1f);
            }

            // the prophet's scream, right in your face
            if (scare > 0)
            {
                float k = scare / 0.75f;
                b.Draw(Game1.staminaRect, new Rectangle(0, 0, W, H), Color.Black * (0.75f * k));
                if (k > 0.85f)
                    b.Draw(Game1.staminaRect, new Rectangle(0, 0, W, H), new Color(180, 0, 10) * ((k - 0.85f) / 0.15f * 0.7f));
                if (Tex("gore_crawler") is { } tex)
                {
                    // a different picture every time: zoom-in, lunge from either side, a face close-up, or tilted
                    float t = 1 - k;
                    var shake = new Vector2(((float)R.NextDouble() - 0.5f) * 30 * k, ((float)R.NextDouble() - 0.5f) * 30 * k);
                    var src = new Rectangle(scareFrame * 64, 0, 64, 64);
                    var fx = scareFlip ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
                    float size, rot = 0;
                    Vector2 pos;
                    switch (scareLayout)
                    {
                        case 1:   // lunges in from the right
                            size = H * 1.1f;
                            pos = new Vector2(MathHelper.Lerp(W + size * 0.3f, W * 0.62f, Math.Min(1, t * 6)), H * 0.55f);
                            fx = SpriteEffects.None;
                            break;
                        case 2:   // lunges in from the left
                            size = H * 1.1f;
                            pos = new Vector2(MathHelper.Lerp(-size * 0.3f, W * 0.38f, Math.Min(1, t * 6)), H * 0.55f);
                            fx = SpriteEffects.FlipHorizontally;
                            break;
                        case 3:   // just the face, far too close
                            src = new Rectangle(scareFrame * 64 + 8, 2, 40, 30);
                            size = H * 1.35f;
                            pos = new Vector2(W / 2f, H * 0.5f);
                            break;
                        case 4:   // tilted, rising from below
                            size = H * 1.2f;
                            rot = (scareFlip ? 1 : -1) * 0.28f;
                            pos = new Vector2(W / 2f, MathHelper.Lerp(H * 1.1f, H * 0.6f, Math.Min(1, t * 5)));
                            break;
                        default:  // straight at you, growing
                            size = H * (1.05f + t * 0.35f);
                            pos = new Vector2(W / 2f, H / 2f + size * 0.08f);
                            break;
                    }
                    float scale = size / Math.Max(src.Width, src.Height);
                    b.Draw(tex, pos + shake, src, Color.White * Math.Min(1, k * 1.6f), rot, new Vector2(src.Width / 2f, src.Height / 2f), scale, fx, 1f);
                }
            }
        }

        private static Texture2D MakeLid()
        {
            var tex = new Texture2D(Game1.graphics.GraphicsDevice, 1, 32);
            var px = new Color[32];
            for (int i = 0; i < 32; i++)
                px[i] = Color.White * (1 - i / 31f);
            tex.SetData(px);
            return tex;
        }

        private static Texture2D MakeVignette()
        {
            const int n = 128;
            var tex = new Texture2D(Game1.graphics.GraphicsDevice, n, n);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x - n / 2f) / (n / 2f), dy = (y - n / 2f) / (n / 2f);
                    float a = Math.Clamp(((float)Math.Sqrt(dx * dx + dy * dy) - 0.7f) / 0.55f, 0f, 1f);
                    px[y * n + x] = new Color(10, 4, 16) * a;
                }
            tex.SetData(px);
            return tex;
        }

        private static Texture2D MakeBlob()
        {
            const int n = 64;
            var tex = new Texture2D(Game1.graphics.GraphicsDevice, n, n);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x - n / 2f) / (n / 2f), dy = (y - n / 2f) / (n / 2f);
                    float a = Math.Clamp(1 - (float)Math.Sqrt(dx * dx + dy * dy), 0f, 1f);
                    px[y * n + x] = new Color(6, 2, 12) * Math.Min(1, a * 1.6f);
                }
            tex.SetData(px);
            return tex;
        }

        /************ reset ************/

        public static void Clear()
        {
            Mons.Clear();
            blink = 0;
            scare = 0;
        }

        public static void ClearAttackers() => Clear();

        public static void NewDay()
        {
            Clear();
            Bits.Clear();
            NpcCooldown.Clear();
            sky = 0;
            StopDread();
            ResetMusic();
        }
    }
}
