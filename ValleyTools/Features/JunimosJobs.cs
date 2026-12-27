using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.Locations;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>The crew's chores. Targets are scanned about once a second; each Junimo takes the nearest open one
    /// (never two on the same target) and works it with the game's own tool, pickup and harvest code.</summary>
    internal sealed partial class JunimosModule
    {
        private const int ScanInterval = 60;
        private const int MaxCandidates = 300;
        private const int WorkPerTick = 3;

        private enum JobKind { Forage, Onion, Debris, Weeds, Twig, Stone, Clump, Tree, Water, Harvest, CrabPot, Grass, Till, Sprinkle, Pave, Hut }

        private sealed class Job
        {
            public JobKind Kind;
            public Vector2 Tile;
            public Vector2 Pixel; // where the work happens
            public float Reach;   // how close a Junimo stands to it
            public object Thing = null!;
            /// <summary>Work from the starter farm plan, which runs until Stop plan whatever the chore toggles say.</summary>
            public bool Plan;

            public bool IsPickup => this.Kind is JobKind.Forage or JobKind.Onion or JobKind.Debris;
        }

        private readonly List<Job> candidates = new();
        private int candidatesTick = -1000;
        /// <summary>Targets the crew gave up on, until the given tick.</summary>
        private readonly Dictionary<object, int> blacklist = new(ReferenceEqualityComparer.Instance);
        private readonly ConditionalWeakTable<Debris, StrongBox<int>> debrisSeen = new();
        private Axe? axe;
        private Pickaxe? pickaxe;
        private Chest? chest;
        private int chestTick = -1000;
        private int coinTick;
        private int soundTick;
        /// <summary>Whether bait for crab pots was on hand at the last scan.</summary>
        private bool crabBait;

        /************ scheduling ************/

        private void UpdateJobs(GameLocation location, Vector2 feet)
        {
            if (Game1.ticks - this.candidatesTick >= ScanInterval || Game1.ticks < this.candidatesTick)
            {
                this.candidatesTick = Game1.ticks;
                this.Scan(location, feet);
            }

            int budget = WorkPerTick;
            bool assigned = false;
            foreach (var j in this.crew)
            {
                if (j.Fish != null || j.TailTicks > 0)
                    continue; // fishing (JunimosFishing.cs), or following through on the last swing
                if (j.Job == null)
                {
                    if (j.Rest > 0)
                    {
                        j.Rest--;
                        continue;
                    }
                    if (j.Mood != null && !Resting(j))
                        continue; // busy being happy
                    if (assigned)
                        continue; // one pick per tick keeps the cost flat
                    assigned = true;
                    j.Job = this.PickJob(location, j);
                    j.JobTicks = 0;
                    j.Hits = 0;
                    j.WorkCooldown = 0;
                    j.Ready = false;
                    if (j.Job == null)
                        j.Rest = 30;
                    else
                        j.Mood = null; // up from its rest
                    continue;
                }

                var job = j.Job;
                j.JobTicks++;
                if (!ChoreStillOn(location, job) || !this.StillThere(location, job))
                {
                    this.Finish(location, j, done: false);
                    continue;
                }
                if (Vector2.Distance(j.Pos, job.Pixel) > job.Reach + 4f)
                {
                    if (j.JobTicks > 900)
                        this.GiveUp(j, 1200);
                    continue;
                }
                if (job.Thing is Tree { falling.Value: true })
                    continue; // wait for it to land, then clear the stump
                if (!j.Ready)
                {
                    // just got there: raise the tool first
                    j.Ready = true;
                    j.SinceHit = 1000;
                    j.WorkCooldown = j.WorkEvery = job.IsPickup ? 8 : 18;
                }
                if (j.WorkCooldown > 0)
                {
                    j.WorkCooldown--;
                    continue;
                }
                if (budget <= 0)
                    continue;
                budget--;

                bool done;
                Patches.CrewSwing = !SharePowers;
                Patches.CrewShare = SharePowers;
                try
                {
                    done = this.DoWork(location, j, job);
                }
                finally
                {
                    Patches.CrewSwing = false;
                    Patches.CrewShare = false;
                }
                j.Hits++;
                j.SinceHit = 0;
                if (!job.IsPickup)
                    j.WorkCooldown = j.WorkEvery = WorkInterval(j);
                if (done)
                    this.Finish(location, j, done: true);
                else if (job.IsPickup || j.Hits > 40 || j.JobTicks > 2400)
                    this.GiveUp(j, 3600);
            }
        }

        private Job? PickJob(GameLocation location, Junimo j)
        {
            Job? best = null;
            int bestIndex = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < this.candidates.Count; i++)
            {
                var c = this.candidates[i];
                float d = Vector2.DistanceSquared(c.Pixel, j.Pos);
                if (d >= bestDist || this.Claimed(c.Thing))
                    continue;
                if (this.blacklist.TryGetValue(c.Thing, out int until) && until > Game1.ticks)
                    continue;
                best = c;
                bestIndex = i;
                bestDist = d;
            }
            if (best == null)
                return null;
            this.candidates.RemoveAt(bestIndex);
            return this.StillThere(location, best) ? best : null;
        }

        private bool Claimed(object thing)
        {
            foreach (var other in this.crew)
            {
                if (other.Job != null && ReferenceEquals(other.Job.Thing, thing))
                    return true;
            }
            return false;
        }

        private void Finish(GameLocation location, Junimo j, bool done)
        {
            var job = j.Job;
            j.Job = null;
            j.Rest = Game1.random.Next(8, 25);
            if (!done || job == null)
                return;
            j.TailPose = WorkPose(job);
            j.TailTicks = 12;
            this.AfterJob(location, j, job, j.Hits);
        }

        private void GiveUp(Junimo j, int ticks)
        {
            if (j.Job != null)
                this.blacklist[j.Job.Thing] = Game1.ticks + ticks;
            bool lost = j.JobTicks > 900;
            j.Job = null;
            j.Rest = 30;
            if (lost)
                this.Express(j, "puzzled", force: true);
        }

        /************ scanning ************/

        private void Scan(GameLocation location, Vector2 feet)
        {
            this.candidates.Clear();
            if (this.blacklist.Count > 0)
            {
                var expired = new List<object>();
                foreach (var pair in this.blacklist)
                {
                    if (pair.Value <= Game1.ticks)
                        expired.Add(pair.Key);
                }
                foreach (var key in expired)
                    this.blacklist.Remove(key);
            }

            var player = Game1.player;
            RefreshToolLevels();
            if (this.ScanPlan(location, feet))
                return; // the starter farm plan has the crew
            bool match = MatchTools;
            bool hasAxe = !match || AxeLevel >= 0;
            bool hasPick = !match || PickLevel >= 0;
            Vector2 center = new((int)(feet.X / Game1.tileSize), (int)(feet.Y / Game1.tileSize));
            var area = WorkArea;
            Rectangle? mark = area == Area.Marked && this.HasMark && this.markLocation == location.NameOrUniqueName ? this.MarkRect() : null;
            float reach = Radius + 0.5f;
            bool InArea(Vector2 tile)
            {
                if (area == Area.WholeLocation)
                    return true;
                if (mark.HasValue)
                    return mark.Value.Contains((int)tile.X, (int)tile.Y);
                return Vector2.Distance(tile, center) <= reach;
            }
            void Add(JobKind kind, Vector2 tile, Vector2 pixel, float standOff, object thing)
            {
                if (InArea(tile))
                    this.candidates.Add(new Job { Kind = kind, Tile = tile, Pixel = pixel, Reach = standOff, Thing = thing });
            }

            bool pickup = WantPickup;
            bool clearDebris = WantDebris;
            bool mining = WantMining;
            bool inMine = location is MineShaft or VolcanoDungeon;
            bool stones = mining || (clearDebris && !inMine);

            // objects: forage, weeds, twigs, stones
            bool forageHere = pickup && !location.isFarmBuildingInterior();
            if (forageHere || clearDebris || stones)
            {
                foreach (var pair in location.objects.Pairs)
                {
                    var obj = pair.Value;
                    var tile = pair.Key;
                    if (forageHere && IsFetchableForage(obj))
                        Add(JobKind.Forage, tile, TileCenter(tile), 6f, obj);
                    else if (clearDebris && obj.IsWeeds())
                        Add(JobKind.Weeds, tile, TileCenter(tile), 44f, obj);
                    else if (clearDebris && hasAxe && obj.IsTwig())
                        Add(JobKind.Twig, tile, TileCenter(tile), 44f, obj);
                    else if (stones && hasPick && obj.IsBreakableStone())
                        Add(JobKind.Stone, tile, TileCenter(tile), 44f, obj);
                }
            }

            // terrain: onions, trees, crops
            bool trees = WantTrees && hasAxe && location is not Town; // town trees on paths only show a warning
            bool saplings = trees && On(SaplingsKey);
            bool water = WantWater;
            bool harvest = WantHarvest;
            if (pickup || trees || water || harvest)
            {
                foreach (var pair in location.terrainFeatures.Pairs)
                {
                    var tile = pair.Key;
                    switch (pair.Value)
                    {
                        case HoeDirt { crop: { } crop } dirt:
                            if (crop.forageCrop.Value)
                            {
                                if (pickup && IsOnion(dirt))
                                    Add(JobKind.Onion, tile, TileCenter(tile), 6f, dirt);
                            }
                            else if (harvest && CanHarvest(dirt))
                                Add(JobKind.Harvest, tile, TileCenter(tile), 40f, dirt);
                            else if (water && NeedsWater(dirt))
                                Add(JobKind.Water, tile, TileCenter(tile), 40f, dirt);
                            break;

                        case Tree tree when trees && CanChop(tree, saplings):
                            Add(JobKind.Tree, tile, TileCenter(tile), 56f, tree);
                            break;
                    }
                }
            }

            // large stumps, logs and boulders
            bool logs = WantLogs;
            bool boulders = mining && WantBoulders;
            if (logs || boulders)
            {
                foreach (var clump in location.resourceClumps)
                {
                    if (clump is GiantCrop || !(logs && IsWoodClump(clump) || boulders && IsRockClump(clump)))
                        continue;
                    if (match && (IsWoodClump(clump) ? AxeLevel : PickLevel) < ClumpNeed(clump))
                        continue; // your own tool couldn't break this yet
                    var size = new Vector2(clump.width.Value, clump.height.Value);
                    var middle = clump.Tile + size / 2f;
                    Add(JobKind.Clump, new Vector2((int)middle.X, (int)middle.Y), clump.Tile * Game1.tileSize + size * 32f + new Vector2(0, 8), 80f, clump);
                }
            }

            // crab pots: empty the ready ones, bait the empty ones (they sit on water, so the crew works them from the shore)
            if (WantCrabPots && location is not (MineShaft or VolcanoDungeon or Caldera))
            {
                var chest = this.DeliveryChest();
                this.crabBait = FindBait(player, chest, out _, out _) != null;
                foreach (var pair in location.objects.Pairs)
                {
                    if (pair.Value is not CrabPot pot || !InArea(pair.Key) || !this.CrabPotNeedsWork(pot, player))
                        continue;
                    if (ShoreSpot(location, pair.Key) is { } spot)
                        Add(JobKind.CrabPot, pair.Key, spot, 8f, pot);
                }
            }

            // things on the ground (also when a chore is on, so its drops get collected)
            if (pickup || AnyWorldJob)
            {
                foreach (var debris in location.debris)
                {
                    if (!this.IsFetchableDebris(debris, player))
                        continue;
                    Vector2 pos = debris.Chunks[0].position.Value + new Vector2(32, 32);
                    Add(JobKind.Debris, new Vector2((int)(pos.X / Game1.tileSize), (int)(pos.Y / Game1.tileSize)), pos, 6f, debris);
                }
            }

            if (this.candidates.Count > MaxCandidates)
            {
                this.candidates.Sort((a, b) => Vector2.DistanceSquared(a.Pixel, feet).CompareTo(Vector2.DistanceSquared(b.Pixel, feet)));
                this.candidates.RemoveRange(MaxCandidates, this.candidates.Count - MaxCandidates);
            }
        }

        private static Vector2 TileCenter(Vector2 tile) => tile * Game1.tileSize + new Vector2(32, 40);

        internal static bool IsFetchableForage(SObject? obj)
            => obj != null && obj.IsSpawnedObject && obj.isForage() && !obj.questItem.Value && obj is not Chest
               && obj.Type != "Crafting" && !obj.IsBreakableStone();

        private static bool IsOnion(HoeDirt dirt)
            => dirt.crop is { } crop && crop.forageCrop.Value && crop.whichForageCrop.Value == "1" && !crop.dead.Value;

        internal static bool NeedsWater(HoeDirt dirt)
            => dirt.crop is { dead.Value: false } && dirt.state.Value != HoeDirt.invisible && !dirt.isWatered() && dirt.needsWatering();

        internal static bool CanHarvest(HoeDirt dirt)
        {
            var crop = dirt.crop;
            if (crop == null || crop.dead.Value || crop.forageCrop.Value || !dirt.readyForHarvest() || string.IsNullOrWhiteSpace(crop.indexOfHarvest.Value))
                return false;
            // flowers stay for bee houses, like the Farm page's auto-harvest
            return ItemRegistry.GetData(crop.indexOfHarvest.Value)?.Category != SObject.flowersCategory;
        }

        private static bool CanChop(Tree tree, bool saplings)
        {
            if (tree.tapped.Value || tree.health.Value <= -99f)
                return false;
            return tree.growthStage.Value >= Tree.treeStage || saplings;
        }

        /// <summary>The tool upgrade the game asks for (ResourceClump.performToolAction): stump copper, hollow log and
        /// boulder steel, meteorite and quarry boulder gold, mine rocks any.</summary>
        private static int ClumpNeed(ResourceClump clump) => clump.parentSheetIndex.Value switch
        {
            ResourceClump.stumpIndex => 1,
            ResourceClump.hollowLogIndex or ResourceClump.boulderIndex => 2,
            ResourceClump.meteoriteIndex or ResourceClump.quarryBoulderIndex => 3,
            _ => 0,
        };

        /// <summary>With "Match my tools": the level of the tool a job uses, or int.MinValue when it uses none.</summary>
        private static int ToolLevelFor(Job job) => job.Kind switch
        {
            JobKind.Tree or JobKind.Twig => AxeLevel,
            JobKind.Stone or JobKind.Weeds => PickLevel,
            JobKind.Clump => IsWoodClump((ResourceClump)job.Thing) ? AxeLevel : PickLevel,
            _ => int.MinValue,
        };

        private static bool IsWoodClump(ResourceClump clump) => clump.parentSheetIndex.Value is ResourceClump.stumpIndex or ResourceClump.hollowLogIndex;

        private static bool IsRockClump(ResourceClump clump)
            => clump.parentSheetIndex.Value is ResourceClump.boulderIndex or ResourceClump.meteoriteIndex or ResourceClump.quarryBoulderIndex
               or ResourceClump.mineRock1Index or ResourceClump.mineRock2Index or ResourceClump.mineRock3Index or ResourceClump.mineRock4Index;

        private bool IsFetchableDebris(Debris debris, Farmer player)
        {
            var type = debris.debrisType.Value;
            if (type != Debris.DebrisType.OBJECT && type != Debris.DebrisType.RESOURCE && type != Debris.DebrisType.ARCHAEOLOGY)
                return false;
            if (debris.Chunks.Count == 0 || debris.player.Value != null || debris.isEssentialItem())
                return false;
            if (debris.DroppedByPlayerID.Value == player.UniqueMultiplayerID)
                return false; // the player threw it away (or it overflowed from a full bag)
            // let it land first
            var seen = this.debrisSeen.GetValue(debris, _ => new StrongBox<int>(Game1.ticks));
            if (Game1.ticks - seen.Value < 60)
                return false;
            if (type != Debris.DebrisType.ARCHAEOLOGY && this.DeliveryChest() != null)
                return true; // the chest may take it; the bag is the fallback
            return debris.item != null
                ? player.couldInventoryAcceptThisItem(debris.item)
                : type == Debris.DebrisType.ARCHAEOLOGY || (!string.IsNullOrEmpty(debris.itemId.Value) && player.couldInventoryAcceptThisItem(debris.itemId.Value, 1, debris.itemQuality));
        }

        /// <summary>Whether the chore behind a job is still switched on, so turning a chore off stops the crew at once.</summary>
        private static bool ChoreStillOn(GameLocation location, Job job)
        {
            if (job.Plan)
                return true;
            return job.Kind switch
            {
                JobKind.Forage or JobKind.Onion or JobKind.Debris => WantPickup,
                JobKind.Weeds or JobKind.Twig => WantDebris,
                JobKind.Stone => WantMining || (WantDebris && location is not (MineShaft or VolcanoDungeon)),
                JobKind.Tree => WantTrees,
                JobKind.Clump => job.Thing is ResourceClump clump && (IsWoodClump(clump) ? WantLogs : WantMining && WantBoulders),
                JobKind.Water => WantWater,
                JobKind.Harvest => WantHarvest,
                JobKind.CrabPot => WantCrabPots,
                _ => true,
            };
        }

        private bool StillThere(GameLocation location, Job job)
        {
            switch (job.Kind)
            {
                case JobKind.Forage:
                    return location.objects.TryGetValue(job.Tile, out var forage) && forage == job.Thing && IsFetchableForage(forage);
                case JobKind.Weeds:
                case JobKind.Twig:
                case JobKind.Stone:
                    return location.objects.TryGetValue(job.Tile, out var obj) && obj == job.Thing;
                case JobKind.Onion:
                    return location.terrainFeatures.TryGetValue(job.Tile, out var onion) && onion == job.Thing && IsOnion((HoeDirt)onion);
                case JobKind.Water:
                    return location.terrainFeatures.TryGetValue(job.Tile, out var dry) && dry == job.Thing && NeedsWater((HoeDirt)dry);
                case JobKind.Harvest:
                    return location.terrainFeatures.TryGetValue(job.Tile, out var ripe) && ripe == job.Thing && CanHarvest((HoeDirt)ripe);
                case JobKind.Tree:
                    return location.terrainFeatures.TryGetValue(job.Tile, out var tree) && tree == job.Thing && !((Tree)tree).tapped.Value && ((Tree)tree).health.Value > -99f;
                case JobKind.Clump:
                    return location.resourceClumps.Contains((ResourceClump)job.Thing);
                case JobKind.CrabPot:
                    return location.objects.TryGetValue(job.Tile, out var pot) && pot == job.Thing && this.CrabPotNeedsWork((CrabPot)pot, Game1.player);
                case JobKind.Grass:
                case JobKind.Till:
                case JobKind.Sprinkle:
                case JobKind.Pave:
                case JobKind.Hut:
                    return this.PlanJobStillThere(location, job);
                default:
                    if (job.Thing is not Debris debris || !location.debris.Contains(debris) || debris.Chunks.Count == 0 || debris.player.Value != null)
                        return false;
                    job.Pixel = debris.Chunks[0].position.Value + new Vector2(32, 32);
                    return true;
            }
        }

        /************ working ************/

        private T UseTool<T>(ref T? cache) where T : Tool, new()
        {
            // an iridium tool, or with "Match my tools" your own level (jobs your tool can't handle are never picked,
            // so the "your tool is too weak" dialogue doesn't pop up)
            cache ??= new T();
            cache.UpgradeLevel = MatchTools ? Math.Max(0, cache is Axe ? AxeLevel : PickLevel) : 4;
            cache.lastUser = Game1.player;
            cache.swingTicker++; // resource clumps ignore a second hit from the same swing
            return cache;
        }

        /// <summary>One hit (or one pickup). Returns true when the target is gone.</summary>
        private bool DoWork(GameLocation location, Junimo j, Job job)
        {
            var tile = job.Tile;
            switch (job.Kind)
            {
                case JobKind.Forage:
                case JobKind.Onion:
                case JobKind.Debris:
                    return this.Grab(location, j, job);

                case JobKind.Weeds:
                {
                    var obj = (SObject)job.Thing;
                    obj.shakeTimer = 0; // a Junimo's tiny swing doesn't wait for the shake to settle
                    if (!obj.performToolAction(this.UseTool(ref this.pickaxe)))
                        return false;
                    location.objects.Remove(tile);
                    return true;
                }

                case JobKind.Twig:
                {
                    var obj = (SObject)job.Thing;
                    if (!obj.performToolAction(this.UseTool(ref this.axe)))
                        return false;
                    location.objects.Remove(tile);
                    return true;
                }

                case JobKind.Stone:
                    return this.BreakStone(location, (SObject)job.Thing, tile);

                case JobKind.Clump:
                {
                    var clump = (ResourceClump)job.Thing;
                    Tool tool = IsWoodClump(clump) ? this.UseTool(ref this.axe) : this.UseTool(ref this.pickaxe);
                    if (!clump.performToolAction(tool, 1, clump.Tile))
                        return false;
                    location.resourceClumps.Remove(clump);
                    return true;
                }

                case JobKind.Tree:
                {
                    var tree = (Tree)job.Thing;
                    if (!tree.performToolAction(this.UseTool(ref this.axe), 0, tile))
                        return false;
                    location.terrainFeatures.Remove(tile);
                    return true;
                }

                case JobKind.Water:
                {
                    var dirt = (HoeDirt)job.Thing;
                    dirt.state.Value = HoeDirt.watered;
                    location.temporarySprites.Add(new TemporaryAnimatedSprite(13, tile * Game1.tileSize, Color.White, 10, Game1.random.NextBool(), 70f)
                    {
                        delayBeforeAnimationStart = 0,
                    });
                    this.Sound(location, "wateringCan", tile);
                    return true;
                }

                case JobKind.Harvest:
                {
                    var dirt = (HoeDirt)job.Thing;
                    var crop = dirt.crop;
                    // the game's scythe path: drops the produce (the crew fetches it) with the normal quality and xp
                    if (crop != null && crop.harvest((int)tile.X, (int)tile.Y, dirt, null, isForcedScytheHarvest: true))
                        dirt.destroyCrop(showAnimation: true);
                    if (CanHarvest(dirt))
                        this.blacklist[dirt] = Game1.ticks + 1200; // nothing came off: don't keep trying
                    return true;
                }

                case JobKind.CrabPot:
                    this.WorkCrabPot(location, j, (CrabPot)job.Thing, tile);
                    return true;

                case JobKind.Grass:
                case JobKind.Till:
                case JobKind.Sprinkle:
                case JobKind.Pave:
                case JobKind.Hut:
                    return this.DoPlanWork(location, j, job);
            }
            return true;
        }

        /************ crab pots ************/

        private static bool CrabPotReady(CrabPot pot) => pot.readyForHarvest.Value && pot.heldObject.Value != null;

        /// <summary>A catch to collect (with room for it), or an empty pot and bait on hand.</summary>
        private bool CrabPotNeedsWork(CrabPot pot, Farmer player)
        {
            if (CrabPotReady(pot))
                return this.DeliveryChest() != null || player.couldInventoryAcceptThisItem(pot.heldObject.Value);
            return this.crabBait && pot.heldObject.Value == null && pot.bait.Value == null && pot.NeedsBait(player);
        }

        /// <summary>Where a Junimo stands to reach a pot: the nearest dry, walkable tile within three tiles, at its edge facing the pot.</summary>
        private static Vector2? ShoreSpot(GameLocation location, Vector2 potTile)
        {
            Vector2? best = null;
            float bestDist = float.MaxValue;
            for (int dy = -3; dy <= 3; dy++)
            {
                for (int dx = -3; dx <= 3; dx++)
                {
                    int x = (int)potTile.X + dx, y = (int)potTile.Y + dy;
                    var tile = new Vector2(x, y);
                    float dist = Vector2.DistanceSquared(tile, potTile);
                    if (dist == 0f || dist >= bestDist || !location.isTileOnMap(x, y) || location.isWaterTile(x, y) || !location.isTilePassable(tile))
                        continue;
                    best = tile;
                    bestDist = dist;
                }
            }
            if (best == null)
                return null;
            Vector2 stand = TileCenter(best.Value);
            Vector2 toward = TileCenter(potTile) - stand;
            if (toward != Vector2.Zero)
                stand += Vector2.Normalize(toward) * 22f; // the shore edge, still on dry land
            return stand;
        }

        /// <summary>Bait from the harvest chest (when delivering there), else the bag. Plain Bait first, so the crew
        /// doesn't use up special bait meant for your rod.</summary>
        private static Item? FindBait(Farmer player, Chest? chest, out IList<Item>? from, out int index)
        {
            var lists = chest != null ? new IList<Item>[] { chest.Items, player.Items } : new IList<Item>[] { player.Items };
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (var items in lists)
                {
                    for (int i = 0; i < items.Count; i++)
                    {
                        if (items[i] is SObject { Category: SObject.baitCategory, Stack: > 0 } bait
                            && (pass == 1 || bait.QualifiedItemId == "(O)685"))
                        {
                            from = items;
                            index = i;
                            return bait;
                        }
                    }
                }
            }
            from = null;
            index = -1;
            return null;
        }

        /// <summary>Collect the catch like CrabPot.checkForAction (book double, fish records, fishing xp) without the player's
        /// pull animation, then bait the pot again if there's bait.</summary>
        private void WorkCrabPot(GameLocation location, Junimo j, CrabPot pot, Vector2 tile)
        {
            var player = Game1.player;
            var chest = this.DeliveryChest();
            if (CrabPotReady(pot))
            {
                var caught = pot.heldObject.Value;
                if (chest == null && !player.couldInventoryAcceptThisItem(caught))
                    return;
                int count = caught.Stack;
                if (Utility.CreateDaySaveRandom(Game1.uniqueIDForThisGame, Game1.stats.DaysPlayed * 77, tile.X * 777f + tile.Y).NextDouble() < 0.25
                    && player.stats.Get("Book_Crabbing") != 0
                    && (chest != null || player.couldInventoryAcceptThisItem(caught.QualifiedItemId, count * 2, caught.Quality)))
                    count *= 2;
                caught.Stack = count;
                pot.heldObject.Value = null;

                if (DataLoader.Fish(Game1.content).TryGetValue(caught.ItemId, out string? raw))
                {
                    string[] fields = raw.Split('/');
                    int min = fields.Length > 5 && int.TryParse(fields[5], out int a) ? a : 1;
                    int max = fields.Length > 6 && int.TryParse(fields[6], out int b) ? b : 10;
                    player.caughtFish(caught.QualifiedItemId, Game1.random.Next(min, Math.Max(min, max) + 1), from_fish_pond: false, count);
                }
                player.gainExperience(Farmer.fishingSkill, 5);

                pot.readyForHarvest.Value = false;
                pot.tileIndexToShow = 710;
                pot.lidFlapping = true;
                pot.lidFlapTimer = 60f;
                pot.bait.Value = null;
                pot.shake = Vector2.Zero;
                pot.shakeTimer = 0f;
                this.Sound(location, "fishingRodBend", tile);

                j.Held = caught.getOne();
                j.HeldTicks = 50;
                this.Give(location, caught, golden: true);
            }

            if (pot.heldObject.Value == null && pot.bait.Value == null && pot.NeedsBait(player)
                && FindBait(player, chest, out var from, out int index) is { } bait && from != null
                && pot.performObjectDropInAction(bait, probe: false, player))
            {
                from[index] = bait.ConsumeStack(1)!; // null empties the slot
                if (from[index] == null && ReferenceEquals(from, chest?.Items))
                    chest!.Items.RemoveEmptySlots();
            }
            this.crabBait = FindBait(player, chest, out _, out _) != null;
        }

        /// <summary>The pickaxe's stone branch (Pickaxe.DoFunction): wear the stone down, then break it with the normal drops,
        /// mining xp and (in the mines) the ladder roll.</summary>
        private bool BreakStone(GameLocation location, SObject stone, Vector2 tile)
        {
            int x = (int)tile.X, y = (int)tile.Y;
            var player = Game1.player;
            this.Sound(location, "hammer", tile);
            if (stone.MinutesUntilReady > 0)
            {
                stone.MinutesUntilReady -= MatchTools ? Math.Max(0, PickLevel) + 1 : 2;
                stone.shakeTimer = 200;
                if (stone.MinutesUntilReady > 0)
                {
                    Game1.createRadialDebris(location, 14, x, y, Game1.random.Next(2, 5), resource: false);
                    return false;
                }
            }

            Game1.Multiplayer.broadcastSprites(location, new TemporaryAnimatedSprite(47, tile * Game1.tileSize, Color.Gray, 10, flipped: false, 80f));
            Game1.createRadialDebris(location, 14, x, y, Game1.random.Next(2, 5), resource: false);
            Game1.Multiplayer.broadcastSprites(location, new TemporaryAnimatedSprite(46, tile * Game1.tileSize, Color.White, 10, flipped: false, 80f)
            {
                motion = new Vector2(0f, -0.6f),
                acceleration = new Vector2(0f, 0.002f),
                alphaFade = 0.015f,
            });
            location.OnStoneDestroyed(stone.ItemId, x, y, player);
            stone.performRemoveAction();
            location.Objects.Remove(tile);
            location.playSound("stoneCrack", tile);
            Game1.stats.RocksCrushed++;
            return true;
        }

        /// <summary>Pick up forage, an onion or ground items, following the game's own rules. Returns false if nothing fit.</summary>
        private bool Grab(GameLocation location, Junimo j, Job job)
        {
            var player = Game1.player;
            Item? shown = null;
            bool took = true;
            switch (job.Kind)
            {
                case JobKind.Forage:
                {
                    var obj = (SObject)job.Thing;
                    var random = Utility.CreateDaySaveRandom(job.Tile.X, job.Tile.Y * 777f);
                    obj.Quality = location.GetHarvestSpawnedObjectQuality(player, true, job.Tile, random);
                    location.objects.Remove(job.Tile);
                    location.OnHarvestedForage(player, obj);
                    Game1.stats.ItemsForaged++;
                    shown = obj.getOne();
                    this.Give(location, obj.getOne(), golden: true);
                    if (player.professions.Contains(Farmer.gatherer) && random.NextDouble() < 0.2)
                    {
                        this.Give(location, obj.getOne(), golden: false);
                        player.gainExperience(Farmer.foragingSkill, 7);
                    }
                    break;
                }

                case JobKind.Onion:
                {
                    var dirt = (HoeDirt)job.Thing;
                    var crop = dirt.crop;
                    // the game's own scythe path: drops the onion (fetched next) and gives the xp
                    if (crop != null && crop.harvest((int)job.Tile.X, (int)job.Tile.Y, dirt, null, isForcedScytheHarvest: true))
                        dirt.destroyCrop(showAnimation: true);
                    break;
                }

                case JobKind.Debris:
                {
                    var debris = (Debris)job.Thing;
                    shown = debris.item?.getOne() ?? (string.IsNullOrEmpty(debris.itemId.Value) ? null : ItemRegistry.Create(debris.itemId.Value, 1, allowNull: true));
                    int before = debris.Chunks.Count;
                    this.StoreDebrisInChest(debris);
                    var chunks = debris.Chunks;
                    for (int i = chunks.Count - 1; i >= 0; i--)
                    {
                        if (!debris.collect(player, chunks[i]))
                            break;
                        chunks.RemoveAt(i);
                    }
                    took = chunks.Count < before;
                    if (!took)
                        return false;
                    break;
                }
            }

            location.temporarySprites.Add(new TemporaryAnimatedSprite(Game1.random.Choose(10, 11), job.Pixel - new Vector2(32, 40), this.Tint(j))
            {
                scale = 0.6f,
                alphaFade = 0.015f,
                layerDepth = 1f,
            });
            if (Game1.ticks - this.coinTick > 8)
            {
                this.coinTick = Game1.ticks;
                location.localSound("coin");
            }
            if (shown != null)
            {
                j.Held = shown;
                j.HeldTicks = 50;
            }
            return took;
        }

        /// <summary>In chest mode, move what fits of a ground item into the harvest chest; the rest goes the normal way.</summary>
        private void StoreDebrisInChest(Debris debris)
        {
            var chest = this.DeliveryChest();
            if (chest == null || debris.debrisType.Value == Debris.DebrisType.ARCHAEOLOGY)
                return;
            bool fresh = SpecialsModule.IsFreshDrop(debris); // never double what a player dropped
            if (debris.item != null)
            {
                var item = debris.item;
                var snapshot = item.getOne();
                snapshot.Stack = item.Stack;
                var left = FarmActions.StoreInChest(chest, item);
                if (left == null)
                {
                    debris.item = null;
                    debris.Chunks.Clear();
                    if (fresh)
                        SpecialsModule.RollGoldenFor(snapshot);
                }
                else
                    debris.item = left;
                return;
            }
            if (string.IsNullOrEmpty(debris.itemId.Value))
                return;
            var chunks = debris.Chunks;
            for (int i = chunks.Count - 1; i >= 0; i--)
            {
                var made = ItemRegistry.Create(debris.itemId.Value, 1, debris.itemQuality, allowNull: true);
                if (made == null)
                    return;
                var snapshot = made.getOne();
                if (FarmActions.StoreInChest(chest, made) != null)
                    return;
                chunks.RemoveAt(i);
                if (fresh)
                    SpecialsModule.RollGoldenFor(snapshot);
            }
        }

        /// <summary>Hand a collected item over: harvest chest (if chosen), else the bag, else at the player's feet.</summary>
        private void Give(GameLocation location, Item item, bool golden)
        {
            if (golden)
                SpecialsModule.RollGoldenFor(item);
            var chest = this.DeliveryChest();
            if (chest != null)
            {
                var left = FarmActions.StoreInChest(chest, item);
                if (left == null)
                    return;
                item = left;
            }
            if (!Game1.player.addItemToInventoryBool(item))
                Game1.createItemDebris(item, Game1.player.getStandingPosition(), -1, location);
        }

        /// <summary>The Farm page's harvest chest when delivery is on (looked up every couple of seconds).</summary>
        private Chest? DeliveryChest()
        {
            if (!On(ChestKey) || !Context.IsMainPlayer)
                return null;
            if (Game1.ticks - this.chestTick > 120 || Game1.ticks < this.chestTick)
            {
                this.chestTick = Game1.ticks;
                this.chest = FarmActions.HarvestChest();
            }
            return this.chest;
        }

        /// <summary>A sound of our own, at most a few times a second.</summary>
        private void Sound(GameLocation location, string cue, Vector2 tile)
        {
            if (Game1.ticks - this.soundTick < 6 && Game1.ticks >= this.soundTick)
                return;
            this.soundTick = Game1.ticks;
            location.playSound(cue, tile);
        }
    }
}
