using System;
using HarmonyLib;
using StardewValley;
using StardewValley.TerrainFeatures;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Farm page: a better chance of moss on trees that can have it.</summary>
    internal sealed partial class FarmModule
    {
        private const string Moss = "farm.moss";
        private static readonly int[] MossPercents = { 0, 25, 50, 100 };

        private void PatchMoss(Harmony harmony) => this.TryPatch(Moss, () => harmony.Patch(
            AccessTools.Method(typeof(Tree), nameof(Tree.dayUpdate)),
            postfix: new HarmonyMethod(typeof(FarmModule), nameof(TreeDay_Postfix))));

        private static void TreeDay_Postfix(Tree __instance)
        {
            int step = Val(Moss);
            if (step <= 0 || __instance.hasMoss.Value || __instance.growthStage.Value < Tree.stageForMossGrowth || __instance.stump.Value || __instance.stopGrowingMoss.Value)
                return;
            Guard(instance, Moss, () =>
            {
                var location = __instance.Location;
                if (location == null || __instance.GetData()?.GrowsMoss != true || !location.IsGreenhouse && location.IsWinterHere())
                    return;
                if (Game1.random.Next(100) < MossPercents[Math.Min(step, MossPercents.Length - 1)])
                    __instance.hasMoss.Value = true;
            });
        }

        private MenuOption MossRow() => Slider(Moss, "Moss on trees", 0, MossPercents.Length - 1, 0, v => v == 0 ? "Normal" : v == MossPercents.Length - 1 ? "Every tree" : $"+{MossPercents[v]}%",
            "Extra chance each night that a full-grown tree gets moss. Only trees that can have moss, never in winter, and not on trees you stopped from growing it.",
            "moss tree green chance more", hostOnly: true, icon: Mod.Icons.ContainsKey("treemoss") ? "treemoss" : "au_moss", available: () => this.IsPatched(Moss));
    }
}
