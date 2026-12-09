using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace FearAndHunger
{
    /// <summary>A small line above the item tooltip: what eating or drinking the hovered item does to the three bars.</summary>
    internal static class FoodTip
    {
        public static Item? HoveredInMenu()
        {
            var menu = Game1.activeClickableMenu;
            if (menu is GameMenu gm)
                menu = gm.GetCurrentPage();
            return menu switch
            {
                InventoryPage ip => ip.hoveredItem,
                ShopMenu shop => shop.hoveredItem as Item,
                MenuWithInventory mwi => mwi.hoveredItem,
                _ => null,
            };
        }

        public static Item? HoveredInToolbar()
            => Game1.onScreenMenus.OfType<Toolbar>().FirstOrDefault()?.hoverItem;

        public static void Draw(SpriteBatch b, Item? item)
        {
            string? text;
            try
            {
                text = Needs.Describe(item);
            }
            catch
            {
                return;
            }
            if (text == null)
                return;
            var font = Game1.smallFont;
            var size = font.MeasureString(text);
            int w = (int)size.X + 32, h = (int)size.Y + 24;
            int x = Math.Min(Game1.getMouseX() + 32, Game1.uiViewport.Width - w - 8);
            int y = Math.Max(8, Game1.getMouseY() - h - 16);
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60), x, y, w, h, Color.White, 1f, false);
            // colour each part: green for gains, red for losses
            float cx = x + 16;
            foreach (string part in text.Split("   "))
            {
                var color = part.Contains(" -") ? new Color(170, 30, 30) : new Color(30, 110, 40);
                b.DrawString(font, part, new Vector2(cx, y + 12), color);
                cx += font.MeasureString(part + "   ").X;
            }
        }
    }
}
