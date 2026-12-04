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

        private const string FillBowl = "animals.pets.bowl";
        private const string PetDaily = "animals.pets.pet";

        private static AnimalsModule instance = null!;

        /// <summary>The in-game hour of the last hourly auto-collect (-1 = not yet today).</summary>
        private static int lastCollectHour = -1;

        public override string Id => "animals";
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
            if (On(AutoCollect) && On(CollectHourly) && Game1.activeClickableMenu == null && !Game1.eventUp)
            {
                int hour = Game1.timeOfDay / 100;
                if (lastCollectHour < 0)
                    lastCollectHour = hour;
                else if (hour != lastCollectHour)
                {
                    lastCollectHour = hour;
                    FarmActions.CollectAnimalProduce(quiet: true);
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
            if (On(AutoCollect))
                FarmActions.CollectAnimalProduce(quiet: false);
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
                Do("Pet all", () =>
                {
                    int n = AnimalsHerd.All().Count(a => AnimalsHerd.Pet(a.Animal, a.Location));
                    FarmActions.Notify(n > 0 ? $"Petted {n} animals." : "Every animal was already petted today.");
                }, "give_gift"),
                Do("Collect all", () => FarmActions.Notify(AnimalsHerd.CollectAll()), "coin"),
                Do("Max all", () =>
                {
                    var all = AnimalsHerd.All();
                    foreach (var a in all)
                        AnimalsHerd.Max(a.Animal);
                    FarmActions.Notify(all.Count > 0 ? $"{all.Count} animals at full hearts and happiness." : "No farm animals found.");
                }, "achievement"))
            {
                Description = "Pet all: pets every animal not yet petted today. Collect all: milk, wool and truffles still on the animals, plus eggs and other produce lying in coops, barns and the farm, go into your bag. Max all: full hearts and happiness.",
                Keywords = "animals pet collect max hearts friendship happiness milk wool eggs bag herd",
                HostOnly = true,
                Icon = "cow",
            };
            yield return new ActionsOption("farm.animals.care", "Pet & feed animals", Do("Pet & feed all", () =>
            {
                int n = FarmActions.CareForAnimals(pet: true);
                FarmActions.Notify(n > 0 ? $"Petted and fed {n} animals." : "No farm animals found.");
            }, "give_gift"))
            {
                Description = "Every farm animal is petted (if not yet today) and fed until full.",
                Keywords = "animals pet feed hay",
                HostOnly = true,
                Icon = "wheat",
            };
            yield return Toggle(HappyAnimals, "Animals always happy", "Farm animals stay full, at max happiness and at max friendship.",
                "animals friendship happiness mood hearts", hostOnly: true, icon: "health");
            yield return Toggle(DailyProduce, "Produce every day", "Adult animals make produce every day (eggs, milk, wool, truffles...).",
                "animals produce eggs milk wool daily", hostOnly: true, icon: "egg", available: () => this.IsPatched(DailyProduce));
            yield return Toggle(AutoCollect, "Auto-pet & collect", "Each morning every animal is petted and its produce (eggs, milk, wool, truffles, auto-grabbers) goes into your harvest chest. If the chest is full, the rest stays put.",
                "animals pet collect eggs milk wool truffles grabber chest automatic", hostOnly: true, icon: "basket");
            yield return Toggle(CollectHourly, "Collect every hour", "Auto-pet & collect also runs every in-game hour, so truffles dug up during the day are picked up too.",
                "hourly animals collect truffles", hostOnly: true, icon: "sundial", available: () => On(AutoCollect));
            yield return new ActionsOption("farm.animals.collect", "Collect into harvest chest", Do("Collect now", () => FarmActions.CollectAnimalProduce(quiet: false), "coin"))
            {
                Description = "Pet all animals and move their produce into the harvest chest (set on the Farm page) right now.",
                Keywords = "animals collect eggs milk wool truffles grabber chest",
                HostOnly = true,
                Icon = "chest",
            };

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
                FarmActions.Notify(n > 0 ? $"Max friendship with {n} pets." : "You don't have a pet yet.");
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

        private static MenuOption AnimalRow(FarmAnimal animal, GameLocation location)
        {
            string type = AnimalsHerd.TypeName(animal);
            return new ActionsOption($"animals.animal.{animal.myID.Value}", animal.displayName,
                new Act(() => "Pet", () =>
                {
                    if (AnimalsHerd.Pet(animal, location))
                        FarmActions.Notify($"Petted {animal.displayName}.");
                }, () => !animal.wasPet.Value, "give_gift"),
                new Act(() => "Collect", () => FarmActions.Notify(AnimalsHerd.Collect(animal)), () => AnimalsHerd.HasProduceToCollect(animal), "coin"),
                Do("Max", () =>
                {
                    AnimalsHerd.Max(animal);
                    FarmActions.Notify($"{animal.displayName}: full hearts and happiness.");
                }, "achievement"),
                Do("Rename", () => AnimalsHerd.Rename(animal), "bigSelect"))
            {
                DynamicLabel = () => animal.displayName,
                Description = $"{type}. Collect takes milk, wool or a truffle still on the animal straight into your bag (no pail or shears needed). Eggs are laid on the floor: use Collect all.",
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
                        FarmActions.Notify($"Petted {pet.displayName}.");
                }, () => !pet.grantedFriendshipForPet.Value, "give_gift"),
                Do("Max", () =>
                {
                    AnimalsHerd.MaxPet(pet);
                    FarmActions.Notify($"{pet.displayName}: full friendship.");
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
