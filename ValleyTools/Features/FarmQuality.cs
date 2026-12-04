using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewValley;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>"Better quality" on the Farm page: extra chances to move a harvested crop or forage item up a quality tier.</summary>
    internal static class FarmQuality
    {
        /// <summary>Slider labels (index 0 = off, vanilla).</summary>
        public static readonly string[] Steps = { "Off", "A little", "Some", "A lot", "Strong" };

        /// <summary>Per step: chance to go normal to silver and silver to gold.</summary>
        private static readonly double[] StepUp = { 0, 0.2, 0.35, 0.5, 0.65 };

        /// <summary>Per step: chance to go gold to iridium.</summary>
        private static readonly double[] ToIridium = { 0, 0.08, 0.15, 0.25, 0.35 };

        /// <summary>
        /// Roll the boost on top of the game's own quality. Each tier is a separate roll, so at the top step
        /// a normal item becomes iridium only ~15% of the time (crops end up roughly a fifth iridium at farming 10).
        /// </summary>
        public static int Boost(int quality, int step, Random random, int min, int max)
        {
            step = Math.Clamp(step, 0, StepUp.Length - 1);
            if (step == 0 || quality >= SObject.bestQuality)
                return quality;
            int q = quality;
            if (q == SObject.lowQuality && random.NextDouble() < StepUp[step])
                q = SObject.medQuality;
            if (q == SObject.medQuality && random.NextDouble() < StepUp[step])
                q = SObject.highQuality;
            if (q == SObject.highQuality && random.NextDouble() < ToIridium[step])
                q = SObject.bestQuality;
            if (max < min)
                max = min;
            // never lower what the game gave, but respect the crop's own quality cap
            return Math.Max(quality, Math.Clamp(q, min, max));
        }

        /// <summary>Right after Crop.harvest clamps its quality roll, pass the value through <see cref="FarmModule.BoostCropQuality"/>.</summary>
        public static IEnumerable<CodeInstruction> Harvest_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var clamp = AccessTools.Method(typeof(MathHelper), nameof(MathHelper.Clamp), new[] { typeof(int), typeof(int), typeof(int) })
                ?? throw new InvalidOperationException("MathHelper.Clamp(int,int,int) not found.");
            var boost = AccessTools.Method(typeof(FarmModule), nameof(FarmModule.BoostCropQuality));
            bool done = false;
            foreach (var code in instructions)
            {
                yield return code;
                if (!done && code.Calls(clamp))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, boost);
                    done = true;
                }
            }
            if (!done)
                throw new InvalidOperationException("Crop.harvest no longer clamps its quality roll; quality boost not applied.");
        }
    }
}
