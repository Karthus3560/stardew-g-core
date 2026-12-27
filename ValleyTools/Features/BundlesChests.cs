using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Hand in bundle items straight from your chests: a button on the bundle's page, or click one item.</summary>
    internal sealed partial class BundlesModule
    {
        private const string FromChestsKey = "bundles.fromchests";

        /// <summary>What one slot of the bundle would take, and from where.</summary>
        private sealed record Supply(int Ingredient, List<(Chest Chest, Item Item, int Count)> Parts, long Value);

        private static readonly System.Reflection.MethodInfo? checkComplete = AccessTools.Method(typeof(JunimoNoteMenu), "checkIfBundleIsComplete");

        private static List<Supply> supplies = new();
        private static Bundle? suppliesFor;
        private static int suppliesAge;
        private static Rectangle giveButton;


        public override void Patch(Harmony harmony)
        {
            this.TryPatch(FromChestsKey, () =>
            {
                Mod.Helper.Events.Display.RenderedActiveMenu += (_, e) => Guard(this, FromChestsKey, () => DrawGive(e.SpriteBatch));
                Mod.Helper.Events.Input.ButtonPressed += (_, e) => Guard(this, FromChestsKey, () => GiveClicked(e));
            });
        }

        /// <summary>The bundle page is open and waiting for you: nothing held, half handed in or being animated.</summary>
        private static Bundle? ReadyBundle(JunimoNoteMenu menu)
            => menu.specificBundlePage && menu.currentPageBundle is { depositsAllowed: true, complete: false } bundle
                && JunimoNoteMenu.canClick && JunimoNoteMenu.screenSwipe == null && !menu.scrambledText
                && menu.heldItem == null && menu.partialDonationItem == null
                && menu.ingredientSlots.Count > 0 && bundle.completionTimer <= 0 && checkComplete != null
                ? bundle : null;

        /************ finding ************/

        private static List<Supply> FindSupplies(Bundle bundle)
        {
            var found = new List<Supply>();
            var stock = new List<(Chest Chest, Item Item)>();
            foreach (var place in PlayerExtrasModule.AllChests())
            {
                if (!PlayerExtrasModule.IsFree(place.Chest))
                    continue;
                foreach (var item in place.Chest.GetItemsForPlayer())
                    if (item is SObject)
                        stock.Add((place.Chest, item));
            }
            // two slots can ask for the same item: don't promise a stack twice
            var spoken = new Dictionary<Item, int>(ReferenceEqualityComparer.Instance);
            for (int i = 0; i < bundle.ingredients.Count; i++)
            {
                var need = bundle.ingredients[i];
                if (need.completed || need.stack <= 0)
                    continue;
                var parts = new List<(Chest, Item, int)>();
                int left = need.stack;
                long value = 0;
                foreach (var (chest, item) in stock.Where(s => Fits(bundle, need, s.Item)).OrderBy(s => s.Item.Quality).ThenBy(s => s.Item.sellToStorePrice()).ThenBy(s => s.Item.Stack))
                {
                    int free = item.Stack - spoken.GetValueOrDefault(item);
                    if (free <= 0)
                        continue;
                    int take = Math.Min(free, left);
                    parts.Add((chest, item, take));
                    value += (long)item.sellToStorePrice() * take;
                    left -= take;
                    if (left == 0)
                        break;
                }
                if (left > 0)
                    continue;
                foreach (var (_, item, take) in parts)
                    spoken[item] = spoken.GetValueOrDefault(item) + take;
                found.Add(new Supply(i, parts, value));
            }
            return found;
        }

        /// <summary>The game's own check, after the quick ones: it builds a new item each time for jelly, smoked fish and the like.</summary>
        private static bool Fits(Bundle bundle, BundleIngredientDescription need, Item item)
        {
            if (need.quality > item.Quality)
                return false;
            if (need.preservesId != null && (item as SObject)?.preservedParentSheetIndex.Value?.Contains(need.preservesId) != true)
                return false;
            return bundle.IsValidItemForThisIngredientDescription(item, need);
        }

        /************ handing in ************/

        private static int FreeSlots(JunimoNoteMenu menu) => menu.ingredientSlots.Count(s => s.item == null);

        /// <summary>Hand in one slot's items. The game does the deposit; the chests are only touched once it has gone through.</summary>
        private static bool Give(JunimoNoteMenu menu, Bundle bundle, Supply supply)
        {
            var slot = menu.ingredientSlots.FirstOrDefault(s => s.item == null);
            var need = bundle.ingredients[supply.Ingredient];
            if (slot == null || need.completed)
                return false;
            // still there, and nobody opened the chest meanwhile
            foreach (var (chest, item, count) in supply.Parts)
                if (!PlayerExtrasModule.IsFree(chest) || item.Stack < count || !chest.GetItemsForPlayer().Contains(item))
                    return false;

            var offer = supply.Parts[0].Item.getOne();
            offer.Stack = need.stack;
            // the game fills the first slot the item fits
            if (bundle.GetBundleIngredientDescriptionIndexForItem(offer) != supply.Ingredient)
                return false;
            bundle.tryToDepositThisItem(offer, slot, "LooseSprites\\JunimoNote", menu);
            if (!bundle.ingredients[supply.Ingredient].completed)
                return false;

            foreach (var (chest, item, count) in supply.Parts)
            {
                if (item.Stack > count)
                    item.Stack -= count;
                else
                {
                    var items = chest.GetItemsForPlayer();
                    items.Remove(item);
                    chest.clearNulls();
                }
            }
            checkComplete!.Invoke(menu, null);
            return true;
        }

        private static void GiveAll(JunimoNoteMenu menu)
        {
            int given = 0;
            // each slot can be filled once, so this always ends
            for (int round = 0; round < 40; round++)
            {
                if (ReadyBundle(menu) is not { } bundle || FreeSlots(menu) == 0)
                    break;
                var next = FindSupplies(bundle).OrderBy(s => s.Value).FirstOrDefault();
                if (next == null || !Give(menu, bundle, next))
                    break;
                given++;
            }
            suppliesFor = null;
            if (given == 0)
                Game1.playSound("cancel");
        }

        /************ page ************/

        private static void GiveClicked(ButtonPressedEventArgs e)
        {
            if (e.Button is not (SButton.MouseLeft or SButton.ControllerA) || !On(FromChestsKey) || Mod.Helper.Input.IsSuppressed(e.Button)
                || Game1.activeClickableMenu is not JunimoNoteMenu menu || ReadyBundle(menu) is not { } bundle || !ReferenceEquals(bundle, suppliesFor))
                return;
            int x = Game1.getMouseX(ui_scale: true), y = Game1.getMouseY(ui_scale: true);
            if (giveButton.Contains(x, y))
            {
                Mod.Helper.Input.Suppress(e.Button);
                GiveAll(menu);
                return;
            }
            int at = menu.ingredientList.FindIndex(i => i.bounds.Contains(x, y));
            if (at < 0 || at >= bundle.ingredients.Count || supplies.FirstOrDefault(s => s.Ingredient == at) is not { } supply)
                return;
            Mod.Helper.Input.Suppress(e.Button);
            Give(menu, bundle, supply);
            suppliesFor = null;
        }

        private static void DrawGive(SpriteBatch b)
        {
            giveButton = Rectangle.Empty;
            if (!On(FromChestsKey) || Game1.activeClickableMenu is not JunimoNoteMenu menu || ReadyBundle(menu) is not { } bundle)
            {
                suppliesFor = null;
                return;
            }
            if (!ReferenceEquals(bundle, suppliesFor) || Game1.ticks - suppliesAge > 120)
            {
                supplies = FindSupplies(bundle);
                suppliesFor = bundle;
                suppliesAge = Game1.ticks;
            }
            foreach (var supply in supplies)
            {
                if (supply.Ingredient < menu.ingredientList.Count)
                {
                    var r = menu.ingredientList[supply.Ingredient].bounds;
                    Ui.IconAt(b, "chest", r.Right - 26, r.Bottom - 26, 32);
                }
            }

            int count = Math.Min(supplies.Count, FreeSlots(menu));
            string text = count > 0 ? $"{Tr.T("From chests")} ({count})" : Tr.T("Nothing in chests");
            int width = Ui.ButtonWidth(text) + 40;
            giveButton = new Rectangle(menu.xPositionOnScreen + 932 - width / 2, menu.yPositionOnScreen + 612, width, 52);
            int x = Game1.getMouseX(ui_scale: true), y = Game1.getMouseY(ui_scale: true);
            bool hover = giveButton.Contains(x, y);
            Ui.Button(b, giveButton, text, hover, count > 0, icon: "chest");
            if (count == 0)
                giveButton = Rectangle.Empty;
            else if (hover)
            {
                var lines = supplies.OrderBy(s => s.Value).Take(count).SelectMany(s => s.Parts)
                    .Select(p => $"{p.Item.DisplayName} x{p.Count}");
                IClickableMenu.drawHoverText(b, Tr.T("Hands in:") + "\n" + string.Join("\n", lines), Game1.smallFont);
            }
            menu.drawMouse(b);
        }
    }
}
