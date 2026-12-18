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
        };

        private const int MaxSlots = 72;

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
                ApplyUnlocked();
                if (BigPackMode != 0 && Game1.player.MaxItems > Farmer.maxInventorySpace)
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
                string question = string.Format(Tr.T("Upgrade to the {0}? It holds {1} items (another row of 12)."), Tr.T(tier.Name), tier.Slots);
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
                    farmer.increaseBackpackSize(now.Slots - farmer.MaxItems);
                    farmer.modData[OwnRowsKey] = "1";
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

        /************ unlocked ************/

        private static void ApplyUnlocked()
        {
            if (BigPackMode != 2 || !Context.IsWorldReady || Game1.player.MaxItems >= MaxSlots)
                return;
            Game1.player.increaseBackpackSize(MaxSlots - Game1.player.MaxItems);
            Game1.player.modData[OwnRowsKey] = "1";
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
                if (!player.modData.ContainsKey(OwnRowsKey))
                    return false;
                for (int i = Farmer.maxInventorySpace; i < player.Items.Count; i++)
                    if (player.Items[i] != null)
                        return true;
                return false;
            }
        }

        private static Rectangle arrowUp, arrowDown;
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
            if (grid == null || !ReferenceEquals(grid, drawn) || (menu is GameMenu game && game.GetCurrentPage() is not InventoryPage and not CraftingPage))
                return;
            var rowOne = grid.inventory[12].bounds;
            var rowTwo = grid.inventory[35].bounds;
            // beside the grid on the right; in shops the right side holds the shop's scroll bar, so the left
            int x = menu is ShopMenu ? rowOne.X - 56 : rowTwo.Right + 12;
            arrowUp = new Rectangle(x, rowOne.Y + 2, 44, 48);
            arrowDown = new Rectangle(x, rowTwo.Y + 2, 44, 48);
            int mx = Game1.getMouseX(ui_scale: true), my = Game1.getMouseY(ui_scale: true);
            bool overUp = arrowUp.Contains(mx, my), overDown = arrowDown.Contains(mx, my);
            b.Draw(Game1.mouseCursors, new Vector2(arrowUp.X + (overUp ? -2 : 0), arrowUp.Y), Ui.ScrollUp, Color.White, 0f, Vector2.Zero, overUp ? 4.2f : 4f, SpriteEffects.None, 1f);
            b.Draw(Game1.mouseCursors, new Vector2(arrowDown.X + (overDown ? -2 : 0), arrowDown.Y), Ui.ScrollDown, Color.White, 0f, Vector2.Zero, overDown ? 4.2f : 4f, SpriteEffects.None, 1f);

            int rows = Game1.player.MaxItems / 12;
            string label = $"{rows - 1}";
            var size = Game1.smallFont.MeasureString(label);
            int ly = (arrowUp.Bottom + arrowDown.Y) / 2 - (int)size.Y / 2;
            Utility.drawTextWithShadow(b, label, Game1.smallFont, new Vector2(x + (44 - size.X) / 2, ly), Game1.textColor);
        }

        /// <summary>Turn the rows under the toolbar like a wheel, one row per click.</summary>
        private static void ScrollRows(bool down)
        {
            var items = Game1.player.Items;
            int count = Math.Min(items.Count, Game1.player.MaxItems) / 12 * 12;
            if (count <= Farmer.maxInventorySpace)
                return;
            var rest = new List<Item?>();
            for (int i = 12; i < count; i++)
                rest.Add(items[i]);
            if (down)
            {
                var first = rest.GetRange(0, 12);
                rest.RemoveRange(0, 12);
                rest.AddRange(first);
            }
            else
            {
                var last = rest.GetRange(rest.Count - 12, 12);
                rest.RemoveRange(rest.Count - 12, 12);
                rest.InsertRange(0, last);
            }
            for (int i = 0; i < rest.Count; i++)
                items[12 + i] = rest[i];
            Game1.playSound("shwip");
        }

        /************ row ************/

        private MenuOption BigPackRow()
            => new ChoiceOption(KeyBigPack, "Extra backpack rows", new[] { "Off", "Sold at Pierre's", "Unlocked" }, () => Math.Clamp(BigPackMode, 0, 2), v =>
            {
                Set(KeyBigPack, v);
                ApplyUnlocked();
            })
            {
                Description = "Up to three more rows (48, 60 and 72 slots). Sold at Pierre's: once you own the 36-slot pack, click the pack spot on Pierre's counter to buy the Big Pack (25,000g), then the Huge Pack (60,000g) and the Iridium Pack (120,000g). Unlocked: all 72 slots right away. Arrows beside your backpack scroll the rows under the toolbar. Rows you already have stay if you turn this off; the arrows then hide once nothing is left in them. Before you remove G-Core, move everything out of slots 37 and up: without the mod the game only shows 36 slots, and items there can't be reached.",
                Keywords = "backpack inventory bigger more slots rows pierre upgrade pack 48 60 72",
                Icon = "backpackplus",
            };
    }
}
