using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>What Clint takes to crack a geode, at his anvil and by mail (MailSend.cs): the Geode price option, or nothing with Free
    /// shopping. The 25g is a fixed number inside the geode menu, not a shop price.</summary>
    internal sealed partial class ItemsModule
    {
        private const string PatchGeodeCost = "items.patch.geodecost";
        private const string GeodePrice = "items.geodeprice";
        private const int GeodeCost = 25;
        private const int GeodePriceStep = 5;

        /// <summary>Whether Free shopping is on for this player (it's the host's option).</summary>
        internal static bool FreeShopping => On(FreeShop) && Ui.IsHost;

        private void PatchGeodePrice(Harmony harmony) => this.TryPatch(PatchGeodeCost, () =>
        {
            foreach (string name in new[] { nameof(GeodeMenu.startGeodeCrack), nameof(GeodeMenu.receiveLeftClick), nameof(GeodeMenu.performHoverAction) })
                harmony.Patch(Require(AccessTools.Method(typeof(GeodeMenu), name)), transpiler: new HarmonyMethod(typeof(ItemsModule), nameof(GeodeCost_Transpiler)));
            harmony.Patch(Require(AccessTools.Method(typeof(GeodeMenu), nameof(GeodeMenu.performHoverAction))), postfix: new HarmonyMethod(typeof(ItemsModule), nameof(GeodeText_Postfix)));
        });

        /// <summary>The price of cracking one geode now (the host's options, like Free shopping).</summary>
        internal static int CurrentGeodeCost()
            => FreeShopping ? 0 : Ui.IsHost ? Math.Clamp(Val(GeodePrice, GeodeCost / GeodePriceStep), 0, 20) * GeodePriceStep : GeodeCost;

        /// <summary>The menu's own text says 25g: show the price it really takes.</summary>
        private static void GeodeText_Postfix(GeodeMenu __instance)
        {
            int cost = CurrentGeodeCost();
            if (cost != GeodeCost && __instance.descriptionText is { } text)
                __instance.descriptionText = text.Replace(GeodeCost.ToString(), cost.ToString());
        }

        private static IEnumerable<CodeInstruction> GeodeCost_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            int found = 0;
            foreach (var step in code.Where(c => c.LoadsConstant(GeodeCost)))
            {
                step.opcode = OpCodes.Call;
                step.operand = AccessTools.Method(typeof(ItemsModule), nameof(CurrentGeodeCost));
                found++;
            }
            if (found == 0)
                throw new InvalidOperationException("The geode price wasn't found.");
            return code;
        }
    }
}
