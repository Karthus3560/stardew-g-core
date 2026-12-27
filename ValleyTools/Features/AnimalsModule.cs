using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Characters;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>Animals page: the whole herd, one row per farm animal, and pets. The work lives in <see cref="AnimalsHerd"/> and <see cref="FarmActions"/>.</summary>
    internal sealed partial class AnimalsModule : FeatureModule
    {
        // these keys started on the Farm page; they keep their names so saved settings still apply
        private const string HappyAnimals = "farm.animals.happy";
        private const string DailyProduce = "farm.animals.produce";
        private const string AutoCollect = "farm.animals.autocollect";
        private const string CollectHourly = "farm.animals.autocollect.hourly";
        private const string AutoPet = "farm.animals.autopet";
        private const string AutoFeed = "farm.animals.autofeed";
        private const string SiloSize = "farm.animals.silo";

        /// <summary>Auto pet has its own switch now; until it's set, it follows Auto collect (which used to do both).</summary>
        private static bool PetOn => Val(AutoPet, -1) is int v && (v < 0 ? On(AutoCollect) : v != 0);

        private const string FillBowl = "animals.pets.bowl";
        private const string PetDaily = "animals.pets.pet";

        private static AnimalsModule instance = null!;

        /// <summary>The in-game hour of the last hourly auto-collect (-1 = not yet today).</summary>
        private static int lastCollectHour = -1;

        public override string Id => "animals";
        public override bool TopTab => true;
        public override string Name => "Animals";
        public override string Icon => "animals";

        public AnimalsModule()
        {
            instance = this;
        }

        /************ patches ************/

        public override void Patch(Harmony harmony)
        {
            this.TryPatch(DailyProduce, () => harmony.Patch(
                AccessTools.Method(typeof(FarmAnimal), nameof(FarmAnimal.dayUpdate)),
                prefix: new HarmonyMethod(typeof(AnimalsModule), nameof(AnimalDayUpdate_Prefix))));
            this.PatchShop(harmony);
            this.TryPatch(SiloSize, () => harmony.Patch(
                AccessTools.Method(typeof(GameLocation), nameof(GameLocation.GetHayCapacity)),
                postfix: new HarmonyMethod(typeof(AnimalsModule), nameof(HayCapacity_Postfix))));
        }

        private static void HayCapacity_Postfix(ref int __result)
        {
            int times = Math.Clamp(Val(SiloSize, 1), 1, 10);
            if (times > 1)
                __result *= times;
        }

        /// <summary>Morning: fill every empty trough in coops and barns with hay from the silos, as if you'd done it by hand.</summary>
        private static int FeedAnimals()
        {
            int placed = 0;
            Utility.ForEachLocation(location =>
            {
                if (location is not AnimalHouse house || house.animals.Count() == 0)
                    return true;
                var layer = house.Map?.GetLayer("Back");
                if (layer == null)
                    return true;
                for (int x = 0; x < layer.LayerWidth; x++)
                {
                    for (int y = 0; y < layer.LayerHeight; y++)
                    {
                        var tile = new Microsoft.Xna.Framework.Vector2(x, y);
                        if (house.doesTileHaveProperty(x, y, "Trough", "Back") == null || house.objects.ContainsKey(tile))
                            continue;
                        var hay = GameLocation.GetHayFromAnySilo(house);
                        if (hay == null)
                            return false; // the silos are empty
                        house.objects.Add(tile, hay);
                        placed++;
                    }
                }
                return true;
            });
            return placed;
        }

        private static void AnimalDayUpdate_Prefix(FarmAnimal __instance)
        {
            if (!On(DailyProduce))
                return;
            var animal = __instance;
            Guard(instance, DailyProduce, () => FarmActions.PrimeForProduce(animal));
        }

        /************ hooks ************/

        public override void Update(uint ticks)
        {
            if (!Context.IsMainPlayer || ticks % 60 != 0)
                return;
            if (On(HappyAnimals))
                FarmActions.CareForAnimals(pet: false);
            if ((On(AutoCollect) || PetOn) && On(CollectHourly) && Game1.activeClickableMenu == null && !Game1.eventUp)
            {
                int hour = Game1.timeOfDay / 100;
                if (lastCollectHour < 0)
                    lastCollectHour = hour;
                else if (hour != lastCollectHour)
                {
                    lastCollectHour = hour;
                    FarmActions.CollectAnimalProduce(quiet: true, pet: PetOn, collect: On(AutoCollect));
                }
            }
        }

        public override void DayStarted()
        {
            if (!Context.IsMainPlayer)
                return;
            if (On(HappyAnimals))
                FarmActions.CareForAnimals(pet: false);
            lastCollectHour = -1;
            if (On(AutoFeed))
            {
                int fed = FeedAnimals();
                if (fed > 0)
                    Monitor.Log($"Auto feed: put out {fed} hay.", LogLevel.Trace);
            }
            if (On(AutoCollect) || PetOn)
                FarmActions.CollectAnimalProduce(quiet: false, pet: PetOn, collect: On(AutoCollect));
            if (On(FillBowl))
                AnimalsHerd.FillPetBowls();
            if (On(PetDaily))
            {
                foreach (var pet in Utility.getAllPets())
                    AnimalsHerd.PetPet(pet, Game1.player);
            }
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            yield return new HeaderOption("Herd");
            yield return new ActionsOption("animals.herd", "Every farm animal",
                Do("Pet & feed", () =>
                {
                    int n = FarmActions.CareForAnimals(pet: true);
                    FarmActions.Notify(n > 0 ? Tr.F($"Petted and fed {n} animals.") : Tr.T("No farm animals found."));
                }, "give_gift"),
                Do("Collect to bag", () => FarmActions.Notify(AnimalsHerd.CollectAll()), "coin"),
                Do("Collect to chest", () => FarmActions.CollectAnimalProduce(quiet: false), "coin"),
                Do("Max all", () =>
                {
                    var all = AnimalsHerd.All();
                    foreach (var a in all)
                        AnimalsHerd.Max(a.Animal);
                    FarmActions.Notify(all.Count > 0 ? Tr.F($"{all.Count} animals at full hearts and happiness.") : Tr.T("No farm animals found."));
                }, "achievement"))
            {
                Description = "Pet & feed: every animal is petted (if not yet today) and fed until full. Collect to bag: milk, wool and truffles still on the animals, plus eggs and other produce lying in coops, barns and the farm, go into your bag. Collect to chest: the same, into the harvest chest set on the Farm page. Max all: full hearts and happiness (Animals always happy keeps it that way).",
                Keywords = "animals pet collect max hearts friendship happiness milk wool eggs bag herd",
                HostOnly = true,
                Icon = "cow",
            };
            yield return Toggle(HappyAnimals, "Animals always happy", "Farm animals stay full, at max happiness and at max friendship. Max all on the Every farm animal row does the same once.",
                "animals friendship happiness mood hearts", hostOnly: true, icon: "health");
            yield return Toggle(DailyProduce, "Produce every day", "Adult animals make produce every day (eggs, milk, wool, truffles...).",
                "animals produce eggs milk wool daily", hostOnly: true, icon: "egg", available: () => this.IsPatched(DailyProduce));
            yield return new ToggleOption(AutoPet, "Auto pet", () => PetOn, v => Set(AutoPet, v))
            {
                Description = "Each morning every farm animal is petted, the same as doing it by hand (friendship, mood and XP).",
                Keywords = "animals pet petting automatic friendship",
                HostOnly = true,
                Icon = "hand",
            };
            yield return Toggle(AutoCollect, "Auto collect produce", "Each morning animal produce (eggs, milk, wool, truffles, auto-grabbers) goes into the animal chest, or the harvest chest if you haven't marked one. Only animal products are taken, never crops or forage. If the chest is full, the rest stays put.",
                "animals collect eggs milk wool truffles grabber chest automatic produce", hostOnly: true, icon: "basket");
            yield return new ActionsOption("farm.animals.chest", "Animal chest",
                Do("Mark nearby chest", () => FarmActions.Notify(FarmActions.MarkNearbyAnimalChest(Game1.player)), "dwop"))
            {
                DynamicLabel = () => Tr.T("Animal chest: ") + FarmActions.DescribeAnimalChest(),
                Description = "Stand next to a chest and mark it: animal produce goes there, crops keep going to the harvest chest. Handy on farms with two maps, like SVE's Frontier Farm.",
                Keywords = "chest animal produce mark separate",
                HostOnly = true,
                Icon = "pin",
                Available = () => On(AutoCollect),
            };
            yield return Toggle(CollectHourly, "Collect every hour", "Auto pet and auto collect also run every in-game hour, so truffles dug up during the day are picked up too.",
                "hourly animals collect truffles", hostOnly: true, icon: "sundial", available: () => On(AutoCollect) || PetOn);
            yield return Toggle(AutoFeed, "Auto feed", "Each morning every empty trough in your coops and barns gets hay from your silos, like filling them by hand. When the silos run out, the rest stay empty.",
                "animals feed hay trough silo automatic", hostOnly: true, icon: "wheat");
            if (Context.IsWorldReady)
                yield return BabyRow();
            yield return Slider(SiloSize, "Silo capacity", 1, 10, 1, v => v == 1 ? "Normal" : $"x{v}",
                "Each silo holds this many times more hay (240 normally).", "silo hay capacity storage", hostOnly: true, icon: "wheat", available: () => this.IsPatched(SiloSize));

            foreach (var row in this.ShopRows())
                yield return row;

            yield return new HeaderOption("Your animals");
            if (!Context.IsWorldReady)
            {
                yield return new NoteOption("animals.none", "Load a save to see your animals.");
            }
            else
            {
                var animals = AnimalsHerd.All()
                    .OrderBy(a => a.Animal.type.Value, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(a => a.Animal.displayName, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
                if (animals.Count == 0)
                    yield return new NoteOption("animals.none", "No farm animals yet.");
                else
                    yield return new NoteOption("animals.legend", "Markers: hand = petted today, hay = fed or hay waiting, item = produce ready.");
                foreach (var (animal, location) in animals)
                    yield return AnimalRow(animal, location);
            }

            yield return new HeaderOption("Pets");
            yield return Toggle(FillBowl, "Fill pet bowl every morning", "Every pet bowl on the farm is filled with water each morning (the game gives a little friendship overnight for a full bowl).",
                "pet bowl water dog cat turtle", hostOnly: true, icon: "petbowl");
            yield return Toggle(PetDaily, "Pet your pet every morning", "Your pets are petted each morning, giving the daily friendship (and the chance of a gift).",
                "pet dog cat turtle friendship daily", hostOnly: true, icon: "hand");
            yield return new ActionsOption("animals.pets.max", "Pet friendship", Do("Max", () =>
            {
                int n = 0;
                foreach (var pet in Utility.getAllPets())
                {
                    AnimalsHerd.MaxPet(pet);
                    n++;
                }
                FarmActions.Notify(n > 0 ? Tr.F($"Max friendship with {n} pets.") : Tr.T("You don't have a pet yet."));
            }, "achievement"))
            {
                Description = "Every pet you own goes to full friendship.",
                Keywords = "pet dog cat turtle friendship hearts max",
                HostOnly = true,
                Icon = "health",
            };
            if (Context.IsWorldReady)
            {
                foreach (var pet in Utility.getAllPets().OrderBy(p => p.displayName, StringComparer.CurrentCultureIgnoreCase))
                    yield return PetRow(pet);
            }
        }

        /// <summary>Pick the one animal that gives birth tonight (one time), out of those that can.</summary>
        private static MenuOption BabyRow()
        {
            var able = AnimalsHerd.All().Select(a => a.Animal).Where(a => a.CanHavePregnancy() && AnimalsHerd.NoBabyReason(a) == null)
                .OrderBy(a => a.displayName, StringComparer.CurrentCultureIgnoreCase).ToList();
            return new ChoiceOption("animals.baby", "Gives birth tonight", able.Select(a => a.displayName).Prepend("Nobody").ToArray(),
                () => able.FindIndex(AnimalsHerd.IsMother) + 1,
                v => AnimalsHerd.ChooseMother(v > 0 ? able[v - 1] : null))
            {
                Description = "Pick a barn animal and it gives birth tonight, one time: you name the baby as usual. The list shows grown animals that may have babies and have room at home. If another night event comes first, it's the next free night.",
                Keywords = "birth baby pregnant barn cow goat sheep pig choose animal tonight",
                HostOnly = true,
                Icon = "animalbirths",
                Available = () => able.Count > 0,
            };
        }

        private static MenuOption AnimalRow(FarmAnimal animal, GameLocation location)
        {
            string type = AnimalsHerd.TypeName(animal);
            return new ActionsOption($"animals.animal.{animal.myID.Value}", animal.displayName,
                new Act(() => "Pet", () =>
                {
                    if (AnimalsHerd.Pet(animal, location))
                        FarmActions.Notify(Tr.F($"Petted {animal.displayName}."));
                }, () => !animal.wasPet.Value, "give_gift"),
                new Act(() => "Collect", () => FarmActions.Notify(AnimalsHerd.Collect(animal)), () => AnimalsHerd.HasProduceToCollect(animal), "coin"),
                Do("Max", () =>
                {
                    AnimalsHerd.Max(animal);
                    FarmActions.Notify(Tr.F($"{animal.displayName}: full hearts and happiness."));
                }, "achievement"),
                Do("Rename", () => AnimalsHerd.Rename(animal), "bigSelect"))
            {
                DynamicLabel = () => animal.displayName,
                Description = Tr.F($"{type}. Collect takes milk, wool or a truffle still on the animal straight into your bag (no pail or shears needed). Eggs are laid on the floor: use Collect all."),
                Keywords = $"animal {type} {animal.type.Value} hearts pet collect rename",
                HostOnly = true,
                IconSize = 64,
                CustomLabel = (b, area, enabled) => AnimalsHerd.DrawAnimalLabel(b, area, animal, type, enabled),
            };
        }

        private static MenuOption PetRow(Pet pet)
        {
            return new ActionsOption($"animals.pet.{pet.petId.Value}", pet.displayName,
                new Act(() => "Pet", () =>
                {
                    if (AnimalsHerd.PetPet(pet, Game1.player))
                        FarmActions.Notify(Tr.F($"Petted {pet.displayName}."));
                }, () => !pet.grantedFriendshipForPet.Value, "give_gift"),
                Do("Max", () =>
                {
                    AnimalsHerd.MaxPet(pet);
                    FarmActions.Notify(Tr.F($"{pet.displayName}: full friendship."));
                }, "achievement"))
            {
                DynamicLabel = () => pet.displayName,
                Description = "Your pet. Markers: hand = petted today, watering can = bowl filled.",
                Keywords = $"pet {pet.petType.Value} friendship hearts",
                HostOnly = true,
                IconSize = 64,
                CustomLabel = (b, area, enabled) => AnimalsHerd.DrawPetLabel(b, area, pet, enabled),
            };
        }
    }
}
