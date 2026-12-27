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
using StardewValley.Tools;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Extra mine and combat cheats: x-ray rocks, elevator unlock, peaceful mines, auto-mine, life steal, attack aura,
    /// monster health bars and bigger damage numbers. No page of its own: the rows sit on Mines and Combat (see <see cref="MenuLayout"/>).</summary>
    internal sealed partial class MinesCombatExtras : FeatureModule
    {
        internal const string KeyXray = "mines.xray";
        internal const string KeyElevator = "mines.elevator";
        internal const string KeyPeaceful = "mines.peaceful";
        internal const string KeyAutoMine = "mines.automine";
        internal const string KeyLifeSteal = "combat.lifesteal";
        internal const string KeyAura = "combat.aura";
        internal const string KeyHpBars = "combat.hpbars";
        internal const string KeyBigNumbers = "combat.bignumbers";

        private const string LifeStealPatch = "minescombat.lifestealpatch";
        private const string NumbersPatch = "minescombat.numberspatch";

        private static readonly string[] HpBarModes = { "Off", "Hurt only", "All" };

        /// <summary>What each breakable stone is known to drop (by stone item id). Plain stones are left out: their drops are random.</summary>
        internal static readonly Dictionary<string, string> StoneDrops = new()
        {
            ["751"] = "(O)378", ["849"] = "(O)378",                       // copper
            ["290"] = "(O)380", ["850"] = "(O)380",                       // iron
            ["764"] = "(O)384", ["VolcanoGoldNode"] = "(O)384",           // gold
            ["765"] = "(O)386",                                           // iridium
            ["95"] = "(O)909",                                            // radioactive
            ["843"] = "(O)848", ["844"] = "(O)848",                       // cinder shard
            ["BasicCoalNode0"] = "(O)382", ["BasicCoalNode1"] = "(O)382", // coal
            ["VolcanoCoalNode0"] = "(O)382", ["VolcanoCoalNode1"] = "(O)382",
            ["75"] = "(O)535", ["76"] = "(O)536", ["77"] = "(O)537", ["819"] = "(O)749", // geode stones
            ["2"] = "(O)72", ["4"] = "(O)64", ["6"] = "(O)70", ["8"] = "(O)66",          // gem nodes
            ["10"] = "(O)68", ["12"] = "(O)60", ["14"] = "(O)62",
            ["46"] = "(O)386",                                            // mystic stone: iridium + gold (+ prismatic chance)
            ["816"] = "(O)881", ["817"] = "(O)881",                       // bone stones
            ["818"] = "(O)330",                                           // clay stone
            ["25"] = "(O)719",                                            // mussel stone
            ["CalicoEggStone_0"] = "(O)CalicoEgg", ["CalicoEggStone_1"] = "(O)CalicoEgg", ["CalicoEggStone_2"] = "(O)CalicoEgg",
        };

        /// <summary>The gem node drops a random gem.</summary>
        private const string GemNode = "44";

        private static MinesCombatExtras instance = null!;

        /// <summary>&gt;0 while the game draws floating debris (so number sprites drawn now are damage numbers).</summary>
        private static int drawingDebris;

        public override string Id => "minescombat";
        public override string Name => "Mines & combat extras";
        public override string Icon => "pickaxe";
        public override bool HasPage => false;

        public MinesCombatExtras()
        {
            instance = this;
        }

        private static bool InDungeon(GameLocation? location) => location is MineShaft or VolcanoDungeon;

        /************ patches ************/

        public override void Patch(Harmony harmony)
        {
            this.PatchWarrior(harmony);
            this.TryPatch(LifeStealPatch, () => harmony.Patch(
                AccessTools.Method(typeof(GameLocation), nameof(GameLocation.damageMonster), new[] { typeof(Rectangle), typeof(int), typeof(int), typeof(bool), typeof(float), typeof(int), typeof(float), typeof(float), typeof(bool), typeof(Farmer), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(MinesCombatExtras), nameof(DamageMonster_Prefix)),
                postfix: new HarmonyMethod(typeof(MinesCombatExtras), nameof(DamageMonster_Postfix))));

            this.TryPatch(NumbersPatch, () =>
            {
                harmony.Patch(
                    AccessTools.Method(typeof(GameLocation), "drawDebris"),
                    prefix: new HarmonyMethod(typeof(MinesCombatExtras), nameof(DrawDebris_Prefix)),
                    finalizer: new HarmonyMethod(typeof(MinesCombatExtras), nameof(DrawDebris_Finalizer)));
                harmony.Patch(
                    AccessTools.Method(typeof(NumberSprite), nameof(NumberSprite.draw)),
                    prefix: new HarmonyMethod(typeof(MinesCombatExtras), nameof(NumberDraw_Prefix)));
            });
        }

        /************ ticks ************/

        public override void Update(uint ticks)
        {
            var player = Game1.player;
            var location = Game1.currentLocation;
            if (!Context.IsWorldReady || player == null || location == null)
                return;

            if (On(KeyPeaceful) && ticks % 10 == 0 && Ui.IsHost)
                ClearDungeonMonsters();

            if (!Context.IsPlayerFree || player.passedOut || player.UsingTool)
                return;

            int mine = Math.Clamp(Val(KeyAutoMine), 0, 5);
            if (mine > 0 && ticks % 8 == 0 && InDungeon(location) && AutoWork.MineAllowed && !AutoWork.MineExtras(location, player, mine) && !AutoMine(location, player, mine))
                AutoWork.MineDirt(location, player, mine);

            int aura = Math.Clamp(Val(KeyAura), 0, 5);
            if (aura > 0 && ticks % 30 == 0)
                AuraStrike(location, player, aura);
        }

        /************ x-ray rocks ************/

        public override void RenderedWorld(SpriteBatch b)
        {
            var location = Game1.currentLocation;
            if (location == null)
                return;
            if (On(KeyXray) && InDungeon(location))
                DrawXray(b, location);
            int bars = Math.Clamp(Val(KeyHpBars), 0, 2);
            if (bars > 0)
                DrawHealthBars(b, location, all: bars == 2);
        }

        private static void DrawXray(SpriteBatch b, GameLocation location)
        {
            var view = Game1.viewport;
            int x0 = view.X / 64 - 1, y0 = view.Y / 64 - 1;
            int x1 = (view.X + view.Width) / 64 + 1, y1 = (view.Y + view.Height) / 64 + 1;

            foreach (var pair in location.objects.Pairs)
            {
                var tile = pair.Key;
                if (tile.X < x0 || tile.X > x1 || tile.Y < y0 || tile.Y > y1)
                    continue;
                SObject obj = pair.Value;
                if (obj == null || !obj.IsBreakableStone())
                    continue;

                string id = obj.ItemId;
                bool randomGem = id == GemNode;
                string? drop = randomGem ? "(O)72" : StoneDrops.TryGetValue(id, out var d) ? d : null;
                if (drop == null)
                    continue;

                var data = ItemRegistry.GetDataOrErrorItem(drop);
                Vector2 screen = Game1.GlobalToLocal(view, new Vector2(tile.X * 64 + 34, tile.Y * 64 - 2));
                Ui.Fill(b, new Rectangle((int)screen.X - 2, (int)screen.Y - 2, 32, 32), Color.Black * 0.45f);
                b.Draw(data.GetTexture(), new Vector2(screen.X, screen.Y), data.GetSourceRect(), Color.White, 0f, Vector2.Zero, 1.75f, SpriteEffects.None, 1f);
                if (randomGem)
                    Ui.Text(b, "?", (int)screen.X + 18, (int)screen.Y + 6, Color.White);
                else if (id == "46")
                {
                    var shard = ItemRegistry.GetDataOrErrorItem("(O)74");
                    b.Draw(shard.GetTexture(), new Vector2(screen.X + 14, screen.Y + 14), shard.GetSourceRect(), Color.White, 0f, Vector2.Zero, 1f, SpriteEffects.None, 1f);
                }
            }
        }

        /************ elevator ************/

        private static void UnlockElevator()
        {
            var state = Game1.netWorldState?.Value;
            if (!Context.IsWorldReady || state == null || Game1.player == null)
                return;
            if (!Ui.IsHost)
            {
                Game1.showRedMessage(Tr.T("Only the host can unlock elevator floors."));
                return;
            }
            // never lower progress; skull cavern depths (above 120) are kept as they are
            if (state.LowestMineLevel < 120)
                state.LowestMineLevel = 120;
            if (Game1.player.deepestMineLevel < 120)
                Game1.player.deepestMineLevel = 120;
            Game1.addHUDMessage(new HUDMessage(Tr.T("The mine elevator now stops at every floor down to 120.")) { noIcon = true });
        }

        /************ peaceful mines ************/

        private static void ClearDungeonMonsters()
        {
            var seen = new HashSet<GameLocation>();
            foreach (var farmer in Game1.getOnlineFarmers())
            {
                var location = farmer?.currentLocation;
                if (location == null || !InDungeon(location) || !seen.Add(location))
                    continue;
                // floors that open only when every monster is dead keep their monsters, so nobody gets stuck
                if (location is MineShaft shaft && shaft.mustKillAllMonstersToAdvance())
                    continue;

                for (int i = location.characters.Count - 1; i >= 0; i--)
                {
                    if (location.characters[i] is not Monster monster)
                        continue;
                    if (monster.modData.ContainsKey(MonstersModule.SpawnedKey))
                        continue; // spawned on purpose from the Monsters page
                    if (monster is GreenSlime slime && slime.prismatic.Value)
                        continue; // special order target
                    location.characters.RemoveAt(i);
                }
            }
        }

        /************ auto-mine ************/

        /// <summary>Break the nearest rock. False when there is none (or no pickaxe).</summary>
        private static bool AutoMine(GameLocation location, Farmer player, int radius)
        {
            if (player.Stamina <= 10f)
                return true; // don't mine the player into exhaustion
            var pickaxe = player.CurrentTool as Pickaxe ?? player.Items.OfType<Pickaxe>().FirstOrDefault();
            if (pickaxe == null)
                return false;

            Vector2 here = player.Tile;
            Vector2? best = null;
            float bestDist = float.MaxValue;
            foreach (var tile in PowerFeatures.Circle(here, radius))
            {
                if (!location.objects.TryGetValue(tile, out var obj) || obj == null || !obj.IsBreakableStone())
                    continue;
                float dist = Vector2.DistanceSquared(here, tile);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = tile;
                }
            }
            if (best == null)
                return false;

            // the game's own pickaxe hit: drops, XP, ladders and the stone-break stats all happen as usual
            var t = best.Value;
            // one rock at a time, also with Chain break on
            Patches.WhileChaining(() => pickaxe.DoFunction(location, (int)t.X * 64, (int)t.Y * 64, 1, player));
            return true;
        }

        /************ attack aura ************/

        private static void AuraStrike(GameLocation location, Farmer player, int radius)
        {
            var monsters = location.characters.OfType<Monster>()
                .Where(m => m != null && m.Health > 0 && !m.IsInvisible && !m.isInvincible()
                    && Vector2.Distance(m.getStandingPosition(), player.getStandingPosition()) <= radius * 64f + 32f)
                .ToList();
            if (monsters.Count == 0)
                return;

            var weapon = player.CurrentTool as MeleeWeapon;
            if (weapon == null || weapon.isScythe())
                weapon = player.Items.OfType<MeleeWeapon>().FirstOrDefault(w => !w.isScythe());

            int min, max, precision;
            float knockback, crit, critMult;
            if (weapon != null)
            {
                min = weapon.minDamage.Value;
                max = Math.Max(min, weapon.maxDamage.Value);
                precision = weapon.addedPrecision.Value;
                knockback = weapon.knockback.Value;
                crit = weapon.critChance.Value;
                critMult = weapon.critMultiplier.Value;
            }
            else
            {
                // bare hands: a fair amount that grows with the combat skill
                min = 5 + 3 * player.CombatLevel;
                max = min * 3 / 2;
                precision = 0;
                knockback = 1f;
                crit = 0.02f;
                critMult = 3f;
            }

            foreach (var monster in monsters)
            {
                if (monster.Health <= 0 || monster.isInvincible())
                    continue;
                location.damageMonster(monster.GetBoundingBox(), min, max, false, knockback, precision, crit, critMult, true, player);
            }
        }

        /************ life steal ************/

        private static void DamageMonster_Prefix(GameLocation __instance, Farmer who, out List<(Monster Monster, int Health)>? __state)
        {
            List<(Monster, int)>? state = null;
            Guard(instance, LifeStealPatch, () =>
            {
                if (Val(KeyLifeSteal) <= 0 || who == null || !who.IsLocalPlayer)
                    return;
                state = new List<(Monster, int)>();
                foreach (var character in __instance.characters)
                {
                    if (character is Monster monster && monster.Health > 0)
                        state.Add((monster, monster.Health));
                }
            });
            __state = state;
        }

        private static void DamageMonster_Postfix(GameLocation __instance, Farmer who, List<(Monster Monster, int Health)>? __state)
        {
            if (__state == null || __state.Count == 0)
                return;
            Guard(instance, LifeStealPatch, () =>
            {
                int dealt = 0;
                foreach (var (monster, before) in __state)
                    dealt += Math.Max(0, before - Math.Max(0, monster.Health));
                int percent = Math.Clamp(Val(KeyLifeSteal), 0, 50);
                int heal = (int)Math.Round(dealt * percent / 100.0);
                if (heal <= 0 || who.health >= who.maxHealth)
                    return;
                heal = Math.Min(heal, who.maxHealth - who.health);
                who.health += heal;
                __instance.debris.Add(new Debris(heal, new Vector2(who.StandingPixel.X + 8, who.StandingPixel.Y), Color.Lime, 1f, who));
            });
        }

        /************ health bars ************/

        private static void DrawHealthBars(SpriteBatch b, GameLocation location, bool all)
        {
            var view = Game1.viewport;
            foreach (var character in location.characters)
            {
                if (character is not Monster monster || monster.Health <= 0 || monster.IsInvisible || monster.MaxHealth <= 0)
                    continue;
                if (!all && monster.Health >= monster.MaxHealth)
                    continue;

                int spriteHeight = (monster.Sprite?.SpriteHeight ?? 16) * 4;
                var pos = Game1.GlobalToLocal(view, new Vector2(monster.StandingPixel.X, monster.StandingPixel.Y - spriteHeight - 4 + monster.yJumpOffset));
                if (pos.X < -64 || pos.Y < -64 || pos.X > view.Width + 64 || pos.Y > view.Height + 64)
                    continue;

                const int width = 56, height = 8;
                float share = Math.Clamp(monster.Health / (float)monster.MaxHealth, 0f, 1f);
                var back = new Rectangle((int)pos.X - width / 2 - 2, (int)pos.Y - 2, width + 4, height + 4);
                Color fill = share > 0.5f ? new Color(90, 220, 70) : share > 0.25f ? new Color(240, 200, 40) : new Color(230, 60, 50);
                Ui.Fill(b, back, Color.Black * 0.7f);
                Ui.Fill(b, new Rectangle(back.X + 2, back.Y + 2, width, height), new Color(60, 20, 20) * 0.8f);
                Ui.Fill(b, new Rectangle(back.X + 2, back.Y + 2, (int)(width * share), height), fill);
            }
        }

        /************ bigger damage numbers ************/

        private static void DrawDebris_Prefix() => drawingDebris++;

        private static Exception? DrawDebris_Finalizer(Exception? __exception)
        {
            drawingDebris = Math.Max(0, drawingDebris - 1);
            return __exception;
        }

        private static void NumberDraw_Prefix(ref float scale)
        {
            if (drawingDebris <= 0)
                return;
            float factor = 1f;
            Guard(instance, NumbersPatch, () =>
            {
                int size = Math.Clamp(Val(KeyBigNumbers), 0, 3);
                factor = 1f + 0.5f * size;
            });
            scale *= factor;
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            yield return Toggle(KeyXray, "X-ray rocks",
                "In the Mines, Skull Cavern and Volcano, shows what each ore, gem, geode and coal node drops. Plain stones (random drops) get no mark.",
                "xray see ore node gem geode coal iridium copper iron gold radioactive", icon: "xrayrocks");
            yield return new ActionsOption(KeyElevator, "Unlock every elevator floor", Do("Unlock", UnlockElevator, "wand"))
            {
                Description = "The mine elevator stops at every floor down to 120. Never lowers your progress. This can't be undone.",
                Keywords = "elevator floors unlock deepest level mines 120",
                HostOnly = true,
                Icon = "minefloor",
            };
            yield return WarriorRow();
            yield return Toggle(KeyPeaceful, "Peaceful mines",
                "No monsters in the Mines, Skull Cavern and Volcano. Floors that open only when every monster is dead keep theirs, and monsters you spawn from the Monsters page stay.",
                "peaceful no monsters safe calm remove", hostOnly: true, icon: "peacefulmines");
            yield return Slider(KeyAutoMine, "Auto-mine", 0, 5, 0, v => v == 0 ? Tr.T("Off") : Tr.F($"{v} tile radius"),
                "In the Mines, Skull Cavern and Volcano, rocks and nodes near you break as if you hit them with your pickaxe (drops, XP and ladders as usual). Needs a pickaxe in your bag; stops when you're low on energy.",
                "auto mine break rocks stone ore pickaxe radius", icon: "pickaxe");
            foreach (var row in AutoWork.MineRows())
                yield return row;

            yield return Slider(KeyLifeSteal, "Life steal", 0, 50, 0, v => v == 0 ? "Off" : $"{v}%",
                "Damage you deal to monsters heals you by this share.", "vampire heal leech drain health",
                icon: "item:(O)522", available: () => this.IsPatched(LifeStealPatch));
            yield return Slider(KeyAura, "Attack aura", 0, 5, 0, v => v == 0 ? Tr.T("Off") : Tr.F($"{v} tile radius"),
                "Twice a second, monsters this close take a hit with your weapon's damage (or a fair punch with no weapon). Kills give loot and XP.",
                "aura auto attack damage nearby", icon: "attackaura");
            yield return new ChoiceOption(KeyHpBars, "Monster health bars", HpBarModes, () => Math.Clamp(Val(KeyHpBars), 0, 2), v => Set(KeyHpBars, v))
            {
                Description = "Draws a health bar over monsters: only hurt ones, or all of them.",
                Keywords = "hp health bar monster life",
                Icon = "health",
            };
            yield return Slider(KeyBigNumbers, "Bigger damage numbers", 0, 3, 0, v => v == 0 ? "Normal" : $"x{1 + 0.5f * v:0.#}",
                "Makes the floating damage and healing numbers bigger and easier to read.", "damage numbers size big text",
                icon: "bignumbers", available: () => this.IsPatched(NumbersPatch));
        }
    }
}
