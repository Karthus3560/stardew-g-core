using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Small chores done for you: no energy for tool swings that change nothing, gates that open as you walk up,
    /// animal doors that open in the morning and close once everyone is home. No page of its own (see <see cref="MenuLayout"/>).</summary>
    internal sealed partial class ChoresModule : FeatureModule
    {
        internal const string FreeMiss = "tools.freemiss";
        internal const string AutoGates = "farm.autogates";
        internal const string AutoDoors = "animals.autodoors";

        private static ChoresModule instance = null!;

        public override string Id => "chores";
        public override string Name => "Chores";
        public override string Icon => "hammer";
        public override bool HasPage => false;

        public ChoresModule()
        {
            instance = this;
        }

        /************ tool energy ************/

        public override void Patch(Harmony harmony)
        {
            this.PatchStamina(harmony);
            this.TryPatch(FreeMiss, () =>
            {
                foreach (var type in new[] { typeof(Hoe), typeof(Pickaxe), typeof(Axe), typeof(WateringCan) })
                {
                    harmony.Patch(AccessTools.DeclaredMethod(type, nameof(Tool.DoFunction)) ?? throw new InvalidOperationException($"{type.Name}.DoFunction not found."),
                        prefix: new HarmonyMethod(typeof(ChoresModule), nameof(DoFunction_Prefix)) { priority = Priority.First },
                        postfix: new HarmonyMethod(typeof(ChoresModule), nameof(DoFunction_Postfix)) { priority = Priority.Last });
                }
            });
        }

        private static readonly Func<Tool, Vector2, int, Farmer, List<Vector2>>? tilesAffected = MakeTilesAffected();

        private static Func<Tool, Vector2, int, Farmer, List<Vector2>>? MakeTilesAffected()
        {
            var method = AccessTools.Method(typeof(Tool), "tilesAffected", new[] { typeof(Vector2), typeof(int), typeof(Farmer) });
            if (method == null)
                return null;
            return (tool, tile, power, who) => (List<Vector2>)method.Invoke(tool, new object[] { tile, power, who })!;
        }

        internal sealed class Snapshot
        {
            public float Stamina;
            public long Signature;
        }

        private static void DoFunction_Prefix(Tool __instance, GameLocation location, int x, int y, int power, Farmer who, out Snapshot? __state)
        {
            __state = null;
            if (!On(FreeMiss) || who == null || !who.IsLocalPlayer || location == null)
                return;
            Snapshot? snap = null;
            Guard(instance, FreeMiss, () => snap = new Snapshot { Stamina = who.Stamina, Signature = Sign(__instance, location, x, y, power, who) });
            __state = snap;
        }

        private static void DoFunction_Postfix(Tool __instance, GameLocation location, int x, int y, int power, Farmer who, Snapshot? __state)
        {
            if (__state == null || who.Stamina >= __state.Stamina)
                return;
            Guard(instance, FreeMiss, () =>
            {
                if (Sign(__instance, location, x, y, power, who) == __state.Signature)
                    who.Stamina = __state.Stamina; // the swing changed nothing: give the energy back
            });
        }

        /// <summary>A fingerprint of everything the swing could change: the tiles it covers, the location's object and debris counts, and the can's water.</summary>
        private static long Sign(Tool tool, GameLocation loc, int x, int y, int power, Farmer who)
        {
            var center = new Vector2(x / 64, y / 64);
            List<Vector2> tiles;
            if ((tool is Hoe || tool is WateringCan) && tilesAffected != null)
                tiles = tilesAffected(tool, center, power, who);
            else
                tiles = new List<Vector2> { center };

            var h = new HashCode();
            h.Add(loc.objects.Count());
            h.Add(loc.terrainFeatures.Count());
            h.Add(loc.resourceClumps.Count);
            h.Add(loc.largeTerrainFeatures.Count);
            h.Add(loc.debris.Count);
            if (tool is WateringCan can)
                h.Add(can.WaterLeft);
            foreach (var t in tiles)
            {
                if (loc.objects.TryGetValue(t, out SObject obj))
                {
                    h.Add(RuntimeHelpers.GetHashCode(obj));
                    h.Add(obj.MinutesUntilReady);
                    h.Add(obj.QualifiedItemId);
                    if (obj is Fence fence)
                        h.Add(fence.health.Value);
                }
                if (loc.terrainFeatures.TryGetValue(t, out var tf))
                {
                    h.Add(RuntimeHelpers.GetHashCode(tf));
                    switch (tf)
                    {
                        case HoeDirt dirt:
                            h.Add(dirt.state.Value);
                            h.Add(dirt.crop != null);
                            h.Add(dirt.fertilizer.Value);
                            break;
                        case Tree tree:
                            h.Add(tree.health.Value);
                            h.Add(tree.growthStage.Value);
                            h.Add(tree.stump.Value);
                            break;
                        case FruitTree fruit:
                            h.Add(fruit.health.Value);
                            h.Add(fruit.stump.Value);
                            break;
                        case Grass grass:
                            h.Add(grass.numberOfWeeds.Value);
                            break;
                    }
                }
                var rect = new Rectangle((int)t.X * 64, (int)t.Y * 64, 64, 64);
                foreach (var clump in loc.resourceClumps)
                {
                    if (clump.getBoundingBox().Intersects(rect))
                        h.Add(clump.health.Value);
                }
                foreach (var feature in loc.largeTerrainFeatures)
                {
                    if (feature.getBoundingBox().Intersects(rect))
                    {
                        h.Add(RuntimeHelpers.GetHashCode(feature));
                        if (feature is Bush bush)
                            h.Add(bush.health);
                    }
                }
            }
            return h.ToHashCode();
        }

        /************ gates and animal doors ************/

        /// <summary>Gates this feature opened, with their location, to close once the player has walked on.</summary>
        private static readonly List<(GameLocation Loc, Fence Gate)> openedGates = new();

        public override void Update(uint ticks)
        {
            if (!Context.IsWorldReady || ticks % 6 != 0)
                return;
            if (On(AutoGates))
                Safe("Auto gates", UpdateGates);
            else if (openedGates.Count > 0)
                Safe("Auto gates", CloseOpenedGates); // switched off while gates stood open: shut them so animals stay in
            if (On(AutoDoors) && Context.IsMainPlayer && ticks % 60 == 0)
                Safe("Auto animal doors", () => UpdateDoors(Game1.timeOfDay));
        }

        private static void CloseOpenedGates()
        {
            foreach (var (_, gate) in openedGates)
                if (gate.gatePosition.Value != 0)
                    gate.toggleGate(false, false, Game1.player);
            openedGates.Clear();
        }

        private static void Safe(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Mod.LogOnce("chores-" + what, $"{what} failed: {ex}");
            }
        }

        private static void UpdateGates()
        {
            var player = Game1.player;
            var loc = player.currentLocation;
            if (loc == null || Game1.eventUp)
                return;
            var me = player.Tile;

            // open closed gates next to the player (including diagonals, so walking at an angle works)
            if (player.isMoving() || player.isRidingHorse())
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        var t = new Vector2((int)me.X + dx, (int)me.Y + dy);
                        if (loc.objects.TryGetValue(t, out SObject obj) && obj is Fence fence && fence.isGate.Value && fence.gatePosition.Value == 0)
                        {
                            fence.toggleGate(true, false, player);
                            openedGates.Add((loc, fence));
                        }
                    }
                }
            }

            // close the ones we opened once the player is two tiles away (or gone), unless someone stands in the gateway
            for (int i = openedGates.Count - 1; i >= 0; i--)
            {
                var (gateLoc, gate) = openedGates[i];
                if (!gateLoc.objects.TryGetValue(gate.TileLocation, out SObject still) || still != gate)
                {
                    openedGates.RemoveAt(i);
                    continue;
                }
                bool away = gateLoc != loc || Math.Max(Math.Abs(gate.TileLocation.X - me.X), Math.Abs(gate.TileLocation.Y - me.Y)) >= 2;
                if (!away || Blocked(gateLoc, gate.TileLocation))
                    continue;
                if (gate.gatePosition.Value != 0)
                    gate.toggleGate(false, false, player);
                openedGates.RemoveAt(i);
            }
        }

        private static bool Blocked(GameLocation loc, Vector2 tile)
        {
            var rect = new Rectangle((int)tile.X * 64, (int)tile.Y * 64, 64, 64);
            if (loc.farmers.Any(f => f.GetBoundingBox().Intersects(rect)))
                return true;
            if (loc.animals.Values.Any(a => a.GetBoundingBox().Intersects(rect)))
                return true;
            return false;
        }

        public override void DayStarted()
        {
            openedGates.Clear();
            if (!On(AutoDoors) || !Context.IsMainPlayer)
                return;
            // animals don't go out in rain, snow or winter anyway, so opening every morning is safe
            ForEachAnimalBuilding((building, _) =>
            {
                if (!building.animalDoorOpen.Value)
                    building.animalDoorOpen.Value = true;
            });
        }

        private static void UpdateDoors(int time)
        {
            if (time < 1800)
                return;
            ForEachAnimalBuilding((building, house) =>
            {
                if (!building.animalDoorOpen.Value)
                    return;
                var outside = house.animalsThatLiveHere
                    .Select(id => Utility.getAnimal(id))
                    .Where(a => a != null && a.currentLocation != house)
                    .ToList();
                if (outside.Count > 0)
                {
                    if (time < 2400)
                        return; // still walking home
                    foreach (var animal in outside)
                        animal!.warpHome(); // midnight: bring stragglers in before the door shuts
                }
                building.animalDoorOpen.Value = false;
            });
        }

        private static void ForEachAnimalBuilding(Action<Building, AnimalHouse> action)
        {
            Utility.ForEachBuilding(building =>
            {
                if (building.GetIndoors() is AnimalHouse house && building.GetData()?.AnimalDoor is { Width: > 0 })
                    action(building, house);
                return true;
            });
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            yield return StaminaRow();
            yield return Toggle(FreeMiss, "No energy for wasted swings", "Hoe, pickaxe, axe and watering can cost no energy when the swing changes nothing: hitting empty ground with the pickaxe or axe, hoeing tilled soil, watering soil that's already wet.",
                "energy stamina tool miss swing watering wet empty free", icon: "freemiss", available: () => this.IsPatched(FreeMiss));
            yield return Toggle(AutoGates, "Auto gates", "Gates open as you walk up to them and close behind you once you've passed, unless an animal or someone is standing in the gateway.",
                "gate fence open close automatic door", icon: "autogates");
            yield return Toggle(AutoDoors, "Auto animal doors", "Coop and barn animal doors open every morning. From 6pm each door closes once all its animals are inside; any still out at midnight are brought home first.",
                "animal door coop barn open close automatic night wolves", hostOnly: true, icon: "autodoors");
        }
    }
}
