using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// Cut down any bush with an axe (the game only lets you clear a few on some farm maps). Each one drops wood and
    /// gives foraging XP like Destroyable Bushes; bushes cut away from the farm grow back after a few days, so the
    /// town and the woods keep their look. Walnut bushes are left alone.
    /// </summary>
    internal sealed partial class FarmModule
    {
        private const string BushCut = "farm.bushcut";
        private const string BushRegrow = "farm.bushregrow";
        /// <summary>Per location: "x,y,size,day" for each cut bush waiting to grow back.</summary>
        private const string BushCutData = "K4rthus.StardewGCore/bushes.cut";

        private static FarmModule? bushModule;

        private static bool BushCutOn => bushModule != null && bushModule.IsPatched(BushCut) && On(BushCut);

        private void PatchBushes(Harmony harmony)
        {
            bushModule = this;
            this.TryPatch(BushCut, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(Bush), nameof(Bush.isDestroyable)),
                    postfix: new HarmonyMethod(typeof(FarmModule), nameof(BushIsDestroyable_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(Bush), nameof(Bush.performToolAction)),
                    prefix: new HarmonyMethod(typeof(FarmModule), nameof(BushToolAction_Prefix)),
                    postfix: new HarmonyMethod(typeof(FarmModule), nameof(BushToolAction_Postfix)),
                    finalizer: new HarmonyMethod(typeof(FarmModule), nameof(BushToolAction_Finalizer)));
            });
        }

        private static void BushIsDestroyable_Postfix(Bush __instance, ref bool __result)
        {
            if (!__result && BushCutOn && __instance.size.Value is Bush.smallBush or Bush.mediumBush or Bush.largeBush)
                __result = true;
        }

        /// <summary>The game needs a copper axe or better to hurt a bush; the basic axe counts as copper here.</summary>
        private static void BushToolAction_Prefix(Bush __instance, Tool t, out int __state)
        {
            __state = -1;
            if (BushCutOn && t is Axe axe && axe.upgradeLevel.Value == 0 && __instance.size.Value is Bush.smallBush or Bush.mediumBush or Bush.largeBush)
            {
                __state = 0;
                axe.upgradeLevel.Value = 1;
            }
        }

        /// <summary>Gives the basic axe its real level back even if the game's bush code throws.</summary>
        private static Exception? BushToolAction_Finalizer(Tool t, int __state, Exception? __exception)
        {
            if (__exception != null && __state >= 0 && t is Axe axe)
                axe.upgradeLevel.Value = __state;
            return __exception;
        }

        private static void BushToolAction_Postfix(Bush __instance, Tool t, Vector2 tileLocation, bool __result, int __state)
        {
            if (__state >= 0 && t is Axe axe)
                axe.upgradeLevel.Value = __state;
            if (!__result || !BushCutOn || t is not Axe || bushModule == null)
                return;
            Guard(bushModule, BushCut, () =>
            {
                int size = __instance.size.Value;
                if (size is not (Bush.smallBush or Bush.mediumBush or Bush.largeBush))
                    return;
                var location = __instance.Location;
                int wood = size switch { Bush.smallBush => 2, Bush.mediumBush => 4, _ => 8 };
                int xp = size switch { Bush.smallBush => 6, Bush.mediumBush => 9, _ => 12 };
                SpecialsModule.MakeDrops(() => Game1.createRadialDebris(location, Debris.woodDebris, (int)tileLocation.X, (int)tileLocation.Y, wood, resource: true));
                t.getLastFarmerToUse()?.gainExperience(Farmer.foragingSkill, xp);

                // away from the farm, the bush grows back
                if (Val(BushRegrow, 3) > 0 && location is not Farm && Context.IsMainPlayer)
                {
                    var tile = __instance.Tile;
                    string entry = $"{(int)tile.X},{(int)tile.Y},{size},{Game1.stats.DaysPlayed}";
                    location.modData[BushCutData] = location.modData.TryGetValue(BushCutData, out string? old) && old.Length > 0 ? old + ";" + entry : entry;
                }
            });
        }

        /// <summary>Morning: cut bushes whose time is up grow back where they stood (if the spot is still free).</summary>
        private void RegrowBushes()
        {
            int days = Val(BushRegrow, 3);
            int grown = 0;
            Utility.ForEachLocation(location =>
            {
                if (!location.modData.TryGetValue(BushCutData, out string? raw) || string.IsNullOrEmpty(raw))
                    return true;
                var keep = new List<string>();
                foreach (string entry in raw.Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] f = entry.Split(',');
                    if (f.Length < 4 || !int.TryParse(f[0], out int x) || !int.TryParse(f[1], out int y) || !int.TryParse(f[2], out int size) || !int.TryParse(f[3], out int cutOn))
                        continue;
                    if (days <= 0 || Game1.stats.DaysPlayed - cutOn < days)
                    {
                        keep.Add(entry); // while set to Never, cut bushes are remembered for later
                        continue;
                    }
                    var tile = new Vector2(x, y);
                    var area = new Rectangle(x * 64, y * 64, (size == Bush.largeBush ? 3 : size == Bush.mediumBush ? 2 : 1) * 64, 64);
                    bool blocked = location.largeTerrainFeatures.Any(f => f.getBoundingBox().Intersects(area))
                        || location.terrainFeatures.ContainsKey(tile) || location.objects.ContainsKey(tile)
                        || location.farmers.Any(p => p.GetBoundingBox().Intersects(area));
                    if (blocked)
                    {
                        keep.Add(entry); // try again tomorrow
                        continue;
                    }
                    location.largeTerrainFeatures.Add(new Bush(tile, size, location));
                    grown++;
                }
                if (keep.Count > 0)
                    location.modData[BushCutData] = string.Join(";", keep);
                else
                    location.modData.Remove(BushCutData);
                return true;
            });
            if (grown > 0)
                Monitor.Log($"Bushes: {grown} cut bush(es) grew back.", LogLevel.Trace);
        }

        private IEnumerable<MenuOption> BushRows()
        {
            yield return new HeaderOption("Bushes");
            yield return Toggle(BushCut, "Cut down any bush",
                "Your axe (any level) cuts down any bush, anywhere: in town, the woods, the farm. Small bushes drop 2 wood, medium 4 and large 8, with foraging XP. Golden walnut bushes are left alone.",
                "bush cut destroy axe chop remove clear wood destroyable", icon: "bushcut", available: () => this.IsPatched(BushCut));
            yield return Slider(BushRegrow, "Cut bushes grow back", 0, 28, 3, v => v == 0 ? Tr.T("Never") : v == 1 ? Tr.T("Next day") : Tr.F($"After {v} days"),
                "Bushes you cut away from your farm grow back in the same spot after this many days (if nothing stands there). Bushes on your farm stay gone. In multiplayer, only the host's cuts are remembered.",
                "bush regrow grow back days respawn", icon: "bushregrow", available: () => On(BushCut));
        }
    }
}
