using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace ValleyTools.Features
{
    /// <summary>The Onionlings' own sprite sheet (assets/sprites/onionlings.png, drawn by docs/helper_sprites/sprout2.py):
    /// loading, the colour setting (only the leaf greens change hue) and picking a frame for what each one is doing.</summary>
    internal sealed partial class JunimosModule
    {
        private const string SheetPath = "assets/sprites/onionlings";
        private const float DrawScale = 2f;

        /// <summary>Hue shift in degrees for each named colour, matching <see cref="Colors"/>.</summary>
        private static readonly int[] HueShifts = { 0, 55, 130, 185, 295, 332 };

        private sealed class OnionlingSheet
        {
            public int[] Cell { get; set; } = { 48, 40 };
            public int Columns { get; set; } = 12;
            public int[] Feet { get; set; } = { 24, 38 };
            public Dictionary<string, List<int[]>> Palette { get; set; } = new();
            /// <summary>For each work pose, the frame where the tool lands.</summary>
            public Dictionary<string, int> Hits { get; set; } = new();
            public Dictionary<string, Dictionary<string, List<OnionlingFrame>>> Poses { get; set; } = new();
        }

        private sealed class OnionlingFrame
        {
            public int Frame { get; set; }
            public int Ms { get; set; } = 100;
            public int[]? Tip { get; set; }
        }

        private OnionlingSheet? sheet;
        private Color[]? sheetPixels;
        private readonly List<int> greenPixels = new();
        private Texture2D? sheetTexture;
        private readonly Dictionary<int, Texture2D> tinted = new();
        private bool sheetFailed;

        private bool LoadSheet()
        {
            if (this.sheetFailed)
                return false;
            if (this.sheet != null && this.sheetTexture is { IsDisposed: false })
                return true;
            try
            {
                this.sheet = Mod.Helper.Data.ReadJsonFile<OnionlingSheet>(SheetPath + ".json") ?? throw new InvalidOperationException("missing frame map");
                this.sheetTexture = Mod.Helper.ModContent.Load<Texture2D>(SheetPath + ".png");
                this.sheetPixels = new Color[this.sheetTexture.Width * this.sheetTexture.Height];
                this.sheetTexture.GetData(this.sheetPixels);
                var greens = new HashSet<Color>();
                if (this.sheet.Palette.TryGetValue("green", out var list))
                    foreach (var c in list)
                        greens.Add(new Color(c[0], c[1], c[2]));
                this.greenPixels.Clear();
                for (int i = 0; i < this.sheetPixels.Length; i++)
                {
                    var c = this.sheetPixels[i];
                    if (c.A != 0 && greens.Contains(new Color(c.R, c.G, c.B)))
                        this.greenPixels.Add(i);
                }
                foreach (var t in this.tinted.Values)
                    t.Dispose();
                this.tinted.Clear();
                return true;
            }
            catch (Exception ex)
            {
                this.sheetFailed = true;
                Mod.Monitor.Log("Couldn't load the Onionling sprites, so the crew stays hidden: " + ex.Message, StardewModdingAPI.LogLevel.Error);
                return false;
            }
        }

        /// <summary>Hue shift (degrees) for this Onionling under the colour setting.</summary>
        private int HueShift(Junimo j)
        {
            int choice = Val(ColorKey);
            if (choice >= 0 && choice < HueShifts.Length)
                return HueShifts[choice];
            if (choice == RandomChoice)
                return j.RandomHue;
            if (choice == RainbowChoice)
                return (int)(Game1.currentGameTime.TotalGameTime.TotalMilliseconds / 30.0 + j.Slot * 60) % 360;
            return HueShifts[j.MixedColor % HueShifts.Length];
        }

        /// <summary>The sheet with its greens turned by the given hue (rounded to 15 degrees, cached).</summary>
        private Texture2D SheetFor(int shift)
        {
            int bucket = ((int)Math.Round(((shift % 360) + 360) % 360 / 15.0)) % 24;
            if (bucket == 0)
                return this.sheetTexture!;
            if (this.tinted.TryGetValue(bucket, out var cached) && !cached.IsDisposed)
                return cached;

            var data = (Color[])this.sheetPixels!.Clone();
            var turned = new Dictionary<Color, Color>();
            foreach (int i in this.greenPixels)
            {
                var c = data[i];
                if (!turned.TryGetValue(c, out var t))
                    turned[c] = t = TurnHue(c, bucket * 15);
                data[i] = t;
            }
            var tex = new Texture2D(Game1.graphics.GraphicsDevice, this.sheetTexture!.Width, this.sheetTexture.Height);
            tex.SetData(data);
            this.tinted[bucket] = tex;
            return tex;
        }

        private static Color TurnHue(Color c, float degrees)
        {
            float r = c.R / 255f, g = c.G / 255f, b = c.B / 255f;
            float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            float l = (max + min) / 2f, h = 0f, s = 0f;
            if (max != min)
            {
                float d = max - min;
                s = l > 0.5f ? d / (2f - max - min) : d / (max + min);
                h = max == r ? (g - b) / d + (g < b ? 6 : 0) : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
                h *= 60f;
            }
            h = ((h + degrees) % 360f + 360f) % 360f / 360f;
            float q = l < 0.5f ? l * (1 + s) : l + s - l * s, p = 2 * l - q;
            static float F(float p, float q, float t)
            {
                t = (t % 1f + 1f) % 1f;
                return t < 1f / 6 ? p + (q - p) * 6 * t : t < 0.5f ? q : t < 2f / 3 ? p + (q - p) * (2f / 3 - t) * 6 : p;
            }
            return new Color(F(p, q, h + 1f / 3), F(p, q, h), F(p, q, h - 1f / 3)) { A = c.A };
        }

        /************ which frame ************/

        private static string SheetDirection(int facing) => facing switch { 0 => "up", 2 => "down", _ => "side" };

        private enum Play { Loop, Once, Work }

        /// <summary>The pose for what this Onionling is doing, and how it plays.</summary>
        private static (string Pose, Play Play) ChoosePose(Junimo j)
        {
            if (j.TailTicks > 0 && j.TailPose != null)
                return (j.TailPose, Play.Work);
            if (j.Mood != null && !j.Moving)
                return (j.Mood, Play.Loop);
            if (j.Fish is { } f && !j.Moving && f.Step is FishStep.Cast or FishStep.Wait or FishStep.Bite or FishStep.Reel)
            {
                return f.Step switch
                {
                    FishStep.Cast => (f.Ticks < 16 ? "fish_back" : "fish_cast", Play.Once),
                    FishStep.Wait => ("fish_wait", Play.Loop),
                    FishStep.Bite => ("fish_bite", Play.Loop),
                    _ => ("fish_reel", Play.Loop),
                };
            }
            if (j.Moving)
                return (j.Held != null || j.Fish?.Step == FishStep.Carry ? "carry" : "walk", Play.Loop);
            if (j.Ready && j.Job is { } job && Vector2.Distance(j.Pos, job.Pixel) <= job.Reach + 4f)
                return (WorkPose(job), Play.Work);
            return ("idle", Play.Loop);
        }

        private static string WorkPose(Job job) => job.Kind switch
        {
            JobKind.Tree or JobKind.Twig => "chop",
            JobKind.Stone => "mine",
            JobKind.Clump => job.Thing is StardewValley.TerrainFeatures.ResourceClump { parentSheetIndex.Value: 600 or 602 } ? "chop" : "mine",
            JobKind.Weeds or JobKind.Grass => "cut",
            JobKind.Water => "water",
            JobKind.Till => "till",
            JobKind.Sprinkle or JobKind.Pave or JobKind.Hut => "sow",
            _ => "pickup",
        };

        private static float TotalMs(List<OnionlingFrame> frames)
        {
            float total = 0f;
            foreach (var f in frames)
                total += Math.Max(1, f.Ms);
            return total;
        }

        private static OnionlingFrame FrameAt(List<OnionlingFrame> frames, float ms)
        {
            foreach (var f in frames)
            {
                if (ms < f.Ms)
                    return f;
                ms -= f.Ms;
            }
            return frames[^1];
        }

        /// <summary>The frame of a swing, timed so the tool lands on the tick the hit really happens: the wind-up counts down
        /// to the next hit, the follow-through counts up from the last one, squeezed when the crew works fast.</summary>
        private static OnionlingFrame SwingFrame(List<OnionlingFrame> frames, int hit, Junimo j)
        {
            const float tick = 1000f / 60f;
            hit = Math.Clamp(hit, 0, frames.Count - 1);
            float before = 0f, after = 0f;
            for (int i = 0; i < frames.Count; i++)
            {
                if (i < hit)
                    before += frames[i].Ms;
                else
                    after += frames[i].Ms;
            }
            float squeeze = Math.Min(1f, Math.Max(8, j.WorkEvery) * tick / (before + after));
            if (j.SinceHit >= 900)
                squeeze = Math.Min(1f, Math.Max(8, j.WorkEvery) * tick / Math.Max(1f, before)); // the first one: wind-up only
            float since = j.SinceHit * tick / squeeze, until = j.WorkCooldown * tick / squeeze;
            if (since < after)
                return FrameAt(frames, before + since);
            if (until < before && j.TailTicks == 0)
                return FrameAt(frames, before - until - 0.5f);
            return j.SinceHit < 900 ? frames[^1] : frames[0];
        }

        /// <summary>Pick the frame to draw; called every tick from Animate.</summary>
        private void PickFrame(Junimo j, float ms)
        {
            if (this.sheet == null)
                return;
            var (pose, play) = ChoosePose(j);
            string dir = SheetDirection(j.Facing);
            if (!this.sheet.Poses.TryGetValue(pose, out var dirs))
            {
                pose = "idle";
                play = Play.Loop;
                dirs = this.sheet.Poses["idle"];
            }
            if (!dirs.TryGetValue(dir, out var frames)) // expressions always face you
                frames = dirs[dir = "down"];
            if (pose != j.Pose)
            {
                // the Onionlings breathe and snore out of step with each other
                j.PoseMs = pose is "idle" or "sit" or "sleep" ? j.Slot * 370f : 0f;
                j.Pose = pose;
            }
            else
                j.PoseMs += ms * (pose is "walk" or "carry" ? Math.Clamp(j.Pace / 2.6f, 0.55f, 1.9f) : 1f);
            var frame = play switch
            {
                Play.Work => SwingFrame(frames, this.sheet.Hits.TryGetValue(pose, out int hit) ? hit : 0, j),
                Play.Once => FrameAt(frames, j.PoseMs),
                _ => FrameAt(frames, j.PoseMs % TotalMs(frames)),
            };
            j.Frame = frame.Frame;
            j.Flip = dir == "side" && j.Facing == 3;
            j.RodTip = frame.Tip is { Length: 2 } tip ? new Vector2(tip[0], tip[1]) : null;
        }

        private Rectangle FrameSource(int frame)
        {
            var s = this.sheet!;
            return new Rectangle(frame % s.Columns * s.Cell[0], frame / s.Columns * s.Cell[1], s.Cell[0], s.Cell[1]);
        }

        /// <summary>Screen position of a point in the current frame (sheet pixels), honouring the flip.</summary>
        private Vector2 FramePoint(Junimo j, Vector2 feetOnScreen, Vector2 sheetPoint)
        {
            var s = this.sheet!;
            float dx = (sheetPoint.X - s.Feet[0]) * DrawScale, dy = (sheetPoint.Y - s.Feet[1]) * DrawScale;
            return feetOnScreen + new Vector2(j.Flip ? -dx : dx, dy);
        }
    }
}
