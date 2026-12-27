using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Tools;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Fishing page: faster bites, an assisted catch minigame, treasure and off-season fish.</summary>
    internal sealed partial class FishingModule : FeatureModule
    {
        private const string BarPatch = "fishing.bar";
        private const string AnyFishPatch = "fishing.anyfish";
        private const string LootPatch = "fishing.lootpatch";
        private const string JunkPatch = "fishing.junkpatch";

        private const string KeyBite = "fishing.instantbite";
        private const string KeyAutoReel = "fishing.autoreel";
        private const string KeyInstantCatch = "fishing.instantcatch";
        private const string KeyBarSize = "fishing.barsize";
        private const string KeyFishSpeed = "fishing.fishspeed";
        private const string KeyTreasure = "fishing.treasure";
        private const string KeyAnyFish = "fishing.anyseason";
        private const string KeyAuto = "fishing.auto";
        /// <summary>0 = normal chance, 1 = every catch, 2 = never.</summary>
        private const string KeyTreasureMode = "fishing.treasuremode";
        /// <summary>0 = normal, 1 = bonus, 2 = rich, 3 = random.</summary>
        private const string KeyLoot = "fishing.loot";
        /// <summary>0 = normal, 1 = never junk, 2 = always junk.</summary>
        private const string KeyJunk = "fishing.junk";
        /// <summary>Auto fishing takes treasure by itself (default on).</summary>
        private const string KeyAutoTreasure = "fishing.autotreasure";
        private const string KeyStopFull = "fishing.stopfull";

        private static bool StopWhenFull => Val(KeyStopFull, 1) != 0;

        private static void StopAuto(string message)
        {
            Set(KeyAuto, false);
            Game1.showRedMessage(message);
        }

        private static readonly string[] JunkModes = { "Normal", "Never", "Always" };

        /// <summary>Seconds without input or movement before auto fishing casts again.</summary>
        private const int IdleSecondsBeforeCast = 2;

        /// <summary>Ticks since the player last pressed something or moved.</summary>
        private static int idleTicks;
        private static Vector2 lastPosition;

        /// <summary>The player has cast once themselves, so auto fishing may go on. Moving, pressing something or putting the rod away ends it.</summary>
        private static bool castByPlayer;
        [ThreadStatic] private static bool rerolling;

        private static readonly string[] TreasureModes = { "Normal", "Every catch", "Never" };
        private static readonly string[] LootModes = { "Normal", "Bonus", "Rich", "Random" };

        /// <summary>Extra treasure for "Bonus": (item id, min, max).</summary>
        private static readonly (string Id, int Min, int Max)[] GoodLoot =
        {
            ("(O)72", 1, 2), ("(O)337", 1, 3), ("(O)336", 2, 5), ("(O)797", 1, 1), ("(O)166", 1, 1),
            ("(O)275", 1, 2), ("(O)749", 3, 6), ("(O)774", 10, 20), ("(O)687", 1, 1), ("(O)856", 1, 1),
        };

        /// <summary>Extra treasure for "Rich".</summary>
        private static readonly (string Id, int Min, int Max)[] RareLoot =
        {
            ("(O)74", 1, 2), ("(O)337", 5, 10), ("(O)72", 3, 5), ("(O)499", 1, 3), ("(O)347", 2, 4),
            ("(O)896", 1, 1), ("(O)797", 1, 2), ("(O)386", 20, 40), ("(O)279", 1, 1), ("(O)166", 1, 1),
        };

        private static int holdTicks;

        /// <summary>Ticks the rod has sat in the same in-between state (not waiting for a bite, no menu open).</summary>
        private static int stuckTicks;
        private static int lastRodState = -1;

        /// <summary>After this long without any change, auto fishing frees the farmer (8 seconds).</summary>
        private const int StuckLimitTicks = 8 * 60;

        /// <summary>Highest bar position the game allows (the full track).</summary>
        private const int TrackHeight = 568;

        /// <summary>Bite delay left after a cast, so the bobber settles before the fish bites (ms).</summary>
        private const float BiteDelay = 400f;

        private static FishingModule instance = null!;

        public override string Id => "fishing";
        public override bool TopTab => true;
        public override string Name => "Fishing";
        public override string Icon => "fish";

        public FishingModule()
        {
            instance = this;
        }

        /************ settings ************/

        private static int BarPercent => 100 + 50 * Math.Clamp(Val(KeyBarSize, 0), 0, 6);
        private static int FishSpeedPercent => 10 * Math.Clamp(Val(KeyFishSpeed, 10), 1, 10);
        /// <summary>Older configs used a plain "treasure every catch" toggle.</summary>
        private static int TreasureMode => Val(KeyTreasureMode, On(KeyTreasure) ? 1 : 0);
        private static bool AssistReel => On(KeyAutoReel) || On(KeyAuto);

        /************ hooks ************/

        public override void Patch(Harmony harmony)
        {
            this.HookVisibleFish(harmony);
            this.TryPatch(BarPatch, () =>
            {
                var ctor = AccessTools.Constructor(typeof(BobberBar), new[] { typeof(string), typeof(float), typeof(bool), typeof(List<string>), typeof(string), typeof(bool), typeof(string), typeof(bool) })
                    ?? throw new InvalidOperationException("BobberBar constructor not found.");
                harmony.Patch(ctor, postfix: new HarmonyMethod(typeof(FishingModule), nameof(BobberBar_Ctor_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(BobberBar), nameof(BobberBar.update)),
                    prefix: new HarmonyMethod(typeof(FishingModule), nameof(BobberBar_Update_Prefix)),
                    postfix: new HarmonyMethod(typeof(FishingModule), nameof(BobberBar_Update_Postfix)));
            });

            // The game skips season, weather and time checks for magic bait; this reuses that rule.
            this.TryPatch(AnyFishPatch, () => harmony.Patch(
                AccessTools.Method(typeof(FishingRod), nameof(FishingRod.HasMagicBait)),
                postfix: new HarmonyMethod(typeof(FishingModule), nameof(HasMagicBait_Postfix))));

            // every location type that picks its own fish
            this.TryPatch(JunkPatch, () =>
            {
                var postfix = new HarmonyMethod(typeof(FishingModule), nameof(GetFish_Postfix));
                foreach (var type in typeof(GameLocation).Assembly.GetTypes().Where(t => typeof(GameLocation).IsAssignableFrom(t)))
                {
                    var method = AccessTools.DeclaredMethod(type, nameof(GameLocation.getFish));
                    if (method != null && !method.IsAbstract)
                        harmony.Patch(method, postfix: postfix);
                }
            });

            Mod.Helper.Events.Input.ButtonPressed += OnButtonPressed;

            this.TryPatch(LootPatch, () => harmony.Patch(
                AccessTools.Method(typeof(FishingRod), nameof(FishingRod.openTreasureMenuEndFunction)),
                postfix: new HarmonyMethod(typeof(FishingModule), nameof(OpenTreasure_Postfix))));

            this.PatchExtras(harmony);
            this.PatchTargeted(harmony);
        }

        public override void Update(uint ticks)
        {
            if (On(KeyAuto))
                AutoFish();
            else // switched on with the line already out: that cast counts
                castByPlayer = Game1.player?.CurrentTool is FishingRod held && held.inUse();
            if (ticks % 30 == 0 && On(KeyAutoBait))
                RefillRod();
            if (!On(KeyBite))
                return;
            if (Game1.player?.CurrentTool is not FishingRod rod)
                return;
            if (!rod.isFishing || rod.isNibbling || rod.isReeling || rod.hit || rod.pullingOutOfWater)
                return;
            if (rod.timeUntilFishingBite > BiteDelay)
                rod.timeUntilFishingBite = BiteDelay;
        }

        public override IEnumerable<MenuOption> Build()
        {
            yield return new HeaderOption("Auto fishing");
            yield return Toggle(KeyAuto, "Auto fishing", "Start: face water with your fishing rod and cast once yourself (click). From then on it hooks, reels perfectly and casts again on its own while you stand still. Stop: click, press any key or move, and it lets go at once (an unhooked line is pulled in). Also stops when your energy runs low. Tip: right-click to give it a hotkey.", "afk idle automatic cast", icon: "fish", available: () => this.IsPatched(BarPatch));
            yield return new ToggleOption(KeyAutoTreasure, "Take treasure for me", () => Val(KeyAutoTreasure, 1) != 0, v => Set(KeyAutoTreasure, v))
            {
                Description = "While auto fishing, treasure chests are emptied into your backpack. Off: the chest window stays open for you.",
                Keywords = "auto fishing chest loot",
                Icon = "chest",
                Available = () => On(KeyAuto),
            };
            yield return new ToggleOption(KeyStopFull, "Stop when backpack is full", () => StopWhenFull, v => Set(KeyStopFull, v))
            {
                Description = "Auto fishing stops with a message once your backpack has no free slot, so catches don't pile up on the ground. Anything that didn't fit from the last catch is dropped next to you.",
                Keywords = "auto fishing inventory backpack full stop",
                Icon = "item:(O)128",
                Available = () => On(KeyAuto),
            };
            yield return new ChoiceOption(KeyJunk, "Junk catches", JunkModes, () => Val(KeyJunk), v => Set(KeyJunk, v))
            {
                Description = "Normal: the game's usual trash. Never: trash, seaweed and algae are rerolled into real fish. Always: every catch is trash (for recycling).",
                Keywords = "trash junk garbage seaweed algae no trash",
                Icon = "junk",
                Available = () => this.IsPatched(JunkPatch),
            };

            yield return new HeaderOption("Bite & minigame");
            yield return Toggle(KeyBite, "Instant bite", "A fish bites a moment after your bobber lands.", "fast hook nibble wait", icon: "quickbite");
            yield return Toggle(KeyAnyFish, "Any fish, any time", "Season, weather and time limits are ignored, as with Magic Bait. Legendary fish included.", "legendary season weather rain magic bait", icon: "magicbait", available: () => this.IsPatched(AnyFishPatch));
            yield return this.TargetedRow();
            yield return new ChoiceOption("fishing.minigame", "Catch minigame", new[] { "Normal", "Auto-reel", "Instant catch" },
                () => On(KeyInstantCatch) ? 2 : On(KeyAutoReel) ? 1 : 0,
                v => { Set(KeyAutoReel, v == 1); Set(KeyInstantCatch, v == 2); })
            {
                Description = "Normal: you play it. Auto-reel: the green bar follows the fish by itself, so every catch is perfect. Instant catch: the fish is caught as soon as the minigame opens (the bar and meter sliders below then do nothing).",
                Keywords = "perfect catch minigame bobber bar auto reel instant skip",
                Icon = "instantcatch",
                Available = () => this.IsPatched(BarPatch),
            };
            yield return Slider(KeyBarSize, "Catch bar size", 0, 6, 0, v => v == 0 ? "Normal" : $"{100 + 50 * v}%", "Makes the green bar taller, up to the full track.", "bigger bobber bar", icon: "barsize", available: () => this.IsPatched(BarPatch));
            yield return Slider(KeyFishSpeed, "Fish speed", 1, 10, 10, v => v >= 10 ? "Normal" : $"{v * 10}%", "Slows how fast the fish darts around the track.", "slower fish difficulty", icon: "fishslow", available: () => this.IsPatched(BarPatch));
            foreach (var row in RateRows())
                yield return row;

            yield return new HeaderOption("Catches & treasure");
            yield return new ChoiceOption(KeyTreasureMode, "Treasure chests", TreasureModes, () => TreasureMode, v => Set(KeyTreasureMode, v))
            {
                Description = "Normal: the usual chance. Every catch: a chest in every minigame. Never: no chests, so nothing distracts you from the fish.",
                Keywords = "chest loot skip no treasure",
                Icon = "chest",
                Available = () => this.IsPatched(BarPatch),
            };
            yield return new ChoiceOption(KeyLoot, "Treasure loot", LootModes, () => Val(KeyLoot), v => Set(KeyLoot, v))
            {
                Description = "Normal: the game's loot. Bonus: two extra goodies (bars, gems, geodes, lures). Rich: three rare extras (prismatic shards, iridium, ancient seeds...). Random: three random items from the whole game.",
                Keywords = "chest loot better randomizer random rare",
                Icon = "treasureloot",
                Available = () => this.IsPatched(LootPatch),
            };
            foreach (var row in CatchRows())
                yield return row;

            yield return new HeaderOption("Fish finder & view");
            foreach (var row in FinderRows())
                yield return row;
            foreach (var row in this.VisibleFishRows())
                yield return row;
        }

        /************ patches ************/

        private static void BobberBar_Ctor_Postfix(BobberBar __instance)
        {
            Guard(instance, BarPatch, () =>
            {
                switch (TreasureMode)
                {
                    case 1:
                        __instance.treasure = true;
                        break;
                    case 2:
                        __instance.treasure = false;
                        __instance.goldenTreasure = false;
                        break;
                }

                int percent = BarPercent;
                if (percent > 100)
                {
                    int height = Math.Min(TrackHeight, (int)Math.Round(__instance.bobberBarHeight * percent / 100f));
                    __instance.bobberBarHeight = height;
                    __instance.bobberBarPos = TrackHeight - height;
                }
            });
        }

        private static void BobberBar_Update_Prefix(BobberBar __instance, out float __state)
        {
            __state = __instance.bobberPosition;
            Guard(instance, BarPatch, () =>
            {
                if (__instance.fadeIn || __instance.fadeOut || __instance.handledFishResult)
                    return;

                if (On(KeyInstantCatch))
                {
                    __instance.distanceFromCatching = 1f;
                    if (__instance.treasure)
                        __instance.treasureCaught = true;
                }

                if (AssistReel)
                    FollowFish(__instance);
            });
        }

        private static void BobberBar_Update_Postfix(BobberBar __instance, float __state)
        {
            Guard(instance, BarPatch, () =>
            {
                if (__instance.fadeIn || __instance.fadeOut || __instance.handledFishResult)
                    return;

                int speed = FishSpeedPercent;
                if (speed < 100)
                    __instance.bobberPosition = __state + (__instance.bobberPosition - __state) * speed / 100f;

                if (AssistReel)
                    FollowFish(__instance);
            });
        }

        /// <summary>Center the bar on the fish; grab the treasure once it has appeared.</summary>
        private static void FollowFish(BobberBar bar)
        {
            int height = bar.bobberBarHeight;
            float target = bar.bobberPosition + 30f - height / 2f;
            bar.bobberBarPos = Math.Clamp(target, 0f, Math.Max(0f, TrackHeight - height));
            bar.bobberBarSpeed = 0f;
            if (bar.treasure && !bar.treasureCaught && bar.treasureAppearTimer <= 0f)
                bar.treasureCaught = true;
        }

        /************ auto fishing ************/

        /// <summary>Plays the rod like a player would: cast, hook on a nibble, let auto-reel win, put the fish away, take the treasure.</summary>
        /// <summary>Plays the rod like a player would: cast, hook on a nibble, let auto-reel win, put the fish away, take the treasure.
        /// It only ever starts a cast after the player has been still and silent for a moment, and any key press hands control back.</summary>
        private static void AutoFish()
        {
            var player = Game1.player;
            if (player == null)
                return;

            // idle tracking: walking around resets it
            if (Vector2.DistanceSquared(player.Position, lastPosition) > 1f)
            {
                idleTicks = 0;
                castByPlayer = false;
            }
            else if (idleTicks < int.MaxValue)
                idleTicks++;
            lastPosition = player.Position;

            if (player.CurrentTool is not FishingRod rod || Game1.eventUp || Game1.isFestival())
            {
                castByPlayer = false;
                return;
            }
            if (rod.isTimingCast)
                castByPlayer = true;

            // treasure chest or "inventory full" fish window from our own catch
            if (Game1.activeClickableMenu is ItemGrabMenu grab && (grab.source == ItemGrabMenu.source_fishingChest || grab.context is FishingRod))
            {
                if (Val(KeyAutoTreasure, 1) != 0)
                    TakeAll(player, grab);
                return;
            }
            if (Game1.activeClickableMenu != null)
            {
                stuckTicks = 0;
                return; // the catch minigame is handled by the auto-reel patch; any other menu is the player's
            }

            if (Unstick(player, rod))
                return;

            if (rod.fishCaught)
            {
                if (++holdTicks > 45) // let the "caught it" pose show for a moment
                {
                    holdTicks = 0;
                    rod.doneHoldingFish(player);
                }
                return;
            }
            holdTicks = 0;

            if (rod.isNibbling && !rod.isReeling && !rod.hit && !rod.pullingOutOfWater)
            {
                // the same call the game makes when you click during a nibble
                rod.DoFunction(player.currentLocation, (int)rod.bobber.X, (int)rod.bobber.Y, 1, player);
                return;
            }

            if (rod.isTimingCast)
            {
                rod.castingPower = 1f; // full-power cast
                return;
            }
            if (rod.inUse() || player.UsingTool || rod.showingTreasure || rod.pullingOutOfWater || rod.castingChosenCountdown > 0f || !Context.IsPlayerFree || !player.CanMove)
                return;
            if (!castByPlayer || idleTicks < IdleSecondsBeforeCast * 60 || !FacingWater(player))
                return;
            idleTicks = IdleSecondsBeforeCast * 60 - 40; // small gap between casts

            if (player.Stamina < 10f && !S.InfiniteEnergy)
            {
                Set(KeyAuto, false);
                Game1.showRedMessage(Tr.T("Auto fishing stopped: you're too tired."));
                return;
            }
            if (StopWhenFull && player.freeSpotsInInventory() <= 0)
            {
                StopAuto("Auto fishing stopped: your backpack is full.");
                return;
            }
            player.BeginUsingTool();
            rod.castingPower = 1f;
        }

        /// <summary>Watchdog: if the rod hangs in the same state (for example the game gives up on a catch halfway and never lets go),
        /// reset the rod and hand the farmer back. Waiting for a bite never counts, however long it takes.</summary>
        private static bool Unstick(Farmer player, FishingRod rod)
        {
            bool busy = rod.fishCaught || rod.showingTreasure || rod.pullingOutOfWater || rod.isCasting || rod.isTimingCast
                || rod.castedButBobberStillInAir || rod.hit || rod.isReeling || player.UsingTool;
            bool waitingForBite = rod.isFishing && !rod.isNibbling && !rod.hit && !rod.isReeling && !rod.pullingOutOfWater && !rod.fishCaught;
            if (!busy || waitingForBite)
            {
                stuckTicks = 0;
                lastRodState = -1;
                return false;
            }

            int state = (rod.fishCaught ? 1 : 0) | (rod.showingTreasure ? 2 : 0) | (rod.pullingOutOfWater ? 4 : 0) | (rod.isCasting ? 8 : 0)
                | (rod.isTimingCast ? 16 : 0) | (rod.castedButBobberStillInAir ? 32 : 0) | (rod.hit ? 64 : 0) | (rod.isReeling ? 128 : 0)
                | (rod.isFishing ? 256 : 0) | (rod.isNibbling ? 512 : 0) | (player.UsingTool ? 1024 : 0) | (player.CanMove ? 2048 : 0);
            if (state != lastRodState)
            {
                lastRodState = state;
                stuckTicks = 0;
                return false;
            }
            if (++stuckTicks < StuckLimitTicks)
                return false;

            Mod.Monitor.Log($"Auto fishing: the rod was stuck (state {state}) for {StuckLimitTicks / 60} seconds, so it was reset.", LogLevel.Debug);
            stuckTicks = 0;
            lastRodState = -1;
            holdTicks = 0;
            rod.fishCaught = false;
            rod.showingTreasure = false;
            rod.doneFishing(player);
            player.completelyStopAnimatingOrDoingAction();
            player.UsingTool = false;
            player.CanMove = true;
            idleTicks = 0; // wait the usual idle moment before casting again
            return true;
        }

        /// <summary>Whether there's fishable water a few tiles in front of the player.</summary>
        private static bool FacingWater(Farmer player)
        {
            var location = player.currentLocation;
            if (location == null || !location.canFishHere())
                return false;
            var dir = player.FacingDirection switch
            {
                0 => new Point(0, -1),
                1 => new Point(1, 0),
                2 => new Point(0, 1),
                _ => new Point(-1, 0),
            };
            var tile = player.TilePoint;
            for (int i = 1; i <= 6; i++)
            {
                if (location.isTileFishable(tile.X + dir.X * i, tile.Y + dir.Y * i))
                    return true;
            }
            return false;
        }

        /// <summary>Any key, click or button while auto fishing hands control back to the player.</summary>
        private static void OnButtonPressed(object? sender, ButtonPressedEventArgs e)
        {
            if (!Context.IsWorldReady || !On(KeyAuto))
                return;
            idleTicks = 0;

            var player = Game1.player;
            if (player?.CurrentTool is not FishingRod rod || Game1.activeClickableMenu != null)
                return;
            // a click helps along a bite or a catch; any other key, or a click while waiting for a bite, ends it
            bool click = e.Button.IsUseToolButton();
            if (!click || rod.isFishing && !rod.isNibbling && !rod.hit && !rod.isReeling && !rod.pullingOutOfWater && !rod.fishCaught)
                castByPlayer = false;
            // a fish on the line (minigame, pulling out, holding it up) is never thrown away
            if (rod.hit || rod.isReeling || rod.pullingOutOfWater || rod.fishCaught || rod.showingTreasure)
                return;
            // clicks with the tool button are the game's own "reel in", leave those alone
            if (click)
                return;
            if (rod.isTimingCast || rod.isCasting || rod.castedButBobberStillInAir || rod.isFishing || rod.isNibbling)
            {
                rod.doneFishing(player);
                player.completelyStopAnimatingOrDoingAction();
                player.CanMove = true;
            }
        }

        private static void TakeAll(Farmer player, ItemGrabMenu grab)
        {
            var items = grab.ItemsToGrabMenu.actualInventory;
            bool dropped = false;
            foreach (var item in items.ToList())
            {
                if (item == null)
                    continue;
                var left = player.addItemToInventory(item);
                if (left != null)
                {
                    Game1.createItemDebris(left, player.getStandingPosition(), player.FacingDirection);
                    dropped = true;
                }
            }
            items.Clear();
            Game1.playSound("coin");
            Game1.exitActiveMenu();
            if (StopWhenFull && (dropped || player.freeSpotsInInventory() <= 0))
                StopAuto(dropped ? "Auto fishing stopped: your backpack is full (the rest is on the ground next to you)." : "Auto fishing stopped: your backpack is full.");
        }

        /************ treasure loot ************/

        private static void OpenTreasure_Postfix()
        {
            Guard(instance, LootPatch, () =>
            {
                int mode = Val(KeyLoot);
                if (mode == 0 || Game1.activeClickableMenu is not ItemGrabMenu grab || grab.source != ItemGrabMenu.source_fishingChest)
                    return;
                var items = grab.ItemsToGrabMenu.actualInventory;
                var random = Game1.random;
                switch (mode)
                {
                    case 1:
                        AddFrom(items, GoodLoot, 2, random);
                        break;
                    case 2:
                        AddFrom(items, RareLoot, 3, random);
                        break;
                    case 3:
                        var pool = Game1.objectData.Where(p => p.Value.Price > 0 && !p.Value.ExcludeFromRandomSale).Select(p => p.Key).ToList();
                        for (int i = 0; i < 3 && pool.Count > 0; i++)
                        {
                            var item = ItemRegistry.Create("(O)" + pool[random.Next(pool.Count)], 1);
                            if (item.maximumStackSize() > 1)
                                item.Stack = random.Next(1, 6);
                            items.Add(item);
                        }
                        break;
                }
            });
        }

        /************ junk ************/

        private static bool IsJunk(Item? item)
            => item == null
            || item.Category == StardewValley.Object.junkCategory
            || item.QualifiedItemId is "(O)152" or "(O)153" or "(O)157" or "(O)167" or "(O)168" or "(O)169" or "(O)170" or "(O)171" or "(O)172";

        private static void GetFish_Postfix(GameLocation __instance, object[] __args, ref Item __result)
        {
            if (rerolling)
                return;
            int mode = Val(KeyJunk);
            if (mode == 0)
                return;
            var result = __result;
            Guard(instance, JunkPatch, () =>
            {
                if (mode == 2)
                {
                    result = ItemRegistry.Create("(O)" + Game1.random.Next(167, 173));
                    return;
                }
                if (!IsJunk(result))
                    return;
                rerolling = true;
                try
                {
                    for (int i = 0; i < 25 && IsJunk(result); i++)
                    {
                        var next = __instance.getFish((float)__args[0], (string)__args[1], (int)__args[2], (Farmer)__args[3], (double)__args[4], (Vector2)__args[5], (string)__args[6]);
                        if (!IsJunk(next))
                            result = next;
                    }
                }
                finally
                {
                    rerolling = false;
                }
            });
            __result = result!;
        }

        private static void AddFrom(IList<Item> items, (string Id, int Min, int Max)[] table, int count, Random random)
        {
            foreach (var (id, min, max) in table.OrderBy(_ => random.Next()).Take(count))
                items.Add(ItemRegistry.Create(id, random.Next(min, max + 1)));
        }

        private static void HasMagicBait_Postfix(ref bool __result)
        {
            if (__result)
                return;
            bool result = false;
            Guard(instance, AnyFishPatch, () => result = On(KeyAnyFish));
            __result = result;
        }
    }
}
