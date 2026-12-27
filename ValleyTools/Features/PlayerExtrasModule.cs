using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Buffs;
using StardewValley.Characters;
using StardewValley.Menus;
using StardewValley.Objects;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Player extras with no page of their own (rows are placed by <see cref="MenuLayout"/>): the buff maker and auto-eat
    /// (Player), horse speed and minecarts from anywhere (Movement), stash to nearby chests and the chest finder (Tools), and
    /// instant dating, marriage and grown-up children (Villagers).</summary>
    internal sealed partial class PlayerExtrasModule : FeatureModule
    {
        public override string Id => "playerextras";
        public override string Name => "Player extras";
        public override string Icon => "player";
        public override bool HasPage => false;

        private static string IconOr(string wanted, string fallback) => Mod.Icons.ContainsKey(wanted) ? wanted : fallback;

        private const string BuffPrefix = "player.buff.";
        private const string BuffDurationKey = "player.buff.duration";
        private const string BuffId = "ValleyTools.CustomBuff";
        private const string AutoEatKey = "player.autoeat";
        private const string HorseSpeedKey = "move.horsespeed";
        private const string HorseBuffId = "ValleyTools.HorseSpeed";
        private const string StashKey = "tools.stash";
        private const string StashRadiusKey = "tools.stashradius";

        /************ buff maker ************/

        /// <summary>One buff stat: settings key suffix, label, slider max, how one step maps to the buff value, and a format.</summary>
        private sealed record BuffStat(string Key, string Label, int Max, string Icon, Func<BuffEffects, Netcode.NetFloat> Field, float PerStep, string Unit);

        private static readonly BuffStat[] BuffStats =
        {
            new("speed", "Speed", 5, "speed", e => e.Speed, 1f, ""),
            new("farming", "Farming", 10, "hoe", e => e.FarmingLevel, 1f, " lv"),
            new("fishing", "Fishing", 10, "fish", e => e.FishingLevel, 1f, " lv"),
            new("mining", "Mining", 10, "pickaxe", e => e.MiningLevel, 1f, " lv"),
            new("foraging", "Foraging", 10, "leaf", e => e.ForagingLevel, 1f, " lv"),
            new("combat", "Combat", 10, "combat", e => e.CombatLevel, 1f, " lv"),
            new("luck", "Luck", 10, "clover", e => e.LuckLevel, 1f, " lv"),
            new("attack", "Attack", 20, "swordplus", e => e.Attack, 1f, ""),
            new("defense", "Defense", 20, "shield", e => e.Defense, 1f, ""),
            new("immunity", "Immunity", 10, "health", e => e.Immunity, 1f, ""),
            new("magnet", "Magnetic radius", 10, "magnet", e => e.MagneticRadius, 64f, " tiles"),
            new("energy", "Max energy", 10, "energy", e => e.MaxStamina, 25f, ""),
        };

        private static readonly string[] DurationNames = { "1 hour", "2 hours", "4 hours", "8 hours", "All day" };
        /// <summary>Buff time is counted in game time: one in-game hour is 42 seconds (6 x 7 s).</summary>
        private static readonly int[] DurationMs = { 42_000, 84_000, 168_000, 336_000, Buff.ENDLESS };

        private static void ApplyBuff()
        {
            var effects = new BuffEffects();
            var parts = new List<string>();
            foreach (var stat in BuffStats)
            {
                int v = Val(BuffPrefix + stat.Key);
                if (v <= 0)
                    continue;
                stat.Field(effects).Value = v * stat.PerStep;
                parts.Add($"{Tr.T(stat.Label)} +{v}{Tr.T(stat.Unit)}");
            }
            if (parts.Count == 0)
            {
                Game1.showRedMessage(Tr.T("Pick at least one stat first."));
                return;
            }
            int duration = DurationMs[Math.Clamp(Val(BuffDurationKey, DurationMs.Length - 1), 0, DurationMs.Length - 1)];
            var p = Game1.player;
            p.buffs.Remove(BuffId);
            p.applyBuff(new Buff(BuffId, source: "Stardew G-Core", displaySource: "Stardew G-Core", duration: duration,
                iconTexture: Game1.buffsIcons, iconSheetIndex: 4, effects: effects,
                displayName: Tr.T("Custom buff"), description: string.Join(", ", parts)));
            Game1.addHUDMessage(new HUDMessage(Tr.T("Custom buff applied.")) { noIcon = true });
        }

        private static void ClearBuff()
        {
            if (Game1.player.hasBuff(BuffId))
            {
                Game1.player.buffs.Remove(BuffId);
                Game1.addHUDMessage(new HUDMessage(Tr.T("Custom buff removed.")) { noIcon = true });
            }
            foreach (var stat in BuffStats)
                Set(BuffPrefix + stat.Key, 0);
        }

        /************ auto-eat ************/

        private int eatCooldown;

        private void UpdateAutoEat(Farmer p)
        {
            int setting = Val(AutoEatKey);
            if (setting <= 0)
                return;
            if (this.eatCooldown > 0)
            {
                this.eatCooldown--;
                return;
            }
            if (!Context.IsPlayerFree || Game1.eventUp || Game1.CurrentEvent != null || p.isEating || p.UsingTool || !p.CanMove || p.passedOut)
                return;
            float share = setting / 10f; // 1..5 = 10..50 %
            bool tired = p.Stamina < p.MaxStamina * share;
            bool hurt = p.health < p.maxHealth * share;
            if (!tired && !hurt)
                return;

            int best = -1;
            int bestPrice = int.MaxValue;
            for (int i = 0; i < p.Items.Count; i++)
            {
                if (p.Items[i] is not SObject obj || !IsCheapSnack(obj, p))
                    continue;
                int price = obj.sellToStorePrice();
                if (price < bestPrice)
                {
                    best = i;
                    bestPrice = price;
                }
            }
            if (best < 0)
                return;

            var food = (SObject)p.Items[best];
            var one = (SObject)food.getOne();
            p.Items[best] = food.ConsumeStack(1);
            p.eatObject(one);
            this.eatCooldown = 10; // checked every 30 ticks: about 5 s before the next bite
        }

        /// <summary>Edible with positive energy, not a cooked dish or artisan good (often worth keeping), and not blocked by a fullness buff.</summary>
        private static bool IsCheapSnack(SObject obj, Farmer p)
        {
            if (obj.bigCraftable.Value || obj.Edibility <= 0 || obj.Edibility == -300 || obj.QualifiedItemId == "(O)434")
                return false;
            if (obj.Category is SObject.CookingCategory or SObject.artisanGoodsCategory)
                return false;
            bool drink = Game1.objectData.TryGetValue(obj.ItemId, out var data) && data.IsDrink;
            return drink ? !p.hasBuff("7") : !p.hasBuff("6");
        }

        /************ horse speed ************/

        private float horseApplied = -1;

        private void UpdateHorseSpeed(Farmer p)
        {
            int v = Val(HorseSpeedKey);
            float want = p.isRidingHorse() && v > 0 ? v * 0.66f : 0f; // a horse's base speed is about 6.6, so each step is ~10 %
            bool has = p.hasBuff(HorseBuffId);
            if (want == 0f)
            {
                if (has)
                    p.buffs.Remove(HorseBuffId);
                this.horseApplied = 0;
                return;
            }
            if (has && this.horseApplied == want)
                return;
            p.buffs.Remove(HorseBuffId);
            var effects = new BuffEffects();
            effects.Speed.Value = want;
            p.applyBuff(new Buff(HorseBuffId, source: "Stardew G-Core", displaySource: "Stardew G-Core", duration: Buff.ENDLESS, effects: effects) { visible = false });
            this.horseApplied = want;
        }

        /************ chests ************/

        /// <summary>A chest the player stores things in (not shipping bins, hoppers or enrichers).</summary>
        internal static bool IsStorage(Chest chest)
            => chest.playerChest.Value
            && chest.SpecialChestType is Chest.SpecialChestTypes.None or Chest.SpecialChestTypes.BigChest or Chest.SpecialChestTypes.JunimoChest;

        /// <summary>Every storage chest in a location, with its tile, plus the house fridge.</summary>
        internal static IEnumerable<(Vector2 Tile, Chest Chest, bool Fridge)> ChestsIn(GameLocation location)
        {
            foreach (var pair in location.objects.Pairs)
            {
                if (pair.Value is Chest chest && IsStorage(chest))
                    yield return (pair.Key, chest, chest.fridge.Value);
            }
            Chest? fridge = null;
            Point? fridgeTile = null;
            try
            {
                fridge = location.GetFridge();
                fridgeTile = location.GetFridgePosition();
            }
            catch
            {
                // modded locations with odd fridge data
            }
            if (fridge != null)
                yield return (fridgeTile.HasValue ? fridgeTile.Value.ToVector2() : Vector2.Zero, fridge, true);
        }

        private static void StashNearby()
        {
            var p = Game1.player;
            var location = p.currentLocation;
            if (location == null)
                return;
            int radius = Math.Clamp(Val(StashRadiusKey, 5), 1, 15);
            var me = p.Tile;
            var chests = new List<Chest>();
            var seenInventories = new HashSet<object>();
            foreach (var (tile, chest, _) in ChestsIn(location))
            {
                if (Math.Abs(tile.X - me.X) > radius || Math.Abs(tile.Y - me.Y) > radius)
                    continue;
                if (chest.GetMutex().IsLocked() && !chest.GetMutex().IsLockHeld())
                    continue; // someone has it open
                if (seenInventories.Add(chest.GetItemsForPlayer()))
                    chests.Add(chest);
            }
            if (chests.Count == 0)
            {
                Game1.showRedMessage(Tr.T("No chests nearby."));
                return;
            }

            int moved = 0;
            var used = new HashSet<Chest>();
            // skip the first row: that's the toolbar
            for (int i = Farmer.hotbarSize; i < p.Items.Count; i++)
            {
                var item = p.Items[i];
                if (item == null || item is Tool || ItemsModule.SlotLocked(p, i))
                    continue;
                foreach (var chest in chests)
                {
                    if (!chest.GetItemsForPlayer().Any(c => c != null && c.canStackWith(item)))
                        continue;
                    int before = item.Stack;
                    var left = chest.addItem(item);
                    int added = left == null ? before : before - left.Stack;
                    if (added > 0)
                    {
                        moved += added;
                        used.Add(chest);
                    }
                    p.Items[i] = left;
                    item = left;
                    if (item == null)
                        break;
                }
            }
            if (moved == 0)
            {
                Game1.showRedMessage(Tr.T("Nothing in your backpack matches the nearby chests."));
                return;
            }
            Game1.playSound("Ship");
            Game1.addHUDMessage(new HUDMessage($"{Tr.T("Stashed")} {moved} {Tr.T(moved == 1 ? "item into" : "items into")} {used.Count} {Tr.T(used.Count == 1 ? "chest" : "chests")}.") { noIcon = true });
        }

        private static void SortChestsHere()
        {
            var location = Game1.currentLocation;
            if (location == null)
                return;
            int n = 0;
            var seen = new HashSet<object>();
            foreach (var (_, chest, _) in ChestsIn(location))
            {
                if (chest.GetMutex().IsLocked() && !chest.GetMutex().IsLockHeld())
                    continue;
                var items = chest.GetItemsForPlayer();
                if (!seen.Add(items))
                    continue;
                ItemGrabMenu.organizeItemsInList(items);
                n++;
            }
            Game1.playSound("Ship");
            Game1.addHUDMessage(new HUDMessage(n == 0 ? Tr.T("No chests here.") : $"{Tr.T("Sorted")} {n} {Tr.T(n == 1 ? "chest" : "chests")}.") { noIcon = true });
        }

        private static void OpenChestFinder()
        {
            Game1.activeClickableMenu = new ChestFinderMenu(Game1.activeClickableMenu);
        }

        /************ minecarts ************/

        private static void OpenMinecart()
        {
            var p = Game1.player;
            if (p.isRidingHorse())
            {
                Game1.showRedMessage(Tr.T("Get off your horse first."));
                return;
            }
            if (Game1.eventUp || Game1.CurrentEvent != null || Game1.isFestival())
            {
                Game1.showRedMessage(Tr.T("Not during an event or festival."));
                return;
            }
            Game1.activeClickableMenu?.exitThisMenu(false);
            var location = Game1.currentLocation;
            if (location == null)
                return;

            StardewValley.GameData.Minecarts.MinecartNetworkData? network = null;
            string? condition = null;
            if (On(MailModule.KeyCartsAll) && DataLoader.Minecarts(Game1.content).TryGetValue("Default", out network))
            {
                condition = network.UnlockCondition;
                network.UnlockCondition = null; // only while the menu is built
            }
            try
            {
                location.ShowMineCartMenu("Default", null);
            }
            finally
            {
                if (network != null)
                    network.UnlockCondition = condition;
            }
        }

        /************ romance ************/

        private static string? romanceSelected;
        private static List<(string Name, string Display)> romanceList = new();

        private static List<(string Name, string Display)> RefreshRomance()
        {
            var seen = new HashSet<string>();
            var list = new List<(string, string)>();
            Utility.ForEachVillager(npc =>
            {
                try
                {
                    if (npc is not Child && npc.datable.Value && npc.CanSocialize && seen.Add(npc.Name))
                        list.Add((npc.Name, string.IsNullOrWhiteSpace(npc.displayName) ? npc.Name : npc.displayName));
                }
                catch
                {
                    // broken NPC data
                }
                return true;
            });
            romanceList = list.OrderBy(p => p.Item2, StringComparer.CurrentCultureIgnoreCase).ToList();
            return romanceList;
        }

        private static int RomanceIndex()
        {
            if (romanceList.Count == 0)
                return -1;
            int i = romanceList.FindIndex(p => p.Name == romanceSelected);
            if (i < 0)
            {
                romanceSelected = romanceList[0].Name;
                i = 0;
            }
            return i;
        }

        private static void SelectRomance(int index)
        {
            if (index >= 0 && index < romanceList.Count)
                romanceSelected = romanceList[index].Name;
        }

        private static NPC? RomanceTarget()
        {
            RomanceIndex();
            var npc = romanceSelected == null ? null : Game1.getCharacterFromName(romanceSelected, mustBeVillager: true);
            if (npc == null)
                Game1.showRedMessage(Tr.T("Pick a villager first."));
            else if (!npc.datable.Value)
            {
                Game1.showRedMessage($"{npc.displayName} {Tr.T("can't be dated.")}");
                return null;
            }
            return npc;
        }

        private static string RomanceStatus()
        {
            RomanceIndex();
            if (romanceSelected == null)
                return "No datable villagers";
            string display = romanceList.FirstOrDefault(p => p.Name == romanceSelected).Display ?? romanceSelected;
            if (!Game1.player.friendshipData.TryGetValue(romanceSelected, out var f))
                return Tr.F($"{display}: not met");
            string state = f.Status switch
            {
                FriendshipStatus.Dating => "dating",
                FriendshipStatus.Engaged => f.WeddingDate != null ? Tr.F($"engaged, wedding in {Math.Max(0, f.CountdownToWedding)} day(s)") : "engaged",
                FriendshipStatus.Married => "married",
                FriendshipStatus.Divorced => "divorced",
                _ => Tr.F($"{f.Points / 250} hearts"),
            };
            return $"{display}: {state}";
        }

        private static Friendship FriendshipWith(NPC npc)
        {
            var data = Game1.player.friendshipData;
            if (!data.TryGetValue(npc.Name, out var f))
            {
                f = new Friendship();
                data[npc.Name] = f;
            }
            return f;
        }

        private static void StartDating()
        {
            var npc = RomanceTarget();
            if (npc == null)
                return;
            var f = FriendshipWith(npc);
            if (f.IsMarried() || f.IsEngaged() || f.IsDating())
            {
                Game1.showRedMessage($"{Tr.T("You're already together with")} {npc.displayName}.");
                return;
            }
            if (npc.isMarriedOrEngaged())
            {
                Game1.showRedMessage($"{npc.displayName} {Tr.T("is with another farmer.")}");
                return;
            }
            f.Status = FriendshipStatus.Dating;
            f.ProposalRejected = false;
            f.Points = Math.Max(f.Points, 2000); // the bouquet needs 8 hearts
            Game1.player.autoGenerateActiveDialogueEvent("dating_" + npc.Name);
            Game1.player.autoGenerateActiveDialogueEvent("dating");
            Game1.playSound("give_gift");
            Game1.addHUDMessage(new HUDMessage($"{Tr.T("You're now dating")} {npc.displayName}.") { noIcon = true });
        }

        private static void MarryTomorrow()
        {
            var npc = RomanceTarget();
            if (npc == null)
                return;
            var p = Game1.player;
            var f = FriendshipWith(npc);
            if (f.IsMarried() || f.IsEngaged())
            {
                Game1.showRedMessage($"{Tr.T("You're already engaged or married to")} {npc.displayName}.");
                return;
            }
            if (p.isMarriedOrRoommates() || p.isEngaged())
            {
                Game1.showRedMessage(Tr.T("You're already engaged or married to someone else."));
                return;
            }
            if (npc.isMarriedOrEngaged())
            {
                Game1.showRedMessage($"{npc.displayName} {Tr.T("is with another farmer.")}");
                return;
            }
            if (p.HouseUpgradeLevel < 1)
            {
                Game1.showRedMessage(Tr.T("Upgrade your house first: a spouse needs the bigger house."));
                return;
            }

            p.spouse = npc.Name;
            f.Status = FriendshipStatus.Engaged;
            f.RoommateMarriage = false;
            f.ProposalRejected = false;
            f.Points = Math.Max(f.Points, 2500); // the mermaid's pendant needs 10 hearts
            var date = new WorldDate(Game1.Date);
            date.TotalDays++;
            while (!Game1.canHaveWeddingOnDay(date.DayOfMonth, date.Season))
                date.TotalDays++;
            f.WeddingDate = date;
            Game1.playSound("give_gift");
            Game1.addHUDMessage(new HUDMessage($"{Tr.T("Engaged to")} {npc.displayName}: {Tr.T("the wedding is in")} {f.CountdownToWedding} {Tr.T(f.CountdownToWedding == 1 ? "day" : "days")}.") { noIcon = true });
        }

        /************ children ************/

        private static string KidsStatus()
        {
            var kids = Game1.player.getChildren();
            if (kids.Count == 0)
                return "Your children (none yet)";
            int grown = kids.Count(k => k.Age >= 3);
            return Tr.F($"Your children ({kids.Count}, {grown} walking)");
        }

        private static void GrowKids()
        {
            int n = 0;
            foreach (var kid in Game1.player.getChildren())
            {
                if (kid.Age >= 3)
                    continue;
                kid.daysOld.Value = Math.Max(kid.daysOld.Value, 55); // the game's own toddler age, so tomorrow's update agrees
                kid.Age = 3;
                kid.speed = 4;
                kid.reloadSprite();
                n++;
            }
            if (n == 0)
            {
                Game1.showRedMessage(Tr.T(Game1.player.getChildren().Count == 0 ? "You don't have children yet." : "Your children are already walking."));
                return;
            }
            Game1.playSound("give_gift");
            Game1.addHUDMessage(new HUDMessage($"{n} {Tr.T(n == 1 ? "child is now a toddler." : "children are now toddlers.")}") { noIcon = true });
        }

        /************ hooks ************/

        public override void Update(uint ticks)
        {
            UpdateRemote();
            SyncBigGrid();
            var p = Game1.player;
            if (!Context.IsWorldReady || p == null)
                return;
            if (ticks % 10 == 0)
                this.UpdateHorseSpeed(p);
            if (ticks % 30 == 0)
                this.UpdateAutoEat(p);
        }

        public override void DayStarted()
        {
            Game1.player?.buffs.Remove(BuffId);
            this.horseApplied = -1;
            this.eatCooldown = 0;
        }

        public override void ButtonPressed(ButtonPressedEventArgs e)
        {
            if (On(StashKey) && Mod.Config.StashKey.JustPressed())
            {
                Mod.Helper.Input.SuppressActiveKeybinds(Mod.Config.StashKey);
                StashNearby();
            }
            else if (On(ChestsAnywhereKey) && Mod.Config.ChestsKey.JustPressed() && Context.IsPlayerFree)
            {
                Mod.Helper.Input.SuppressActiveKeybinds(Mod.Config.ChestsKey);
                OpenChestList();
            }
            else if (Mod.Config.MinecartKey.IsBound && Mod.Config.MinecartKey.JustPressed())
            {
                Mod.Helper.Input.SuppressActiveKeybinds(Mod.Config.MinecartKey);
                OpenMinecart();
            }
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            // Player > Buff maker
            foreach (var stat in BuffStats)
            {
                var s = stat;
                yield return Slider(BuffPrefix + s.Key, s.Label, 0, s.Max, 0,
                    v => v == 0 ? "Off" : s.Key == "energy" ? $"+{v * 25}" : $"+{v}{Tr.T(s.Unit)}",
                    Tr.F($"How much {s.Label.ToLowerInvariant()} the custom buff gives. Press Apply below to get it."),
                    "buff maker custom potion " + s.Label.ToLowerInvariant(), icon: s.Icon);
            }
            yield return Slider(BuffDurationKey, "Buff lasts", 0, DurationNames.Length - 1, DurationNames.Length - 1, v => DurationNames[Math.Clamp(v, 0, DurationNames.Length - 1)],
                "How long the custom buff lasts, in game time. All day ends when you sleep.", "buff duration time how long", icon: "time");
            yield return new ActionsOption("player.buff.apply", "Custom buff",
                new Act(() => "Apply", ApplyBuff, () => Context.IsWorldReady, "gulp"),
                new Act(() => "Clear", ClearBuff, () => Context.IsWorldReady))
            {
                DynamicLabel = () => Context.IsWorldReady && Game1.player.hasBuff(BuffId) ? "Custom buff (active)" : "Custom buff",
                Description = "Apply gives you one buff with the stats above (it replaces the last one). Clear removes it and resets the sliders.",
                Keywords = "buff maker custom potion apply clear",
                Icon = "buffmaker",
            };

            // Player > Survival
            yield return Slider(AutoEatKey, "Auto-eat when tired", 0, 5, 0, v => v == 0 ? Tr.T("Off") : Tr.F($"below {v * 10}%"),
                "When energy or health drops below this, you eat the cheapest snack in your backpack. Cooked dishes and artisan goods are never eaten. Not during events or menus.",
                "auto eat food tired energy health hunger snack", icon: "item:(O)20");

            // Movement > Quick travel
            yield return Slider(HorseSpeedKey, "Horse speed", 0, 10, 0, v => v == 0 ? "Normal" : $"x{1 + v / 10f:0.0}",
                "Ride faster. Only while you're on your horse.", "horse ride mount speed fast gallop", icon: "horseshoe");
            yield return new ActionsOption("move.minecart", "Minecart",
                new Act(() => "Ride", OpenMinecart, () => Context.IsWorldReady, "smallSelect"))
            {
                DynamicLabel = () => Mod.Config.MinecartKey.IsBound ? Tr.F($"Minecart ({Mod.Config.MinecartKey})") : Tr.T("Minecart"),
                Description = "Opens the minecart destination list from anywhere, once the minecarts are repaired (or right away with Every stop open). You can set a key for it in Settings.",
                Keywords = "minecart mine cart travel quarry bus town",
                Icon = "minecart",
            };

            // Tools > Chests
            yield return new ToggleOption(StashKey, "Stash to nearby chests", () => On(StashKey), v => Set(StashKey, v))
            {
                DynamicLabel = () => Tr.F($"Stash to nearby chests ({Mod.Config.StashKey})"),
                Description = "Press the stash key to put backpack items into nearby chests that already hold the same item. Your toolbar row is left alone.",
                Keywords = "stash quick stack chest deposit store nearby",
                Icon = "chest",
            };
            yield return new ToggleOption(StashButtonKey, "Stash button in the inventory", () => StashButtonOn, v => Set(StashButtonKey, v ? 1 : 0))
            {
                Description = "A button under the inventory's sort button does the same as the stash key: backpack items go into nearby chests that already hold them.",
                Keywords = "stash quick stack chest button inventory convenient",
                Icon = "stashbutton",
            };
            yield return Slider(StashRadiusKey, "Stash radius", 1, 15, 5, v => Tr.F($"{v} tiles"),
                "How far away a chest can be for the stash key and the stash button.", "stash chest radius range distance", icon: "chest",
                available: () => On(StashKey) || StashButtonOn);
            yield return new ActionsOption("tools.chests", "Chests",
                new Act(() => "List", OpenChestList, () => Context.IsWorldReady && On(ChestsAnywhereKey), "bigSelect"),
                new Act(() => "Find", OpenChestFinder, () => Context.IsWorldReady, "bigSelect"),
                new Act(() => "Sort", SortChestsHere, () => Context.IsWorldReady, "Ship"))
            {
                Description = "List shows every chest and fridge (needs Open any chest from anywhere). Find searches every chest in the world (fridges and the Junimo chest too) and shows where things are and how many. Sort tidies every chest in this location.",
                Keywords = "chests anywhere list open all chest find search where item sort organize tidy fridge junimo",
                Icon = IconOr("chestlist", "search"),
            };

            yield return new ToggleOption(ChestsAnywhereKey, "Open any chest from anywhere", () => On(ChestsAnywhereKey), v => Set(ChestsAnywhereKey, v))
            {
                DynamicLabel = () => Tr.F($"Open any chest from anywhere ({Mod.Config.ChestsKey})"),
                HotkeyOpens = OpenChestList,
                Description = "One list of every chest and fridge in the world: click one to open it, give it a name, or search by chest, place or item. The list also opens the shipping bin. An open chest gets arrows to go to the next one, and the left and right arrow keys do the same. Names from the Chests Anywhere mod are used too. In co-op, chests in a place where another player is can't be opened from far away.",
                Keywords = "chests anywhere remote open all list storage fridge rename name switch",
                Icon = IconOr("chestsanywhere", "chest"),
            };
            yield return new ToggleOption(ChestNamesKey, "Show chest names", () => On(ChestNamesKey), v => Set(ChestNamesKey, v))
            {
                Description = "Point at a chest you named to see its name. Give names in the list of all chests.",
                Keywords = "chest name label tooltip hover",
                Icon = IconOr("chestnames", "chest"),
            };
            yield return new ToggleOption(BigChestsKey, "Chests with no limit", () => On(BigChestsKey), v => Set(BigChestsKey, v))
            {
                Description = OtherStorageMod
                    ? "Off: another storage mod you have installed already handles chest size."
                    : "Chests, big chests, stone chests, Junimo chests and fridges take as many items as you put in. Scroll or use the arrows to see them all. Switched off or without G-Core nothing is lost: the first page shows, and the rest moves up as you take items out.",
                Keywords = "unlimited storage chest size bigger fridge capacity space infinite",
                Icon = IconOr("chestunlimited", "chest"),
                Available = () => !OtherStorageMod && this.IsPatched(BigChestsKey),
            };

            // Villagers > Romance
            if (Context.IsWorldReady)
            {
                var names = RefreshRomance();
                string[] labels = names.Count > 0 ? names.ConvertAll(n => n.Display).ToArray() : new[] { Tr.T("(none)") };
                yield return new ChoiceOption("friends.romancepick", "Sweetheart", labels, RomanceIndex, SelectRomance)
                {
                    Description = "Choose who Date and Marry tomorrow work on. Only villagers you can date are listed.",
                    Keywords = "romance date marry spouse pick sweetheart",
                    Icon = "item:(O)458",
                };
                yield return new ActionsOption("friends.romance", "Romance",
                    new Act(() => "Date", StartDating, () => romanceList.Count > 0, "give_gift"),
                    new Act(() => "Marry tomorrow", MarryTomorrow, () => romanceList.Count > 0, "give_gift"))
                {
                    DynamicLabel = RomanceStatus,
                    Description = "Date: you're dating them, just like after giving a bouquet. Marry tomorrow: you're engaged and the wedding is the next day the calendar allows (needs the first house upgrade).",
                    Keywords = "romance date dating bouquet marry marriage wedding engaged spouse pendant",
                    Icon = "item:(O)460",
                };
                yield return new ActionsOption("friends.kids", "Your children",
                    new Act(() => "Grow up", GrowKids, () => Context.IsWorldReady, "give_gift"))
                {
                    DynamicLabel = KidsStatus,
                    Description = "Your babies become toddlers right away, so they walk around the house.",
                    Keywords = "children kids baby toddler grow child age",
                    HostOnly = true,
                    Icon = "kidsgrow",
                };
            }
        }
    }
}
