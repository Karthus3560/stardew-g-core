using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Characters;
using StardewValley.Monsters;
using StardewValley.TerrainFeatures;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Harmony side of the Specials page.</summary>
    internal sealed partial class SpecialsModule
    {
        private const int BulletRadius = 6;

        public override void Patch(Harmony harmony)
        {
            HarmonyMethod H(string name) => new(AccessTools.Method(typeof(SpecialsModule), name));
            this.SetupRadiance(harmony);
            this.PatchReflections(harmony);
            this.PatchAmbience();
            this.PatchArcade(harmony);
            this.PatchQol(harmony);

            this.TryPatch(GoldenKey, () =>
            {
                PatchGoldenSources(harmony);
                harmony.Patch(AccessTools.Method(typeof(Crop), nameof(Crop.harvest)),
                    prefix: H(nameof(Harvest_Prefix)), postfix: H(nameof(Harvest_Postfix)), finalizer: H(nameof(Harvest_Finalizer)));
                harmony.Patch(AccessTools.Method(typeof(Farmer), nameof(Farmer.addItemToInventoryBool), new[] { typeof(Item), typeof(bool) }),
                    prefix: H(nameof(AddItem_Prefix)));
                harmony.Patch(AccessTools.Method(typeof(GameLocation), nameof(GameLocation.checkAction), new[] { typeof(xTile.Dimensions.Location), typeof(xTile.Dimensions.Rectangle), typeof(Farmer) }),
                    prefix: H(nameof(CheckAction_Prefix)), finalizer: H(nameof(CheckAction_Finalizer)));
                harmony.Patch(AccessTools.Method(typeof(GameLocation), nameof(GameLocation.OnHarvestedForage)),
                    postfix: H(nameof(Forage_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(Debris), nameof(Debris.collect)),
                    prefix: H(nameof(Collect_Prefix)), postfix: H(nameof(Collect_Postfix)));
            });

            this.TryPatch(BulletKey, () =>
            {
                // subclasses that override update() skip the base when slowed, so patch every override
                var args = new[] { typeof(GameTime), typeof(GameLocation) };
                int count = 0;
                foreach (var type in AccessTools.GetTypesFromAssembly(typeof(Monster).Assembly))
                {
                    if (type != typeof(Monster) && !type.IsSubclassOf(typeof(Monster)))
                        continue;
                    var method = AccessTools.DeclaredMethod(type, "update", args);
                    if (method == null || method.IsAbstract)
                        continue;
                    harmony.Patch(method, prefix: H(nameof(MonsterUpdate_Prefix)));
                    count++;
                }
                if (count == 0)
                    throw new InvalidOperationException("No monster update method found.");
            });

            this.TryPatch(BurstKey, () =>
                harmony.Patch(AccessTools.Method(typeof(HoeDirt), nameof(HoeDirt.plant)), postfix: H(nameof(Plant_Postfix))));

            this.TryPatch(NightKey, () =>
                harmony.Patch(AccessTools.Method(typeof(Game1), nameof(Game1.DrawWorld)), prefix: H(nameof(DrawWorld_Prefix))));
        }

        /************ night vision ************/
        // Game1.UpdateOther recomputes drawLighting every tick from the location's ambient/outdoor light, and DrawWorld
        // only renders and overlays the lightmap when it's set. Clearing it right before the world draws skips the
        // darkness for this frame only, so switching off is instant and nothing is ever written back.

        private static readonly Action nightStep = () => Game1.drawLighting = false;

        private static void DrawWorld_Prefix()
        {
            if (Game1.drawLighting && On(NightKey))
                Guard(self, NightKey, nightStep);
        }

        /************ golden touch ************/
        // Every item that reaches the inventory through a hand harvest, a forage pickup or a fresh drop (SpecialsGolden.cs) rolls once.
        // Bonus copies are handed out on the next tick (never from inside the game's own add-item call) and are
        // marked, so a bonus that has to be dropped on the ground can't roll again.

        private static readonly List<Item> golden = new();
        private static readonly ConditionalWeakTable<Item, object> goldenMade = new();
        private static readonly ConditionalWeakTable<Debris, Item> collectSnapshot = new();

        private static bool inHarvest;
        private static Item? harvestedItem;
        private static int checkActionDepth;

        private static bool GoldenRoll(Item? item)
        {
            int chance = Val(GoldenKey);
            if (chance <= 0 || item == null || goldenMade.TryGetValue(item, out _))
                return false;
            if (item.maximumStackSize() <= 1 || item is SObject { questItem.Value: true })
                return false;
            return Game1.random.NextDouble() < chance * 5 / 100.0;
        }

        private static Item Copy(Item item)
        {
            var copy = item.getOne();
            copy.Stack = Math.Max(1, item.Stack);
            return copy;
        }

        /// <summary>Golden touch for items the Junimo crew hands over outside the game's own pickup paths:
        /// roll once (before the item is stored) and queue a bonus copy for the player.</summary>
        internal static void RollGoldenFor(Item item)
        {
            if (Val(GoldenKey) <= 0)
                return;
            Guard(self, GoldenKey, () =>
            {
                if (GoldenRoll(item))
                    QueueGolden(Copy(item));
            });
        }

        private static void QueueGolden(Item item)
        {
            goldenMade.AddOrUpdate(item, true);
            golden.Add(item);
        }

        private void FlushGoldenBonuses()
        {
            making.Clear(); // always empty between ticks; this only matters if something went badly wrong
            if (golden.Count == 0 || Game1.player?.currentLocation == null)
                return;
            var items = golden.ToList();
            golden.Clear();
            Game1.player.currentLocation.playSound("dwoop");
            foreach (var item in items)
            {
                if (!Game1.player.addItemToInventoryBool(item))
                    Game1.createItemDebris(item, Game1.player.getStandingPosition(), -1, Game1.player.currentLocation);
            }
        }

        private static bool GoldenOff => Val(GoldenKey) <= 0;

        private static void Harvest_Prefix()
        {
            if (GoldenOff)
                return;
            inHarvest = true;
            harvestedItem = null;
        }

        private static void Harvest_Postfix(bool __result, JunimoHarvester junimoHarvester)
        {
            if (!__result || junimoHarvester != null || harvestedItem == null)
                return;
            var item = harvestedItem;
            Guard(self, GoldenKey, () =>
            {
                if (GoldenRoll(item))
                    QueueGolden(Copy(item));
            });
        }

        private static void Harvest_Finalizer()
        {
            inHarvest = false;
            harvestedItem = null;
        }

        private static void AddItem_Prefix(Farmer __instance, Item item)
        {
            // only the crop handed straight to the player; extra crops drop as debris and roll on pickup
            if (!GoldenOff && inHarvest && harvestedItem == null && item != null && __instance.IsLocalPlayer)
                harvestedItem = Copy(item);
        }

        private static void CheckAction_Prefix()
        {
            if (!GoldenOff)
                checkActionDepth++;
        }

        private static void CheckAction_Finalizer() => checkActionDepth = Math.Max(0, checkActionDepth - 1);

        private static void Forage_Postfix(Farmer who, SObject forage)
        {
            // only hand-picked forage: the hoe/scythe paths drop debris, which rolls when collected
            if (GoldenOff || checkActionDepth <= 0 || who == null || !who.IsLocalPlayer || forage == null)
                return;
            Guard(self, GoldenKey, () =>
            {
                if (GoldenRoll(forage))
                {
                    var bonus = forage.getOne();
                    bonus.Stack = 1;
                    QueueGolden(bonus);
                }
            });
        }

        private static void Collect_Prefix(Debris __instance, Farmer farmer)
        {
            collectSnapshot.Remove(__instance);
            if (Val(GoldenKey) <= 0 || farmer == null || !farmer.IsLocalPlayer || !IsFreshDrop(__instance))
                return;
            Guard(self, GoldenKey, () =>
            {
                if (__instance.debrisType.Value == Debris.DebrisType.ARCHAEOLOGY)
                    return;
                Item? item = __instance.item;
                if (item != null)
                {
                    if (!goldenMade.TryGetValue(item, out _))
                        collectSnapshot.Add(__instance, Copy(item));
                }
                else if (!string.IsNullOrEmpty(__instance.itemId.Value) && !(__instance.debrisType.Value == Debris.DebrisType.CHUNKS && __instance.chunkType.Value == 8))
                {
                    var made = ItemRegistry.Create(__instance.itemId.Value, 1, __instance.itemQuality, allowNull: true);
                    if (made != null)
                        collectSnapshot.Add(__instance, made);
                }
            });
        }

        private static void Collect_Postfix(Debris __instance, bool __result)
        {
            if (!collectSnapshot.TryGetValue(__instance, out var snapshot))
                return;
            collectSnapshot.Remove(__instance);
            if (!__result)
            {
                // the bag had room for part of the stack: that part rolls now, the rest when it's picked up
                int taken = snapshot.Stack - (__instance.item?.Stack ?? snapshot.Stack);
                if (taken <= 0)
                    return;
                snapshot.Stack = taken;
            }
            Guard(self, GoldenKey, () =>
            {
                if (GoldenRoll(snapshot))
                    QueueGolden(snapshot);
            });
        }

        /************ bullet time ************/

        private sealed class SlowState
        {
            public float Budget;
            public int Tick = -1;
            public bool Run = true;
        }

        private static readonly ConditionalWeakTable<Monster, SlowState> slowStates = new();
        private static readonly Action bulletStep = BulletStep;
        private static Monster? bulletMonster;
        private static bool bulletRun;

        private static bool MonsterUpdate_Prefix(Monster __instance)
        {
            if (!On(BulletKey) || !Game1.IsMasterGame || __instance == null)
                return true;
            bulletMonster = __instance;
            bulletRun = true;
            Guard(self, BulletKey, bulletStep);
            bulletMonster = null;
            return bulletRun;
        }

        /// <summary>Decide whether this monster updates this tick. Monsters near the player get a fraction of the ticks.</summary>
        private static void BulletStep()
        {
            var monster = bulletMonster!;
            var state = slowStates.GetValue(monster, _ => new SlowState());
            int tick = Game1.ticks;
            if (state.Tick == tick)
            {
                // an override and its base.update() in the same tick: same answer
                bulletRun = state.Run;
                return;
            }
            state.Tick = tick;

            var player = Game1.player;
            bool near = player?.currentLocation != null
                && monster.currentLocation == player.currentLocation
                && Vector2.Distance(monster.getStandingPosition(), player.getStandingPosition()) <= BulletRadius * Game1.tileSize;
            if (!near)
            {
                state.Budget = 0;
                state.Run = true;
            }
            else
            {
                float share = 1f - Math.Clamp(Val(BulletStrengthKey, 5), 1, 9) / 10f;
                state.Budget += share;
                state.Run = state.Budget >= 1f;
                if (state.Run)
                    state.Budget -= 1f;
            }
            bulletRun = state.Run;
        }

        /************ seed burst ************/

        private static bool bursting;

        private static void Plant_Postfix(HoeDirt __instance, Farmer who, bool isFertilizer, bool __result)
        {
            if (!__result || isFertilizer || bursting || who == null || !who.IsLocalPlayer || Val(BurstKey) <= 0)
                return;
            Guard(self, BurstKey, () =>
            {
                bursting = true;
                try
                {
                    SeedBurst(__instance, who);
                }
                finally
                {
                    bursting = false;
                }
            });
        }

        private static void SeedBurst(HoeDirt origin, Farmer who)
        {
            var seed = who.ActiveObject;
            var location = origin.Location;
            if (seed == null || seed.Category != SObject.SeedsCategory || location == null)
                return;
            // ignore garden pots: only soil lying in the location itself spreads
            Vector2 center = origin.Tile;
            if (!location.terrainFeatures.TryGetValue(center, out var feature) || feature != origin)
                return;

            int radius = Math.Clamp(Val(BurstKey), 0, 4);
            int shape = Math.Clamp(Val(BurstShapeKey), 0, 2); // 0 auto (trellis crops in a line), 1 square, 2 line
            bool line = shape == 2 || (shape == 0 && origin.crop?.raisedSeeds.Value == true);
            var tiles = new List<Vector2>();
            if (line)
            {
                // follow the row away from the player: as many tiles as the square would cover, stopping at the first gap
                Vector2 step = LineDirection(who, center);
                int max = (radius * 2 + 1) * (radius * 2 + 1) - 1;
                for (int i = 1; i <= max; i++)
                {
                    var t = center + step * i;
                    if (!location.terrainFeatures.TryGetValue(t, out var f) || f is not HoeDirt d || d.crop != null || location.objects.ContainsKey(t))
                        break;
                    tiles.Add(t);
                }
            }
            else
            {
                for (int x = -radius; x <= radius; x++)
                    for (int y = -radius; y <= radius; y++)
                        if (x != 0 || y != 0)
                            tiles.Add(center + new Vector2(x, y));
                tiles.Sort((a, b) => Vector2.DistanceSquared(a, center).CompareTo(Vector2.DistanceSquared(b, center)));
            }

            foreach (var tile in tiles)
            {
                // keep one seed: the game takes it for the planting that started this
                if (seed.Stack <= 1)
                    break;
                if (!location.terrainFeatures.TryGetValue(tile, out var tf) || tf is not HoeDirt dirt || dirt.crop != null)
                    continue;
                if (location.objects.ContainsKey(tile))
                    continue;
                string seedId = Crop.ResolveSeedId(seed.ItemId, location); // mixed seeds roll per tile
                if (!dirt.canPlantThisSeedHere(seedId))
                    continue;
                if (dirt.plant(seedId, who, false))
                    seed.Stack--;
            }
        }

        /// <summary>Which way a planted line runs: from the player toward the planted tile when they line up, otherwise the way the player faces.</summary>
        private static Vector2 LineDirection(Farmer who, Vector2 planted)
        {
            var me = who.Tile;
            float dx = planted.X - me.X, dy = planted.Y - me.Y;
            if (dx != 0 && dy == 0)
                return new Vector2(Math.Sign(dx), 0);
            if (dy != 0 && dx == 0)
                return new Vector2(0, Math.Sign(dy));
            return who.FacingDirection switch
            {
                0 => new Vector2(0, -1),
                1 => new Vector2(1, 0),
                3 => new Vector2(-1, 0),
                _ => new Vector2(0, 1),
            };
        }
    }
}
