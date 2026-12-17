using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.Shops;
using StardewValley.Menus;
using StardewValley.Objects;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>
    /// The phone: every shop (modded ones too) can be called. The shopkeeper answers with a greeting, the shop opens,
    /// and what you buy comes by mail the next morning (or straight away, a setting). A pocket phone key calls from anywhere.
    /// </summary>
    internal sealed partial class MailModule
    {
        private const string KeyPhone = "mail.phone";
        private const string KeyPhoneMail = "mail.phonemail";
        private const string KeyPocket = "mail.pocket";
        private const string ShopsNumber = "K4rthus.StardewGCore.Shops";
        private const string PostNumber = "K4rthus.StardewGCore.PostOffice";

        private static readonly string[] DeliveryChoices = { "Next morning", "Right away" };

        private static bool PhoneOn => Val(KeyPhone, 1) != 0;

        private sealed class GCorePhone : IPhoneHandler
        {
            public string? CheckForIncomingCall(Random random) => null;

            public bool TryHandleIncomingCall(string callId, out Action? showDialogue)
            {
                showDialogue = null;
                return false;
            }

            public IEnumerable<KeyValuePair<string, string>> GetOutgoingNumbers()
            {
                if (!PhoneOn)
                    yield break;
                yield return new(ShopsNumber, Tr.T("Order from a shop"));
                yield return new(PostNumber, Tr.T("Post office"));
            }

            public bool TryHandleOutgoingCall(string callId)
            {
                switch (callId)
                {
                    case ShopsNumber:
                        DelayedAction.functionAfterDelay(ShowShopDirectory, 100);
                        return true;
                    case PostNumber:
                        Game1.currentLocation.playShopPhoneNumberSounds("GCorePost");
                        Game1.player.freezePause = 2500;
                        DelayedAction.functionAfterDelay(() =>
                        {
                            Game1.playSound("bigSelect");
                            Game1.drawObjectDialogue(Tr.T("Pelican Town post office! Gifts, parcels to sell and geodes for Clint all go out today. What can I do for you?"));
                            Game1.afterDialogues = () => Mod.OpenMenuAt("mail");
                        }, 2500);
                        return true;
                    default:
                        return false;
                }
            }
        }

        private void PatchPhone(Harmony harmony)
        {
            if (!Phone.PhoneHandlers.Any(h => h is GCorePhone))
                Phone.PhoneHandlers.Add(new GCorePhone());

            // the pocket phone key works wherever you're free to move (also inside, without the phone)
            Mod.Helper.Events.Input.ButtonsChanged += (_, _) =>
            {
                if (!Context.IsPlayerFree || !PhoneOn || Val(KeyPocket, 1) == 0 || !Mod.Config.PhoneKey.JustPressed())
                    return;
                PocketPhone();
            };
        }

        private static void PocketPhone()
        {
            if (Game1.activeClickableMenu != null)
                Game1.activeClickableMenu.exitThisMenu(false);
            Game1.game1.ShowTelephoneMenu();
        }

        /// <summary>Every shop you can call: (shop id, label, section), sorted by name.</summary>
        private static List<(string Id, string Label, string Section)> ShopNumbers()
        {
            var list = new List<(string Id, string Label, string Section)>();
            foreach (var (id, data) in DataLoader.Shops(Game1.content))
            {
                if (string.IsNullOrWhiteSpace(id) || data == null || ShopsCatalog.IsFestival(id) || id == "ClintUpgrade" && Game1.player.daysLeftForToolUpgrade.Value > 0)
                    continue;
                string? owner = data.Owners?.FirstOrDefault(o => o != null && o.Type == ShopOwnerType.NamedNpc && !string.IsNullOrWhiteSpace(o.Name))?.Name;
                var info = ShopsCatalog.Describe(id, owner);
                ShopsModule.PickOwner(id, data, out NPC? npc);
                string who = npc?.displayName ?? (owner != null ? Game1.getCharacterFromName(owner)?.displayName : null) ?? "";
                list.Add((id, who.Length > 0 && !info.Name.Contains(who) ? $"{info.Name} ({who})" : info.Name, info.Section));
            }
            return list.OrderBy(s => s.Label, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static void ShowShopDirectory()
        {
            var numbers = ShopNumbers();
            if (numbers.Count == 0)
            {
                Phone.HangUp();
                return;
            }
            // first the kind of shop, then the shop: one long list would be pages and pages
            var sections = ShopsCatalog.Sections
                .Select(section => (section, count: numbers.Count(n => n.Section == section)))
                .Where(s => s.count > 0)
                .Select(s => new KeyValuePair<string, string>(s.section, $"{Tr.T(s.section)} ({s.count})"))
                .ToList();
            Game1.currentLocation.ShowPagedResponses(Tr.T("Which kind of shop?"), sections, section =>
            {
                var inSection = numbers.Where(n => n.Section == section).Select(n => new KeyValuePair<string, string>(n.Id, n.Label)).ToList();
                DelayedAction.functionAfterDelay(() => Game1.currentLocation.ShowPagedResponses(Tr.T("Which shop?"), inSection, CallShop, auto_select_single_choice: false, addCancel: true, itemsPerPage: 6), 50);
            }, auto_select_single_choice: false, addCancel: true, itemsPerPage: 7);
        }

        private static void CallShop(string shopId)
        {
            if (!DataLoader.Shops(Game1.content).TryGetValue(shopId, out var data))
                return;
            var ownerData = ShopsModule.PickOwner(shopId, data, out NPC? npc);
            string? ownerName = data.Owners?.FirstOrDefault(o => o != null && o.Type == ShopOwnerType.NamedNpc && !string.IsNullOrWhiteSpace(o.Name))?.Name;
            npc ??= ownerName != null ? Game1.getCharacterFromName(ownerName) : null;
            string shopName = ShopsCatalog.Describe(shopId, ownerName).Name;
            bool byMail = Val(KeyPhoneMail, 0) == 0;

            var location = Game1.currentLocation;
            location.playShopPhoneNumberSounds(shopId);
            Game1.player.freezePause = 4950;
            DelayedAction.functionAfterDelay(() =>
            {
                Game1.playSound("bigSelect");
                string hello = npc != null
                    ? $"{Tr.T("Hi, this is")} {npc.displayName} {Tr.T("at")} {shopName}! {Tr.T("What would you like to order?")}"
                    : $"{Tr.T("Thanks for calling")} {shopName}! {Tr.T("What would you like to order?")}";
                if (byMail)
                    hello += " " + Tr.T("It'll come by mail tomorrow morning.");
                if (npc != null)
                    Game1.DrawDialogue(new Dialogue(npc, null, hello));
                else
                    Game1.drawObjectDialogue(hello);
                Game1.afterDialogues = () => OpenPhoneShop(shopId, data, ownerData, npc, shopName, byMail);
            }, 4950);
        }

        private static void OpenPhoneShop(string shopId, ShopData data, ShopOwnerData? ownerData, NPC? npc, string shopName, bool byMail)
        {
            try
            {
                if (ownerData != null)
                    Game1.activeClickableMenu = new ShopMenu(shopId, data, ownerData, npc);
                else if (!Utility.TryOpenShopMenu(shopId, Game1.currentLocation, null, null, forceOpen: true, playOpenSound: true, showClosedMessage: _ => { }))
                {
                    Game1.showRedMessage($"{shopName} {Tr.T("didn't pick up.")}");
                    return;
                }
                if (!byMail || Game1.activeClickableMenu is not ShopMenu shop)
                    return;

                // everything bought goes into the order instead of your hands
                var order = new List<Item>();
                var before = shop.onPurchase;
                shop.onPurchase = (salable, who, count, stock) =>
                {
                    bool close = before?.Invoke(salable, who, count, stock) ?? false;
                    if (shop.heldItem is Item held)
                    {
                        var same = order.FirstOrDefault(o => o.canStackWith(held) && o.Stack + held.Stack <= o.maximumStackSize());
                        if (same != null)
                            same.Stack += held.Stack;
                        else
                            order.Add(held);
                        shop.heldItem = null;
                    }
                    return close;
                };
                shop.exitFunction += () =>
                {
                    if (order.Count == 0)
                        return;
                    string list = string.Join("^", order.Select(i => $"- {i.DisplayName} x{i.Stack}"));
                    Post(npc?.displayName ?? shopName, Tr.T("Dear @,") + "^^" + Tr.T("Here's your phone order:") + "^" + list + "^^" + Tr.T("Thanks for shopping with us!"), order, paper: PaperOfShop(shopId));
                    Game1.addHUDMessage(new HUDMessage($"{Tr.T("Your order from")} {shopName} {Tr.T("comes by mail tomorrow.")}") { noIcon = true });
                };
            }
            catch (Exception ex)
            {
                Monitor.Log($"Phone: couldn't open {shopId}.\n{ex}", LogLevel.Warn);
            }
        }

        private IEnumerable<MenuOption> PhoneRows()
        {
            yield return new HeaderOption("Phone");
            yield return Yes(KeyPhone, "Call any shop", "The phone gets two new numbers: \"Order from a shop\" lists every shop (modded ones too). The shopkeeper answers and the shop opens. \"Post office\" opens this page.", "phone call shop order telephone", icon: "phoneshop");
            yield return new ChoiceOption(KeyPhoneMail, "Phone orders arrive", DeliveryChoices, () => Math.Clamp(Val(KeyPhoneMail, 0), 0, 1), v => Set(KeyPhoneMail, v))
            {
                Description = "Next morning: what you buy by phone comes in a parcel. Right away: it goes straight to your backpack, like at the counter.",
                Keywords = "phone order mail deliver",
                Icon = "mailorder",
                Available = () => PhoneOn,
            };
            yield return new ToggleOption(KeyPocket, "Pocket phone", () => Val(KeyPocket, 1) != 0, v => Set(KeyPocket, v ? 1 : 0))
            {
                DynamicLabel = () => Mod.Config.PhoneKey.IsBound ? $"{Tr.T("Pocket phone")} ({Mod.Config.PhoneKey})" : "Pocket phone",
                Description = "The key opens the phone anywhere, no phone in the house needed. Change the key in Settings > Power keys.",
                Keywords = "phone pocket key call anywhere",
                Icon = "phonepocket",
                Available = () => PhoneOn,
            };
            yield return new ActionsOption("mail.callnow", "Phone", Do("Call", () => DelayedAction.functionAfterDelay(PocketPhone, 50), "openBox"))
            {
                Description = "Pick up the phone now.",
                Keywords = "phone call now telephone",
                Icon = "phonecall",
                Available = () => Context.IsWorldReady,
            };
        }
    }
}
