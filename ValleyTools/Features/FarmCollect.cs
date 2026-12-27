using ValleyTools.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.GameData.FarmAnimals;
using StardewValley.Objects;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Auto-pet and auto-collect: animal produce goes into the harvest chest. Anything that doesn't fit stays where it is.</summary>
    internal static partial class FarmActions
    {
        private const string AutoGrabberId = "(BC)165";

        /// <summary>Pet every farm animal and move their produce (floor items, tool produce, auto-grabbers) into the harvest chest.</summary>
        public static string CollectAnimalProduce(bool quiet, bool pet = true, bool collect = true)
        {
            var player = Game1.player;
            int petted = 0, collected = 0;
            bool full = false;
            var chest = collect ? FindAnimalChest().chest : null;
            var produceIds = GetAnimalProduceIds();

            Utility.ForEachLocation(location =>
            {
                try
                {
                    bool animalHouse = location is AnimalHouse;
                    if (!animalHouse && !location.IsFarm)
                        return true;

                    // pet + tool produce (milk, wool...)
                    foreach (var animal in location.animals.Values.ToArray())
                    {
                        if (animal == null)
                            continue;
                        try
                        {
                            if (pet && PetAnimal(animal, player, location))
                                petted++;
                            if (chest == null || animal.currentProduce.Value == null || !animal.isAdult()
                                || animal.GetHarvestType() != FarmAnimalHarvestType.HarvestWithTool)
                                continue;
                            var produce = ItemRegistry.Create<SObject>("(O)" + animal.currentProduce.Value);
                            produce.Quality = animal.produceQuality.Value;
                            if (animal.hasEatenAnimalCracker.Value)
                                produce.Stack = 2;
                            if (!HasRoom(chest, produce) || chest.addItem(produce) != null)
                            {
                                full = true;
                                continue;
                            }
                            animal.HandleStatsOnProduceCollected(produce, (uint)produce.Stack);
                            animal.currentProduce.Value = null;
                            animal.friendshipTowardFarmer.Value = Math.Min(1000, animal.friendshipTowardFarmer.Value + 5);
                            animal.ReloadTextureIfNeeded();
                            player.gainExperience(Farmer.farmingSkill, 5);
                            collected++;
                        }
                        catch (Exception ex)
                        {
                            Monitor.Log($"Auto-collect skipped an animal in {location.NameOrUniqueName}: {ex.Message}", LogLevel.Trace);
                        }
                    }

                    if (chest == null)
                        return true;

                    // items on the floor (eggs, feathers, truffles...) and auto-grabbers
                    foreach (var pair in location.objects.Pairs.ToArray())
                    {
                        try
                        {
                            var obj = pair.Value;
                            if (obj == null)
                                continue;
                            if (obj.QualifiedItemId == AutoGrabberId)
                            {
                                collected += EmptyAutoGrabber(obj, chest, ref full);
                                continue;
                            }
                            if (!obj.IsSpawnedObject || obj is Chest || obj.bigCraftable.Value || obj.Type == "Crafting")
                                continue;
                            // only animal produce: never crops, forage or anything else lying around
                            if (!produceIds.Contains(obj.QualifiedItemId) && !(animalHouse && obj.Category is SObject.EggCategory or SObject.MilkCategory or SObject.sellAtPierresAndMarnies))
                                continue;
                            if (PickUpFloorItem(location, pair.Key, obj, chest, player, animalHouse))
                                collected++;
                            else
                                full = true;
                        }
                        catch (Exception ex)
                        {
                            Monitor.Log($"Auto-collect skipped {location.NameOrUniqueName} {pair.Key}: {ex.Message}", LogLevel.Trace);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Monitor.Log($"Auto-collect stopped early in {location.NameOrUniqueName}: {ex.Message}", LogLevel.Trace);
                }
                return true;
            });

            string text;
            if (!collect)
                text = petted > 0 ? Tr.F($"Petted {petted} animals.") : Tr.T("No animals to pet.");
            else if (chest == null)
                text = petted > 0 ? Tr.F($"Petted {petted} animals. Place a chest on the farm to collect produce.") : Tr.T("Auto-collect: place a chest on the farm first.");
            else if (petted == 0 && collected == 0)
                text = full ? Tr.T("Animal produce waiting, but the harvest chest is full!") : Tr.T("No animals to pet and nothing to collect.");
            else
                text = Tr.F($"Petted {petted} animals, collected {collected} produce.") + (full ? Tr.T(" The chest is full!") : "");
            if (!quiet && (petted > 0 || collected > 0 || full))
                Notify(text);
            return text;
        }

        /// <summary>Pet an animal the way the player would by hand (same friendship, happiness and XP). Returns false if it was already petted today.</summary>
        internal static bool PetAnimal(FarmAnimal animal, Farmer player, GameLocation location)
        {
            if (animal.wasPet.Value)
                return false;
            animal.wasPet.Value = true;
            animal.friendshipTowardFarmer.Value = Math.Min(1000, animal.friendshipTowardFarmer.Value + (animal.wasAutoPet.Value ? 7 : 15));
            var data = animal.GetAnimalData();
            int drain = data?.HappinessDrain ?? 0;
            if (data != null && data.ProfessionForHappinessBoost >= 0 && player.professions.Contains(data.ProfessionForHappinessBoost))
            {
                animal.friendshipTowardFarmer.Value = Math.Min(1000, animal.friendshipTowardFarmer.Value + 15);
                animal.happiness.Value = (byte)Math.Min(255, animal.happiness.Value + Math.Max(5, 30 + drain));
            }
            animal.happiness.Value = (byte)Math.Min(255, animal.happiness.Value + Math.Max(5, 30 + drain));
            player.gainExperience(Farmer.farmingSkill, 5);
            if (location == Game1.currentLocation)
                animal.doEmote(20); // heart
            return true;
        }

        /// <summary>Pick up a spawned floor item like the player would (same quality roll, XP and Gatherer bonus).</summary>
        private static bool PickUpFloorItem(GameLocation location, Vector2 tile, SObject obj, Chest chest, Farmer player, bool farmBuilding)
        {
            int oldQuality = obj.Quality;
            var random = Utility.CreateDaySaveRandom(tile.X, tile.Y * 777f);
            bool forage = obj.isForage();
            if (forage)
                obj.Quality = location.GetHarvestSpawnedObjectQuality(player, true, tile, random);

            var item = obj.getOne();
            item.Stack = Math.Max(1, obj.Stack);
            if (!HasRoom(chest, item) || chest.addItem(item) != null)
            {
                obj.Quality = oldQuality;
                return false;
            }
            location.objects.Remove(tile);

            if (farmBuilding)
                player.gainExperience(Farmer.farmingSkill, 5);
            else
            {
                if (forage)
                    location.OnHarvestedForage(player, obj);
                if (player.professions.Contains(Farmer.gatherer) && random.NextDouble() < 0.2)
                {
                    var extra = obj.getOne();
                    if (HasRoom(chest, extra) && chest.addItem(extra) == null)
                        player.gainExperience(Farmer.foragingSkill, 7);
                }
            }
            Game1.stats.ItemsForaged++;
            return true;
        }

        private static int EmptyAutoGrabber(SObject grabber, Chest chest, ref bool full)
        {
            if (grabber.heldObject.Value is not Chest stored)
                return 0;
            int moved = 0;
            stored.clearNulls();
            foreach (var item in stored.Items.ToArray())
            {
                if (item == null)
                    continue;
                if (!HasRoom(chest, item))
                {
                    full = true;
                    break;
                }
                var leftover = chest.addItem(item);
                if (leftover == null)
                {
                    stored.Items.Remove(item);
                    moved++;
                }
                else
                {
                    full = true;
                    break;
                }
            }
            stored.clearNulls();
            if (stored.isEmpty())
                grabber.showNextIndex.Value = false;
            return moved;
        }

        /// <summary>Every item an animal can produce (qualified ids), to tell truffles and eggs apart from other farm forage.</summary>
        internal static HashSet<string> GetAnimalProduceIds()
        {
            var ids = new HashSet<string>();
            foreach (var data in Game1.farmAnimalData.Values)
            {
                foreach (var list in new[] { data?.ProduceItemIds, data?.DeluxeProduceItemIds })
                {
                    if (list == null)
                        continue;
                    foreach (var produce in list)
                    {
                        if (!string.IsNullOrWhiteSpace(produce?.ItemId))
                            ids.Add(ItemRegistry.QualifyItemId(produce.ItemId) ?? produce.ItemId);
                    }
                }
            }
            return ids;
        }
    }
}
