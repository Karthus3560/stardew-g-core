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
    internal sealed partial class FarmExtrasModule : FeatureModule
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
            this.PatchGiantQuality(harmony);
            this.TryPatch(GiantChance, () => harmony.Patch(
                AccessTools.Method(typeof(Crop), nameof(Crop.TryGrowGiantCrop)),
                prefix: new HarmonyMethod(typeof(FarmExtrasModule), nameof(TryGrowGiantCrop_Prefix)),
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
        internal sealed class AlwaysLow : Random
        {
            protected override double Sample() => 0.0;
            public override double NextDouble() => 0.0;
            public override int Next() => 0;
            public override int Next(int maxValue) => 0;
            public override int Next(int minValue, int maxValue) => minValue;
        }

        private static bool inGiantRetry;

        /// <summary>Set to Never (-1), the nightly roll is skipped, so crops never merge.</summary>
        private static bool TryGrowGiantCrop_Prefix(bool checkPreconditions, ref bool __result)
        {
            if (!checkPreconditions || Val(GiantChance) >= 0 || !Context.IsMainPlayer)
                return true;
            __result = false;
            return false;
        }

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
            if (__result is null or SoundInTheNightEvent && AnimalsHerd.ChosenMother() != null)
            {
                __result = new QuestionEvent(QuestionEvent.barnBirth);
                return;
            }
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
            var chosen = whichQuestion(__instance) == QuestionEvent.barnBirth ? AnimalsHerd.ChosenMother() : null;
            if (mode == 0 && chosen == null || !instance.IsPatched(Births) || whichQuestion(__instance) != QuestionEvent.barnBirth)
                return true;
            if (mode == 2 && chosen == null)
            {
                __result = true; // nothing happens tonight
                return false;
            }

            var evt = __instance;
            bool handled = false;
            Guard(instance, Births, () =>
            {
                var (house, animal) = chosen != null ? (chosen.home?.GetIndoors() as AnimalHouse, chosen) : FindBirth();
                if (house == null || animal == null)
                    return;
                questionHouse(evt) = house;
                evt.animal = animal;
                if (chosen != null)
                    AnimalsHerd.ChooseMother(null);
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

        /************ ranges: sprinklers, scarecrows, bee houses, mushroom logs, bombs, Junimo huts ************/

        internal const string RangeBombs = "farm.ranges.bombs";
        internal const string RangeDry = "farm.ranges.dry";

        private enum RangeKind { None, Sprinkler, Scarecrow, BeeHouse, MushroomLog, Bomb, JunimoHut }

        /// <summary>Each kind's cozy colour and the little marker drawn on its tiles.</summary>
        private static (Color Color, string Glyph) Look(RangeKind kind) => kind switch
        {
            RangeKind.Sprinkler => (new Color(92, 172, 238), "tile_water"),
            RangeKind.Scarecrow => (new Color(240, 190, 80), "tile_crow"),
            RangeKind.BeeHouse => (new Color(250, 175, 205), "tile_bee"),
            RangeKind.MushroomLog => (new Color(230, 120, 100), "tile_mushroom"),
            RangeKind.Bomb => (new Color(255, 150, 60), "tile_boom"),
            RangeKind.JunimoHut => (new Color(130, 205, 110), "tile_junimo"),
            _ => (Color.White, ""),
        };

        private static readonly Color OverlapColor = new(236, 96, 120);

        private static RangeKind KindOf(SObject? obj)
        {
            if (obj == null)
                return RangeKind.None;
            if (IsSprinkler(obj))
                return RangeKind.Sprinkler;
            if (obj.IsScarecrow())
                return RangeKind.Scarecrow;
            return obj.QualifiedItemId switch
            {
                "(BC)10" => RangeKind.BeeHouse,
                "(BC)MushroomLog" => RangeKind.MushroomLog,
                "(O)286" or "(O)287" or "(O)288" => Val(RangeBombs, 1) != 0 ? RangeKind.Bomb : RangeKind.None,
                _ => RangeKind.None,
            };
        }

        public override void RenderedWorld(SpriteBatch b)
        {
            if (!On(Ranges) || Game1.eventUp || Game1.currentLocation is not { } location || Game1.player == null)
                return;

            SObject? held = Game1.player.ActiveObject;
            RangeKind heldKind = KindOf(held);
            Vector2 cursor = Game1.currentCursorTile;
            location.objects.TryGetValue(cursor, out var hovered);
            RangeKind hoveredKind = KindOf(hovered);
            if (hoveredKind == RangeKind.Bomb)
                hoveredKind = RangeKind.None;
            var hut = location.getBuildingAt(cursor);
            bool overHut = hut != null && hut.buildingType.Value == "Junimo Hut";

            if (heldKind == RangeKind.None && hoveredKind == RangeKind.None && !overHut)
                return;

            var faint = new HashSet<Vector2>();
            var bright = new HashSet<Vector2>();
            RangeKind kind;

            if (heldKind != RangeKind.None)
            {
                // while holding one, show every placed one of the same kind, plus where the held one would reach
                kind = heldKind;
                if (kind != RangeKind.Bomb)
                {
                    foreach (var pair in location.objects.Pairs)
                    {
                        if (KindOf(pair.Value) == kind)
                            AddRange(faint, kind, pair.Value, pair.Key);
                    }
                }
                var grab = Game1.GetPlacementGrabTile();
                AddRange(bright, kind, held!, new Vector2((int)grab.X, (int)grab.Y));
            }
            else if (hoveredKind != RangeKind.None)
            {
                // pointing at a placed one; hold Ctrl to see every other one of its kind too
                kind = hoveredKind;
                AddRange(bright, kind, hovered!, cursor);
                if (Game1.oldKBState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.LeftControl) || Game1.oldKBState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.RightControl))
                {
                    foreach (var pair in location.objects.Pairs)
                    {
                        if (pair.Key != cursor && KindOf(pair.Value) == kind)
                            AddRange(faint, kind, pair.Value, pair.Key);
                    }
                }
            }
            else
            {
                kind = RangeKind.JunimoHut;
                foreach (var building in location.buildings)
                {
                    if (building.buildingType.Value == "Junimo Hut")
                        AddSquare(building == hut ? bright : faint, new Vector2(building.tileX.Value + 1, building.tileY.Value + 1), 8);
                }
            }

            var (color, glyph) = Look(kind);
            bool overlapMatters = kind is RangeKind.Sprinkler or RangeKind.Scarecrow;
            var view = new Rectangle(-64, -64, Game1.viewport.Width + 128, Game1.viewport.Height + 128);

            foreach (var tile in faint)
            {
                if (!bright.Contains(tile))
                    DrawTile(b, tile, color, 0.5f, view);
            }
            foreach (var tile in bright)
            {
                bool overlap = overlapMatters && faint.Contains(tile);
                DrawTile(b, tile, overlap ? new Color(235, 60, 60) : color, 1f, view);
                // a little marker on every other tile keeps it readable without covering the crops
                if (overlap)
                    DrawGlyph(b, tile, "tile_overlap", 22, 0.8f, view);
                else if (((int)tile.X + (int)tile.Y) % 2 == 0)
                    DrawGlyph(b, tile, glyph, 26, 0.75f, view);
            }

            // holding a sprinkler: tilled soil that nothing waters gets a grey drop, so gaps are easy to spot
            if (heldKind == RangeKind.Sprinkler && Val(RangeDry, 1) != 0)
            {
                foreach (var pair in location.terrainFeatures.Pairs)
                {
                    if (pair.Value is HoeDirt && !faint.Contains(pair.Key) && !bright.Contains(pair.Key))
                        DrawGlyph(b, pair.Key, "tile_water", 14, 0.55f, view, new Color(170, 170, 180));
                }
            }
        }

        private static bool IsSprinkler(SObject obj) => obj.IsSprinkler() && obj.GetModifiedRadiusForSprinkler() >= 0;

        /// <summary>Tiles an item reaches from a spot, using the game's own rules where it has them.</summary>
        private static void AddRange(HashSet<Vector2> tiles, RangeKind kind, SObject obj, Vector2 origin)
        {
            switch (kind)
            {
                case RangeKind.Sprinkler:
                    // respects "Bigger sprinklers" and nozzles, both act on the game's radius
                    int radius = obj.GetModifiedRadiusForSprinkler();
                    if (radius == 0)
                    {
                        tiles.Add(origin + new Vector2(0, -1));
                        tiles.Add(origin + new Vector2(0, 1));
                        tiles.Add(origin + new Vector2(-1, 0));
                        tiles.Add(origin + new Vector2(1, 0));
                        return;
                    }
                    AddSquare(tiles, origin, radius);
                    return;
                case RangeKind.Scarecrow:
                    // the game protects a tile when its distance to the scarecrow is below the radius
                    AddCircle(tiles, origin, obj.GetRadiusForScarecrow() - 0.001);
                    return;
                case RangeKind.BeeHouse:
                    // flowers count up to 5 steps away (the game walks outward tile by tile)
                    for (int x = -5; x <= 5; x++)
                        for (int y = -5; y <= 5; y++)
                            if (Math.Abs(x) + Math.Abs(y) <= 5)
                                tiles.Add(origin + new Vector2(x, y));
                    return;
                case RangeKind.MushroomLog:
                    AddSquare(tiles, origin, 7);
                    return;
                case RangeKind.Bomb:
                    double r = obj.QualifiedItemId switch { "(O)286" => 3.39, "(O)287" => 5.52, _ => 7.45 };
                    AddCircle(tiles, origin, r);
                    return;
            }
        }

        private static void AddSquare(HashSet<Vector2> tiles, Vector2 origin, int radius)
        {
            for (int x = -radius; x <= radius; x++)
                for (int y = -radius; y <= radius; y++)
                    tiles.Add(origin + new Vector2(x, y));
        }

        private static void AddCircle(HashSet<Vector2> tiles, Vector2 origin, double radius)
        {
            int r = (int)Math.Ceiling(radius);
            for (int x = -r; x <= r; x++)
                for (int y = -r; y <= r; y++)
                    if (Math.Sqrt(x * x + y * y) <= radius)
                        tiles.Add(origin + new Vector2(x, y));
        }

        /// <summary>A clear framed square like the game's placement tile, in the kind's own colour: a see-through fill with a solid frame, so each tile stands out on any ground.</summary>
        private static void DrawTile(SpriteBatch b, Vector2 tile, Color color, float alpha, Rectangle view)
        {
            Vector2 screen = Game1.GlobalToLocal(Game1.viewport, tile * 64f);
            if (!view.Contains((int)screen.X, (int)screen.Y))
                return;
            int x = (int)screen.X, y = (int)screen.Y;
            var fill = Color.Lerp(color, Color.White, 0.15f) * (0.42f * alpha);
            var frame = Color.Lerp(color, Color.White, 0.35f) * (0.95f * alpha);
            b.Draw(Game1.staminaRect, new Rectangle(x + 4, y + 4, 56, 56), fill);
            b.Draw(Game1.staminaRect, new Rectangle(x + 4, y + 4, 56, 4), frame);
            b.Draw(Game1.staminaRect, new Rectangle(x + 4, y + 56, 56, 4), frame);
            b.Draw(Game1.staminaRect, new Rectangle(x + 4, y + 8, 4, 48), frame);
            b.Draw(Game1.staminaRect, new Rectangle(x + 56, y + 8, 4, 48), frame);
        }

        private static void DrawGlyph(SpriteBatch b, Vector2 tile, string glyph, int size, float alpha, Rectangle view, Color? tint = null)
        {
            if (glyph.Length == 0 || !Mod.Icons.ContainsKey(glyph))
                return;
            Vector2 screen = Game1.GlobalToLocal(Game1.viewport, tile * 64f);
            if (!view.Contains((int)screen.X, (int)screen.Y))
                return;
            Ui.IconAt(b, glyph, (int)screen.X + (64 - size) / 2, (int)screen.Y + (64 - size) / 2, size, (tint ?? Color.White) * alpha);
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            yield return Toggle(Replant, "Auto-replant", "When you harvest a crop that doesn't regrow (by hand, scythe, Junimos or auto-harvest), the same seed is planted again in that spot, for free. Not when the crop is out of season there.",
                "replant plant seed again harvest automatic", hostOnly: true, icon: "replant", available: () => this.IsPatched(Replant));
            yield return Slider(GiantChance, "Giant crop chance", -1, GiantPercents.Length - 1, 0, v => v < 0 ? "Never (0%)" : v == 0 ? "Normal" : $"+{GiantPercents[Math.Clamp(v, 0, GiantPercents.Length - 1)]}%",
                "Extra chance each night for a full-grown 3x3 patch of cauliflower, melon, pumpkin (or other giant-crop plants) to merge into a giant crop. Never: they don't merge at all.",
                "giant crop cauliflower melon pumpkin powdermelon chance never zero off", hostOnly: true, icon: "giantchance", available: () => this.IsPatched(GiantChance));
            yield return this.GiantQualityRow();
            yield return Toggle(AutoWater, "Auto-water every morning", "Every morning all tilled soil with a crop is watered, in every location, garden pots too. Other ways: Watering aura (Tools & Reach) waters as you walk; Onionlings can water their work area.",
                "water watering can sprinkler morning automatic pots", hostOnly: true, icon: "item:(T)WateringCan");
            yield return Toggle(Ranges, "Range overlay", "While you hold a sprinkler, scarecrow, bee house, mushroom log or bomb, or point at a placed one or a Junimo hut, the tiles it reaches light up in its own colour. When you hold one, the ones already placed show too (or hold Ctrl while pointing at one), and tiles two of them would cover turn red with a little x. Includes Bigger sprinklers and nozzles.",
                "sprinkler scarecrow bee house honey flower mushroom log bomb junimo hut range radius area overlay show coverage", icon: "farmranges");
            yield return new ToggleOption(RangeBombs, "Bomb blast area", () => Val(RangeBombs, 1) != 0, v => Set(RangeBombs, v))
            {
                Description = "While you hold a cherry bomb, bomb or mega bomb, shows what its blast will reach.",
                Keywords = "bomb cherry mega blast explosion range",
                Icon = "bombrange",
                Available = () => On(Ranges),
            };
            yield return new ToggleOption(RangeDry, "Mark dry soil", () => Val(RangeDry, 1) != 0, v => Set(RangeDry, v))
            {
                Description = "While you hold a sprinkler, tilled soil that no sprinkler reaches gets a little grey drop, so you can see the gaps.",
                Keywords = "sprinkler dry soil gap water missing",
                Icon = "tile_water",
                Available = () => On(Ranges),
            };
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
