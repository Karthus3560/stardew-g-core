using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Monsters;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>Monsters page: spawn any monster type around the player, and clear them again.</summary>
    internal sealed class MonstersModule : FeatureModule
    {
        /// <summary>modData key marking monsters this page spawned.</summary>
        public const string SpawnedKey = "ValleyTools/Spawned";

        private const string LootPatch = "monsters.lootpatch";
        private const string KeyAmount = "monsters.amount";
        private const string KeyStrength = "monsters.strength";
        private const string KeyLoot = "monsters.loot";

        private const int MinSpawnDistance = 2;
        private const int MaxSpawnDistance = 8;

        private static MonstersModule instance = null!;

        public override string Id => "monsters";
        public override string Name => "Monsters";
        public override string Icon => "monster";

        public MonstersModule()
        {
            instance = this;
        }

        private static int Amount => Math.Clamp(Val(KeyAmount, 3), 1, 20);
        private static int Strength => Math.Clamp(Val(KeyStrength, 1), 1, 10);
        private static bool DropLoot => Val(KeyLoot, 1) != 0;

        /************ page ************/

        public override IEnumerable<MenuOption> Build()
        {
            yield return new HeaderOption("Spawning");
            yield return Slider(KeyAmount, "Amount per spawn", 1, 20, 3, v => v == 1 ? Tr.T("1 monster") : Tr.F($"{v} monsters"),
                "How many monsters each Spawn button creates.", "count number", hostOnly: true, icon: "spawner");
            yield return Slider(KeyStrength, "Stronger spawns", 1, 10, 1, v => v == 1 ? Tr.T("Normal") : Tr.F($"x{v} health & damage"),
                "Multiply the health and damage of monsters you spawn.", "health damage hard difficulty", hostOnly: true, icon: "swordplus");
            yield return new ToggleOption(KeyLoot, "Spawned monsters drop loot", () => DropLoot, v => Set(KeyLoot, v))
            {
                Description = "When off, monsters you spawned drop no items (ladders still appear in the mines).",
                Keywords = "drops items loot",
                HostOnly = true,
                Icon = "chest",
                Available = () => this.IsPatched(LootPatch),
            };
            yield return new ActionsOption("monsters.clear", "Clear monsters here",
                Do("Spawned only", () => Clear(spawnedOnly: true), "dwop"),
                Do("All monsters", () => Clear(spawnedOnly: false), "dwop"))
            {
                Description = "Remove monsters in this location: only the ones you spawned, or all of them (slime hutch slimes are kept).",
                Keywords = "remove kill despawn",
                HostOnly = true,
                Icon = "broom",
            };
            yield return new NoteOption("monsters.note", "Spawned monsters chase you anywhere and vanish overnight.");

            foreach (string group in MonstersCatalog.Groups)
            {
                yield return new HeaderOption(group);
                foreach (var kind in MonstersCatalog.All.Where(k => k.Group == group))
                    yield return new MonsterOption(kind, () => Amount);
            }

            foreach (string group in MonstersCatalog.Addon.Select(k => k.Group).Distinct().ToList())
            {
                yield return new HeaderOption(group);
                foreach (var kind in MonstersCatalog.Addon.Where(k => k.Group == group))
                    yield return new MonsterOption(kind, () => Amount);
            }

            yield return new HeaderOption(MonstersModded.Group);
            var modded = MonstersModded.All(Monitor);
            if (modded == null)
                yield return new NoteOption("monsters.modded.none", "Load a save to list monsters from other mods.");
            else if (modded.Count == 0)
                yield return new NoteOption("monsters.modded.none", "No monsters from other mods found.");
            else
            {
                foreach (var kind in modded)
                    yield return new MonsterOption(kind, () => Amount);
            }
        }

        /************ hooks ************/

        public override void Patch(Harmony harmony)
        {
            MonstersModded.Hook(Mod.Helper);
            this.TryPatch(LootPatch, () => harmony.Patch(
                AccessTools.Method(typeof(GameLocation), nameof(GameLocation.monsterDrop)),
                prefix: new HarmonyMethod(typeof(MonstersModule), nameof(MonsterDrop_Prefix))));
        }

        /// <summary>Skip the normal loot of monsters we spawned when loot is off. MineShaft's override still runs its ladder logic.</summary>
        private static bool MonsterDrop_Prefix(Monster monster)
        {
            bool run = true;
            Guard(instance, LootPatch, () =>
            {
                if (!DropLoot && monster != null && monster.modData.ContainsKey(SpawnedKey))
                    run = false;
            });
            return run;
        }

        /************ availability ************/

        private static bool IsTemporaryLevel(GameLocation location)
            => MineShaft.IsGeneratedLevel(location) || location is VolcanoDungeon;

        private static bool WorldReady
            => Context.IsWorldReady && Game1.currentLocation != null && !Game1.eventUp && !Game1.isFestival();

        public static bool CanSpawn(MonsterKind kind)
            => WorldReady
            && MonstersCatalog.HasData(kind)
            && (!kind.MineOnly || MineShaft.IsGeneratedLevel(Game1.currentLocation));

        /// <summary>Short reason shown after the row label when it can't be used.</summary>
        public static string WhyNot(MonsterKind kind, bool hostOnly)
        {
            if (hostOnly && !Ui.IsHost)
                return Tr.T("host only");
            if (!WorldReady)
                return Tr.T("not now");
            if (!MonstersCatalog.HasData(kind))
                return Tr.T("missing data");
            if (kind.MineOnly && !MineShaft.IsGeneratedLevel(Game1.currentLocation))
                return Tr.T("mine floors only");
            return Tr.T("unavailable");
        }

        /************ spawning ************/

        /// <summary>A monster used only to draw the row sprite (never added to a location).</summary>
        public static Monster CreatePreview(MonsterKind kind)
        {
            if (kind.Name == "Dwarvish Sentry")
            {
                // its constructor schedules a sound; build the plain monster for the picture instead
                var sentry = new Monster("Dwarvish Sentry", Vector2.Zero);
                sentry.Sprite.SpriteHeight = 16;
                sentry.Sprite.UpdateSourceRect();
                return sentry;
            }
            return kind.Create(Vector2.Zero);
        }

        public static void Spawn(MonsterKind kind, int count)
        {
            var location = Game1.currentLocation;
            var player = Game1.player;
            if (location == null || player == null || !CanSpawn(kind))
            {
                Game1.playSound("cancel");
                return;
            }

            var tiles = FindSpawnTiles(location, player.TilePoint, count);
            if (tiles.Count == 0)
            {
                FarmActions.Notify(Tr.T("No free space around you."));
                Game1.playSound("cancel");
                return;
            }

            bool temporary = IsTemporaryLevel(location);
            int strength = Strength;
            int spawned = 0;
            for (int i = 0; i < count; i++)
            {
                Vector2 tile = tiles[i % tiles.Count];
                // reuse tiles only when space runs out; nudge so they don't stack exactly
                Vector2 offset = i < tiles.Count ? Vector2.Zero : new Vector2(Game1.random.Next(-16, 17), Game1.random.Next(-16, 17));
                Monster monster;
                try
                {
                    monster = kind.Create(tile * 64f + offset);
                    monster.modData[SpawnedKey] = "1";
                    monster.focusedOnFarmers = true;
                    if (!temporary)
                        monster.wildernessFarmMonster = true; // the game removes these overnight, so they're never saved
                    if (strength > 1)
                    {
                        int health = Math.Max(1, monster.MaxHealth) * strength;
                        monster.MaxHealth = health;
                        monster.Health = health;
                        if (monster.DamageToFarmer > 0)
                            monster.DamageToFarmer *= strength;
                    }
                    monster.currentLocation = location;
                    location.characters.Add(monster);
                }
                catch (Exception ex)
                {
                    Monitor.Log($"Couldn't spawn monster '{kind.Name}' (data key '{kind.DataKey}').\n{ex}", LogLevel.Warn);
                    FarmActions.Notify(Tr.F($"Couldn't spawn {kind.Name}. See the SMAPI log."));
                    Game1.playSound("cancel");
                    break;
                }
                Poof(location, tile * 64f + offset);
                spawned++;
            }

            if (spawned > 0)
            {
                location.playSound("shadowpeep");
                FarmActions.Notify(spawned == 1 ? Tr.F($"Spawned a {kind.Name}.") : Tr.F($"Spawned {spawned} {kind.Name}s."));
            }
        }

        /// <summary>
        /// Walk outward from the player over walkable ground, so every result is reachable (never inside walls,
        /// water or behind cliffs). Returns shuffled tiles between <see cref="MinSpawnDistance"/> and <see cref="MaxSpawnDistance"/> steps away.
        /// </summary>
        private static List<Vector2> FindSpawnTiles(GameLocation location, Point start, int count)
        {
            var near = new List<Vector2>();
            var far = new List<Vector2>();
            var seen = new HashSet<Point> { start };
            var queue = new Queue<(Point Tile, int Depth)>();
            queue.Enqueue((start, 0));
            Point[] steps = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };

            while (queue.Count > 0 && seen.Count < 1200)
            {
                var (tile, depth) = queue.Dequeue();
                if (depth >= MinSpawnDistance && location.isCharacterAtTile(new Vector2(tile.X, tile.Y)) == null)
                    (depth <= 4 ? near : far).Add(new Vector2(tile.X, tile.Y));
                if (depth >= MaxSpawnDistance)
                    continue;
                foreach (var step in steps)
                {
                    var next = new Point(tile.X + step.X, tile.Y + step.Y);
                    if (seen.Contains(next))
                        continue;
                    seen.Add(next);
                    if (IsWalkable(location, next))
                        queue.Enqueue((next, depth + 1));
                }
            }

            // prefer tiles close by, spread out randomly
            Shuffle(near);
            Shuffle(far);
            var result = near.Concat(far).Take(Math.Max(1, count)).ToList();
            return result;
        }

        private static bool IsWalkable(GameLocation location, Point tile)
        {
            var v = new Vector2(tile.X, tile.Y);
            if (!location.isTileOnMap(v) || !location.hasTileAt(tile.X, tile.Y, "Back"))
                return false;
            if (location.isWaterTile(tile.X, tile.Y) || !location.isTilePassable(v))
                return false;
            if (location.doesTileHaveProperty(tile.X, tile.Y, "NPCBarrier", "Back") != null)
                return false;
            if (location.isTileOccupiedByFarmer(v) != null)
                return false;
            // solid things only: grass, flooring and other passables don't block
            var solid = CollisionMask.Buildings | CollisionMask.Furniture | CollisionMask.Objects | CollisionMask.TerrainFeatures | CollisionMask.LocationSpecific;
            return !location.IsTileOccupiedBy(v, solid, ignorePassables: CollisionMask.All);
        }

        private static void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Game1.random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        private static void Poof(GameLocation location, Vector2 pixel)
            => location.temporarySprites.Add(new TemporaryAnimatedSprite(5, pixel, Color.White, 8, false, 60f));

        /************ clearing ************/

        private static void Clear(bool spawnedOnly)
        {
            var location = Game1.currentLocation;
            if (location == null || !WorldReady)
            {
                Game1.playSound("cancel");
                return;
            }

            int removed = 0;
            for (int i = location.characters.Count - 1; i >= 0; i--)
            {
                if (location.characters[i] is not Monster monster)
                    continue;
                bool mine = monster.modData.ContainsKey(SpawnedKey);
                if (spawnedOnly && !mine)
                    continue;
                if (!mine && location is SlimeHutch && monster is GreenSlime)
                    continue; // keep the player's own slimes
                Poof(location, monster.Position);
                location.characters.RemoveAt(i);
                removed++;
            }

            if (removed > 0)
                location.playSound("monsterdead");
            string what = spawnedOnly ? "spawned monsters" : "monsters";
            FarmActions.Notify(removed == 0 ? Tr.F($"No {what} here.") : Tr.F($"Removed {removed} {(removed == 1 ? what.TrimEnd('s') : what)}."));
        }
    }
}
