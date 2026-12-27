using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;
using xTile.Dimensions;
using ValleyTools.Framework;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace ValleyTools.Features
{
    /// <summary>
    /// Items page: extra backpack rows past the game's 36 slots. Pierre sells three more packs (48, 60, 72 slots)
    /// from the same counter spot as the game's own packs, or they can simply be unlocked. The rows past the third
    /// are reached with small arrows beside the backpack in every inventory screen (the toolbar row stays put).
    /// </summary>
    internal sealed partial class ItemsModule
    {
        private const string KeyBigPack = "items.bigpack";
        private const string PatchPack = "items.patch.bigpack";

        /// <summary>0 = off, 1 = sold at Pierre's, 2 = unlocked.</summary>
        private static int BigPackMode => Val(KeyBigPack, 1);

        private sealed record PackTier(int Slots, int Price, string Name, float Hue);

        private static readonly PackTier[] Tiers =
        {
            new(48, 25000, "Big Pack", 105f),
            new(60, 60000, "Huge Pack", 45f),
            new(72, 120000, "Iridium Pack", 275f),
            new(96, 200000, "Traveler's Pack", 200f),
            new(120, 300000, "Merchant's Pack", 20f),
            new(144, 450000, "Junimo Pack", 130f),
            new(204, 750000, "Prismatic Pack", 310f),
        };

        /// <summary>The sizes to pick from when the rows are simply unlocked. 72 is what everyone had before there was a choice.</summary>
        private static readonly int[] Sizes = { 48, 60, 72, 96, 120, 144, 168, 204 };
        private const string KeyPackSize = "items.bigpacksize";
        private static int SizeChoice => Math.Max(0, Array.IndexOf(Sizes, Val(KeyPackSize, 72)) is var at and >= 0 ? at : 2);

        /// <summary>The next pack Pierre can sell, or null once you have them all (or don't have the game's 36 yet).</summary>
        private static PackTier? NextTier()
        {
            int have = Game1.player?.MaxItems ?? 0;
            return have < Farmer.maxInventorySpace ? null : Tiers.FirstOrDefault(t => t.Slots > have);
        }

        private void PatchBackpack(Harmony harmony)
        {
            this.TryPatch(PatchPack, () =>
            {
                harmony.Patch(
                    Require(AccessTools.Method(typeof(GameLocation), nameof(GameLocation.performAction), new[] { typeof(string[]), typeof(Farmer), typeof(Location) })),
                    prefix: new HarmonyMethod(typeof(ItemsModule), nameof(PerformAction_Prefix)));
                harmony.Patch(
                    Require(AccessTools.Method(typeof(SeedShop), nameof(SeedShop.draw), new[] { typeof(SpriteBatch) })),
                    postfix: new HarmonyMethod(typeof(ItemsModule), nameof(SeedShopDraw_Postfix)));
            });

            Mod.Helper.Events.GameLoop.SaveLoaded += (_, _) =>
            {
                GrownFor.Value = null;
                if (BigPackMode != 0 && !OtherBackpackMod && Game1.player.MaxItems > Farmer.maxInventorySpace && !Game1.player.modData.ContainsKey(OwnRowsKey))
                    Game1.player.modData[OwnRowsKey] = "1"; // rows from before G-Core kept note of them
            };
            Mod.Helper.Events.Display.RenderingActiveMenu += (_, _) => arrowUp = arrowDown = Rectangle.Empty;
            // drawn with the backpack slots, so tooltips and the held item go above them
            SideOverlay.AfterGrid += (b, grid) =>
            {
                if (Context.IsWorldReady && RowArrowsOn)
                    DrawRowArrows(b, grid);
            };
            Mod.Helper.Events.Display.RenderedActiveMenu += (_, e) =>
            {
                int x = Game1.getMouseX(ui_scale: true), y = Game1.getMouseY(ui_scale: true);
                if (arrowUp == Rectangle.Empty || !arrowUp.Contains(x, y) && !arrowDown.Contains(x, y))
                    return;
                string tip = string.Format(Tr.T("Your backpack has {0} rows under the toolbar. The arrows scroll them; the toolbar row stays."), Game1.player.MaxItems / 12 - 1);
                IClickableMenu.drawHoverText(e.SpriteBatch, Game1.parseText(tip, Game1.smallFont, 420), Game1.smallFont);
                Game1.activeClickableMenu?.drawMouse(e.SpriteBatch);
            };
            Mod.Helper.Events.Input.ButtonPressed += [EventPriority(EventPriority.Low)] (_, e) =>
            {
                if (Mod.Helper.Input.IsSuppressed(e.Button))
                    return;
                if (Game1.activeClickableMenu == null || arrowUp == Rectangle.Empty || (e.Button != SButton.MouseLeft && e.Button != SButton.ControllerA))
                    return;
                int x = Game1.getMouseX(ui_scale: true), y = Game1.getMouseY(ui_scale: true);
                bool up = arrowUp.Contains(x, y), down = arrowDown.Contains(x, y);
                if (!up && !down)
                    return;
                Mod.Helper.Input.Suppress(e.Button);
                ScrollRows(down);
            };
        }

        /************ Pierre's counter ************/

        private static bool PerformAction_Prefix(GameLocation __instance, string[] action, Farmer who, ref bool __result)
        {
            try
            {
                if (action == null || action.Length == 0 || action[0] != "BuyBackpack" || BigPackMode != 1 || !who.IsLocalPlayer)
                    return true;
                var tier = NextTier();
                if (tier == null)
                    return true; // the game's own packs (or nothing left to sell)
                string question = string.Format(tier.Slots - Game1.player.MaxItems == 12 ? Tr.T("Upgrade to the {0}? It holds {1} items (another row of 12).") : Tr.T("Upgrade to the {0}? It holds {1} items."), Tr.T(tier.Name), tier.Slots);
                var responses = new[]
                {
                    new Response("Purchase", string.Format(Tr.T("Buy it ({0}g)"), tier.Price.ToString("N0"))),
                    new Response("Not", Tr.T("No, thanks")),
                };
                __instance.createQuestionDialogue(question, responses, (farmer, answer) =>
                {
                    if (answer != "Purchase")
                        return;
                    var now = NextTier();
                    if (now == null)
                        return;
                    if (farmer.Money < now.Price)
                    {
                        Game1.drawObjectDialogue(Game1.content.LoadString("Strings\\UI:NotEnoughMoney2"));
                        return;
                    }
                    farmer.Money -= now.Price;
                    int before = ReadRows(farmer) is { } note && note.Size == farmer.MaxItems ? note.Base : farmer.MaxItems; // rows another mod added since then are part of the old size
                    TurnBack(farmer);
                    farmer.increaseBackpackSize(now.Slots - farmer.MaxItems);
                    WriteRows(farmer, new RowNote(now.Slots, before, now.Slots));
                    string message = string.Format(Tr.T("You got the {0}! Your backpack now holds {1} items. Use the arrows beside your backpack to reach the new rows."), Tr.T(now.Name), now.Slots);
                    farmer.holdUpItemThenMessage(new PackItem(message));
                    Game1.playSound("parry");
                });
                __result = true;
                return false;
            }
            catch (Exception ex)
            {
                Monitor.LogOnce($"Backpack upgrade at Pierre's failed: {ex}", LogLevel.Error);
                return true;
            }
        }

        private static void SeedShopDraw_Postfix(SpriteBatch b)
        {
            try
            {
                if (BigPackMode != 1 || !Context.IsWorldReady)
                    return;
                var tier = NextTier();
                if (tier == null)
                    return;
                var texture = PackTexture(tier);
                if (texture != null)
                    b.Draw(texture, Game1.GlobalToLocal(new Vector2(456f, 1088f)), null, Color.White, 0f, Vector2.Zero, 4f, SpriteEffects.None, 0.1233f);
            }
            catch (Exception ex)
            {
                Monitor.LogOnce($"Drawing the pack at Pierre's failed: {ex}", LogLevel.Warn);
            }
        }

        /// <summary>The game's backpack hold-up item, with our own message (the game's names only its own two packs).</summary>
        private sealed class PackItem : StardewValley.Objects.SpecialItem
        {
            private readonly string message;

            public PackItem(string message) : base(99)
            {
                this.message = message;
            }

            public override string checkForSpecialItemHoldUpMeessage() => this.message;
        }

        private static readonly Dictionary<int, Texture2D> packTextures = new();

        /// <summary>The game's Deluxe Pack, recoloured for each tier (so it matches the game's own art).</summary>
        private static Texture2D? PackTexture(PackTier tier)
        {
            if (packTextures.TryGetValue(tier.Slots, out var done) && !done.IsDisposed)
                return done;
            var source = new Rectangle(267, 1436, 12, 14);
            var pixels = new Color[source.Width * source.Height];
            Game1.mouseCursors.GetData(0, source, pixels, 0, pixels.Length);
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = Recolor(pixels[i], tier.Hue);
            var texture = new Texture2D(Game1.graphics.GraphicsDevice, source.Width, source.Height);
            texture.SetData(pixels);
            packTextures[tier.Slots] = texture;
            return texture;
        }

        /// <summary>Move a pixel's hue to <paramref name="hue"/>; dark outlines and greys stay as they are.</summary>
        private static Color Recolor(Color c, float hue)
        {
            if (c.A == 0)
                return c;
            float r = c.R / 255f, g = c.G / 255f, bl = c.B / 255f;
            float max = Math.Max(r, Math.Max(g, bl)), min = Math.Min(r, Math.Min(g, bl));
            float v = max, d = max - min, s = max <= 0 ? 0 : d / max;
            if (s < 0.18f || v < 0.22f)
                return c;
            s = Math.Min(1f, s * 1.1f);
            float h = hue / 60f;
            int sector = (int)Math.Floor(h) % 6;
            float f = h - (float)Math.Floor(h);
            float p = v * (1 - s), q = v * (1 - s * f), t = v * (1 - s * (1 - f));
            (float rr, float gg, float bb) = sector switch
            {
                0 => (v, t, p),
                1 => (q, v, p),
                2 => (p, v, t),
                3 => (p, q, v),
                4 => (t, p, v),
                _ => (v, p, q),
            };
            return new Color(rr, gg, bb, c.A / 255f);
        }

        /************ the right size for the setting ************/

        /// <summary>What G-Core did to this player's backpack: the size it made, the size before that, and the size bought at Pierre's (0 = none).</summary>
        private sealed record RowNote(int Size, int Base, int Bought);

        /// <summary>Another mod that makes the backpack bigger: rows without a full note may be its rows, so they are never taken away.</summary>
        private static bool OtherBackpackMod => otherBackpackMod ??= Mod.Helper.ModRegistry.GetAll()
            .Any(m => m.Manifest.UniqueID.Contains("backpack", StringComparison.OrdinalIgnoreCase) || m.Manifest.Name.Contains("backpack", StringComparison.OrdinalIgnoreCase));
        private static bool? otherBackpackMod;

        private static RowNote? ReadRows(Farmer player)
        {
            if (!player.modData.TryGetValue(OwnRowsKey, out string? text))
                return null;
            var parts = text.Split('/');
            if (parts.Length == 3 && int.TryParse(parts[0], out int size) && int.TryParse(parts[1], out int before) && int.TryParse(parts[2], out int bought))
                return new RowNote(size, before, bought);
            // before 1.13.0 only "1" was kept, so nobody knows which rows were paid for: count them all as bought
            return OtherBackpackMod || player.MaxItems <= Farmer.maxInventorySpace ? null : new RowNote(player.MaxItems, Farmer.maxInventorySpace, player.MaxItems);
        }

        private static void WriteRows(Farmer player, RowNote note)
        {
            string text = $"{note.Size}/{note.Base}/{note.Bought}";
            if (!player.modData.TryGetValue(OwnRowsKey, out string? now) || now != text)
                player.modData[OwnRowsKey] = text;
        }

        /// <summary>The save, player and setting the backpack was last made bigger for.</summary>
        private static readonly StardewModdingAPI.Utilities.PerScreen<(ulong Save, long Player, int Mode, int Size)?> GrownFor = new();

        /// <summary>Make the backpack as big as the setting says. Only rows G-Core added are taken away, and only once nothing is left in them.</summary>
        private static void FitRows()
        {
            if (!Context.IsWorldReady)
                return;
            var player = Game1.player;
            var note = ReadRows(player);
            int want = BigPackMode switch
            {
                2 => Math.Max(Sizes[SizeChoice], note?.Bought ?? 0),
                1 => Math.Max(note?.Base ?? 0, note?.Bought ?? 0),
                _ => note?.Base ?? 0,
            };
            // rows are only added after loading or a changed setting, so a mod that sets its own size later is left alone
            var now = (Game1.uniqueIDForThisGame, player.UniqueMultiplayerID, BigPackMode, Sizes[SizeChoice]);
            bool grow = GrownFor.Value != now;
            GrownFor.Value = now;
            if (player.MaxItems < want && grow)
            {
                int before = player.MaxItems;
                TurnBack(player);
                player.increaseBackpackSize(want - before);
                // a size the game or another mod set in the meantime is the new "before"
                WriteRows(player, new RowNote(want, note != null && before == note.Size ? note.Base : before, note?.Bought ?? 0));
            }
            else if (note != null && player.MaxItems > want && player.MaxItems == note.Size)
            {
                TurnBack(player);
                int size = EmptyRows(player, Math.Max(12, want));
                if (size < player.MaxItems)
                {
                    player.MaxItems = size;
                    while (player.Items.Count > size && player.Items[player.Items.Count - 1] == null)
                        player.Items.RemoveAt(player.Items.Count - 1);
                }
                WriteRows(player, note with { Size = size });
            }
            else if (note != null)
                WriteRows(player, note);
        }

        /// <summary>The setting was just changed: say so once if some extra rows have to stay for now.</summary>
        private static bool tellRowsStay;

        private static void TellRowsStay()
        {
            if (!tellRowsStay)
                return;
            tellRowsStay = false;
            var player = Game1.player;
            if (ReadRows(player) is { } note && player.MaxItems == note.Size && player.MaxItems > Math.Max(note.Base, BigPackMode == 0 ? 0 : note.Bought) && BigPackMode != 2)
                Game1.showGlobalMessage(Tr.T("Not everything fits in your normal backpack. The extra rows stay until you make room."));
        }

        /// <summary>Move everything past <paramref name="keep"/> into free slots before it. Returns the size that still holds every item.</summary>
        private static int EmptyRows(Farmer player, int keep)
        {
            var items = player.Items;
            int next = keep;
            for (int i = keep; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null)
                    continue;
                for (int k = 0; k < keep && item.Stack > 0; k++)
                    if (items[k] is { } same && same.canStackWith(item) && same.getRemainingStackSpace() > 0)
                        item.Stack = same.addToStack(item);
                if (item.Stack <= 0)
                {
                    items[i] = null;
                    continue;
                }
                // free slots under the toolbar first, so the toolbar stays as it is
                int to = -1;
                for (int k = 12; k < keep && to < 0; k++)
                    if (items[k] == null)
                        to = k;
                for (int k = 0; k < Math.Min(12, keep) && to < 0; k++)
                    if (items[k] == null)
                        to = k;
                if (to < 0)
                    to = next++; // no room: it waits in the first extra row until there is
                if (to == i)
                    continue;
                items[to] = item;
                items[i] = null;
            }
            return next == keep ? keep : (next + 11) / 12 * 12;
        }

        /************ reaching the extra rows ************/

        /// <summary>On the player once G-Core gave them rows past 36, so rows another mod added are left to that mod.</summary>
        private const string OwnRowsKey = "K4rthus.StardewGCore/ExtraRows";

        /// <summary>The arrows show while the feature is on. Off, they only stay while items still sit in rows G-Core itself added, so nothing gets stranded.</summary>
        private static bool RowArrowsOn
        {
            get
            {
                var player = Game1.player;
                if (player.MaxItems <= Farmer.maxInventorySpace)
                    return false;
                if (BigPackMode != 0)
                    return true;
                if (OtherBackpackMod && !player.modData.ContainsKey(OwnRowsKey))
                    return false;
                for (int i = Farmer.maxInventorySpace; i < player.Items.Count; i++)
                    if (player.Items[i] != null)
                        return true;
                return false;
            }
        }

        private static readonly Dictionary<Type, FieldInfo[]> gridFields = new();

        /// <summary>The player's backpack grid in the open menu (inventory page, chests, shops, crafting, and the like).</summary>
        private static InventoryMenu? PlayerGrid(IClickableMenu? menu)
        {
            if (menu is GameMenu game)
                menu = game.GetCurrentPage();
            if (menu == null)
                return null;
            if (!gridFields.TryGetValue(menu.GetType(), out var fields))
            {
                fields = menu.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .Where(f => typeof(InventoryMenu).IsAssignableFrom(f.FieldType))
                    .ToArray();
                gridFields[menu.GetType()] = fields;
            }
            foreach (var field in fields)
            {
                if (field.GetValue(menu) is InventoryMenu grid && ReferenceEquals(grid.actualInventory, Game1.player.Items) && grid.inventory.Count >= Farmer.maxInventorySpace)
                    return grid;
            }
            return null;
        }

        private static void DrawRowArrows(SpriteBatch b, InventoryMenu drawn)
        {
            var menu = Game1.activeClickableMenu;
            var grid = PlayerGrid(menu);
            if (grid == null || !ReferenceEquals(grid, drawn) || grid.inventory.Count >= Game1.player.MaxItems || (menu is GameMenu game && game.GetCurrentPage() is not InventoryPage and not CraftingPage))
                return;
            var rowOne = grid.inventory[12].bounds;
            var rowLast = grid.inventory[^1].bounds;
            // beside the grid on the right; in shops the right side holds the shop's scroll bar, so the left
            int x = menu is ShopMenu ? rowOne.X - 40 : rowLast.Right + 8;
            arrowUp = new Rectangle(x, rowOne.Y, 28, 30);
            arrowDown = new Rectangle(x, rowLast.Bottom - 30, 28, 30);
            int mx = Game1.getMouseX(ui_scale: true), my = Game1.getMouseY(ui_scale: true);
            b.Draw(Game1.mouseCursors, arrowUp, Ui.ScrollUp, arrowUp.Contains(mx, my) ? Color.Wheat : Color.White);
            b.Draw(Game1.mouseCursors, arrowDown, Ui.ScrollDown, arrowDown.Contains(mx, my) ? Color.Wheat : Color.White);
            DrawTrack(b, grid, new Rectangle(x + 8, arrowUp.Bottom + 4, 12, arrowDown.Y - arrowUp.Bottom - 8));
        }

        /// <summary>Turn the rows under the toolbar like a wheel, one row per click.</summary>
        private static void ScrollRows(bool down)
        {
            TurnRows(Game1.player, down ? 1 : -1);
            Game1.playSound("shwip");
        }

        /************ row ************/

        private MenuOption BigPackRow()
            => new ChoiceOption(KeyBigPack, "Extra backpack rows", new[] { "Off", "Sold at Pierre's", "Unlocked" }, () => Math.Clamp(BigPackMode, 0, 2), v =>
            {
                Set(KeyBigPack, v);
                FitRows();
                tellRowsStay = true;
            })
            {
                Description = "More rows for your backpack. Sold at Pierre's: once you own the 36-slot pack, click the pack spot on Pierre's counter to buy the Big Pack (25,000g), then the Huge Pack (60,000g) and the Iridium Pack (120,000g). Four bigger packs follow, up to 204 slots. Unlocked: the size you pick below, right away. The bar beside your backpack scrolls the rows under the toolbar. Off: your backpack goes back to its old size. Items in the extra rows move to free slots; a row with items that don't fit stays until you make room. Packs you bought from Pierre come back when you turn this on again. Turn this off before you remove G-Core: without the mod the game only shows 36 slots.",
                Keywords = "backpack inventory bigger more slots rows pierre upgrade pack 48 60 72",
                Icon = "backpackplus",
            };

        private MenuOption PackSizeRow()
            => new ChoiceOption(KeyPackSize, "Backpack size", new[] { "48 slots", "60 slots", "72 slots", "96 slots", "120 slots", "144 slots", "168 slots", "204 slots" }, () => SizeChoice, v =>
            {
                Set(KeyPackSize, Sizes[v]);
                FitRows();
                tellRowsStay = true;
            })
            {
                Description = "How big the backpack is while Extra backpack rows is set to Unlocked. A smaller size moves your items to free slots first; rows with items that don't fit stay until you make room.",
                Keywords = "backpack inventory slots rows bigger 96 120 144 168 204",
                Icon = "packsize",
                Available = () => BigPackMode == 2,
            };

        private static MenuOption PackToolsRow()
            => new ToggleOption(KeyPackTools, "Backpack tools", () => PackToolsOn, v => Set(KeyPackTools, v))
            {
                Description = "Small buttons beside your backpack: search, lock slots, move many items at once, and bookmark a row. Locked slots aren't sorted, stashed or put into chests with the others. Off: the buttons go away and the locks rest.",
                Keywords = "search find lock favorite favourite bookmark select multi move sort",
                Icon = "packtools",
            };
    }
}
