using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Tools;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Fishing extras for people who fish by hand: how fast the catch meter fills and drains, rod-based quality,
    /// and bait and tackle that refill themselves from the backpack.</summary>
    internal sealed partial class FishingModule
    {
        private const string RatePatch = "fishing.ratepatch";
        private const string QualityPatch = "fishing.qualitypatch";

        /// <summary>Catch meter fill speed in 25% steps (4 = normal).</summary>
        private const string KeyGain = "fishing.gain";
        /// <summary>Catch meter drain speed in 25% steps (4 = normal, 0 = never drains).</summary>
        private const string KeyDrain = "fishing.drain";
        /// <summary>0 = the game's quality, 1 = better rods give better odds.</summary>
        private const string KeyQuality = "fishing.quality";
        private const string KeyAutoBait = "fishing.autobait";

        private static readonly string[] QualityModes = { "Normal", "Better with better rods" };

        /// <summary>Chance (percent) of one quality step up, by rod upgrade level: bamboo, training, fiberglass, iridium, advanced iridium.</summary>
        private static readonly int[] QualityChance = { 10, 5, 20, 35, 50 };

        private static int GainPercent => 25 * Math.Clamp(Val(KeyGain, 4), 1, 16);
        private static int DrainPercent => 25 * Math.Clamp(Val(KeyDrain, 4), 0, 16);

        private void PatchExtras(Harmony harmony)
        {
            this.TryPatch(RatePatch, () => harmony.Patch(AccessTools.Method(typeof(BobberBar), nameof(BobberBar.update)),
                prefix: new HarmonyMethod(typeof(FishingModule), nameof(Rate_Prefix)),
                postfix: new HarmonyMethod(typeof(FishingModule), nameof(Rate_Postfix))));
            this.TryPatch(QualityPatch, () =>
            {
                var ctor = AccessTools.Constructor(typeof(BobberBar), new[] { typeof(string), typeof(float), typeof(bool), typeof(List<string>), typeof(string), typeof(bool), typeof(string), typeof(bool) })
                    ?? throw new InvalidOperationException("BobberBar constructor not found.");
                harmony.Patch(ctor, postfix: new HarmonyMethod(typeof(FishingModule), nameof(Quality_Postfix)));
            });
        }

        /************ catch meter speed ************/

        private static void Rate_Prefix(BobberBar __instance, out float __state)
        {
            __state = __instance.distanceFromCatching;
        }

        private static void Rate_Postfix(BobberBar __instance, float __state)
        {
            int gain = GainPercent, drain = DrainPercent;
            if (gain == 100 && drain == 100)
                return;
            Guard(instance, RatePatch, () =>
            {
                var bar = __instance;
                if (bar.fadeIn || bar.fadeOut || bar.handledFishResult || On(KeyInstantCatch))
                    return;
                float delta = bar.distanceFromCatching - __state;
                if (delta > 0f)
                    bar.distanceFromCatching = Math.Min(1f, __state + delta * gain / 100f);
                else if (delta < 0f)
                    bar.distanceFromCatching = Math.Max(0f, __state + delta * drain / 100f);
            });
        }

        /************ quality ************/

        private static void Quality_Postfix(BobberBar __instance)
        {
            if (Val(KeyQuality) != 1)
                return;
            Guard(instance, QualityPatch, () =>
            {
                int level = Game1.player?.CurrentTool is FishingRod rod ? Math.Clamp(rod.UpgradeLevel, 0, QualityChance.Length - 1) : 0;
                int chance = QualityChance[level];
                var random = Game1.random;
                // one roll for a step up, then a second at half the odds
                for (int roll = 0; roll < 2 && random.Next(100) < chance; roll++, chance /= 2)
                    __instance.fishQuality = __instance.fishQuality switch { 0 => 1, 1 => 2, _ => 4 };
            });
        }

        /************ bait and tackle ************/

        /// <summary>What was on the rod last time it was checked: bait id, then one tackle id per slot.</summary>
        private static readonly Dictionary<int, string> lastAttached = new();

        private static void RefillRod()
        {
            if (Game1.player?.CurrentTool is not FishingRod rod || rod.inUse() || rod.isFishing || Game1.activeClickableMenu != null)
                return;
            var player = Game1.player;
            for (int slot = 0; slot < rod.AttachmentSlotsCount; slot++)
            {
                var current = rod.attachments[slot];
                if (current != null)
                {
                    lastAttached[slot] = current.QualifiedItemId;
                    continue;
                }
                // bait: the same kind if you still carry it, otherwise any bait; tackle: only the same kind (it's a choice)
                Item? pick = null;
                if (lastAttached.TryGetValue(slot, out string? id))
                    pick = player.Items.FirstOrDefault(i => i is SObject o && o.QualifiedItemId == id && Fits(rod, o, slot));
                if (pick == null && slot == 0)
                    pick = player.Items.FirstOrDefault(i => i is SObject o && o.Category == SObject.baitCategory && Fits(rod, o, slot));
                if (pick is not SObject item)
                    continue;
                player.removeItemFromInventory(item);
                rod.attachments[slot] = item;
                lastAttached[slot] = item.QualifiedItemId;
                Game1.playSound("button1");
                Game1.addHUDMessage(new HUDMessage(Tr.F($"{item.DisplayName} put on your rod.")) { noIcon = true });
            }
        }

        private static bool Fits(FishingRod rod, SObject o, int slot)
            => (slot == 0 ? o.Category == SObject.baitCategory : o.Category == SObject.tackleCategory) && rod.canThisBeAttached(o);

        /************ rows ************/

        private IEnumerable<MenuOption> RateRows()
        {
            yield return Slider(KeyGain, "Catch meter fill speed", 1, 16, 4, v => v == 4 ? "Normal" : $"{v * 25}%",
                "How fast the catch meter fills while the fish is inside your green bar. For fishing by hand: raise it to land fish sooner.",
                "gain fill progress catch meter rate manual", icon: "catchmeter", available: () => this.IsPatched(RatePatch));
            yield return Slider(KeyDrain, "Catch meter drain speed", 0, 16, 4, v => v == 4 ? "Normal" : v == 0 ? "Never drains" : $"{v * 25}%",
                "How fast the catch meter empties while the fish is outside your green bar. Lower it to forgive slips.",
                "drain lose escape progress catch meter rate manual", icon: "catchmeter", available: () => this.IsPatched(RatePatch));
        }

        private IEnumerable<MenuOption> CatchRows()
        {
            yield return new ChoiceOption(KeyQuality, "Fish quality", QualityModes, () => Math.Clamp(Val(KeyQuality), 0, QualityModes.Length - 1), v => Set(KeyQuality, v))
            {
                Description = "Better with better rods: each catch gets a chance to go up a quality step (and a smaller chance for a second step). Bamboo 10%, training 5%, fiberglass 20%, iridium 35%, advanced iridium 50%. Perfect catches still add their own bonus.",
                Keywords = "fish quality silver gold iridium rod chance odds",
                Icon = "fishquality",
                Available = () => this.IsPatched(QualityPatch),
            };
            yield return Toggle(KeyAutoBait, "Refill bait and tackle", "When your rod's bait runs out, more is put on from your backpack (the same kind if you have it, otherwise any bait). Broken tackle is replaced with the same kind if you carry one.",
                "bait tackle refill automatic attach rod", icon: "baitrefill");
        }
    }
}
