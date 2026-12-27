using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Crops page: several fertilizers in one tile, fertilizer at any time, and planting and hoeing outside the farm. All off by default.</summary>
    internal sealed partial class FarmModule
    {
        private const string FertMix = "farm.fert.mix";
        private const string FertLate = "farm.fert.late";
        private const string FertKeep = "farm.fert.keep";
        private const string PlantAnywhere = "farm.plant.anywhere";
        private const string TillAnywhere = "farm.till.anywhere";

        /// <summary>The fertilizers in a tile besides the one the game knows about: item ids, separated by commas.</summary>
        private const string ExtraFertKey = "K4rthus.StardewGCore/MoreFertilizer";

        private enum FertKind { None, Quality, Water, Speed }

        /************ which fertilizer does what ************/

        /// <summary>The game's nine fertilizers. Ones from other mods work their own way, so those aren't mixed.</summary>
        private static FertKind KindOf(string? id) => Bare(id) switch
        {
            "368" or "369" or "919" => FertKind.Quality,
            "370" or "371" or "920" => FertKind.Water,
            "465" or "466" or "918" => FertKind.Speed,
            _ => FertKind.None,
        };

        private static string Bare(string? id) => id == null ? "" : id.StartsWith("(O)", StringComparison.Ordinal) ? id[3..] : id;

        private static float SpeedOf(string id) => id switch { "465" => 0.1f, "466" => 0.25f, "918" => 0.33f, _ => 0f };
        private static float WaterOf(string id) => id switch { "370" => 0.33f, "371" => 0.66f, "920" => 1f, _ => 0f };
        private static int QualityOf(string id) => id switch { "368" => 1, "369" => 2, "919" => 3, _ => 0 };

        internal static string[] ExtraFertilizers(HoeDirt dirt)
            => dirt.modData.TryGetValue(ExtraFertKey, out string? list) && list.Length > 0 ? list.Split(',') : Array.Empty<string>();

        private static void PatchPlanting(FarmModule module, Harmony harmony)
        {
            HarmonyMethod Own(string name) => new(typeof(FarmModule), name);
            module.TryPatch(FertMix, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(HoeDirt), nameof(HoeDirt.plant)), prefix: Own(nameof(Plant_Prefix)), postfix: Own(nameof(Plant_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(HoeDirt), nameof(HoeDirt.GetFertilizerSpeedBoost)), postfix: Own(nameof(SpeedBoost_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(HoeDirt), nameof(HoeDirt.GetFertilizerWaterRetentionChance)), postfix: Own(nameof(WaterChance_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(HoeDirt), nameof(HoeDirt.GetFertilizerQualityBoostLevel)), postfix: Own(nameof(QualityBoost_Postfix)));
            });
            module.TryPatch(FertLate, () => harmony.Patch(AccessTools.Method(typeof(HoeDirt), nameof(HoeDirt.CheckApplyFertilizerRules)), postfix: Own(nameof(FertRules_Postfix))));
            module.TryPatch(FertKeep, () => harmony.Patch(AccessTools.Method(typeof(HoeDirt), nameof(HoeDirt.seasonUpdate)),
                prefix: Own(nameof(SeasonFert_Prefix)), postfix: Own(nameof(SeasonFert_Postfix))));
            module.TryPatch(PlantAnywhere, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(GameLocation), nameof(GameLocation.CheckItemPlantRules),
                    new[] { typeof(string), typeof(bool), typeof(bool), typeof(string).MakeByRefType() }), postfix: Own(nameof(PlantRules_Postfix)));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(IslandWest), nameof(IslandWest.CanPlantSeedsHere)), postfix: Own(nameof(PlantRules_Postfix)));
            });
            module.TryPatch(TillAnywhere, () => harmony.Patch(AccessTools.Method(typeof(Hoe), nameof(Hoe.DoFunction)), postfix: Own(nameof(Hoe_Postfix))));
        }

        /************ mixing ************/

        /// <summary>A tile takes one of each kind: quality, water and speed.</summary>
        private static bool CanMix(HoeDirt dirt, string id)
        {
            var kind = KindOf(id);
            if (kind == FertKind.None || KindOf(dirt.fertilizer.Value) is var here && (here == FertKind.None || here == kind))
                return false;
            return ExtraFertilizers(dirt).All(e => KindOf(e) != kind);
        }

        private static bool Sprouted(HoeDirt dirt, string id) => dirt.crop != null && dirt.crop.currentPhase.Value != 0 && Bare(id) is ("368" or "369");

        private static void FertRules_Postfix(HoeDirt __instance, string fertilizerId, ref HoeDirtFertilizerApplyStatus __result)
        {
            if (__result == HoeDirtFertilizerApplyStatus.HasAnotherFertilizer && On(FertMix) && CanMix(__instance, fertilizerId))
                __result = Sprouted(__instance, fertilizerId) ? HoeDirtFertilizerApplyStatus.CropAlreadySprouted : HoeDirtFertilizerApplyStatus.Okay;
            if (__result == HoeDirtFertilizerApplyStatus.CropAlreadySprouted && On(FertLate))
                __result = HoeDirtFertilizerApplyStatus.Okay;
        }

        /// <summary>The game keeps one fertilizer per tile: before it writes the new one, set the old one aside.</summary>
        private static void Plant_Prefix(HoeDirt __instance, string itemId, bool isFertilizer, out string? __state)
        {
            __state = null;
            if (!isFertilizer || !On(FertMix) || !__instance.HasFertilizer() || !CanMix(__instance, itemId))
                return;
            __state = __instance.modData.TryGetValue(ExtraFertKey, out string? was) ? was : "";
            __instance.modData[ExtraFertKey] = string.Join(",", ExtraFertilizers(__instance).Append(Bare(__instance.fertilizer.Value)));
        }

        private static void Plant_Postfix(HoeDirt __instance, bool __result, string? __state)
        {
            if (__state == null || __result)
                return;
            if (__state.Length == 0)
                __instance.modData.Remove(ExtraFertKey);
            else
                __instance.modData[ExtraFertKey] = __state;
        }

        private static void SpeedBoost_Postfix(HoeDirt __instance, ref float __result)
        {
            if (On(FertMix))
                foreach (string id in ExtraFertilizers(__instance))
                    __result = Math.Max(__result, SpeedOf(id));
        }

        private static void WaterChance_Postfix(HoeDirt __instance, ref float __result)
        {
            if (On(FertMix))
                foreach (string id in ExtraFertilizers(__instance))
                    __result = Math.Max(__result, WaterOf(id));
        }

        private static void QualityBoost_Postfix(HoeDirt __instance, ref int __result)
        {
            if (On(FertMix))
                foreach (string id in ExtraFertilizers(__instance))
                    __result = Math.Max(__result, QualityOf(id));
        }

        /************ between seasons ************/

        private static void SeasonFert_Prefix(HoeDirt __instance, out string? __state) => __state = __instance.fertilizer.Value;

        private static void SeasonFert_Postfix(HoeDirt __instance, string? __state)
        {
            if (__instance.fertilizer.Value != null || __state == null)
                return;
            if (On(FertKeep) && Ui.IsHost)
                __instance.fertilizer.Value = __state;
            else
                __instance.modData.Remove(ExtraFertKey); // washed out with the first one
        }

        /************ anywhere ************/

        private static void PlantRules_Postfix(string itemId, ref string? deniedMessage, ref bool __result)
        {
            if (__result || !On(PlantAnywhere) || !Context.IsWorldReady || !Crop.TryGetData(Bare(itemId), out _))
                return;
            __result = true;
            deniedMessage = null;
        }

        private static readonly System.Reflection.MethodInfo? tilesAffected = AccessTools.Method(typeof(Tool), "tilesAffected");

        /// <summary>Ground the game won't hoe although it's plain earth, grass or sand: outdoors, free, and not a floor, bridge, door or warp.</summary>
        internal static bool CanTillHere(GameLocation location, Vector2 tile)
        {
            int x = (int)tile.X, y = (int)tile.Y;
            return On(TillAnywhere) && location.IsOutdoors && location.isTileOnMap(tile)
                && !location.terrainFeatures.ContainsKey(tile) && !location.objects.ContainsKey(tile)
                && location.doesTileHaveProperty(x, y, "Diggable", "Back") == null
                && !location.isWaterTile(x, y)
                && location.doesTileHaveProperty(x, y, "Type", "Back") is not ("Wood" or "Stone")
                && location.doesTileHaveProperty(x, y, "Action", "Buildings") == null
                && location.doesTileHaveProperty(x, y, "TouchAction", "Back") == null
                && !location.warps.Any(w => w.X == x && w.Y == y)
                && location.isTilePassable(new xTile.Dimensions.Location(x, y), Game1.viewport)
                && !location.IsTileOccupiedBy(tile, CollisionMask.All, CollisionMask.Characters | CollisionMask.Farmers);
        }

        private static void Hoe_Postfix(Hoe __instance, GameLocation location, int x, int y, Farmer who)
        {
            if (!On(TillAnywhere) || location == null || who == null || !who.IsLocalPlayer || !location.IsOutdoors || tilesAffected == null)
                return;
            var tiles = (List<Vector2>)tilesAffected.Invoke(__instance, new object[] { new Vector2(x / 64, y / 64), who.toolPower.Value, who })!;
            bool any = false;
            foreach (var tile in tiles)
            {
                if (!CanTillHere(location, tile) || !location.makeHoeDirt(tile, ignoreChecks: true))
                    continue;
                any = true;
                location.temporarySprites.Add(new TemporaryAnimatedSprite(12, tile * 64f, Color.White, 8, Game1.random.Next(2) == 0, 50f));
            }
            if (any)
                location.playSound("hoeHit", new Vector2(x / 64, y / 64));
        }

        /************ rows ************/

        private static string IconOr(string wanted, string fallback) => Mod.Icons.ContainsKey(wanted) ? wanted : fallback;

        private IEnumerable<MenuOption> PlantingRows()
        {
            yield return Toggle(PlantAnywhere, "Plant crops anywhere", "Crop seeds can go into tilled soil in any place: town, forest, beach, island and modded maps, also crops that normally only grow in some places. Seasons still count, unless Plant in any season is on. Crops you planted stay when you switch this off.",
                "plant crops seeds anywhere location town forest beach desert modded", icon: IconOr("plantanywhere", "anyseason"), available: () => this.IsPatched(PlantAnywhere));
            yield return Toggle(TillAnywhere, "Hoe any ground", "Outdoors, the hoe also tills grass, earth and sand that normally can't be tilled, on every map. Floors, bridges, water, doors and exits stay as they are.",
                "hoe till ground soil anywhere grass sand tile", icon: IconOr("tillanywhere", "hoe"), available: () => this.IsPatched(TillAnywhere));
            yield return Toggle(FertMix, "Mix fertilizers", "One tile takes up to three of the game's fertilizers: one for quality, one that keeps water and one for speed. All of them work. Switched off, only the last one you put down counts.",
                "fertilizer several multiple mix speed gro quality retaining soil", icon: IconOr("fertmix", "tr_fertilizer"), available: () => this.IsPatched(FertMix) && this.IsPatched(FertLate));
            yield return Toggle(FertLate, "Fertilize growing crops", "Basic and quality fertilizer can also go on a crop that has already sprouted.",
                "fertilizer anytime late sprouted growing", icon: IconOr("fertlate", "tr_fertilizer"), available: () => this.IsPatched(FertLate));
            yield return Toggle(FertKeep, "Fertilizer stays between seasons", "Fertilizer in the ground is still there after the season changes. Empty soil can still turn back into earth overnight, unless Tilled soil never decays is on.",
                "fertilizer season keep stay", hostOnly: true, icon: IconOr("fertkeep", "tr_fertilizer"), available: () => this.IsPatched(FertKeep));
        }
    }
}
