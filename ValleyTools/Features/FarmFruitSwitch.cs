using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.TerrainFeatures;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>
    /// Farm page, "Fruit trees & cave": the master switch, planting anywhere and growing without clear space.
    /// G-Core only hooks into the game's fruit tree code while the switch is on and at least one fruit tree row is changed, so with
    /// the switch off (or every row at normal) other fruit tree mods have the trees to themselves.
    /// </summary>
    internal sealed partial class FarmModule
    {
        internal const string FruitOnKey = "farm.fruit.on";
        internal const string FruitAnywhere = "farm.fruit.anywhere";
        internal const string FruitNoSpace = "farm.fruit.nospace";

        private static bool FruitOn => Val(FruitOnKey, 1) != 0;

        /// <summary>Whether any fruit tree row asks for something other than the game's own rules.</summary>
        private static bool FruitChanged => FruitOn && (Val(FruitMax, 3) != 3 || Val(FruitPerDay, 1) > 1 || On(FruitAllYear) || Val(FruitGrowth, 1) > 1
            || Val(FruitQuality) > 0 || On(FruitAnywhere) || On(FruitNoSpace));

        /// <summary>One hook into the game's fruit tree code, put in and taken out as needed.</summary>
        private sealed record FruitHook(string Key, MethodBase Target, MethodInfo Patch, HarmonyPatchType Type);

        private readonly List<FruitHook> fruitHooks = new();
        private Harmony? fruitHarmony;
        private bool fruitHooked;

        private void AddFruitHook(string key, MethodBase? target, string patch, HarmonyPatchType type)
            => this.fruitHooks.Add(new FruitHook(key, target ?? throw new InvalidOperationException($"{key}: the game method wasn't found."), AccessTools.Method(typeof(FarmModule), patch), type));

        /// <summary>Put the hooks in or take them out when the rows changed.</summary>
        private void SyncFruitHooks()
        {
            bool want = FruitChanged;
            if (want == this.fruitHooked || this.fruitHarmony == null)
                return;
            this.fruitHooked = want;
            foreach (var hook in this.fruitHooks)
            {
                if (!want)
                {
                    this.fruitHarmony.Unpatch(hook.Target, hook.Patch);
                    continue;
                }
                var method = new HarmonyMethod(hook.Patch);
                this.TryPatch(hook.Key, () => this.fruitHarmony.Patch(hook.Target,
                    prefix: hook.Type == HarmonyPatchType.Prefix ? method : null,
                    postfix: hook.Type == HarmonyPatchType.Postfix ? method : null,
                    transpiler: hook.Type == HarmonyPatchType.Transpiler ? method : null,
                    finalizer: hook.Type == HarmonyPatchType.Finalizer ? method : null));
            }
        }

        private void PatchFruitPlanting()
        {
            // some locations (the town) have their own version of this check
            foreach (var type in typeof(GameLocation).Assembly.GetTypes())
                if (typeof(GameLocation).IsAssignableFrom(type) && AccessTools.DeclaredMethod(type, nameof(GameLocation.CanPlantTreesHere)) is { } check)
                    this.AddFruitHook(FruitAnywhere, check, nameof(CanPlantTreesHere_Postfix), HarmonyPatchType.Postfix);
            this.AddFruitHook(FruitAnywhere, AccessTools.Method(typeof(GameLocation), nameof(GameLocation.doesTileHaveProperty)), nameof(TileProperty_Postfix), HarmonyPatchType.Postfix);
            this.AddFruitHook(FruitAnywhere, AccessTools.Method(typeof(SObject), nameof(SObject.placementAction)), nameof(Placement_Prefix), HarmonyPatchType.Prefix);
            this.AddFruitHook(FruitAnywhere, AccessTools.Method(typeof(SObject), nameof(SObject.placementAction)), nameof(Placement_Finalizer), HarmonyPatchType.Finalizer);
            this.AddFruitHook(FruitNoSpace, AccessTools.Method(typeof(FruitTree), nameof(FruitTree.IsGrowthBlocked)), nameof(IsGrowthBlocked_Postfix), HarmonyPatchType.Postfix);
        }

        /************ plant anywhere ************/

        private static bool AnywhereOn => FruitOn && On(FruitAnywhere) && Context.IsWorldReady && Ui.IsHost;

        private static bool IsFruitSapling(string? id)
        {
            if (id == null)
                return false;
            return FruitTree.TryGetData(ItemRegistry.GetMetadata(id)?.LocalItemId ?? id, out _);
        }

        private static void CanPlantTreesHere_Postfix(string itemId, ref string? deniedMessage, ref bool __result)
        {
            if (__result || !AnywhereOn || !IsFruitSapling(itemId))
                return;
            __result = true;
            deniedMessage = null;
        }

        /// <summary>The tile a sapling is being planted on right now: the game only plants on soil or stone, so any other floor passes as stone meanwhile.</summary>
        private static (GameLocation Location, Point Tile)? planting;

        private static void Placement_Prefix(SObject __instance, GameLocation location, int x, int y)
        {
            planting = AnywhereOn && __instance.IsFruitTreeSapling() ? (location, new Point(x / 64, y / 64)) : null;
        }

        private static void Placement_Finalizer() => planting = null;

        private static void TileProperty_Postfix(GameLocation __instance, int xTile, int yTile, string propertyName, string layerName, ref string? __result)
        {
            if (planting is { } spot && propertyName == "Type" && layerName == "Back" && spot.Tile.X == xTile && spot.Tile.Y == yTile && ReferenceEquals(spot.Location, __instance))
                __result = "Stone";
        }

        /************ no clear space ************/

        private static void IsGrowthBlocked_Postfix(ref bool __result)
        {
            if (__result && FruitOn && On(FruitNoSpace) && Ui.IsHost)
                __result = false;
        }

        /************ rows ************/

        /// <summary>A fruit tree row: greyed out while the master switch is off.</summary>
        private static MenuOption UnderFruit(MenuOption row)
        {
            row.ParentOn = () => FruitOn;
            row.ParentOffReason = "Change fruit trees is off";
            return row;
        }

        private static IEnumerable<MenuOption> FruitPlantingRows()
        {
            yield return UnderFruit(Toggle(FruitAnywhere, "Plant fruit trees anywhere",
                "Fruit tree saplings can be planted in any location, indoors too: houses, sheds, town, the beach. The spot itself must be free and two tiles away from other trees. Trees there follow the season unless Fruit in every season is on.",
                "fruit tree sapling plant anywhere indoors inside house shed town location", hostOnly: true, icon: "fruitanywhere"));
            yield return UnderFruit(Toggle(FruitNoSpace, "Fruit trees need no clear space",
                "Saplings can be planted and keep growing with rocks, objects, paths or crops on the eight tiles around them. Normally all eight must be clear.",
                "fruit tree sapling 3x3 clear space blocked grow objects rocks path", hostOnly: true, icon: "fruitnospace"));
        }
    }
}
