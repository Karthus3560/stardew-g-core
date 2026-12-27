using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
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
    /// <summary>Work that does itself around the player: forage, twigs and stones, the extras of auto-mine and of the scythe. All off by default.</summary>
    internal static class AutoWork
    {
        private const string KeyForage = "reach.autoforage";
        private const string KeyClear = "tools.autoclear";
        private const string KeyScytheMap = "tools.scythemap";
        private const string KeyScytheTrees = "tools.scythetrees";
        private const string KeyScytheChest = "tools.scythechest";
        private const string KeyMineCrates = "mines.automine.crates";
        private const string KeyMineDirt = "mines.automine.dirt";
        private const string KeyMineFloor = "mines.automine.floor";
        private const string KeyMineAutoTool = "mines.automine.autotool";

        private static CheatSettings S => ModEntry.Instance.Config.Cheats;
        private static bool On(string key) => S.Get(key) != 0;
        private static string IconOr(string wanted, string fallback) => ModEntry.Instance.Icons.ContainsKey(wanted) ? wanted : fallback;

        private static bool InDungeon(GameLocation location) => location is MineShaft or VolcanoDungeon;

        /************ every tick ************/

        public static void Update(uint ticks)
        {
            if (Game1.activeClickableMenu != null || Game1.eventUp || Game1.isFestival() || Game1.player is not { passedOut: false } player || player.currentLocation is not { } location)
                return;

            int forage = Math.Clamp(S.Get(KeyForage), 0, 10);
            if (forage > 0 && ticks % 10 == 3)
                PickNear(location, player, forage);

            int clear = Math.Clamp(S.Get(KeyClear), 0, 5);
            if (clear > 0 && ticks % 8 == 5 && !player.UsingTool && player.CanMove && !InDungeon(location))
                ClearNear(location, player, clear);

            if (ticks % 20 == 7 && On(KeyScytheChest) && player.CurrentTool is MeleeWeapon scythe && scythe.isScythe())
                OverflowToChest(location, player);
        }

        /************ forage ************/

        /// <summary>Forage and other things lying on the ground that a player would pick up by hand; quest items stay for the player.</summary>
        private static bool CanTake(GameLocation location, SObject obj)
            => PowerFeatures.IsPickupForage(obj) && obj.ItemId != "789" && !location.isFarmBuildingInterior();

        private static int PickNear(GameLocation location, Farmer who, int radius)
        {
            int n = 0;
            foreach (var tile in PowerFeatures.Circle(who.Tile, radius))
            {
                if (location.objects.TryGetValue(tile, out var obj) && CanTake(location, obj) && Take(location, tile, obj, who, null))
                    n++;
            }
            if (n > 0)
                location.localSound("pickUpItem");
            return n;
        }

        /// <summary>Pick one thing up like the action button does: its quality, XP, statistic and the Gatherer's second one. False when there's no room.</summary>
        private static bool Take(GameLocation location, Vector2 tile, SObject obj, Farmer who, Chest? overflow)
        {
            int was = obj.Quality;
            var random = Utility.CreateDaySaveRandom(tile.X, tile.Y * 777f);
            bool forage = obj.isForage();
            if (forage)
                obj.Quality = location.GetHarvestSpawnedObjectQuality(who, true, tile, random);
            bool Store(Item item) => who.couldInventoryAcceptThisItem(item) ? who.addItemToInventoryBool(item) : overflow != null && FarmActions.StoreInChest(overflow, item) == null;
            if (!Store(obj.getOne()))
            {
                obj.Quality = was;
                return false;
            }
            if (forage)
                location.OnHarvestedForage(who, obj);
            Game1.stats.ItemsForaged++;
            if (who.professions.Contains(Farmer.gatherer) && random.NextDouble() < 0.2 && Store(obj.getOne()))
                who.gainExperience(Farmer.foragingSkill, 7);
            location.objects.Remove(tile);
            return true;
        }

        /************ twigs and stones ************/

        /// <summary>Hit the nearest twig (axe in hand) or stone (pickaxe in hand). Only loose litter the game or map put there.</summary>
        private static void ClearNear(GameLocation location, Farmer who, int radius)
        {
            bool axe = who.CurrentTool is Axe, pick = who.CurrentTool is Pickaxe;
            if (!axe && !pick || who.Stamina <= 10f)
                return;
            if (Nearest(location, who, radius, obj => axe ? obj.IsTwig() : obj.IsBreakableStone()) is not { } tile)
                return;
            Patches.WhileChaining(() => who.CurrentTool.DoFunction(location, (int)tile.X * 64, (int)tile.Y * 64, 1, who));
        }

        /// <summary>The closest object that fits, leaving out anything a player placed and tiles with a floor, path or plant under it (the same hit would reach those).</summary>
        private static Vector2? Nearest(GameLocation location, Farmer who, int radius, Func<SObject, bool> want)
        {
            Vector2? best = null;
            float bestDistance = float.MaxValue;
            foreach (var tile in PowerFeatures.Circle(who.Tile, radius))
            {
                if (!location.objects.TryGetValue(tile, out var obj) || obj == null || !want(obj) || obj.owner.Value != 0 || location.terrainFeatures.ContainsKey(tile))
                    continue;
                float distance = Vector2.DistanceSquared(tile, who.Tile);
                if (distance < bestDistance)
                    (best, bestDistance) = (tile, distance);
            }
            return best;
        }

        /************ auto-mine ************/

        internal static bool MineAllowed => !On(KeyMineAutoTool) || S.AutoTool;

        /// <summary>The other things auto-mine does, one per call. True if it did something.</summary>
        internal static bool MineExtras(GameLocation location, Farmer who, int radius)
        {
            if (On(KeyMineFloor) && PickNear(location, who, radius) > 0)
                return true;

            if (On(KeyMineCrates) && Nearest(location, who, radius, obj => obj is BreakableContainer) is { } crate)
            {
                Tool? tool = who.Items.OfType<MeleeWeapon>().FirstOrDefault(w => !w.isScythe()) ?? (Tool?)who.Items.OfType<Pickaxe>().FirstOrDefault();
                if (tool != null)
                {
                    tool.lastUser = who;
                    location.objects[crate].performToolAction(tool);
                    return true;
                }
            }

            return false;
        }

        /// <summary>Hoe one tile of dirt nearby; only when there's no rock left to break.</summary>
        internal static void MineDirt(GameLocation location, Farmer who, int radius)
        {
            if (On(KeyMineDirt) && location is MineShaft && who.Stamina > 10f && who.Items.OfType<Hoe>().FirstOrDefault() is { } hoe)
            {
                foreach (var tile in PowerFeatures.Circle(who.Tile, radius).OrderBy(t => Vector2.DistanceSquared(t, who.Tile)))
                {
                    if (tile == who.Tile || location.terrainFeatures.ContainsKey(tile) || location.objects.ContainsKey(tile)
                        || location.doesTileHaveProperty((int)tile.X, (int)tile.Y, "Diggable", "Back") == null || location.IsTileOccupiedBy(tile))
                        continue;
                    int power = who.toolPower.Value;
                    who.toolPower.Value = 0;
                    try
                    {
                        hoe.DoFunction(location, (int)tile.X * 64, (int)tile.Y * 64, 1, who);
                    }
                    finally
                    {
                        who.toolPower.Value = power;
                    }
                    return;
                }
            }
        }

        /************ scythe ************/

        /// <summary>After a scythe swing.</summary>
        internal static void AfterSweep(GameLocation location, Farmer who, int radius)
        {
            if (On(KeyScytheTrees))
            {
                foreach (var tile in PowerFeatures.Circle(who.Tile, radius))
                {
                    if (!location.terrainFeatures.TryGetValue(tile, out var feature))
                        continue;
                    if (feature is Tree { hasSeed.Value: true, tapped.Value: false } tree && !tree.stump.Value)
                        tree.shake(tile, doEvenIfStillShaking: true);
                    else if (feature is FruitTree fruit && fruit.fruit.Count > 0 && !fruit.stump.Value)
                        fruit.shake(tile, doEvenIfStillShaking: true);
                }
            }

            if (On(KeyScytheMap))
            {
                var chest = On(KeyScytheChest) ? FarmActions.HarvestChest() : null;
                int n = 0, left = 0;
                foreach (var (tile, obj) in location.objects.Pairs.Where(p => CanTake(location, p.Value)).ToList())
                {
                    if (Take(location, tile, obj, who, chest))
                        n++;
                    else
                        left++;
                }
                foreach (var bush in RipeBushes(location).ToList())
                {
                    if (PickBush(location, bush, who, chest))
                        n++;
                    else
                        left++;
                }
                if (n > 0)
                    location.localSound("pickUpItem");
                if (left > 0)
                    Game1.showRedMessage(Game1.content.LoadString("Strings\\StringsFromCSFiles:Crop.cs.588")); // inventory full
            }
        }

        /// <summary>Every bush on the map with something to pick. Golden walnut bushes are left for the player to find.</summary>
        private static IEnumerable<Bush> RipeBushes(GameLocation location)
            => location.largeTerrainFeatures.OfType<Bush>().Concat(location.terrainFeatures.Values.OfType<Bush>())
                .Where(b => b.size.Value != Bush.walnutBush && !b.townBush.Value && b.readyForHarvest() && b.inBloom());

        /// <summary>Shake a bush like the action button does (so its own drops, XP and bloom rules apply) and put what falls in the bag.
        /// False when there is no room: the bush then keeps its berries or leaves.</summary>
        private static bool PickBush(GameLocation location, Bush bush, Farmer who, Chest? overflow)
        {
            if (bush.GetShakeOffItem() is { } id && ItemRegistry.Create(id, allowNull: true) is { } drop)
            {
                // as many as the game's own bushes give at most
                if (bush.size.Value != Bush.greenTeaBush)
                {
                    drop.Stack = 1 + who.ForagingLevel / 4;
                    if (who.professions.Contains(Farmer.botanist))
                        drop.Quality = SObject.bestQuality;
                }
                if (!who.couldInventoryAcceptThisItem(drop) && (overflow == null || !FarmActions.HasRoom(overflow, drop)))
                    return false;
            }
            var before = location.debris.ToHashSet();
            PowerFeatures.ShakeBush(bush, bush.Tile);
            bool all = true;
            foreach (var debris in location.debris.Where(d => d != null && !before.Contains(d)).ToList())
            {
                if (debris.Chunks.Count == 0 || debris.item == null && string.IsNullOrEmpty(debris.itemId.Value))
                    continue;
                var item = debris.item ?? ItemRegistry.Create(debris.itemId.Value, debris.Chunks.Count, debris.itemQuality, allowNull: true);
                if (item == null)
                    continue;
                if (who.couldInventoryAcceptThisItem(item) ? who.addItemToInventoryBool(item) : overflow != null && FarmActions.StoreInChest(overflow, item) == null)
                    location.debris.Remove(debris);
                else
                    all = false;
            }
            return all;
        }

        /// <summary>With the scythe in hand, things lying close by that no longer fit in the bag go to the harvest chest.</summary>
        private static void OverflowToChest(GameLocation location, Farmer who)
        {
            Chest? chest = null;
            float reach = (Math.Max(1, S.ScytheRadius) + 3) * 64f;
            for (int i = location.debris.Count - 1; i >= 0; i--)
            {
                var debris = location.debris[i];
                if (debris == null || debris.Chunks.Count == 0 || debris.item == null && string.IsNullOrEmpty(debris.itemId.Value))
                    continue;
                if (Vector2.Distance(debris.Chunks[0].position.Value, who.Position) > reach)
                    continue;
                var item = debris.item ?? ItemRegistry.Create(debris.itemId.Value, debris.Chunks.Count, debris.itemQuality, allowNull: true);
                if (item == null || who.couldInventoryAcceptThisItem(item))
                    continue;
                chest ??= FarmActions.HarvestChest();
                if (chest == null)
                    return;
                if (FarmActions.StoreInChest(chest, item) == null)
                    location.debris.RemoveAt(i);
            }
        }

        /************ rows ************/

        internal static IEnumerable<MenuOption> ScytheRows()
        {
            yield return new ToggleOption(KeyScytheMap, "Scythe forages the whole map", () => On(KeyScytheMap), v => S.Set(KeyScytheMap, v ? 1 : 0))
            { Description = Tr.T("One swing of the scythe picks up all forage on the map you're on, with its normal quality and XP, straight into your bag.") + " " + Tr.T("It also shakes every ripe berry and tea bush there, modded ones too (not golden walnut bushes)."), Keywords = "scythe forage sweep whole map pick up", Icon = IconOr("scythemap", "scythe") };
            yield return new ToggleOption(KeyScytheTrees, "Scythe shakes trees", () => On(KeyScytheTrees), v => S.Set(KeyScytheTrees, v ? 1 : 0))
            { Description = "Trees and fruit trees in the scythe's sweep are shaken, so their seeds and fruit drop.", Keywords = "scythe shake tree fruit seed acorn", Icon = IconOr("scythetrees", "scythe") };
            yield return new ToggleOption(KeyScytheChest, "Bag full: scythe to chest", () => On(KeyScytheChest), v => S.Set(KeyScytheChest, v ? 1 : 0))
            { Description = "While you hold the scythe, things around you that no longer fit in your bag go to your harvest chest (pick it on the Farm page). When that is full too, they stay on the ground.", Keywords = "scythe overflow chest inventory bag full harvest", Icon = IconOr("scythechest", "chest") };
        }

        internal static MenuOption ClearRow() => new SliderOption(KeyClear, "Clear twigs and stones", 0, 5, () => Math.Clamp(S.Get(KeyClear), 0, 5), v => S.Set(KeyClear, v), v => v == 0 ? Tr.T("Off") : Tr.F($"{v} tile radius"))
        {
            Description = "Outside the mines: with the axe in your hand twigs near you are chopped, with the pickaxe in your hand stones and ore are broken, one after another, for the normal energy, drops and XP. It stops when you're low on energy and never touches anything you placed.",
            Keywords = "auto clear twig branch stone rock debris farm axe pickaxe",
            Icon = IconOr("autoclear", "pickaxe"),
        };

        internal static MenuOption ForageRow() => new SliderOption(KeyForage, "Pick up forage near you", 0, 10, () => Math.Clamp(S.Get(KeyForage), 0, 10), v => S.Set(KeyForage, v), v => v == 0 ? Tr.T("Off") : Tr.F($"{v} tile radius"))
        {
            Description = "Forage on the ground goes into your bag as you walk past, with its normal quality and XP. Quest items and things in barns and coops stay where they are.",
            Keywords = "auto forage pick up ground flower berry mushroom shell",
            Icon = IconOr("autoforage", "basket"),
        };

        internal static IEnumerable<MenuOption> MineRows()
        {
            static MenuOption Row(string key, string label, string description, string keywords, string icon) => new ToggleOption(key, label, () => On(key), v => S.Set(key, v ? 1 : 0))
            { Description = description, Keywords = "auto mine " + keywords, Icon = icon, ParentOn = () => S.Get(MinesCombatExtras.KeyAutoMine) > 0, ParentOffReason = "Auto-mine is off" };
            yield return Row(KeyMineCrates, "Auto-mine: crates and barrels", "Also breaks crates and barrels near you, with your weapon or pickaxe.", "crate barrel box break", IconOr("minecrates", "chest"));
            yield return Row(KeyMineDirt, "Auto-mine: hoe the dirt", "Also hoes diggable dirt near you in the mines, for the normal energy and finds. Needs a hoe in your bag.", "hoe dirt dig artifact clay", IconOr("minedirt", "hoe"));
            yield return Row(KeyMineFloor, "Auto-mine: pick up from the floor", "Also picks up quartz, other minerals and mushrooms lying on the floor near you.", "quartz mineral mushroom pick up floor", IconOr("minefloorpick", "geode"));
            yield return Row(KeyMineAutoTool, "Auto-mine only with Auto tool", "Auto-mine and its extras work only while Auto tool (Tools page) is switched on, so one switch stops both.", "auto tool only", IconOr("mineautotool", "toolbox"));
        }
    }
}
