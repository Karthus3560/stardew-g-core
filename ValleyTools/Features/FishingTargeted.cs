using System;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.GameData.Locations;
using StardewValley.Locations;
using StardewValley.Tools;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Targeted Bait always works: the fish the bait was made from bites every time, as long as it can be caught at this spot right now.</summary>
    internal sealed partial class FishingModule
    {
        private const string KeyTargeted = "fishing.targeted";
        private const string TargetedPatch = "fishing.patch.targeted";

        /// <summary>The fish to look for while the game's own fish roll runs again; null the rest of the time.</summary>
        private static string? onlyFish;
        private static bool rerollingMine;

        /// <summary>How often the bait steps in when another fish was about to bite, in percent. 1 is the old on/off switch's "on".</summary>
        private static int TargetedPercent => Val(KeyTargeted) is var v && v == 1 ? 100 : Math.Clamp(v, 0, 100);

        /// <summary>Roll whether the bait steps in this time.</summary>
        private static bool TargetedSteps() => TargetedPercent is var p && (p >= 100 || Game1.random.Next(100) < p);

        private void PatchTargeted(Harmony harmony)
        {
            this.TryPatch(TargetedPatch, () =>
            {
                MethodInfo roll = AccessTools.GetDeclaredMethods(typeof(GameLocation)).Find(m => m.Name == "GetFishFromLocationData" && m.GetParameters().Length == 8)
                    ?? throw new InvalidOperationException("GetFishFromLocationData not found.");
                harmony.Patch(roll, postfix: new HarmonyMethod(typeof(FishingModule), nameof(FishRoll_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(SpawnFishData), nameof(SpawnFishData.GetChance)) ?? throw new InvalidOperationException("SpawnFishData.GetChance not found."),
                    postfix: new HarmonyMethod(typeof(FishingModule), nameof(SpawnChance_Postfix)));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(MineShaft), nameof(MineShaft.getFish)),
                    postfix: new HarmonyMethod(typeof(FishingModule), nameof(MineFish_Postfix)) { priority = Priority.First });
            });
        }

        /// <summary>The fish the player's Targeted Bait is made from, while their line is in the water.</summary>
        private static string? TargetOf(Farmer? who)
        {
            if (!On(KeyTargeted) || who == null || !who.IsLocalPlayer || who.CurrentTool is not FishingRod { isFishing: true } rod)
                return null;
            var bait = rod.GetBait();
            return bait?.QualifiedItemId == "(O)SpecificBait" && !string.IsNullOrEmpty(bait.preservedParentSheetIndex.Value)
                ? "(O)" + bait.preservedParentSheetIndex.Value
                : null;
        }

        /// <summary>Another fish came up: run the game's roll once more with every other fish ruled out and luck on your side.
        /// Season, weather, time, place, depth, level and catch limits still count.</summary>
        private static void FishRoll_Postfix(MethodBase __originalMethod, object?[] __args, ref Item __result)
        {
            if (onlyFish != null)
                return;
            var result = __result;
            Guard(instance, TargetedPatch, () =>
            {
                bool tutorial = (bool)__args[4]!, inherited = (bool)__args[5]!;
                if (tutorial || inherited || TargetOf((Farmer?)__args[3]) is not { } target || result?.QualifiedItemId == target || rerollingMine || !TargetedSteps())
                    return;
                var random = Game1.random;
                try
                {
                    onlyFish = target;
                    Game1.random = new FarmExtrasModule.AlwaysLow();
                    if (__originalMethod.Invoke(null, (object?[])__args.Clone()) is Item fish && fish.QualifiedItemId == target)
                        result = fish;
                }
                finally
                {
                    Game1.random = random;
                    onlyFish = null;
                }
            });
            __result = result!;
        }

        private static void SpawnChance_Postfix(SpawnFishData __instance, ref float __result)
        {
            if (onlyFish == null)
                return;
            string? id = __instance.ItemId;
            // "LOCATION_FISH Forest ..." looks the fish up in another place's list, where this same rule applies again
            bool wanted = id == onlyFish || "(O)" + id == onlyFish || id?.StartsWith("LOCATION_FISH", StringComparison.OrdinalIgnoreCase) == true;
            __result = wanted ? 1f : 0f;
        }

        /// <summary>The mines' lakes roll their own fish (Stonefish, Ice Pip, Lava Eel) before the usual list.</summary>
        private static void MineFish_Postfix(MineShaft __instance, object[] __args, ref Item __result)
        {
            if (rerollingMine || rerolling)
                return;
            var result = __result;
            Guard(instance, TargetedPatch, () =>
            {
                string? own = __instance.getMineArea() switch { 0 or 10 => "(O)158", 40 => "(O)161", 80 => "(O)162", _ => null };
                var who = (Farmer)__args[3];
                if (own == null || TargetOf(who) != own || result?.QualifiedItemId == own || who.CurrentTool.QualifiedItemId.Contains("TrainingRod") || !TargetedSteps())
                    return;
                rerollingMine = true;
                try
                {
                    // at least about 1 in 8 each time with this bait on, so this never runs long
                    for (int i = 0; i < 300 && result?.QualifiedItemId != own; i++)
                        result = __instance.getFish((float)__args[0], (string)__args[1], (int)__args[2], who, (double)__args[4], (Vector2)__args[5], (string)__args[6]);
                }
                finally
                {
                    rerollingMine = false;
                }
            });
            __result = result!;
        }

        private MenuOption TargetedRow()
            => new SliderOption(KeyTargeted, "Targeted Bait boost", 0, 4, () => (int)Math.Round(TargetedPercent / 25.0), v => Set(KeyTargeted, v * 25), v => v == 0 ? "Off" : v == 4 ? "Always" : $"+{v * 25}%")
            {
                Description = "With Targeted Bait on your rod, this is how often another fish is swapped for the one the bait was made from, on top of the bait's normal effect. At the end: that fish bites every time. It still has to live where you're fishing, in this season, weather and time of day. Off: the bait works as normal.",
                Keywords = "targeted bait specific fish 100% guaranteed always chance catch rate",
                Icon = "targetbait",
                Available = () => this.IsPatched(TargetedPatch),
            };
    }
}
