using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.Internal;
using StardewValley.Menus;
using StardewValley.TerrainFeatures;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Reset map features: pick which kinds of trees, bushes, debris, clumps and player-made things to clear,
    /// on this map or every outdoor map, then Reset (clear and let the map place its own again), Clear, or Fill gaps
    /// (the map's own only where the ground is free). Placing reads the map's Paths layer, the same tiles the game reads
    /// for a new save, one kind at a time; nothing is ever placed over something already there.</summary>
    internal sealed partial class SpecialsModule
    {
        private const string RWhere = "qol.reset.where";
        private const string RKeepFarm = "qol.reset.keepfarm";
        private static readonly string[] WhereChoices = { "This map", "Every outdoor map" };

        private enum RKind { Trees, Saplings, Bushes, Grass, Weeds, Stones, Twigs, Forage, Stumps, Logs, Boulders, Paths, Fences, Crops, Soil }

        private sealed record ResetKind(RKind Kind, string Label, string Icon, bool Default, bool MapPlaces, string Description);

        private static readonly ResetKind[] ResetKinds =
        {
            new(RKind.Trees, "Grown trees", "falltree", true, true, "Full-grown oak, maple, pine, mahogany and mushroom trees and their stumps. The game can't tell planted trees from wild ones, so grown trees you planted here go too; trees with a tapper stay. Fruit trees are never touched."),
            new(RKind.Saplings, "Saplings", "treegrowth", true, true, "Young trees, most of them sprouted from seeds that grown trees dropped. The map itself places only a few."),
            new(RKind.Bushes, "Bushes", "bushgrow", true, true, "Small, medium and big bushes. Tea bushes and golden walnut bushes stay."),
            new(RKind.Grass, "Grass", "grasskeep", true, true, "Tall grass tufts, the blue grass included."),
            new(RKind.Weeds, "Weeds", "item:(O)674", true, true, "Weeds and fiber weeds. The map places none outdoors in winter."),
            new(RKind.Stones, "Stones", "item:(O)390", true, true, "Small stones you break with the pickaxe, ore nodes included."),
            new(RKind.Twigs, "Twigs", "item:(O)388", true, true, "Twigs you chop with the axe."),
            new(RKind.Forage, "Forage", "job_forager", true, true, "Wild forage lying on the ground. New forage spawns the way it does on a new morning."),
            new(RKind.Stumps, "Stumps", "axe", false, true, "Large stumps (need a copper axe)."),
            new(RKind.Logs, "Large logs", "item:(O)709", false, true, "Large logs (need a steel axe)."),
            new(RKind.Boulders, "Boulders", "boulder", false, true, "Boulders (need a steel pickaxe). The mine rocks and giant crops stay."),
            new(RKind.Paths, "Paths and floors", "pathtiles", false, false, "Every path and floor tile placed here. Clear only: the map never places these."),
            new(RKind.Fences, "Fences and gates", "fence", false, false, "Every fence post and gate here. Clear only: the map never places these."),
            new(RKind.Crops, "Crops", "item:(O)24", false, false, "Every crop growing in tilled soil here (not in garden pots). Clear only."),
            new(RKind.Soil, "Tilled soil", "soilstay", false, false, "Hoed ground with nothing growing in it. Clear only."),
        };

        private static string KindKey(RKind kind) => "qol.reset.kind." + kind.ToString().ToLowerInvariant();
        private static bool KindOn(ResetKind k) => Val(KindKey(k.Kind), k.Default ? 1 : 0) != 0;
        private static HashSet<RKind> PickedKinds() => ResetKinds.Where(KindOn).Select(k => k.Kind).ToHashSet();
        private static bool KeepFarm => Val(RKeepFarm, 1) != 0;
        private static bool EveryMap => Pick(RWhere, WhereChoices.Length) == 1;

        private enum ResetMode { Reset, Clear, Fill }

        private IEnumerable<MenuOption> ResetRows()
        {
            yield return new ActionsOption("qol.reset.run", "Reset map features",
                Do(Tr.T("Reset..."), () => AskReset(ResetMode.Reset)),
                Do(Tr.T("Clear..."), () => AskReset(ResetMode.Clear)),
                Do("Fill gaps...", () => AskReset(ResetMode.Fill)))
            {
                Description = "Pick below what to touch and where. Reset: take those away and let the map file place its own again (for maps an update or a mod changed mid-save). Clear: only take them away. Fill gaps: the map places its own only where the ground is free, nothing is removed. Nothing is ever placed over buildings, furniture, objects, paths or anything else already there. Asks first.",
                Keywords = "reset map terrain features trees bushes grass debris weeds stones twigs stumps logs boulders clear regenerate reload expansion update",
                Icon = "resetmap",
                HostOnly = true,
                Available = () => Context.IsWorldReady,
            };
            yield return new ChoiceOption(RWhere, "Where", WhereChoices, () => Pick(RWhere, WhereChoices.Length), v => Set(RWhere, v))
            {
                Description = "This map: only the place you're standing in. Every outdoor map: the town, forest, mountain, beach, desert, island and every modded outdoor area at once.",
                Keywords = "reset map all locations outdoor everywhere",
                Icon = "mapwarp",
                HostOnly = true,
                NoStar = true,
            };
            yield return new ToggleOption(RKeepFarm, "Leave the farm alone", () => KeepFarm, v => Set(RKeepFarm, v))
            {
                Description = "On: the farm (and other farm maps, like the island farm) is skipped, so your layout is safe. Switch it off to reset the farm too.",
                Keywords = "reset map farm protect skip",
                Icon = "logo_cottage",
                HostOnly = true,
                NoStar = true,
            };
            yield return new ActionsOption("qol.reset.pick", "Pick",
                Do("Map features", () => PickKinds(k => k.MapPlaces && k.Default)),
                Do("All", () => PickKinds(_ => true)),
                Do("None", () => PickKinds(_ => false)))
            {
                Description = "Map features: the trees, saplings, bushes, grass, debris and forage the map places. All: every kind below. None: clear every box.",
                Icon = "newpreset",
                HostOnly = true,
                NoStar = true,
            };
            yield return new NoteOption("qol.reset.note.map", "The map places these again on Reset and Fill gaps:");
            foreach (var kind in ResetKinds.Where(k => k.MapPlaces))
                yield return KindRow(kind);
            yield return new NoteOption("qol.reset.note.clear", "Clear only (things you made; the map never places them):");
            foreach (var kind in ResetKinds.Where(k => !k.MapPlaces))
                yield return KindRow(kind);
        }

        private static ToggleOption KindRow(ResetKind kind)
        {
            string key = KindKey(kind.Kind);
            return new ToggleOption(key, kind.Label, () => KindOn(kind), v => Set(key, v))
            {
                Description = kind.Description,
                Keywords = "reset map clear " + kind.Label.ToLowerInvariant(),
                Icon = kind.Icon,
                HostOnly = true,
                NoStar = true,
            };
        }

        private static void PickKinds(Func<ResetKind, bool> on)
        {
            foreach (var kind in ResetKinds)
                Set(KindKey(kind.Kind), on(kind));
        }

        /// <summary>The maps a run touches, or an empty list with the reason why.</summary>
        private static List<GameLocation> ResetTargets(out string? why)
        {
            why = null;
            if (EveryMap)
            {
                var all = new List<GameLocation>();
                Utility.ForEachLocation(loc =>
                {
                    if (loc.IsOutdoors && loc.map != null && !(KeepFarm && IsFarmLike(loc)))
                        all.Add(loc);
                    return true;
                }, includeInteriors: false, includeGenerated: false);
                return all;
            }
            var here = Game1.currentLocation;
            if (here == null)
                return new List<GameLocation>();
            if (KeepFarm && IsFarmLike(here))
            {
                why = Tr.T("The farm is left alone. Switch off \"Leave the farm alone\" to reset it.");
                return new List<GameLocation>();
            }
            return new List<GameLocation> { here };
        }

        private static void AskReset(ResetMode mode)
        {
            var picked = PickedKinds();
            if (mode == ResetMode.Fill)
                picked.RemoveWhere(k => !ResetKinds.First(r => r.Kind == k).MapPlaces);
            var targets = ResetTargets(out string? why);
            Game1.exitActiveMenu();
            DelayedAction.functionAfterDelay(() =>
            {
                if (picked.Count == 0)
                {
                    FarmActions.Notify(Tr.T(mode == ResetMode.Fill ? "Tick at least one kind the map places." : "Tick at least one kind to reset."));
                    return;
                }
                if (targets.Count == 0)
                {
                    FarmActions.Notify(why ?? Tr.T("No map to reset here."));
                    return;
                }
                string where = targets.Count == 1 ? targets[0].DisplayName : string.Format(Tr.T("{0} outdoor maps"), targets.Count);
                string kinds = string.Join(", ", ResetKinds.Where(k => picked.Contains(k.Kind)).Select(k => Tr.T(k.Label).ToLowerInvariant()));
                string what = mode switch
                {
                    ResetMode.Reset => Tr.T("Reset: these are taken away, then the map places its own again:"),
                    ResetMode.Clear => Tr.T("Clear: these are taken away:"),
                    _ => Tr.T("Fill gaps: the map places its own where the ground is free, nothing is taken away:"),
                };
                string tail = mode == ResetMode.Fill ? "" : " " + Tr.T("This can't be undone.");
                string text = where + ". " + what + " " + kinds + "." + tail;
                int wrap = Math.Min(900, Game1.uiViewport.Width - 160);
                Game1.activeClickableMenu = new ConfirmationDialog(Game1.parseText(text, Game1.dialogueFont, wrap), _ => RunReset(mode, picked, targets));
            }, 150);
        }

        private static void RunReset(ResetMode mode, HashSet<RKind> picked, List<GameLocation> targets)
        {
            Game1.exitActiveMenu();
            int removed = 0, placed = 0;
            foreach (var loc in targets)
            {
                try
                {
                    if (mode != ResetMode.Fill)
                        removed += ClearKinds(loc, picked);
                    if (mode != ResetMode.Clear)
                        placed += PlaceKinds(loc, picked);
                }
                catch (Exception ex)
                {
                    Monitor.Log($"Reset map features on {loc.NameOrUniqueName} stopped part way: {ex}", LogLevel.Warn);
                }
            }
            string where = targets.Count == 1 ? targets[0].DisplayName : string.Format(Tr.T("{0} outdoor maps"), targets.Count);
            string result = mode switch
            {
                ResetMode.Clear => string.Format(Tr.T("{0}: {1} things taken away."), where, removed),
                ResetMode.Fill => string.Format(Tr.T("{0}: {1} things placed."), where, placed),
                _ => string.Format(Tr.T("{0}: {1} taken away, {2} placed by the map."), where, removed, placed),
            };
            FarmActions.Notify(result);
            Game1.playSound(mode == ResetMode.Clear ? "trashcan" : "leafrustle");
        }

        /************ clearing ************/

        private static int ClearKinds(GameLocation loc, HashSet<RKind> picked)
        {
            int count = 0;
            bool Has(RKind k) => picked.Contains(k);

            foreach (var pair in loc.terrainFeatures.Pairs.ToList())
            {
                bool remove = pair.Value switch
                {
                    Tree tree => Has(tree.growthStage.Value >= Tree.treeStage ? RKind.Trees : RKind.Saplings) && !tree.tapped.Value && !loc.objects.ContainsKey(pair.Key),
                    Grass => Has(RKind.Grass),
                    Flooring => Has(RKind.Paths),
                    _ => false,
                };
                if (pair.Value is HoeDirt dirt)
                {
                    if (Has(RKind.Crops) && dirt.crop != null)
                    {
                        dirt.crop = null;
                        count++;
                    }
                    remove = Has(RKind.Soil) && dirt.crop == null && !loc.objects.ContainsKey(pair.Key);
                }
                if (remove)
                {
                    loc.terrainFeatures.Remove(pair.Key);
                    count++;
                }
            }

            if (Has(RKind.Bushes))
                count += loc.largeTerrainFeatures.RemoveWhere(f => f is Bush bush && bush.size.Value is not (Bush.greenTeaBush or Bush.walnutBush) && !bush.inPot.Value);

            foreach (var pair in loc.objects.Pairs.ToList())
            {
                SObject obj = pair.Value;
                bool remove =
                    (Has(RKind.Weeds) && obj.IsWeeds())
                    || (Has(RKind.Stones) && obj.IsBreakableStone())
                    || (Has(RKind.Twigs) && obj.IsTwig())
                    || (Has(RKind.Forage) && obj.IsSpawnedObject && obj.isForage())
                    || (Has(RKind.Fences) && obj is Fence);
                if (remove)
                {
                    loc.objects.Remove(pair.Key);
                    count++;
                }
            }
            if (Has(RKind.Forage))
                loc.numberOfSpawnedObjectsOnMap = 0;

            count += loc.resourceClumps.RemoveWhere(c =>
                (Has(RKind.Stumps) && c.parentSheetIndex.Value == ResourceClump.stumpIndex)
                || (Has(RKind.Logs) && c.parentSheetIndex.Value == ResourceClump.hollowLogIndex)
                || (Has(RKind.Boulders) && c.parentSheetIndex.Value == ResourceClump.boulderIndex));
            return count;
        }

        /************ placing ************/

        private static int PlaceKinds(GameLocation loc, HashSet<RKind> picked)
        {
            if (loc.map == null)
                return 0;
            int count = 0;
            bool Has(RKind k) => picked.Contains(k);
            var paths = loc.map.GetLayer("Paths");
            bool loads = loc.IsOutdoors || loc.treatAsOutdoors.Value || loc.map.Properties.ContainsKey("forceLoadObjects");

            // trees a map lists in its "Trees" property
            if (Has(RKind.Trees))
            {
                string[] trees = loc.GetMapPropertySplitBySpaces("Trees");
                for (int i = 0; i + 2 < trees.Length; i += 3)
                {
                    if (int.TryParse(trees[i], out int tx) && int.TryParse(trees[i + 1], out int ty) && int.TryParse(trees[i + 2], out int type) && TileFree(loc, new Vector2(tx, ty)))
                    {
                        loc.terrainFeatures.Add(new Vector2(tx, ty), new Tree((type + 1).ToString(), 5));
                        count++;
                    }
                }
            }

            if (paths != null && loads)
            {
                for (int x = 0; x < paths.LayerWidth; x++)
                {
                    for (int y = 0; y < paths.LayerHeight; y++)
                    {
                        var tile = paths.Tiles[x, y];
                        if (tile == null)
                            continue;
                        var v = new Vector2(x, y);
                        if (Has(RKind.Trees) && loc.TryGetTreeIdForTile(tile, out string treeId, out int? stage, out _, out bool fruit))
                        {
                            if (!fruit && TileFree(loc, v))
                            {
                                loc.terrainFeatures.Add(v, new Tree(treeId, stage ?? 5));
                                count++;
                            }
                            continue;
                        }
                        switch (tile.TileIndex)
                        {
                            case 13 or 14 or 15 when Has(RKind.Weeds) && !(loc.IsOutdoors && Game1.IsWinter) && TileFree(loc, v):
                                loc.objects.Add(v, ItemRegistry.Create<SObject>(GameLocation.getWeedForSeason(Game1.random, loc.GetSeason())));
                                count++;
                                break;
                            case 16 or 17 when Has(RKind.Stones) && TileFree(loc, v):
                                loc.objects.Add(v, ItemRegistry.Create<SObject>(Game1.random.Choose("(O)343", "(O)450")));
                                count++;
                                break;
                            case 18 when Has(RKind.Twigs) && TileFree(loc, v):
                                loc.objects.Add(v, ItemRegistry.Create<SObject>(Game1.random.Choose("(O)294", "(O)295")));
                                count++;
                                break;
                            case 19 when Has(RKind.Logs):
                                count += PlaceClump(loc, ResourceClump.hollowLogIndex, v);
                                break;
                            case 20 when Has(RKind.Boulders):
                                count += PlaceClump(loc, ResourceClump.boulderIndex, v);
                                break;
                            case 21 when Has(RKind.Stumps):
                                count += PlaceClump(loc, ResourceClump.stumpIndex, v);
                                break;
                            case 22 or 36 when Has(RKind.Grass) && TileFree(loc, v):
                                loc.terrainFeatures.Add(v, new Grass(tile.TileIndex == 36 ? 7 : 1, 3));
                                count++;
                                break;
                            case 23 when Has(RKind.Saplings) && TileFree(loc, v):
                                loc.terrainFeatures.Add(v, new Tree(Game1.random.Next(1, 4).ToString(), Game1.random.Next(2, 4)));
                                count++;
                                break;
                            case 24 when Has(RKind.Bushes):
                                count += PlaceBush(loc, v, 2);
                                break;
                            case 25 when Has(RKind.Bushes):
                                count += PlaceBush(loc, v, 1);
                                break;
                            case 26 when Has(RKind.Bushes):
                                count += PlaceBush(loc, v, 0);
                                break;
                        }
                    }
                }
            }

            if (Has(RKind.Forage) && loc.IsOutdoors)
                count += SpawnForage(loc);
            return count;
        }

        /// <summary>Spawn forage like a new morning does (the location's forage list, its daily amount and its spots), with a fresh random:
        /// the game's own spawn uses the day's fixed random, so a second spawn on the same day tries the same tiles and places nothing.</summary>
        private static int SpawnForage(GameLocation loc)
        {
            var data = loc.GetData();
            if (data == null || loc.map == null || loc.numberOfSpawnedObjectsOnMap >= data.MaxSpawnedForageAtOnce)
                return 0;
            var random = Game1.random;
            var season = loc.GetSeason();
            var list = (GameLocation.GetData("Default")?.Forage ?? new()).Concat(data.Forage)
                .Where(f => (f.Condition == null || GameStateQuery.CheckConditions(f.Condition, loc, null, null, null, random)) && (!f.Season.HasValue || f.Season == season))
                .ToList();
            if (list.Count == 0)
                return 0;
            int wanted = Math.Min(random.Next(data.MinDailyForageSpawn, data.MaxDailyForageSpawn + 1), data.MaxSpawnedForageAtOnce - loc.numberOfSpawnedObjectsOnMap);
            var context = new ItemQueryContext(loc, null, random, "G-Core reset map forage");
            int placed = 0;
            int w = loc.map.DisplayWidth / 64, h = loc.map.DisplayHeight / 64;
            for (int i = 0; i < wanted; i++)
            {
                for (int attempt = 0; attempt < 30; attempt++)
                {
                    int x = random.Next(w), y = random.Next(h);
                    var v = new Vector2(x, y);
                    if (loc.objects.ContainsKey(v) || loc.IsNoSpawnTile(v) || loc.doesTileHaveProperty(x, y, "Spawnable", "Back") == null
                        || loc.doesEitherTileOrTileIndexPropertyEqual(x, y, "Spawnable", "Back", "F") || !loc.CanItemBePlacedHere(v)
                        || loc.hasTileAt(x, y, "AlwaysFront") || loc.hasTileAt(x, y, "Front") || loc.isBehindBush(v) || loc.isBehindTree(v))
                        continue;
                    var forage = random.ChooseFrom(list);
                    if (ItemQueryResolver.TryResolveRandomItem(forage, context) is not SObject obj)
                        continue;
                    obj.IsSpawnedObject = true;
                    if (loc.dropObject(obj, v * 64f, Game1.viewport, initialPlacement: true))
                    {
                        loc.numberOfSpawnedObjectsOnMap++;
                        placed++;
                        break;
                    }
                }
            }
            return placed;
        }

        private static int PlaceClump(GameLocation loc, int index, Vector2 at)
        {
            for (int dx = 0; dx < 2; dx++)
                for (int dy = 0; dy < 2; dy++)
                    if (!TileFree(loc, at + new Vector2(dx, dy)))
                        return 0;
            loc.resourceClumps.Add(new ResourceClump(index, 2, 2, at));
            return 1;
        }

        private static int PlaceBush(GameLocation loc, Vector2 at, int size)
        {
            int width = size switch { 2 => 3, 1 => 2, _ => 1 };
            for (int dx = 0; dx < width; dx++)
                if (!TileFree(loc, at + new Vector2(dx, 0)))
                    return 0;
            loc.largeTerrainFeatures.Add(new Bush(at, size, loc));
            return 1;
        }

        /// <summary>Nothing on this tile: no terrain feature, object, furniture, building, bush, clump or player standing on it.</summary>
        private static bool TileFree(GameLocation loc, Vector2 tile)
        {
            if (loc.terrainFeatures.ContainsKey(tile) || loc.objects.ContainsKey(tile) || loc.GetFurnitureAt(tile) != null || loc.getBuildingAt(tile) != null)
                return false;
            var box = new Rectangle((int)tile.X * 64 + 1, (int)tile.Y * 64 + 1, 62, 62);
            foreach (var feature in loc.largeTerrainFeatures)
                if (feature.getBoundingBox().Intersects(box))
                    return false;
            foreach (var clump in loc.resourceClumps)
                if (clump.getBoundingBox().Intersects(box))
                    return false;
            foreach (var farmer in loc.farmers)
                if (farmer.GetBoundingBox().Intersects(box))
                    return false;
            return true;
        }
    }
}
