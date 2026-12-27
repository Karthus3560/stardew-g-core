using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// Finding your way in a big backpack: a scroll bar, search, locked slots, bookmarked rows and moving many items at once.
    /// The rows under the toolbar turn like a wheel and the items really move, so every menu of the game and of other mods keeps working.
    /// Locks and bookmarks turn along with their row.
    /// </summary>
    internal sealed partial class ItemsModule
    {
        internal const string KeyPackTools = "items.packtools";
        private const string PatchView = "items.patch.packview";
        private const string MarksKey = "K4rthus.StardewGCore/PackMarks";
        private const int Row = 12;

        private enum PackMode { None, Lock, Select }

        /// <summary>What the player marked in the backpack, kept in the save.</summary>
        private sealed class PackMarks
        {
            public string Text = "";
            /// <summary>How many rows the rows under the toolbar are turned, and for how many rows that counts.</summary>
            public int Turn, Rows;
            public HashSet<int> Locks = new();
            /// <summary>The first slot of each bookmarked row.</summary>
            public HashSet<int> Pages = new();
        }

        private sealed class PackView
        {
            public PackMarks Marks = new();
            public PackMode Mode;
            public readonly HashSet<Item> Chosen = new(ReferenceEqualityComparer.Instance);
            public TextBox? Search;
            public bool Searching;
            public Rectangle Track, SearchBox;
            public bool Dragging, Painting, PaintOn;
            public readonly List<(Rectangle Box, string Id)> Buttons = new();
            public Rectangle Up, Down;
        }

        private static readonly PerScreen<PackView> packView = new(() => new PackView());
        private static PackView View => packView.Value;
        private static Rectangle arrowUp { get => View.Up; set => View.Up = value; }
        private static Rectangle arrowDown { get => View.Down; set => View.Down = value; }
        internal static bool PackToolsOn => Val(KeyPackTools, 1) != 0;

        /************ what is marked ************/

        private static PackMarks Marks(Farmer player)
        {
            player.modData.TryGetValue(MarksKey, out string? text);
            text ??= "";
            var marks = View.Marks;
            if (marks.Text == text)
                return marks;
            marks = new PackMarks { Text = text };
            var parts = text.Split(';');
            if (parts.Length == 4 && int.TryParse(parts[0], out marks.Turn) && int.TryParse(parts[1], out marks.Rows))
            {
                marks.Locks = Numbers(parts[2]);
                marks.Pages = Numbers(parts[3]);
            }
            return View.Marks = marks;
        }

        private static HashSet<int> Numbers(string text)
            => text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => int.TryParse(t, out int n) ? n : -1).Where(n => n >= 0).ToHashSet();

        private static void Keep(Farmer player, PackMarks marks)
        {
            marks.Text = $"{marks.Turn};{marks.Rows};{string.Join(",", marks.Locks.OrderBy(n => n))};{string.Join(",", marks.Pages.OrderBy(n => n))}";
            if (marks.Turn == 0 && marks.Locks.Count == 0 && marks.Pages.Count == 0)
            {
                marks.Text = "";
                player.modData.Remove(MarksKey);
            }
            else
                player.modData[MarksKey] = marks.Text;
            View.Marks = marks;
        }

        /// <summary>A slot the player locked: it isn't stashed, sorted or moved along with others.</summary>
        internal static bool SlotLocked(Farmer player, int slot) => PackToolsOn && player.IsLocalPlayer && Marks(player).Locks.Contains(slot);

        /// <summary>This very item sits in a locked slot of the player's backpack.</summary>
        internal static bool ItemLocked(Item item)
        {
            var player = Game1.player;
            return PackToolsOn && Marks(player).Locks.Any(slot => slot < player.Items.Count && ReferenceEquals(player.Items[slot], item));
        }

        /// <summary>The number of rows under the toolbar.</summary>
        private static int RestRows(Farmer player) => Math.Min(player.Items.Count, player.MaxItems) / Row - 1;

        private static int TurnNow(Farmer player)
        {
            var marks = Marks(player);
            int rows = RestRows(player);
            return marks.Rows == rows && rows > 0 ? (marks.Turn % rows + rows) % rows : 0;
        }

        /// <summary>Turn the rows under the toolbar by this many rows; the toolbar stays.</summary>
        private static void TurnRows(Farmer player, int by)
        {
            int rows = RestRows(player);
            if (rows < 2)
                return;
            by = (by % rows + rows) % rows;
            if (by == 0)
                return;
            int turn = (TurnNow(player) + by) % rows;
            var items = player.Items;
            int count = rows * Row;
            var rest = new Item?[count];
            for (int i = 0; i < count; i++)
            {
                rest[i] = items[Row + i];
                items[Row + i] = null; // out of its old slot first: in multiplayer the game complains about an item in two places
            }
            for (int i = 0; i < count; i++)
                items[Row + i] = rest[(i + by * Row) % count];
            int To(int slot) => slot < Row || slot >= Row + count ? slot : Row + (slot - Row - by * Row + count) % count;
            var marks = Marks(player);
            Keep(player, new PackMarks { Turn = turn, Rows = rows, Locks = marks.Locks.Select(To).ToHashSet(), Pages = marks.Pages.Select(To).ToHashSet() });
        }

        /// <summary>Show the rows in their own order again, before the backpack is sorted or changes size.</summary>
        private static void TurnBack(Farmer player)
        {
            if (TurnNow(player) is var turn and > 0)
                TurnRows(player, -turn);
        }

        /************ the game's own buttons ************/

        private void PatchPackView(Harmony harmony)
        {
            this.TryPatch(PatchView, () =>
            {
                harmony.Patch(Require(AccessTools.Method(typeof(ItemGrabMenu), nameof(ItemGrabMenu.organizeItemsInList))),
                    prefix: new HarmonyMethod(typeof(ItemsModule), nameof(Organize_Prefix)) { priority = Priority.First });
                harmony.Patch(Require(AccessTools.Method(typeof(ItemGrabMenu), nameof(ItemGrabMenu.FillOutStacks))),
                    prefix: new HarmonyMethod(typeof(ItemsModule), nameof(FillOut_Prefix)), finalizer: new HarmonyMethod(typeof(ItemsModule), nameof(FillOut_Finalizer)));
                harmony.Patch(Require(AccessTools.Method(typeof(Farmer), nameof(Farmer.shiftToolbar))),
                    prefix: new HarmonyMethod(typeof(ItemsModule), nameof(ShiftToolbar_Prefix)), postfix: new HarmonyMethod(typeof(ItemsModule), nameof(ShiftToolbar_Postfix)));
            });
            SideOverlay.AfterGrid += (b, grid) => Guard(instance, PatchView, () =>
            {
                if (Context.IsWorldReady && ReferenceEquals(PlayerGrid(Game1.activeClickableMenu), grid))
                    DrawPackView(b, grid);
            });
            Mod.Helper.Events.Display.RenderingActiveMenu += (_, _) =>
            {
                View.Buttons.Clear();
                View.Track = View.SearchBox = Rectangle.Empty;
            };
            Mod.Helper.Events.Display.RenderedActiveMenu += (_, e) => Guard(instance, PatchView, () => DrawPackTips(e.SpriteBatch));
            Mod.Helper.Events.Display.MenuChanged += (_, e) =>
            {
                // a chest opens afresh after every item you move: keep the search and the chosen button
                if (e.OldMenu is ItemGrabMenu { sourceItem: { } was } && e.NewMenu is ItemGrabMenu now && ReferenceEquals(was, now.sourceItem))
                    return;
                CloseView();
            };
            Mod.Helper.Events.Input.ButtonPressed += [EventPriority(EventPriority.High)] (_, e) => Guard(instance, PatchView, () => PackKey(e));
            Mod.Helper.Events.Input.MouseWheelScrolled += (_, e) => Guard(instance, PatchView, () => PackWheel(e.Delta));
            Mod.Helper.Events.GameLoop.UpdateTicked += (_, _) => Guard(instance, PatchView, PackTick);
        }

        private static bool Organize_Prefix(IList<Item> items)
        {
            try
            {
                if (!Context.IsWorldReady || !ReferenceEquals(items, Game1.player.Items))
                    return true;
                var player = Game1.player;
                TurnBack(player);
                var locks = PackToolsOn ? Marks(player).Locks.Where(i => i < items.Count && items[i] != null).ToHashSet() : new HashSet<int>();
                if (locks.Count == 0)
                    return true;
                var free = Enumerable.Range(0, items.Count).Where(i => !locks.Contains(i)).ToList();
                var part = free.Select(i => items[i]).ToList();
                ItemGrabMenu.organizeItemsInList(part);
                for (int n = 0; n < free.Count; n++)
                    items[free[n]] = part[n];
                return false;
            }
            catch (Exception ex)
            {
                Monitor.LogOnce($"Sorting around locked slots failed: {ex}", LogLevel.Error);
                return true;
            }
        }

        /// <summary>Locked items step out while the game fills up the stacks in the chest.</summary>
        private static void FillOut_Prefix(ItemGrabMenu __instance, out List<(int Slot, Item Item)>? __state)
        {
            __state = null;
            if (!Context.IsWorldReady || !PackToolsOn || !ReferenceEquals(__instance.inventory?.actualInventory, Game1.player.Items))
                return;
            var items = Game1.player.Items;
            __state = new();
            foreach (int slot in Marks(Game1.player).Locks)
                if (slot < items.Count && items[slot] is { } item)
                    __state.Add((slot, item));
            foreach (var (slot, _) in __state)
                items[slot] = null;
        }

        private static void FillOut_Finalizer(List<(int Slot, Item Item)>? __state)
        {
            if (__state == null)
                return;
            foreach (var (slot, item) in __state)
            {
                var other = Game1.player.Items[slot];
                Game1.player.Items[slot] = item;
                if (other != null)
                    Utility.CollectOrDrop(other);
            }
        }

        /// <summary>The game's key for the next toolbar row turns the whole backpack, toolbar included: the locks go along.</summary>
        private static void ShiftToolbar_Prefix(Farmer __instance, out Item?[]? __state)
            => __state = __instance.IsLocalPlayer && __instance.modData.ContainsKey(MarksKey) ? __instance.Items.ToArray() : null;

        private static void ShiftToolbar_Postfix(Farmer __instance, bool right, Item?[]? __state)
        {
            int count = __instance.Items.Count;
            if (__state == null || count != __state.Length || count <= Row)
                return;
            int by = right ? Row : count - Row;
            bool moved = false;
            for (int i = 0; i < count; i++)
            {
                if (!ReferenceEquals(__instance.Items[i], __state[(i + by) % count]))
                    return; // it did nothing, or something else
                moved |= !ReferenceEquals(__instance.Items[i], __state[i]);
            }
            if (!moved)
                return;
            int To(int slot) => slot >= count ? slot : (slot - by + count) % count;
            var marks = Marks(__instance);
            Keep(__instance, new PackMarks { Locks = marks.Locks.Select(To).ToHashSet(), Pages = marks.Pages.Select(To).Where(s => s >= Row).ToHashSet() });
        }

        /************ drawing ************/

        private static bool ToolsHere => PackToolsOn && Game1.activeClickableMenu is GameMenu { currentTab: 0 } or ItemGrabMenu && PackToolsOn;

        private static int SlotOf(ClickableComponent c) => int.TryParse(c.name, out int n) ? n : -1;

        private static void DrawPackView(SpriteBatch b, InventoryMenu grid)
        {
            var player = Game1.player;
            var view = View;
            if (!ToolsHere)
                return;
            var marks = Marks(player);
            string find = view.Searching ? view.Search?.Text.Trim() ?? "" : "";
            foreach (var c in grid.inventory)
            {
                int slot = SlotOf(c);
                if (slot < 0 || slot >= player.MaxItems)
                    continue;
                var item = slot < player.Items.Count ? player.Items[slot] : null;
                if (find.Length > 0 && !Finds(item, find))
                    Ui.Fill(b, c.bounds, Color.Black * 0.45f);
                else if (item != null && view.Chosen.Contains(item))
                    Ui.Fill(b, c.bounds, Color.LimeGreen * 0.4f);
                if (marks.Locks.Contains(slot))
                    Ui.IconAt(b, "lock", c.bounds.X + 2, c.bounds.Y + 2, 20);
                if (marks.Pages.Contains(slot))
                    Ui.IconAt(b, "star", c.bounds.X - 12, c.bounds.Center.Y - 10, 20);
            }

            // the buttons, left of the backpack from its first row down
            var first = grid.inventory[0].bounds;
            int x = first.X - 46, y = first.Y, side = 40;
            if (Game1.activeClickableMenu is GameMenu open && open.GetCurrentPage() is InventoryPage page && ExtraRings.StripBox(page) is { Width: > 0 } rings && rings.Right > x)
                (x, side) = (rings.Right + 1, Math.Clamp(first.X - rings.Right - 3, 24, 40)); // a narrow screen: beside the box with the rings
            var ids = new List<string> { "search", "lock", "select" };
            if (grid.inventory.Count < player.MaxItems)
                ids.Add("page");
            y -= Math.Clamp(y + 46 * ids.Count - 2 - Game1.uiViewport.Height, 0, 12); // a big chest on a low window
            foreach (string id in ids)
            {
                var box = new Rectangle(x, y, side, side);
                view.Buttons.Add((box, id));
                bool on = id switch { "search" => view.Searching, "lock" => view.Mode == PackMode.Lock, "select" => view.Mode == PackMode.Select, _ => marks.Pages.Contains(Row) };
                bool over = box.Contains(Game1.getMouseX(ui_scale: true), Game1.getMouseY(ui_scale: true));
                IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(384, 373, 18, 18), box.X, box.Y, box.Width, box.Height, on ? Color.LightGreen : over ? Color.Wheat : Color.White, 2f, false);
                Ui.IconAt(b, id switch { "search" => "search", "lock" => "lock", "select" => "packselect", _ => "packpage" }, box.X + side / 7, box.Y + side / 7, side - side / 7 * 2);
                y += 46;
            }
            if (view.Searching && view.Search is { } search)
            {
                view.SearchBox = new Rectangle(first.X, first.Y - 62, 260, 48);
                (search.X, search.Y, search.Width, search.Height) = (view.SearchBox.X, view.SearchBox.Y, view.SearchBox.Width, view.SearchBox.Height);
                search.Draw(b, false);
            }
        }

        private static bool Finds(Item? item, string text)
            => item != null && (item.DisplayName.Contains(text, StringComparison.CurrentCultureIgnoreCase) || item.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
                || (item.getCategoryName() ?? "").Contains(text, StringComparison.CurrentCultureIgnoreCase));

        /// <summary>The bar between the two arrows, with a mark for each bookmarked row.</summary>
        private static void DrawTrack(SpriteBatch b, InventoryMenu grid, Rectangle track)
        {
            var player = Game1.player;
            int rows = RestRows(player), seen = grid.inventory.Count / Row - 1, turn = TurnNow(player);
            View.Track = track;
            Ui.Fill(b, track, Color.SaddleBrown * 0.35f);
            float each = track.Height / (float)Math.Max(1, rows);
            int height = Math.Max(10, (int)(each * seen));
            int top = track.Y + (int)(each * turn);
            Ui.Fill(b, new Rectangle(track.X, top, track.Width, Math.Min(height, track.Bottom - top)), Color.SandyBrown);
            if (top + height > track.Bottom) // past the last row the first ones follow
                Ui.Fill(b, new Rectangle(track.X, track.Y, track.Width, top + height - track.Bottom), Color.SandyBrown);
            foreach (int slot in Marks(player).Pages)
            {
                int row = (slot / Row - 1 + turn) % Math.Max(1, rows);
                Ui.Fill(b, new Rectangle(track.X - 3, track.Y + (int)(each * (row + 0.5f)) - 2, track.Width + 6, 4), Color.Gold);
            }
        }

        private static void DrawPackTips(SpriteBatch b)
        {
            int x = Game1.getMouseX(ui_scale: true), y = Game1.getMouseY(ui_scale: true);
            string? tip = View.Buttons.Where(v => v.Box.Contains(x, y)).Select(v => v.Id).FirstOrDefault() switch
            {
                "search" => "Search your backpack. Everything else turns dark.",
                "lock" => "Lock slots: click the slots to lock or unlock them. Locked slots aren't sorted or stashed. Click here again when you are done.",
                "select" => "Move many items: click or drag over the items, then click a free slot. They all go there. Click here again to stop.",
                "page" => "Bookmark the first row under the toolbar. Bookmarks show on the scroll bar.",
                _ => null,
            };
            if (tip == null)
                return;
            IClickableMenu.drawHoverText(b, Game1.parseText(Tr.T(tip), Game1.smallFont, 420), Game1.smallFont);
            Game1.activeClickableMenu?.drawMouse(b);
        }

        /************ clicks and keys ************/

        private static void CloseView()
        {
            var view = View;
            view.Mode = PackMode.None;
            view.Chosen.Clear();
            view.Dragging = view.Painting = false;
            StopSearch();
        }

        private static void StopSearch()
        {
            var view = View;
            view.Searching = false;
            if (view.Search == null)
                return;
            view.Search.Selected = false;
            if (ReferenceEquals(Game1.keyboardDispatcher.Subscriber, view.Search))
                Game1.keyboardDispatcher.Subscriber = null;
            view.Search = null;
        }

        private static void PackKey(ButtonPressedEventArgs e)
        {
            var view = View;
            var input = Mod.Helper.Input;
            if (!Context.IsWorldReady || Game1.activeClickableMenu == null || input.IsSuppressed(e.Button))
                return;
            if (view.Searching && e.Button.TryGetKeyboard(out var key))
            {
                // letters belong to the search, not to the menu's own keys
                input.Suppress(e.Button);
                if (key is Keys.Escape or Keys.Enter)
                    StopSearch();
                return;
            }
            if (e.Button is not (SButton.MouseLeft or SButton.ControllerA))
                return;
            int x = Game1.getMouseX(ui_scale: true), y = Game1.getMouseY(ui_scale: true);
            var player = Game1.player;
            if (view.Track != Rectangle.Empty && view.Track.Contains(x, y))
            {
                input.Suppress(e.Button);
                view.Dragging = true;
                DragTo(y);
                return;
            }
            string? id = view.Buttons.Where(v => v.Box.Contains(x, y)).Select(v => v.Id).FirstOrDefault();
            if (id != null && player.CursorSlotItem == null)
            {
                input.Suppress(e.Button);
                Game1.playSound("smallSelect");
                PackButton(id);
                return;
            }
            // an item in hand can always be put down
            if (view.Mode == PackMode.None || !ToolsHere || player.CursorSlotItem != null || Game1.activeClickableMenu is ItemGrabMenu { heldItem: not null } || PlayerGrid(Game1.activeClickableMenu) is not { } grid)
                return;
            int slot = SlotAt(grid, x, y);
            if (slot < 0 || slot >= player.MaxItems)
                return;
            input.Suppress(e.Button);
            if (view.Mode == PackMode.Lock)
            {
                var marks = Marks(player);
                view.PaintOn = !marks.Locks.Contains(slot);
            }
            else if (slot >= player.Items.Count || player.Items[slot] is not { } item)
            {
                PlaceChosen(player, slot);
                return;
            }
            else
                view.PaintOn = !view.Chosen.Contains(item);
            view.Painting = true;
            Paint(player, slot);
        }

        internal static void PackButton(string id)
        {
            var view = View;
            var player = Game1.player;
            switch (id)
            {
                case "search":
                    if (view.Searching)
                        StopSearch();
                    else
                    {
                        view.Search = new TextBox(Game1.content.Load<Texture2D>("LooseSprites\\textBox"), null, Game1.smallFont, Game1.textColor) { Selected = true };
                        Game1.keyboardDispatcher.Subscriber = view.Search;
                        view.Searching = true;
                    }
                    break;
                case "lock":
                    view.Chosen.Clear();
                    view.Mode = view.Mode == PackMode.Lock ? PackMode.None : PackMode.Lock;
                    break;
                case "select":
                    view.Chosen.Clear();
                    view.Mode = view.Mode == PackMode.Select ? PackMode.None : PackMode.Select;
                    break;
                case "page":
                    var marks = Marks(player);
                    var pages = marks.Pages.ToHashSet();
                    if (!pages.Remove(Row))
                        pages.Add(Row);
                    Keep(player, new PackMarks { Turn = TurnNow(player), Rows = RestRows(player), Locks = marks.Locks, Pages = pages });
                    break;
            }
        }

        private static int SlotAt(InventoryMenu grid, int x, int y)
            => grid.inventory.FirstOrDefault(c => c.containsPoint(x, y)) is { } c ? SlotOf(c) : -1;

        private static void Paint(Farmer player, int slot)
        {
            var view = View;
            if (view.Mode == PackMode.Lock)
            {
                var marks = Marks(player);
                if (marks.Locks.Contains(slot) == view.PaintOn)
                    return;
                var locks = marks.Locks.ToHashSet();
                if (view.PaintOn)
                    locks.Add(slot);
                else
                    locks.Remove(slot);
                Keep(player, new PackMarks { Turn = TurnNow(player), Rows = RestRows(player), Locks = locks, Pages = marks.Pages });
                Game1.playSound("smallSelect");
            }
            else if (view.Mode == PackMode.Select && slot < player.Items.Count && player.Items[slot] is { } item && !SlotLocked(player, slot)
                && (view.PaintOn ? view.Chosen.Add(item) : view.Chosen.Remove(item)))
                Game1.playSound("smallSelect");
        }

        /// <summary>Put the chosen items into this free slot and the free slots after it. Items only change places inside the backpack.</summary>
        internal static void PlaceChosen(Farmer player, int slot)
        {
            var items = player.Items;
            var from = Enumerable.Range(0, Math.Min(items.Count, player.MaxItems)).Where(i => items[i] != null && View.Chosen.Contains(items[i]) && !SlotLocked(player, i)).ToList();
            if (from.Count == 0)
                return;
            while (items.Count < player.MaxItems)
                items.Add(null);
            var free = Enumerable.Range(slot, player.MaxItems - slot).Where(i => items[i] == null && !SlotLocked(player, i)).Take(from.Count).ToList();
            for (int n = 0; n < free.Count; n++)
            {
                var item = items[from[n]];
                items[from[n]] = null;
                items[free[n]] = item;
            }
            View.Chosen.Clear();
            Game1.playSound("stoneStep");
        }

        private static void DragTo(int y)
        {
            var track = View.Track;
            var player = Game1.player;
            int rows = RestRows(player);
            if (track.Height <= 0 || rows < 2)
                return;
            int seen = (PlayerGrid(Game1.activeClickableMenu)?.inventory.Count ?? 36) / Row - 1;
            int row = Math.Clamp((int)((y - track.Y) * rows / (float)track.Height - seen / 2f + 0.5f), 0, Math.Max(0, rows - seen));
            // a click right on a bookmark shows that row on top
            int turn = TurnNow(player);
            foreach (int slot in Marks(player).Pages)
            {
                int page = (slot / Row - 1 + turn) % rows;
                if (Math.Abs(track.Y + (page + 0.5f) * track.Height / rows - y) <= 3)
                    row = page;
            }
            if (row == turn)
                return;
            TurnRows(player, row - turn);
            Game1.playSound("shiny4");
        }

        private static void PackTick()
        {
            var view = View;
            if ((view.Searching || view.Mode != PackMode.None) && !ToolsHere)
                CloseView(); // another tab: the keys belong to it again
            else if (view.Searching && view.Search is { } search && Game1.textEntry == null && !ReferenceEquals(Game1.keyboardDispatcher.Subscriber, search))
            {
                search.Selected = true;
                Game1.keyboardDispatcher.Subscriber = search;
            }
            if (!view.Dragging && !view.Painting)
                return;
            if (Game1.activeClickableMenu == null || Mouse.GetState().LeftButton != ButtonState.Pressed)
            {
                view.Dragging = view.Painting = false;
                return;
            }
            int x = Game1.getMouseX(ui_scale: true), y = Game1.getMouseY(ui_scale: true);
            if (view.Dragging)
                DragTo(y);
            else if (PlayerGrid(Game1.activeClickableMenu) is { } grid && SlotAt(grid, x, y) is var slot and >= 0 && slot < Game1.player.MaxItems)
                Paint(Game1.player, slot);
        }

        private static void PackWheel(int delta)
        {
            if (delta == 0 || !Context.IsWorldReady || !RowArrowsOn || On(HandyModule.WheelKey) && HandyModule.ShiftHeld || PlayerGrid(Game1.activeClickableMenu) is not { } grid
                || grid.inventory.Count >= Game1.player.MaxItems || arrowUp == Rectangle.Empty
                || Game1.activeClickableMenu is not (GameMenu { currentTab: 0 } or ItemGrabMenu)) // shops and crafting scroll their own list
                return;
            int x = Game1.getMouseX(ui_scale: true), y = Game1.getMouseY(ui_scale: true);
            var top = grid.inventory[0].bounds;
            var area = Rectangle.Union(top, grid.inventory[^1].bounds);
            if (area.Contains(x, y) || arrowUp.Contains(x, y) || arrowDown.Contains(x, y) || View.Track.Contains(x, y))
                ScrollRows(delta < 0);
        }
    }
}
