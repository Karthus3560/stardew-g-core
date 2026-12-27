using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Netcode;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Audio;
using StardewValley.BellsAndWhistles;
using StardewValley.GameData.LocationContexts;
using StardewValley.GameData.Locations;
using StardewValley.Locations;
using StardewValley.Menus;
using StardewValley.Network;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>
    /// Small comfort switches from the QoL backlog. The rows are built here and moved to the Farm, Player, Fishing, Shops,
    /// Events, Movement, Info and World pages by <see cref="MenuLayout"/>.
    /// </summary>
    internal sealed partial class SpecialsModule
    {
        private const string QLightning = "qol.farm.lightning";
        private const string QNoWeeds = "qol.farm.noweeds";
        private const string QNoSeeds = "qol.farm.noseeds";
        private const string QSoil = "qol.farm.soil";
        private const string QSprinkler = "qol.farm.sprinklers";
        private const string QDoors = "qol.farm.doors";
        private const string QGrassKeep = "qol.farm.grasskeep";
        private const string QGrassSpread = "qol.farm.grassspread";
        private const string QKeep = "qol.player.keep";
        private const string QAnims = "qol.player.anims";
        private const string QCharge = "qol.player.charge";
        private const string QText = "qol.player.text";
        private const string QFades = "qol.player.fades";
        private const string QLegend = "qol.fish.legendary";
        private const string QSelfServe = "qol.shops.selfserve";
        private const string QMapWarp = "qol.travel.mapwarp";
        private const string QMuteGulls = "qol.sound.seagulls";
        private const string QMuteCrows = "qol.sound.crows";
        private const string QMuteDogs = "qol.sound.dogs";
        private const string QMuteCats = "qol.sound.cats";
        private const string QMuteHens = "qol.sound.chickens";

        private static readonly string[] AnimChoices = { "Normal", "Fast", "Very fast" };
        private static readonly float[] AnimModifier = { 1f, 0.6f, 0.35f };
        private static readonly string[] ChargeChoices = { "Normal", "2x faster", "3x faster", "Instant" };
        private static readonly string[] FadeChoices = { "Normal", "Fast", "Very fast" };
        private static readonly int[] FadeFactor = { 1, 2, 4 };
        private static readonly string[] GrassChoices = { "Normal", "More", "Lots" };
        private static readonly int[] GrassRounds = { 0, 1, 3 };

        private static int Pick(string key, int count) => Math.Clamp(Val(key), 0, count - 1);

        private static bool placingSprinkler;
        private bool animSped;
        private bool? lastKeep;
        private bool? lastLegend;

        /************ patches ************/

        private void PatchQol(Harmony harmony)
        {
            HarmonyMethod Q(string name) => new(AccessTools.Method(typeof(SpecialsModule), name));

            this.TryPatch(QLightning, () => harmony.Patch(
                AccessTools.Method(typeof(Utility), nameof(Utility.performLightningUpdate)), prefix: Q(nameof(Lightning_Prefix))));
            this.TryPatch(QNoWeeds, () => harmony.Patch(
                AccessTools.Method(typeof(GameLocation), nameof(GameLocation.spawnWeedsAndStones)), prefix: Q(nameof(SpawnWeeds_Prefix))));
            this.TryPatch(QNoSeeds, () => harmony.Patch(
                AccessTools.Method(typeof(GameLocation), nameof(GameLocation.DayUpdate)), prefix: Q(nameof(LocationDay_Prefix)), postfix: Q(nameof(LocationDay_Postfix))));
            this.TryPatch(QSoil, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(GameLocation), nameof(GameLocation.GetDirtDecayChance)), postfix: Q(nameof(DirtDecay_Postfix)));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(IslandWest), nameof(IslandWest.GetDirtDecayChance)), postfix: Q(nameof(DirtDecay_Postfix)));
            });
            this.TryPatch(QSoil + ".season", () => harmony.Patch(
                AccessTools.Method(typeof(GameLocation), nameof(GameLocation.HandleGrassGrowth)), transpiler: Q(nameof(NewMonth_Transpiler))));
            this.TryPatch(QSprinkler, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(SObject), nameof(SObject.ApplySprinkler)), prefix: Q(nameof(ApplySprinkler_Prefix)));
                harmony.Patch(AccessTools.Method(typeof(SObject), nameof(SObject.placementAction)),
                    prefix: Q(nameof(Placement_Prefix)), finalizer: Q(nameof(Placement_Finalizer)));
                harmony.Patch(AccessTools.Method(typeof(GameLocation), nameof(GameLocation.doesTileHavePropertyNoNull)), prefix: Q(nameof(TileProperty_Prefix)));
            });
            this.TryPatch(QGrassKeep, () => harmony.Patch(
                AccessTools.Method(typeof(Grass), nameof(Grass.reduceBy)), postfix: Q(nameof(GrassEaten_Postfix))));
            this.TryPatch(QKeep, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(Farmer), nameof(Farmer.LoseItemsOnDeath)), prefix: Q(nameof(LoseItems_Prefix)));
                foreach (string name in new[] { "MineDeath", "HospitalDeath" })
                    harmony.Patch(AccessTools.Method(typeof(Event.DefaultCommands), name), prefix: Q(nameof(Death_Prefix)), postfix: Q(nameof(Death_Postfix)), finalizer: Q(nameof(Death_Finalizer)));
            });
            this.TryPatch(QFades, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(ScreenFade), nameof(ScreenFade.UpdateFadeAlpha)), postfix: Q(nameof(FadeAlpha_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(ScreenFade), nameof(ScreenFade.GlobalFadeToBlack)), prefix: Q(nameof(GlobalFade_Prefix)));
                harmony.Patch(AccessTools.Method(typeof(ScreenFade), nameof(ScreenFade.GlobalFadeToClear)), prefix: Q(nameof(GlobalFade_Prefix)));
            });
            this.TryPatch(QMuteGulls, () => harmony.Patch(
                AccessTools.Method(typeof(SoundsHelper), nameof(SoundsHelper.PlayLocal)), prefix: Q(nameof(PlaySound_Prefix))));
            this.TryPatch(QSelfServe, () => harmony.Patch(
                AccessTools.Method(typeof(Utility), nameof(Utility.TryOpenShopMenu),
                    new[] { typeof(string), typeof(GameLocation), typeof(Rectangle?), typeof(int?), typeof(bool), typeof(bool), typeof(Action<string>) }),
                prefix: Q(nameof(OpenShop_Prefix))));
            this.TryPatch(QMapWarp, () => harmony.Patch(
                AccessTools.Method(typeof(MapPage), nameof(MapPage.receiveLeftClick)), prefix: Q(nameof(MapClick_Prefix))));

            Mod.Helper.Events.Content.AssetRequested += OnQolAsset;
        }

        private static void OnQolAsset(object? sender, AssetRequestedEventArgs e)
        {
            if (e.NameWithoutLocale.IsEquivalentTo("Data/LocationContexts") && On(QKeep))
            {
                e.Edit(asset =>
                {
                    foreach (LocationContextData context in asset.AsDictionary<string, LocationContextData>().Data.Values)
                        context.MaxPassOutCost = 0;
                }, AssetEditPriority.Late);
            }
            else if (e.NameWithoutLocale.IsEquivalentTo("Data/Locations") && On(QLegend))
            {
                e.Edit(asset =>
                {
                    foreach (LocationData location in asset.AsDictionary<string, LocationData>().Data.Values)
                    {
                        if (location.Fish == null)
                            continue;
                        foreach (var fish in location.Fish)
                            if (fish.CatchLimit > 0)
                                fish.CatchLimit = -1;
                    }
                }, AssetEditPriority.Late);
            }
        }

        /// <summary>Storms still flash and still charge lightning rods, but a strike that would land on the farm does nothing.</summary>
        private static bool Lightning_Prefix(int time_of_day)
        {
            if (!On(QLightning))
                return true;
            Random random = Utility.CreateRandom(Game1.uniqueIDForThisGame, Game1.stats.DaysPlayed, time_of_day);
            Farm farm = Game1.getFarm();
            if (random.NextDouble() < 0.125 + Game1.player.team.AverageDailyLuck() + Game1.player.team.AverageLuckLevel() / 100.0)
            {
                var strike = new Farm.LightningStrikeEvent { bigFlash = true };
                var rods = farm.objects.Pairs.Where(p => p.Value.QualifiedItemId == "(BC)9").Select(p => p.Key).ToList();
                for (int i = 0; i < 2 && rods.Count > 0; i++)
                {
                    Vector2 tile = rods[random.Next(rods.Count)];
                    SObject rod = farm.objects[tile];
                    if (rod.heldObject.Value != null)
                        continue;
                    rod.heldObject.Value = ItemRegistry.Create<SObject>("(O)787");
                    rod.minutesUntilReady.Value = Utility.CalculateMinutesUntilMorning(Game1.timeOfDay);
                    rod.shakeTimer = 1000;
                    strike.createBolt = true;
                    strike.boltPosition = tile * 64f + new Vector2(32f, 0f);
                    break;
                }
                farm.lightningStrikeEvent.Fire(strike);
            }
            else if (random.NextDouble() < 0.1)
                farm.lightningStrikeEvent.Fire(new Farm.LightningStrikeEvent { smallFlash = true });
            return false;
        }

        private static bool IsFarmLike(GameLocation location) => location is Farm || location.IsFarm;

        private static bool SpawnWeeds_Prefix(GameLocation __instance) => !(On(QNoWeeds) && IsFarmLike(__instance));

        /// <summary>Remember where the farm's trees stand before the night, so seeds that wild trees drop overnight can be taken away.</summary>
        private static void LocationDay_Prefix(GameLocation __instance, out HashSet<Vector2>? __state)
        {
            __state = null;
            if (On(QNoSeeds) && __instance is Farm)
                __state = new HashSet<Vector2>(__instance.terrainFeatures.Pairs.Where(p => p.Value is Tree).Select(p => p.Key));
        }

        private static void LocationDay_Postfix(GameLocation __instance, HashSet<Vector2>? __state)
        {
            if (__state == null)
                return;
            foreach (var pair in __instance.terrainFeatures.Pairs.ToList())
                if (pair.Value is Tree tree && tree.growthStage.Value == 0 && !__state.Contains(pair.Key))
                    __instance.terrainFeatures.Remove(pair.Key);
        }

        private static void DirtDecay_Postfix(GameLocation __instance, Vector2 tile, ref double __result)
        {
            // wild onions and ginger grow in a patch of soil of their own: that still goes away
            if (On(QSoil) && !(__instance.terrainFeatures.TryGetValue(tile, out var feature) && feature is HoeDirt { crop: { } crop } && crop.forageCrop.Value))
                __result = 0;
        }

        /// <summary>On the first day of a season the game also clears most of the farm's empty soil, apart from the nightly decay.</summary>
        private static IEnumerable<CodeInstruction> NewMonth_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var clear = code.Where(i => i.operand is System.Reflection.MethodInfo { Name: "RemoveWhere" }).ToList();
            if (clear.Count != 1)
                throw new InvalidOperationException($"expected one place that clears soil, found {clear.Count}");
            clear[0].opcode = System.Reflection.Emit.OpCodes.Call;
            clear[0].operand = AccessTools.Method(typeof(SpecialsModule), nameof(ClearEmptySoil));
            return code;
        }

        private static int ClearEmptySoil(NetVector2Dictionary<TerrainFeature, NetRef<TerrainFeature>> features, Func<KeyValuePair<Vector2, TerrainFeature>, bool> match)
            => On(QSoil) ? 0 : features.RemoveWhere(match);

        private static bool ApplySprinkler_Prefix(SObject __instance, Vector2 tile)
        {
            if (!On(QSprinkler))
                return true;
            GameLocation? location = __instance.Location;
            if (location == null || location.doesTileHavePropertyNoNull((int)tile.X, (int)tile.Y, "NoSprinklers", "Back") != "T")
                return true; // ordinary tiles: the game (and other mods) handle it
            if (location != null && location.terrainFeatures.TryGetValue(tile, out var feature) && feature is HoeDirt dirt && dirt.state.Value != 2)
                dirt.state.Value = 1;
            return false;
        }

        private static void Placement_Prefix(SObject __instance) => placingSprinkler = On(QSprinkler) && __instance.IsSprinkler();

        private static Exception? Placement_Finalizer(Exception? __exception)
        {
            placingSprinkler = false;
            return __exception;
        }

        private static bool TileProperty_Prefix(string propertyName, ref string __result)
        {
            if (!placingSprinkler || propertyName != "NoSprinklers")
                return true;
            __result = "";
            return false;
        }

        /// <summary>Animals graze the grass down to a single tuft instead of eating it away.</summary>
        private static void GrassEaten_Postfix(Grass __instance, ref bool __result)
        {
            if (__result && On(QGrassKeep))
            {
                __instance.numberOfWeeds.Value = 1;
                __result = false;
            }
        }

        private static bool LoseItems_Prefix(Farmer __instance, ref int __result)
        {
            if (!On(QKeep))
                return true;
            __instance.itemsLostLastDeath.Clear();
            __result = 0;
            return false;
        }

        /// <summary>The mine and hospital rescue work out the fee from your gold: hide the gold for that moment so the fee is zero, then give it back.</summary>
        private static void Death_Prefix(out int __state)
        {
            __state = -1;
            if (On(QKeep) && !Game1.dialogueUp)
            {
                __state = Game1.player.Money;
                Game1.player.Money = 0;
            }
        }

        /// <summary>If the rescue throws (another mod's patch, say), the gold we hid still comes back.</summary>
        private static Exception? Death_Finalizer(Exception? __exception, int __state)
        {
            if (__exception != null && __state >= 0 && Game1.player.Money == 0)
                Game1.player.Money = __state;
            return __exception;
        }

        private static void Death_Postfix(int __state)
        {
            if (__state >= 0)
                Game1.player.Money = __state;
        }

        private static int FadeTimes => FadeFactor[Pick(QFades, FadeChoices.Length)];

        private static bool FadeSkipped => Game1.eventUp || Game1.farmEvent != null;

        private static void FadeAlpha_Postfix(ScreenFade __instance, GameTime time)
        {
            int times = FadeTimes;
            if (times <= 1 || FadeSkipped)
                return;
            float step = 0.0019f * time.ElapsedGameTime.Milliseconds * (times - 1);
            if (__instance.fadeIn)
                __instance.fadeToBlackAlpha += step;
            else if (!Game1.messagePause && !Game1.dialogueUp)
                __instance.fadeToBlackAlpha -= step;
            // no clamping here: the game ends a fade only once the value passes its own limits (above 1 / below 0),
            // so pinning it to 0..1 left the screen black forever
        }

        private static void GlobalFade_Prefix(ref float fadeSpeed)
        {
            if (!FadeSkipped)
                fadeSpeed *= FadeTimes;
        }

        private static bool IsMuted(string cue) => cue switch
        {
            "seagulls" => On(QMuteGulls),
            "crow" => On(QMuteCrows),
            "dog_bark" or "dog_pant" => On(QMuteDogs),
            "cat" or "purr" => On(QMuteCats),
            "cluck" or "rooster" => On(QMuteHens),
            _ => false,
        };

        private static bool PlaySound_Prefix(string cueName, ref ICue cue, ref bool __result)
        {
            if (cueName == null || !IsMuted(cueName))
                return true;
            cue = new DummyCue();
            __result = false;
            return false;
        }

        /// <summary>Open the shop at its counter even when the keeper has stepped away. Opening hours still apply.</summary>
        private static void OpenShop_Prefix(ref bool forceOpen)
        {
            if (On(QSelfServe))
                forceOpen = true;
        }

        /// <summary>Click a place on the game's own map to go there. Works for every area the map knows, modded ones too.</summary>
        private static bool MapClick_Prefix(MapPage __instance, int x, int y)
        {
            if (!On(QMapWarp) || Game1.eventUp || Game1.CurrentEvent != null)
                return true;
            try
            {
                StardewValley.WorldMaps.MapAreaPosition? best = null;
                Rectangle bestRect = Rectangle.Empty;
                foreach (var area in __instance.mapAreas)
                {
                    foreach (var position in area.GetWorldPositions())
                    {
                        Rectangle rect = position.GetPixelArea();
                        rect.Offset(__instance.mapBounds.X, __instance.mapBounds.Y);
                        if (!rect.Contains(x, y) || (best != null && rect.Width * rect.Height >= bestRect.Width * bestRect.Height))
                            continue;
                        string? name = position.Data.LocationName ?? position.Data.LocationNames?.FirstOrDefault();
                        if (string.IsNullOrEmpty(name) || Game1.getLocationFromName(name) == null)
                            continue;
                        best = position;
                        bestRect = rect;
                    }
                }
                if (best == null)
                    return true;

                string target = best.Data.LocationName ?? best.Data.LocationNames!.First();
                GameLocation location = Game1.getLocationFromName(target);
                Rectangle tiles = best.Data.TileArea;
                if (tiles.Width <= 0 || tiles.Height <= 0)
                    tiles = new Rectangle(0, 0, location.Map.Layers[0].LayerWidth, location.Map.Layers[0].LayerHeight);
                float rx = (x - bestRect.X) / (float)Math.Max(1, bestRect.Width);
                float ry = (y - bestRect.Y) / (float)Math.Max(1, bestRect.Height);
                Point aim = new(tiles.X + (int)(rx * tiles.Width), tiles.Y + (int)(ry * tiles.Height));
                if (location != Game1.currentLocation)
                {
                    // the game only puts a repaired bridge or a new path on the map when you walk in
                    try
                    {
                        location.MakeMapModifications();
                    }
                    catch (Exception ex)
                    {
                        Monitor.LogOnce($"Map click teleport: couldn't bring {target} up to date first: {ex.Message}", LogLevel.Trace);
                    }
                }
                Point tile = OpenTileNear(location, aim);
                Game1.exitActiveMenu();
                Game1.playSound("wand");
                Game1.warpFarmer(target, tile.X, tile.Y, 2);
                return false;
            }
            catch (Exception ex)
            {
                Monitor.Log($"Map click teleport failed: {ex.Message}", LogLevel.Trace);
                return true;
            }
        }

        /// <summary>The free tile nearest to where you clicked from which you can walk out of the place again.</summary>
        private static Point OpenTileNear(GameLocation location, Point aim)
        {
            var walkable = TilesWithWayOut(location);
            Point? best = null;
            long bestFar = long.MaxValue;
            foreach (bool strict in new[] { true, false })
            {
                foreach (var tile in walkable)
                {
                    long dx = tile.X - aim.X, dy = tile.Y - aim.Y, far = dx * dx + dy * dy;
                    if (far >= bestFar || IsTrigger(location, tile) || strict && !location.CanSpawnCharacterHere(new Vector2(tile.X, tile.Y)))
                        continue;
                    best = tile;
                    bestFar = far;
                }
                if (best != null)
                    return best.Value;
            }
            return aim;
        }

        /// <summary>Standing here would send you somewhere else or start something at once.</summary>
        private static bool IsTrigger(GameLocation location, Point tile)
            => location.warps.Any(w => w.X == tile.X && w.Y == tile.Y) || location.doesTileHaveProperty(tile.X, tile.Y, "TouchAction", "Back") != null;

        /// <summary>Every tile connected on foot to a way out of the place.</summary>
        private static HashSet<Point> TilesWithWayOut(GameLocation location)
        {
            // first the exits that lead on, then any exit (the desert only has a shop and a cave), then the spot where you normally arrive
            var found = Connected(location, ExitTiles(location, leadOn: true));
            if (found.Count == 0)
                found = Connected(location, ExitTiles(location, leadOn: false));
            if (found.Count == 0)
                found = Connected(location, ArrivalTiles(location));
            if (found.Count == 0)
            {
                // no way out that we know of: at least the largest open part, not a gap between walls
                var seen = new HashSet<Point>();
                var layer = location.Map.Layers[0];
                for (int x = 0; x < layer.LayerWidth; x++)
                    for (int y = 0; y < layer.LayerHeight; y++)
                        if (!seen.Contains(new Point(x, y)) && Connected(location, new[] { new Point(x, y) }) is { Count: > 0 } part)
                        {
                            seen.UnionWith(part);
                            if (part.Count > found.Count)
                                found = part;
                        }
            }
            return found;
        }

        private static HashSet<Point> Connected(GameLocation location, IEnumerable<Point> starts)
        {
            var seen = new HashSet<Point>();
            var next = new Queue<Point>();
            void Visit(Point tile)
            {
                if (!seen.Contains(tile) && CanWalk(location, tile))
                {
                    seen.Add(tile);
                    next.Enqueue(tile);
                }
            }
            foreach (var start in starts)
                Visit(start);
            while (next.TryDequeue(out var at))
                foreach (var side in Sides)
                    Visit(at + side);
            return seen;
        }

        private static readonly Point[] Sides = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };

        /// <summary>People and animals move on and gates open, so those don't count as in the way.</summary>
        private static bool CanWalk(GameLocation location, Point at)
        {
            var tile = new Vector2(at.X, at.Y);
            if (!location.isTileOnMap(tile) || !location.isTilePassable(tile) || location.doesTileHaveProperty(at.X, at.Y, "TemporaryBarrier", "Back") != null)
                return false;
            if (location.objects.TryGetValue(tile, out var obj) && obj is Fence fence && fence.isGate.Value)
                return true;
            return !location.IsTileOccupiedBy(tile, CollisionMask.All & ~(CollisionMask.Characters | CollisionMask.Farmers), CollisionMask.All);
        }

        private static IEnumerable<Point> ExitTiles(GameLocation location, bool leadOn)
        {
            foreach (var warp in location.warps)
            {
                if (warp.npcOnly.Value || leadOn && !LeadsOn(location, warp.TargetName))
                    continue;
                var at = new Point(warp.X, warp.Y);
                yield return at;
                if (!CanWalk(location, at)) // most lie just outside the map
                    foreach (var side in Sides)
                        yield return at + side;
            }
            foreach (var (door, target) in location.doors.Pairs)
                if (!leadOn || LeadsOn(location, target))
                    yield return new Point(door.X, door.Y + 1);
            if (leadOn)
                yield break;
            // tiles that take you elsewhere when you step on them
            var layer = location.Map.Layers[0];
            for (int x = 0; x < layer.LayerWidth; x++)
                for (int y = 0; y < layer.LayerHeight; y++)
                    if (location.doesTileHaveProperty(x, y, "TouchAction", "Back")?.Contains("Warp") == true)
                        yield return new Point(x, y);
        }

        /// <summary>Whether you can get on from that place without coming back here: a shop or a cave with one door isn't a way out.</summary>
        private static bool LeadsOn(GameLocation from, string? name)
        {
            if (string.IsNullOrEmpty(name) || name.StartsWith("UndergroundMine", StringComparison.Ordinal) || name.StartsWith("VolcanoDungeon", StringComparison.Ordinal)
                || Game1.getLocationFromName(name) is not { } to)
                return false;
            return to.warps.Any(w => !w.npcOnly.Value && w.TargetName != from.Name && w.TargetName != to.Name)
                || to.doors.Values.Any(d => d != from.Name && d != to.Name);
        }

        /// <summary>Where you'd stand after coming in the usual way.</summary>
        private static IEnumerable<Point> ArrivalTiles(GameLocation location)
        {
            int x = -1, y = -1;
            Utility.getDefaultWarpLocation(location.Name, ref x, ref y);
            if (x >= 0 && y >= 0)
                yield return new Point(x, y);
            foreach (var other in Game1.locations)
                foreach (var warp in other.warps)
                    if (warp.TargetName == location.Name)
                        yield return new Point(warp.TargetX, warp.TargetY);
        }


        /************ ticks and mornings ************/

        private void UpdateQol(uint ticks)
        {
            try
            {
                this.UpdateQolInner(ticks);
            }
            catch (Exception ex)
            {
                Monitor.LogOnce($"Comfort switches: update failed.\n{ex}", LogLevel.Warn);
            }
        }

        private void UpdateQolInner(uint ticks)
        {
            if (ticks % 30 == 0)
            {
                bool keep = On(QKeep), legend = On(QLegend);
                if (this.lastKeep.HasValue && this.lastKeep != keep)
                    Mod.Helper.GameContent.InvalidateCache("Data/LocationContexts");
                if (this.lastLegend.HasValue && this.lastLegend != legend)
                    Mod.Helper.GameContent.InvalidateCache("Data/Locations");
                this.lastKeep = keep;
                this.lastLegend = legend;
            }
            if (!Context.IsWorldReady)
                return;
            Farmer player = Game1.player;

            // eating, drinking and fishing casts play faster
            float modifier = AnimModifier[Pick(QAnims, AnimChoices.Length)];
            bool busy = player.isEating || (player.UsingTool && player.CurrentTool is FishingRod);
            if (modifier < 1f && busy)
            {
                player.FarmerSprite.intervalModifier = modifier;
                this.animSped = true;
            }
            else if (this.animSped)
            {
                player.FarmerSprite.intervalModifier = 1f;
                this.animSped = false;
            }

            // tools charge up faster
            int charge = Pick(QCharge, ChargeChoices.Length);
            if (charge > 0 && player.toolHold.Value > 0)
                player.toolHold.Value = charge == 3 ? 1 : Math.Max(1, player.toolHold.Value - (int)(Game1.currentGameTime.ElapsedGameTime.TotalMilliseconds * charge));

            // dialogue text shows at once
            if (On(QText) && Game1.activeClickableMenu is DialogueBox box && !box.transitioning)
            {
                string text = box.getCurrentString();
                if (text != null && box.characterIndexInDialogue < text.Length)
                    box.finishTyping();
            }
        }

        private void QolDayStarted()
        {
            if (!Context.IsMainPlayer)
                return;
            if (On(QDoors))
                ClearAnimalDoors();
            int rounds = GrassRounds[Pick(QGrassSpread, GrassChoices.Length)];
            if (rounds > 0)
            {
                foreach (GameLocation location in Game1.locations.Where(IsFarmLike))
                    if (location.GetSeason() != Season.Winter)
                        location.growWeedGrass(rounds);
            }
        }

        /// <summary>Clear stones, twigs, weeds, stumps and wild saplings from the 3x2 tiles in front of every coop and barn door.</summary>
        private static void ClearAnimalDoors()
        {
            int cleared = 0;
            foreach (GameLocation location in Game1.locations.Where(IsFarmLike))
            {
                foreach (var building in location.buildings)
                {
                    if (building.animalDoor.X < 0 || building.GetIndoors() is not AnimalHouse)
                        continue;
                    int doorX = building.tileX.Value + building.animalDoor.X;
                    int doorY = building.tileY.Value + building.animalDoor.Y;
                    for (int x = doorX - 1; x <= doorX + 1; x++)
                    {
                        for (int y = doorY + 1; y <= doorY + 2; y++)
                        {
                            var tile = new Vector2(x, y);
                            if (location.objects.TryGetValue(tile, out SObject obj) && (obj.IsWeeds() || obj.IsBreakableStone() || obj.IsTwig()))
                            {
                                location.objects.Remove(tile);
                                cleared++;
                            }
                            if (location.terrainFeatures.TryGetValue(tile, out var feature) && feature is Tree tree && tree.growthStage.Value <= 1)
                            {
                                location.terrainFeatures.Remove(tile);
                                cleared++;
                            }
                            cleared += location.resourceClumps.RemoveWhere(c => c.GetType() == typeof(ResourceClump) && c.occupiesTile(x, y)); // stumps, logs, boulders; never giant crops
                        }
                    }
                }
            }
            if (cleared > 0)
                Monitor.Log($"Cleared {cleared} things from in front of animal doors.", LogLevel.Trace);
        }

        /************ actions ************/

        private static void LeaveFestival()
        {
            Game1.exitActiveMenu();
            DelayedAction.functionAfterDelay(() =>
            {
                if (Game1.CurrentEvent is { isFestival: true } festival && !festival.TryStartEndFestivalDialogue(Game1.player))
                    festival.forceEndFestival(Game1.player);
            }, 150);
        }

        /************ menu rows ************/

        private IEnumerable<MenuOption> QolRows()
        {
            var self = this;
            yield return Toggle(QLightning, "Lightning spares the farm",
                "Storm strikes on the farm do no damage to crops, trees, fruit trees or machines. Lightning rods still charge.",
                "storm lightning strike bolt crop damage rod protect", hostOnly: true, icon: "lightningsafe", available: () => self.IsPatched(QLightning));
            yield return Toggle(QNoWeeds, "No new debris on the farm",
                "No weeds, stones or twigs appear on the farm overnight or at the start of a season.",
                "overgrowth weeds stones twigs debris spawn clean", hostOnly: true, icon: "noweeds", available: () => self.IsPatched(QNoWeeds));
            yield return Toggle(QNoSeeds, "Wild trees don't spread",
                "Oak, maple, pine and other wild trees on the farm stop dropping seeds that sprout on your paths and fields. Seeds you plant still grow.",
                "tree seed spread sapling sprout overgrowth farm", hostOnly: true, icon: "noseeds", available: () => self.IsPatched(QNoSeeds));
            yield return Toggle(QSoil, "Tilled soil never decays",
                "Hoed soil stays hoed overnight and across seasons, even empty and dry.",
                "soil hoe dirt tilled decay grass revert", hostOnly: true, icon: "soilstay", available: () => self.IsPatched(QSoil));
            yield return Toggle(QSprinkler, "Sprinklers water sand too",
                "Sprinklers can be placed and work on every tile you can till, the sand of the Beach farm and modded farms included.",
                "sprinkler sand beach farm water tillable", hostOnly: true, icon: "sprinklersand", available: () => self.IsPatched(QSprinkler));
            yield return Toggle(QDoors, "Keep animal doors clear",
                "Every morning on the farm, stones, twigs, weeds, stumps, logs, boulders and new tree sprouts in the 3x2 tiles in front of coop and barn doors are cleared so animals can get out. Grown trees and giant crops stay.",
                "animal door coop barn debris blocked stone clear", hostOnly: true, icon: "animaldoor");
            yield return Toggle(QGrassKeep, "Grass grows back from grazing",
                "Animals graze grass down to one tuft instead of eating it away, so the field grows back.",
                "grass graze eat animals field keep", hostOnly: true, icon: "grasskeep", available: () => self.IsPatched(QGrassKeep));
            yield return new ChoiceOption(QGrassSpread, "Grass spreading", GrassChoices, () => Pick(QGrassSpread, GrassChoices.Length), v => Set(QGrassSpread, v))
            {
                Description = "Grass on the farm spreads faster overnight (not in winter). In multiplayer, the host's setting counts.",
                Keywords = "grass spread grow field farm",
                Icon = "item:(O)297",
            };

            yield return Toggle(QKeep, "Keep items and gold",
                "Fainting in the mines or from exhaustion costs no items and no gold, and passing out at 2am is free.",
                "faint pass out death mines items gold money lose keep 2am", icon: "keepitems", available: () => self.IsPatched(QKeep));
            yield return new ChoiceOption(QAnims, "Faster animations", AnimChoices, () => Pick(QAnims, AnimChoices.Length), v => Set(QAnims, v))
            {
                Description = "Eating, drinking and casting a fishing rod play faster.",
                Keywords = "animation eat drink fishing cast fast speed",
                Icon = "fastanim",
            };
            yield return new ChoiceOption(QCharge, "Tool charging", ChargeChoices, () => Pick(QCharge, ChargeChoices.Length), v => Set(QCharge, v))
            {
                Description = "How fast the hoe and watering can charge up when you hold the button.",
                Keywords = "tool charge hold hoe watering can power fast",
                Icon = "toolcharge",
            };
            yield return Toggle(QText, "Instant dialogue text",
                "Dialogue shows at once instead of typing out letter by letter. Close to the game's own Dialogue Typing option (Options > Audio/Text); this one also works in cutscenes and letters, and one click closes a box.",
                "dialogue text instant typing speed talk", icon: "instanttext");
            yield return new ChoiceOption(QFades, "Map fades", FadeChoices, () => Pick(QFades, FadeChoices.Length), v => Set(QFades, v))
            {
                Description = "Shorter black fades when you go through a door or change maps. Cutscenes keep their own timing.",
                Keywords = "fade transition warp door black screen fast",
                Icon = "fastfade",
                Available = () => self.IsPatched(QFades),
            };

            yield return Toggle(QMuteGulls, "Mute seagulls", "No seagull cries at the beach and in town.",
                "sound mute seagull bird beach quiet", icon: "mutesound", available: () => self.IsPatched(QMuteGulls));
            yield return Toggle(QMuteCrows, "Mute crows", "No crow caws.",
                "sound mute crow bird quiet", icon: "mutesound", available: () => self.IsPatched(QMuteGulls));
            yield return Toggle(QMuteDogs, "Mute dogs", "No barking or panting from dogs.",
                "sound mute dog bark pet quiet", icon: "mutesound", available: () => self.IsPatched(QMuteGulls));
            yield return Toggle(QMuteCats, "Mute cats", "No meowing or purring from cats.",
                "sound mute cat meow purr pet quiet", icon: "mutesound", available: () => self.IsPatched(QMuteGulls));
            yield return Toggle(QMuteHens, "Mute chickens", "No clucking from chickens.",
                "sound mute chicken cluck rooster coop quiet", icon: "mutesound", available: () => self.IsPatched(QMuteGulls));

            yield return Toggle(QLegend, "Legendary fish: no catch limit",
                "Legendary fish keep biting after you've caught them once.",
                "legendary fish catch again crimsonfish angler legend glacierfish mutant carp", hostOnly: true, icon: "item:(O)159");
            yield return Toggle(QSelfServe, "Self serve",
                "Shop at the counter while the shop is open, even when the shopkeeper has stepped away.",
                "shop counter keeper away buy self serve pierre", icon: "selfserve", available: () => self.IsPatched(QSelfServe));
            yield return Toggle(QMapWarp, "Click the map to travel",
                "Click a place on the game's own map (M) to go there. Works for modded areas that add themselves to the map.",
                "map teleport warp click travel world map", icon: "mapwarp", available: () => self.IsPatched(QMapWarp));
            yield return new ActionsOption("qol.events.leave", "Leave the festival",
                Do("Leave now", LeaveFestival))
            {
                Description = "Go home from a festival whenever you like (in multiplayer everyone has to agree, as usual).",
                Keywords = "festival leave exit early go home",
                Icon = "festival",
                Available = () => Game1.CurrentEvent?.isFestival == true,
            };
        }
    }
}
