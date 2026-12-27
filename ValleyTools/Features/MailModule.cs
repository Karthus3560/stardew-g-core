using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Inventories;
using StardewValley.Menus;
using StardewValley.Objects;
using StardewValley.Tools;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>
    /// Mail & phone: a post that carries real items (tools keep their enchantments), deliveries by mail (Clint's
    /// tools, geodes, the lost and found, quest rewards), sending gifts and things to sell by mail, a phone that can
    /// call every shop with orders arriving by mail, and one minecart network joined to Central Station.
    /// </summary>
    internal sealed partial class MailModule : FeatureModule
    {
        public override string Id => "mail";
        public override string Name => "Mail & phone";
        public override string Icon => "mailphone";

        private const string KeyTools = "mail.tools";
        private const string KeyLostFound = "mail.lostfound";
        private const string KeyQuests = "mail.quests";

        private static MailModule? self;

        /************ the post ************/

        /// <summary>Letter ids in the mailbox: this prefix plus the parcel number.</summary>
        private const string LetterPrefix = "K4rthus.StardewGCore.Post.";
        private const string DataPrefix = "K4rthus.StardewGCore/post.";
        private const string CounterKey = "K4rthus.StardewGCore/post.next";

        /// <summary>A parcel's letter, kept in the player's mod data until it's read; its items wait in a global inventory.</summary>
        private sealed class Parcel
        {
            public string From { get; set; } = "";
            public string Text { get; set; } = "";
            public int Money { get; set; }
            public uint Day { get; set; }
            public string? Paper { get; set; }
        }

        private static string InventoryId(string id) => LetterPrefix + id;

        /// <summary>
        /// Send a parcel to the local player: a letter from someone, with items and/or money, arriving on the given
        /// day (today means it's in the mailbox right away).
        /// </summary>
        internal static void Post(string from, string text, IEnumerable<Item>? items = null, int money = 0, int inDays = 1, string? paper = null)
        {
            var p = Game1.player;
            int n = p.modData.TryGetValue(CounterKey, out string? raw) && int.TryParse(raw, out int c) ? c + 1 : 1;
            p.modData[CounterKey] = n.ToString();
            string id = $"{p.UniqueMultiplayerID}.{n}";
            var parcel = new Parcel { From = from, Text = text, Money = money, Day = Game1.stats.DaysPlayed + (uint)Math.Max(0, inDays), Paper = paper ?? MailModule.Paper.Post };
            p.modData[DataPrefix + id] = System.Text.Json.JsonSerializer.Serialize(parcel);
            if (items != null)
            {
                var box = p.team.GetOrCreateGlobalInventory(InventoryId(id));
                foreach (var item in items)
                    if (item != null && item.Stack > 0)
                        box.Add(item);
            }
            if (inDays <= 0)
                Deliver(id);
        }

        private static void Deliver(string id)
        {
            if (!Game1.mailbox.Contains(LetterPrefix + id))
                Game1.mailbox.Add(LetterPrefix + id);
        }

        /// <summary>Parcels that are due go into the mailbox.</summary>
        private static int DeliverDue(bool all = false)
        {
            int n = 0;
            foreach (var (key, json) in Game1.player.modData.Pairs.ToList())
            {
                if (!key.StartsWith(DataPrefix) || key == CounterKey)
                    continue;
                var parcel = Read(json);
                string id = key.Substring(DataPrefix.Length);
                if (parcel != null && (all || parcel.Day <= Game1.stats.DaysPlayed) && !Game1.mailbox.Contains(LetterPrefix + id))
                {
                    if (all)
                    {
                        parcel.Day = Game1.stats.DaysPlayed;
                        Game1.player.modData[key] = System.Text.Json.JsonSerializer.Serialize(parcel);
                    }
                    Deliver(id);
                    n++;
                }
            }
            return n;
        }

        private static Parcel? Read(string json)
        {
            try
            {
                return System.Text.Json.JsonSerializer.Deserialize<Parcel>(json);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Parcels still on the way (not in the mailbox yet).</summary>
        private static int OnTheWay()
            => Game1.player.modData.Pairs.Count(pair => pair.Key.StartsWith(DataPrefix) && pair.Key != CounterKey && !Game1.mailbox.Contains(LetterPrefix + pair.Key.Substring(DataPrefix.Length)));

        /// <summary>Opening one of our letters: the letter with its parcel's items to take (and its money paid in).</summary>
        private static bool Mailbox_Prefix()
        {
            if (Game1.mailbox.Count == 0 || !Game1.mailbox[0].StartsWith(LetterPrefix))
                return true;
            var items = new List<Item>();
            bool handedOver = false;
            int money = 0;
            try
            {
                string id = Game1.mailbox[0].Substring(LetterPrefix.Length);
                Game1.mailbox.RemoveAt(0);
                var p = Game1.player;
                var parcel = p.modData.TryGetValue(DataPrefix + id, out string? json) ? Read(json) : null;
                p.modData.Remove(DataPrefix + id);
                if (p.team.globalInventories.TryGetValue(InventoryId(id), out Inventory? box) && box != null)
                {
                    items.AddRange(box.Where(i => i != null));
                    box.Clear();
                    p.team.globalInventories.Remove(InventoryId(id));
                }
                if (parcel == null)
                {
                    handedOver = true;
                    if (items.Count > 0)
                        p.addItemsByMenuIfNecessary(items);
                    return false;
                }

                string text = OnPaper(parcel.Text.Replace("%", "").Replace("[", "(").Replace("]", ")") + "^^   -" + parcel.From, parcel.Paper);
                var menu = new LetterViewerMenu(text, LetterPrefix + "letter");
                foreach (var item in items)
                    menu.itemsToGrab.Add(new ClickableComponent(new Rectangle(menu.xPositionOnScreen + menu.width / 2 - 48, menu.yPositionOnScreen + menu.height - 32 - 96, 96, 96), item) { myID = 104, leftNeighborID = 101, rightNeighborID = 102 });
                money = Math.Max(0, parcel.Money);
                if (money > 0)
                    menu.moneyIncluded = money;
                Game1.activeClickableMenu = menu;
                handedOver = true;
                if (money > 0)
                    p.Money += money;
            }
            catch (Exception ex)
            {
                Monitor.Log($"Mail: couldn't open a parcel.\n{ex}", LogLevel.Error);
                if (!handedOver)
                {
                    // the letter couldn't be shown: hand its contents over directly so nothing is lost
                    try
                    {
                        if (money > 0)
                            Game1.player.Money += money;
                        if (items.Count > 0)
                            Game1.player.addItemsByMenuIfNecessary(items);
                    }
                    catch (Exception inner)
                    {
                        Monitor.Log($"Mail: couldn't hand over the parcel's items either.\n{inner}", LogLevel.Error);
                    }
                }
            }
            return false;
        }

        /************ deliveries ************/

        public override void DayStarted()
        {
            if (Context.IsWorldReady)
            {
                try
                {
                    this.MorningDeliveries();
                }
                catch (Exception ex)
                {
                    Monitor.Log($"Mail: morning deliveries failed.\n{ex}", LogLevel.Warn);
                }
            }
            this.RegisterCartStops();
        }

        private void MorningDeliveries()
        {
            var p = Game1.player;

            // Clint's finished tool comes by mail
            if (Val(KeyTools, 1) != 0 && p.toolBeingUpgraded.Value is Tool tool && p.daysLeftForToolUpgrade.Value <= 0 && tool is not GenericTool)
            {
                p.toolBeingUpgraded.Value = null;
                Post(NpcName("Clint"), Tr.T("Your") + " " + tool.DisplayName + " " + Tr.T("is done! I mailed it so you don't have to walk all the way here. Hope it serves you well."), new[] { tool }, inDays: 0, paper: Paper.Clint);
            }

            // the lost and found box (host: it's the farm's, shared)
            if (Val(KeyLostFound, 1) != 0 && Context.IsMainPlayer && p.team.returnedDonations.Count > 0)
            {
                var items = p.team.returnedDonations.Where(i => i != null).ToList();
                p.team.returnedDonations.Clear();
                p.team.newLostAndFoundItems.Value = false;
                if (items.Count > 0)
                    Post(NpcName("Lewis"), Tr.T("These turned up in the lost and found box with your name on them, so I've sent them over."), items, inDays: 0, paper: Paper.LostFound);
            }

            // quest money waiting in the journal
            if (Val(KeyQuests, 1) != 0)
            {
                int money = 0;
                var names = new List<string>();
                foreach (var quest in p.questLog.ToList())
                {
                    if (quest == null || !quest.HasMoneyReward())
                        continue;
                    money += quest.GetMoneyReward();
                    names.Add(quest.GetName());
                    quest.OnMoneyRewardClaimed();
                    p.questLog.Remove(quest);
                }
                if (money > 0)
                    Post(NpcName("Lewis"), Tr.T("Thank you for your help around town! Here is your reward for:") + "^" + string.Join("^", names.Select(n => "- " + n)), money: money, inDays: 0, paper: Paper.Town);
            }

            DeliverDue();
        }

        /// <summary>A toggle that starts on.</summary>
        private static ToggleOption Yes(string key, string label, string description, string keywords = "", bool hostOnly = false, string? icon = null, Func<bool>? available = null)
            => new(key, label, () => Val(key, 1) != 0, v => Set(key, v ? 1 : 0))
            {
                Description = description,
                Keywords = keywords,
                HostOnly = hostOnly,
                Icon = icon,
                Available = available,
            };

        private static string NpcName(string name) => Game1.getCharacterFromName(name)?.displayName ?? name;

        /************ hooks ************/

        public override void Patch(Harmony harmony)
        {
            self = this;
            this.TryPatch("mail.post", () =>
            {
                harmony.Patch(AccessTools.Method(typeof(GameLocation), nameof(GameLocation.mailbox)),
                    prefix: new HarmonyMethod(typeof(MailModule), nameof(Mailbox_Prefix)));
            });
            this.PatchPhone(harmony);
            this.PatchCarts(harmony);
            this.PatchPaper();
            this.PatchTravel(harmony);
        }

        public override IEnumerable<MenuOption> Build()
        {
            int waiting = Context.IsWorldReady ? OnTheWay() : 0;
            yield return new HeaderOption("Post");
            yield return new NoteOption("mail.note", waiting == 0
                ? "Parcels come with a letter: take the items from it (or close it, and they go to your backpack)."
                : Tr.F($"{waiting} {(waiting == 1 ? Tr.T("parcel is") : Tr.T("parcels are"))} on the way."));
            if (waiting > 0)
                yield return new ActionsOption("mail.now", "Parcels on the way", Do("Deliver now", () => { int n = DeliverDue(all: true); Game1.addHUDMessage(new HUDMessage(Tr.F($"{n} {(n == 1 ? "letter" : "letters")} in your mailbox.")) { noIcon = true }); Mod.RebuildMenu(); }, "Ship"))
                {
                    Description = "Puts every parcel that's on the way into your mailbox right now.",
                    Keywords = "mail parcel deliver now post",
                    Icon = "mailnow",
                };

            foreach (var row in this.PaperRows())
                yield return row;

            yield return new HeaderOption("Delivered by mail");
            yield return Yes(KeyTools, "Tool upgrades by mail", "The morning Clint finishes upgrading a tool, it arrives in your mailbox instead of waiting at his shop.", "clint tool upgrade mail deliver blacksmith", icon: "mailtool");
            yield return Yes(KeyLostFound, "Lost and found by mail", "Items that land in the lost and found box (at the mayor's house) are mailed to you the next morning.", "lost found box lewis mail returned", hostOnly: true, icon: "maillost");
            yield return Yes(KeyQuests, "Quest rewards by mail", "Gold from finished quests comes in a letter from Lewis the next morning, instead of claiming it in the journal.", "quest reward money gold journal mail claim", icon: "mailquest");

            foreach (var row in this.SendRows())
                yield return row;
            foreach (var row in this.PhoneRows())
                yield return row;
            foreach (var row in this.CartRows())
                yield return row;
        }
    }
}
