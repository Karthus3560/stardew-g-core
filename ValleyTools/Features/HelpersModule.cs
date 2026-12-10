using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.Shops;
using StardewValley.Objects;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>Hire Help: pay up to three single villagers to work beside you for a few hours or the whole day. They really
    /// leave their schedule, follow you everywhere, work in their own way and hand you what they find.</summary>
    internal sealed partial class HelpersModule : FeatureModule
    {
        public override string Id => "helpers";
        public override string Name => "Hire Help";
        public override string Icon => IconOr("hire", "player");
        public override bool TopTab => true;

        private const string DeliveryKey = "helpers.delivery";
        private const string QuipsKey = "helpers.quips";
        private const string ShopkeepersKey = "helpers.shopkeepers"; // old toggle, read once by WhoCanBeHired
        private const string WhoKey = "helpers.who";
        private static readonly string[] WhoNames = { "Singles, no shopkeepers", "Single villagers", "Everyone in the valley" };

        /// <summary>0 singles without shopkeepers, 1 all singles, 2 every grown-up villager.</summary>
        private static int WhoCanBeHired => Math.Clamp(Val(WhoKey, 2), 0, WhoNames.Length - 1);
        private const string ParcelMail = "K4rthus.ValleyTools_HelperParcel";
        private const int MaxHires = 3;
        private const int PricePerHour = 50;
        private const int PriceDay = 250;

        private static readonly string[] DeliveryNames = { "Straight to my bag", "Nearest chest", "Keep it in their bag" };

        private sealed class Hired
        {
            public int Level = 1;
            public NPC Npc = null!;
            public HelperProfile P = null!;
            public HelperRole? Job; // null: whatever fits
            public int Start, End, Hours;
            public readonly Chest Bag = new(true);
            public int OldSpeed;
            public bool OldPass;
            public bool Left; // left behind (couldn't follow you somewhere)

            // work (HelpersWork.cs)
            public HelperRole Doing;
            public object? Target;
            public Vector2 TargetTile;
            public int Cooldown;
            public int Swing;
            public string? SwingItem;
            public Point PathGoal = new(-1, -1);
            public int PathTick = -1000;
            public int ThinkTick;
            public int SayTick = -100000;
            public Item? Shown;
            public int ShownTicks;
            public HelperFish? Fish;
            public int Healed;
            public bool OwnSwing; // an add-on character animating this swing itself
        }

        private readonly List<Hired> hires = new();
        private readonly List<Item> parcel = new();
        private readonly List<string> parcelFrom = new();
        private bool eventsHooked;

        private static string IconOr(string wanted, string fallback) => Mod.Icons.ContainsKey(wanted) ? wanted : fallback;

        /************ setup ************/

        public override void Patch(Harmony harmony)
        {
            if (this.eventsHooked)
                return;
            this.eventsHooked = true;
            var events = Mod.Helper.Events;
            events.GameLoop.DayEnding += (_, _) =>
            {
                try
                {
                    this.EndOfDay();
                }
                catch (Exception ex)
                {
                    Monitor.Log($"Hire Help: end of day failed: {ex}", LogLevel.Error);
                }
            };
            events.GameLoop.ReturnedToTitle += (_, _) =>
            {
                this.hires.Clear();
                this.parcel.Clear();
                this.parcelFrom.Clear();
            };
            events.Content.AssetRequested += this.OnAssetRequested;
        }

        private void OnAssetRequested(object? sender, AssetRequestedEventArgs e)
        {
            if (!e.NameWithoutLocale.IsEquivalentTo("Data/Mail"))
                return;
            e.Edit(asset =>
            {
                var data = asset.AsDictionary<string, string>().Data;
                string from = this.parcelFrom.Count > 0 ? string.Join(" & ", this.parcelFrom.Distinct()) : "your helpers";
                data[ParcelMail] = $"Hi @,^I held on to the things I found while helping you yesterday. I left them in a box by your door.^   -{from}[#]Things from your helper";
            });
        }

        /************ who can be hired ************/

        private static HashSet<string>? shopOwners;

        private static HashSet<string> ShopOwners()
        {
            if (shopOwners != null)
                return shopOwners;
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var shop in DataLoader.Shops(Game1.content).Values)
                {
                    foreach (var owner in shop.Owners ?? new List<ShopOwnerData>())
                    {
                        if (owner.Type == ShopOwnerType.NamedNpc && !string.IsNullOrWhiteSpace(owner.Name))
                            set.Add(owner.Name);
                    }
                }
            }
            catch (Exception ex)
            {
                Monitor.Log($"Hire Help: couldn't read shop owners: {ex.Message}", LogLevel.Trace);
            }
            return shopOwners = set;
        }

        /// <summary>Villagers (vanilla or modded), met or not, by the 'Who can be hired' setting; never children.</summary>
        private static List<string> Candidates()
        {
            var list = new List<string>();
            if (!Context.IsWorldReady || Game1.characterData == null)
                return list;
            int who = WhoCanBeHired;
            foreach (var pair in Game1.characterData)
            {
                // offered by another mod: always listed, even while they aren't in the world
                if (HelperRoster.External.ContainsKey(pair.Key))
                {
                    list.Add(pair.Key);
                    continue;
                }
                bool single = pair.Value.CanBeRomanced || pair.Key == "Krobus";
                if (who < 2 && !single)
                    continue;
                if (pair.Value.Age == StardewValley.GameData.Characters.NpcAge.Child)
                    continue;
                // strangers are fine (hiring is how you meet them), but not the ones the game never shows socially
                bool met = Game1.player.friendshipData.ContainsKey(pair.Key);
                if (!met && (pair.Value.SocialTab == StardewValley.GameData.Characters.SocialTabBehavior.HiddenAlways || pair.Value.CanSocialize == "FALSE"))
                    continue;
                if (who == 0 && ShopOwners().Contains(pair.Key))
                    continue;
                if (Game1.getCharacterFromName(pair.Key) == null)
                    continue;
                list.Add(pair.Key);
            }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        private Hired? HireOf(string name) => this.hires.FirstOrDefault(h => h.Npc.Name == name);

        private static int Price(int hours) => hours <= 0 ? PriceDay : Math.Min(PriceDay, hours * PricePerHour);

        /// <summary>Why this villager can't be hired right now, or null.</summary>
        private string? CantHire(string name, int hours)
        {
            if (!Context.IsWorldReady)
                return "not in a game";
            if (!Context.IsMainPlayer)
                return "only the host can hire";
            if (this.HireOf(name) != null)
                return "already working for you";
            if (this.hires.Count >= MaxHires)
                return $"you already have {MaxHires} helpers";
            if (Game1.timeOfDay >= 2400)
                return "it's too late, everyone's going to bed";
            if (Game1.eventUp || Game1.isFestival())
                return "not during an event or festival";
            if (HelperRoster.External.TryGetValue(name, out var external))
            {
                string? reason = null;
                try
                {
                    reason = external.Unavailable?.Invoke();
                }
                catch (Exception ex)
                {
                    ModEntry.Instance.LogOnce("hire-external-" + name, $"Hire Help: {name}'s mod failed to say if they can work: {ex.Message}", LogLevel.Trace);
                }
                if (reason != null)
                    return reason;
            }
            else
            {
                var npc = Game1.getCharacterFromName(name);
                if (npc?.currentLocation == null || npc.IsInvisible)
                    return "they're away today";
            }
            if (Game1.player.Money < Price(hours))
                return "not enough money";
            return null;
        }

        /************ hiring ************/

        private void Hire(string name, int hours)
        {
            if (this.CantHire(name, hours) is { } why)
            {
                Game1.showRedMessage($"Can't hire {name}: {why}.");
                return;
            }
            var npc = Game1.getCharacterFromName(name);
            if (HelperRoster.External.TryGetValue(name, out var external) && (npc?.currentLocation == null || npc.currentLocation != Game1.currentLocation))
            {
                // an add-on character: their mod brings them to you
                try
                {
                    var spot = FreeTileNear(Game1.currentLocation, Game1.player.Tile, this.hires.Count) ?? Game1.player.Tile;
                    npc = external.Summon(Game1.currentLocation, spot);
                }
                catch (Exception ex)
                {
                    Monitor.Log($"Hire Help: {name}'s mod couldn't bring them: {ex}", LogLevel.Warn);
                    npc = null;
                }
            }
            if (npc?.currentLocation == null)
            {
                Game1.showRedMessage($"Can't hire {name}: they're away today.");
                return;
            }
            bool stranger = !Game1.player.friendshipData.ContainsKey(name);
            int cost = Price(hours);
            Game1.player.Money -= cost;
            Game1.playSound("purchaseClick");

            var h = new Hired
            {
                Npc = npc,
                P = HelperRoster.For(name),
                Start = Game1.timeOfDay,
                Hours = hours,
                End = hours <= 0 ? 2600 : Math.Min(2600, Utility.ModifyTime(Game1.timeOfDay, hours * 60)),
                OldSpeed = npc.speed,
                OldPass = npc.farmerPassesThrough,
            };
            // leave their schedule for today (the game resets this every morning)
            npc.ignoreScheduleToday = true;
            npc.controller = null;
            npc.temporaryController = null;
            npc.Halt();
            npc.farmerPassesThrough = true;
            h.Level = LevelOf(name);
            npc.speed = Speed(h);
            this.hires.Add(h);
            if (npc.currentLocation != Game1.currentLocation || Vector2.Distance(npc.Tile, Game1.player.Tile) > 4f)
                this.BringAlong(h, force: true);
            Game1.showGlobalMessage($"{npc.displayName} works for you until {Game1.getTimeOfDayString(h.End)} ({cost}g).");
            if (Game1.activeClickableMenu is ToolsMenu)
                Game1.exitActiveMenu();
            if (stranger)
            {
                // first time you meet: the job is the introduction
                Game1.player.friendshipData[name] = new Friendship();
                string intro = h.P.Intro(npc.displayName, Game1.player.Name);
                try
                {
                    npc.setNewDialogue(new Dialogue(npc, null, intro), add: false);
                    Game1.drawDialogue(npc);
                }
                catch
                {
                    npc.showTextAboveHead(intro.Replace("#$b#", " "), duration: 4000);
                }
                h.SayTick = Game1.ticks;
            }
            else
                this.Say(h, "hire", force: true);
        }

        /// <summary>End the contract: hand over what they carry, a bit of friendship for the work, then they go home and rest
        /// for the rest of the day (their schedule picks up again tomorrow).</summary>
        private void Dismiss(Hired h, bool endOfDay = false)
        {
            if (!this.hires.Remove(h))
                return;
            // a bit of experience for the time worked, too
            this.Gain(h, Math.Max(1, Utility.CalculateMinutesBetweenTimes(h.Start, Math.Min(Game1.timeOfDay, h.End)) / 60) * 3);
            var npc = h.Npc;
            if (!endOfDay && npc.currentLocation == Game1.currentLocation)
                this.Say(h, "bye", force: true);

            // what's left in their bag
            var left = h.Bag.Items.Where(i => i != null).ToList();
            h.Bag.Items.Clear();
            int kept = 0;
            foreach (var item in left)
            {
                if (!endOfDay && Game1.player.addItemToInventoryBool(item))
                    continue;
                this.parcel.Add(item);
                kept++;
            }
            if (kept > 0 && !this.parcelFrom.Contains(npc.displayName))
                this.parcelFrom.Add(npc.displayName);
            if (h.Fish?.Catch is { } fish)
                this.parcel.Add(fish);

            int worked = Math.Max(1, (Utility.ConvertTimeToMinutes(Math.Min(Game1.timeOfDay, h.End)) - Utility.ConvertTimeToMinutes(h.Start)) / 60);
            Game1.player.changeFriendship(Math.Min(80, worked * 10), npc);

            npc.controller = null;
            npc.temporaryController = null;
            npc.Halt();
            npc.speed = h.OldSpeed;
            npc.farmerPassesThrough = h.OldPass;
            npc.ignoreScheduleToday = true; // rest at home until tomorrow
            try
            {
                if (HelperRoster.External.TryGetValue(npc.Name, out var external))
                    external.SendOff(npc); // an add-on character: their mod takes them away
                else
                    Game1.warpCharacter(npc, npc.DefaultMap, npc.DefaultPosition / Game1.tileSize);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Hire Help: couldn't send {npc.Name} home: {ex.Message}", LogLevel.Warn);
            }

            if (!endOfDay)
            {
                string text = $"{npc.displayName} went home.";
                if (kept > 0)
                    text += $" Your bag was full, so {kept} thing{(kept == 1 ? "" : "s")} will be by your door tomorrow.";
                Game1.showGlobalMessage(text);
            }
        }

        private void EndOfDay()
        {
            foreach (var h in this.hires.ToList())
                this.Dismiss(h, endOfDay: true);
            if (this.parcel.Count == 0)
                return;
            // a gift box by the farmhouse door, like the game's own deliveries, and a letter in the morning
            var farm = Game1.getFarm();
            var door = farm.GetMainFarmHouseEntry();
            Vector2? spot = null;
            for (int dy = 1; dy <= 4 && spot == null; dy++)
            {
                for (int dx = -3; dx <= 3 && spot == null; dx++)
                {
                    var t = new Vector2(door.X + dx, door.Y + dy);
                    if (farm.isTilePassable(t) && !farm.objects.ContainsKey(t) && !farm.terrainFeatures.ContainsKey(t) && farm.getBuildingAt(t) == null)
                        spot = t;
                }
            }
            if (spot is { } at)
            {
                farm.objects.Add(at, new Chest(new List<Item>(this.parcel), at, giftbox: true));
                Game1.player.mailForTomorrow.Add(ParcelMail);
                Mod.Helper.GameContent.InvalidateCache("Data/Mail");
            }
            else
            {
                foreach (var item in this.parcel)
                    Game1.player.team.returnedDonations.Add(item); // nowhere to put it: Lost and Found
                Game1.player.team.newLostAndFoundItems.Value = true;
            }
            this.parcel.Clear();
        }

        public override void DayStarted()
        {
            this.parcelFrom.Clear();
        }

        /************ talking ************/

        private void Say(Hired h, string kind, bool force = false)
        {
            if (!force && (!OnByDefault(QuipsKey) || Game1.ticks - h.SayTick < 600 || Game1.random.NextDouble() > 0.35))
                return;
            if (h.Npc.currentLocation != Game1.currentLocation)
                return;
            string text = h.P.Line(kind);
            if (text.Length == 0)
                return;
            h.SayTick = Game1.ticks;
            h.Npc.showTextAboveHead(text, duration: 2500);
        }

        private static bool OnByDefault(string key) => Val(key, 1) != 0;

        public override void ButtonPressed(ButtonPressedEventArgs e)
        {
            if (this.hires.Count == 0 || !e.Button.IsActionButton() || Game1.activeClickableMenu != null)
                return;
            var cursor = e.Cursor.AbsolutePixels;
            foreach (var h in this.hires)
            {
                var npc = h.Npc;
                if (npc.currentLocation != Game1.currentLocation)
                    continue;
                var box = npc.GetBoundingBox();
                box.Inflate(16, 48);
                box.Y -= 32;
                if (!box.Contains((int)cursor.X, (int)cursor.Y) || Vector2.Distance(npc.Tile, Game1.player.Tile) > 3.5f)
                    continue;
                Mod.Helper.Input.Suppress(e.Button);
                this.Talk(h);
                return;
            }
        }

        private void Talk(Hired h)
        {
            var npc = h.Npc;
            npc.faceTowardFarmerForPeriod(3000, 4, false, Game1.player);
            int items = h.Bag.Items.Count(i => i != null);
            string job = h.Job is { } r ? HelperRoster.RoleName(r).ToLowerInvariant() : "whatever fits";
            string question = $"{npc.displayName}: {h.P.Line("talk")} (job: {job}, until {Game1.getTimeOfDayString(h.End)})";
            var answers = new List<Response>
            {
                new("bag", items > 0 ? $"Open your bag ({items})" : "Open your bag (empty)"),
                new("job", "Change job"),
                new("chat", "Just chat"),
                new("dismiss", "That's all for today"),
                new("cancel", "Never mind"),
            };
            Game1.currentLocation.createQuestionDialogue(question, answers.ToArray(), (who, answer) =>
            {
                switch (answer)
                {
                    case "bag":
                        h.Bag.ShowMenu();
                        break;
                    case "job":
                        DelayedAction.functionAfterDelay(() => this.AskJob(h), 50);
                        break;
                    case "chat":
                        DelayedAction.functionAfterDelay(() => npc.checkAction(Game1.player, npc.currentLocation), 50);
                        break;
                    case "dismiss":
                        this.Dismiss(h);
                        break;
                }
            }, npc);
        }

        private void AskJob(Hired h)
        {
            var answers = new List<Response> { new("auto", "Whatever fits here") };
            foreach (var role in h.P.Roles)
                answers.Add(new Response(role.ToString(), $"{HelperRoster.RoleName(role)}: {HelperRoster.RoleWork(role)}"));
            answers.Add(new Response("cancel", "Never mind"));
            Game1.currentLocation.createQuestionDialogue($"{h.Npc.displayName}: What should I do?", answers.ToArray(), (who, answer) =>
            {
                if (answer == "auto")
                    h.Job = null;
                else if (Enum.TryParse<HelperRole>(answer, out var role))
                    h.Job = role;
                else
                    return;
                h.Target = null;
                h.Fish = null;
                this.Say(h, "hire", force: true);
            }, h.Npc);
        }

        /************ delivery ************/

        /// <summary>Hand over something they found, the way you chose; what doesn't fit stays in their bag.</summary>
        private void Deliver(Hired h, Item item)
        {
            h.Shown = item.getOne();
            h.ShownTicks = 50;
            int mode = Math.Clamp(Val(DeliveryKey), 0, DeliveryNames.Length - 1);
            if (mode == 1)
            {
                var chest = NearestChest(h.Npc.currentLocation, h.Npc.Tile);
                if (chest != null)
                {
                    var leftover = FarmActions.StoreInChest(chest, item);
                    if (leftover == null)
                        return;
                    item = leftover;
                }
                else if (FarmActions.HarvestChest() is { } harvest)
                {
                    var leftover = FarmActions.StoreInChest(harvest, item);
                    if (leftover == null)
                        return;
                    item = leftover;
                }
                else
                    this.Say(h, "nochest");
            }
            else if (mode == 0)
            {
                if (Game1.player.addItemToInventoryBool(item))
                    return;
                this.Say(h, "full");
            }
            var rest = h.Bag.addItem(item);
            if (rest != null)
            {
                // even their bag is full: drop it at your feet
                Game1.createItemDebris(rest, Game1.player.getStandingPosition(), -1, Game1.player.currentLocation);
                this.Say(h, "full");
            }
        }

        private static Chest? NearestChest(GameLocation location, Vector2 near)
        {
            Chest? best = null;
            float bestDist = 25f;
            foreach (var pair in location.objects.Pairs)
            {
                if (pair.Value is not Chest { playerChest.Value: true, giftbox.Value: false } chest || chest.SpecialChestType != Chest.SpecialChestTypes.None)
                    continue;
                float d = Vector2.Distance(pair.Key, near);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = chest;
                }
            }
            return best;
        }

        /************ menu ************/

        public override IEnumerable<MenuOption> Build()
        {
            yield return new HeaderOption("Working for you");
            for (int i = 0; i < MaxHires; i++)
            {
                int slot = i;
                Hired? At() => slot < this.hires.Count ? this.hires[slot] : null;
                yield return new ActionsOption($"helpers.slot{slot}", $"Helper {slot + 1}",
                    new Act(() => At() != null ? "Bag" : "", () =>
                    {
                        if (At() is { } h)
                        {
                            Game1.exitActiveMenu();
                            h.Bag.ShowMenu();
                        }
                    }, () => At() != null),
                    new Act(() => At() != null ? "Send home" : "", () =>
                    {
                        if (At() is { } h)
                            this.Dismiss(h);
                    }, () => At() != null))
                {
                    HostOnly = true,
                    CustomLabel = (b, r, enabled) => this.DrawSlot(b, r, At()),
                    Description = "Talk to a helper in the world for more: open their bag, change their job, chat (gifts work too) or send them home. "
                                  + "When they go home, anything still in their bag goes to your bag, or to a gift box by your door the next morning.",
                    Keywords = "hire helper villager companion bag dismiss",
                };
            }

            yield return new HeaderOption("Helper settings");
            yield return new ChoiceOption(DeliveryKey, "What they find goes", DeliveryNames, () => Math.Clamp(Val(DeliveryKey), 0, DeliveryNames.Length - 1), v => Set(DeliveryKey, v))
            {
                Icon = IconOr("satchel", "backpack"),
                HostOnly = true,
                Description = "Straight to your bag (what doesn't fit stays in their bag), the nearest chest within 25 tiles (else the Farm page's harvest chest, else their bag), "
                              + "or kept in their bag until you take it. Talk to them to open their bag.",
                Keywords = "hire helper delivery bag chest",
            };
            yield return new ToggleOption(QuipsKey, "Helpers talk while working", () => OnByDefault(QuipsKey), v => Set(QuipsKey, v))
            {
                Icon = IconOr("helpers", "scroll"),
                Description = "Short lines above their heads, in their own voice, now and then.",
                Keywords = "hire helper speech talk lines",
            };
            yield return new ToggleOption(TreesKey, "Lumberjacks cut down grown trees", () => OnByDefault(TreesKey), v => Set(TreesKey, v))
            {
                Icon = IconOr("hire_trees", "axe"),
                HostOnly = true,
                Description = "Off: lumberjacks only clear stumps, big logs and twigs. Fruit trees, tapped trees and saplings are never touched.",
                Keywords = "hire helper lumberjack tree chop axe stump log",
            };
            yield return new ChoiceOption(WhoKey, "Who can be hired", WhoNames, () => WhoCanBeHired, v => Set(WhoKey, v))
            {
                Icon = IconOr("hire_who", "shopbag"),
                HostOnly = true,
                Description = "Singles only (leaving out villagers who run or mind a shop), all singles, or every grown-up villager, met or not (Willy, Clint, Robin, Linus...). "
                              + "A shopkeeper's shop is closed while they work for you, like when they're away.",
                Keywords = "hire helper who shop owner everyone singles willy clint",
            };

            yield return new HeaderOption("Hire someone");
            yield return new NoteOption("helpers.note", $"{PricePerHour}g an hour, or {PriceDay}g for the whole day. Up to {MaxHires} at once. Anyone in the valley, modded villagers too (see 'Who can be hired'). Strangers introduce themselves on their first job.") { Icon = IconOr("hire_hours", "money") };
            var names = Candidates();
            if (names.Count == 0)
                yield return new NoteOption("helpers.none", Context.IsWorldReady ? "Nobody around to hire right now." : "Load a save first.");
            foreach (string name in names)
            {
                var p = HelperRoster.For(name);
                string weapon = WeaponDisplay(p);
                yield return new ActionsOption("helpers.hire." + name, name,
                    new Act(() => $"1h {Price(1)}g", () => this.Hire(name, 1), () => this.CantHire(name, 1) == null),
                    new Act(() => $"3h {Price(3)}g", () => this.Hire(name, 3), () => this.CantHire(name, 3) == null),
                    new Act(() => $"4h {Price(4)}g", () => this.Hire(name, 4), () => this.CantHire(name, 4) == null),
                    new Act(() => $"Day {PriceDay}g", () => this.Hire(name, 0), () => this.CantHire(name, 0) == null))
                {
                    Icon = "portrait:" + name,
                    HostOnly = true,
                    CustomLabel = (b, r, enabled) => DrawCandidate(b, r, name, p, weapon, enabled, this.CantHire(name, 1)),
                    Description = $"{p.About} {HelperRoster.RoleName(p.Main)}: {HelperRoster.RoleWork(p.Main)}. "
                                  + (p.Second != p.Main ? $"{HelperRoster.RoleName(p.Second)}: {HelperRoster.RoleWork(p.Second)}. " : "")
                                  + $"Helper level {LevelOf(name)} of {MaxLevel}: each level hits 10% harder, works 4% faster and walks a little quicker. They level up by working for you. "
                                  + $"Fights with: {weapon}. They leave their schedule while working, follow you anywhere (not into festivals), and go home to rest afterwards.",
                    Keywords = $"hire helper {name} {p.Main} {p.Second}",
                };
            }
        }

        private static string WeaponDisplay(HelperProfile p)
            => WeaponId(p) is { } id ? ItemRegistry.GetDataOrErrorItem(id).DisplayName : p.Weapon;

        /// <summary>The qualified id of the helper's weapon, found by its internal name (null if no such weapon).</summary>
        private static string? WeaponId(HelperProfile p)
        {
            foreach (var pair in Game1.weaponData)
            {
                if (string.Equals(pair.Value.Name, p.Weapon, StringComparison.OrdinalIgnoreCase))
                    return "(W)" + pair.Key;
            }
            return null;
        }

        /// <summary>A small "Lv 3" badge with an XP bar under it; returns the x after it.</summary>
        private static int DrawLevel(SpriteBatch b, string name, int x, int y)
        {
            string text = LevelText(name);
            var size = Game1.smallFont.MeasureString(text);
            int w = (int)size.X + 16;
            StardewValley.Menus.IClickableMenu.drawTextureBox(b, Game1.mouseCursors, Ui.ButtonBox, x, y - 2, w, 34, Color.White, 3f, false);
            Utility.drawTextWithShadow(b, text, Game1.smallFont, new Vector2(x + 8, y + 1), Game1.textColor, 0.8f);
            float progress = LevelProgress(name);
            b.Draw(Game1.staminaRect, new Rectangle(x + 6, y + 26, w - 12, 3), Color.Black * 0.25f);
            b.Draw(Game1.staminaRect, new Rectangle(x + 6, y + 26, (int)((w - 12) * progress), 3), LevelOf(name) >= MaxLevel ? Color.Gold : Color.LimeGreen);
            return x + w;
        }

        private static void DrawCandidate(SpriteBatch b, Rectangle r, string name, HelperProfile p, string weapon, bool enabled, string? why)
        {
            var color = enabled ? Game1.textColor : Ui.Disabled;
            Utility.drawTextWithShadow(b, Ui.Fit(name, r.Width, Game1.dialogueFont, 0.7f), Game1.dialogueFont, new Vector2(r.X, r.Y + 4), color, 0.7f);
            // job icons instead of job names (hover the row for the full text)
            int x = r.X;
            foreach (var role in p.Roles)
            {
                Ui.IconAt(b, HelperRoster.JobIcon(role), x, r.Y + 38, 32, enabled ? null : Color.Gray);
                x += 38;
            }
            bool met = Game1.player.friendshipData.ContainsKey(name);
            int hearts = Game1.player.getFriendshipHeartLevelForNPC(name);
            x = DrawLevel(b, name, x + 4, r.Y + 40) + 4;
            string line = why != null && why != "not enough money" ? Framework.Tr.T(why) : met ? $"{weapon}, {hearts} {Framework.Tr.T("hearts")}" : $"{weapon}, {Framework.Tr.T("not met yet")}";
            Ui.Text(b, Ui.Fit(line, r.Right - x - 6), x + 6, r.Y + 42, Ui.Disabled);
        }

        private void DrawSlot(SpriteBatch b, Rectangle r, Hired? h)
        {
            if (h == null)
            {
                Ui.TextMid(b, "Free slot", r, 0, Ui.Disabled);
                return;
            }
            var portrait = new Rectangle(r.X - 62, r.Center.Y - 24, 48, 48);
            GameIcons.TryDraw(b, "portrait:" + h.Npc.Name, portrait, Color.White);
            Utility.drawTextWithShadow(b, Ui.Fit(h.Npc.displayName, r.Width, Game1.dialogueFont, 0.7f), Game1.dialogueFont, new Vector2(r.X, r.Y + 4), Game1.textColor, 0.7f);
            int items = h.Bag.Items.Count(i => i != null);
            string where = h.Npc.currentLocation == Game1.player.currentLocation ? "with you" : "left behind, catches up when you move";
            int tx = r.X;
            foreach (var role in h.Job is { } only ? new[] { only } : h.P.Roles)
            {
                Ui.IconAt(b, HelperRoster.JobIcon(role), tx, r.Y + 38, 32);
                tx += 38;
            }
            tx = DrawLevel(b, h.Npc.Name, tx + 4, r.Y + 40) + 4;
            Ui.Text(b, Ui.Fit($"{Framework.Tr.T("until")} {Game1.getTimeOfDayString(h.End)}, {items} in bag, {where}", r.Right - tx - 6), tx + 6, r.Y + 42, Ui.Disabled);
        }
    }
}
