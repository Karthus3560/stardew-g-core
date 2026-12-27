using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Characters;
using StardewValley.GameData.FarmAnimals;
using StardewValley.Menus;
using StardewValley.Objects;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Per-animal and per-pet actions and row drawing for the Animals page.</summary>
    internal static class AnimalsHerd
    {
        private const string HayId = "(O)178";
        private const int MaxFriendship = 1000;

        private static IMonitor Monitor => ModEntry.Instance.Monitor;

        /************ animals ************/

        /// <summary>Every farm animal in every location (farm, coops, barns, island...), with where it is now.</summary>
        public static List<(FarmAnimal Animal, GameLocation Location)> All()
        {
            var list = new List<(FarmAnimal, GameLocation)>();
            var seen = new HashSet<long>();
            Utility.ForEachLocation(location =>
            {
                try
                {
                    foreach (var animal in location.animals.Values)
                    {
                        if (animal != null && seen.Add(animal.myID.Value))
                            list.Add((animal, location));
                    }
                }
                catch (Exception ex)
                {
                    Monitor.Log($"Animals list skipped {location?.NameOrUniqueName}: {ex.Message}", LogLevel.Trace);
                }
                return true;
            });
            return list;
        }

        public static string TypeName(FarmAnimal animal)
        {
            try
            {
                return FarmAnimal.GetDisplayName(animal.type.Value) ?? animal.type.Value;
            }
            catch
            {
                return animal.type.Value ?? "Animal";
            }
        }

        /// <summary>Pet like the player would by hand. False if already petted today.</summary>
        public static bool Pet(FarmAnimal animal, GameLocation location)
            => FarmActions.PetAnimal(animal, Game1.player, animal.currentLocation ?? location);

        /// <summary>Full hearts, happiness and fullness.</summary>
        public static void Max(FarmAnimal animal)
        {
            animal.friendshipTowardFarmer.Value = MaxFriendship;
            animal.happiness.Value = 255;
            animal.fullness.Value = 255;
        }

        /// <summary>Produce still on the animal (milk, wool, a truffle to dig up) that Collect can take.</summary>
        public static bool HasProduceToCollect(FarmAnimal animal)
        {
            if (animal.currentProduce.Value == null || !animal.isAdult())
                return false;
            var type = animal.GetHarvestType();
            return type is FarmAnimalHarvestType.HarvestWithTool or FarmAnimalHarvestType.DigUp;
        }

        /// <summary>Take one animal's waiting produce into the bag (no pail or shears needed).</summary>
        public static string Collect(FarmAnimal animal)
        {
            return TakeProduce(animal, Game1.player, out bool full) switch
            {
                true => Tr.F($"Collected {animal.displayName}'s produce."),
                false when full => "Your bag is full!",
                _ => Tr.F($"{animal.displayName} has nothing to collect right now."),
            };
        }

        private static bool TakeProduce(FarmAnimal animal, Farmer player, out bool full)
        {
            full = false;
            if (!HasProduceToCollect(animal))
                return false;
            bool tool = animal.GetHarvestType() == FarmAnimalHarvestType.HarvestWithTool;
            var produce = ItemRegistry.Create<SObject>("(O)" + animal.currentProduce.Value);
            produce.Quality = animal.produceQuality.Value;
            if (animal.hasEatenAnimalCracker.Value)
                produce.Stack = 2;
            if (!player.couldInventoryAcceptThisItem(produce))
            {
                full = true;
                return false;
            }
            int stack = produce.Stack;
            player.addItemToInventoryBool(produce);
            animal.HandleStatsOnProduceCollected(produce, (uint)stack);
            animal.currentProduce.Value = null;
            if (tool)
                animal.friendshipTowardFarmer.Value = Math.Min(MaxFriendship, animal.friendshipTowardFarmer.Value + 5);
            animal.ReloadTextureIfNeeded(); // sheared sheep etc.
            player.gainExperience(Farmer.farmingSkill, 5);
            return true;
        }

        /// <summary>Every animal's waiting produce, plus eggs and other produce lying in animal buildings and on the farm, into the bag.</summary>
        public static string CollectAll()
        {
            var player = Game1.player;
            int count = 0;
            bool full = false;
            foreach (var (animal, _) in All())
            {
                try
                {
                    if (TakeProduce(animal, player, out bool noRoom))
                        count++;
                    full |= noRoom;
                }
                catch (Exception ex)
                {
                    Monitor.Log($"Collect all skipped an animal: {ex.Message}", LogLevel.Trace);
                }
            }

            var produceIds = FarmActions.GetAnimalProduceIds();
            Utility.ForEachLocation(location =>
            {
                bool animalHouse = location is AnimalHouse;
                if (!animalHouse && !location.IsFarm)
                    return true;
                foreach (var pair in location.objects.Pairs.ToArray())
                {
                    try
                    {
                        var obj = pair.Value;
                        if (obj == null || !obj.IsSpawnedObject || obj is Chest || obj.bigCraftable.Value || obj.QualifiedItemId == HayId)
                            continue;
                        if (!animalHouse && !produceIds.Contains(obj.QualifiedItemId))
                            continue;
                        if (PickUp(location, pair.Key, obj, player, animalHouse))
                            count++;
                        else
                            full = true;
                    }
                    catch (Exception ex)
                    {
                        Monitor.Log($"Collect all skipped {location.NameOrUniqueName} {pair.Key}: {ex.Message}", LogLevel.Trace);
                    }
                }
                return true;
            });

            if (count == 0)
                return full ? "Your bag is full!" : "Nothing to collect right now.";
            return Tr.F($"Collected {count} produce.") + (full ? Tr.T(" Your bag is full!") : "");
        }

        /// <summary>Pick up a floor item into the bag, with the same quality roll and XP as by hand.</summary>
        private static bool PickUp(GameLocation location, Vector2 tile, SObject obj, Farmer player, bool farmBuilding)
        {
            int oldQuality = obj.Quality;
            var random = Utility.CreateDaySaveRandom(tile.X, tile.Y * 777f);
            bool forage = obj.isForage();
            if (forage)
                obj.Quality = location.GetHarvestSpawnedObjectQuality(player, true, tile, random);
            var item = obj.getOne();
            item.Stack = Math.Max(1, obj.Stack);
            if (!player.couldInventoryAcceptThisItem(item))
            {
                obj.Quality = oldQuality;
                return false;
            }
            player.addItemToInventoryBool(item);
            location.objects.Remove(tile);
            if (farmBuilding)
                player.gainExperience(Farmer.farmingSkill, 5);
            else if (forage)
                location.OnHarvestedForage(player, obj);
            Game1.stats.ItemsForaged++;
            return true;
        }

        /// <summary>Open the game's naming box; come back to our menu when done.</summary>
        public static void Rename(FarmAnimal animal)
        {
            var back = Game1.activeClickableMenu as ToolsMenu;
            Game1.activeClickableMenu = new NamingMenu(name =>
            {
                name = name?.Trim() ?? "";
                if (name.Length > 0 && name != animal.Name)
                {
                    if (Utility.areThereAnyOtherAnimalsWithThisName(name))
                        FarmActions.Notify(Tr.T("Another animal already has that name."));
                    else
                    {
                        animal.Name = name;
                        animal.displayName = name;
                    }
                }
                if (back != null)
                {
                    Game1.activeClickableMenu = back;
                    back.Rebuild();
                }
                else
                    Game1.exitActiveMenu();
            }, Tr.F($"Rename {animal.displayName}"), animal.displayName);
        }

        /************ pets ************/

        /// <summary>The daily petting, as the game does it when you click your pet. False if already petted today.</summary>
        public static bool PetPet(Pet pet, Farmer who)
        {
            if (pet.grantedFriendshipForPet.Value)
                return false;
            pet.lastPetDay[who.UniqueMultiplayerID] = Game1.Date.TotalDays;
            pet.grantedFriendshipForPet.Value = true;
            pet.friendshipTowardFarmer.Value = Math.Min(MaxFriendship, pet.friendshipTowardFarmer.Value + 12);
            try
            {
                var data = pet.GetPetData();
                var location = pet.currentLocation;
                if (data != null && location != null
                    && Utility.CreateDaySaveRandom(pet.timesPet.Value, 71928.0, pet.petId.Value.GetHashCode()).NextDouble() < data.GiftChance)
                {
                    var gift = pet.TryGetGiftItem(data.Gifts);
                    if (gift != null)
                        Game1.createMultipleItemDebris(gift, pet.Position, -1, location, -1, true);
                }
            }
            catch (Exception ex)
            {
                Monitor.Log($"Pet gift skipped: {ex.Message}", LogLevel.Trace);
            }
            pet.timesPet.Value++;
            if (pet.currentLocation == Game1.currentLocation)
                pet.doEmote(20); // heart
            return true;
        }

        private const string MotherMark = "K4rthus.StardewGCore/BabyTonight";

        /// <summary>Why this animal can't have a baby tonight, or null if it can (the game's own conditions, without the luck).</summary>
        public static string? NoBabyReason(FarmAnimal animal)
        {
            if (animal.isBaby())
                return Tr.T("is still a baby");
            if (!animal.allowReproduction.Value)
                return "isn't allowed to have babies";
            if (animal.home?.GetIndoors() is not AnimalHouse house || !animal.home.AllowsAnimalPregnancy())
                return Tr.T("has no home that allows births");
            return house.isFull() ? Tr.T("has no room for a baby at home") : null;
        }

        public static bool IsMother(FarmAnimal animal) => animal.modData.ContainsKey(MotherMark);

        /// <summary>Pick or drop the animal that gives birth tonight; there is only one at a time.</summary>
        public static void ChooseMother(FarmAnimal? animal)
        {
            foreach (var (other, _) in All())
                other.modData.Remove(MotherMark);
            if (animal != null)
                animal.modData[MotherMark] = "1";
        }

        /// <summary>The animal picked on the Animals page, if it can still have a baby tonight.</summary>
        public static FarmAnimal? ChosenMother()
            => !Context.IsMainPlayer ? null : All().Select(a => a.Animal).FirstOrDefault(a => IsMother(a) && a.CanHavePregnancy() && NoBabyReason(a) == null);

        public static void MaxPet(Pet pet) => pet.friendshipTowardFarmer.Value = MaxFriendship;

        public static int FillPetBowls()
        {
            int n = 0;
            Utility.ForEachBuilding<PetBowl>(bowl =>
            {
                if (!bowl.watered.Value)
                {
                    bowl.watered.Value = true;
                    n++;
                }
                return true;
            });
            return n;
        }

        /************ drawing ************/

        /// <summary>Animal row: its own sprite in the icon slot, name and type, hearts and the three markers.</summary>
        public static void DrawAnimalLabel(SpriteBatch b, Rectangle area, FarmAnimal animal, string type, bool enabled)
        {
            var tint = enabled ? Color.White : Color.Gray * 0.7f;
            var iconBox = new Rectangle(area.X - 78, area.Center.Y - 32, 64, 64);
            try
            {
                var sprite = animal.GetOrLoadTexture();
                var tex = sprite?.Texture;
                if (tex != null)
                    Fit(b, tex, new Rectangle(0, 0, Math.Min(sprite!.SpriteWidth, tex.Width), Math.Min(sprite.SpriteHeight, tex.Height)), iconBox, tint);
            }
            catch
            {
                Ui.IconAt(b, "cow", iconBox.X + 8, iconBox.Y + 8, 48, tint);
            }

            DrawNameLine(b, area, animal.displayName, type, enabled);
            int x = DrawHearts(b, area.X, area.Y + 42, animal.friendshipTowardFarmer.Value, tint);
            x += 16;

            bool fed = animal.fullness.Value >= 200 || HasHay(animal);
            string? produce = animal.currentProduce.Value ?? DefaultProduce(animal);
            DrawMarker(b, "hand", x, area.Y + 37, animal.wasPet.Value, tint, area.Right);
            DrawMarker(b, "item:" + HayId, x + 34, area.Y + 37, fed, tint, area.Right);
            if (produce != null)
                DrawMarker(b, "item:" + (ItemRegistry.QualifyItemId(produce) ?? produce), x + 68, area.Y + 37, HasProduceToCollect(animal), tint, area.Right);
        }

        /// <summary>Pet row: the pet's menu icon, name, hearts, petted and bowl markers.</summary>
        public static void DrawPetLabel(SpriteBatch b, Rectangle area, Pet pet, bool enabled)
        {
            var tint = enabled ? Color.White : Color.Gray * 0.7f;
            var iconBox = new Rectangle(area.X - 78, area.Center.Y - 32, 64, 64);
            try
            {
                pet.GetPetIcon(out string asset, out Rectangle src);
                Fit(b, Game1.content.Load<Texture2D>(asset), src, iconBox, tint);
            }
            catch
            {
                Ui.IconAt(b, "hand", iconBox.X + 8, iconBox.Y + 8, 48, tint);
            }
            string kind = pet.petType.Value ?? "";
            DrawNameLine(b, area, pet.displayName, kind, enabled);
            int x = DrawHearts(b, area.X, area.Y + 42, pet.friendshipTowardFarmer.Value, tint) + 16;
            bool bowl = false;
            try
            {
                bowl = pet.GetPetBowl()?.watered.Value ?? false;
            }
            catch
            {
                // no bowl
            }
            DrawMarker(b, "hand", x, area.Y + 37, pet.grantedFriendshipForPet.Value, tint, area.Right);
            DrawMarker(b, "wateringcan", x + 34, area.Y + 37, bowl, tint, area.Right);
        }

        private static void DrawNameLine(SpriteBatch b, Rectangle area, string name, string type, bool enabled)
        {
            name = Ui.Fit(name ?? "", area.Width);
            Ui.Text(b, name, area.X, area.Y + 8, enabled ? Game1.textColor : Ui.Disabled);
            int nameW = (int)Ui.Measure(name).X;
            int room = area.Width - nameW - 14;
            if (!string.IsNullOrEmpty(type) && room > 40)
                Ui.Text(b, Ui.Fit(type, room), area.X + nameW + 14, area.Y + 8, Ui.Disabled);
        }

        /// <summary>Five hearts like the animal menu (200 points each, half hearts from 100). Returns the x after the last heart.</summary>
        private static int DrawHearts(SpriteBatch b, int x, int y, int friendship, Color tint)
        {
            const float scale = 3f;
            const int step = 24;
            friendship = Math.Clamp(friendship, 0, MaxFriendship);
            int full = friendship / 200;
            bool half = friendship % 200 >= 100;
            for (int i = 0; i < 5; i++)
            {
                var pos = new Vector2(x + i * step, y);
                b.Draw(Game1.mouseCursors, pos, new Rectangle(218, 428, 7, 6), tint, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
                if (i < full)
                    b.Draw(Game1.mouseCursors, pos, new Rectangle(211, 428, 7, 6), tint, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
                else if (i == full && half)
                    b.Draw(Game1.mouseCursors, pos, new Rectangle(211, 428, 4, 6), tint, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
            }
            return x + 5 * step;
        }

        /// <summary>A 28px marker icon: bright when true, faint when false.</summary>
        private static void DrawMarker(SpriteBatch b, string icon, int x, int y, bool on, Color tint, int right)
        {
            if (x + 28 > right)
                return;
            Ui.IconAt(b, icon, x, y, 28, on ? tint : tint * 0.25f);
        }

        private static bool HasHay(FarmAnimal animal)
        {
            var home = animal.homeInterior;
            if (home == null)
                return false;
            foreach (var obj in home.objects.Values)
            {
                if (obj?.QualifiedItemId == HayId)
                    return true;
            }
            return false;
        }

        private static string? DefaultProduce(FarmAnimal animal)
        {
            try
            {
                var id = animal.GetAnimalData()?.ProduceItemIds?.FirstOrDefault()?.ItemId;
                return string.IsNullOrWhiteSpace(id) ? null : id;
            }
            catch
            {
                return null;
            }
        }

        private static void Fit(SpriteBatch b, Texture2D tex, Rectangle src, Rectangle box, Color tint)
        {
            float scale = Math.Min(box.Width / (float)src.Width, box.Height / (float)src.Height);
            var size = new Vector2(src.Width, src.Height) * scale;
            var pos = new Vector2(box.X + (box.Width - size.X) / 2f, box.Y + (box.Height - size.Y) / 2f);
            b.Draw(tex, pos, src, tint, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
        }
    }
}
