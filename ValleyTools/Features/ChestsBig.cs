using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Inventories;
using StardewValley.Menus;
using StardewValley.Objects;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// Chests and fridges without a size limit. The items stay in the chest's own list, which the game saves whole, so without G-Core
    /// nothing is lost: the game shows the first page and the rest moves up as you take items out.
    /// </summary>
    internal sealed partial class PlayerExtrasModule
    {
        private const string BigChestsKey = "chests.unlimited";

        private static readonly string[] slotNames = Enumerable.Range(0, 140).Select(i => i.ToString()).ToArray();
        private static readonly PerScreen<InventoryMenu?> screenBigGrid = new();
        private static InventoryMenu? bigGrid { get => screenBigGrid.Value; set => screenBigGrid.Value = value; }
        private static readonly PerScreen<object?> screenBigItems = new();
        private static object? bigItems { get => screenBigItems.Value; set => screenBigItems.Value = value; }
        private static readonly PerScreen<int> screenBigOffset = new();
        private static int bigOffset { get => screenBigOffset.Value; set => screenBigOffset.Value = value; }
        private static readonly PerScreen<Rectangle> screenBigUp = new();
        private static Rectangle bigUp { get => screenBigUp.Value; set => screenBigUp.Value = value; }
        private static readonly PerScreen<Rectangle> screenBigDown = new();
        private static Rectangle bigDown { get => screenBigDown.Value; set => screenBigDown.Value = value; }

        /// <summary>Another storage mod already does this.</summary>
        private static bool OtherStorageMod
            => Mod.Helper.ModRegistry.IsLoaded("furyx639.BetterChests") || Mod.Helper.ModRegistry.IsLoaded("furyx639.UnlimitedStorage");

        internal static bool IsBig(Chest chest) => On(BigChestsKey) && IsStorage(chest) && !OtherStorageMod && IsPlaced(chest);

        /// <summary>Standing somewhere, a fridge or a Junimo chest. A chest that only exists in another mod's code (what G Squad's helpers carry) keeps its limit.</summary>
        private static bool IsPlaced(Chest chest)
            => chest.Location != null || chest.TileLocation != Vector2.Zero || chest.fridge.Value || chest.SpecialChestType == Chest.SpecialChestTypes.JunimoChest;

        private void PatchBigChests(Harmony harmony)
        {
            this.TryPatch(BigChestsKey, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(Chest), nameof(Chest.addItem)),
                    postfix: new HarmonyMethod(typeof(PlayerExtrasModule), nameof(ChestAdd_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(ItemGrabMenu), nameof(ItemGrabMenu.FillOutStacks)),
                    prefix: new HarmonyMethod(typeof(PlayerExtrasModule), nameof(FillStacks_Prefix)),
                    finalizer: new HarmonyMethod(typeof(PlayerExtrasModule), nameof(FillStacks_Finalizer)));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(InventoryMenu), nameof(InventoryMenu.draw), new[] { typeof(SpriteBatch), typeof(int), typeof(int), typeof(int) }),
                    prefix: new HarmonyMethod(typeof(PlayerExtrasModule), nameof(GridDraw_Prefix)) { priority = Priority.First },
                    finalizer: new HarmonyMethod(typeof(PlayerExtrasModule), nameof(GridDraw_Finalizer)));
            });
            Mod.Helper.Events.Display.RenderingActiveMenu += (_, _) => SyncBigGrid();
            Mod.Helper.Events.Display.RenderedActiveMenu += (_, e) => DrawBigArrows(e.SpriteBatch);
            Mod.Helper.Events.Input.MouseWheelScrolled += (_, e) =>
            {
                if (On(HandyModule.WheelKey) && HandyModule.ShiftHeld)
                    return; // moves items instead
                if (SyncBigGrid() && GridArea(bigGrid!).Contains(Game1.getMouseX(ui_scale: true), Game1.getMouseY(ui_scale: true)))
                    ScrollBig(e.Delta > 0 ? -1 : 1);
            };
            Mod.Helper.Events.Input.ButtonPressed += (_, e) =>
            {
                if (e.Button is not (SButton.MouseLeft or SButton.ControllerA) || Mod.Helper.Input.IsSuppressed(e.Button) || !SyncBigGrid())
                    return;
                int x = Game1.getMouseX(ui_scale: true), y = Game1.getMouseY(ui_scale: true);
                int step = bigUp.Contains(x, y) ? -1 : bigDown.Contains(x, y) ? 1 : 0;
                if (step == 0)
                    return;
                Mod.Helper.Input.Suppress(e.Button);
                ScrollBig(step);
            };
        }

        /************ room for more ************/

        /// <summary>The game hands the item back when the chest is full: put it at the end of the chest's list instead.</summary>
        private static void ChestAdd_Postfix(Chest __instance, ref Item __result)
        {
            if (__result == null || !IsBig(__instance))
                return;
            __instance.GetItemsForPlayer().Add(__result);
            __result = null!;
        }

        private static void FillStacks_Prefix(ItemGrabMenu __instance, out int __state)
        {
            __state = -1;
            if (__instance.ItemsToGrabMenu == null || __instance.sourceItem is not Chest chest || !IsBig(chest))
                return;
            __state = __instance.ItemsToGrabMenu.capacity;
            __instance.ItemsToGrabMenu.capacity = int.MaxValue;
        }

        private static void FillStacks_Finalizer(ItemGrabMenu __instance, int __state)
        {
            if (__state >= 0)
                __instance.ItemsToGrabMenu.capacity = __state;
        }

        /************ scrolling ************/

        private static int Columns(InventoryMenu grid) => Math.Max(1, grid.capacity / Math.Max(1, grid.rows));

        private static Rectangle GridArea(InventoryMenu grid)
        {
            if (grid.inventory.Count == 0)
                return Rectangle.Empty;
            return Rectangle.Union(grid.inventory[0].bounds, grid.inventory[^1].bounds);
        }

        private static int MaxOffset(InventoryMenu grid)
        {
            int columns = Columns(grid);
            return Math.Max(0, (grid.actualInventory.Count + columns - 1) / columns * columns - grid.capacity);
        }

        /// <summary>Find the open chest's grid and point its slots at the page you scrolled to. False if no chest is open.</summary>
        private static bool SyncBigGrid()
        {
            if (Game1.activeClickableMenu is not ItemGrabMenu { ItemsToGrabMenu: { } grid, sourceItem: Chest chest } || !IsBig(chest))
            {
                if (bigGrid != null && bigOffset > 0)
                    SetOffset(bigGrid, 0);
                bigGrid = null;
                bigUp = bigDown = Rectangle.Empty;
                if (Game1.activeClickableMenu is not ItemGrabMenu)
                    bigItems = null;
                return false;
            }
            if (!ReferenceEquals(bigItems, grid.actualInventory))
            {
                bigItems = grid.actualInventory;
                bigOffset = 0;
            }
            int offset = Math.Clamp(bigOffset, 0, MaxOffset(grid));
            if (!ReferenceEquals(grid, bigGrid) || offset != bigOffset)
            {
                bigGrid = grid; // the game makes a new menu for every item you take
                SetOffset(grid, offset);
            }
            return true;
        }

        /// <summary>A slot's name is the number of the item it holds, so this is all a click needs.</summary>
        private static void SetOffset(InventoryMenu grid, int offset)
        {
            bigOffset = offset;
            for (int i = 0; i < grid.inventory.Count; i++)
                grid.inventory[i].name = (offset + i).ToString();
        }

        private static void ScrollBig(int rows)
        {
            var grid = bigGrid!;
            int offset = Math.Clamp(bigOffset + rows * Columns(grid), 0, MaxOffset(grid));
            if (offset == bigOffset)
                return;
            SetOffset(grid, offset);
            Game1.playSound("shiny4");
        }

        /// <summary>The game draws items by position: hand it only the page you scrolled to while it draws.</summary>
        private static void GridDraw_Prefix(InventoryMenu __instance, out IList<Item>? __state)
        {
            __state = null;
            if (bigOffset <= 0 || !ReferenceEquals(__instance, bigGrid))
                return;
            var items = __instance.actualInventory;
            var page = new List<Item>(__instance.capacity);
            for (int i = 0; i < __instance.capacity; i++)
                page.Add(bigOffset + i < items.Count ? items[bigOffset + i] : null!);
            __state = items;
            __instance.actualInventory = page;
            for (int i = 0; i < __instance.inventory.Count && i < slotNames.Length; i++)
                __instance.inventory[i].name = slotNames[i];
        }

        private static void GridDraw_Finalizer(InventoryMenu __instance, IList<Item>? __state)
        {
            if (__state == null)
                return;
            __instance.actualInventory = __state;
            SetOffset(__instance, bigOffset);
        }

        private static void DrawBigArrows(SpriteBatch b)
        {
            bigUp = bigDown = Rectangle.Empty;
            if (!SyncBigGrid())
                return;
            var grid = bigGrid!;
            int max = MaxOffset(grid);
            if (max == 0)
                return;
            var area = GridArea(grid);
            var up = new Rectangle(area.Right + 6, area.Y, 33, 36);
            var down = new Rectangle(up.X, area.Bottom - 36, 33, 36);
            Ui.Sprite(b, Ui.ScrollUp, up.X, up.Y, 3f, bigOffset > 0 ? Color.White : Color.White * 0.4f);
            Ui.Sprite(b, Ui.ScrollDown, down.X, down.Y, 3f, bigOffset < max ? Color.White : Color.White * 0.4f);
            int track = down.Y - up.Bottom - 38;
            if (track > 0)
                Ui.Sprite(b, Ui.ScrollThumb, up.X + 7, up.Bottom + 4 + track * bigOffset / max, 3f);
            bigUp = up;
            bigDown = down;
            Game1.activeClickableMenu?.drawMouse(b);
        }
    }
}
