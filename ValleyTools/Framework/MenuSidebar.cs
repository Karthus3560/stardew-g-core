using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using StardewValley.SpecialOrders;

namespace ValleyTools.Framework
{
    /// <summary>
    /// Shortcuts on the inventory page: Stardew G-Core first, then the boards
    /// you'd otherwise walk to town for (calendar, Help Wanted, Special Orders, Mr. Qi's orders once unlocked).
    /// Closing a board brings you back to the game menu tab you came from.
    /// </summary>
    internal static class MenuSidebar
    {
        internal sealed record Button(string Id, string Icon, string Fallback, string Tip, Action Open);

        private static readonly List<(Rectangle Bounds, Button Button)> laidOut = new();

        /// <summary>The buttons to show right now.</summary>
        private static IEnumerable<Button> Buttons(bool gcore, bool boards, Action openGCore, string gcoreTip)
        {
            if (gcore)
                yield return new Button("gcore", "logo", "logo", gcoreTip, openGCore);
            if (!boards)
                yield break;
            yield return new Button("calendar", "sb_calendar", "billboard", "Calendar", () => OpenBoard(() => new Billboard(false)));
            yield return new Button("helpwanted", "sb_helpwanted", "billboard", "Help Wanted", () => OpenBoard(() => new Billboard(true)));
            if (SpecialOrder.IsSpecialOrdersBoardUnlocked())
                yield return new Button("orders", "sb_orders", "billboard", "Special Orders", () => OpenBoard(() => new SpecialOrdersBoard()));
            if (Game1.netWorldState.Value.GoldenWalnutsFound >= 100)
                yield return new Button("qi", "sb_qi", "billboard", "Mr. Qi's Special Orders", () => OpenBoard(() => new SpecialOrdersBoard("Qi")));
        }

        /// <summary>Open a board over the game menu; closing it returns to the same tab.</summary>
        private static void OpenBoard(Func<IClickableMenu> make)
        {
            int tab = (Game1.activeClickableMenu as GameMenu)?.currentTab ?? 0;
            var board = make();
            board.exitFunction = () => Game1.activeClickableMenu = new GameMenu(tab, playOpeningSound: false);
            Game1.activeClickableMenu = board;
            Game1.playSound("bigSelect");
        }

        public static void Draw(SpriteBatch b, GameMenu menu, bool gcore, bool boards, Action openGCore, string gcoreTip)
        {
            Clear();
            // only beside the game's own pages: a mod's settings page or a sub-menu can be wider than the frame and would sit under the buttons
            var page = menu.GetCurrentPage();
            if (page is not InventoryPage || menu.GetChildMenu() != null || page.GetChildMenu() != null || page.GetType().Assembly != typeof(GameMenu).Assembly)
                return;
            if (Features.ExtraRings.PanelOn((InventoryPage)page))
            {
                int index = 0;
                foreach (var entry in Buttons(gcore, boards, openGCore, gcoreTip))
                {
                    var cell = Features.ExtraRings.Shortcut((InventoryPage)page, index++);
                    laidOut.Add((cell, entry));
                    bool over = cell.Contains(Game1.getMouseX(true), Game1.getMouseY(true));
                    IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(384, 373, 18, 18),
                        cell.X, cell.Y, cell.Width, cell.Height, over ? Color.Wheat : Color.White, 3f, false);
                    Ui.IconAt(b, ModEntry.Instance.Icons.ContainsKey(entry.Icon) ? entry.Icon : entry.Fallback,
                        cell.X + 6, cell.Y + 6, 44);
                    if (over) hoverTip = entry.Tip;
                }
                return;
            }
            const int size = 76, gap = 10;
            int left = Math.Min(menu.xPositionOnScreen, page.xPositionOnScreen) - Features.CraftMenuModule.TabRoom(page); // the tidy crafting menu's group tabs come first
            int rightEdge = Math.Max(menu.xPositionOnScreen + menu.width, page.xPositionOnScreen + page.width);
            int x = left - size - 20;
            bool right = x < 4; // narrow screens: use the right side instead
            if (right)
            {
                x = rightEdge + 20;
                if (x + size > Game1.uiViewport.Width - 4)
                    return; // no room on either side: stay hidden rather than cover the menu
            }
            int y = menu.yPositionOnScreen + 96;
            var rings = Features.ExtraRings.StripBox((InventoryPage)page); // the box with the extra ring slots, when it's there
            if (rings != Rectangle.Empty && !right)
            {
                if (rings.X - size - 20 >= 4)
                    x = rings.X - size - 20;
                else
                    y = rings.Bottom + 12;
            }
            int mx = Game1.getMouseX(true), my = Game1.getMouseY(true);

            foreach (var button in Buttons(gcore, boards, openGCore, gcoreTip))
            {
                var r = new Rectangle(x, y, size, size);
                laidOut.Add((r, button));
                bool hover = r.Contains(mx, my);
                int nudge = hover ? (right ? 4 : -4) : 0;
                IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(384, 373, 18, 18),
                    r.X + nudge, r.Y, size, size, hover ? Color.Wheat : Color.White, 4f, false);
                string icon = ModEntry.Instance.Icons.ContainsKey(button.Icon) ? button.Icon : button.Fallback;
                Ui.IconAt(b, icon, r.X + 7 + nudge, r.Y + 7, size - 14);
                if (hover)
                    hoverTip = button.Tip;
                y += size + gap;
            }
        }

        private static string? hoverTip;

        /// <summary>The hovered button's name, drawn after the whole menu. Returns whether one was drawn.</summary>
        public static bool DrawTip(SpriteBatch b)
        {
            if (hoverTip == null)
                return false;
            IClickableMenu.drawHoverText(b, Tr.T(hoverTip), Game1.smallFont);
            return true;
        }

        /// <summary>A click on one of the buttons: runs it and says so.</summary>
        public static bool Click(int mx, int my)
        {
            if (Game1.activeClickableMenu is not GameMenu menu || menu.GetCurrentPage() is not InventoryPage ||
                menu.GetChildMenu() != null || menu.GetCurrentPage().GetChildMenu() != null || Game1.player.CursorSlotItem != null)
                return false;
            foreach (var (bounds, button) in laidOut)
            {
                if (bounds.Contains(mx, my))
                {
                    button.Open();
                    return true;
                }
            }
            return false;
        }

        public static void Clear()
        {
            laidOut.Clear();
            hoverTip = null;
        }
    }
}
