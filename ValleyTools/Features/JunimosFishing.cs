using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Junimo fishing crew: some of the crew fish from the shore with a little rod we draw ourselves, catch what really
    /// bites there, and carry it to a chest they put down by the water (and a new one when it's full).</summary>
    internal sealed partial class JunimosModule
    {
        private const string FishKey = "junimos.fish";
        private const string FishersKey = "junimos.fishers";
        private const string FishChestKey = "junimos.fishchest";
        private const string FishTrashKey = "junimos.fishtrash";
        private const string FishChestFlag = "K4rthus.ValleyTools/FishChest";
        private const string WoodId = "(O)388";
        private const int ChestWood = 50;

        private static readonly string[] FishChestNames = { "Chest by the water (my wood)", "Chest by the water (free)", "My bag or harvest chest" };

        private enum FishStep { Walk, Cast, Wait, Bite, Reel, Carry }

        private sealed class FishState
        {
            public FishStep Step;
            public Vector2 Shore;      // tile the Junimo stands on
            public Vector2 Target;     // water tile the bobber lands on
            public Vector2 Goal;       // pixel it walks to
            public Vector2 Facing;
            public int Ticks;          // ticks in the current step
            public int WaitFor;
            public Item? Catch;
            public Chest? Chest;
            public Vector2 ChestTile;
        }

        private int fishCaughtToday;
        private string? fishNote;
        private int fishNoteTick;
        private int fishSpotTick;
        private readonly HashSet<Chest> fullChests = new(ReferenceEqualityComparer.Instance);
        private int fishOwnedRod = -2;
        private int fishRodTick = -1000;

        private static bool WantFishing => On(FishKey) && Context.IsMainPlayer;
        private static int Fishers => Math.Clamp(Val(FishersKey, 1), 1, 10);

        private void FishMessage(string text)
        {
            if (this.fishNote == text && Game1.ticks - this.fishNoteTick < 3600 && Game1.ticks >= this.fishNoteTick)
                return;
            this.fishNote = text;
            this.fishNoteTick = Game1.ticks;
            Game1.showGlobalMessage("Junimo fishing: " + text);
        }

        /// <summary>Best rod upgrade level in your bag (-1 none), checked every few seconds; only matters with 'Match my tools'.</summary>
        private int RodLevel()
        {
            if (Game1.ticks - this.fishRodTick > 300 || Game1.ticks < this.fishRodTick)
            {
                this.fishRodTick = Game1.ticks;
                this.fishOwnedRod = Game1.player.Items.OfType<FishingRod>().Select(r => r.UpgradeLevel).DefaultIfEmpty(-1).Max();
            }
            return this.fishOwnedRod;
        }

        /************ update ************/

        /// <summary>Runs before the normal jobs: picks the fishers and moves them through their steps.</summary>
        private void UpdateFishing(GameLocation location, Vector2 feet)
        {
            bool can = WantFishing && location.canFishHere() && !(MatchTools && this.RodLevel() < 0);
            int fishers = can ? Math.Min(Fishers, this.crew.Count) : 0;
            for (int i = 0; i < this.crew.Count; i++)
            {
                var j = this.crew[i];
                bool fisher = i >= this.crew.Count - fishers;
                if (!fisher)
                {
                    if (j.Fish != null)
                        this.StopFishing(location, j);
                    continue;
                }
                if (j.Job != null)
                    j.Job = null; // fishers leave other chores to the rest
                if (j.Fish == null)
                {
                    if (Game1.ticks - this.fishSpotTick < 20 && Game1.ticks >= this.fishSpotTick)
                        continue; // one spot search every few ticks
                    this.fishSpotTick = Game1.ticks;
                    j.Fish = this.FindSpot(location, feet, j);
                    if (j.Fish == null)
                        continue;
                }
                this.StepFishing(location, j, j.Fish, feet);
            }
            if (WantFishing && MatchTools && this.RodLevel() < 0)
                this.FishMessage("'Match my tools' is on and you have no fishing rod in your bag.");
        }

        private void StopFishing(GameLocation location, Junimo j)
        {
            if (j.Fish?.Catch is { } item)
                this.Give(location, item, golden: false); // never lose a catch
            j.Fish = null;
            j.Held = null;
        }

        /// <summary>A free shore tile near you (in the work area) with open water in front of it.</summary>
        private FishState? FindSpot(GameLocation location, Vector2 feet, Junimo j)
        {
            var me = new Point((int)(feet.X / Game1.tileSize), (int)(feet.Y / Game1.tileSize));
            int r = WorkArea == Area.WholeLocation ? 24 : Math.Max(6, Radius);
            Rectangle? mark = WorkArea == Area.Marked && this.HasMark && this.markLocation == location.NameOrUniqueName ? this.MarkRect() : null;
            var taken = this.crew.Where(o => o != j && o.Fish != null).Select(o => o.Fish!.Shore).ToList();
            FishState? best = null;
            float bestScore = float.MaxValue;
            var dirs = new[] { new Point(0, 1), new Point(0, -1), new Point(1, 0), new Point(-1, 0) };
            for (int y = me.Y - r; y <= me.Y + r; y++)
            {
                for (int x = me.X - r; x <= me.X + r; x++)
                {
                    if (mark.HasValue && !mark.Value.Contains(x, y))
                        continue;
                    var shore = new Vector2(x, y);
                    if (!location.isTileOnMap(x, y) || location.isWaterTile(x, y) || !location.isTilePassable(shore) || location.objects.ContainsKey(shore))
                        continue;
                    if (taken.Any(t => Vector2.Distance(t, shore) < 2.5f))
                        continue;
                    foreach (var d in dirs)
                    {
                        if (!location.isOpenWater(x + d.X, y + d.Y))
                            continue;
                        // cast up to 3 tiles out, as far as the water goes
                        int reach = 1;
                        while (reach < 3 && location.isOpenWater(x + d.X * (reach + 1), y + d.Y * (reach + 1)))
                            reach++;
                        float score = Vector2.Distance(shore, new Vector2(me.X, me.Y)) - reach * 0.6f + (float)Game1.random.NextDouble();
                        if (score >= bestScore)
                            continue;
                        bestScore = score;
                        best = new FishState
                        {
                            Shore = shore,
                            Target = new Vector2(x + d.X * reach, y + d.Y * reach),
                            Goal = shore * Game1.tileSize + new Vector2(32, 44),
                            Facing = new Vector2(d.X, d.Y),
                        };
                    }
                }
            }
            return best;
        }

        private void StepFishing(GameLocation location, Junimo j, FishState f, Vector2 feet)
        {
            f.Ticks++;
            switch (f.Step)
            {
                case FishStep.Walk:
                    // the spot got blocked, or you walked far away: look again
                    if (location.objects.ContainsKey(f.Shore) || !location.isOpenWater((int)f.Target.X, (int)f.Target.Y)
                        || Vector2.Distance(f.Goal, feet) > (Math.Max(6, Radius) + 8) * Game1.tileSize && WorkArea != Area.WholeLocation)
                    {
                        j.Fish = null;
                        return;
                    }
                    if (Vector2.Distance(j.Pos, f.Goal) <= 8f)
                        this.Next(f, FishStep.Cast);
                    else if (f.Ticks > 900)
                        j.Fish = null; // couldn't get there
                    break;

                case FishStep.Cast:
                    if (f.Ticks == 14)
                        this.Sound(location, "cast", f.Shore);
                    if (f.Ticks >= 40)
                    {
                        this.Sound(location, "dropItemInWater", f.Target);
                        this.Splash(location, f.Target, 0.6f);
                        this.Next(f, FishStep.Wait);
                        f.WaitFor = this.WaitTicks(j);
                    }
                    break;

                case FishStep.Wait:
                    if (f.Ticks >= f.WaitFor)
                    {
                        this.Sound(location, "fishBite", f.Target);
                        this.Splash(location, f.Target, 0.8f);
                        j.Emote = 16; // "!"
                        j.EmoteTicks = 40;
                        this.Next(f, FishStep.Bite);
                    }
                    break;

                case FishStep.Bite:
                    if (f.Ticks >= 24)
                    {
                        f.Catch = this.RollCatch(location, f);
                        this.Sound(location, "FishHit", f.Shore);
                        this.Next(f, FishStep.Reel);
                    }
                    break;

                case FishStep.Reel:
                    if (f.Ticks == 1)
                        this.Splash(location, f.Target, 1f);
                    if (f.Ticks >= 36)
                    {
                        this.Sound(location, "pullItemFromWater", f.Shore);
                        if (f.Catch == null)
                        {
                            // it got away
                            this.Next(f, FishStep.Cast);
                            break;
                        }
                        this.fishCaughtToday++;
                        j.Held = f.Catch;
                        j.HeldTicks = 100000;
                        if (IsRare(f.Catch))
                            this.Cheer(location, j, sparkle: true);
                        this.SendToChest(location, j, f);
                    }
                    break;

                case FishStep.Carry:
                    if (f.Chest == null || !location.objects.TryGetValue(f.ChestTile, out var placed) || !ReferenceEquals(placed, f.Chest))
                    {
                        this.SendToChest(location, j, f); // the chest went away: find or make another
                        break;
                    }
                    if (Vector2.Distance(j.Pos, f.Goal) <= 10f)
                    {
                        var left = f.Catch == null ? null : f.Chest.addItem(f.Catch);
                        f.Chest.shakeTimer = 300;
                        this.Sound(location, "Ship", f.ChestTile);
                        if (left != null)
                        {
                            this.fullChests.Add(f.Chest);
                            f.Catch = left;
                            this.SendToChest(location, j, f);
                            break;
                        }
                        f.Catch = null;
                        j.Held = null;
                        this.BackToShore(f);
                    }
                    else if (f.Ticks > 900)
                    {
                        // stuck on the way: hand it over and go back
                        if (f.Catch != null)
                            this.Give(location, f.Catch, golden: false);
                        f.Catch = null;
                        j.Held = null;
                        this.BackToShore(f);
                    }
                    break;
            }
        }

        private void Next(FishState f, FishStep step)
        {
            f.Step = step;
            f.Ticks = 0;
        }

        private void BackToShore(FishState f)
        {
            f.Goal = f.Shore * Game1.tileSize + new Vector2(32, 44);
            this.Next(f, FishStep.Walk);
        }

        /// <summary>How long until a bite: faster with your fishing level, the crew's work speed and (with 'Match my tools') your rod.</summary>
        private int WaitTicks(Junimo j)
        {
            float level = Math.Clamp(Game1.player.FishingLevel, 0, 14);
            float speed = 0.6f + WorkSpeed * 0.15f;
            if (MatchTools)
                speed *= this.RodLevel() switch { 0 => 0.8f, 1 => 1f, 2 => 1.15f, 3 => 1.3f, >= 4 => 1.4f, _ => 0.8f };
            float baseTicks = Game1.random.Next(300, 900) * (1.5f - level * 0.05f);
            return Math.Max(90, (int)(baseTicks / speed / j.SpeedMul));
        }

        /// <summary>What bites here, from the game's own fish data for this water, season, weather and time (modded fish too).</summary>
        private Item? RollCatch(GameLocation location, FishState f)
        {
            var who = Game1.player;
            int depth = Math.Clamp(FishingRod.distanceToLand((int)f.Target.X, (int)f.Target.Y, location), 0, 5);
            bool trash = OnByDefault(FishTrashKey);
            for (int tries = 0; tries < (trash ? 1 : 6); tries++)
            {
                Item? item;
                try
                {
                    item = location.getFish(Game1.random.Next(100, 500), null, depth, who, 0.0, f.Target);
                }
                catch (Exception ex)
                {
                    ModEntry.Instance.LogOnce("junimo-fish-" + location.NameOrUniqueName, $"Junimo fishing in {location.NameOrUniqueName} failed: {ex.Message}");
                    return null;
                }
                if (item == null)
                    continue;
                if (!trash && IsTrash(item))
                    continue;
                return item;
            }
            return null;
        }

        private static bool IsTrash(Item item) => item.Category == SObject.junkCategory || item.QualifiedItemId is "(O)168" or "(O)169" or "(O)170" or "(O)171" or "(O)172";

        private static bool IsRare(Item item)
            => item.HasContextTag("fish_legendary") || item is SObject { Price: >= 250 } && item.Category == SObject.FishCategory;

        /************ chests by the water ************/

        /// <summary>Send the catch to a fish chest near the spot (placing one if needed), or hand it over straight away.</summary>
        private void SendToChest(GameLocation location, Junimo j, FishState f)
        {
            int mode = Math.Clamp(Val(FishChestKey), 0, FishChestNames.Length - 1);
            var chest = mode == 2 ? null : this.FindFishChest(location, f.Shore, out f.ChestTile) ?? this.PlaceFishChest(location, f.Shore, mode == 1, out f.ChestTile);
            if (chest == null)
            {
                if (f.Catch != null)
                    this.Give(location, f.Catch, golden: false);
                f.Catch = null;
                j.Held = null;
                this.Next(f, FishStep.Cast);
                return;
            }
            f.Chest = chest;
            f.Goal = f.ChestTile * Game1.tileSize + new Vector2(32, 64 + 40); // stand just below it
            if (location.isWaterTile((int)f.ChestTile.X, (int)f.ChestTile.Y + 1) || !location.isTilePassable(f.ChestTile + new Vector2(0, 1)))
                f.Goal = f.ChestTile * Game1.tileSize + new Vector2(32, 40);
            this.Next(f, FishStep.Carry);
        }

        private static bool IsFishChest(SObject obj) => obj is Chest && obj.modData.ContainsKey(FishChestFlag);

        private Chest? FindFishChest(GameLocation location, Vector2 near, out Vector2 tile)
        {
            tile = Vector2.Zero;
            Chest? best = null;
            float bestDist = 14f;
            foreach (var pair in location.objects.Pairs)
            {
                if (pair.Value is not Chest chest || !IsFishChest(chest))
                    continue;
                if (this.fullChests.Contains(chest))
                {
                    if (chest.Items.CountItemStacks() < chest.GetActualCapacity())
                        this.fullChests.Remove(chest); // you emptied it
                    else
                        continue;
                }
                float d = Vector2.Distance(pair.Key, near);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = chest;
                    tile = pair.Key;
                }
            }
            return best;
        }

        private Chest? PlaceFishChest(GameLocation location, Vector2 near, bool free, out Vector2 tile)
        {
            tile = Vector2.Zero;
            Vector2? spot = null;
            for (int r = 1; r <= 4 && spot == null; r++)
            {
                for (int dy = -r; dy <= r && spot == null; dy++)
                {
                    for (int dx = -r; dx <= r && spot == null; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r)
                            continue;
                        var t = near + new Vector2(dx, dy);
                        if (this.ChestSpotFree(location, t))
                            spot = t;
                    }
                }
            }
            if (spot is not { } at)
            {
                this.FishMessage("no free spot for a chest by the water; catches go to your bag.");
                return null;
            }
            if (!free && !TakeItems(WoodId, ChestWood, this.PlanChest()))
            {
                this.FishMessage($"a chest by the water needs {ChestWood} Wood; catches go to your bag until then.");
                return null;
            }
            if (location.terrainFeatures.TryGetValue(at, out var grass) && grass is Grass)
                location.terrainFeatures.Remove(at);
            var chest = new Chest(true, at);
            chest.modData[FishChestFlag] = "1";
            if (!location.objects.TryAdd(at, chest))
            {
                if (!free)
                    this.Give(location, ItemRegistry.Create(WoodId, ChestWood), golden: false);
                return null;
            }
            tile = at;
            this.Poof(location, at * Game1.tileSize + new Vector2(32, 48), Color.White, 0.8f);
            this.Sound(location, "axe", at);
            this.FishMessage("the crew put a chest by the water for the catch.");
            return chest;
        }

        private bool ChestSpotFree(GameLocation location, Vector2 t)
        {
            int x = (int)t.X, y = (int)t.Y;
            if (!location.isTileOnMap(x, y) || location.isWaterTile(x, y) || !location.isTilePassable(t) || location.objects.ContainsKey(t))
                return false;
            if (location.getBuildingAt(t) != null || location.GetFurnitureAt(t) != null || location.getLargeTerrainFeatureAt(x, y) != null)
                return false;
            if (location.terrainFeatures.TryGetValue(t, out var feature) && feature is not Grass)
                return false;
            if (Game1.player.Tile == t || this.crew.Any(o => o.Fish != null && o.Fish.Shore == t))
                return false;
            return true;
        }

        /************ drawing ************/

        private static readonly Color RodColor = new(120, 72, 30);
        private static readonly Color LineColor = new(240, 240, 230);

        /// <summary>The rod, line, bobber and the fish flying out of the water. Drawn after the crew.</summary>
        private void DrawFishing(SpriteBatch b)
        {
            if (this.crew.Count == 0 || this.crewLocation != Game1.currentLocation || !On(OnKey) || !CrewAllowed())
                return;
            double now = Game1.currentGameTime.TotalGameTime.TotalMilliseconds;
            foreach (var j in this.crew)
            {
                var f = j.Fish;
                if (f == null || f.Step is FishStep.Walk or FishStep.Carry || j.Moving)
                    continue;
                Vector2 feet = Game1.GlobalToLocal(Game1.viewport, j.Pos);
                var dir = f.Facing;
                // the hand, a little to the facing side
                Vector2 hand = feet + new Vector2(dir.X * 14f, -22f + (dir.Y < 0 ? -6f : 0f));
                Vector2 water = Game1.GlobalToLocal(Game1.viewport, f.Target * Game1.tileSize + new Vector2(32, 36));

                // rod angle: back over the head while casting, out over the water after, bent while reeling
                float forward = (float)Math.Atan2(dir.Y * 0.6f - 1f, dir.X == 0 ? (j.Flip ? -0.25f : 0.25f) : dir.X);
                float back = forward + (dir.X >= 0 ? -1.9f : 1.9f);
                float angle = forward;
                if (f.Step == FishStep.Cast)
                {
                    float t = f.Ticks / 40f;
                    angle = t < 0.4f ? MathHelper.Lerp(forward, back, t / 0.4f) : MathHelper.Lerp(back, forward, Math.Min(1f, (t - 0.4f) / 0.25f));
                }
                else if (f.Step == FishStep.Reel)
                    angle = forward - (dir.X >= 0 ? 1f : -1f) * 0.35f * (float)Math.Sin(f.Ticks / 4f);
                else if (f.Step == FishStep.Bite)
                    angle = forward + (dir.X >= 0 ? 0.25f : -0.25f);
                const float rodLength = 46f;
                Vector2 tip = hand + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * rodLength;
                DrawStick(b, hand, tip, 4f, RodColor);
                DrawStick(b, hand, hand + (tip - hand) * 0.25f, 5f, new Color(70, 40, 20)); // grip

                // bobber position
                Vector2 bobber;
                bool showLine = true;
                switch (f.Step)
                {
                    case FishStep.Cast:
                    {
                        float t = (f.Ticks - 16) / 24f;
                        if (t <= 0f)
                        {
                            bobber = tip + new Vector2(0, 10);
                            break;
                        }
                        t = Math.Min(1f, t);
                        bobber = Vector2.Lerp(tip, water, t) - new Vector2(0, (float)Math.Sin(t * Math.PI) * 90f); // an arc
                        break;
                    }
                    case FishStep.Wait:
                        bobber = water + new Vector2(0, (float)Math.Sin(now / 350.0 + j.Slot) * 3f);
                        break;
                    case FishStep.Bite:
                        bobber = water + new Vector2(0, f.Ticks % 8 < 4 ? 9f : 2f); // tugged under
                        break;
                    default: // reel: the fish comes out in an arc to the Junimo
                    {
                        float t = Math.Min(1f, f.Ticks / 36f);
                        bobber = Vector2.Lerp(water, hand + new Vector2(0, -20), t) - new Vector2(0, (float)Math.Sin(t * Math.PI) * 110f);
                        if (f.Catch != null)
                        {
                            var data = ItemRegistry.GetDataOrErrorItem(f.Catch.QualifiedItemId);
                            float spin = (float)Math.Sin(f.Ticks / 3f) * 0.6f;
                            b.Draw(data.GetTexture(), bobber, data.GetSourceRect(), Color.White, spin, new Vector2(8, 8), 3f, SpriteEffects.None, 0.995f);
                        }
                        break;
                    }
                }
                if (showLine)
                    DrawLine(b, tip, bobber, f.Step == FishStep.Reel || f.Step == FishStep.Bite ? 2f : 14f);
                if (f.Step is FishStep.Wait or FishStep.Bite || (f.Step == FishStep.Cast && f.Ticks >= 16) || (f.Step == FishStep.Reel && f.Catch == null))
                    DrawBobber(b, bobber, f.Step == FishStep.Wait || f.Step == FishStep.Bite);
            }
        }

        internal static void DrawStick(SpriteBatch b, Vector2 from, Vector2 to, float thickness, Color color)
        {
            Vector2 d = to - from;
            float len = d.Length();
            if (len < 0.5f)
                return;
            b.Draw(Game1.staminaRect, from, new Rectangle(0, 0, 1, 1), color, (float)Math.Atan2(d.Y, d.X), new Vector2(0f, 0.5f), new Vector2(len, thickness), SpriteEffects.None, 0.994f);
        }

        /// <summary>A sagging fishing line (a few short straight pieces).</summary>
        internal static void DrawLine(SpriteBatch b, Vector2 from, Vector2 to, float sag)
        {
            const int pieces = 10;
            Vector2 prev = from;
            for (int i = 1; i <= pieces; i++)
            {
                float t = i / (float)pieces;
                Vector2 p = Vector2.Lerp(from, to, t) + new Vector2(0, (float)Math.Sin(t * Math.PI) * sag);
                DrawStick(b, prev, p, 2f, LineColor * 0.85f);
                prev = p;
            }
        }

        /// <summary>A small red and white float; half under water while it floats.</summary>
        internal static void DrawBobber(SpriteBatch b, Vector2 at, bool floating)
        {
            var r = new Rectangle((int)at.X - 5, (int)at.Y - 10, 10, 10);
            b.Draw(Game1.staminaRect, new Rectangle(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), null, new Color(40, 20, 20), 0f, Vector2.Zero, SpriteEffects.None, 0.994f);
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Y, r.Width, r.Height / 2), null, new Color(220, 40, 40), 0f, Vector2.Zero, SpriteEffects.None, 0.995f);
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Y + r.Height / 2, r.Width, r.Height / 2), null, floating ? new Color(120, 170, 220) * 0.8f : Color.White, 0f, Vector2.Zero, SpriteEffects.None, 0.995f);
            b.Draw(Game1.staminaRect, new Rectangle(r.Center.X - 1, r.Y - 5, 2, 5), null, new Color(40, 20, 20), 0f, Vector2.Zero, SpriteEffects.None, 0.995f);
        }

        /// <summary>The game's own water splash.</summary>
        private void Splash(GameLocation location, Vector2 tile, float alpha)
        {
            location.temporarySprites.Add(new TemporaryAnimatedSprite("TileSheets\\animations", new Rectangle(0, 0, 64, 64), 150f, 8, 0,
                tile * Game1.tileSize, flicker: false, flipped: false, 0.001f, 0.02f, Color.White * alpha, 0.75f, 0.003f, 0f, 0f));
        }

        /************ menu ************/

        private string FishStatus()
        {
            if (!On(FishKey))
                return "Fishing crew: off.";
            if (!Context.IsWorldReady)
                return "Fishing crew: -";
            if (!Context.IsMainPlayer)
                return "Fishing crew: only the host's crew fishes.";
            var location = Game1.player.currentLocation;
            if (location == null || !location.canFishHere())
                return $"Fishing crew: no fishing here. Caught today: {this.fishCaughtToday}.";
            int fishing = this.crew.Count(j => j.Fish != null);
            int waiting = Math.Min(Fishers, CrewSize) - fishing;
            string text = $"Fishing crew: {fishing} fishing";
            if (waiting > 0)
                text += $", {waiting} looking for water nearby";
            text += $". Caught today: {this.fishCaughtToday}.";
            int chests = location.objects.Values.Count(o => IsFishChest(o));
            if (chests > 0)
                text += $" Fish chests here: {chests}.";
            return text;
        }

        private IEnumerable<MenuOption> BuildFishing()
        {
            yield return new HeaderOption("Fishing crew");
            yield return Toggle(FishKey, "Junimos fish for you",
                "Some of the crew walk to open water near you (in the work area), cast a little rod and catch what really bites there: "
                + "the game's own fish for this water, season, weather and time, modded fish too. Faster with your fishing level and the crew's work speed "
                + "('Match my tools' uses your best rod, and they won't fish without one). Catches don't count for your collection.",
                "junimo fishing fish rod catch crew", hostOnly: true, icon: IconOr("fish", "junimo"));
            yield return Slider(FishersKey, "Fishers", 1, 10, 1, v => v == 1 ? "1 Junimo" : $"{v} Junimos",
                "How many of the crew fish (at most the crew size). The rest keep doing the other jobs.", "junimo fishing count", hostOnly: true, icon: IconOr("junimocrew", "junimo"));
            yield return new ChoiceOption(FishChestKey, "Catch goes to", FishChestNames, () => Math.Clamp(Val(FishChestKey), 0, FishChestNames.Length - 1), v => Set(FishChestKey, v))
            {
                Icon = "chest",
                HostOnly = true,
                Description = $"A chest by the water: the crew puts a chest next to their spot and carries each fish to it; when it's full they put down another. "
                              + $"'My wood' pays {ChestWood} Wood per chest from your bag, then the harvest chest. 'My bag' skips the chest. Chests stay where they are.",
                Keywords = "junimo fishing chest storage wood",
            };
            yield return ToggleOn(FishTrashKey, "Trash catches",
                "Off: the crew throws back trash (trash, driftwood, soggy newspaper and so on) and tries again.",
                "junimo fishing trash junk", IconOr("junk", "recycle"), hostOnly: true);
            yield return new NoteOption("junimos.fish.status", "Fishing crew")
            {
                DynamicLabel = this.FishStatus,
            };
        }
    }
}
