using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Inventories;
using StardewValley.Menus;
using StardewValley.Objects;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Mouse helpers with no page of their own (rows are placed by <see cref="MenuLayout"/>): work a box you drag, sweep items between
    /// chest and backpack, and pick what the sewing machine makes. All off by default.</summary>
    internal sealed partial class HandyModule : FeatureModule
    {
        public override string Id => "handy";
        public override string Name => "Handy";
        public override string Icon => "toolbox";
        public override bool HasPage => false;

        private const string SweepKey = "chests.sweep";
        internal const string WheelKey = "chests.wheel";
        private const string TailorKey = "tailor.pick";

        private static string IconOr(string wanted, string fallback) => Mod.Icons.ContainsKey(wanted) ? wanted : fallback;

        public override void Patch(Harmony harmony)
        {
            this.TryPatch(TailorKey, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(TailoringMenu), nameof(TailoringMenu.CraftItem)), postfix: new HarmonyMethod(typeof(HandyModule), nameof(Craft_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(TailoringMenu), nameof(TailoringMenu.IsMultipleResultCraft)), postfix: new HarmonyMethod(typeof(HandyModule), nameof(Multiple_Postfix)));
                Mod.Helper.Events.Display.RenderedActiveMenu += (_, e) => Guard(this, TailorKey, () => DrawTailor(e.SpriteBatch));
            });
            this.TryPatch(SweepKey, () => Mod.Helper.Events.Display.RenderedActiveMenu += (_, e) => Guard(this, SweepKey, () => DrawSweep(e.SpriteBatch)));
            this.TryPatch(WheelKey, () => Mod.Helper.Events.Input.MouseWheelScrolled += (_, e) => Guard(this, WheelKey, () => WheelMove(e.Delta)));
            Mod.Helper.Events.Input.ButtonPressed += (_, e) => MenuClicked(e);
            this.TryPatch("player.prestige", () => PlayerLife.PatchPrestige(harmony));
        }

        public override void Update(uint ticks)
        {
            UpdateDrag(ticks);
            if (sweeping)
                UpdateSweep();
            if (ticks % 60 == 31)
                PlayerLife.UpdateProfessions();
        }

        /// <summary>Clicks in a menu; the other hook only runs while you walk around.</summary>
        private static void MenuClicked(ButtonPressedEventArgs e)
        {
            if (Mod.Helper.Input.IsSuppressed(e.Button) || !Context.IsWorldReady)
                return;
            if (Game1.activeClickableMenu is TailoringMenu tailor)
            {
                if (e.Button is SButton.MouseLeft or SButton.ControllerA)
                    TailorClicked(tailor, e.Button);
            }
            else if (e.Button == SButton.MouseLeft && On(SweepKey) && ShiftHeld && Game1.activeClickableMenu is ItemGrabMenu menu
                && StartSweep(menu, Game1.getMouseX(ui_scale: true), Game1.getMouseY(ui_scale: true)))
                Mod.Helper.Input.Suppress(e.Button);
        }

        public override void ButtonPressed(ButtonPressedEventArgs e)
        {
            if (!Mod.Helper.Input.IsSuppressed(e.Button))
                DragPressed(e);
        }

        public override void RenderedWorld(SpriteBatch b) => DrawDrag(b);

        /************ sweeping items ************/

        private static readonly PerScreen<bool> screenSweeping = new();
        private static bool sweeping { get => screenSweeping.Value; set => screenSweeping.Value = value; }
        private static readonly PerScreen<bool> screenSweepFromChest = new();
        private static bool sweepFromChest { get => screenSweepFromChest.Value; set => screenSweepFromChest.Value = value; }
        private static readonly PerScreen<List<Item>> screenMarked = new(() => new List<Item>());
        private static List<Item> marked => screenMarked.Value;

        internal static bool ShiftHeld => Game1.input.GetKeyboardState() is var keys && (keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift));

        /// <summary>The open menu is a storage chest and nothing is being carried.</summary>
        private static Chest? OpenChest(IClickableMenu? menu)
            => menu is ItemGrabMenu { sourceItem: Chest chest, heldItem: null, ItemsToGrabMenu: not null, inventory: not null } && PlayerExtrasModule.IsStorage(chest) ? chest : null;

        private static Item? ItemAt(ItemGrabMenu menu, int x, int y, out bool inChest)
        {
            inChest = true;
            if (menu.ItemsToGrabMenu.getItemAt(x, y) is { } item)
                return item;
            inChest = false;
            return menu.inventory.getItemAt(x, y) is { } own && menu.inventory.highlightMethod(own) && !ItemsModule.ItemLocked(own) ? own : null;
        }

        internal static bool StartSweep(ItemGrabMenu menu, int x, int y)
        {
            if (OpenChest(menu) == null || ItemAt(menu, x, y, out bool inChest) is not { } item)
                return false;
            sweeping = true;
            sweepFromChest = inChest;
            marked.Clear();
            marked.Add(item);
            return true;
        }

        private static void UpdateSweep()
        {
            if (Game1.activeClickableMenu is not ItemGrabMenu menu || OpenChest(menu) is not { } chest)
            {
                sweeping = false;
                marked.Clear();
                return;
            }
            SweepOver(menu, Game1.getMouseX(ui_scale: true), Game1.getMouseY(ui_scale: true));
            if (!ButtonHeld)
                FinishSweep(chest);
        }

        internal static void SweepOver(ItemGrabMenu menu, int x, int y)
        {
            if (sweeping && ItemAt(menu, x, y, out bool inChest) is { } item && inChest == sweepFromChest && !marked.Any(m => ReferenceEquals(m, item)))
                marked.Add(item);
        }

        /// <summary>The button is up: everything you went over changes sides; what doesn't fit stays.</summary>
        internal static void FinishSweep(Chest chest)
        {
            sweeping = false;
            bool any = false, full = false;
            foreach (var item in marked)
            {
                any |= MoveOver(chest, item, item.Stack, sweepFromChest, out bool all);
                full |= !all;
            }
            marked.Clear();
            Game1.playSound(any ? "coin" : "cancel");
            if (full)
                Game1.showRedMessage(Tr.T(sweepFromChest ? "Your bag is full." : "The chest is full."));
        }

        /// <summary>Move up to <paramref name="count"/> of a stack to the other side.</summary>
        private static bool MoveOver(Chest chest, Item item, int count, bool fromChest, out bool all)
        {
            all = true;
            var side = fromChest ? chest.GetItemsForPlayer() : Game1.player.Items;
            int at = -1;
            for (int i = 0; i < side.Count && at < 0; i++)
                if (ReferenceEquals(side[i], item))
                    at = i;
            if (at < 0)
                return false;
            count = Math.Min(count, item.Stack);
            Item part = item;
            if (count < item.Stack)
            {
                part = item.getOne();
                part.Stack = count;
            }
            if (ReferenceEquals(part, item))
                side[at] = null; // or it could merge with itself
            Item? left = fromChest ? Game1.player.addItemToInventory(part) : chest.addItem(part);
            int moved = count - (left?.Stack ?? 0);
            if (ReferenceEquals(part, item))
                side[at] = left;
            else
                item.Stack -= moved;
            if (fromChest)
                chest.clearNulls();
            all = moved == count;
            return moved > 0;
        }

        private static void DrawSweep(SpriteBatch b)
        {
            if (marked.Count == 0 || Game1.activeClickableMenu is not ItemGrabMenu menu)
                return;
            var grid = sweepFromChest ? menu.ItemsToGrabMenu : menu.inventory;
            foreach (var slot in grid.inventory)
                if (grid.getItemAt(slot.bounds.Center.X, slot.bounds.Center.Y) is { } item && marked.Any(m => ReferenceEquals(m, item)))
                    Ui.Fill(b, slot.bounds, Color.LimeGreen * 0.4f);
            menu.drawMouse(b);
        }

        /************ the wheel ************/

        /// <summary>Shift + wheel over an item: down sends one to the other side, up brings one back.</summary>
        internal static bool WheelMove(int delta)
        {
            if (!On(WheelKey) || !ShiftHeld || delta == 0)
                return false;
            return WheelOver(Game1.getMouseX(ui_scale: true), Game1.getMouseY(ui_scale: true), delta < 0);
        }

        internal static bool WheelOver(int x, int y, bool away)
        {
            if (Game1.activeClickableMenu is not ItemGrabMenu menu || OpenChest(menu) is not { } chest || ItemAt(menu, x, y, out bool inChest) is not { } item)
                return false;
            if (!away)
            {
                var other = inChest ? Game1.player.Items : chest.GetItemsForPlayer();
                item = other.FirstOrDefault(i => i != null && i.canStackWith(item) && !ItemsModule.ItemLocked(i))!;
                if (item == null)
                    return false;
                inChest = !inChest;
            }
            bool moved = MoveOver(chest, item, 1, inChest, out _);
            Game1.playSound(moved ? "smallSelect" : "cancel");
            return moved;
        }

        /************ sewing ************/

        private static readonly PerScreen<int> screenTailorPick = new();
        private static int tailorPick { get => screenTailorPick.Value; set => screenTailorPick.Value = value; }
        private static readonly PerScreen<string> screenTailorFor = new(() => "");
        private static string tailorFor { get => screenTailorFor.Value; set => screenTailorFor.Value = value; }
        private static readonly PerScreen<List<(Rectangle Box, Item Item)>> screenTailorSlots = new(() => new List<(Rectangle Box, Item Item)>());
        private static List<(Rectangle Box, Item Item)> tailorSlots => screenTailorSlots.Value;
        private static readonly System.Reflection.MethodInfo? validateCraft = AccessTools.Method(typeof(TailoringMenu), "_ValidateCraft");

        /// <summary>What this recipe can turn into, when the game would pick one at random.</summary>
        private static List<string>? Results(TailoringMenu menu, Item? left, Item? right)
        {
            if (left == null || right == null || left is Clothing { dyeable.Value: true } && TailoringMenu.GetDyeColor(right) != null)
                return null;
            var recipe = menu.GetRecipeForItems(left, right);
            return recipe?.CraftedItemIds is { Count: > 1 } ids && (recipe.CraftedItemIdFeminine == null || Game1.player.IsMale) ? ids : null;
        }

        private static int PickFor(List<string> ids)
        {
            string key = string.Join(",", ids);
            if (key != tailorFor)
            {
                tailorFor = key;
                tailorPick = 0;
            }
            return Math.Clamp(tailorPick, 0, ids.Count - 1);
        }

        private static Item MakeResult(TailoringMenu menu, string id, Item left, Item right)
        {
            var item = ItemRegistry.Create(TailoringMenu.ConvertLegacyItemId(id));
            if (item is Clothing clothing)
                menu.DyeItems(clothing, right, 1f);
            if (item is SObject obj && (left is SObject { questItem.Value: true } || right is SObject { questItem.Value: true }))
                obj.questItem.Value = true;
            return item;
        }

        private static void Craft_Postfix(TailoringMenu __instance, Item left_item, Item right_item, ref Item __result)
        {
            if (__result == null || !On(TailorKey) || ReferenceEquals(__result, left_item) || Results(__instance, left_item, right_item) is not { } ids)
                return;
            __result = MakeResult(__instance, ids[PickFor(ids)], left_item, right_item);
        }

        /// <summary>The result is known now, so the game can show it instead of a question mark.</summary>
        private static void Multiple_Postfix(ref bool __result)
        {
            if (On(TailorKey))
                __result = false;
        }

        private static void TailorClicked(TailoringMenu menu, SButton button)
        {
            if (!On(TailorKey) || menu.IsBusy())
                return;
            int x = Game1.getMouseX(ui_scale: true), y = Game1.getMouseY(ui_scale: true);
            int at = tailorSlots.FindIndex(s => s.Box.Contains(x, y));
            if (at < 0)
                return;
            Mod.Helper.Input.Suppress(button);
            PickTailor(menu, at);
        }

        internal static void PickTailor(TailoringMenu menu, int at)
        {
            tailorPick = at;
            validateCraft?.Invoke(menu, null);
            Game1.playSound("smallSelect");
        }

        private static readonly PerScreen<string> screenSlotsFor = new(() => "");
        private static string slotsFor { get => screenSlotsFor.Value; set => screenSlotsFor.Value = value; }

        private static void DrawTailor(SpriteBatch b)
        {
            if (!On(TailorKey) || Game1.activeClickableMenu is not TailoringMenu menu
                || Results(menu, menu.leftIngredientSpot.item, menu.rightIngredientSpot.item) is not { } ids)
            {
                tailorSlots.Clear();
                slotsFor = "";
                return;
            }
            int pick = PickFor(ids);
            const int cell = 72;
            int rows = Math.Max(1, Math.Min(ids.Count, (Game1.uiViewport.Height - 120) / cell));
            int columns = (ids.Count + rows - 1) / rows;
            if (columns == 1 && ids.Count > 7)
                (rows, columns) = ((ids.Count + 1) / 2, 2);
            var box = new Rectangle(0, 0, columns * cell + 40, rows * cell + 40);
            box.X = Math.Min(menu.xPositionOnScreen + menu.width + 8, Game1.uiViewport.Width - box.Width - 4);
            box.Y = Math.Clamp(menu.yPositionOnScreen + 64, 4, Math.Max(4, Game1.uiViewport.Height - box.Height - 4));
            string key = $"{tailorFor}/{menu.rightIngredientSpot.item.QualifiedItemId}/{box}";
            if (key != slotsFor)
            {
                slotsFor = key;
                tailorSlots.Clear();
                for (int i = 0; i < ids.Count; i++)
                    tailorSlots.Add((new Rectangle(box.X + 20 + i / rows * cell, box.Y + 20 + i % rows * cell, cell - 4, cell - 4),
                        MakeResult(menu, ids[i], menu.leftIngredientSpot.item, menu.rightIngredientSpot.item)));
            }
            IClickableMenu.drawTextureBox(b, box.X, box.Y, box.Width, box.Height, Color.White);
            int x = Game1.getMouseX(ui_scale: true), y = Game1.getMouseY(ui_scale: true);
            string tip = "";
            for (int i = 0; i < tailorSlots.Count; i++)
            {
                var (slot, item) = tailorSlots[i];
                bool hover = slot.Contains(x, y);
                if (i == pick)
                    Ui.Fill(b, slot, Color.LimeGreen * 0.45f);
                else if (hover)
                    Ui.Fill(b, slot, Ui.Highlight * 0.35f);
                item.drawInMenu(b, new Vector2(slot.X + 2, slot.Y + 2), hover ? 1.05f : 1f, 1f, 0.9f, StackDrawType.Hide);
                if (hover)
                    tip = item.DisplayName;
            }
            if (tip.Length > 0)
                IClickableMenu.drawHoverText(b, tip, Game1.smallFont);
            menu.drawMouse(b);
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            foreach (var row in this.DragRows())
                yield return row;
            yield return Toggle(SweepKey, "Sweep items over", "In an open chest, hold Shift and drag over items: everything you pass turns green, and moves to the other side when you let go. Works from the chest to your bag and back.",
                "chest inventory drag shift mouse transfer move many sweep", icon: "chestsweep", available: () => this.IsPatched(SweepKey));
            yield return Toggle(WheelKey, "Wheel moves one", "In an open chest, hold Shift and turn the mouse wheel over an item: down sends one to the other side, up brings one back.",
                "chest inventory wheel scroll shift mouse transfer one split", icon: "chestwheel", available: () => this.IsPatched(WheelKey));
            yield return Toggle(TailorKey, "Choose what you sew", "When a fabric and an item can become several clothes, the sewing machine shows them all next to its window and makes the one you click. Off, it picks one at random.",
                "tailor sewing machine clothes shirt cloth random choose result", icon: IconOr("tailorpick", "player"), available: () => this.IsPatched(TailorKey));
        }
    }
}
