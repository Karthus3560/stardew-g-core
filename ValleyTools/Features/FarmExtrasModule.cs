using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Netcode;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Events;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Extra farm and animal rows: auto-replant, giant crop chance, auto-water, sprinkler and scarecrow ranges,
    /// fences that never decay, babies that grow up at once and control over barn births. No page of its own: the rows sit
    /// on the Farm and Animals pages (see <see cref="MenuLayout"/>).</summary>
    internal sealed class FarmExtrasModule : FeatureModule
    {
        internal const string Replant = "farm.replant";
        private const string ReplantAuto = "farm.replant.auto"; // patch key for G-Core's own auto-harvest
        internal const string GiantChance = "farm.giantchance";
        internal const string AutoWater = "farm.autowater";
        internal const string Ranges = "farm.ranges";
        internal const string Fences = "farm.fences";
        internal const string GrowUp = "animals.growup";
        internal const string Births = "animals.births";

        private static readonly string[] BirthModes = { "Normal", "Every night", "Never" };
        private static readonly int[] GiantPercents = { 0, 5, 10, 25, 50, 100 };

        private static FarmExtrasModule instance = null!;

        public override string Id => "farmextras";
        public override string Name => "Farm extras";
        public override string Icon => "parsnip";
        public override bool HasPage => false;

        public FarmExtrasModule()
        {
            instance = this;
        }

        /************ patches ************/

        public override void Patch(Harmony harmony)
        {
            this.TryPatch(Replant, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(Crop), nameof(Crop.harvest)),
                    postfix: new HarmonyMethod(typeof(FarmExtrasModule), nameof(Harvest_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(HoeDirt), nameof(HoeDirt.destroyCrop)),
                    prefix: new HarmonyMethod(typeof(FarmExtrasModule), nameof(DestroyCrop_Prefix)),
                    postfix: new HarmonyMethod(typeof(FarmExtrasModule), nameof(DestroyCrop_Postfix)));
            });
            // G-Core's "Auto-harvest each morning" doesn't go through Crop.harvest: mark the crops it takes too
            this.TryPatch(ReplantAuto, () => harmony.Patch(
                AccessTools.Method(typeof(FarmActions), "HarvestCrop") ?? throw new InvalidOperationException("FarmActions.HarvestCrop not found."),
                prefix: new HarmonyMethod(typeof(FarmExtrasModule), nameof(AutoHarvestCrop_Prefix))));
            this.TryPatch(GiantChance, () => harmony.Patch(
                AccessTools.Method(typeof(Crop), nameof(Crop.TryGrowGiantCrop)),
                postfix: new HarmonyMethod(typeof(FarmExtrasModule), nameof(TryGrowGiantCrop_Postfix))));
            this.TryPatch(Fences, () => harmony.Patch(
                AccessTools.Method(typeof(Fence), nameof(Fence.minutesElapsed)),
                prefix: new HarmonyMethod(typeof(FarmExtrasModule), nameof(FenceMinutes_Prefix)),
                postfix: new HarmonyMethod(typeof(FarmExtrasModule), nameof(FenceMinutes_Postfix))));
            this.TryPatch(Births, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(Utility), nameof(Utility.pickPersonalFarmEvent)),
                    postfix: new HarmonyMethod(typeof(FarmExtrasModule), nameof(PickPersonalFarmEvent_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(QuestionEvent), nameof(QuestionEvent.setUp)),
                    prefix: new HarmonyMethod(typeof(FarmExtrasModule), nameof(QuestionSetUp_Prefix)));
            });
        }

        /************ auto-replant ************/

        /// <summary>Crops that were just harvested and will be removed by the caller (weak, so nothing is kept alive).</summary>
        private static readonly ConditionalWeakTable<Crop, object> harvested = new();

        private static bool ReplantOn => On(Replant) && Context.IsMainPlayer;

        private static void MarkHarvested(Crop? crop)
        {
            if (crop != null && !crop.RegrowsAfterHarvest())
                harvested.AddOrUpdate(crop, harvested);
        }

        private static void Harvest_Postfix(Crop __instance, bool __result)
        {
            if (!__result || !ReplantOn)
                return;
            var crop = __instance;
            Guard(instance, Replant, () => MarkHarvested(crop));
        }

        private static void AutoHarvestCrop_Prefix(HoeDirt dirt)
        {
            if (!ReplantOn || !instance.IsPatched(Replant))
                return;
            Guard(instance, ReplantAuto, () => MarkHarvested(dirt?.crop));
        }

        private static void DestroyCrop_Prefix(HoeDirt __instance, out Crop? __state)
        {
            __state = null;
            var crop = __instance.crop;
            if (crop != null && harvested.TryGetValue(crop, out _))
            {
                harvested.Remove(crop);
                __state = crop;
            }
        }

        private static void DestroyCrop_Postfix(HoeDirt __instance, Crop? __state)
        {
            if (__state == null || __instance.crop != null || !ReplantOn)
                return;
            var dirt = __instance;
            Guard(instance, Replant, () => ReplantSeed(dirt, __state));
        }

        /// <summary>Plant the harvested crop's own seed again in the same dirt (not for wild seeds, forage or crops out of season here).</summary>
        private static void ReplantSeed(HoeDirt dirt, Crop old)
        {
            if (old.forageCrop.Value || old.dead.Value || old.isWildSeedCrop())
                return;
            string? seed = old.netSeedIndex.Value;
            if (string.IsNullOrWhiteSpace(seed) || !Crop.TryGetData(seed, out var data) || data.RegrowDays > 0)
                return;
            var location = dirt.Location;
            if (location == null)
                return;
            if (location.IsOutdoors && !Crop.IsInSeason(location, seed))
                return;
            var tile = dirt.Tile;
            dirt.crop = new Crop(seed, (int)tile.X, (int)tile.Y, location);
        }

        /************ giant crops ************/

        /// <summary>A random source that always rolls zero, so the giant crop's own chance check passes.</summary>
        private sealed class AlwaysLow : Random
        {
            protected override double Sample() => 0.0;
            public override double NextDouble() => 0.0;
            public override int Next() => 0;
            public override int Next(int maxValue) => 0;
            public override int Next(int minValue, int maxValue) => minValue;
        }

        private static bool inGiantRetry;

        private static void TryGrowGiantCrop_Postfix(Crop __instance, bool checkPreconditions, Random? random, ref bool __result)
        {
            if (__result || inGiantRetry || !checkPreconditions || random != null || !Context.IsMainPlayer)
                return;
            int step = Math.Clamp(Val(GiantChance), 0, GiantPercents.Length - 1);
            if (step <= 0)
                return;
            var crop = __instance;
            bool grown = false;
            Guard(instance, GiantChance, () =>
            {
                if (crop.dead.Value || !crop.TryGetGiantCrops(out _))
                    return;
                // seeded by day and tile, so a crop gets the same answer however often its day update runs
                var tile = crop.tilePosition;
                var roll = Utility.CreateDaySaveRandom(tile.X * 13.0 + 3.0, tile.Y * 29.0 + 7.0, 81237.0);
                if (roll.NextDouble() >= GiantPercents[step] / 100.0)
                    return;
                inGiantRetry = true;
                try
                {
                    grown = crop.TryGrowGiantCrop(checkPreconditions: true, random: new AlwaysLow());
                }
                finally
                {
                    inGiantRetry = false;
                }
            });
            if (grown)
                __result = true;
        }

        /************ fences ************/

        private static void FenceMinutes_Prefix(Fence __instance, out float __state)
        {
            __state = __instance.health.Value;
        }

        private static void FenceMinutes_Postfix(Fence __instance, float __state, ref bool __result)
        {
            if (!On(Fences) || !Game1.IsMasterGame || __instance.health.Value >= __state)
                return;
            var fence = __instance;
            bool keep = false;
            Guard(instance, Fences, () =>
            {
                fence.health.Value = __state;
                keep = __state > -1f;
            });
            if (keep)
                __result = false;
        }

        /************ animal births ************/

        private static readonly AccessTools.FieldRef<QuestionEvent, int> whichQuestion = AccessTools.FieldRefAccess<QuestionEvent, int>("whichQuestion");
        private static readonly AccessTools.FieldRef<QuestionEvent, AnimalHouse> questionHouse = AccessTools.FieldRefAccess<QuestionEvent, AnimalHouse>("animalHouse");
        private static readonly AccessTools.FieldRef<SoundInTheNightEvent, NetInt> soundBehavior = AccessTools.FieldRefAccess<SoundInTheNightEvent, NetInt>("behavior");

        /// <summary>0 normal, 1 every night, 2 never.</summary>
        private static int BirthMode => Math.Clamp(Val(Births), 0, BirthModes.Length - 1);

        /// <summary>The first barn (yours, with room, that allows births) with an adult that can have a baby.</summary>
        private static (AnimalHouse? house, FarmAnimal? animal) FindBirth()
        {
            AnimalHouse? foundHouse = null;
            FarmAnimal? foundAnimal = null;
            Utility.ForEachBuilding(building =>
            {
                if ((building.owner.Value != Game1.player.UniqueMultiplayerID && Game1.IsMultiplayer) || !building.AllowsAnimalPregnancy()
                    || building.GetIndoors() is not AnimalHouse house || house.isFull())
                    return true;
                foreach (long id in house.animalsThatLiveHere)
                {
                    var animal = Utility.getAnimal(id);
                    if (animal != null && !animal.isBaby() && animal.allowReproduction.Value && animal.CanHavePregnancy())
                    {
                        foundHouse = house;
                        foundAnimal = animal;
                        return false;
                    }
                }
                return true;
            });
            return (foundHouse, foundAnimal);
        }

        private static void PickPersonalFarmEvent_Postfix(ref FarmEvent __result)
        {
            // the game picks either a barn birth or the "dogs in the night" sound here; on "every night" the birth wins
            if (BirthMode != 1 || __result is not SoundInTheNightEvent sound)
                return;
            FarmEvent? replacement = null;
            Guard(instance, Births, () =>
            {
                if (soundBehavior(sound).Value == SoundInTheNightEvent.dogs && FindBirth().animal != null)
                    replacement = new QuestionEvent(QuestionEvent.barnBirth);
            });
            if (replacement != null)
                __result = replacement;
        }

        private static bool QuestionSetUp_Prefix(QuestionEvent __instance, ref bool __result)
        {
            int mode = BirthMode;
            if (mode == 0 || !instance.IsPatched(Births) || whichQuestion(__instance) != QuestionEvent.barnBirth)
                return true;
            if (mode == 2)
            {
                __result = true; // nothing happens tonight
                return false;
            }

            var evt = __instance;
            bool handled = false;
            Guard(instance, Births, () =>
            {
                var (house, animal) = FindBirth();
                if (house == null || animal == null)
                    return;
                questionHouse(evt) = house;
                evt.animal = animal;
                Game1.drawObjectDialogue(Game1.content.LoadString("Strings\\Events:AnimalBirth", animal.displayName, animal.shortDisplayType()));
                Game1.messagePause = true;
                handled = true;
            });
            if (!handled)
                return true;
            __result = false;
            return false;
        }

        /************ hooks ************/

        public override void DayStarted()
        {
            if (!Context.IsMainPlayer)
                return;
            if (On(AutoWater))
                WaterEverything();
            if (On(GrowUp))
                GrowBabies();
        }

        public override void Update(uint ticks)
        {
            if (ticks % 120 != 0 || !Context.IsMainPlayer || !On(GrowUp))
                return;
            GrowBabies();
        }

        /// <summary>Water every dry tilled tile with a crop in every location, garden pots included.</summary>
        private static void WaterEverything()
        {
            Utility.ForEachLocation(location =>
            {
                foreach (var feature in location.terrainFeatures.Values)
                {
                    if (feature is HoeDirt { crop: not null } dirt && !dirt.isWatered())
                        dirt.state.Value = HoeDirt.watered;
                }
                foreach (var obj in location.objects.Values)
                {
                    if (obj is IndoorPot pot && pot.hoeDirt.Value is { crop: not null } potDirt && !potDirt.isWatered())
                        potDirt.state.Value = HoeDirt.watered;
                }
                return true;
            });
        }

        /// <summary>Every baby farm animal becomes an adult.</summary>
        private static void GrowBabies()
        {
            Utility.ForEachLocation(location =>
            {
                foreach (var animal in location.animals.Values)
                {
                    if (animal.isBaby())
                        animal.growFully();
                }
                return true;
            });
        }

        /************ sprinkler and scarecrow ranges ************/

        private static readonly Color SprinklerColor = new(70, 150, 255);
        private static readonly Color ScarecrowColor = new(255, 200, 60);

        public override void RenderedWorld(SpriteBatch b)
        {
            if (!On(Ranges) || Game1.eventUp || Game1.currentLocation is not { } location || Game1.player == null)
                return;

            SObject? held = Game1.player.ActiveObject;
            bool holdingSprinkler = held != null && IsSprinkler(held);
            bool holdingScarecrow = held != null && !holdingSprinkler && held.IsScarecrow();

            Vector2 cursor = Game1.currentCursorTile;
            location.objects.TryGetValue(cursor, out var hovered);
            if (hovered != null && !IsSprinkler(hovered) && !hovered.IsScarecrow())
                hovered = null;

            if (!holdingSprinkler && !holdingScarecrow && hovered == null)
                return;

            var faint = new HashSet<Vector2>();
            var bright = new HashSet<Vector2>();

            // while holding one, show every placed one of the same kind, plus where the held one would reach
            if (holdingSprinkler || holdingScarecrow)
            {
                foreach (var pair in location.objects.Pairs)
                {
                    if (holdingSprinkler ? IsSprinkler(pair.Value) : pair.Value.IsScarecrow())
                        AddRange(faint, pair.Value, pair.Key);
                }
                var grab = Game1.GetPlacementGrabTile();
                AddRange(bright, held!, new Vector2((int)grab.X, (int)grab.Y));
            }
            if (hovered != null)
                AddRange(bright, hovered, cursor);

            Color kindColor = holdingScarecrow || (!holdingSprinkler && hovered != null && !IsSprinkler(hovered)) ? ScarecrowColor : SprinklerColor;
            var view = new Rectangle(-64, -64, Game1.viewport.Width + 128, Game1.viewport.Height + 128);
            foreach (var tile in faint)
            {
                if (!bright.Contains(tile))
                    DrawTile(b, tile, kindColor * 0.22f, view);
            }
            foreach (var tile in bright)
                DrawTile(b, tile, kindColor * 0.45f, view);
        }

        private static bool IsSprinkler(SObject obj) => obj.IsSprinkler() && obj.GetModifiedRadiusForSprinkler() >= 0;

        /// <summary>Tiles covered by a sprinkler (respects "Bigger sprinklers" and nozzles, both act on the game's radius) or a scarecrow.</summary>
        private static void AddRange(HashSet<Vector2> tiles, SObject obj, Vector2 origin)
        {
            if (IsSprinkler(obj))
            {
                int radius = obj.GetModifiedRadiusForSprinkler();
                if (radius == 0)
                {
                    tiles.Add(origin + new Vector2(0, -1));
                    tiles.Add(origin + new Vector2(0, 1));
                    tiles.Add(origin + new Vector2(-1, 0));
                    tiles.Add(origin + new Vector2(1, 0));
                    return;
                }
                for (int x = -radius; x <= radius; x++)
                    for (int y = -radius; y <= radius; y++)
                        tiles.Add(origin + new Vector2(x, y));
                return;
            }
            if (obj.IsScarecrow())
            {
                // the game protects a tile when its distance to the scarecrow is below the radius
                int radius = obj.GetRadiusForScarecrow();
                for (int x = -radius; x <= radius; x++)
                    for (int y = -radius; y <= radius; y++)
                        if (Math.Sqrt(x * x + y * y) < radius)
                            tiles.Add(origin + new Vector2(x, y));
            }
        }

        private static void DrawTile(SpriteBatch b, Vector2 tile, Color color, Rectangle view)
        {
            Vector2 screen = Game1.GlobalToLocal(Game1.viewport, tile * 64f);
            if (!view.Contains((int)screen.X, (int)screen.Y))
                return;
            var r = new Rectangle((int)screen.X, (int)screen.Y, 64, 64);
            Ui.Fill(b, new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), color);
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            yield return Toggle(Replant, "Auto-replant", "When you harvest a crop that doesn't regrow (by hand, scythe, Junimos or auto-harvest), the same seed is planted again in that spot, for free. Not when the crop is out of season there.",
                "replant plant seed again harvest automatic", hostOnly: true, icon: "replant", available: () => this.IsPatched(Replant));
            yield return Slider(GiantChance, "Giant crop chance", 0, GiantPercents.Length - 1, 0, v => v <= 0 ? "Normal" : $"+{GiantPercents[Math.Clamp(v, 0, GiantPercents.Length - 1)]}%",
                "Extra chance each night for a full-grown 3x3 patch of cauliflower, melon, pumpkin (or other giant-crop plants) to merge into a giant crop.",
                "giant crop cauliflower melon pumpkin powdermelon chance", hostOnly: true, icon: "item:(O)276", available: () => this.IsPatched(GiantChance));
            yield return Toggle(AutoWater, "Auto-water every morning", "Every morning all tilled soil with a crop is watered, in every location, garden pots too.",
                "water watering can sprinkler morning automatic pots", hostOnly: true, icon: "item:(T)WateringCan");
            yield return Toggle(Ranges, "Show sprinkler and scarecrow ranges", "While you hold a sprinkler or scarecrow, or point at a placed one, the tiles it covers are highlighted. Includes Bigger sprinklers and nozzles.",
                "sprinkler scarecrow range radius area overlay show coverage", icon: "farmranges");
            yield return Toggle(Fences, "Fences never decay", "Fences and gates keep their health and never break down.",
                "fence gate decay break repair health", hostOnly: true, icon: "item:(O)298", available: () => this.IsPatched(Fences));

            yield return Toggle(GrowUp, "Babies grow up instantly", "Newborn and newly bought baby farm animals become adults right away.",
                "baby animal grow adult mature age instant", hostOnly: true, icon: "animalgrowup");
            yield return new ChoiceOption(Births, "Barn animal births", BirthModes, () => BirthMode, v => Set(Births, v))
            {
                Description = "Normal: the game's small chance. Every night: an adult in one of your barns with room gives birth each night (unless another night event happens). Never: no barn births.",
                Keywords = "birth baby pregnant pregnancy barn cow goat sheep pig reproduce",
                Icon = "animalbirths",
                Available = () => this.IsPatched(Births),
            };
        }
    }
}
