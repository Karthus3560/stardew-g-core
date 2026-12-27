using System;
using System.Collections.Generic;
using System.Linq;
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
    /// <summary>Items page: item spawner, free shopping, sell prices, backpack, endless seeds/bait and geodes (ItemsGeodes.cs).</summary>
    internal sealed partial class ItemsModule : FeatureModule
    {
        // settings keys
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
        public override bool TopTab => true;
        public override string Name => "Items, Chests & Machines";
        public override string Icon => Mod.Icons.ContainsKey("tabitems") ? "tabitems" : "chest";

        /************ patches ************/

        public override void Patch(Harmony harmony)
        {
            this.PatchBackpack(harmony);
            this.PatchPackView(harmony);
            this.PatchGeodePrice(harmony);
            this.TryPatch("items.patch.petSpacing", () => TrinketSpacing.Install(harmony));
            this.TryPatch("items.patch.extraRings", () => ExtraRings.Install(harmony, Mod.Helper));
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
                harmony.Patch(
                    Require(AccessTools.DeclaredMethod(typeof(IndoorPot), nameof(IndoorPot.performObjectDropInAction))),
                    postfix: new HarmonyMethod(typeof(ItemsModule), nameof(PotPlant_Postfix)));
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

        /// <summary>Seeds never run out: planting this one, by hand or with a dragged box, doesn't use it up.</summary>
        internal static bool KeepsSeed(Item? item) => On(Endless) && item?.Category == SObject.SeedsCategory;

        private static void PlaceItem_Prefix(SObject item)
        {
            placingSeed = false;
            Guard(instance, PatchSeeds, () => placingSeed = KeepsSeed(item));
        }

        /// <summary>Garden pots take the seed themselves; the game then asks this flag whether to use one up.</summary>
        private static void PotPlant_Postfix(Item dropInItem, bool probe, Farmer who, bool __result)
        {
            if (!probe && __result && who?.IsLocalPlayer == true)
                Guard(instance, PatchSeeds, () => who.ignoreItemConsumptionThisFrame |= KeepsSeed(dropInItem));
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
            if (ticks % 30 == 0 && Context.IsPlayerFree && !Game1.player.UsingTool)
            {
                FitRows();
                TellRowsStay();
            }
            if (ticks % 15 == 0 && Context.IsPlayerFree && this.IsPatched("items.patch.extraRings"))
            {
                ExtraRings.MoveRingsIfOn();
                ExtraRings.ReturnDisabled(Game1.player);
            }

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
            Game1.showGlobalMessage(Tr.F($"Backpack upgraded to {player.MaxItems} slots."));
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

            yield return new HeaderOption("Money");
            yield return Toggle(FreeShop, "Free shopping",
                "Everything in shops costs nothing, including items that normally cost other items, Marnie's animals and Clint's geode cracking.",
                "shop buy price free store", hostOnly: true, icon: "pricetag");
            yield return Slider(SellMult, "Sell price multiplier", 1, 40, 4, v => v == 4 ? "Normal" : $"x{v / 4f:0.##}",
                "Multiply what items sell for in shops and the shipping bin.",
                "sell price money ship multiplier", hostOnly: true, icon: "money", available: () => this.IsPatched(PatchSell));

            yield return new HeaderOption("Backpack");
            yield return new ActionsOption("items.backpack", "Bigger backpack",
                new Act(() => CanUpgradeBackpack ? "Upgrade to 36 slots" : "Already full size", UpgradeBackpack, () => CanUpgradeBackpack, "coin"))
            {
                Description = "Unlock all three rows of backpack slots right away.",
                Keywords = "inventory backpack slots space",
                Icon = "backpack",
            };
            yield return this.BigPackRow();
            yield return this.PackSizeRow();
            yield return PackToolsRow();
            yield return new HeaderOption("Rings");
            yield return new ToggleOption(ExtraRings.PanelKey, "Farmer panel", () => S.Get(ExtraRings.PanelKey, 1) != 0, v => S.Set(ExtraRings.PanelKey, v ? 1 : 0))
            {
                Description = "Shows your farmer, all ring slots, clothes, trinkets and farm details together under the backpack. It moves down when a mod shows more backpack rows. Off, or when the screen has no room for it: the inventory page keeps its normal look, and your extra ring and trinket slots sit in a small box beside it.",
                Keywords = "inventory page portrait layout equipment backpack rows",
                Icon = "farmerpanel",
                Available = () => ExtraRings.PanelReady,
                ParentOn = () => !ExtraRings.OtherRings,
                ParentOffReason = "Wear More Rings is installed: use its slots",
            };
            yield return new ToggleOption(ExtraRings.EnabledKey, "Extra rings",
                () => On(ExtraRings.EnabledKey), v => Set(ExtraRings.EnabledKey, v))
            {
                Description = "Show extra ring slots on the inventory page. Turning this off returns the rings to your backpack. If full, click the tinted slots to collect them.",
                Keywords = "equipment jewelry jewellery inventory slots fused",
                Icon = "extrarings",
                ParentOn = () => !ExtraRings.OtherRings,
                ParentOffReason = "Wear More Rings is installed: use its slots",
                Available = () => this.IsPatched("items.patch.extraRings"),
            };
            yield return new ChoiceOption(ExtraRings.CountKey, "Extra ring slots", new[] { "+2 rings", "+4 rings", "+6 rings", "+8 rings", "+10 rings", "+12 rings", "+14 rings", "+16 rings", "+18 rings" },
                () => ExtraRings.SlotChoice(S), v => Set(ExtraRings.CountKey, (v + 1) * 2))
            {
                Description = "How many extra ring slots you get, from 2 up to 18 (20 rings with the original two). The first four sit in the farmer panel, the others in a box beside the menu. Rings from removed slots return to your backpack.",
                Keywords = "equipment jewelry jewellery inventory fused count",
                Icon = "ringslots",
                ParentOn = () => !ExtraRings.OtherRings,
                ParentOffReason = "Wear More Rings is installed: use its slots",
                Available = () => this.IsPatched("items.patch.extraRings") && On(ExtraRings.EnabledKey),
            };
            if (ExtraRings.CanMoveRings)
                yield return new ActionsOption("items.moverings", "Rings from Wear More Rings", new Act(() => "Move them over", () => ExtraRings.MoveRings(), () => ExtraRings.CanMoveRings))
                {
                    Description = "Wear More Rings left your rings packed inside one ring in your left slot. This takes them out: two go to your normal slots, the others to your extra slots or back to your backpack. With Extra rings on, it happens by itself.",
                    Keywords = "wear more rings move over import",
                    Icon = "ringsmove",
                };
            yield return new HeaderOption("Trinkets");
            var secondTrinket = Toggle(ExtraRings.TrinketKey, "Second trinket",
                "Wear two trinkets after unlocking Combat Mastery. Turning this off returns the second trinket to your backpack.",
                "equipment mastery accessory frog fairy parrot", icon: "secondtrinket", available: () => ExtraRings.PanelReady);
            secondTrinket.ParentOn = () => !ExtraRings.OtherRings;
            secondTrinket.ParentOffReason = "Wear More Rings is installed: use its slots";
            yield return secondTrinket;
            yield return new HeaderOption("Supplies & geodes");
            yield return Toggle(Endless, "Seeds, bait and tackle never run out",
                "Planting a seed keeps it in your hand, and fishing never uses up bait or wears out tackle.",
                "infinite seeds bait tackle endless", icon: "seedbag", available: () => this.IsPatched(PatchSeeds) || this.IsPatched(PatchBait));

            foreach (var row in this.GeodeRows())
                yield return row;
        }
    }
}
