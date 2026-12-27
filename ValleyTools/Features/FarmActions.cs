using ValleyTools.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Locations;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>World actions behind the Farm page. Every loop skips broken entries instead of stopping.</summary>
    internal static partial class FarmActions
    {
        /// <summary>modData key set on the chest the player marked for auto-harvest (saved with the game).</summary>
        private const string ChestMark = "ValleyTools/HarvestChest";
        internal const string AnimalChestMark = "ValleyTools/AnimalChest";

        private static IMonitor Monitor => ModEntry.Instance.Monitor;

        public static void Notify(string text)
        {
            if (!string.IsNullOrEmpty(text))
                Game1.addHUDMessage(new HUDMessage(text) { noIcon = true });
        }

        /************ growing ************/

        /// <summary>Grow every crop and fruit tree on the farm (greenhouse and farm buildings included), or everywhere.</summary>
        public static int GrowAll(bool everywhere)
        {
            int count = 0;
            Utility.ForEachLocation(location =>
            {
                if (everywhere || IsFarmPlace(location))
                    count += GrowIn(location, null);
                return true;
            });
            return count;
        }

        public static int GrowAround(Vector2 center, int radius)
        {
            var location = Game1.currentLocation;
            if (location == null)
                return 0;
            int r2 = radius * radius + radius;
            return GrowIn(location, tile => (tile.X - center.X) * (tile.X - center.X) + (tile.Y - center.Y) * (tile.Y - center.Y) <= r2);
        }

        private static bool IsFarmPlace(GameLocation location)
        {
            if (location.IsFarm || location.IsGreenhouse)
                return true;
            var parent = location.ParentBuilding != null ? location.GetParentLocation() : null;
            return parent != null && (parent.IsFarm || parent.IsGreenhouse);
        }

        private static int GrowIn(GameLocation location, Func<Vector2, bool>? inRange)
        {
            int count = 0;
            try
            {
                foreach (var pair in location.terrainFeatures.Pairs.ToArray())
                {
                    if (inRange != null && !inRange(pair.Key))
                        continue;
                    try
                    {
                        if (pair.Value is HoeDirt dirt && GrowCrops && GrowCrop(dirt))
                            count++;
                        else if (pair.Value is FruitTree tree && GrowFruitTrees && GrowTree(tree))
                            count++;
                        else if (pair.Value is Tree wild && GrowWildTrees && GrowWild(wild))
                            count++;
                    }
                    catch (Exception ex)
                    {
                        Monitor.Log($"Skipped a plant at {location.NameOrUniqueName} {pair.Key}: {ex.Message}", LogLevel.Trace);
                    }
                }

                // tea bushes and modded bushes (Cornucopia and other Custom Bush packs) planted in the ground
                foreach (var feature in location.largeTerrainFeatures.ToArray())
                {
                    try
                    {
                        if (GrowBushes && feature is Bush bush && (inRange == null || inRange(bush.Tile)) && GrowBush(bush))
                            count++;
                    }
                    catch (Exception ex)
                    {
                        Monitor.Log($"Skipped a bush at {location.NameOrUniqueName}: {ex.Message}", LogLevel.Trace);
                    }
                }

                // garden pots and pot-like planters from other mods: their crop or bush
                foreach (var pair in location.objects.Pairs.ToArray())
                {
                    if (pair.Value is not IndoorPot pot || (inRange != null && !inRange(pair.Key)))
                        continue;
                    if (pot.hoeDirt.Value != null && GrowCrops && GrowCrop(pot.hoeDirt.Value))
                        count++;
                    if (pot.bush.Value != null && GrowBushes && GrowBush(pot.bush.Value))
                        count++;
                }
            }
            catch (Exception ex)
            {
                Monitor.Log($"Growing in {location.NameOrUniqueName} stopped early: {ex.Message}", LogLevel.Trace);
            }
            return count;
        }

        /// <summary>"Grow: wild trees too" (default on): oak, maple, pine, mahogany, mushroom, palm and modded trees grow up as well.</summary>
        internal static bool GrowWildTrees => ModEntry.Instance.Config.Cheats.Get("farm.grow.trees", 1) != 0;
        /// <summary>"Grow: crops" (default on): crops in the ground and in garden pots.</summary>
        internal static bool GrowCrops => ModEntry.Instance.Config.Cheats.Get("farm.grow.crops", 1) != 0;
        /// <summary>"Grow: fruit trees" (default on).</summary>
        internal static bool GrowFruitTrees => ModEntry.Instance.Config.Cheats.Get("farm.grow.fruittrees", 1) != 0;
        /// <summary>"Grow: bushes and planters" (default on): tea and modded bushes, in the ground and in pots.</summary>
        internal static bool GrowBushes => ModEntry.Instance.Config.Cheats.Get("farm.grow.bushes", 1) != 0;

        /// <summary>Grow a wild tree (seed or sapling) to a full tree. Stumps are left alone.</summary>
        internal static bool GrowWild(Tree tree)
        {
            if (tree.stump.Value || tree.growthStage.Value >= Tree.treeStage)
                return false;
            tree.growthStage.Value = Tree.treeStage;
            return true;
        }

        /// <summary>Make a planted bush (tea, or a modded bush that works like one) full grown, and ready to pick if it's in season.
        /// Wild berry bushes are left alone.</summary>
        internal static bool GrowBush(Bush bush)
        {
            if (bush.size.Value != Bush.greenTeaBush)
                return false;
            bool changed = false;
            int old = Game1.Date.TotalDays - 400; // older than any bush needs to be, modded ones included
            if (bush.datePlanted.Value > old)
            {
                bush.datePlanted.Value = old;
                changed = true;
            }
            if (bush.tileSheetOffset.Value == 0 && bush.inBloom())
            {
                bush.tileSheetOffset.Value = 1;
                changed = true;
            }
            if (changed)
                bush.setUpSourceRect();
            return changed;
        }

        private static bool GrowCrop(HoeDirt dirt)
        {
            var crop = dirt.crop;
            if (crop == null || crop.dead.Value || crop.forageCrop.Value || dirt.readyForHarvest())
                return false;
            crop.growCompletely();
            return true;
        }

        private static bool GrowTree(FruitTree tree)
        {
            if (tree.stump.Value)
                return false;
            bool changed = false;
            if (tree.growthStage.Value < FruitTree.treeStage)
            {
                tree.growthStage.Value = FruitTree.treeStage;
                tree.daysUntilMature.Value = Math.Min(tree.daysUntilMature.Value, 0);
                changed = true;
            }
            for (int i = 0; i < 30 && tree.fruit.Count < 3; i++)
            {
                if (tree.TryAddFruit())
                    changed = true;
                else if (!tree.IsInSeasonHere())
                    break;
            }
            return changed;
        }

        /************ auto-harvest ************/

        public static string MarkNearbyChest(Farmer player) => MarkNearbyChest(player, ChestMark, "Harvest chest marked.");

        /// <summary>Mark the chest next to the player as the animal chest: animal produce goes there instead of the harvest chest.</summary>
        public static string MarkNearbyAnimalChest(Farmer player) => MarkNearbyChest(player, AnimalChestMark, "Animal chest marked.");

        private static string MarkNearbyChest(Farmer player, string mark, string done)
        {
            var location = player.currentLocation;
            if (location == null)
                return "";
            Chest? best = null;
            float bestDist = float.MaxValue;
            foreach (var pair in location.objects.Pairs)
            {
                if (pair.Value is not Chest chest || !IsStorageChest(chest))
                    continue;
                float dist = Vector2.Distance(pair.Key, player.Tile);
                if (dist <= 2.5f && dist < bestDist)
                {
                    best = chest;
                    bestDist = dist;
                }
            }
            if (best == null)
                return "Stand next to a chest to mark it.";

            Utility.ForEachLocation(loc =>
            {
                foreach (var obj in loc.objects.Values)
                {
                    if (obj is Chest c && c.modData.ContainsKey(mark))
                        c.modData.Remove(mark);
                }
                return true;
            });
            best.modData[mark] = "1";
            best.shakeTimer = 300;
            return done;
        }

        public static string DescribeHarvestChest()
        {
            if (!Context.IsWorldReady)
                return "-";
            var (chest, location, marked) = FindHarvestChest();
            if (chest == null || location == null)
                return Tr.T("none yet");
            return marked ? Tr.F($"marked ({location.DisplayName})") : Tr.T("nearest to house");
        }

        private static bool IsStorageChest(Chest chest)
            => chest.playerChest.Value && chest.SpecialChestType is Chest.SpecialChestTypes.None or Chest.SpecialChestTypes.BigChest;

        private static (Chest? chest, GameLocation? location, bool marked) FindHarvestChest()
        {
            Chest? found = null;
            GameLocation? foundIn = null;
            Utility.ForEachLocation(loc =>
            {
                foreach (var obj in loc.objects.Values)
                {
                    if (obj is Chest c && c.modData.ContainsKey(ChestMark) && IsStorageChest(c))
                    {
                        found = c;
                        foundIn = loc;
                        return false;
                    }
                }
                return true;
            });
            if (found != null)
                return (found, foundIn, true);

            var farm = Game1.getFarm();
            if (farm == null)
                return (null, null, false);
            var door = farm.GetMainFarmHouseEntry();
            var doorTile = new Vector2(door.X, door.Y);
            var nearest = farm.objects.Pairs
                .Where(p => p.Value is Chest c && IsStorageChest(c))
                .OrderBy(p => Vector2.DistanceSquared(p.Key, doorTile))
                .Select(p => (Chest)p.Value)
                .FirstOrDefault();
            return (nearest, nearest != null ? farm : null, false);
        }

        internal static bool HasRoom(Chest chest, Item item)
            => chest.Items.CountItemStacks() < chest.GetActualCapacity()
               || PlayerExtrasModule.IsBig(chest)
               || chest.Items.Any(i => i != null && i.canStackWith(item) && i.Stack + item.Stack <= i.maximumStackSize());

        /// <summary>The harvest chest (marked, or the one nearest the farmhouse), or null. Used by the Junimo crew.</summary>
        internal static Chest? HarvestChest() => FindHarvestChest().chest;

        /// <summary>The marked animal chest, if there is one; otherwise the harvest chest.</summary>
        internal static (Chest? chest, GameLocation? location) FindAnimalChest()
        {
            Chest? found = null;
            GameLocation? foundIn = null;
            Utility.ForEachLocation(loc =>
            {
                foreach (var obj in loc.objects.Values)
                {
                    if (obj is Chest c && c.modData.ContainsKey(AnimalChestMark) && IsStorageChest(c))
                    {
                        found = c;
                        foundIn = loc;
                        return false;
                    }
                }
                return true;
            });
            if (found != null)
                return (found, foundIn);
            var (chest, location, _) = FindHarvestChest();
            return (chest, location);
        }

        public static string DescribeAnimalChest()
        {
            if (!Context.IsWorldReady)
                return "-";
            var (chest, location) = FindAnimalChest();
            if (chest == null || location == null)
                return Tr.T("none yet");
            return chest.modData.ContainsKey(AnimalChestMark) ? Tr.F($"marked ({location.DisplayName})") : Tr.T("same as harvest chest");
        }

        /// <summary>Put an item into a chest if it fits. Returns what's left (null when it all went in).</summary>
        internal static Item? StoreInChest(Chest chest, Item item) => HasRoom(chest, item) ? chest.addItem(item) : item;

        /// <summary>Move every ripe crop and fruit on farm locations into the harvest chest.</summary>
        public static string AutoHarvest(bool quiet = false)
        {
            var (chest, _, _) = FindHarvestChest();
            if (chest == null)
            {
                const string none = "Auto-harvest: place a chest on the farm first.";
                if (!quiet)
                    Notify(none);
                return none;
            }

            int crops = 0;
            bool full = false;
            Utility.ForEachLocation(location =>
            {
                if (!(location.IsFarm || location.IsGreenhouse))
                    return true;
                foreach (var pair in location.terrainFeatures.Pairs.ToArray())
                {
                    try
                    {
                        if (pair.Value is HoeDirt dirt && dirt.readyForHarvest())
                        {
                            var result = HarvestCrop(dirt, pair.Key, chest);
                            if (result == null)
                            {
                                full = true;
                                return false;
                            }
                            if (result.Value)
                                crops++;
                        }
                        else if (pair.Value is FruitTree tree && tree.fruit.Count > 0 && tree.struckByLightningCountdown.Value <= 0)
                        {
                            for (int i = tree.fruit.Count - 1; i >= 0; i--)
                            {
                                var fruit = tree.fruit[i];
                                if (fruit == null)
                                {
                                    tree.fruit.RemoveAt(i);
                                    continue;
                                }
                                if (!HasRoom(chest, fruit))
                                {
                                    full = true;
                                    return false;
                                }
                                tree.fruit.RemoveAt(i);
                                chest.addItem(fruit);
                                crops++;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Monitor.Log($"Auto-harvest skipped {location.NameOrUniqueName} {pair.Key}: {ex.Message}", LogLevel.Trace);
                    }
                }
                return true;
            });

            string text = crops == 0
                ? "Auto-harvest: nothing ripe today."
                : Tr.F($"Auto-harvest: {crops} harvests stored.") + (full ? Tr.T(" The chest is full!") : "");
            if (!quiet && (crops > 0 || full))
                Notify(text);
            return text;
        }

        /// <summary>Harvest one crop into the chest, following the game's quality and amount rules. Returns null if the chest is full, false if skipped.</summary>
        private static bool? HarvestCrop(HoeDirt dirt, Vector2 tile, Chest chest)
        {
            var crop = dirt.crop;
            if (crop == null || crop.dead.Value || crop.forageCrop.Value || string.IsNullOrWhiteSpace(crop.indexOfHarvest.Value))
                return false;
            var data = crop.GetData();
            var player = Game1.player;

            var probe = ItemRegistry.Create(crop.indexOfHarvest.Value);
            if (probe is SObject { Category: SObject.flowersCategory })
                return false; // flowers stay for bee houses

            // quality (same odds as harvesting by hand)
            var random = Utility.CreateRandom(tile.X * 7.0, tile.Y * 11.0, Game1.stats.DaysPlayed, Game1.uniqueIDForThisGame);
            int boost = dirt.GetFertilizerQualityBoostLevel();
            double gold = 0.2 * (player.FarmingLevel / 10.0) + 0.2 * boost * ((player.FarmingLevel + 2.0) / 12.0) + 0.01;
            double silver = Math.Min(0.75, gold * 2.0);
            int quality = 0;
            if (boost >= 3 && random.NextDouble() < gold / 2.0)
                quality = SObject.bestQuality;
            else if (random.NextDouble() < gold)
                quality = SObject.highQuality;
            else if (random.NextDouble() < silver || boost >= 3)
                quality = SObject.medQuality;
            quality = MathHelper.Clamp(quality, data?.HarvestMinQuality ?? 0, data?.HarvestMaxQuality ?? quality);

            // amount
            int amount = 1;
            if (data != null)
            {
                int min = data.HarvestMinStack;
                int max = Math.Max(min, data.HarvestMaxStack);
                if (data.HarvestMaxIncreasePerFarmingLevel > 0f)
                    max += (int)(player.FarmingLevel * data.HarvestMaxIncreasePerFarmingLevel);
                if (min > 1 || max > 1)
                    amount = random.Next(min, max + 1);
                if (data.ExtraHarvestChance > 0.0)
                {
                    while (random.NextDouble() < Math.Min(0.9, data.ExtraHarvestChance))
                        amount++;
                }
            }

            Item item = crop.programColored.Value
                ? new ColoredObject(crop.indexOfHarvest.Value, amount, crop.tintColor.Value) { Quality = quality }
                : ItemRegistry.Create(crop.indexOfHarvest.Value, amount, quality);
            if (!HasRoom(chest, item))
                return null;
            var leftover = chest.addItem(item);
            if (leftover != null)
                return null;

            // farming XP like a normal harvest
            int price = probe is SObject o ? o.Price : 0;
            player.gainExperience(Farmer.farmingSkill, (int)Math.Round(16.0 * Math.Log(0.018 * price + 1.0, Math.E)));

            int regrow = data?.RegrowDays ?? -1;
            if (regrow > 0)
            {
                crop.fullyGrown.Value = true;
                crop.dayOfCurrentPhase.Value = regrow;
            }
            else
                dirt.destroyCrop(showAnimation: false);
            return true;
        }

        /************ animals ************/

        /// <summary>Feed every farm animal and (optionally) pet it; without petting, keeps happiness and friendship maxed.</summary>
        public static int CareForAnimals(bool pet)
        {
            int count = 0;
            Utility.ForEachLocation(location =>
            {
                foreach (var animal in location.animals.Values.ToArray())
                {
                    if (animal == null)
                        continue;
                    try
                    {
                        animal.fullness.Value = 255;
                        animal.happiness.Value = 255;
                        if (pet)
                        {
                            if (!animal.wasPet.Value)
                            {
                                animal.wasPet.Value = true;
                                animal.friendshipTowardFarmer.Value = Math.Min(1000, animal.friendshipTowardFarmer.Value + 15);
                                if (location == Game1.currentLocation)
                                    animal.doEmote(20); // heart
                            }
                        }
                        else
                            animal.friendshipTowardFarmer.Value = 1000;
                        count++;
                    }
                    catch (Exception ex)
                    {
                        Monitor.Log($"Skipped an animal in {location.NameOrUniqueName}: {ex.Message}", LogLevel.Trace);
                    }
                }
                return true;
            });
            return count;
        }

        /// <summary>Called right before an animal's overnight update so the game's produce roll always succeeds.</summary>
        public static void PrimeForProduce(FarmAnimal animal)
        {
            var data = animal.GetAnimalData();
            if (data == null || animal.isBaby())
                return;
            animal.fullness.Value = 255;
            animal.happiness.Value = 255;
            if (animal.daysSinceLastLay.Value < data.DaysToProduce)
                animal.daysSinceLastLay.Value = data.DaysToProduce;
        }

        /************ buildings ************/

        public static string FinishConstruction(bool quiet)
        {
            int finished = 0;
            Utility.ForEachBuilding(building =>
            {
                try
                {
                    if (building.daysOfConstructionLeft.Value > 0 || building.daysUntilUpgrade.Value > 0)
                    {
                        building.FinishConstruction();
                        finished++;
                    }
                }
                catch (Exception ex)
                {
                    Monitor.Log($"Could not finish building {building.buildingType.Value}: {ex.Message}", LogLevel.Trace);
                }
                return true;
            }, ignoreUnderConstruction: false);

            string house = FinishHouseUpgrade(Game1.player);
            if (finished == 0 && house == "")
                return quiet ? "" : "Nothing is under construction.";
            if (finished > 0 && house == "")
                return quiet ? "" : Tr.F($"{finished} building(s) finished.");
            return finished > 0 ? Tr.F($"{finished} building(s) finished. {house}") : house;
        }

        /// <summary>Complete a pending farmhouse/cabin upgrade, the same way the game does overnight. Waits while the player is inside.</summary>
        private static string FinishHouseUpgrade(Farmer player)
        {
            if (player.daysUntilHouseUpgrade.Value <= 0)
                return "";
            var home = Utility.getHomeOfFarmer(player);
            if (home == null)
                return "";
            if (Game1.currentLocation == home)
                return "Step outside to finish the house upgrade.";

            home.moveObjectsForHouseUpgrade(player.HouseUpgradeLevel + 1);
            player.HouseUpgradeLevel++;
            player.daysUntilHouseUpgrade.Value = -1;
            home.setMapForUpgradeLevel(player.HouseUpgradeLevel);
            Game1.stats.checkForBuildingUpgradeAchievements();
            player.autoGenerateActiveDialogueEvent("houseUpgrade_" + player.HouseUpgradeLevel);
            return "Farmhouse upgrade finished.";
        }
    }
}
