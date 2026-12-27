using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Monsters;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>Mines page: floor jump, ladders, richer rocks and monster crowd control.</summary>
    internal sealed class MinesModule : FeatureModule
    {
        private const string LadderPatch = "mines.ladderpatch";
        private const string OrePatch = "mines.orepatch";
        private const string BombPatch = "mines.bombpatch";
        private const string InfestedPatch = "mines.infestedpatch";

        /// <summary>Mine level the next floor load turns into an infested floor (0 = none).</summary>
        private static int forceInfestedLevel;

        private const string KeyFloor = "mines.floor";
        private const string KeyArea = "mines.area";
        private const string KeyRockLadder = "mines.rockladder";
        private const string KeyShowLadders = "mines.showladders";
        private const string KeyOre = "mines.oremult";
        private const string KeyMonsters = "mines.monsters";
        private const string KeyVolcanoFloor = "mines.volcanofloor";
        private const string KeyInfiniteBombs = "mines.infbombs";

        private const int AreaVolcano = 2;

        private const int LadderTile = 173;
        private const int ShaftTile = 174;
        private const int SkullCavernOffset = 120;

        private static readonly string[] AreaNames = { "The Mines", "Skull Cavern", "Volcano Dungeon" };
        private static readonly string[] MonsterModes = { "Off", "Repel", "Attract" };

        /// <summary>Geodes (normal, frozen, magma, omni) count as "ore" for the multiplier.</summary>
        private static readonly HashSet<string> Geodes = new() { "(O)535", "(O)536", "(O)537", "(O)749" };

        private static MinesModule instance = null!;

        /// <summary>Set while the local player places a bomb, so the item isn't used up.</summary>
        private static bool keepBomb;

        /// <summary>Ladder (false) and shaft (true) tiles found on the current floor.</summary>
        private readonly List<(Point Tile, bool Shaft)> exits = new();
        private GameLocation? scannedLocation;

        public override string Id => "mines";
        public override string Name => "Mines";
        public override string Icon => "pickaxe";

        public MinesModule()
        {
            instance = this;
        }

        /************ hooks ************/

        public override void Patch(Harmony harmony)
        {
            this.TryPatch(InfestedPatch, () => harmony.Patch(
                AccessTools.Method(typeof(MineShaft), "chooseLevelType"),
                postfix: new HarmonyMethod(typeof(MinesModule), nameof(ChooseLevelType_Postfix))));

            this.TryPatch(LadderPatch, () => harmony.Patch(
                AccessTools.Method(typeof(MineShaft), nameof(MineShaft.checkStoneForItems)),
                postfix: new HarmonyMethod(typeof(MinesModule), nameof(CheckStoneForItems_Postfix))));

            this.TryPatch(OrePatch, () => harmony.Patch(
                AccessTools.Method(typeof(GameLocation), nameof(GameLocation.OnStoneDestroyed)),
                prefix: new HarmonyMethod(typeof(MinesModule), nameof(OnStoneDestroyed_Prefix)),
                postfix: new HarmonyMethod(typeof(MinesModule), nameof(OnStoneDestroyed_Postfix))));

            this.TryPatch(BombPatch, () =>
            {
                harmony.Patch(
                    AccessTools.Method(typeof(Utility), nameof(Utility.tryToPlaceItem)),
                    prefix: new HarmonyMethod(typeof(MinesModule), nameof(TryToPlaceItem_Prefix)),
                    finalizer: new HarmonyMethod(typeof(MinesModule), nameof(TryToPlaceItem_Finalizer)));
                harmony.Patch(
                    AccessTools.Method(typeof(Farmer), nameof(Farmer.reduceActiveItemByOne)),
                    prefix: new HarmonyMethod(typeof(MinesModule), nameof(ReduceActiveItemByOne_Prefix)));
            });
        }

        /// <summary>A jump that never reached its floor must not make a later visit (or another save) infested.</summary>
        public override void DayStarted() => forceInfestedLevel = 0;

        public override void Update(uint ticks)
        {
            var location = Game1.currentLocation;
            var player = Game1.player;
            if (location == null || player == null)
                return;

            if (On(KeyShowLadders))
            {
                if (ticks % 20 == 0 || !ReferenceEquals(location, this.scannedLocation))
                    this.ScanExits(location);
            }
            else if (this.scannedLocation != null)
            {
                this.exits.Clear();
                this.scannedLocation = null;
            }

            int mode = Val(KeyMonsters);
            if (mode != 0 && ticks % 6 == 0 && Ui.IsHost)
                PushMonsters(location, player, attract: mode == 2);
        }

        public override void RenderedWorld(SpriteBatch b)
        {
            if (!On(KeyShowLadders) || this.exits.Count == 0 || !ReferenceEquals(Game1.currentLocation, this.scannedLocation))
                return;

            var view = new Rectangle(0, 0, Game1.viewport.Width, Game1.viewport.Height);
            double ms = Game1.currentGameTime.TotalGameTime.TotalMilliseconds;
            float pulse = 0.7f + 0.3f * (float)Math.Sin(ms / 200.0);
            float bob = (float)Math.Sin(ms / 160.0) * 6f;

            foreach (var (tile, shaft) in this.exits)
            {
                Color color = (shaft ? new Color(255, 120, 60) : new Color(90, 220, 255)) * pulse;
                Vector2 screen = Game1.GlobalToLocal(Game1.viewport, new Vector2(tile.X * 64 + 32, tile.Y * 64 + 32));
                if (view.Contains((int)screen.X, (int)screen.Y))
                {
                    // corner brackets around the tile plus a bobbing down-arrow above it
                    var box = new Rectangle((int)screen.X - 36, (int)screen.Y - 36, 72, 72);
                    Brackets(b, box, color);
                    b.Draw(Game1.mouseCursors, new Vector2(screen.X, box.Y - 22 + bob), Ui.ArrowRight, color, MathHelper.PiOver2, new Vector2(6f, 5.5f), 3f, SpriteEffects.None, 1f);
                    string label = shaft ? "Shaft" : "Ladder";
                    var size = Ui.Measure(label);
                    Ui.Text(b, label, (int)(screen.X - size.X / 2), box.Bottom + 2, color);
                    continue;
                }

                // off screen: an arrow on the screen edge pointing toward it
                var center = new Vector2(view.Width / 2f, view.Height / 2f);
                var dir = screen - center;
                if (dir == Vector2.Zero)
                    continue;
                const float margin = 56f;
                float sx = (center.X - margin) / Math.Max(0.001f, Math.Abs(dir.X));
                float sy = (center.Y - margin) / Math.Max(0.001f, Math.Abs(dir.Y));
                var at = center + dir * Math.Min(sx, sy);
                float angle = (float)Math.Atan2(dir.Y, dir.X);
                b.Draw(Game1.mouseCursors, at, Ui.ArrowRight, color, angle, new Vector2(6f, 5.5f), 4f, SpriteEffects.None, 1f);
            }
        }

        public override IEnumerable<MenuOption> Build()
        {
            yield return new HeaderOption("Floor jump");
            yield return new ChoiceOption(KeyArea, "Area", AreaNames, () => Math.Clamp(Val(KeyArea), 0, AreaNames.Length - 1), v => Set(KeyArea, v))
            {
                Description = "Which dungeon the floor jump takes you to.",
                Keywords = "skull cavern desert mines volcano island ginger",
                Icon = "skull",
            };
            yield return Slider(KeyFloor, "Floor", 1, 120, 1, v => Tr.F($"Floor {v}"), Tr.T("The floor to jump to in the Mines or Skull Cavern."), "level depth elevator", icon: "minefloor", available: () => Val(KeyArea) != AreaVolcano);
            yield return Slider(KeyVolcanoFloor, "Volcano floor", 0, 9, 0, v => v == 0 ? Tr.T("Entrance") : v == 5 ? Tr.T("Floor 5 (rest stop)") : v == 9 ? Tr.T("Floor 9 (forge)") : Tr.F($"Floor {v}"),
                "The Volcano Dungeon floor to jump to (pick Volcano Dungeon as the area).", "volcano island ginger level", icon: "minefloor", available: () => Val(KeyArea) == AreaVolcano);
            yield return new ActionsOption("mines.go", "Jump to floor", Do("Go", JumpToFloor, "wand"))
            {
                Description = "Warps you straight to the chosen floor.",
                Keywords = "warp teleport floor elevator",
                Icon = "teleport",
            };

            yield return new ActionsOption("mines.infested", "Infested floor",
                Do("Mines", () => JumpToInfested(skull: false), "wand"),
                Do("Skull Cavern", () => JumpToInfested(skull: true), "wand"))
            {
                Description = "Warps you to a monster-infested floor (kill every monster to open the ladder), near the floor picked above. Good for testing monster mods.",
                Keywords = "warp teleport infested monster floor kill all test",
                HostOnly = true,
                Icon = "skull",
                Available = () => this.IsPatched(InfestedPatch),
            };

            yield return new HeaderOption("Danger mode");
            yield return new ToggleOption("mines.hardmines", "Dangerous Mines", () => Difficulty(skull: false) > 0, v => SetDifficulty(skull: false, v))
            {
                Description = "Turns on the harder Mines from Qi's quest: tougher monsters and better loot. Stays on until you turn it off.",
                Keywords = "hard difficulty qi danger quest",
                HostOnly = true,
                Icon = "skull",
                Available = () => Game1.netWorldState?.Value != null,
            };
            yield return new ToggleOption("mines.hardskull", "Dangerous Skull Cavern", () => Difficulty(skull: true) > 0, v => SetDifficulty(skull: true, v))
            {
                Description = "Turns on the harder Skull Cavern from Qi's quest (like the Skull Cavern shrine). Stays on until you turn it off.",
                Keywords = "hard difficulty qi danger quest shrine",
                HostOnly = true,
                Icon = "skull",
                Available = () => Game1.netWorldState?.Value != null,
            };
            yield return new NoteOption("mines.hardnote", "Host only. Floors you are already on keep their old difficulty; new floors use the new one.");

            yield return new HeaderOption("Digging & loot");
            yield return Toggle(KeyInfiniteBombs, "Infinite bombs", "Placing a cherry bomb, bomb or mega bomb doesn't use it up.", "bomb cherry mega explosive endless", icon: "bomb", available: () => this.IsPatched(BombPatch));

            yield return Toggle(KeyRockLadder, "Ladder in every rock", "Every rock you break opens a ladder (or sometimes a shaft in Skull Cavern).", "stone ladder chance descend", hostOnly: true, icon: "rockladder", available: () => this.IsPatched(LadderPatch));
            yield return Toggle(KeyShowLadders, "Show ladders and shafts", "Marks ladders and shafts on the floor, with edge arrows when they're off screen.", "highlight find exit hole", icon: "eye");

            yield return Slider(KeyOre, "Ore and geodes", 1, 10, 1, v => v <= 1 ? "Normal" : $"x{v}", "Multiplies the ore, coal, gems and geodes that rocks drop.", "drop multiplier minerals gems coal", icon: "iridium", available: () => this.IsPatched(OrePatch));

            yield return new HeaderOption("Monsters");
            yield return new ChoiceOption(KeyMonsters, "Monster pull", MonsterModes, () => Math.Clamp(Val(KeyMonsters), 0, 2), v => Set(KeyMonsters, v))
            {
                Description = "Repel pushes nearby monsters away; Attract draws every monster into a pack around you.",
                Keywords = "push pull repel attract magnet group",
                HostOnly = true,
                Icon = "magnet",
            };
        }

        /************ floor jump ************/

        private static void JumpToFloor()
        {
            if (!Context.IsWorldReady || Game1.player == null)
                return;
            if (Game1.eventUp || Game1.isFestival() || Game1.player.passedOut)
            {
                Game1.showRedMessage(Tr.T("Can't jump floors right now."));
                return;
            }

            if (Val(KeyArea) == AreaVolcano)
            {
                int volcanoLevel = Math.Clamp(Val(KeyVolcanoFloor), 0, 9);
                Game1.activeClickableMenu?.exitThisMenu(false);
                // y = 1 makes the level put you at its entrance
                Game1.warpFarmer(VolcanoDungeon.GetLevelName(volcanoLevel), 0, 1, 2);
                return;
            }

            int floor = Math.Clamp(Val(KeyFloor, 1), 1, 120);
            int level = Val(KeyArea) == 1 ? SkullCavernOffset + floor : floor;
            Game1.activeClickableMenu?.exitThisMenu(false);
            Game1.enterMine(level);
        }

        /************ infested floor ************/

        private static void JumpToInfested(bool skull)
        {
            if (!Context.IsWorldReady || Game1.player == null)
                return;
            if (Game1.eventUp || Game1.isFestival() || Game1.player.passedOut)
            {
                Game1.showRedMessage(Tr.T("Can't jump floors right now."));
                return;
            }

            // a floor already loaded today keeps its type, so pick the nearest one that isn't
            var loaded = new HashSet<int>(MineShaft.activeMines.Select(m => m.mineLevel));
            int wanted = Math.Clamp(Val(KeyFloor, 1), 1, 120);
            int? pick = null;
            for (int d = 0; d < 120 && pick == null; d++)
            {
                foreach (int floor in new[] { wanted + d, wanted - d })
                {
                    if (floor < 1 || floor > 120)
                        continue;
                    int level = skull ? SkullCavernOffset + floor : floor;
                    // the Mines only make infested floors on these levels (no elevator floors, no area transitions)
                    if (!skull && (floor < 6 || floor % 5 == 0 || floor % 40 < 6 || floor % 40 >= 30 || floor % 40 == 19))
                        continue;
                    if (skull && floor % 5 == 0)
                        continue;
                    if (loaded.Contains(level))
                        continue;
                    pick = level;
                    break;
                }
            }
            if (pick == null)
            {
                Game1.showRedMessage(Tr.T("No free floor to turn infested today."));
                return;
            }

            forceInfestedLevel = pick.Value;
            Game1.activeClickableMenu?.exitThisMenu(false);
            Game1.enterMine(pick.Value);
        }

        /// <summary>Make the floor we're jumping to an infested (monster) floor, before the game fills it.</summary>
        private static void ChooseLevelType_Postfix(MineShaft __instance)
        {
            Guard(instance, InfestedPatch, () =>
            {
                if (forceInfestedLevel == 0 || __instance.mineLevel != forceInfestedLevel)
                    return;
                forceInfestedLevel = 0;
                __instance.isSlimeArea = false;
                __instance.isDinoArea = false;
                __instance.isMonsterArea = true;
            });
        }

        /************ danger mode ************/

        private static int Difficulty(bool skull)
        {
            var state = Game1.netWorldState?.Value;
            if (state == null)
                return 0;
            return skull ? state.SkullCavesDifficulty : state.MinesDifficulty;
        }

        private static void SetDifficulty(bool skull, bool on)
        {
            var state = Game1.netWorldState?.Value;
            if (state == null || !Ui.IsHost)
                return;
            if (skull)
                state.SkullCavesDifficulty = on ? 1 : 0;
            else
                state.MinesDifficulty = on ? 1 : 0;
        }

        /************ infinite bombs ************/

        private static bool IsBomb(Item? item) => item?.QualifiedItemId is "(O)286" or "(O)287" or "(O)288";

        private static void TryToPlaceItem_Prefix(StardewValley.Object item)
        {
            keepBomb = false;
            Guard(instance, BombPatch, () => keepBomb = On(KeyInfiniteBombs) && IsBomb(item) && ReferenceEquals(Game1.player?.CurrentItem, item));
        }

        private static Exception? TryToPlaceItem_Finalizer(Exception? __exception)
        {
            keepBomb = false;
            return __exception;
        }

        private static bool ReduceActiveItemByOne_Prefix(Farmer __instance)
        {
            // skip the stack decrease only for the bomb being placed right now
            bool skip = false;
            if (keepBomb)
                Guard(instance, BombPatch, () => skip = __instance.IsLocalPlayer && IsBomb(__instance.CurrentItem));
            return !skip;
        }

        /************ ladders ************/

        private void ScanExits(GameLocation location)
        {
            this.exits.Clear();
            this.scannedLocation = location;
            if (location is not MineShaft)
                return;

            var layer = location.Map?.GetLayer("Buildings");
            if (layer == null)
                return;
            for (int x = 0; x < layer.LayerWidth; x++)
            {
                for (int y = 0; y < layer.LayerHeight; y++)
                {
                    int index = layer.Tiles[x, y]?.TileIndex ?? -1;
                    if (index == LadderTile || index == ShaftTile)
                        this.exits.Add((new Point(x, y), index == ShaftTile));
                }
            }
        }

        private static void Brackets(SpriteBatch b, Rectangle r, Color c)
        {
            const int len = 18;
            const int t = 4;
            // top-left, top-right, bottom-left, bottom-right
            Ui.Fill(b, new Rectangle(r.X, r.Y, len, t), c);
            Ui.Fill(b, new Rectangle(r.X, r.Y, t, len), c);
            Ui.Fill(b, new Rectangle(r.Right - len, r.Y, len, t), c);
            Ui.Fill(b, new Rectangle(r.Right - t, r.Y, t, len), c);
            Ui.Fill(b, new Rectangle(r.X, r.Bottom - t, len, t), c);
            Ui.Fill(b, new Rectangle(r.X, r.Bottom - len, t, len), c);
            Ui.Fill(b, new Rectangle(r.Right - len, r.Bottom - t, len, t), c);
            Ui.Fill(b, new Rectangle(r.Right - t, r.Bottom - len, t, len), c);
        }

        private static void CheckStoneForItems_Postfix(MineShaft __instance, int x, int y)
        {
            Guard(instance, LadderPatch, () =>
            {
                if (!On(KeyRockLadder) || !Ui.IsHost)
                    return;
                if (!__instance.shouldCreateLadderOnThisLevel() || __instance.mustKillAllMonstersToAdvance())
                    return;
                __instance.createLadderDown(x, y);
            });
        }

        /************ ore multiplier ************/

        private static void OnStoneDestroyed_Prefix(GameLocation __instance, out int __state)
        {
            __state = __instance.debris.Count;
        }

        private static void OnStoneDestroyed_Postfix(GameLocation __instance, int x, int y, Farmer who, int __state)
        {
            Guard(instance, OrePatch, () =>
            {
                int mult = Math.Clamp(Val(KeyOre, 1), 1, 10);
                if (mult <= 1 || __instance.debris.Count <= __state)
                    return;

                long owner = who?.UniqueMultiplayerID ?? 0;
                var dropped = __instance.debris.Skip(__state).Select(d => d?.itemId.Value).Where(IsOreDrop).ToList();
                foreach (string? id in dropped)
                {
                    for (int i = 1; i < mult; i++)
                        Game1.createObjectDebris(id, x, y, owner, __instance);
                }
            });
        }

        private static bool IsOreDrop(string? itemId)
        {
            if (string.IsNullOrEmpty(itemId))
                return false;
            var data = ItemRegistry.GetData(itemId);
            if (data?.ItemType?.Identifier != ItemRegistry.type_object)
                return false;
            if (data == null)
                return false;
            if (Geodes.Contains(data.QualifiedItemId))
                return true;
            // -15 ores, coal and bars; -2 gems; -12 minerals
            return data.Category is -15 or -2 or -12;
        }

        /************ monsters ************/

        private static void PushMonsters(GameLocation location, Farmer player, bool attract)
        {
            Vector2 standing = player.getStandingPosition();
            foreach (var monster in location.characters.OfType<Monster>().ToList())
            {
                if (monster == null || monster.Health <= 0 || monster.IsInvisible)
                    continue;
                float distance = Vector2.Distance(monster.getStandingPosition(), standing) / 64f;
                Vector2 away = Utility.getAwayFromPositionTrajectory(monster.GetBoundingBox(), standing);
                if (attract)
                {
                    if (distance > 2.5f)
                        monster.setTrajectory(-away * 0.45f);
                }
                else if (distance < 5f)
                    monster.setTrajectory(away * 0.6f);
            }
        }
    }
}
