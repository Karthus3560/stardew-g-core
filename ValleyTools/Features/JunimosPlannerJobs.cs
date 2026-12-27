using ValleyTools.Framework;
using System;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Starter farm plan as crew jobs, one phase at a time: clear, till, sprinklers, paths, hut.</summary>
    internal sealed partial class JunimosModule
    {
        private MeleeWeapon? scythe;

        private static PlanPhase? PhaseOf(JobKind kind) => kind switch
        {
            JobKind.Forage or JobKind.Weeds or JobKind.Twig or JobKind.Stone or JobKind.Clump or JobKind.Tree or JobKind.Grass => PlanPhase.Clear,
            JobKind.Till => PlanPhase.Till,
            JobKind.Sprinkle => PlanPhase.Sprinklers,
            JobKind.Pave => PlanPhase.Paths,
            JobKind.Hut => PlanPhase.Hut,
            _ => null,
        };

        /// <summary>Called from Scan: while a plan runs in this location, fill the candidates with the current phase's jobs
        /// (moving on when a phase is finished) and return true so the normal chores wait.</summary>
        private bool ScanPlan(GameLocation location, Vector2 feet)
        {
            var p = this.plan;
            if (p == null)
                return false;
            if (p.GameId != Game1.uniqueIDForThisGame)
            {
                this.plan = null; // another save was loaded
                return false;
            }
            if (!Context.IsMainPlayer || p.Location != location.NameOrUniqueName)
                return false;

            for (int guard = 0; guard < 8 && this.plan == p; guard++)
            {
                int open = this.AddPhaseJobs(location, p);
                if (open > 0 || this.crew.Any(j => j.Job != null && PhaseOf(j.Job.Kind) == p.Phase))
                    break;
                p.Phase++;
                if (p.Phase == PlanPhase.Done)
                    this.FinishPlan(p);
            }

            // collect the drops from the clearing
            var around = p.Area;
            around.Inflate(3, 3);
            var player = Game1.player;
            foreach (var debris in location.debris)
            {
                if (!this.IsFetchableDebris(debris, player))
                    continue;
                Vector2 pos = debris.Chunks[0].position.Value + new Vector2(32, 32);
                var tile = new Vector2((int)(pos.X / Game1.tileSize), (int)(pos.Y / Game1.tileSize));
                if (around.Contains((int)tile.X, (int)tile.Y))
                    this.candidates.Add(new Job { Kind = JobKind.Debris, Tile = tile, Pixel = pos, Reach = 6f, Thing = debris, Plan = true });
            }
            return true;
        }

        /// <summary>Add the jobs of the plan's current phase. Returns how many can still be picked (not given up on).</summary>
        private int AddPhaseJobs(GameLocation location, FarmPlan p)
        {
            int open = 0;
            void Add(JobKind kind, Vector2 tile, Vector2 pixel, float reach, object thing)
            {
                this.candidates.Add(new Job { Kind = kind, Tile = tile, Pixel = pixel, Reach = reach, Thing = thing, Plan = true });
                if (!(this.blacklist.TryGetValue(thing, out int until) && until > Game1.ticks))
                    open++;
            }

            switch (p.Phase)
            {
                case PlanPhase.Clear:
                {
                    bool match = MatchTools;
                    bool hasAxe = !match || AxeLevel >= 0, hasPick = !match || PickLevel >= 0;
                    bool trees = WantTrees && hasAxe;
                    bool saplings = trees && On(SaplingsKey);
                    var area = p.Area;
                    for (int y = area.Top; y < area.Bottom; y++)
                    {
                        for (int x = area.Left; x < area.Right; x++)
                        {
                            var tile = new Vector2(x, y);
                            if (location.objects.TryGetValue(tile, out var obj))
                            {
                                if (IsFetchableForage(obj))
                                    Add(JobKind.Forage, tile, TileCenter(tile), 6f, obj);
                                else if (obj.IsWeeds())
                                    Add(JobKind.Weeds, tile, TileCenter(tile), 44f, obj);
                                else if (hasAxe && obj.IsTwig())
                                    Add(JobKind.Twig, tile, TileCenter(tile), 44f, obj);
                                else if (hasPick && obj.IsBreakableStone())
                                    Add(JobKind.Stone, tile, TileCenter(tile), 44f, obj);
                            }
                            if (location.terrainFeatures.TryGetValue(tile, out var feature))
                            {
                                if (feature is Grass grass)
                                    Add(JobKind.Grass, tile, TileCenter(tile), 44f, grass);
                                else if (feature is Tree tree && trees && CanChop(tree, saplings))
                                    Add(JobKind.Tree, tile, TileCenter(tile), 56f, tree);
                            }
                        }
                    }
                    foreach (var clump in location.resourceClumps)
                    {
                        if (clump is GiantCrop)
                            continue;
                        bool wood = IsWoodClump(clump);
                        if (!(wood ? hasAxe : IsRockClump(clump) && hasPick))
                            continue;
                        if (match && (wood ? AxeLevel : PickLevel) < ClumpNeed(clump))
                            continue;
                        var bounds = new Rectangle((int)clump.Tile.X, (int)clump.Tile.Y, clump.width.Value, clump.height.Value);
                        if (!bounds.Intersects(area))
                            continue;
                        var size = new Vector2(clump.width.Value, clump.height.Value);
                        var middle = clump.Tile + size / 2f;
                        Add(JobKind.Clump, new Vector2((int)middle.X, (int)middle.Y), clump.Tile * Game1.tileSize + size * 32f + new Vector2(0, 8), 80f, clump);
                    }
                    break;
                }

                case PlanPhase.Till:
                    foreach (var cell in p.Cells)
                    {
                        if (cell.Kind != CellKind.Bed || !this.CellOpen(location, p, cell))
                            continue;
                        Add(JobKind.Till, cell.Tile, TileCenter(cell.Tile), 40f, cell);
                    }
                    break;

                case PlanPhase.Sprinklers:
                {
                    var chest = this.PlanChest();
                    foreach (var cell in p.Cells)
                    {
                        if (cell.Kind is not (CellKind.Sprinkler or CellKind.Scarecrow) || cell.Item == null || !this.CellOpen(location, p, cell))
                            continue;
                        if (!p.Free && Owned(cell.Item, chest) == 0)
                        {
                            this.RunOut(p, cell.Kind, cell.Item);
                            continue;
                        }
                        Add(JobKind.Sprinkle, cell.Tile, TileCenter(cell.Tile), 40f, cell);
                    }
                    break;
                }

                case PlanPhase.Paths:
                    if (p.FloorId == null || p.PathItemId == null)
                        break;
                    if (!p.Free && !p.OutOfPaths && Owned(p.PathItemId, this.PlanChest()) == 0 && p.Cells.Any(c => c.Kind == CellKind.Path && !c.Done && !c.Failed && !c.Blocked))
                        this.RunOut(p, CellKind.Path, p.PathItemId);
                    foreach (var cell in p.Cells)
                    {
                        if (cell.Kind != CellKind.Path || !this.CellOpen(location, p, cell))
                            continue;
                        Add(JobKind.Pave, cell.Tile, TileCenter(cell.Tile), 40f, cell);
                    }
                    break;

                case PlanPhase.Hut:
                    if (p.HutJob is { Done: false, Failed: false } hut)
                        Add(JobKind.Hut, hut.Tile, p.HutPixel, 30f, hut);
                    break;
            }
            return open;
        }

        /// <summary>Out of an item in "Use my items" mode: the rest of the cells that need it are skipped.</summary>
        private void RunOut(FarmPlan p, CellKind kind, string itemId)
        {
            foreach (var cell in p.Cells)
            {
                if (cell.Kind == kind && !cell.Done && (kind == CellKind.Path || cell.Item == itemId))
                    cell.Failed = true;
            }
            string? id = ItemRegistry.QualifyItemId(itemId) ?? itemId;
            if (kind == CellKind.Path)
                p.OutOfPaths = true;
            if (!p.OutOf.Add(id))
                return;
            string note = Tr.F($"Ran out of {ItemName(id)}.");
            p.Notes.Add(note);
            Game1.showGlobalMessage(Tr.T("Starter farm: ") + note);
        }

        /// <summary>Whether a cell still needs work; marks it done (already as planned) or failed (something got in the way).</summary>
        private bool CellOpen(GameLocation location, FarmPlan p, PlanCell cell)
        {
            if (cell.Done || cell.Failed || cell.Blocked)
                return false;
            var tile = cell.Tile;
            location.objects.TryGetValue(tile, out var obj);
            location.terrainFeatures.TryGetValue(tile, out var feature);
            switch (cell.Kind)
            {
                case CellKind.Bed:
                    if (feature is HoeDirt)
                    {
                        cell.Done = true;
                        p.Tilled++;
                        return false;
                    }
                    if (obj != null || feature is not (null or Grass))
                        cell.Failed = true;
                    break;

                case CellKind.Sprinkler:
                case CellKind.Scarecrow:
                    if (obj != null && (cell.Kind == CellKind.Sprinkler ? obj.IsSprinkler() : obj.IsScarecrow()))
                    {
                        cell.Done = true;
                        p.Placed++;
                        return false;
                    }
                    if (obj != null || feature is not (null or Grass or HoeDirt { crop: null }))
                        cell.Failed = true;
                    break;

                case CellKind.Path:
                    if (feature is Flooring)
                    {
                        cell.Done = true;
                        p.Paved++;
                        return false;
                    }
                    if (obj != null || feature is not (null or Grass or HoeDirt { crop: null }))
                        cell.Failed = true;
                    break;
            }
            return !cell.Failed;
        }

        private bool PlanJobStillThere(GameLocation location, Job job)
        {
            if (job.Kind == JobKind.Grass)
                return location.terrainFeatures.TryGetValue(job.Tile, out var grass) && grass == job.Thing;
            var p = this.plan;
            if (p == null || job.Thing is not PlanCell cell)
                return false;
            if (job.Kind == JobKind.Hut)
                return p.HutJob == cell && !cell.Done && !cell.Failed;
            return this.CellOpen(location, p, cell);
        }

        /// <summary>One plan job step. Returns true when it is finished (done or skipped).</summary>
        private bool DoPlanWork(GameLocation location, Junimo j, Job job)
        {
            var tile = job.Tile;
            var player = Game1.player;
            if (job.Kind == JobKind.Grass)
            {
                var grass = (Grass)job.Thing;
                this.scythe ??= new MeleeWeapon("66");
                this.scythe.lastUser = player;
                if (!grass.performToolAction(this.scythe, 0, tile))
                    return false;
                location.terrainFeatures.Remove(tile);
                return true;
            }

            var p = this.plan;
            if (p == null || job.Thing is not PlanCell cell)
                return true;
            switch (job.Kind)
            {
                case JobKind.Till:
                    if (location.terrainFeatures.TryGetValue(tile, out var regrown) && regrown is Grass)
                        location.terrainFeatures.Remove(tile);
                    if (location.makeHoeDirt(tile))
                    {
                        cell.Done = true;
                        p.Tilled++;
                        location.temporarySprites.Add(new TemporaryAnimatedSprite(12, tile * Game1.tileSize, Color.White, 8, Game1.random.NextBool(), 50f));
                        this.Sound(location, "hoeHit", tile);
                    }
                    else
                        cell.Failed = true;
                    return true;

                case JobKind.Sprinkle:
                {
                    if (cell.Item == null || location.objects.ContainsKey(tile))
                    {
                        cell.Failed = true;
                        return true;
                    }
                    if (!p.Free && !TakeItems(cell.Item, 1, this.PlanChest()))
                    {
                        this.RunOut(p, cell.Kind, cell.Item);
                        return true;
                    }
                    if (location.terrainFeatures.TryGetValue(tile, out var under) && under is Grass or HoeDirt { crop: null })
                        location.terrainFeatures.Remove(tile);
                    var sprinkler = ItemRegistry.Create<SObject>(cell.Item);
                    sprinkler.TileLocation = tile;
                    sprinkler.owner.Value = player.UniqueMultiplayerID;
                    if (!location.objects.TryAdd(tile, sprinkler))
                    {
                        if (!p.Free)
                            this.Give(location, ItemRegistry.Create(cell.Item), golden: false); // hand it back
                        cell.Failed = true;
                        return true;
                    }
                    cell.Done = true;
                    p.Placed++;
                    if (cell.Nozzle && sprinkler.IsSprinkler() && !p.OutOf.Contains(NozzleId))
                    {
                        if (p.Free || TakeItems(NozzleId, 1, this.PlanChest()))
                        {
                            sprinkler.heldObject.Value = ItemRegistry.Create<SObject>(NozzleId);
                            sprinkler.MinutesUntilReady = -1;
                        }
                        else
                        {
                            p.OutOf.Add(NozzleId);
                            string note = Tr.F($"Ran out of {ItemName(NozzleId)}: the rest of the sprinklers have none (smaller reach).");
                            p.Notes.Add(note);
                            Game1.showGlobalMessage(Tr.T("Starter farm: ") + note);
                        }
                    }
                    j.Held = sprinkler.getOne();
                    j.HeldTicks = 40;
                    this.Sound(location, "woodyStep", tile);
                    this.Poof(location, TileCenter(tile), Color.White, 0.5f);
                    return true;
                }

                case JobKind.Pave:
                {
                    if (p.FloorId == null || p.PathItemId == null || location.objects.ContainsKey(tile))
                    {
                        cell.Failed = true;
                        return true;
                    }
                    if (!p.Free && !TakeItems(p.PathItemId, 1, this.PlanChest()))
                    {
                        this.RunOut(p, CellKind.Path, p.PathItemId);
                        return true;
                    }
                    if (location.terrainFeatures.TryGetValue(tile, out var under) && under is Grass or HoeDirt { crop: null })
                        location.terrainFeatures.Remove(tile);
                    if (location.terrainFeatures.ContainsKey(tile))
                    {
                        if (!p.Free && ItemRegistry.Create(p.PathItemId, allowNull: true) is { } refund)
                            this.Give(location, refund, golden: false);
                        cell.Failed = true;
                        return true;
                    }
                    location.terrainFeatures.Add(tile, new Flooring(p.FloorId));
                    cell.Done = true;
                    p.Paved++;
                    string sound = Game1.floorPathData.TryGetValue(p.FloorId, out var data) && data.PlacementSound != null ? data.PlacementSound : "stoneStep";
                    this.Sound(location, sound, tile);
                    return true;
                }

                case JobKind.Hut:
                    if (j.Hits < 5)
                    {
                        // a few hammer taps first
                        this.Sound(location, "hammer", tile);
                        this.Poof(location, p.HutPixel - new Vector2(Game1.random.Next(-40, 41), 40), this.Tint(j), 0.5f);
                        return false;
                    }
                    this.BuildHut(location, p, cell);
                    return true;
            }
            return true;
        }

        /// <summary>Place the Junimo Hut through the game's own building code (instant). "Use my items" pays its normal
        /// cost from Data/Buildings; anything that stops it is reported and the hut is skipped.</summary>
        private void BuildHut(GameLocation location, FarmPlan p, PlanCell cell)
        {
            var player = Game1.player;
            if (!Game1.buildingData.TryGetValue(HutType, out var data))
            {
                this.HutSkipped(p, cell, "no building data.");
                return;
            }
            var chest = this.PlanChest();
            if (!p.Free)
            {
                var missing = new System.Collections.Generic.List<string>();
                if (player.Money < data.BuildCost)
                    missing.Add($"{data.BuildCost}g");
                foreach (var material in data.BuildMaterials ?? new())
                {
                    if (Owned(material.ItemId, chest) < material.Amount)
                        missing.Add($"{material.Amount} {ItemName(ItemRegistry.QualifyItemId(material.ItemId))}");
                }
                if (missing.Count > 0)
                {
                    this.HutSkipped(p, cell, Tr.F($"it needs {string.Join(", ", missing)}."));
                    return;
                }
            }
            if (!location.buildStructure(HutType, cell.Tile, player, out var built, magicalConstruction: true) || built == null)
            {
                this.HutSkipped(p, cell, Tr.T("the spot isn't free."));
                return;
            }
            if (!p.Free)
            {
                player.Money -= data.BuildCost;
                foreach (var material in data.BuildMaterials ?? new())
                    TakeItems(material.ItemId, material.Amount, chest);
            }
            cell.Done = true;
            for (int i = 0; i < 6; i++)
                this.Poof(location, p.HutPixel + new Vector2(Game1.random.Next(-80, 81), -Game1.random.Next(0, 120)), Color.White, 0.8f);
            location.playSound("wand");
        }

        private void HutSkipped(FarmPlan p, PlanCell cell, string why)
        {
            cell.Failed = true;
            string note = Tr.T("Junimo Hut skipped: ") + Tr.T(why);
            p.Notes.Add(note);
            Game1.showRedMessage(note);
        }
    }
}
