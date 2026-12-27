using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.TerrainFeatures;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Farm page, "Fruit trees & cave": how much fruit trees carry and make, how fast they grow, and what the farm cave spawns. Works on every fruit tree the game knows, modded ones included, since they all share the game's FruitTree code.</summary>
    internal sealed partial class FarmModule
    {
        internal const string FruitMax = "farm.fruit.max";
        internal const string FruitPerDay = "farm.fruit.perday";
        internal const string FruitAllYear = "farm.fruit.allyear";
        internal const string FruitGrowth = "farm.fruit.growth";
        internal const string CaveExtra = "farm.cave.extra";
        internal const string CavePool = "farm.cave.pool";

        private static readonly string[] CavePools = { "Wild fruit", "Every fruit", "Fruit & mushrooms", "Any forage" };
        private static readonly string[] WildFruit = { "(O)296", "(O)396", "(O)406", "(O)410", "(O)613", "(O)634", "(O)635", "(O)636", "(O)637", "(O)638" };

        /// <summary>How many fruit a tree may hold at once (the game's own limit is 3).</summary>
        internal static int MaxFruitOnTree() => Context.IsWorldReady ? Math.Clamp(Val(FruitMax, 3), 1, 12) : 3;

        private void PatchFruit(Harmony harmony)
        {
            this.fruitHarmony = harmony;
            this.TryPatch("farm.fruit", () =>
            {
                this.AddFruitHook(FruitMax, AccessTools.Method(typeof(FruitTree), nameof(FruitTree.TryAddFruit)), nameof(TryAddFruit_Transpiler), HarmonyPatchType.Transpiler);
                this.AddFruitHook(FruitMax + ".draw", AccessTools.Method(typeof(FruitTree), nameof(FruitTree.draw), new[] { typeof(Microsoft.Xna.Framework.Graphics.SpriteBatch) }), nameof(FruitTreeDraw_Postfix), HarmonyPatchType.Postfix);
                this.AddFruitHook(FruitAllYear, AccessTools.Method(typeof(FruitTree), nameof(FruitTree.IsInSeasonHere)), nameof(IsInSeasonHere_Postfix), HarmonyPatchType.Postfix);
                this.AddFruitHook(FruitQuality, AccessTools.Method(typeof(FruitTree), nameof(FruitTree.TryAddFruit)), nameof(TryAddFruit_Postfix), HarmonyPatchType.Postfix);
                this.PatchFruitPlanting();
            });
            this.SyncFruitHooks();
        }

        /// <summary>Replace the "fruit.Count &lt; 3" limit with the player's choice.</summary>
        private static IEnumerable<CodeInstruction> TryAddFruit_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = instructions.ToList();
            bool done = false;
            for (int i = 1; i < list.Count; i++)
            {
                if (!done && list[i].opcode == OpCodes.Ldc_I4_3 && list[i - 1].operand is System.Reflection.MethodInfo { Name: "get_Count" })
                {
                    list[i] = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(FarmModule), nameof(MaxFruitOnTree))).MoveLabelsFrom(list[i]);
                    done = true;
                }
            }
            if (!done)
                throw new InvalidOperationException("fruit limit not found in FruitTree.TryAddFruit");
            return list;
        }

        /// <summary>Spots on the canopy (pixels from the tree's tile corner) for fruit 4 and up; the game draws the first three itself.</summary>
        private static readonly Vector2[] ExtraFruitSpots =
        {
            new(-30, -150), new(70, -170), new(0, -215), new(-56, -200), new(84, -228),
            new(20, -160), new(-20, -248), new(50, -262), new(-60, -160),
        };

        private static void FruitTreeDraw_Postfix(FruitTree __instance, Microsoft.Xna.Framework.Graphics.SpriteBatch spriteBatch)
        {
            var fruit = __instance.fruit;
            if (fruit.Count <= 3 || WorldLookModule.HangsFruit || __instance.stump.Value || __instance.falling.Value || __instance.growthStage.Value < 4)
                return;
            Guard(instance, FruitMax + ".draw", () =>
            {
                var tile = __instance.Tile;
                float depth = __instance.getBoundingBox().Bottom / 10000f + 0.002f - tile.X / 1000000f;
                for (int i = 3; i < fruit.Count && i - 3 < ExtraFruitSpots.Length; i++)
                {
                    var data = ItemRegistry.GetDataOrErrorItem(__instance.struckByLightningCountdown.Value > 0 ? "(O)382" : fruit[i].QualifiedItemId);
                    var at = new Vector2(tile.X * 64f, tile.Y * 64f) + ExtraFruitSpots[i - 3];
                    spriteBatch.Draw(data.GetTexture(), Game1.GlobalToLocal(Game1.viewport, at), data.GetSourceRect(), Color.White, 0f, Vector2.Zero, 4f, Microsoft.Xna.Framework.Graphics.SpriteEffects.None, depth);
                }
            });
        }

        private static void IsInSeasonHere_Postfix(FruitTree __instance, ref bool __result)
        {
            if (__result || !On(FruitAllYear) || !Context.IsWorldReady)
                return;
            bool result = __result;
            Guard(instance, FruitAllYear, () => result = !__instance.stump.Value);
            __result = result;
        }

        /// <summary>Morning work, host only: extra fruit, faster saplings, more cave spawns.</summary>
        private void FruitDayStarted()
        {
            int perDay = FruitOn ? Math.Clamp(Val(FruitPerDay, 1), 1, 12) : 1;
            int growth = FruitOn ? Math.Clamp(Val(FruitGrowth, 1), 1, 28) : 1;
            if (perDay > 1 || growth > 1)
            {
                Utility.ForEachLocation(location =>
                {
                    foreach (var feature in location.terrainFeatures.Values)
                    {
                        if (feature is not FruitTree tree || tree.stump.Value)
                            continue;
                        if (growth > 1 && tree.daysUntilMature.Value > 0 && !FruitTree.IsGrowthBlocked(tree.Tile, location))
                        {
                            tree.daysUntilMature.Value = Math.Max(0, tree.daysUntilMature.Value - (growth - 1) * Math.Max(1, tree.growthRate.Value));
                            tree.growthStage.Value = FruitTree.DaysUntilMatureToGrowthStage(tree.daysUntilMature.Value);
                        }
                        for (int i = 1; i < perDay; i++)
                            if (!tree.TryAddFruit())
                                break;
                    }
                    return true;
                });
            }

            this.SpawnCaveFruit();
        }

        private void SpawnCaveFruit()
        {
            if (Game1.getLocationFromName("FarmCave") is not FarmCave cave)
                return;
            int choice = Game1.MasterPlayer.caveChoice.Value;
            int extra = Math.Clamp(Val(CaveExtra, 0), 0, 30);
            if (choice is not (1 or 2) || extra <= 0) // works with either cave, bats or mushrooms
                return;

            var pool = CaveItems(Val(CavePool, 0));
            if (pool.Count == 0)
                return;
            var random = Utility.CreateDaySaveRandom(4242);
            var back = cave.map.Layers[0];
            int placed = 0;
            for (int tries = 0; tries < extra * 25 && placed < extra; tries++)
            {
                var tile = new Vector2(random.Next(1, back.LayerWidth - 1), random.Next(1, back.LayerHeight - 4));
                if (!cave.CanItemBePlacedHere(tile) || cave.objects.ContainsKey(tile))
                    continue;
                var item = ItemRegistry.Create<SObject>(pool[random.Next(pool.Count)], allowNull: true);
                if (item == null)
                    continue;
                item.IsSpawnedObject = true;
                cave.setObject(tile, item);
                placed++;
            }
            if (placed > 0)
                cave.UpdateReadyFlag();
        }

        /// <summary>The items the cave may spawn for each pool, read from the game's object data so modded items join in.</summary>
        private static List<string> CaveItems(int pool)
        {
            if (pool <= 0)
                return WildFruit.ToList();
            var list = new List<string>();
            foreach (var (id, data) in Game1.objectData)
            {
                if (data.Price <= 0 || id == "889" || data.ExcludeFromShippingCollection || data.Type is not ("Basic" or "Fruit"))
                    continue;
                bool fruit = data.Category == SObject.FruitsCategory;
                bool mushroom = data.ContextTags?.Contains("edible_mushroom") == true;
                bool forage = data.ContextTags?.Any(t => t.StartsWith("forage_item", StringComparison.Ordinal)) == true || data.Category == SObject.GreensCategory;
                if (fruit || pool == 2 && mushroom || pool == 3 && (forage || mushroom))
                    list.Add("(O)" + id);
            }
            return list;
        }

        private IEnumerable<MenuOption> FruitRows()
        {
            yield return new HeaderOption("Fruit trees & cave");
            yield return new ToggleOption(FruitOnKey, "Change fruit trees", () => FruitOn, v => Set(FruitOnKey, v))
            {
                Description = "One switch for every fruit tree row below. Off, G-Core doesn't touch fruit trees at all, so another fruit tree mod can have them to itself; each row keeps its setting for when you turn this back on. Plant in any season, the Grow buttons and the cave rows aren't part of it.",
                Keywords = "fruit tree master off other mods compatibility disable",
                HostOnly = true,
                Icon = "fruitswitch",
            };
            foreach (var row in FruitPlantingRows())
                yield return row;
            yield return UnderFruit(Slider(FruitMax, "Fruit a tree can hold", 1, 12, 3, v => v == 3 ? "3 (normal)" : v.ToString(),
                "How many fruit can wait on one fruit tree before you shake it. Every fruit shows on the branches, and shaking drops them all. Modded fruit trees count too.",
                "fruit tree max fruit hold capacity limit modded", hostOnly: true, icon: "fruitmax"));
            yield return UnderFruit(Slider(FruitPerDay, "New fruit each day", 1, 12, 1,
                v => v == 1 ? Tr.T("1 (normal)") : v > Math.Clamp(Val(FruitMax, 3), 1, 12) ? Tr.F($"{v} (max {Math.Clamp(Val(FruitMax, 3), 1, 12)} held)") : v.ToString(),
                "How many fruit each mature tree grows every morning while in season, up to what it can hold.",
                "fruit tree per day daily more fruit modded", hostOnly: true, icon: "fruitdaily"));
            yield return UnderFruit(Toggle(FruitAllYear, "Fruit in every season",
                "Mature fruit trees grow fruit in any season, winter too, wherever they're planted. Plant in any season (Crops) already does this for fruit trees too, so this row is for fruit trees alone.",
                "fruit tree season winter all year round", hostOnly: true, icon: "fruityear", available: () => !On(AnySeason)));
            yield return UnderFruit(Slider(FruitGrowth, "Fruit sapling growth", 1, 28, 1, v => v == 1 ? "Normal" : v >= 28 ? "Next day" : $"x{v}",
                "Fruit tree saplings grow this many days' worth each night, so they mature sooner (normal is 28 days). For full-grown trees at once, use the Grow buttons.",
                "fruit tree sapling growth speed mature faster days", hostOnly: true, icon: "treegrowth"));
            yield return Slider(CaveExtra, "Extra cave fruit each day", 0, 30, 0, v => v == 0 ? "Off" : $"+{v}",
                "This many more items appear on the farm cave floor every morning, with either cave: on top of what the bats bring, or as fruit in the mushroom cave too. Pick what they are below.",
                "farm cave fruit bats extra spawn daily demetrius", hostOnly: true, icon: "cavefruit");
            yield return new ChoiceOption(CavePool, "What the cave spawns", CavePools, () => Math.Clamp(Val(CavePool, 0), 0, CavePools.Length - 1), v => Set(CavePool, v))
            {
                Description = "What the extra cave items are. Wild fruit: the bats' own picks. Every fruit: any fruit in the game, modded fruit too. Fruit & mushrooms: adds every edible mushroom. Any forage: fruit, mushrooms and forageables like leeks and daffodils.",
                Keywords = "farm cave pool modded fruit mushrooms forage spawn",
                HostOnly = true,
                Icon = "cavepool",
            };
            foreach (var row in CaveSwapRows())
                yield return row;
        }
    }
}
