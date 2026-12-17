using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>A "Stash to nearby chests" button on the inventory page, under the sort button (like Convenient Inventory's quick stack).</summary>
    internal sealed partial class PlayerExtrasModule
    {
        private const string StashButtonKey = "tools.stashbutton";

        private static Rectangle stashButton = Rectangle.Empty;

        private static bool StashButtonOn => Val(StashButtonKey, 1) != 0;

        public override void Patch(HarmonyLib.Harmony harmony)
        {
            Mod.Helper.Events.Display.RenderedActiveMenu += (_, e) =>
            {
                stashButton = Rectangle.Empty;
                if (!Context.IsWorldReady || !StashButtonOn || Game1.activeClickableMenu is not GameMenu menu || menu.GetCurrentPage() is not InventoryPage page || page.organizeButton == null)
                    return;
                try
                {
                    DrawStashButton(e.SpriteBatch, page);
                }
                catch (Exception ex)
                {
                    Monitor.LogOnce($"Stash button hit an error: {ex}", LogLevel.Warn);
                }
            };
            Mod.Helper.Events.Input.ButtonPressed += (_, e) =>
            {
                if (stashButton == Rectangle.Empty || (e.Button != SButton.MouseLeft && e.Button != SButton.ControllerA))
                    return;
                if (!stashButton.Contains(Game1.getMouseX(ui_scale: true), Game1.getMouseY(ui_scale: true)))
                    return;
                if (Game1.player.CursorSlotItem != null)
                    return; // holding an item: let the click do what it normally does
                Mod.Helper.Input.Suppress(e.Button);
                StashNearby();
            };
        }

        private static void DrawStashButton(SpriteBatch b, InventoryPage page)
        {
            var sort = page.organizeButton.bounds;
            stashButton = new Rectangle(sort.X, sort.Bottom + 16, 64, 64);
            int mx = Game1.getMouseX(ui_scale: true), my = Game1.getMouseY(ui_scale: true);
            bool hover = stashButton.Contains(mx, my);
            var box = hover ? new Rectangle(stashButton.X - 2, stashButton.Y - 2, 68, 68) : stashButton;
            Ui.IconAt(b, "stashbutton", box.X, box.Y, box.Width);
            if (hover)
            {
                int radius = Math.Clamp(Val(StashRadiusKey, 5), 1, 15);
                IClickableMenu.drawHoverText(b, Game1.parseText($"{Tr.T("Items go into chests within")} {radius} {Tr.T("tiles that already hold the same item. Your toolbar row stays.")}", Game1.smallFont, 360), Game1.smallFont, boldTitleText: Tr.T("Stash to nearby chests"));
            }
            page.drawMouse(b); // keep the cursor above the button
        }
    }
}
