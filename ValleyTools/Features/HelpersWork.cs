using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.Monsters;
using StardewValley.Pathfinding;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    internal sealed class HelperFish
    {
        public int Step; // 0 walk, 1 cast, 2 wait, 3 bite, 4 reel
        public Vector2 Shore;
        public Vector2 Target;
        public Point Facing;
        public int Ticks;
        public int WaitFor;
        public Item? Catch;
    }

    /// <summary>What hired villagers do each tick: follow you, pick a job that fits, walk there with the game's own path finding,
    /// and work with a tool or weapon drawn in their hands.</summary>
    internal sealed partial class HelpersModule
    {
        private const int SwingTicks = 14;
        private const float WorkRadius = 9f;
        private readonly ConditionalWeakTable<Debris, StrongBox<int>> debrisSeen = new();
        private Pickaxe? weedTool;
        private Axe? axeTool;
        internal const string TreesKey = "helpers.trees";

        /// <summary>A gold-level axe in the helper's hands (stumps need copper, big logs steel). Each hit counts as a new swing.</summary>
        private Axe Axe(Farmer player)
        {
            this.axeTool ??= new Axe { UpgradeLevel = 3 };
            this.axeTool.lastUser = player;
            this.axeTool.swingTicker++;
            return this.axeTool;
        }

        /// <summary>Wild trees and stumps; never fruit trees, tapped trees or saplings. Grown trees only when allowed.</summary>
        private static bool Choppable(Tree tree, bool fellGrown)
        {
            if (tree.tapped.Value || tree.falling.Value || tree.growthStage.Value < Tree.treeStage)
                return false;
            return tree.stump.Value || fellGrown;
        }

        public override void Update(uint ticks)
        {
            if (this.hires.Count == 0 || !Context.IsWorldReady || !Context.IsMainPlayer)
                return;
            foreach (var h in this.hires.ToList())
            {
                try
                {
                    this.Work(h);
                }
                catch (Exception ex)
                {
                    ModEntry.Instance.LogOnce("helper-work-" + h.Npc.Name, $"Hire Help: {h.Npc.Name} hit an error and was sent home: {ex}", LogLevel.Error);
                    this.Dismiss(h);
                }
            }
        }

        private void Work(Hired h)
        {
            var npc = h.Npc;
            var player = Game1.player;
            if (h.ShownTicks > 0)
                h.ShownTicks--;
            if (h.Swing > 0)
                h.Swing--;
            if (h.Cooldown > 0)
                h.Cooldown--;
            if (Game1.timeOfDay >= h.End)
            {
                this.Dismiss(h);
                return;
            }
            npc.ignoreScheduleToday = true;
            if (npc.currentLocation == null)
            {
                this.Dismiss(h);
                return;
            }
            if (npc.currentLocation != player.currentLocation)
            {
                if (Game1.ticks % 30 == 0)
                    this.BringAlong(h, force: false);
                return;
            }
            if (!Context.IsPlayerFree || Game1.eventUp)
                return;
            if (Vector2.Distance(npc.Tile, player.Tile) > 22f)
            {
                this.BringAlong(h, force: true); // left far behind: catch up
                return;
            }
            if (Game1.ticks - h.ThinkTick >= 20 || Game1.ticks < h.ThinkTick)
            {
                h.ThinkTick = Game1.ticks;
                this.Think(h);
            }
            this.Act(h);
            // a swing just started: an add-on character may animate it itself
            if (h.Swing == SwingTicks && h.SwingItem != null)
            {
                h.OwnSwing = false;
                if (HelperRoster.External.TryGetValue(npc.Name, out var external) && external.Swing != null)
                {
                    try
                    {
                        h.OwnSwing = external.Swing(npc, h.SwingItem);
                    }
                    catch (Exception ex)
                    {
                        ModEntry.Instance.LogOnce("hire-swing-" + npc.Name, $"Hire Help: {npc.Name}'s swing failed: {ex.Message}", LogLevel.Trace);
                    }
                }
            }
        }

        /************ following you ************/

        private static bool CanFollowInto(GameLocation? location)
            => location != null && !Game1.eventUp && !Game1.isFestival() && location.Name != "Temp";

        /// <summary>Warp the helper to a free tile next to you (when you change location, or they fell far behind).</summary>
        private void BringAlong(Hired h, bool force)
        {
            var player = Game1.player;
            var location = player.currentLocation;
            if (!CanFollowInto(location))
            {
                h.Left = true;
                return;
            }
            if (!force && h.Npc.currentLocation == location)
                return;
            var spot = FreeTileNear(location, player.Tile, this.hires.IndexOf(h)) ?? player.Tile;
            h.Npc.controller = null;
            h.Npc.temporaryController = null;
            Game1.warpCharacter(h.Npc, location, spot);
            h.Npc.Halt();
            h.Target = null;
            h.Fish = null;
            h.PathGoal = new Point(-1, -1);
            h.Left = false;
        }

        private static Vector2? FreeTileNear(GameLocation location, Vector2 around, int index)
        {
            for (int r = 1; r <= 4; r++)
            {
                for (int i = 0; i < 8 * r; i++)
                {
                    int dx = (int)Math.Round(Math.Cos((i + index * 3) * Math.PI * 2 / (8 * r)) * r);
                    int dy = (int)Math.Round(Math.Sin((i + index * 3) * Math.PI * 2 / (8 * r)) * r);
                    var t = around + new Vector2(dx, dy);
                    if (Walkable(location, t))
                        return t;
                }
            }
            return null;
        }

        private static bool Walkable(GameLocation location, Vector2 t)
            => location.isTileOnMap(t) && !location.isWaterTile((int)t.X, (int)t.Y) && location.isTilePassable(t) && !location.objects.ContainsKey(t)
               && location.getBuildingAt(t) == null;

        /************ choosing work ************/

        private bool Claimed(Hired me, object thing) => this.hires.Any(o => o != me && ReferenceEquals(o.Target, thing));

        private IEnumerable<HelperRole> RolesNow(Hired h)
        {
            if (h.Job is { } job)
                return new[] { job };
            // fighting first when there's a fight, fishing last (it takes a while)
            return h.P.Roles.OrderBy(r => r == HelperRole.Fighter ? 0 : r == HelperRole.Fisher ? 2 : 1);
        }

        private void Think(Hired h)
        {
            var npc = h.Npc;
            var location = npc.currentLocation;
            var player = Game1.player;
            bool medic = h.P.Roles.Contains(HelperRole.Medic) && (h.Job == null || h.Job == HelperRole.Medic);
            if (medic && player.health < player.maxHealth * 0.6f)
            {
                h.Doing = HelperRole.Medic;
                h.Target = player;
                return;
            }
            if (h.Target != null && this.StillValid(h))
                return;
            h.Target = null;

            // loot near them comes first (monster drops, broken stones, crops they cut)
            if (this.FindDebris(h, location))
                return;
            foreach (var role in this.RolesNow(h))
            {
                if (this.FindTarget(h, role, location))
                {
                    h.Doing = role;
                    return;
                }
            }
            h.Fish = null;
        }

        private bool StillValid(Hired h)
        {
            var location = h.Npc.currentLocation;
            switch (h.Target)
            {
                case Monster m:
                    return m.Health > 0 && m.currentLocation == location && Vector2.Distance(m.Tile, Game1.player.Tile) <= WorkRadius + 3;
                case Farmer f:
                    return f.health < f.maxHealth * 0.9f;
                case SObject obj:
                    return location.objects.TryGetValue(h.TargetTile, out var here) && ReferenceEquals(here, obj);
                case HoeDirt dirt:
                    return location.terrainFeatures.TryGetValue(h.TargetTile, out var feature) && ReferenceEquals(feature, dirt)
                           && (JunimosModule.NeedsWater(dirt) || JunimosModule.CanHarvest(dirt));
                case Debris debris:
                    return location.debris.Contains(debris) && debris.Chunks.Count > 0;
                case Tree tree:
                    return location.terrainFeatures.TryGetValue(h.TargetTile, out var standing) && ReferenceEquals(standing, tree) && Choppable(tree, OnByDefault(TreesKey));
                case ResourceClump clump:
                    return location.resourceClumps.Contains(clump);
                case HelperFish fish:
                    return h.Fish == fish && location.isOpenWater((int)fish.Target.X, (int)fish.Target.Y)
                           && Vector2.Distance(fish.Shore, Game1.player.Tile) <= WorkRadius + 6;
            }
            return false;
        }

        private bool FindTarget(Hired h, HelperRole role, GameLocation location)
        {
            var me = h.Npc.Tile;
            var you = Game1.player.Tile;
            object? best = null;
            Vector2 bestTile = Vector2.Zero;
            float bestDist = float.MaxValue;
            void Consider(object thing, Vector2 tile, float limit = WorkRadius)
            {
                if (Vector2.Distance(tile, you) > limit || this.Claimed(h, thing))
                    return;
                float d = Vector2.DistanceSquared(tile, me);
                if (d < bestDist)
                {
                    best = thing;
                    bestTile = tile;
                    bestDist = d;
                }
            }

            switch (role)
            {
                case HelperRole.Fighter:
                    foreach (var monster in location.characters.OfType<Monster>())
                    {
                        if (monster.Health > 0 && !monster.IsInvisible)
                            Consider(monster, monster.Tile);
                    }
                    break;

                case HelperRole.Miner:
                    foreach (var pair in location.objects.Pairs)
                    {
                        if (pair.Value.IsBreakableStone())
                            Consider(pair.Value, pair.Key);
                    }
                    break;

                case HelperRole.Farmhand:
                    foreach (var pair in location.terrainFeatures.Pairs)
                    {
                        if (pair.Value is HoeDirt dirt && (JunimosModule.NeedsWater(dirt) || JunimosModule.CanHarvest(dirt)))
                            Consider(dirt, pair.Key);
                    }
                    foreach (var pair in location.objects.Pairs)
                    {
                        if (pair.Value.IsWeeds())
                            Consider(pair.Value, pair.Key, WorkRadius - 2);
                    }
                    break;

                case HelperRole.Forager:
                    foreach (var pair in location.objects.Pairs)
                    {
                        if (JunimosModule.IsFetchableForage(pair.Value))
                            Consider(pair.Value, pair.Key, WorkRadius + 3);
                    }
                    break;

                case HelperRole.Lumberjack:
                    bool fell = OnByDefault(TreesKey);
                    foreach (var pair in location.terrainFeatures.Pairs)
                    {
                        if (pair.Value is Tree tree && Choppable(tree, fell))
                            Consider(tree, pair.Key);
                    }
                    foreach (var clump in location.resourceClumps)
                    {
                        if (clump.parentSheetIndex.Value is ResourceClump.stumpIndex or ResourceClump.hollowLogIndex)
                            Consider(clump, clump.Tile);
                    }
                    foreach (var pair in location.objects.Pairs)
                    {
                        if (pair.Value.IsTwig())
                            Consider(pair.Value, pair.Key);
                    }
                    break;

                case HelperRole.Fisher:
                    if (location.canFishHere() && this.FindShore(h, location) is { } fish)
                    {
                        h.Fish = fish;
                        best = fish;
                        bestTile = fish.Shore;
                    }
                    break;
            }
            if (best == null)
                return false;
            h.Target = best;
            h.TargetTile = bestTile;
            if (best is not HelperFish)
                h.Fish = null;
            return true;
        }

        private bool FindDebris(Hired h, GameLocation location)
        {
            var player = Game1.player;
            Debris? best = null;
            float bestDist = 5f * Game1.tileSize;
            var feet = h.Npc.getStandingPosition();
            foreach (var debris in location.debris)
            {
                var type = debris.debrisType.Value;
                if (type is not (Debris.DebrisType.OBJECT or Debris.DebrisType.RESOURCE or Debris.DebrisType.ARCHAEOLOGY))
                    continue;
                if (debris.Chunks.Count == 0 || debris.player.Value != null || debris.isEssentialItem() || debris.DroppedByPlayerID.Value == player.UniqueMultiplayerID)
                    continue;
                var seen = this.debrisSeen.GetValue(debris, _ => new StrongBox<int>(Game1.ticks));
                if (Game1.ticks - seen.Value < 60 || this.Claimed(h, debris))
                    continue;
                float d = Vector2.Distance(debris.Chunks[0].position.Value + new Vector2(32, 32), feet);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = debris;
                }
            }
            if (best == null)
                return false;
            h.Target = best;
            var pos = best.Chunks[0].position.Value + new Vector2(32, 32);
            h.TargetTile = new Vector2((int)(pos.X / Game1.tileSize), (int)(pos.Y / Game1.tileSize));
            return true;
        }

        private HelperFish? FindShore(Hired h, GameLocation location)
        {
            if (h.Fish != null)
                return h.Fish;
            var you = Game1.player.Tile;
            HelperFish? best = null;
            float bestScore = float.MaxValue;
            var dirs = new[] { new Point(0, 1), new Point(0, -1), new Point(1, 0), new Point(-1, 0) };
            int r = (int)WorkRadius;
            for (int y = (int)you.Y - r; y <= you.Y + r; y++)
            {
                for (int x = (int)you.X - r; x <= you.X + r; x++)
                {
                    var shore = new Vector2(x, y);
                    if (!Walkable(location, shore) || this.hires.Any(o => o != h && o.Fish != null && Vector2.Distance(o.Fish.Shore, shore) < 3f))
                        continue;
                    foreach (var d in dirs)
                    {
                        if (!location.isOpenWater(x + d.X, y + d.Y))
                            continue;
                        int reach = 1;
                        while (reach < 3 && location.isOpenWater(x + d.X * (reach + 1), y + d.Y * (reach + 1)))
                            reach++;
                        float score = Vector2.Distance(shore, h.Npc.Tile) - reach;
                        if (score < bestScore)
                        {
                            bestScore = score;
                            best = new HelperFish { Shore = shore, Target = new Vector2(x + d.X * reach, y + d.Y * reach), Facing = d };
                        }
                    }
                }
            }
            return best;
        }

        /************ moving ************/

        private static Vector2 Feet(NPC npc) => npc.getStandingPosition();
        private static Vector2 TileMiddle(Vector2 tile) => tile * Game1.tileSize + new Vector2(32, 32);

        /// <summary>Walk toward a tile with the game's path finding; straight there if no path is found.</summary>
        private void MoveTo(Hired h, Vector2 tile)
        {
            var npc = h.Npc;
            var goal = new Point((int)tile.X, (int)tile.Y);
            int age = Game1.ticks - h.PathTick;
            bool fresh = goal == h.PathGoal && age < 90 && age >= 0;
            if (fresh && npc.controller != null)
                return;
            if (!fresh && npc.controller != null && age >= 0 && age < 20 && Math.Abs(goal.X - h.PathGoal.X) + Math.Abs(goal.Y - h.PathGoal.Y) <= 2)
                return; // a moving target (monster, you): re-plan a few times a second at most
            if (!fresh)
            {
                h.PathGoal = goal;
                h.PathTick = Game1.ticks;
                npc.controller = null;
                try
                {
                    var controller = new PathFindController(npc, npc.currentLocation, goal, 2, null, 600);
                    if (controller.pathToEndPoint is { Count: > 0 })
                    {
                        npc.controller = controller;
                        return;
                    }
                }
                catch
                {
                    // no path: walk straight
                }
            }
            if (npc.controller == null)
                this.WalkStraight(h, TileMiddle(tile));
        }

        private void WalkStraight(Hired h, Vector2 pixel)
        {
            var npc = h.Npc;
            Vector2 delta = pixel - Feet(npc);
            float dist = delta.Length();
            if (dist < 2f)
                return;
            Vector2 step = delta / dist * Math.Min(4f, dist);
            var next = Feet(npc) + step;
            if (npc.currentLocation.isWaterTile((int)(next.X / Game1.tileSize), (int)(next.Y / Game1.tileSize)))
            {
                // never walk on water: drop this job for now
                h.Target = null;
                h.Fish = null;
                return;
            }
            npc.Position += step;
            int dir = Math.Abs(delta.X) > Math.Abs(delta.Y) ? (delta.X > 0 ? 1 : 3) : (delta.Y > 0 ? 2 : 0);
            npc.FacingDirection = dir;
            int start = dir switch { 0 => 8, 1 => 4, 3 => 12, _ => 0 };
            npc.Sprite.Animate(Game1.currentGameTime, start, 4, 110f);
        }

        private static void Stop(NPC npc)
        {
            if (npc.controller != null)
                npc.controller = null;
            npc.Halt();
        }

        private static int DirTo(Vector2 from, Vector2 to)
        {
            var d = to - from;
            return Math.Abs(d.X) > Math.Abs(d.Y) ? (d.X > 0 ? 1 : 3) : (d.Y > 0 ? 2 : 0);
        }

        /// <summary>A walkable tile next to a target tile (stones and crops can't be walked onto).</summary>
        private static Vector2 StandTile(GameLocation location, Vector2 target, Vector2 from)
        {
            Vector2 best = target;
            float bestDist = float.MaxValue;
            foreach (var d in new[] { new Vector2(0, 1), new Vector2(0, -1), new Vector2(1, 0), new Vector2(-1, 0) })
            {
                var t = target + d;
                if (!Walkable(location, t))
                    continue;
                float dist = Vector2.Distance(t, from);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = t;
                }
            }
            return best;
        }

        private void Follow(Hired h)
        {
            var npc = h.Npc;
            var player = Game1.player;
            float dist = Vector2.Distance(npc.Tile, player.Tile);
            if (dist <= 2.5f)
            {
                if (npc.controller != null)
                    Stop(npc);
                return;
            }
            int index = this.hires.IndexOf(h);
            var behind = player.FacingDirection switch { 0 => new Vector2(0, 2), 1 => new Vector2(-2, 0), 3 => new Vector2(2, 0), _ => new Vector2(0, -2) };
            var side = player.FacingDirection is 0 or 2 ? new Vector2(index - 1, 0) : new Vector2(0, index - 1);
            var goal = player.Tile + behind + side;
            if (!Walkable(npc.currentLocation, goal))
                goal = FreeTileNear(npc.currentLocation, player.Tile, index) ?? player.Tile;
            this.MoveTo(h, goal);
        }

        /************ working ************/

        private void Act(Hired h)
        {
            var npc = h.Npc;
            var location = npc.currentLocation;
            if (h.Target == null)
            {
                this.Follow(h);
                return;
            }

            Vector2 targetPixel;
            Vector2 standTile;
            float reach;
            switch (h.Target)
            {
                case Monster m:
                    targetPixel = m.getStandingPosition();
                    standTile = m.Tile;
                    reach = 84f;
                    break;
                case Farmer f:
                    targetPixel = f.getStandingPosition();
                    standTile = FreeTileNear(location, f.Tile, 0) ?? f.Tile;
                    reach = 100f;
                    break;
                case Debris debris:
                    targetPixel = debris.Chunks[0].position.Value + new Vector2(32, 32);
                    standTile = h.TargetTile;
                    reach = 40f;
                    break;
                case HelperFish fish:
                    targetPixel = TileMiddle(fish.Shore);
                    standTile = fish.Shore;
                    reach = 12f;
                    break;
                default:
                    targetPixel = TileMiddle(h.TargetTile);
                    standTile = StandTile(location, h.TargetTile, npc.Tile);
                    reach = 76f;
                    break;
            }

            if (Vector2.Distance(Feet(npc), targetPixel) > reach)
            {
                if (h.Fish is { Step: > 0 } f2)
                    f2.Step = 0;
                this.MoveTo(h, standTile);
                return;
            }
            Stop(npc);
            if (h.Target is HelperFish atShore)
            {
                npc.faceDirection(atShore.Facing.X > 0 ? 1 : atShore.Facing.X < 0 ? 3 : atShore.Facing.Y < 0 ? 0 : 2);
                this.Fishing(h, atShore);
                return;
            }
            npc.faceDirection(DirTo(Feet(npc), targetPixel));
            if (h.Cooldown > 0)
                return;

            var player = Game1.player;
            switch (h.Target)
            {
                case Monster monster:
                {
                    h.Cooldown = Cd(h, 38);
                    h.Swing = SwingTicks;
                    h.SwingItem = WeaponId(h.P);
                    location.playSound("swordswipe", npc.Tile);
                    int hearts = player.getFriendshipHeartLevelForNPC(npc.Name);
                    int min = 3, max = 6;
                    if (h.SwingItem != null && Game1.weaponData.TryGetValue(h.SwingItem[3..], out var weapon))
                    {
                        min = weapon.MinDamage;
                        max = weapon.MaxDamage;
                    }
                    float bonus = (1f + hearts * 0.05f) * Power(h);
                    var area = monster.GetBoundingBox();
                    area.Inflate(24, 24);
                    int before = monster.Health;
                    location.damageMonster(area, (int)(min * bonus), (int)(max * bonus) + 1, false, 1f, 0, 0.04f, 1.5f, true, player);
                    // a one-hit kill or taking down a big one is worth bragging about
                    this.Gain(h, monster.Health <= 0 ? 4 : 1);
                    if (monster.Health <= 0 && (before >= monster.MaxHealth || monster.MaxHealth >= 150))
                        this.Say(h, "awesome", force: monster.MaxHealth >= 150);
                    else
                        this.Say(h, "fight");
                    break;
                }

                case Farmer you:
                {
                    h.Cooldown = Cd(h, 150);
                    h.Swing = SwingTicks;
                    h.SwingItem = "(O)773"; // a life elixir in hand
                    int heal = Math.Max(10, (int)(you.maxHealth * 0.15f));
                    you.health = Math.Min(you.maxHealth, you.health + heal);
                    you.Stamina = Math.Min(you.MaxStamina, you.Stamina + 10f);
                    for (int i = 0; i < 6; i++)
                    {
                        location.temporarySprites.Add(new TemporaryAnimatedSprite(10, you.Position + new Vector2(Game1.random.Next(-24, 40), Game1.random.Next(-96, 0)), Color.LightGreen)
                        {
                            scale = 0.7f,
                            delayBeforeAnimationStart = i * 60,
                        });
                    }
                    location.playSound("healSound", you.Tile);
                    h.Healed++;
                    if (h.Healed == 1 || Game1.random.NextDouble() < 0.3)
                        this.Say(h, "heal", force: h.Healed == 1);
                    this.Gain(h, 3);
                    break;
                }

                case Debris debris:
                    this.TakeDebris(h, location, debris);
                    h.Target = null;
                    break;

                case HoeDirt dirt:
                    h.Cooldown = Cd(h, 30);
                    h.Swing = SwingTicks;
                    if (JunimosModule.NeedsWater(dirt))
                    {
                        h.SwingItem = "(T)WateringCan";
                        dirt.state.Value = HoeDirt.watered;
                        location.temporarySprites.Add(new TemporaryAnimatedSprite(13, h.TargetTile * Game1.tileSize, Color.White, 10, Game1.random.NextBool(), 70f));
                        location.playSound("wateringCan", h.TargetTile);
                    }
                    else if (dirt.crop is { } crop)
                    {
                        h.SwingItem = "(W)47";
                        if (crop.harvest((int)h.TargetTile.X, (int)h.TargetTile.Y, dirt, null, isForcedScytheHarvest: true))
                            dirt.destroyCrop(showAnimation: true);
                        location.playSound("harvest", h.TargetTile);
                    }
                    this.Say(h, "farm");
                    this.Gain(h, 1);
                    h.Target = null;
                    break;

                case SObject obj when obj.IsBreakableStone():
                    h.Cooldown = Cd(h, 30);
                    h.Swing = SwingTicks;
                    h.SwingItem = "(T)Pickaxe";
                    if (this.HitStone(location, obj, h.TargetTile))
                    {
                        this.Say(h, "mine");
                        this.Gain(h, 2);
                        h.Target = null;
                    }
                    break;

                case SObject obj when obj.IsWeeds():
                    h.Cooldown = Cd(h, 24);
                    h.Swing = SwingTicks;
                    h.SwingItem = "(W)47";
                    this.weedTool ??= new Pickaxe();
                    this.weedTool.lastUser = player;
                    obj.shakeTimer = 0;
                    if (obj.performToolAction(this.weedTool))
                        location.objects.Remove(h.TargetTile);
                    h.Target = null;
                    break;

                case SObject forage when JunimosModule.IsFetchableForage(forage):
                {
                    h.Cooldown = Cd(h, 20);
                    var random = Utility.CreateDaySaveRandom(h.TargetTile.X, h.TargetTile.Y * 777f);
                    forage.Quality = location.GetHarvestSpawnedObjectQuality(player, true, h.TargetTile, random);
                    location.objects.Remove(h.TargetTile);
                    location.OnHarvestedForage(player, forage);
                    Game1.stats.ItemsForaged++;
                    location.playSound("pickUpItem", h.TargetTile);
                    this.Say(h, forage.Quality >= SObject.highQuality ? "awesome" : "forage", force: forage.Quality >= SObject.bestQuality);
                    this.Deliver(h, forage);
                    this.Gain(h, 2);
                    h.Target = null;
                    break;
                }

                case Tree tree:
                {
                    h.Cooldown = Cd(h, 34);
                    h.Swing = SwingTicks;
                    h.SwingItem = "(T)Axe";
                    var axe = this.Axe(player);
                    bool wasStump = tree.stump.Value;
                    if (tree.performToolAction(axe, 0, h.TargetTile))
                    {
                        location.terrainFeatures.Remove(h.TargetTile);
                        h.Target = null;
                    }
                    else if (tree.falling.Value && !wasStump)
                    {
                        this.Say(h, "chop", force: true);
                        this.Gain(h, 4);
                        h.Target = null; // let it fall; the stump is next
                        h.Cooldown = Cd(h, 90);
                    }
                    break;
                }

                case ResourceClump clump:
                {
                    h.Cooldown = Cd(h, 34);
                    h.Swing = SwingTicks;
                    h.SwingItem = "(T)Axe";
                    if (clump.performToolAction(this.Axe(player), 1, clump.Tile))
                    {
                        location.resourceClumps.Remove(clump);
                        this.Say(h, clump.parentSheetIndex.Value == ResourceClump.hollowLogIndex ? "awesome" : "chop", force: true);
                        this.Gain(h, 4);
                        h.Target = null;
                    }
                    break;
                }

                case SObject twig when twig.IsTwig():
                    h.Cooldown = Cd(h, 24);
                    h.Swing = SwingTicks;
                    h.SwingItem = "(T)Axe";
                    if (twig.performToolAction(this.Axe(player)))
                        location.objects.Remove(h.TargetTile);
                    h.Target = null;
                    break;

                default:
                    h.Target = null;
                    break;
            }
        }

        /// <summary>The pickaxe's stone branch: wear it down, then break it with the normal drops (they pick those up next).</summary>
        private bool HitStone(GameLocation location, SObject stone, Vector2 tile)
        {
            int x = (int)tile.X, y = (int)tile.Y;
            location.playSound("hammer", tile);
            if (stone.MinutesUntilReady > 0)
            {
                stone.MinutesUntilReady -= 2;
                stone.shakeTimer = 200;
                if (stone.MinutesUntilReady > 0)
                {
                    Game1.createRadialDebris(location, 14, x, y, Game1.random.Next(2, 5), resource: false);
                    return false;
                }
            }
            Game1.Multiplayer.broadcastSprites(location, new TemporaryAnimatedSprite(47, tile * Game1.tileSize, Color.Gray, 10, flipped: false, 80f));
            Game1.createRadialDebris(location, 14, x, y, Game1.random.Next(2, 5), resource: false);
            location.OnStoneDestroyed(stone.ItemId, x, y, Game1.player);
            stone.performRemoveAction();
            location.Objects.Remove(tile);
            location.playSound("stoneCrack", tile);
            Game1.stats.RocksCrushed++;
            return true;
        }

        private void TakeDebris(Hired h, GameLocation location, Debris debris)
        {
            var items = new List<Item>();
            if (debris.item != null)
                items.Add(debris.item);
            else if (!string.IsNullOrEmpty(debris.itemId.Value) && ItemRegistry.Create(debris.itemId.Value, debris.Chunks.Count, debris.itemQuality, allowNull: true) is { } made)
                items.Add(made);
            location.debris.Remove(debris);
            if (items.Count == 0)
                return;
            location.playSound("coin", h.Npc.Tile);
            foreach (var item in items)
                this.Deliver(h, item);
        }

        /************ fishing ************/

        private void Fishing(Hired h, HelperFish f)
        {
            var location = h.Npc.currentLocation;
            f.Ticks++;
            switch (f.Step)
            {
                case 0:
                    f.Step = 1;
                    f.Ticks = 0;
                    break;
                case 1: // cast
                    if (f.Ticks == 14)
                        location.playSound("cast", f.Shore);
                    if (f.Ticks >= 40)
                    {
                        location.playSound("dropItemInWater", f.Target);
                        f.Step = 2;
                        f.Ticks = 0;
                        f.WaitFor = Cd(h, Game1.random.Next(240, 720));
                    }
                    break;
                case 2: // wait
                    if (f.Ticks >= f.WaitFor)
                    {
                        location.playSound("fishBite", f.Target);
                        h.Npc.doEmote(16);
                        f.Step = 3;
                        f.Ticks = 0;
                    }
                    break;
                case 3: // bite
                    if (f.Ticks >= 24)
                    {
                        int depth = Math.Clamp(FishingRod.distanceToLand((int)f.Target.X, (int)f.Target.Y, location), 0, 5);
                        try
                        {
                            f.Catch = location.getFish(Game1.random.Next(100, 500), null, depth, Game1.player, 0.0, f.Target);
                        }
                        catch (Exception ex)
                        {
                            ModEntry.Instance.LogOnce("helper-fish-" + location.NameOrUniqueName, $"Hire Help: fishing in {location.NameOrUniqueName} failed: {ex.Message}");
                            f.Catch = null;
                        }
                        location.playSound("FishHit", f.Shore);
                        f.Step = 4;
                        f.Ticks = 0;
                    }
                    break;
                default: // reel
                    if (f.Ticks >= 36)
                    {
                        location.playSound("pullItemFromWater", f.Shore);
                        if (f.Catch != null)
                        {
                            bool rare = f.Catch.HasContextTag("fish_legendary") || f.Catch is SObject { Price: >= 250 };
                            this.Say(h, rare ? "rare" : "fish", force: rare);
                            this.Gain(h, rare ? 10 : 4);
                            this.Deliver(h, f.Catch);
                            f.Catch = null;
                        }
                        f.Step = 1;
                        f.Ticks = 0;
                    }
                    break;
            }
        }

        /************ drawing ************/

        public override void RenderedWorld(SpriteBatch b)
        {
            if (this.hires.Count == 0 || Game1.eventUp)
                return;
            foreach (var h in this.hires)
            {
                var npc = h.Npc;
                if (npc.currentLocation != Game1.currentLocation)
                    continue;
                try
                {
                    this.DrawHelper(b, h);
                }
                catch (Exception ex)
                {
                    ModEntry.Instance.LogOnce("helper-draw", $"Hire Help: drawing failed: {ex.Message}");
                }
            }
        }

        private static Vector2 Hand(NPC npc)
        {
            var feet = Game1.GlobalToLocal(Game1.viewport, npc.getStandingPosition());
            return npc.FacingDirection switch
            {
                0 => feet + new Vector2(-14, -60),
                1 => feet + new Vector2(22, -46),
                3 => feet + new Vector2(-22, -46),
                _ => feet + new Vector2(14, -42),
            };
        }

        private void DrawHelper(SpriteBatch b, Hired h)
        {
            var npc = h.Npc;
            var hand = Hand(npc);
            int facing = npc.FacingDirection;

            // a tool or weapon swing
            if (h.Swing > 0 && h.SwingItem != null && !h.OwnSwing)
            {
                var data = ItemRegistry.GetDataOrErrorItem(h.SwingItem);
                float t = 1f - h.Swing / (float)SwingTicks;
                float baseAngle = facing switch { 0 => -MathHelper.PiOver2, 1 => 0f, 3 => MathHelper.Pi, _ => MathHelper.PiOver2 };
                bool mirror = facing is 3 or 0;
                float from = baseAngle + (mirror ? 1.4f : -1.4f), to = baseAngle + (mirror ? -1.1f : 1.1f);
                float angle = MathHelper.Lerp(from, to, Ease(t));
                if (h.SwingItem == "(T)WateringCan")
                    angle = baseAngle + (mirror ? -0.5f : 0.5f) * (float)Math.Sin(t * Math.PI);
                // item sprites point up-right (-45 degrees); turn them to the swing angle, held by the bottom-left end
                b.Draw(data.GetTexture(), hand, data.GetSourceRect(), Color.White, angle + MathHelper.PiOver4, new Vector2(2, 14), 3.5f, SpriteEffects.None, 0.99f);
            }

            // fishing
            if (h.Target is HelperFish f && f.Step > 0)
                this.DrawRod(b, h, f, hand);

            // what they just found, held up for a moment
            if (h.ShownTicks > 0 && h.Shown != null)
            {
                var data = ItemRegistry.GetDataOrErrorItem(h.Shown.QualifiedItemId);
                var head = Game1.GlobalToLocal(Game1.viewport, npc.getStandingPosition()) - new Vector2(0, 150 + (50 - h.ShownTicks) * 0.6f);
                b.Draw(data.GetTexture(), head, data.GetSourceRect(), Color.White * Math.Min(1f, h.ShownTicks / 15f), 0f, new Vector2(8, 8), 3f, SpriteEffects.None, 0.99f);
            }
        }

        private static float Ease(float t) => 1f - (1f - t) * (1f - t);

        private void DrawRod(SpriteBatch b, Hired h, HelperFish f, Vector2 hand)
        {
            double now = Game1.currentGameTime.TotalGameTime.TotalMilliseconds;
            var water = Game1.GlobalToLocal(Game1.viewport, f.Target * Game1.tileSize + new Vector2(32, 36));
            float side = f.Facing.X != 0 ? f.Facing.X : (h.Npc.FacingDirection == 3 ? -1 : 1);
            float forward = (float)Math.Atan2(f.Facing.Y * 0.6f - 1f, f.Facing.X == 0 ? side * 0.3f : f.Facing.X);
            float back = forward + (side >= 0 ? -1.9f : 1.9f);
            float angle = forward;
            if (f.Step == 1)
            {
                float t = f.Ticks / 40f;
                angle = t < 0.4f ? MathHelper.Lerp(forward, back, t / 0.4f) : MathHelper.Lerp(back, forward, Math.Min(1f, (t - 0.4f) / 0.25f));
            }
            else if (f.Step == 4)
                angle = forward - side * 0.35f * (float)Math.Sin(f.Ticks / 4f);
            else if (f.Step == 3)
                angle = forward + side * 0.25f;
            var tip = hand + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * 64f;
            JunimosModule.DrawStick(b, hand, tip, 4f, new Color(120, 72, 30));

            Vector2 bobber;
            switch (f.Step)
            {
                case 1:
                {
                    float t = (f.Ticks - 16) / 24f;
                    if (t <= 0f)
                    {
                        bobber = tip + new Vector2(0, 10);
                        break;
                    }
                    t = Math.Min(1f, t);
                    bobber = Vector2.Lerp(tip, water, t) - new Vector2(0, (float)Math.Sin(t * Math.PI) * 100f);
                    break;
                }
                case 2:
                    bobber = water + new Vector2(0, (float)Math.Sin(now / 350.0) * 3f);
                    break;
                case 3:
                    bobber = water + new Vector2(0, f.Ticks % 8 < 4 ? 9f : 2f);
                    break;
                default:
                {
                    float t = Math.Min(1f, f.Ticks / 36f);
                    bobber = Vector2.Lerp(water, hand + new Vector2(0, -30), t) - new Vector2(0, (float)Math.Sin(t * Math.PI) * 120f);
                    if (f.Catch != null)
                    {
                        var data = ItemRegistry.GetDataOrErrorItem(f.Catch.QualifiedItemId);
                        b.Draw(data.GetTexture(), bobber, data.GetSourceRect(), Color.White, (float)Math.Sin(f.Ticks / 3f) * 0.6f, new Vector2(8, 8), 3.5f, SpriteEffects.None, 0.995f);
                    }
                    break;
                }
            }
            JunimosModule.DrawLine(b, tip, bobber, f.Step is 3 or 4 ? 2f : 16f);
            if (f.Step is 2 or 3 || (f.Step == 1 && f.Ticks >= 16) || (f.Step == 4 && f.Catch == null))
                JunimosModule.DrawBobber(b, bobber, f.Step is 2 or 3);
        }
    }
}
