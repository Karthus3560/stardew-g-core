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
        private static bool AnyMarkOn => HoverOn && (MarkPrice || MarkSeed || MarkMuseum || MarkShip || On(KeyBundles) || MarkArtisan || On2(KeyBundleItems));

        /// <summary>A card line; <paramref name="ItemIcon"/> draws that item's own sprite in place of the icon (a machine).</summary>
        private sealed record CardLine(string Icon, string Text, Color Color, string? ItemIcon = null)
        {
            /// <summary>Several small pictures with a text each, in place of the one icon and text.</summary>
            public List<(string ItemId, string Text)>? Cells { get; init; }
        }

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
            JunimoNoteMenu note => (On2(KeyBundleItems) ? BundleHovered(note) : null, false),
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
            if (menu is JunimoNoteMenu)
            {
                this.DrawSourceCard(b, item, menu);
                return;
            }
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

            // the switches are part of the key: a line switched off must go right away, also on items already pointed at today
            string key = $"{item.QualifiedItemId}#{item.Quality}#{item.Stack}#{shop}#{MarkPrice}{MarkSeed}{MarkMuseum}{MarkShip}{MarkArtisan}{On(KeyArtisanCompact)}{Game1.MasterPlayer.difficultyModifier}";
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
                    string text = item.Stack > 1 ? Tr.F($"Sells for {each:N0}g  ({each * item.Stack:N0}g for {item.Stack})") : Tr.F($"Sells for {each:N0}g");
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
                        lines.Add(new CardLine("seedprice", Tr.F($"{harvest.Value.Item.DisplayName} sells for {price:N0}g{harvest.Value.Note}"), SeedColor));
                }
            }

            if (MarkMuseum && LibraryMuseum.IsItemSuitableForDonation(item.QualifiedItemId))
                lines.Add(new CardLine("museummark", Tr.T("The museum wants this"), MuseumColor));

            if (MarkShip && obj != null && obj.countsForShippedCollection() && !Game1.player.basicShipped.ContainsKey(obj.ItemId))
                lines.Add(new CardLine("shipmark", Tr.T("Never shipped (counts for the collection)"), ShipColor));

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
                    string note = crop.RegrowDays > 0 ? Tr.F($", regrows every {crop.RegrowDays} days") : "";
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

        private const string KeyCardSpot = "info.mark.spot";
        private static readonly string[] CardSpots = { "Automatic", "Above", "Below", "Left", "Right", "Top left corner", "Bottom left corner" };

        /// <summary>
        /// Where the card goes: beside every tooltip drawn this frame (the game's and other mods'), never on top of one, and clear of the cursor.
        /// The chosen side comes first; if the card doesn't fit there, the next best free side is used.
        /// </summary>
        private static (int X, int Y) PlaceCard(int width, int height)
        {
            const int gap = 8;
            int mx = Game1.getMouseX(ui_scale: true), my = Game1.getMouseY(ui_scale: true);
            int screenW = Game1.uiViewport.Width, screenH = Game1.uiViewport.Height;
            var tips = new List<Rectangle>(SideOverlay.Tooltips);
            if (FoodTipBounds() is { } food)
                tips.Add(food); // Fear and Hunger draws its food tooltip before or after this card, so it's asked, not watched
            var cursor = new Rectangle(mx - 4, my - 4, 40, 44);
            var block = tips.Count > 0 ? tips[0] : cursor;
            foreach (var tip in tips)
                block = Rectangle.Union(block, tip);

            int ClampX(int x) => Math.Clamp(x, 0, Math.Max(0, screenW - width));
            int ClampY(int y) => Math.Clamp(y, 0, Math.Max(0, screenH - height));
            Point Spot(int side) => side switch
            {
                // the tooltip starts right at the cursor's tip, so these two step past the cursor as well
                1 => new(ClampX(block.X), Math.Min(block.Y, cursor.Y) - height - gap),
                2 => new(ClampX(block.X), block.Bottom + gap),
                3 => new(block.X - width - gap, ClampY(Math.Max(block.Y, cursor.Bottom))),
                4 => new(block.Right + gap, ClampY(block.Y)),
                5 => new(16, 16),
                6 => new(16, screenH - height - 16),
                7 => new(ClampX(mx + 32), my - height - 12), // just above the cursor
                8 => new(screenW - width - 16, 16),
                _ => new(screenW - width - 16, screenH - height - 16),
            };

            int wanted = Math.Clamp(Val(KeyCardSpot), 0, CardSpots.Length - 1);
            int[] order = { wanted, 7, 1, 2, 4, 3, 6, 5, 8, 9 };
            for (int i = wanted == 0 ? 1 : 0; i < order.Length; i++)
            {
                var at = Spot(order[i]);
                var card = new Rectangle(at.X, at.Y, width, height);
                if (at.X < 0 || at.Y < 0 || card.Right > screenW || card.Bottom > screenH || card.Intersects(cursor))
                    continue;
                bool free = true;
                foreach (var tip in tips)
                    free &= !card.Intersects(tip);
                if (free)
                    return (at.X, at.Y);
            }
            // no free place at all (a huge tooltip on a small screen): the old spot above the cursor
            return (ClampX(mx + 32), ClampY(my - height - 12));
        }

        /// <summary>A small cozy card beside the cursor that stays clear of the game's own tooltip.</summary>
        private static void DrawCard(SpriteBatch b, List<CardLine> lines)
        {
            var font = Game1.smallFont;
            const int icon = 34, gap = 10, lineH = 42, pad = 16;
            const int cellGap = 18;
            int CellWidth(string text) => icon + 6 + (int)font.MeasureString(text).X;
            // cells line up under each other
            int cellW = lines.Where(l => l.Cells != null).SelectMany(l => l.Cells!).Select(c => CellWidth(c.Text)).DefaultIfEmpty(0).Max();
            int textW = lines.Max(l => l.Cells != null ? l.Cells.Count * (cellW + cellGap) - cellGap - icon - gap : (int)font.MeasureString(l.Text).X);
            int width = pad * 2 + icon + gap + textW;
            int height = pad * 2 + lineH * lines.Count - 4;
            var (x, y) = PlaceCard(width, height);
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60), x, y, width, height, Color.White, 1f, drawShadow: true);

            int ly = y + pad;
            void Sprite(string id, int sx, int sy)
            {
                // the item's own sprite, fitted into the icon square (machines are twice as tall as wide)
                if (ItemRegistry.GetData(id) is not { } data)
                    return;
                var src = data.GetSourceRect();
                float scale = Math.Min(icon / (float)src.Width, icon / (float)src.Height);
                int w = (int)(src.Width * scale), h = (int)(src.Height * scale);
                b.Draw(data.GetTexture(), new Rectangle(sx + (icon - w) / 2, sy + (lineH - 4 - h) / 2, w, h), src, Color.White);
            }
            foreach (var line in lines)
            {
                if (line.Cells != null)
                {
                    int cx = x + pad;
                    foreach (var (id, text) in line.Cells)
                    {
                        Sprite(id, cx, ly);
                        Vector2 cs = font.MeasureString(text);
                        Utility.drawTextWithShadow(b, text, font, new Vector2(cx + icon + 6, ly + (lineH - 4 - cs.Y) / 2 + 2), Color.Lerp(line.Color, Game1.textColor, 0.35f));
                        cx += cellW + cellGap;
                    }
                    ly += lineH;
                    continue;
                }
                if (line.ItemIcon != null && ItemRegistry.GetData(line.ItemIcon) != null)
                    Sprite(line.ItemIcon, x + pad, ly);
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
            yield return new ChoiceOption(KeyCardSpot, "Card position", CardSpots, () => Math.Clamp(Val(KeyCardSpot), 0, CardSpots.Length - 1), v => Set(KeyCardSpot, v))
            {
                Description = "Which side of the item's tooltip the notes card goes on. Automatic puts it above the cursor, or wherever there's room. Whatever you pick, the card looks for a spot that doesn't cover a tooltip: if it doesn't fit on that side, it takes the next free one.",
                Keywords = "item notes card position offset place side overlap tooltip above below left right corner",
                Icon = "cardspot",
            };
            if (FoodTipsApi() != null)
                yield return FoodTipRow();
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
            yield return ArtisanCompactRow();
            yield return RowToggle(KeyBundleItems, "Info on bundle items", "Open a bundle in the Community Center and point at an item it wants: a note says where the item comes from. For fish that's the season, the time, the weather and the place.",
                "bundle community center item info fish season time place where get junimo note", IconOr("bundletip", "bundle"));
        }
    }
}
