using System;
using System.Collections.Generic;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;
using StardewValley.Tools;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Items page: item spawner, instant machines, free shopping, sell prices, backpack, endless seeds/bait and geodes (ItemsGeodes.cs).</summary>
    internal sealed partial class ItemsModule : FeatureModule
    {
        // settings keys
        private const string InstantMachines = "items.instantmachines";
        private const string FreeShop = "items.freeshop";
        private const string SellMult = "items.sellmult";
        private const string Endless = "items.endless";

        // patch keys
        private const string PatchSell = "items.patch.sell";
        private const string PatchSeeds = "items.patch.seeds";
        private const string PatchBait = "items.patch.bait";

        private static ItemsModule instance = null!;

        /// <summary>Set while the game places a seed from the hand, so the stack isn't reduced.</summary>
        private static bool placingSeed;

        /// <summary>The shop stock we already made free (one pass per stock list, so later buy-back entries keep their price).</summary>
        private object? freeStock;

        public ItemsModule()
        {
            instance = this;
        }

        public override string Id => "items";
        public override string Name => "Items";
        public override string Icon => "chest";

        /************ patches ************/

        public override void Patch(Harmony harmony)
        {
            this.TryPatch(PatchSell, () => harmony.Patch(
                Require(AccessTools.Method(typeof(SObject), nameof(SObject.sellToStorePrice))),
                postfix: new HarmonyMethod(typeof(ItemsModule), nameof(SellPrice_Postfix))));

            this.TryPatch(PatchSeeds, () =>
            {
                harmony.Patch(
                    Require(AccessTools.Method(typeof(Utility), nameof(Utility.tryToPlaceItem))),
                    prefix: new HarmonyMethod(typeof(ItemsModule), nameof(PlaceItem_Prefix)),
                    finalizer: new HarmonyMethod(typeof(ItemsModule), nameof(PlaceItem_Finalizer)));
                harmony.Patch(
                    Require(AccessTools.Method(typeof(Farmer), nameof(Farmer.reduceActiveItemByOne))),
                    prefix: new HarmonyMethod(typeof(ItemsModule), nameof(ReduceActive_Prefix)));
            });

            this.TryPatch(PatchBait, () => harmony.Patch(
                Require(AccessTools.Method(typeof(FishingRod), "doDoneFishing")),
                prefix: new HarmonyMethod(typeof(ItemsModule), nameof(DoneFishing_Prefix))));

            this.PatchGeodes(harmony);
        }

        private static System.Reflection.MethodBase Require(System.Reflection.MethodBase? method)
            => method ?? throw new InvalidOperationException("Game method not found.");

        private static void SellPrice_Postfix(ref int __result)
        {
            if (__result <= 0)
                return;
            int result = __result;
            Guard(instance, PatchSell, () =>
            {
                int quarters = Val(SellMult, 4);
                if (quarters != 4 && quarters > 0 && Ui.IsHost)
                    result = (int)Math.Clamp(Math.Round(result * quarters / 4.0), 1, int.MaxValue);
            });
            __result = result;
        }

        private static void PlaceItem_Prefix(SObject item)
        {
            placingSeed = false;
            Guard(instance, PatchSeeds, () => placingSeed = On(Endless) && item?.Category == SObject.SeedsCategory);
        }

        private static void PlaceItem_Finalizer()
        {
            placingSeed = false;
        }

        private static bool ReduceActive_Prefix(Farmer __instance)
        {
            bool skip = false;
            Guard(instance, PatchSeeds, () => skip = placingSeed && __instance.IsLocalPlayer && On(Endless));
            return !skip;
        }

        private static void DoneFishing_Prefix(ref bool consumeBaitAndTackle)
        {
            bool keep = false;
            Guard(instance, PatchBait, () => keep = On(Endless));
            if (keep)
                consumeBaitAndTackle = false;
        }

        /************ ticks ************/

        public override void Update(uint ticks)
        {
            this.UpdateGeodeHold();

            // free shopping: zero the prices and trade costs of a shop once when it opens
            if (On(FreeShop) && Ui.IsHost && Game1.activeClickableMenu is ShopMenu shop && shop.itemPriceAndStock != null && !ReferenceEquals(shop.itemPriceAndStock, this.freeStock))
            {
                foreach (var stock in shop.itemPriceAndStock.Values)
                {
                    if (stock == null)
                        continue;
                    stock.Price = 0;
                    stock.TradeItem = null;
                    stock.TradeItemCount = null;
                }
                this.freeStock = shop.itemPriceAndStock;
            }
            else if (Game1.activeClickableMenu is not ShopMenu)
                this.freeStock = null;

            // instant machines (host owns machine timers)
            if (On(InstantMachines) && Context.IsMainPlayer)
            {
                if (ticks % 10 == 0 && Game1.currentLocation != null)
                    FinishMachines(Game1.currentLocation);
                if (ticks % 300 == 150)
                {
                    Utility.ForEachLocation(location =>
                    {
                        FinishMachines(location);
                        return true;
                    });
                }
            }
        }

        /// <summary>Make every working machine in a location ready to collect.</summary>
        private static void FinishMachines(GameLocation location)
        {
            foreach (var obj in location.objects.Values)
            {
                if (obj?.heldObject.Value == null || obj.readyForHarvest.Value || obj.QualifiedItemId == "(BC)165" || obj.IsSprinkler())
                    continue;

                if (obj is Cask cask)
                {
                    // casks age by days: finish at iridium quality
                    cask.heldObject.Value.Quality = SObject.bestQuality;
                    cask.daysToMature.Value = 0;
                }
                else if (obj.GetMachineData() == null || obj.MinutesUntilReady <= 0)
                    continue; // furniture holding a decoration, or something waiting for its own trigger

                obj.MinutesUntilReady = 0;
                obj.readyForHarvest.Value = true;
                obj.showNextIndex.Value = obj.GetMachineData()?.ShowNextIndexWhenReady ?? false;
                obj.onReadyForHarvest();
                if (obj.lightSource != null)
                {
                    location.removeLightSource(obj.lightSource.Id);
                    obj.lightSource = null;
                }
            }
        }

        /************ actions ************/

        private static void OpenSpawner()
        {
            if (!Context.IsWorldReady)
                return;
            Game1.activeClickableMenu = new ItemSpawnerMenu(Game1.activeClickableMenu);
        }

        private static bool CanUpgradeBackpack => Game1.player != null && Game1.player.MaxItems < Farmer.maxInventorySpace;

        private static void UpgradeBackpack()
        {
            var player = Game1.player;
            if (player == null || player.MaxItems >= Farmer.maxInventorySpace)
                return;
            player.increaseBackpackSize(Farmer.maxInventorySpace - player.MaxItems);
            Game1.showGlobalMessage($"Backpack upgraded to {player.MaxItems} slots.");
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            yield return new HeaderOption("Spawn");
            yield return new ActionsOption("items.spawner", "Item spawner", Do("Open spawner", OpenSpawner, "bigSelect"))
            {
                Description = "Browse every item in the game, then click one to put it in your backpack.",
                Keywords = "spawn give get item cheat",
                Icon = "spawner",
            };

            yield return new HeaderOption("Machines & money");
            yield return Toggle(InstantMachines, "Machines finish instantly",
                "Kegs, furnaces, casks and other machines are ready to collect right after you load them.",
                "keg furnace cask preserves jar artisan instant", hostOnly: true, icon: "keg");
            yield return Toggle(FreeShop, "Free shopping",
                "Everything in shops costs nothing, including items that normally cost other items.",
                "shop buy price free store", hostOnly: true, icon: "pricetag");
            yield return Slider(SellMult, "Sell price", 1, 40, 4, v => v == 4 ? "Normal" : $"x{v / 4f:0.##}",
                "Multiply what items sell for in shops and the shipping bin.",
                "sell price money ship multiplier", hostOnly: true, icon: "money", available: () => this.IsPatched(PatchSell));

            yield return new HeaderOption("Backpack & supplies");
            yield return new ActionsOption("items.backpack", "Bigger backpack",
                new Act(() => CanUpgradeBackpack ? "Upgrade to 36 slots" : "Already full size", UpgradeBackpack, () => CanUpgradeBackpack, "coin"))
            {
                Description = "Unlock all three rows of backpack slots right away.",
                Keywords = "inventory backpack slots space",
                Icon = "backpack",
            };
            yield return Toggle(Endless, "Seeds, bait and tackle never run out",
                "Planting a seed keeps it in your hand, and fishing never uses up bait or wears out tackle.",
                "infinite seeds bait tackle endless", icon: "seedbag", available: () => this.IsPatched(PatchSeeds) || this.IsPatched(PatchBait));

            foreach (var row in this.GeodeRows())
                yield return row;
        }
    }
}
