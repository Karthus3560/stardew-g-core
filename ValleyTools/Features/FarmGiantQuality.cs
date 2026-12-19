using System;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.TerrainFeatures;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Giant crop quality: each piece a giant crop drops gets the same extra rolls as Better quality.</summary>
    internal sealed partial class FarmExtrasModule
    {
        internal const string GiantQuality = "farm.giantquality";

        /// <summary>The giant crop being cut right now, while the row is on.</summary>
        private static GiantCrop? cutting;

        private static int GiantQualityStep => Math.Clamp(Val(GiantQuality), 0, FarmQuality.Steps.Length - 1);

        private void PatchGiantQuality(Harmony harmony)
        {
            this.TryPatch(GiantQuality, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(GiantCrop), nameof(GiantCrop.performToolAction)),
                    prefix: new HarmonyMethod(typeof(FarmExtrasModule), nameof(GiantCut_Prefix)),
                    finalizer: new HarmonyMethod(typeof(FarmExtrasModule), nameof(GiantCut_Finalizer)));
                harmony.Patch(AccessTools.Method(typeof(Game1), nameof(Game1.createMultipleItemDebris)),
                    prefix: new HarmonyMethod(typeof(FarmExtrasModule), nameof(GiantDrops_Prefix)));
                harmony.Patch(AccessTools.Method(typeof(GiantCrop), nameof(GiantCrop.TryGetDrop)),
                    postfix: new HarmonyMethod(typeof(FarmExtrasModule), nameof(GiantShaving_Postfix)));
            });
        }

        private static void GiantCut_Prefix(GiantCrop __instance) => cutting = GiantQualityStep > 0 ? __instance : null;

        private static void GiantCut_Finalizer() => cutting = null;

        /// <summary>Only the crop itself gets better: vegetables, fruit, flowers, greens and whatever the giant crop grew from.</summary>
        private static bool HasQuality(Item? item)
            => item is SObject o && !o.bigCraftable.Value
                && (o.Category is SObject.VegetableCategory or SObject.FruitsCategory or SObject.flowersCategory or SObject.GreensCategory
                    || o.QualifiedItemId == ItemRegistry.QualifyItemId(cutting?.GetData()?.FromItemId));

        /// <summary>What the Shaving enchantment takes off with each hit is dropped in one piece.</summary>
        private static void GiantShaving_Postfix(bool isShaving, ref Item __result)
        {
            var item = __result;
            if (!isShaving || cutting == null || !HasQuality(item))
                return;
            Guard(instance, GiantQuality, () => item.Quality = FarmQuality.Boost(item.Quality, GiantQualityStep, Game1.random, 0, SObject.bestQuality));
        }

        /// <summary>The harvest: roll every piece on its own, then drop them in groups of the same quality.</summary>
        private static bool GiantDrops_Prefix(Item item, Vector2 pixelOrigin, int direction, GameLocation location, int groundLevel, bool flopFish)
        {
            if (cutting == null || !HasQuality(item))
                return true;
            bool done = false;
            Guard(instance, GiantQuality, () =>
            {
                int step = GiantQualityStep;
                var groups = Enumerable.Range(0, Math.Max(1, item.Stack))
                    .Select(_ => FarmQuality.Boost(item.Quality, step, Game1.random, 0, SObject.bestQuality))
                    .GroupBy(q => q)
                    .Select(g => (Quality: g.Key, Count: g.Count()))
                    .ToList();
                var crop = cutting;
                cutting = null; // the calls below are the game's own
                done = true;
                try
                {
                    foreach (var (quality, count) in groups)
                    {
                        var part = item.getOne();
                        part.Quality = quality;
                        part.Stack = count;
                        Game1.createMultipleItemDebris(part, pixelOrigin, direction, location, groundLevel, flopFish);
                    }
                }
                finally
                {
                    cutting = crop;
                }
            });
            return !done;
        }

        private MenuOption GiantQualityRow()
            => Slider(GiantQuality, "Giant crop quality", 0, FarmQuality.Steps.Length - 1, 0, v => FarmQuality.Steps[Math.Clamp(v, 0, FarmQuality.Steps.Length - 1)],
                "What a giant crop drops can come out silver, gold or iridium (normally it never does). Each piece is rolled on its own, with the same chances as Better quality.",
                "giant crop quality silver gold iridium star harvest", icon: "giantquality", available: () => this.IsPatched(GiantQuality));
    }
}
