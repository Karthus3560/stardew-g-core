using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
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
            this.PatchBigChests(harmony);
            this.HookChestSwitch();
            Mod.Helper.Events.Display.RenderingActiveMenu += (_, _) => stashButton = Rectangle.Empty;
            // drawn with the backpack slots, so tooltips and the held item go above it
            SideOverlay.AfterGrid += (b, grid) =>
            {
                if (Context.IsWorldReady && StashButtonOn && Game1.activeClickableMenu is GameMenu menu && menu.GetCurrentPage() is InventoryPage page
                    && page.organizeButton != null && ReferenceEquals(page.inventory, grid))
                    DrawStashButton(b, page);
            };
            Mod.Helper.Events.Display.RenderedActiveMenu += (_, e) =>
            {
                if (stashButton == Rectangle.Empty || !StashButtonHovered)
                    return;
                DrawStashTip(e.SpriteBatch);
                Game1.activeClickableMenu?.drawMouse(e.SpriteBatch);
            };
            // runs after other mods: a click one of them already used (say, on its own list above our button) isn't ours
            Mod.Helper.Events.Input.ButtonPressed += [EventPriority(EventPriority.Low)] (_, e) =>
            {
                if (Mod.Helper.Input.IsSuppressed(e.Button))
                    return;
                if (Game1.activeClickableMenu is not GameMenu current || current.GetCurrentPage() is not InventoryPage || current.GetChildMenu() != null || current.GetCurrentPage().GetChildMenu() != null) return;
                if (stashButton == Rectangle.Empty || (e.Button != SButton.MouseLeft && e.Button != SButton.ControllerA))
                    return;
                if (!StashButtonHovered)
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
            bool panel = ExtraRings.PanelOn(page);
            stashButton = panel ? ExtraRings.Shortcut(page, 5) : new Rectangle(sort.X, sort.Bottom + 16, 64, 64);
            if (panel)
            {
                IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(384, 373, 18, 18),
                    stashButton.X, stashButton.Y, 56, 56, StashButtonHovered ? Color.Wheat : Color.White, 3f, false);
                Ui.IconAt(b, "stashbutton", stashButton.X + 6, stashButton.Y + 6, 44);
                return;
            }
            var box = StashButtonHovered ? new Rectangle(stashButton.X - 2, stashButton.Y - 2, 68, 68) : stashButton;
            Ui.IconAt(b, "stashbutton", box.X, box.Y, box.Width);
        }

        private static bool StashButtonHovered => stashButton.Contains(Game1.getMouseX(ui_scale: true), Game1.getMouseY(ui_scale: true));

        private static void DrawStashTip(SpriteBatch b)
        {
            int radius = Math.Clamp(Val(StashRadiusKey, 5), 1, 15);
            IClickableMenu.drawHoverText(b, Game1.parseText($"{Tr.T("Items go into chests within")} {radius} {Tr.T("tiles that already hold the same item. Your toolbar row stays.")}", Game1.smallFont, 360), Game1.smallFont, boldTitleText: Tr.T("Stash to nearby chests"));
        }
    }
}
