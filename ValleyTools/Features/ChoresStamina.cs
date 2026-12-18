using System;
using HarmonyLib;
using StardewValley;
using StardewValley.Tools;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Tool energy cost: what every tool use takes is multiplied, from nothing up to ten times.</summary>
    internal sealed partial class ChoresModule
    {
        private const string StaminaKey = "tools.stamina";
        private const int StaminaNormal = 4;
        private static readonly float[] StaminaSteps = { 0f, 0.25f, 0.5f, 0.75f, 1f, 1.5f, 2f, 3f, 4f, 5f, 6f, 7f, 8f, 9f, 10f };

        private static float StaminaFactor => StaminaSteps[Math.Clamp(Val(StaminaKey, StaminaNormal), 0, StaminaSteps.Length - 1)];

        /// <summary>How deep we are in tool calls: chain chop and the like use a tool from inside a swing, and only the outer swing may scale the cost.</summary>
        private static int staminaDepth;

        private void PatchStamina(Harmony harmony)
        {
            this.TryPatch(StaminaKey, () =>
            {
                foreach (var type in new[] { typeof(Hoe), typeof(Pickaxe), typeof(Axe), typeof(WateringCan), typeof(FishingRod), typeof(MilkPail), typeof(Shears) })
                {
                    harmony.Patch(AccessTools.DeclaredMethod(type, nameof(Tool.DoFunction)) ?? throw new InvalidOperationException($"{type.Name}.DoFunction not found."),
                        prefix: new HarmonyMethod(typeof(StaminaPatches), nameof(StaminaPatches.Stamina_Prefix)) { priority = Priority.First },
                        finalizer: new HarmonyMethod(typeof(StaminaPatches), nameof(StaminaPatches.Stamina_Finalizer)));
                }
            });
        }

        /// <summary>In a class of its own: Harmony shares __state between patches from one class, and the wasted-swings patch keeps another type there.</summary>
        private static class StaminaPatches
        {
            public static void Stamina_Prefix(Farmer who, out float __state)
            {
                staminaDepth++;
                __state = who?.Stamina ?? 0f;
            }

            public static void Stamina_Finalizer(Farmer who, float __state)
            {
                staminaDepth = Math.Max(0, staminaDepth - 1);
                if (staminaDepth > 0 || who == null || !who.IsLocalPlayer || StaminaFactor == 1f)
                    return;
                float cost = __state - who.Stamina;
                if (cost > 0f)
                    who.Stamina = __state - cost * StaminaFactor;
            }
        }

        private static MenuOption StaminaRow()
            => Slider(StaminaKey, "Tool energy cost", 0, StaminaSteps.Length - 1, StaminaNormal, v => v switch
                {
                    0 => "Free",
                    StaminaNormal => "Normal",
                    _ => $"x{StaminaSteps[Math.Clamp(v, 0, StaminaSteps.Length - 1)]:0.##}",
                },
                "How much energy each tool use takes: the hoe, pickaxe, axe, watering can, fishing rod, milk pail and shears. Lower it for an easier day, or raise it up to x10 for a challenge.",
                "tool stamina energy cost multiplier lower higher harder easier", icon: "toolstamina", available: () => instance.IsPatched(StaminaKey));
    }
}
