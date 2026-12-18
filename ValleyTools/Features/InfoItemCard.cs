using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.GameData.Crops;
using StardewValley.GameData.FruitTrees;
using StardewValley.Locations;
using StardewValley.Menus;
using StardewValley.TerrainFeatures;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>
    /// Info page: a small card above the cursor when pointing at an item in the toolbar, inventory, a chest or a shop.
    /// One line per thing worth knowing, each with its own little icon: sell price, harvest price for seeds,
    /// museum wants it, never shipped, bundle still needs it.
    /// </summary>
    internal sealed partial class InfoModule
    {
        private const string KeyMarkPrice = "info.mark.price";
        private const string KeyMarkSeed = "info.mark.seed";
        private const string KeyMarkMuseum = "info.mark.museum";
        private const string KeyMarkShip = "info.mark.ship";

        private static bool MarkPrice => Val(KeyMarkPrice, 1) != 0;
        private static bool MarkSeed => Val(KeyMarkSeed, 1) != 0;
        private static bool MarkMuseum => Val(KeyMarkMuseum, 1) != 0;
        private static bool MarkShip => Val(KeyMarkShip, 1) != 0;
        private static bool AnyMarkOn => HoverOn && (MarkPrice || MarkSeed || MarkMuseum || MarkShip || On(KeyBundles) || MarkArtisan);

        /// <summary>A card line; <paramref name="ItemIcon"/> draws that item's own sprite in place of the icon (a machine).</summary>
        private sealed record CardLine(string Icon, string Text, Color Color, string? ItemIcon = null);

        /// <summary>Lines per item (id, quality, stack, where), so the work runs once per hovered item.</summary>
        private readonly Dictionary<string, List<CardLine>> cardCache = new();
        private int cardCacheDay = -1;

        private static readonly Color PriceColor = new(150, 100, 20);
        private static readonly Color SeedColor = new(70, 130, 40);
        private static readonly Color MuseumColor = new(120, 80, 160);
        private static readonly Color ShipColor = new(60, 110, 170);
        private static readonly Color BundleColor = new(190, 90, 60);

        /// <summary>Hovered item in an open menu (inventory page, chests and other inventory menus, shops).</summary>
        private static (Item? Item, bool Shop) MenuHoveredItem(IClickableMenu? menu) => menu switch
        {
            GameMenu game => ((game.GetCurrentPage() as InventoryPage)?.hoveredItem, false),
            ShopMenu shop => (shop.hoveredItem as Item, true),
            MenuWithInventory inv => (inv.hoveredItem, false),
            _ => (null, false),
        };

        /// <summary>Hovered toolbar slot when no menu is open.</summary>
        private static Item? ToolbarHoveredItem()
        {
            foreach (var screen in Game1.onScreenMenus)
            {
                if (screen is not Toolbar bar || !Game1.displayHUD)
                    continue;
                // the toolbar clears its own hoverItem once it has drawn the tooltip, so find the slot under the mouse
                int mx = Game1.getMouseX(ui_scale: true), my = Game1.getMouseY(ui_scale: true); // the toolbar is in UI space, also when asked from a key press
                foreach (var button in bar.buttons)
                {
                    if (button.containsPoint(mx, my) && int.TryParse(button.name, out int slot) && slot >= 0 && slot < Game1.player.Items.Count)
                        return Game1.player.Items[slot];
                }
            }
            return null;
        }

        private void DrawItemCard(SpriteBatch b, Item? item, bool shop, IClickableMenu? menu)
        {
            if (item == null || Game1.eventUp)
                return;
            if (this.cardCacheDay != Game1.Date.TotalDays)
            {
                this.cardCache.Clear();
                this.cardCacheDay = Game1.Date.TotalDays;
            }

            // the bundle note has its own cache per open menu
            string bundleNote = "";
            if (On(KeyBundles) && menu != null && !shop)
            {
                if (!ReferenceEquals(menu, this.bundleCacheMenu))
                    this.ReadBundleNeeds(menu);
                if (this.bundleNeeds.Count > 0)
                {
                    string bkey = item.QualifiedItemId + "#" + item.Quality;
                    if (!this.bundleNotes.TryGetValue(bkey, out bundleNote!))
                        this.bundleNotes[bkey] = bundleNote = this.NoteFor(item);
                }
            }

            string key = $"{item.QualifiedItemId}#{item.Quality}#{item.Stack}#{shop}";
            if (!this.cardCache.TryGetValue(key, out var lines))
                this.cardCache[key] = lines = BuildCard(item, shop);

            var all = lines;
            if (bundleNote.Length > 0)
                all = lines.Append(new CardLine(IconOr("bundle", "basket"), bundleNote, BundleColor)).ToList();
            if (all.Count == 0)
                return;

            DrawCard(b, all);
            menu?.drawMouse(b);
        }

        private static List<CardLine> BuildCard(Item item, bool shop)
        {
            var lines = new List<CardLine>();
            SObject? obj = item as SObject;

            // what it sells for; in a shop the price tag is already there
            if (MarkPrice && !shop && obj != null && obj.canBeShipped())
            {
                int each = obj.sellToStorePrice();
                if (each > 0)
                {
                    string text = item.Stack > 1 ? $"Sells for {each:N0}g  ({each * item.Stack:N0}g for {item.Stack})" : $"Sells for {each:N0}g";
                    lines.Add(new CardLine(IconOr("itemprice", "sellprice"), text, PriceColor));
                }
            }

            // seeds and saplings: what the harvest sells for
            if (MarkSeed && obj != null)
            {
                var harvest = HarvestOf(item);
                if (harvest != null)
                {
                    int price = harvest.Value.Item.sellToStorePrice();
                    if (price > 0)
                        lines.Add(new CardLine("seedprice", $"{harvest.Value.Item.DisplayName} sells for {price:N0}g{harvest.Value.Note}", SeedColor));
                }
            }

            if (MarkMuseum && LibraryMuseum.IsItemSuitableForDonation(item.QualifiedItemId))
                lines.Add(new CardLine("museummark", "The museum wants this", MuseumColor));

            if (MarkShip && obj != null && obj.countsForShippedCollection() && !Game1.player.basicShipped.ContainsKey(obj.ItemId))
                lines.Add(new CardLine("shipmark", "Never shipped (counts for the collection)", ShipColor));

            if (MarkArtisan)
                lines.AddRange(ArtisanLines(item));

            return lines;
        }

        /// <summary>The crop a seed grows into, or the fruit a sapling bears.</summary>
        private static (SObject Item, string Note)? HarvestOf(Item item)
        {
            if (item.Category == SObject.SeedsCategory && Crop.TryGetData(item.ItemId, out CropData? crop) && crop?.HarvestItemId != null)
            {
                if (ItemRegistry.Create(crop.HarvestItemId, allowNull: true) is SObject produce)
                {
                    string note = crop.RegrowDays > 0 ? $", regrows every {crop.RegrowDays} days" : "";
                    return (produce, note);
                }
            }
            if (FruitTree.TryGetData(item.ItemId, out FruitTreeData? tree) && tree?.Fruit?.Count > 0)
            {
                var fruitId = tree.Fruit[0].ItemId;
                if (fruitId != null && ItemRegistry.Create(fruitId, allowNull: true) is SObject fruit)
                    return (fruit, ", each fruit");
            }
            return null;
        }

        /// <summary>A small cozy card just above the cursor, so it never covers the game's own tooltip (which opens below-right).</summary>
        private static void DrawCard(SpriteBatch b, List<CardLine> lines)
        {
            var font = Game1.smallFont;
            const int icon = 34, gap = 10, lineH = 42, pad = 16;
            int textW = lines.Max(l => (int)font.MeasureString(l.Text).X);
            int width = pad * 2 + icon + gap + textW;
            int height = pad * 2 + lineH * lines.Count - 4;
            int mx = Game1.getMouseX(), my = Game1.getMouseY();
            int x = Math.Clamp(mx + 32, 0, Math.Max(0, Game1.uiViewport.Width - width));
            int y = my - height - 12;
            if (y < 0)
            {
                // no room above (toolbar at the top): beside the cursor on the left, clear of the game's tooltip on the right
                x = mx - width - 16;
                y = Math.Clamp(my, 0, Math.Max(0, Game1.uiViewport.Height - height));
                if (x < 0)
                {
                    // no room on the left either (a wide card near the screen's left edge): down at the bottom of the screen,
                    // clear of the game's tooltip, which opens downward from the toolbar
                    x = Math.Clamp(mx - width / 2, 0, Math.Max(0, Game1.uiViewport.Width - width));
                    y = Math.Max(my + 48, Game1.uiViewport.Height - height - 16);
                }
            }
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60), x, y, width, height, Color.White, 1f, drawShadow: true);

            int ly = y + pad;
            foreach (var line in lines)
            {
                if (line.ItemIcon != null && ItemRegistry.GetData(line.ItemIcon) is { } data)
                {
                    // the item's own sprite, fitted into the icon square (machines are twice as tall as wide)
                    var src = data.GetSourceRect();
                    float scale = Math.Min(icon / (float)src.Width, icon / (float)src.Height);
                    int w = (int)(src.Width * scale), h = (int)(src.Height * scale);
                    b.Draw(data.GetTexture(), new Rectangle(x + pad + (icon - w) / 2, ly + (lineH - 4 - h) / 2, w, h), src, Color.White);
                }
                else if (Mod.Icons.ContainsKey(line.Icon))
                    Ui.IconAt(b, line.Icon, x + pad, ly + (lineH - 4 - icon) / 2, icon);
                Vector2 size = font.MeasureString(line.Text);
                Utility.drawTextWithShadow(b, line.Text, font, new Vector2(x + pad + icon + gap, ly + (lineH - 4 - size.Y) / 2 + 2), Color.Lerp(line.Color, Game1.textColor, 0.35f));
                ly += lineH;
            }
        }

        private IEnumerable<MenuOption> ItemCardRows()
        {
            yield return new HeaderOption("Item notes");
            yield return RowToggle(KeyMarkPrice, "Sell price", "Point at an item in your toolbar, inventory or a chest: a small note above it says what it sells for, and what the whole stack is worth. Your professions are counted.",
                "sell price value stack gold money hover item inventory", IconOr("itemprice", "sellprice"));
            yield return RowToggle(KeyMarkSeed, "Harvest price on seeds", "Seeds and saplings say what their crop or fruit sells for, and how often it regrows. Works in shops too, so you can pick the best seed.",
                "seed sapling harvest crop price shop pierre regrow", IconOr("seedprice", "seedbag"));
            yield return RowToggle(KeyMarkMuseum, "Museum wants this", "Items the museum still needs say so, so you don't sell an artifact or mineral before donating it.",
                "museum donate artifact mineral gunther collection", IconOr("museummark", "museum"));
            yield return RowToggle(KeyMarkShip, "Never shipped", "Items you've never shipped (and that count for the shipping collection) say so.",
                "ship shipped collection shipping bin never", IconOr("shipmark", "chest"));
            yield return RowToggleOff(KeyBundles, "Bundle hints", "If an unfinished Community Center bundle still needs the item, the card names the bundle.",
                "bundle community center needed hover inventory chest", IconOr("bundle", "basket"));
            yield return ArtisanRow();
        }
    }
}
