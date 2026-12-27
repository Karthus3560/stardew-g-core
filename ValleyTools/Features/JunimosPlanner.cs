using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Starter farm planner (experimental): works out a layout of crop beds around sprinklers with paths between
    /// the blocks, previews it in the world, and hands it to the crew as jobs (see JunimosPlannerJobs.cs).</summary>
    internal sealed partial class JunimosModule
    {
        private const string PlanSizeKey = "junimos.plan.size";
        private const string PlanPreviewKey = "junimos.plan.preview";
        private const string PlanFreeKey = "junimos.plan.materials";
        private const string PlanPathsKey = "junimos.plan.paths";
        private const string PlanHutKey = "junimos.plan.hut";

        private static readonly string[] PlanSizeNames = { "17 x 17 (hut range)", "15 x 15", "9 x 9", "Marked area" };
        private static readonly int[] PlanSizes = { 17, 15, 9, 0 };
        private static readonly string[] PlanMaterialNames = { "Use my items", "Free" };
        private static readonly string[] PlanPathNames = { "Best I have", "None" };
        private const int MaxPlanSide = 64;
        private const string HutType = "Junimo Hut";
        private const string IridiumSprinkler = "(O)645";
        private const string QualitySprinkler = "(O)621";
        private const string BasicSprinkler = "(O)599";

        /// <summary>Best first.</summary>
        private static readonly string[] SprinklerIds = { IridiumSprinkler, QualitySprinkler, BasicSprinkler };

        /// <summary>Path items tried first in "Free" mode (unqualified ids): sturdy-looking paths, then floors.</summary>
        private static readonly string[] PathPreference = { "411", "407", "405", "415", "409", "329", "328", "293", "841", "840", "331", "333", "401" };

        private enum CellKind : byte { None, Bed, Sprinkler, Path, Free, Hut, Scarecrow }
        private enum PlanPhase { Clear, Till, Sprinklers, Paths, Hut, Done }

        private sealed class PlanCell
        {
            public Vector2 Tile;
            public CellKind Kind;
            /// <summary>Qualified id of the sprinkler or scarecrow placed here.</summary>
            public string? Item;
            /// <summary>Attach a pressure nozzle to the sprinkler.</summary>
            public bool Nozzle;
            public bool Blocked;
            public bool Done;
            public bool Failed;
        }

        private sealed class FarmPlan
        {
            public string Location = "";
            public ulong GameId;
            public Rectangle Area;
            public readonly List<PlanCell> Cells = new();
            /// <summary>Qualified sprinkler id, or null for plain beds.</summary>
            public string? SprinklerId;
            /// <summary>Path item id as listed in Data/FloorsAndPaths, and its flooring id.</summary>
            public string? PathItemId;
            public string? FloorId;
            public bool Free;
            /// <summary>Stand-in object for the hut job; its Tile is the hut's top-left tile.</summary>
            public PlanCell? HutJob;
            public Vector2 HutPixel;
            public string Layout = "";
            public string? Problem;
            public string? HutNote;
            public PlanPhase Phase;
            public int Beds, Sprinklers, Paths, Scarecrows, BlockedCount;
            /// <summary>Items the plan places, by qualified id (sprinklers, scarecrows, nozzles).</summary>
            public readonly Dictionary<string, int> Needs = new();
            /// <summary>Items that ran out ("Use my items").</summary>
            public readonly HashSet<string> OutOf = new();
            public int Tilled, Placed, Paved;
            public bool OutOfPaths;
            public readonly List<string> Notes = new();
        }

        private FarmPlan? plan;
        private FarmPlan? preview;
        private bool previewDirty;
        private int previewTick = -1000;
        private string? previewLocation;
        private Chest? planChest;
        private int planChestTick = -1000;
        private string? planResultText;
        private int planResultTick;

        /// <summary>The last start/stop/finish message, shown for about a minute.</summary>
        private string? planResult
        {
            get => this.planResultText != null && Game1.ticks - this.planResultTick < 3600 && Game1.ticks >= this.planResultTick ? this.planResultText : null;
            set
            {
                this.planResultText = value;
                this.planResultTick = Game1.ticks;
            }
        }
        private static Dictionary<string, List<string>>? recipesByOutput;

        /// <summary>The spot picked on the map (centre tile), per location and save.</summary>
        private string? pickLocation;
        private ulong pickGame;
        private Point pickTile;

        private bool HasPick(GameLocation location)
            => this.pickLocation == location.NameOrUniqueName && this.pickGame == Game1.uniqueIDForThisGame;

        /// <summary>Where the plan is centred: the picked spot, or where you stand.</summary>
        private Point PlanCenter(GameLocation location) => this.HasPick(location) ? this.pickTile : Game1.player.TilePoint;

        /************ where ************/

        private static bool Farmable(GameLocation location)
            => location.IsFarm || location.IsGreenhouse || (location.GetData()?.CanPlantHere ?? false);

        private string? PlanArea(GameLocation location, Point center, out Rectangle area)
        {
            area = Rectangle.Empty;
            int choice = Math.Clamp(Val(PlanSizeKey), 0, PlanSizes.Length - 1);
            if (PlanSizes[choice] == 0)
            {
                if (!this.HasMark || this.markLocation != location.NameOrUniqueName)
                    return "Mark an area in this place first (Work area section), or pick a size.";
                area = this.MarkRect()!.Value;
                if (area.Width > MaxPlanSide || area.Height > MaxPlanSide)
                    return Tr.F($"The marked area is too big (at most {MaxPlanSide} x {MaxPlanSide}).");
            }
            else
            {
                int n = PlanSizes[choice];
                area = new Rectangle(center.X - n / 2, center.Y - n / 2, n, n);
            }
            return null;
        }

        /************ materials ************/

        private Chest? PlanChest()
        {
            if (Game1.ticks - this.planChestTick > 300 || Game1.ticks < this.planChestTick)
            {
                this.planChestTick = Game1.ticks;
                this.planChest = FarmActions.HarvestChest();
            }
            return this.planChest;
        }

        /// <summary>How many are in your bag plus the harvest chest.</summary>
        private static int Owned(string itemId, Chest? chest)
        {
            string? id = ItemRegistry.QualifyItemId(itemId);
            if (id == null)
                return 0;
            return Game1.player.Items.CountId(id) + (chest?.Items.CountId(id) ?? 0);
        }

        /// <summary>Take items from your bag, then the harvest chest. Returns false (taking nothing) if there aren't enough.</summary>
        private static bool TakeItems(string itemId, int count, Chest? chest)
        {
            string? id = ItemRegistry.QualifyItemId(itemId);
            if (id == null || Owned(id, chest) < count)
                return false;
            int left = count - Game1.player.Items.ReduceId(id, count);
            if (left > 0 && chest != null)
            {
                chest.Items.ReduceId(id, left);
                chest.Items.RemoveEmptySlots();
            }
            return true;
        }

        /// <summary>Whether you know a crafting recipe that makes this item (read from Data/CraftingRecipes).</summary>
        private static bool RecipeKnown(string qualifiedId)
        {
            if (recipesByOutput == null)
            {
                recipesByOutput = new Dictionary<string, List<string>>();
                foreach (var pair in DataLoader.CraftingRecipes(Game1.content))
                {
                    string[] fields = pair.Value.Split('/');
                    if (fields.Length < 3)
                        continue;
                    string output = fields[2].Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
                    if (output.Length == 0)
                        continue;
                    bool big = fields.Length > 3 && fields[3] == "true";
                    string id = output.StartsWith("(") ? output : (big ? "(BC)" : "(O)") + output;
                    if (!recipesByOutput.TryGetValue(id, out var names))
                        recipesByOutput[id] = names = new List<string>();
                    names.Add(pair.Key);
                }
            }
            var known = Game1.player.craftingRecipes;
            return recipesByOutput.TryGetValue(qualifiedId, out var list) && list.Any(known.ContainsKey);
        }

        private static bool HasSprinkler(string id, Chest? chest) => Owned(id, chest) > 0 || RecipeKnown(id);

        /// <summary>The path item to lay: "Use my items" takes what you have most of; "Free" takes the first path you own or can craft.</summary>
        private static string? PickPathItem(bool free, Chest? chest)
        {
            var lookup = Flooring.GetFloorPathItemLookup();
            if (!free)
            {
                string? best = null;
                int bestCount = 0;
                foreach (string id in PathPreference.Concat(lookup.Keys))
                {
                    if (!lookup.ContainsKey(id))
                        continue;
                    int n = Owned(id, chest);
                    if (n > bestCount)
                    {
                        best = id;
                        bestCount = n;
                    }
                }
                return best;
            }
            foreach (string id in PathPreference.Concat(lookup.Keys))
            {
                if (lookup.ContainsKey(id) && ItemRegistry.QualifyItemId(id) is { } q && (Owned(q, chest) > 0 || RecipeKnown(q)))
                    return id;
            }
            return null;
        }

        private static string ItemName(string? id) => id == null ? "?" : ItemRegistry.GetDataOrErrorItem(id).DisplayName;

        /************ layout ************/

        /// <summary>Work out the layout for the current settings (nothing changes in the world).</summary>
        private FarmPlan BuildPlan(GameLocation location, Point? at = null)
        {
            var center = at ?? this.PlanCenter(location);
            var template = this.ChosenLayout();
            var p = new FarmPlan
            {
                Location = location.NameOrUniqueName,
                GameId = Game1.uniqueIDForThisGame,
                Free = Val(PlanFreeKey) == 1,
            };
            if (!Farmable(location))
            {
                p.Problem = "Only on the farm (or other places where crops grow).";
                return p;
            }
            var area = Rectangle.Empty;
            if (template == null && this.PlanArea(location, center, out area) is { } problem)
            {
                p.Problem = problem;
                return p;
            }
            p.Area = area;

            RefreshToolLevels();
            var chest = this.PlanChest();
            p.SprinklerId = template == null ? SprinklerIds.FirstOrDefault(id => HasSprinkler(id, chest)) : null;
            if (Val(PlanPathsKey) == 0)
            {
                p.PathItemId = PickPathItem(p.Free, chest);
                if (p.PathItemId != null && Flooring.GetFloorPathItemLookup().TryGetValue(p.PathItemId, out string? floor))
                    p.FloorId = floor;
                else
                    p.PathItemId = null;
            }
            bool paths = p.FloorId != null;
            var Usable = this.PlanUsable(location);
            if (template != null)
            {
                this.BuildTemplatePlan(location, p, template, center, Usable);
                return p;
            }

            int block = p.SprinklerId == IridiumSprinkler ? 5 : 3;
            int period = block + 1;
            int nx = (area.Width + 1) / period, ny = (area.Height + 1) / period;
            if (nx == 0 || ny == 0)
            {
                p.Problem = Tr.F($"The area is too small: this layout needs at least {block} x {block} tiles.");
                return p;
            }
            int usedW = nx * period - 1, usedH = ny * period - 1;
            int offX = area.X + (area.Width - usedW) / 2, offY = area.Y + (area.Height - usedH) / 2;
            p.Layout = p.SprinklerId switch
            {
                IridiumSprinkler => "iridium sprinkler blocks (5 x 5)",
                QualitySprinkler => "quality sprinkler blocks (3 x 3)",
                BasicSprinkler => "sprinkler plus shapes",
                _ => "plain 3 x 3 beds (no sprinkler known)",
            };

            return this.BuildAutoPlan(location, p, area, block, period, nx, ny, usedW, usedH, offX, offY, paths, Usable);
        }

        /// <summary>Whether a tile can be used, with the crew's current tool limits.</summary>
        private Func<Vector2, CellKind, bool> PlanUsable(GameLocation location)
        {
            // tool limits, the same as the crew's own clearing
            bool match = MatchTools;
            bool hasAxe = !match || AxeLevel >= 0, hasPick = !match || PickLevel >= 0;
            bool trees = WantTrees && hasAxe;
            bool saplings = trees && On(SaplingsKey);
            var stuck = new HashSet<Point>();
            foreach (var clump in location.resourceClumps)
            {
                bool clearable = clump is not GiantCrop && (IsWoodClump(clump) ? hasAxe : IsRockClump(clump) && hasPick)
                                 && !(match && (IsWoodClump(clump) ? AxeLevel : PickLevel) < ClumpNeed(clump));
                if (clearable)
                    continue;
                for (int y = 0; y < clump.height.Value; y++)
                    for (int x = 0; x < clump.width.Value; x++)
                        stuck.Add(new Point((int)clump.Tile.X + x, (int)clump.Tile.Y + y));
            }
            return (tile, kind) => CellUsable(location, tile, kind, stuck, hasAxe, hasPick, trees, saplings);
        }

        private FarmPlan BuildAutoPlan(GameLocation location, FarmPlan p, Rectangle area, int block, int period, int nx, int ny, int usedW, int usedH, int offX, int offY, bool paths,
            Func<Vector2, CellKind, bool> Usable)
        {
            // the hut sits in the middle; the blocks it touches make room for it
            Rectangle hut = Rectangle.Empty;
            Point door = new(-1, -1);
            var skipBlocks = new HashSet<Point>();
            if (On(PlanHutKey))
            {
                if (!location.IsBuildableLocation())
                    p.HutNote = "no hut: buildings can't go here";
                else if (!Game1.buildingData.TryGetValue(HutType, out var data))
                    p.HutNote = "no hut: building data missing";
                else
                {
                    int cx = area.X + area.Width / 2, cy = area.Y + area.Height / 2;
                    int w = Math.Max(1, data.Size.X), h = Math.Max(1, data.Size.Y);
                    var rect = new Rectangle(cx - w / 2, cy - h + 1, w, h);
                    var front = new Point(cx, rect.Bottom);
                    bool free = area.Contains(rect) && area.Contains(front);
                    for (int y = rect.Top; free && y < rect.Bottom; y++)
                        for (int x = rect.Left; free && x < rect.Right; x++)
                            free = Usable(new Vector2(x, y), CellKind.Hut);
                    free = free && Usable(new Vector2(front.X, front.Y), CellKind.Free);
                    if (!free)
                        p.HutNote = "no hut: the middle isn't free";
                    else
                    {
                        hut = rect;
                        door = front;
                        p.HutJob = new PlanCell { Tile = new Vector2(rect.X, rect.Y), Kind = CellKind.Hut };
                        p.HutPixel = new Vector2(front.X * Game1.tileSize + 32, front.Y * Game1.tileSize + 24);
                        for (int y = rect.Top; y <= front.Y; y++)
                        {
                            for (int x = rect.Left; x < rect.Right; x++)
                            {
                                int lx = x - offX, ly = y - offY;
                                if (lx >= 0 && ly >= 0 && lx < usedW && ly < usedH && lx % period != block && ly % period != block)
                                    skipBlocks.Add(new Point(lx / period, ly / period));
                            }
                        }
                    }
                }
            }

            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    var kind = CellKind.None;
                    int lx = x - offX, ly = y - offY;
                    if (lx >= 0 && ly >= 0 && lx < usedW && ly < usedH)
                    {
                        int bx = lx % period, by = ly % period;
                        if (bx == block || by == block)
                            kind = paths ? CellKind.Path : CellKind.None;
                        else if (!skipBlocks.Contains(new Point(lx / period, ly / period)))
                            kind = BlockCell(p.SprinklerId, bx, by, block);
                    }
                    if (hut.Contains(x, y))
                        kind = CellKind.Hut;
                    else if (x == door.X && y == door.Y)
                        kind = paths ? CellKind.Path : CellKind.Free;
                    if (kind == CellKind.None)
                        continue;

                    var cell = new PlanCell { Tile = new Vector2(x, y), Kind = kind, Item = kind == CellKind.Sprinkler ? p.SprinklerId : null };
                    this.AddCell(p, cell, Usable);
                }
            }
            return p;
        }

        private static CellKind BlockCell(string? sprinkler, int bx, int by, int block)
        {
            int c = block / 2;
            bool centre = bx == c && by == c;
            return sprinkler switch
            {
                null => centre ? CellKind.Free : CellKind.Bed,
                BasicSprinkler => centre ? CellKind.Sprinkler : bx == c || by == c ? CellKind.Bed : CellKind.None,
                _ => centre ? CellKind.Sprinkler : CellKind.Bed,
            };
        }

        /// <summary>Whether a planned cell can be used once the crew has cleared the area: no water, buildings, bushes,
        /// furniture, things you placed, or trees and stumps the crew won't remove.</summary>
        private static bool CellUsable(GameLocation location, Vector2 tile, CellKind kind, HashSet<Point> stuck, bool hasAxe, bool hasPick, bool trees, bool saplings)
        {
            int x = (int)tile.X, y = (int)tile.Y;
            if (!location.isTileOnMap(x, y) || location.isWaterTile(x, y) || stuck.Contains(new Point(x, y)))
                return false;
            if (location.getBuildingAt(tile) != null || location.GetFurnitureAt(tile) != null || location.getLargeTerrainFeatureAt(x, y) != null)
                return false;
            if (location.objects.TryGetValue(tile, out var obj) && !ClearableObject(obj, hasAxe, hasPick)
                && !(kind == CellKind.Sprinkler && obj.IsSprinkler()) && !(kind == CellKind.Scarecrow && obj.IsScarecrow()))
                return false;
            if (location.terrainFeatures.TryGetValue(tile, out var feature))
            {
                switch (feature)
                {
                    case Grass:
                        break;
                    case Tree tree when trees && CanChop(tree, saplings):
                        break;
                    case Flooring when kind == CellKind.Path:
                        break;
                    case HoeDirt dirt when kind == CellKind.Bed || dirt.crop == null:
                        break;
                    default:
                        return false;
                }
            }
            return kind switch
            {
                CellKind.Bed => location.doesTileHaveProperty(x, y, "Diggable", "Back") != null,
                CellKind.Sprinkler => location.isTilePassable(tile) && location.doesTileHavePropertyNoNull(x, y, "NoSprinklers", "Back") != "T",
                _ => location.isTilePassable(tile),
            };
        }

        private static bool ClearableObject(SObject obj, bool hasAxe, bool hasPick)
            => obj.IsWeeds() || (hasAxe && obj.IsTwig()) || (hasPick && obj.IsBreakableStone()) || IsFetchableForage(obj);

        /// <summary>The layout the current settings would make here, rebuilt about once a second.</summary>
        private FarmPlan? PreviewPlan()
        {
            var location = Game1.player?.currentLocation;
            if (location == null)
                return null;
            if (this.preview == null || Game1.ticks - this.previewTick >= 60 || this.previewDirty || Game1.ticks < this.previewTick || this.previewLocation != location.NameOrUniqueName)
            {
                this.previewTick = Game1.ticks;
                this.previewDirty = false;
                this.previewLocation = location.NameOrUniqueName;
                this.preview = this.BuildPlan(location);
            }
            return this.preview;
        }

        /************ start / stop ************/

        private void StartPlan()
        {
            if (!Context.IsWorldReady || !Context.IsMainPlayer || Game1.player.currentLocation == null)
                return;
            if (this.plan != null)
                this.StopPlan(quiet: true);
            var p = this.BuildPlan(Game1.player.currentLocation);
            if (p.Problem != null)
            {
                this.planResult = Tr.T("Can't start: ") + Tr.T(p.Problem);
                Game1.showRedMessage(Tr.T(p.Problem));
                return;
            }
            p.Phase = PlanPhase.Clear;
            this.plan = p;
            this.planResult = null;
            if (!On(OnKey))
                Set(OnKey, true);
            this.DropCrewJobs();
            Game1.showGlobalMessage(Tr.F($"Starter farm: the crew clears {p.Area.Width} x {p.Area.Height} tiles, then lays out {p.Layout}."));
            if (p.HutNote != null && p.HutJob == null && !p.HutNote.Contains("off"))
                Game1.showRedMessage(Tr.T("Starter farm: ") + Tr.T(p.HutNote));
        }

        private void StopPlan(bool quiet = false)
        {
            if (this.plan == null)
                return;
            var p = this.plan;
            this.plan = null;
            this.DropCrewJobs();
            if (!quiet)
            {
                this.planResult = Tr.F($"Stopped. Done so far: {p.Tilled} beds, {p.Placed} sprinklers and scarecrows, {p.Paved} path tiles.");
                Game1.showGlobalMessage(Tr.T("Starter farm stopped. What's done stays."));
            }
        }

        private void DropCrewJobs()
        {
            foreach (var j in this.crew)
            {
                j.Job = null;
                j.Rest = 15 + j.Slot * 5;
            }
            this.candidates.Clear();
            this.candidatesTick = -1000;
        }

        private void FinishPlan(FarmPlan p)
        {
            this.plan = null;
            string text = Tr.F($"Starter farm ready: {p.Tilled} beds, {p.Placed} sprinklers and scarecrows, {p.Paved} path tiles");
            if (p.HutJob is { Done: true })
                text += ", a Junimo Hut";
            text += ".";
            if (p.Notes.Count > 0)
                text += " " + string.Join(" ", p.Notes);
            this.planResult = text;
            Game1.showGlobalMessage(text);
            var location = Game1.player.currentLocation;
            if (location != null && this.crew.Count > 0)
                this.Cheer(location, this.crew[0], sparkle: true);
        }

        /************ status ************/

        private static string PhaseName(PlanPhase phase) => phase switch
        {
            PlanPhase.Clear => "clearing",
            PlanPhase.Till => "tilling beds",
            PlanPhase.Sprinklers => Tr.T("placing sprinklers and scarecrows"),
            PlanPhase.Paths => "laying paths",
            PlanPhase.Hut => "building the Junimo Hut",
            _ => "done",
        };

        private string PlanStatus()
        {
            if (!Context.IsWorldReady)
                return "Status: -";
            if (this.plan is { } p)
            {
                if (!On(OnKey))
                    return "Status: paused, the crew is switched off.";
                if (Game1.player.currentLocation?.NameOrUniqueName != p.Location)
                    return "Status: paused until you go back to the planned place.";
                string progress = p.Phase switch
                {
                    PlanPhase.Till => $" ({p.Tilled}/{p.Beds})",
                    PlanPhase.Sprinklers => $" ({p.Placed}/{p.Sprinklers + p.Scarecrows})",
                    PlanPhase.Paths => $" ({p.Paved}/{p.Paths})",
                    _ => "",
                };
                return Tr.F($"Status: {PhaseName(p.Phase)}{progress}...");
            }
            if (this.planResult != null)
                return Tr.T("Status: ") + Tr.T(this.planResult);
            if (!Context.IsMainPlayer)
                return "Status: only the host can plan the farm.";
            var pv = this.PreviewPlan();
            if (pv == null)
                return "Status: -";
            if (pv.Problem != null)
                return Tr.T("Status: ") + Tr.T(pv.Problem);
            string paths = pv.PathItemId != null ? Tr.F($"{ItemName(pv.PathItemId)} paths") : Tr.T("no paths");
            string text = Tr.F($"Ready: {pv.Layout}, {pv.Beds} beds, {pv.Sprinklers} sprinklers, {paths}");
            if (pv.Scarecrows > 0)
                text += Tr.F($", {pv.Scarecrows} scarecrows");
            if (pv.HutJob != null)
                text += Tr.T(", Junimo Hut");
            else if (pv.HutNote != null)
                text += $" ({Tr.T(pv.HutNote)})";
            if (pv.BlockedCount > 0)
                text += Tr.F($", {pv.BlockedCount} tiles skipped");
            text += this.HasPick(Game1.player.currentLocation!) ? Tr.T(", at the spot picked on the map") : Tr.T(", around you");
            text += ".";
            if (!pv.Free)
            {
                var chest = this.PlanChest();
                var missing = pv.Needs.Where(n => Owned(n.Key, chest) < n.Value)
                    .Select(n => Tr.F($"{n.Value} {ItemName(n.Key)} (you have {Owned(n.Key, chest)})")).ToList();
                if (missing.Count > 0)
                    text += Tr.F($" Needs {string.Join(", ", missing)}; it stops placing them when you run out.");
            }
            return text;
        }

        /************ drawing ************/

        private static readonly Color BedColor = new(160, 105, 50);
        private static readonly Color SprinklerColor = new(70, 150, 255);
        private static readonly Color PathColor = new(215, 215, 200);
        private static readonly Color FreeColor = new(150, 230, 120);
        private static readonly Color HutColor = new(200, 140, 255);
        private static readonly Color ScarecrowColor = new(255, 200, 60);
        private static readonly Color BlockedColor = new(230, 60, 60);

        private void DrawPlan(SpriteBatch b)
        {
            if (!On(PlanPreviewKey) || !Context.IsWorldReady || !Context.IsMainPlayer)
                return;
            bool running = this.plan != null;
            var p = this.plan ?? this.PreviewPlan();
            if (p == null || p.Problem != null || p.Location != Game1.currentLocation?.NameOrUniqueName)
                return;

            var view = Game1.viewport;
            int left = view.X / Game1.tileSize - 1, top = view.Y / Game1.tileSize - 1;
            int right = (view.X + view.Width) / Game1.tileSize + 1, bottom = (view.Y + view.Height) / Game1.tileSize + 1;
            float pulse = 0.75f + 0.25f * (float)Math.Sin(Game1.currentGameTime.TotalGameTime.TotalMilliseconds / 400.0);

            // the area outline
            var corner = Game1.GlobalToLocal(view, new Vector2(p.Area.X * Game1.tileSize, p.Area.Y * Game1.tileSize));
            var box = new Rectangle((int)corner.X, (int)corner.Y, p.Area.Width * Game1.tileSize, p.Area.Height * Game1.tileSize);
            var edge = new Color(255, 222, 130) * (0.8f * pulse);
            const int t = 4;
            b.Draw(Game1.staminaRect, new Rectangle(box.X, box.Y, box.Width, t), edge);
            b.Draw(Game1.staminaRect, new Rectangle(box.X, box.Bottom - t, box.Width, t), edge);
            b.Draw(Game1.staminaRect, new Rectangle(box.X, box.Y, t, box.Height), edge);
            b.Draw(Game1.staminaRect, new Rectangle(box.Right - t, box.Y, t, box.Height), edge);

            foreach (var cell in p.Cells)
            {
                int x = (int)cell.Tile.X, y = (int)cell.Tile.Y;
                if (x < left || x > right || y < top || y > bottom || (running && (cell.Done || cell.Failed)))
                    continue;
                var pos = Game1.GlobalToLocal(view, cell.Tile * Game1.tileSize);
                var r = new Rectangle((int)pos.X + 6, (int)pos.Y + 6, Game1.tileSize - 12, Game1.tileSize - 12);
                if (cell.Blocked)
                {
                    b.Draw(Game1.staminaRect, new Rectangle(r.X + 16, r.Y + 16, r.Width - 32, r.Height - 32), BlockedColor * 0.45f);
                    continue;
                }
                var color = cell.Kind switch
                {
                    CellKind.Bed => BedColor,
                    CellKind.Sprinkler => SprinklerColor,
                    CellKind.Path => PathColor,
                    CellKind.Hut => HutColor,
                    CellKind.Scarecrow => ScarecrowColor,
                    _ => FreeColor,
                };
                float alpha = cell.Kind == CellKind.Free ? 0.25f : 0.4f;
                b.Draw(Game1.staminaRect, r, color * (alpha * pulse));
                if (cell.Kind == CellKind.Sprinkler)
                    b.Draw(Game1.staminaRect, new Rectangle(r.Center.X - 6, r.Center.Y - 6, 12, 12), Color.White * (0.7f * pulse));
            }
        }

        /************ menu ************/

        private IEnumerable<MenuOption> BuildPlanner()
        {
            yield return new HeaderOption("Starter farm (experimental)");
            yield return new NoteOption("junimos.plan.note",
                "EXPERIMENTAL. Pick a layout and a spot; the crew clears it, tills beds, places sprinklers and scarecrows, lays paths and can build a Junimo Hut.");
            string[] layoutNames = this.LayoutNames();
            yield return new ChoiceOption(PlanLayoutKey, "Layout", layoutNames, () => Math.Clamp(Val(PlanLayoutKey), 0, layoutNames.Length - 1), v =>
            {
                Set(PlanLayoutKey, v);
                this.previewDirty = true;
            })
            {
                Icon = IconOr("starterfarm", "hoe"),
                HostOnly = true,
                Description = "Experimental. Auto picks the best sprinkler you have and fills the area below. The others are fixed designs "
                              + "(hut in the middle, sprinkler blocks, paths, scarecrows). You can add your own as text files in the mod's layouts folder (see the README).",
                Keywords = "junimo starter farm layout design template iridium quality basic nozzle scarecrow",
            };
            yield return new PictureOption("junimos.plan.picture", 216, this.DrawLayoutPicture);
            yield return new ActionsOption("junimos.plan.map", "Place on map",
                new Act(() => "Open map", this.OpenPlanMap, () => Context.IsWorldReady && Context.IsMainPlayer),
                new Act(() => "Around me", () =>
                {
                    this.pickLocation = null;
                    this.previewDirty = true;
                }, () => Game1.player?.currentLocation is { } l && this.HasPick(l)))
            {
                Icon = IconOr("markarea", "pin"),
                HostOnly = true,
                Description = "Experimental. Opens a map of this place: hover to see the layout anywhere, click to pick the spot, then start it from there. "
                              + "Without a picked spot the plan is centred on you. 'Around me' forgets the picked spot.",
                Keywords = "junimo starter farm map pick spot place location popup",
            };
            yield return new ChoiceOption(PlanSizeKey, "Farm area", PlanSizeNames, () => Math.Clamp(Val(PlanSizeKey), 0, PlanSizeNames.Length - 1), v => Set(PlanSizeKey, v))
            {
                Icon = IconOr("markarea", "pin"),
                HostOnly = true,
                Available = () => this.ChosenLayout() == null,
                Description = "Experimental, Auto layout only. A square around you or the picked spot (17 x 17 is exactly a Junimo Hut's reach), or the area marked above.",
                Keywords = "junimo starter farm plan layout area size",
            };
            yield return new ChoiceOption(PlanFreeKey, "Materials", PlanMaterialNames, () => Math.Clamp(Val(PlanFreeKey), 0, 1), v => Set(PlanFreeKey, v))
            {
                Icon = "chest",
                HostOnly = true,
                Description = "Experimental. 'Use my items' takes sprinklers, path items and the hut's cost from your bag, then the harvest chest, "
                              + "and stops placing them when you run out. 'Free' makes them out of thin air (cheat).",
                Keywords = "junimo starter farm materials free cheat items sprinkler",
            };
            yield return new ChoiceOption(PlanPathsKey, "Paths between blocks", PlanPathNames, () => Math.Clamp(Val(PlanPathsKey), 0, 1), v => Set(PlanPathsKey, v))
            {
                Icon = IconOr("pathtiles", "movement"),
                HostOnly = true,
                Description = "Experimental. One-tile walkways between the blocks, using the path or floor you have most of "
                              + "(or, when free, one you own or can craft), or no paths.",
                Keywords = "junimo starter farm path floor walkway gravel wood stone",
            };
            yield return Toggle(PlanHutKey, "Junimo Hut in the middle",
                "Experimental. Builds a Junimo Hut in the centre once the beds are done, so its Junimos harvest them. The blocks it touches stay empty. "
                + "'Use my items' pays the normal price (gold and materials); 'Free' builds it for nothing. Skipped with a message if it can't be placed. "
                + "This changes your farm for good.",
                "junimo starter farm hut building harvest", hostOnly: true, icon: IconOr("junimohut", "junimo"));
            yield return Toggle(PlanPreviewKey, "Show plan",
                "Experimental. Draws the planned layout in the world: brown beds, blue sprinklers, grey paths, purple hut, green free tiles, red skipped tiles.",
                "junimo starter farm preview overlay plan show", hostOnly: true, icon: "eye");
            yield return new ActionsOption("junimos.plan.run", "Starter farm",
                new Act(() => "Start plan", this.StartPlan, () => this.plan == null, "bigSelect"),
                new Act(() => "Stop plan", () => this.StopPlan(), () => this.plan != null))
            {
                Icon = IconOr("starterfarm", "hoe"),
                HostOnly = true,
                Description = "Experimental. The crew clears weeds, stones, twigs, stumps and grass, then tills beds, places sprinklers, lays paths "
                              + "and builds the hut, at crew speed. Stop halts it; what's done stays. Turns the crew on if it's off. "
                              + "Can't be undone: tilled soil, placed items and the hut are real.",
                Keywords = "junimo starter farm plan start stop layout sprinkler till",
            };
            yield return new NoteOption("junimos.plan.status", "Status")
            {
                DynamicLabel = this.PlanStatus,
            };
        }
    }
}
