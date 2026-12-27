using System;
using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Inventories;
using StardewValley.Menus;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Farm page: crops, harvest, sprinklers, quality and buildings (animals have their own page, <see cref="AnimalsModule"/>). The heavy lifting lives in <see cref="FarmActions"/>.</summary>
    internal sealed partial class FarmModule : FeatureModule
    {
        private const string GrowEverywhere = "farm.grow.everywhere";
        private const string GrowRadius = "farm.grow.radius";
        private const string SeasonProof = "farm.seasonproof";
        private const string AutoHarvest = "farm.autoharvest";
        private const string SprinklerBonus = "farm.sprinkler";
        private const string InstantBuild = "farm.instantbuild";
        internal const string Quality = "farm.quality";
        internal const string FruitQuality = "farm.fruitquality";
        private const string CraftFromChests = "farm.craftchests";
        private const string NoCrows = "farm.nocrows";
        private const string AnySeason = "farm.anyseason";
        private const string InstantTools = "farm.instanttools";

        private static FarmModule instance = null!;

        /// <summary>Above zero while the game runs a crop's day update (so the season check can be softened only there).</summary>
        private static int seasonScope;

        public override string Id => "farm";
        public override bool TopTab => true;
        public override string Name => "Farm";
        public override string Icon => "parsnip";

        public FarmModule()
        {
            instance = this;
        }

        /************ patches ************/

        public override void Patch(Harmony harmony)
        {
            this.PatchBushes(harmony);
            this.PatchMoss(harmony);
            var scopePrefix = new HarmonyMethod(typeof(FarmModule), nameof(SeasonScope_Prefix));
            var scopeFinalizer = new HarmonyMethod(typeof(FarmModule), nameof(SeasonScope_Finalizer));
            this.TryPatch(SeasonProof, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(Crop), nameof(Crop.IsInSeason), new[] { typeof(GameLocation) }),
                    postfix: new HarmonyMethod(typeof(FarmModule), nameof(IsInSeason_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(HoeDirt), nameof(HoeDirt.dayUpdate)), prefix: scopePrefix, finalizer: scopeFinalizer);
                harmony.Patch(AccessTools.Method(typeof(HoeDirt), nameof(HoeDirt.seasonUpdate)), prefix: scopePrefix, finalizer: scopeFinalizer);
                harmony.Patch(AccessTools.Method(typeof(Crop), nameof(Crop.newDay)), prefix: scopePrefix, finalizer: scopeFinalizer);
            });
            // the game's own "greenhouse rule": seeds may be planted and keep growing whatever the season (modded crops too)
            this.TryPatch(AnySeason, () => harmony.Patch(
                AccessTools.Method(typeof(GameLocation), nameof(GameLocation.SeedsIgnoreSeasonsHere)),
                postfix: new HarmonyMethod(typeof(FarmModule), nameof(SeedsIgnoreSeasons_Postfix))));
            this.TryPatch(SprinklerBonus, () => harmony.Patch(
                AccessTools.Method(typeof(SObject), nameof(SObject.GetModifiedRadiusForSprinkler)),
                postfix: new HarmonyMethod(typeof(FarmModule), nameof(SprinklerRadius_Postfix))));
            this.TryPatch(Quality, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(Crop), nameof(Crop.harvest)),
                    transpiler: new HarmonyMethod(typeof(FarmQuality), nameof(FarmQuality.Harvest_Transpiler)));
                harmony.Patch(AccessTools.Method(typeof(GameLocation), nameof(GameLocation.GetHarvestSpawnedObjectQuality)),
                    postfix: new HarmonyMethod(typeof(FarmModule), nameof(ForageQuality_Postfix)));
            });
            this.TryPatch(CraftFromChests, () => harmony.Patch(
                AccessTools.Constructor(typeof(CraftingPage), new[] { typeof(int), typeof(int), typeof(int), typeof(int), typeof(bool), typeof(bool), typeof(List<IInventory>) }),
                prefix: new HarmonyMethod(typeof(FarmModule), nameof(CraftingPage_Prefix))));
            this.PatchFruit(harmony);
            PatchPlanting(this, harmony);
            this.TryPatch(NoCrows, () => harmony.Patch(
                AccessTools.Method(typeof(Farm), nameof(Farm.addCrows)),
                prefix: new HarmonyMethod(typeof(FarmModule), nameof(AddCrows_Prefix))));
        }

        private static void CraftingPage_Prefix(bool standaloneMenu, ref List<IInventory> materialContainers)
        {
            if (!On(CraftFromChests) || !Context.IsWorldReady || !Context.IsMainPlayer)
                return;
            var containers = materialContainers;
            Guard(instance, CraftFromChests, () => containers = FarmActions.WithFarmChests(containers, standaloneMenu ? Game1.currentLocation : null));
            materialContainers = containers;
        }

        private static bool AddCrows_Prefix()
            => !(On(NoCrows) && instance.IsPatched(NoCrows));

        private static void SeasonScope_Prefix() => seasonScope++;

        private static void SeasonScope_Finalizer() => seasonScope = Math.Max(0, seasonScope - 1);

        private static void IsInSeason_Postfix(Crop __instance, ref bool __result)
        {
            if (__result || seasonScope <= 0 || !On(SeasonProof))
                return;
            var crop = __instance;
            bool keep = false;
            Guard(instance, SeasonProof, () => keep = !crop.dead.Value);
            if (keep)
                __result = true;
        }

        private static void SeedsIgnoreSeasons_Postfix(ref bool __result)
        {
            if (!__result && On(AnySeason) && Ui.IsHost)
                __result = true;
        }

        private static void SprinklerRadius_Postfix(ref int __result)
        {
            if (__result < 0)
                return;
            int bonus = Val(SprinklerBonus);
            if (bonus > 0)
                __result += bonus;
        }

        /// <summary>Called from the patched <see cref="Crop.harvest"/> right after the game rolls the crop's quality.</summary>
        public static int BoostCropQuality(int quality, Crop crop)
        {
            int step = Val(Quality);
            if (step <= 0)
                return quality;
            int result = quality;
            Guard(instance, Quality, () =>
            {
                var data = crop.GetData();
                result = FarmQuality.Boost(quality, step, Game1.random, data?.HarvestMinQuality ?? 0, data?.HarvestMaxQuality ?? SObject.bestQuality);
            });
            return result;
        }

        /// <summary>"Fruit tree quality": each new fruit gets the same extra rolls as Better quality, on top of the tree's age-based quality.</summary>
        private static void TryAddFruit_Postfix(FruitTree __instance, bool __result)
        {
            int step = Val(FruitQuality);
            if (!__result || step <= 0 || !Context.IsMainPlayer)
                return;
            Guard(instance, FruitQuality, () =>
            {
                var fruit = __instance.fruit;
                if (fruit.Count > 0 && fruit[fruit.Count - 1] is SObject item)
                    item.Quality = FarmQuality.Boost(item.Quality, step, Game1.random, 0, SObject.bestQuality);
            });
        }

        private static void ForageQuality_Postfix(bool isForage, Vector2 tile, ref int __result)
        {
            int step = Val(Quality);
            if (!isForage || step <= 0)
                return;
            int quality = __result;
            Guard(instance, Quality, () =>
            {
                // seeded by day and tile like the game's own roll, so the same forage always gives the same answer
                var random = Utility.CreateDaySaveRandom(tile.X * 31f + 7f, tile.Y * 977f, 4711.0);
                quality = FarmQuality.Boost(quality, step, random, 0, SObject.bestQuality);
            });
            __result = quality;
        }

        /************ hooks ************/

        public override void Update(uint ticks)
        {
            if (ticks % 60 != 0)
                return;
            this.SyncFruitHooks();
            if (On(InstantTools))
                FinishToolUpgrade(Game1.player);
            if (!Context.IsMainPlayer)
                return;
            if (On(InstantBuild) && Game1.activeClickableMenu == null && !Game1.eventUp)
                FarmActions.FinishConstruction(quiet: true);
        }

        public override void DayStarted()
        {
            if (!Context.IsMainPlayer)
                return;

            try
            {
                this.RegrowBushes();
            }
            catch (Exception ex)
            {
                Monitor.Log($"Bushes: morning regrow failed.\n{ex}", LogLevel.Warn);
            }
            try
            {
                this.FruitDayStarted();
            }
            catch (Exception ex)
            {
                Monitor.Log($"Fruit trees & cave: morning update failed.\n{ex}", LogLevel.Warn);
            }
            if (On(AutoHarvest))
                FarmActions.AutoHarvest();
        }

        /// <summary>Clint finishes the tool he's working on right away and it goes straight into your backpack (the same hand-over the game does at his counter),
        /// so it also works from the remote shop on the Shops page.</summary>
        private static void FinishToolUpgrade(Farmer? player)
        {
            if (player?.toolBeingUpgraded.Value is not { } tool || !player.IsLocalPlayer)
                return;
            if (player.daysLeftForToolUpgrade.Value > 0)
                player.daysLeftForToolUpgrade.Value = 0;
            if (Game1.activeClickableMenu != null || Game1.eventUp || !Context.IsPlayerFree)
                return; // hand it over once the shop is closed
            if (player.freeSpotsInInventory() <= 0 && tool is not GenericTool)
            {
                if (!player.hasReceivedToolUpgradeMessageYet)
                {
                    player.hasReceivedToolUpgradeMessageYet = true;
                    Game1.showRedMessage(Tr.F($"Your {tool.DisplayName} is ready: make room in your backpack to take it."));
                }
                return;
            }
            player.toolBeingUpgraded.Value = null;
            player.hasReceivedToolUpgradeMessageYet = false;
            player.holdUpItemThenMessage(tool);
            if (tool is GenericTool)
                tool.actionWhenClaimed();
            else
                player.addItemToInventoryBool(tool);
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            yield return new HeaderOption("Growth");
            yield return new ActionsOption("farm.grow", "Grow everything", Do("Grow now", () =>
            {
                int n = FarmActions.GrowAll(On(GrowEverywhere));
                FarmActions.Notify(n > 0 ? Tr.F($"{n} crops, trees and bushes are ready to harvest.") : Tr.T("Nothing left to grow."));
            }, "leafrustle"))
            {
                Description = "Every crop, fruit tree and planted bush becomes ready to harvest, in the ground and in garden pots or modded planters. Fruit trees fill up with fruit, and tea and modded bushes (Cornucopia and the like) grow up and bloom when in season. Wild berry bushes are left alone.",
                Keywords = "instant grow crops fruit trees ripe tea bush pot planter cornucopia",
                HostOnly = true,
                Icon = "sprout",
            };
            yield return new ToggleOption("farm.grow.crops", "Grow: crops", () => Val("farm.grow.crops", 1) != 0, v => Set("farm.grow.crops", v))
            {
                Description = "Grow everything and Grow around me grow crops, in the ground and in garden pots. Turn off to grow only trees or bushes.",
                Keywords = "grow crops only choose type",
                HostOnly = true,
                Icon = "growcrops",
            };
            yield return new ToggleOption("farm.grow.fruittrees", "Grow: fruit trees", () => Val("farm.grow.fruittrees", 1) != 0, v => Set("farm.grow.fruittrees", v))
            {
                Description = "Grow everything and Grow around me grow fruit trees to full size and fill them with fruit when in season. Buttons only; Fruit sapling growth (Fruit trees & cave) speeds them up every night instead.",
                Keywords = "grow fruit trees only choose type",
                HostOnly = true,
                Icon = "growfruit",
            };
            yield return new ToggleOption("farm.grow.bushes", "Grow: bushes and planters", () => Val("farm.grow.bushes", 1) != 0, v => Set("farm.grow.bushes", v))
            {
                Description = "Grow everything and Grow around me grow tea bushes and modded bushes (Cornucopia and the like), in the ground and in garden pots or planters. Wild berry bushes are never touched.",
                Keywords = "grow tea bush planter pot cornucopia only choose type",
                HostOnly = true,
                Icon = "bushgrow",
            };
            yield return new ToggleOption("farm.grow.trees", "Grow: wild trees too", () => Val("farm.grow.trees", 1) != 0, v => Set("farm.grow.trees", v))
            {
                Description = "Grow everything, Grow around me and the growth aura also grow wild trees (oak, maple, pine, mahogany, mushroom, palm and modded trees) from seed or sapling to full size.",
                Keywords = "trees oak maple pine mahogany sapling seed wild grow forest",
                HostOnly = true,
                Icon = "falltree",
            };
            yield return Toggle(GrowEverywhere, "Grow: every location", "Grow everything also reaches crops and trees outside the farm (island, pots in town, sheds).",
                "all locations island", hostOnly: true, icon: "teleport");
            yield return new ActionsOption("farm.grow.near", "Grow around me", Do("Grow here", () =>
            {
                int n = FarmActions.GrowAround(Game1.player.Tile, Val(GrowRadius, 8));
                FarmActions.Notify(n > 0 ? Tr.F($"{n} plants grown around you.") : Tr.T("Nothing to grow nearby."));
            }, "leafrustle"))
            {
                Description = "Only the plants within the radius below are grown. The Grow: switches above choose which kinds.",
                Keywords = "instant grow nearby radius",
                HostOnly = true,
                Icon = "leaf",
            };
            yield return Slider(GrowRadius, "Grow radius", 1, 30, 8, v => Tr.F($"{v} tiles"), Tr.T("How far 'Grow around me' reaches from where you stand."),
                "radius range", hostOnly: true, icon: "reach");
            yield return this.MossRow();

            yield return new HeaderOption("Crops");
            yield return Toggle(SeasonProof, "Crops survive seasons", "Crops stay alive when the season changes and keep growing out of season.",
                "season change wither die winter", hostOnly: true, icon: "season", available: () => this.IsPatched(SeasonProof));
            yield return Toggle(AnySeason, "Plant in any season", "Seeds can be planted in any season, outdoors too, like in the Greenhouse, and the crops keep growing through season changes. Fruit trees bear in every season too. Works for modded crops.",
                "plant seeds season winter out of season greenhouse modded crops", hostOnly: true, icon: "anyseason", available: () => this.IsPatched(AnySeason));
            foreach (var row in this.PlantingRows())
                yield return row;

            yield return new HeaderOption("Harvest & water");
            yield return Toggle(AutoHarvest, "Auto-harvest each morning", "Ripe crops and fruit on the farm and greenhouse go into your harvest chest every morning. Flowers stay for your bees.",
                "harvest chest automatic morning", hostOnly: true, icon: "chest");
            yield return new ActionsOption("farm.chest", "Harvest chest",
                Do("Mark nearby chest", () => FarmActions.Notify(FarmActions.MarkNearbyChest(Game1.player)), "dwop"),
                Do("Harvest now", () => FarmActions.Notify(FarmActions.AutoHarvest(quiet: true)), "harvest"))
            {
                DynamicLabel = () => Tr.T("Harvest chest: ") + FarmActions.DescribeHarvestChest(),
                Description = "Stand next to a chest and mark it. Without a mark, the chest closest to the farmhouse door is used.",
                Keywords = "chest storage mark auto harvest",
                HostOnly = true,
                Icon = "pin",
            };
            yield return Toggle(NoCrows, "Scarecrow aura", "Crows never eat crops on the farm, even without scarecrows.",
                "crows scarecrow protect crops", hostOnly: true, icon: "scarecrow", available: () => this.IsPatched(NoCrows));
            yield return Slider(SprinklerBonus, "Bigger sprinklers", 0, 10, 0, v => v == 0 ? Tr.T("Normal") : Tr.F($"+{v} tiles"), Tr.T("Every sprinkler waters this many extra tiles in each direction."),
                "sprinkler range radius water", hostOnly: true, icon: "sprinkler", available: () => this.IsPatched(SprinklerBonus));

            yield return Slider(Quality, "Better quality", 0, FarmQuality.Steps.Length - 1, 0, v => FarmQuality.Steps[Math.Clamp(v, 0, FarmQuality.Steps.Length - 1)],
                "Harvested crops and picked-up forage are more likely to come out silver, gold or iridium. Never guaranteed: even the top step still gives plenty of normal items.",
                "quality silver gold iridium star crops forage harvest", icon: "iridium", available: () => this.IsPatched(Quality));
            yield return UnderFruit(Slider(FruitQuality, "Fruit tree quality", 0, FarmQuality.Steps.Length - 1, 0, v => FarmQuality.Steps[Math.Clamp(v, 0, FarmQuality.Steps.Length - 1)],
                "New fruit on fruit trees gets extra chances to come out silver, gold or iridium, on top of the quality the tree's age already gives. Never guaranteed, like Better quality.",
                "fruit tree quality silver gold iridium chance", hostOnly: true, icon: "fruitquality"));

            foreach (var row in this.FruitRows())
                yield return row;
            foreach (var row in this.BushRows())
                yield return row;

            yield return new HeaderOption("Buildings");
            yield return Toggle(CraftFromChests, "Craft from farm chests", "Crafting and cooking also use materials from every chest on the farm and inside farm buildings (farmhouse, cabins, coops, barns, sheds, greenhouse). A Workbench or kitchen anywhere else also uses every chest in the same place.",
                "crafting cooking chests materials ingredients fridge", hostOnly: true, icon: "chestcraft", available: () => this.IsPatched(CraftFromChests));
            foreach (var row in BetterCraftingNote.Rows(CraftFromChests, "Better Crafting is in charge: it picks the chests."))
                yield return row;
            yield return Toggle(InstantBuild, "Instant construction", "Anything Robin builds or upgrades is finished as soon as you order it (farmhouse upgrades finish once you step outside).",
                "robin build upgrade instant", hostOnly: true, icon: "logo_cottage");
            yield return new ActionsOption("farm.build", "Finish construction", Do("Finish now", () => FarmActions.Notify(FarmActions.FinishConstruction(quiet: false)), "axchop"))
            {
                Description = "Buildings under construction or upgrade, and your farmhouse upgrade, are completed right away.",
                Keywords = "robin build upgrade house construction instant",
                HostOnly = true,
                Icon = "hammer",
            };
            yield return Toggle(InstantTools, "Instant tool upgrades", "Tools you leave with Clint are upgraded right away: pay, close the shop, and the tool is back in your backpack (also from the Shops page).",
                "clint blacksmith tool upgrade instant copper steel gold iridium", icon: "toolupgrade");
        }
    }
}
