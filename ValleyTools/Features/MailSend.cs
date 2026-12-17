using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.Shops;
using StardewValley.Menus;
using StardewValley.Objects;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Sending by mail: a gift to a villager, things to sell to a shop, geodes for Clint to crack.</summary>
    internal sealed partial class MailModule
    {
        private const string GeodePrice = "mail.geodeprice";
        private static int giftTo, sellTo;

        /// <summary>Villagers you know who take gifts, by display name.</summary>
        private static List<NPC> GiftVillagers()
        {
            var list = new List<NPC>();
            foreach (string name in Game1.player.friendshipData.Keys)
            {
                var npc = Game1.getCharacterFromName(name);
                if (npc != null && npc.CanReceiveGifts() && npc.CanSocialize)
                    list.Add(npc);
            }
            return list.OrderBy(n => n.displayName, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>Shops that buy things (their data says what they take), with who runs them.</summary>
        private static List<(string Id, string Name, ShopData Data, NPC? Owner)> BuyingShops()
        {
            var list = new List<(string, string, ShopData, NPC?)>();
            foreach (var (id, data) in DataLoader.Shops(Game1.content))
            {
                if (data?.SalableItemTags == null || data.SalableItemTags.Count == 0 || ShopsCatalog.IsFestival(id) || data.Currency != 0)
                    continue;
                ShopsModule.PickOwner(id, data, out NPC? npc);
                string? owner = data.Owners?.FirstOrDefault(o => o?.Type == ShopOwnerType.NamedNpc && !string.IsNullOrWhiteSpace(o.Name))?.Name;
                npc ??= owner != null ? Game1.getCharacterFromName(owner) : null;
                list.Add((id, ShopsCatalog.Describe(id, owner).Name, data, npc));
            }
            return list.OrderBy(s => s.Item2, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static bool ShopBuys(ShopData data, Item item)
        {
            if (item is not SObject o || o.bigCraftable.Value || o.sellToStorePrice() <= 0 || (item.QualifiedItemId == "(O)93"))
                return false;
            var tags = item.GetContextTags();
            return data.SalableItemTags.Any(query => ItemContextTagManager.DoAllTagsMatch(query.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), tags));
        }

        /// <summary>The box parcels are packed in. The game rebuilds a chest's menu every time an item moves, so the setup runs on each one.</summary>
        private sealed class ParcelBox : Chest
        {
            private readonly Action<ItemGrabMenu> setup;

            public ParcelBox(Action<ItemGrabMenu> setup)
                : base(playerChest: true)
            {
                this.setup = setup;
            }

            public override void ShowMenu()
            {
                base.ShowMenu();
                if (Game1.activeClickableMenu is ItemGrabMenu menu)
                    this.setup(menu);
            }
        }

        /// <summary>
        /// An open parcel box (a chest that lives nowhere): put things in, close it, and they're sent. Only what
        /// <paramref name="allowed"/> accepts can go in; anything left over comes back to the backpack.
        /// </summary>
        private static void OpenParcelBox(string hint, InventoryMenu.highlightThisItem allowed, Action<List<Item>> send)
        {
            if (!Context.IsPlayerFree && Game1.activeClickableMenu == null)
                return;
            Game1.activeClickableMenu?.exitThisMenu(false);
            ParcelBox? box = null;
            box = new ParcelBox(menu =>
            {
                menu.inventory.highlightMethod = allowed;
                // a parcel, not a chest: no colours, sorting or stack-filling
                menu.chestColorPicker = null;
                menu.colorPickerToggleButton = null;
                menu.organizeButton = null;
                menu.fillStacksButton = null;
                menu.exitFunction = () =>
                {
                    var items = box!.Items.Where(i => i != null).ToList();
                    box.Items.Clear();
                    if (items.Count == 0)
                        return;
                    try
                    {
                        send(items);
                    }
                    catch (Exception ex)
                    {
                        Monitor.Log($"Mail: couldn't send the parcel, it came back.\n{ex}", LogLevel.Error);
                        GiveBack(items);
                    }
                };
            });
            box.ShowMenu();
            Game1.addHUDMessage(new HUDMessage(Tr.T(hint)) { noIcon = true });
        }

        private static void GiveBack(IEnumerable<Item> items)
        {
            var list = items.Where(i => i != null && i.Stack > 0).ToList();
            if (list.Count > 0)
                Game1.player.addItemsByMenuIfNecessary(list);
        }

        /************ a gift by mail ************/

        private static void SendGift(NPC npc, List<Item> items)
        {
            var p = Game1.player;
            var gift = items.FirstOrDefault(i => i is SObject);
            if (gift is not SObject giftObject)
            {
                GiveBack(items);
                return;
            }
            // one gift goes; the rest of the stack and anything else comes back
            var back = items.Where(i => i != gift).ToList();
            if (gift.Stack > 1)
            {
                var rest = gift.getOne();
                rest.Stack = gift.Stack - 1;
                gift.Stack = 1;
                back.Add(rest);
            }
            GiveBack(back);

            if (!p.friendshipData.TryGetValue(npc.Name, out var friendship))
            {
                Game1.showRedMessage($"{npc.displayName} {Tr.T("doesn't know you yet. The parcel came back.")}");
                GiveBack(new List<Item> { gift });
                return;
            }
            bool birthday = npc.isBirthday();
            if (friendship != null && (friendship.GiftsToday > 0 || (friendship.GiftsThisWeek >= 2 && !birthday && p.spouse != npc.Name)))
            {
                Game1.showRedMessage($"{npc.displayName} {Tr.T("has had enough gifts this week. The parcel came back.")}");
                GiveBack(new[] { gift });
                return;
            }

            int taste = npc.getGiftTasteForThisItem(gift);
            npc.receiveGift(giftObject, p, updateGiftLimitInfo: true, friendshipChangeMultiplier: 1f, showResponse: false);
            Game1.playSound("Ship");
            Game1.addHUDMessage(new HUDMessage($"{Tr.T("Mailed")} {gift.DisplayName} {Tr.T("to")} {npc.displayName}.") { noIcon = true });

            string reply = taste switch
            {
                NPC.gift_taste_love => Tr.T("A parcel from you! The") + " " + gift.DisplayName + " " + Tr.T("is wonderful, I love it! You really know me. Thank you so much!"),
                NPC.gift_taste_like => Tr.T("Thanks for the") + " " + gift.DisplayName + Tr.T("! That was a nice surprise in the mail."),
                NPC.gift_taste_dislike => Tr.T("I got your parcel with the") + " " + gift.DisplayName + Tr.T(". Thanks... I guess."),
                NPC.gift_taste_hate => Tr.T("A") + " " + gift.DisplayName + Tr.T("? In the mail? Please don't send me that again."),
                _ => Tr.T("Thank you for the") + " " + gift.DisplayName + Tr.T(", that was kind of you."),
            };
            if (birthday && taste is NPC.gift_taste_love or NPC.gift_taste_like)
                reply += "^" + Tr.T("And on my birthday, too!");
            Post(npc.displayName, Tr.T("Dear @,") + "^^" + reply, paper: PaperOf(npc));
        }

        /************ selling by mail ************/

        private static void SendToSell(string shopId, string shopName, NPC? owner, ShopData data, List<Item> items)
        {
            var sold = items.Where(i => ShopBuys(data, i)).ToList();
            GiveBack(items.Except(sold));
            if (sold.Count == 0)
                return;
            int money = 0;
            foreach (var item in sold)
                money += ((SObject)item).sellToStorePrice() * item.Stack;
            Game1.playSound("Ship");
            Game1.addHUDMessage(new HUDMessage($"{Tr.T("Sent to")} {shopName}: {money:N0}g {Tr.T("comes by mail tomorrow.")}") { noIcon = true });
            string list = string.Join("^", sold.Select(i => $"- {i.DisplayName} x{i.Stack}"));
            Post(owner?.displayName ?? shopName, Tr.T("Dear @,") + "^^" + Tr.T("Your parcel arrived. I bought:") + "^" + list + "^^" + Tr.T("Here's your payment. Pleasure doing business!"), money: money, paper: PaperOfShop(shopId));
        }

        /************ geodes by mail ************/

        private static void SendGeodes(List<Item> items)
        {
            var geodes = items.Where(i => Utility.IsGeode(i)).ToList();
            GiveBack(items.Except(geodes));
            int count = geodes.Sum(g => g.Stack);
            if (count == 0)
                return;
            int fee = Math.Max(0, Val(GeodePrice, 25)) * count;
            if (Game1.player.Money < fee)
            {
                Game1.showRedMessage($"{Tr.T("Clint charges")} {fee:N0}g {Tr.T("for")} {count} {Tr.T(count == 1 ? "geode" : "geodes")}.");
                GiveBack(geodes);
                return;
            }
            Game1.player.Money -= fee;

            // cracked now (the same rolls as at the counter), the contents come tomorrow
            var found = new List<Item>();
            foreach (var geode in geodes)
            {
                for (int i = 0; i < geode.Stack; i++)
                {
                    var single = geode.getOne();
                    var treasure = Utility.getTreasureFromGeode(single);
                    Game1.stats.GeodesCracked++;
                    if (treasure == null)
                        continue;
                    var same = found.FirstOrDefault(f => f.canStackWith(treasure) && f.Stack + treasure.Stack <= f.maximumStackSize());
                    if (same != null)
                        same.Stack += treasure.Stack;
                    else
                        found.Add(treasure);
                }
            }
            Game1.playSound("Ship");
            Game1.addHUDMessage(new HUDMessage($"{Tr.T("Sent")} {count} {Tr.T(count == 1 ? "geode" : "geodes")} {Tr.T("to Clint")} ({fee:N0}g).") { noIcon = true });
            Post(NpcName("Clint"), Tr.T("Cracked open the geodes you sent. Here's what was inside. Not bad!"), found, paper: Paper.Clint);
        }

        /************ rows ************/

        private IEnumerable<MenuOption> SendRows()
        {
            yield return new HeaderOption("Send by mail");
            if (!Context.IsWorldReady)
            {
                yield return new NoteOption("mail.send.load", "Load a save to send mail.");
                yield break;
            }

            var villagers = GiftVillagers();
            if (villagers.Count > 0)
            {
                giftTo = Math.Clamp(giftTo, 0, villagers.Count - 1);
                var to = villagers[giftTo];
                yield return new ChoiceOption("mail.giftto", "Gift to", villagers.Select(v => v.displayName).ToArray(), () => giftTo, v => { giftTo = v; Mod.RebuildMenu(); })
                {
                    Description = "Who gets the gift you mail.",
                    Keywords = "gift mail villager send friend",
                    Icon = "portrait:" + to.Name,
                };
                yield return new ActionsOption("mail.gift", "Mail a gift", Do("Pack it", () => OpenParcelBox("Put the gift in the parcel and close it to send.", i => i is SObject o && !o.bigCraftable.Value && o.canBeGivenAsGift(), items => SendGift(to, items)), "openBox"))
                {
                    DynamicLabel = () => $"{Tr.T("Mail a gift to")} {to.displayName}",
                    Description = "Put one gift in the parcel and close it: it counts just like handing it over (hearts, gift limits, loved and liked), and they write back the next morning.",
                    Keywords = "gift mail villager send friend parcel",
                    Icon = "mailgift",
                };
            }

            var shops = BuyingShops();
            if (shops.Count > 0)
            {
                sellTo = Math.Clamp(sellTo, 0, shops.Count - 1);
                var shop = shops[sellTo];
                yield return new ChoiceOption("mail.sellto", "Sell to", shops.Select(s => s.Name).ToArray(), () => sellTo, v => { sellTo = v; Mod.RebuildMenu(); })
                {
                    Description = "Which shop buys what you mail. Each shop only takes what it buys at its counter.",
                    Keywords = "sell mail shop money",
                    Icon = shop.Owner != null ? "portrait:" + shop.Owner.Name : "shops",
                };
                yield return new ActionsOption("mail.sell", "Mail things to sell", Do("Pack it", () => OpenParcelBox("Put what you want to sell in the parcel and close it.", i => ShopBuys(shop.Data, i), items => SendToSell(shop.Id, shop.Name, shop.Owner, shop.Data, items)), "openBox"))
                {
                    DynamicLabel = () => $"{Tr.T("Mail things to sell to")} {shop.Name}",
                    Description = "Only things this shop buys can go in. They pay the same as at the counter, by mail the next morning.",
                    Keywords = "sell mail shop money parcel",
                    Icon = "mailsell",
                };
            }

            yield return new ActionsOption("mail.geodes", "Mail geodes to Clint", Do("Pack them", () => OpenParcelBox("Put geodes in the parcel and close it to send.", i => Utility.IsGeode(i), SendGeodes), "openBox"))
            {
                Description = "Clint cracks every geode you send (his usual fee each) and mails back what was inside the next morning.",
                Keywords = "geode crack clint mail mystery box",
                Icon = "mailgeode",
            };
        }
    }
}
