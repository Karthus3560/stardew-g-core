using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>A storage chest somewhere in the world.</summary>
    internal sealed record ChestPlace(GameLocation Location, Vector2 Tile, Chest Chest, bool Fridge)
    {
        public const string NameKey = "K4rthus.StardewGCore/ChestName";

        public string PlaceName => this.Location is StardewValley.Locations.FarmHouse and not StardewValley.Locations.Cabin ? Tr.T("Farmhouse")
            : string.IsNullOrWhiteSpace(this.Location.DisplayName) ? this.Location.NameOrUniqueName : this.Location.DisplayName;

        /// <summary>Where the Chests Anywhere mod keeps a chest's name: shown when the chest has none from G-Core.</summary>
        private const string OtherNameKey = "Pathoschild.ChestsAnywhere/Name";

        public string? OwnName => NameOf(this.Chest);

        public static string? NameOf(Chest chest)
            => chest.modData.TryGetValue(NameKey, out string? name) && !string.IsNullOrWhiteSpace(name) ? name
                : chest.modData.TryGetValue(OtherNameKey, out string? other) && !string.IsNullOrWhiteSpace(other) ? other : null;

        public string Name
            => this.OwnName ?? (this.Fridge ? Tr.T("Fridge") : $"{this.Chest.DisplayName} [{(int)this.Tile.X}, {(int)this.Tile.Y}]");
    }

    /// <summary>Open every chest from one list, wherever you are, and switch between them.</summary>
    internal sealed partial class PlayerExtrasModule
    {
        internal const string ChestsAnywhereKey = "chests.anywhere";

        private static readonly PerScreen<Chest?> screenRemoteChest = new();
        private static Chest? remoteChest { get => screenRemoteChest.Value; set => screenRemoteChest.Value = value; }
        private static readonly PerScreen<bool> screenRemoteOpen = new();
        private static bool remoteOpen { get => screenRemoteOpen.Value; set => screenRemoteOpen.Value = value; }
        private static readonly PerScreen<bool> screenRemoteBack = new();
        private static bool remoteBack { get => screenRemoteBack.Value; set => screenRemoteBack.Value = value; }
        private static readonly PerScreen<int> screenRemoteWait = new();
        private static int remoteWait { get => screenRemoteWait.Value; set => screenRemoteWait.Value = value; }
        private static readonly PerScreen<List<ChestPlace>> screenSwitchList = new(() => new List<ChestPlace>());
        private static List<ChestPlace> switchList { get => screenSwitchList.Value; set => screenSwitchList.Value = value; }
        private static readonly PerScreen<Rectangle> screenSwitchLeft = new();
        private static Rectangle switchLeft { get => screenSwitchLeft.Value; set => screenSwitchLeft.Value = value; }
        private static readonly PerScreen<Rectangle> screenSwitchRight = new();
        private static Rectangle switchRight { get => screenSwitchRight.Value; set => screenSwitchRight.Value = value; }
        private static readonly PerScreen<Rectangle> screenSwitchName = new();
        private static Rectangle switchName { get => screenSwitchName.Value; set => screenSwitchName.Value = value; }

        /************ which chests ************/

        /// <summary>Every storage chest you can use from here, once each: this place first, then the farm, then the rest by name.</summary>
        internal static List<ChestPlace> AllChests()
        {
            var found = new List<ChestPlace>();
            var seen = new HashSet<object>();
            Utility.ForEachLocation(location =>
            {
                if (!CanReach(location))
                    return true;
                foreach (var (tile, chest, fridge) in ChestsIn(location))
                {
                    if (seen.Add(chest.GetItemsForPlayer()))
                        found.Add(new ChestPlace(location, tile, chest, fridge));
                }
                return true;
            });
            return found
                .OrderBy(c => ReferenceEquals(c.Location, Game1.currentLocation) ? 0 : c.Location is Farm ? 1 : c.Location.GetParentLocation() is Farm || c.Location is StardewValley.Locations.FarmHouse ? 2 : 3)
                .ThenBy(c => c.PlaceName, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(c => c.Location.NameOrUniqueName, StringComparer.Ordinal)
                .ThenBy(c => c.OwnName == null)
                .ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        /// <summary>
        /// A chest far away can't be locked while another player stands next to it, so those are left out;
        /// a farmhand only has the places the game keeps in sync.
        /// </summary>
        private static bool CanReach(GameLocation location)
            => ReferenceEquals(location, Game1.currentLocation)
            || location.IsActiveLocation() && (!Context.IsMultiplayer || !location.farmers.Any(f => f.UniqueMultiplayerID != Game1.player.UniqueMultiplayerID));

        /// <summary>Nobody else has it open.</summary>
        internal static bool IsFree(Chest chest) => !chest.GetMutex().IsLocked() || chest.GetMutex().IsLockHeld();

        /************ opening ************/

        internal static void OpenChestList()
        {
            if (!Context.IsWorldReady || Game1.eventUp || Game1.CurrentEvent != null)
                return;
            Game1.activeClickableMenu = new ChestListMenu(Game1.activeClickableMenu as ToolsMenu);
        }

        internal static void OpenChest(ChestPlace place, bool backToList)
        {
            if (!CanReach(place.Location) || !IsFree(place.Chest))
            {
                Game1.showRedMessage(Tr.T("Another player is using that chest."));
                return;
            }
            // leaving a chest you opened by hand: its lid only lets go once every menu is closed
            if (Game1.activeClickableMenu is ItemGrabMenu { sourceItem: Chest open } && open != remoteChest && open.GetMutex().IsLockHeld())
                Release(open);
            CloseRemote();
            remoteChest = place.Chest;
            remoteBack = backToList;
            remoteOpen = false;
            remoteWait = 0;
            var chest = place.Chest;
            chest.GetMutex().RequestLock(() =>
            {
                if (remoteChest != chest)
                    return;
                remoteOpen = true;
                Game1.activeClickableMenu = null;
                chest.ShowMenu();
                Game1.playSound("openChest");
            });
            UpdateRemote();
        }

        private static void Release(Chest chest)
        {
            var mutex = chest.GetMutex();
            if (mutex.IsLockHeld())
                mutex.ReleaseLock();
            mutex.Update(Game1.currentLocation.farmers); // or it wouldn't notice the next time you open it
        }

        private static void CloseRemote()
        {
            if (remoteChest == null)
                return;
            var chest = remoteChest;
            remoteChest = null;
            remoteOpen = false;
            Release(chest);
        }

        private static void UpdateRemote()
        {
            if (remoteChest == null)
                return;
            if (!Context.IsWorldReady)
            {
                remoteChest = null;
                return;
            }
            if (!remoteOpen)
            {
                remoteChest.GetMutex().Update(Game1.currentLocation.farmers);
                if (remoteChest != null && !remoteOpen && ++remoteWait > 180)
                {
                    CloseRemote();
                    Game1.showRedMessage(Tr.T("Another player is using that chest."));
                }
                return;
            }
            if (Game1.activeClickableMenu is ItemGrabMenu menu && ReferenceEquals(menu.sourceItem, remoteChest))
            {
                if (Context.IsMultiplayer && remoteChest.Location is { } place && !CanReach(place) && menu.readyToClose())
                    menu.exitThisMenu(); // someone walked up to it
                return;
            }
            bool back = remoteBack && Game1.activeClickableMenu == null && On(ChestsAnywhereKey);
            CloseRemote();
            if (back)
                OpenChestList();
        }

        /************ names ************/

        internal static void RenameChest(ChestPlace place, Action done)
        {
            Game1.activeClickableMenu = new NamingMenu(name =>
            {
                name = (name ?? "").Trim();
                if (name.Length == 0 || name == place.Name && place.OwnName == null)
                    place.Chest.modData.Remove(ChestPlace.NameKey);
                else
                    place.Chest.modData[ChestPlace.NameKey] = name;
                done();
            }, Tr.T("Name this chest"), place.OwnName ?? "") { minLength = 0 };
        }

        /************ switching ************/

        private void HookChestSwitch()
        {
            this.TryPatch(ChestsAnywhereKey, this.AddChestSwitch);
        }

        private void AddChestSwitch()
        {
            Mod.Helper.Events.GameLoop.ReturnedToTitle += (_, _) =>
            {
                remoteChest = null; // nothing opens by itself in the next save
                remoteOpen = false;
            };
            Mod.Helper.Events.Display.MenuChanged += (_, e) =>
            {
                if (e.NewMenu is not ItemGrabMenu)
                    switchList.Clear();
            };
            Mod.Helper.Events.Display.RenderedActiveMenu += (_, e) => Guard(this, ChestsAnywhereKey, () => DrawChestSwitch(e.SpriteBatch));
            Mod.Helper.Events.Input.ButtonPressed += (_, e) =>
            {
                if (e.Button is SButton.Left or SButton.Right && On(ChestsAnywhereKey) && !Mod.Helper.Input.IsSuppressed(e.Button) && Game1.keyboardDispatcher.Subscriber == null
                    && Game1.activeClickableMenu is ItemGrabMenu { sourceItem: Chest open } shown && shown.readyToClose() && switchList.Count > 1)
                {
                    Mod.Helper.Input.Suppress(e.Button);
                    SwitchChest(open, e.Button == SButton.Left ? -1 : 1);
                    return;
                }
                if (e.Button is not (SButton.MouseLeft or SButton.ControllerA) || switchName == Rectangle.Empty && switchLeft == Rectangle.Empty || Mod.Helper.Input.IsSuppressed(e.Button)
                    || Game1.activeClickableMenu is not ItemGrabMenu { sourceItem: Chest chest } menu)
                    return;
                int x = Game1.getMouseX(ui_scale: true), y = Game1.getMouseY(ui_scale: true);
                int step = switchLeft.Contains(x, y) ? -1 : switchRight.Contains(x, y) ? 1 : 0;
                bool list = switchName.Contains(x, y);
                if (step == 0 && !list)
                    return;
                Mod.Helper.Input.Suppress(e.Button);
                if (!menu.readyToClose())
                    return; // holding an item
                if (list)
                {
                    if (chest != remoteChest && chest.GetMutex().IsLockHeld())
                        Release(chest);
                    CloseRemote();
                    Game1.activeClickableMenu = null;
                    OpenChestList();
                    return;
                }
                SwitchChest(chest, step);
            };
        }

        private static void SwitchChest(Chest chest, int step)
        {
            int at = switchList.FindIndex(c => ReferenceEquals(c.Chest.GetItemsForPlayer(), chest.GetItemsForPlayer()));
            for (int i = 1; i < switchList.Count; i++)
            {
                var next = switchList[(at + step * i + switchList.Count * i) % switchList.Count];
                if (!CanReach(next.Location) || !IsFree(next.Chest))
                    continue;
                OpenChest(next, remoteChest != null && remoteBack);
                break;
            }
        }

        /************ the shipping bin ************/

        internal static StardewValley.Buildings.ShippingBin? Bin
            => Game1.getFarm()?.buildings.OfType<StardewValley.Buildings.ShippingBin>().FirstOrDefault(b => b.daysOfConstructionLeft.Value <= 0);

        /// <summary>The bin's own window, opened from anywhere.</summary>
        internal static void OpenBin()
        {
            if (Bin is not { } bin || HarmonyLib.AccessTools.Method(typeof(StardewValley.Buildings.ShippingBin), "shipItem") is not { } ship)
                return;
            CloseRemote();
            var menu = new ItemGrabMenu(null, reverseGrab: true, showReceivingMenu: false, Utility.highlightShippableObjects, (item, who) => ship.Invoke(bin, new object?[] { item, who }), "",
                null, snapToBottom: true, canBeExitedWithKey: true, playRightClickSound: false, allowRightClick: true, showOrganizeButton: false, context: bin);
            menu.initializeUpperRightCloseButton();
            menu.setBackgroundTransparency(b: false);
            menu.setDestroyItemOnClick(b: true);
            menu.initializeShippingBin();
            Game1.activeClickableMenu = menu;
            Game1.playSound("shwip");
        }

        /************ names in the world ************/

        private const string ChestNamesKey = "chests.names";

        /// <summary>The name you gave the chest under the cursor.</summary>
        public override void RenderedHud(SpriteBatch b)
        {
            if (!On(ChestNamesKey) || Game1.activeClickableMenu != null || Game1.eventUp || !Game1.displayHUD || Game1.currentLocation is not { } location)
                return;
            var tile = Game1.currentCursorTile;
            if (!location.objects.TryGetValue(tile, out var obj) && !location.objects.TryGetValue(tile + new Vector2(0, 1), out obj)
                || obj is not Chest chest || !IsStorage(chest) || ChestPlace.NameOf(chest) is not { } name)
                return;
            IClickableMenu.drawHoverText(b, name, Game1.smallFont);
        }

        private static void DrawChestSwitch(SpriteBatch b)
        {
            switchLeft = switchRight = switchName = Rectangle.Empty;
            if (!On(ChestsAnywhereKey) || Game1.activeClickableMenu is not ItemGrabMenu { sourceItem: Chest chest, ItemsToGrabMenu: { } grid } menu || !IsStorage(chest))
                return;
            var items = chest.GetItemsForPlayer();
            if (!switchList.Any(c => ReferenceEquals(c.Chest.GetItemsForPlayer(), items)))
                switchList = AllChests();
            var here = switchList.FirstOrDefault(c => ReferenceEquals(c.Chest.GetItemsForPlayer(), items));
            if (here == null)
                return;
            string text = Ui.Fit($"{here.Name} - {here.PlaceName}", 520);
            int width = Math.Max(260, (int)Ui.Measure(text).X + 48);
            var area = GridArea(grid);
            bool colors = menu.chestColorPicker?.visible == true;
            int top = area.Y - 124 - (colors ? 72 : 0);
            if (colors && top < 4)
            {
                // a low window: no room above the colours, so only the arrows, under the chest's picture on the left
                if (switchList.Count < 2 || grid.xPositionOnScreen < 94)
                    return; // no room there either: the left and right arrow keys still work
                switchLeft = new Rectangle(grid.xPositionOnScreen - 94, menu.yPositionOnScreen + 86, 48, 48);
                switchRight = new Rectangle(switchLeft.X, switchLeft.Bottom + 4, 48, 48);
                DrawSwitchArrows(b);
                if (switchLeft.Contains(Game1.getMouseX(ui_scale: true), Game1.getMouseY(ui_scale: true)) || switchRight.Contains(Game1.getMouseX(ui_scale: true), Game1.getMouseY(ui_scale: true)))
                    IClickableMenu.drawHoverText(b, text, Game1.smallFont);
                menu.drawMouse(b);
                return;
            }
            switchName = new Rectangle(area.Center.X - width / 2, Math.Max(4, top), width, 56);
            switchLeft = new Rectangle(switchName.X - 60, switchName.Y + 4, 48, 48);
            switchRight = new Rectangle(switchName.Right + 12, switchName.Y + 4, 48, 48);
            int x = Game1.getMouseX(ui_scale: true), y = Game1.getMouseY(ui_scale: true);
            IClickableMenu.drawTextureBox(b, switchName.X, switchName.Y, switchName.Width, switchName.Height, switchName.Contains(x, y) ? Color.Wheat : Color.White);
            Ui.TextMid(b, text, switchName, (int)(switchName.Width - Ui.Measure(text).X) / 2);
            if (switchList.Count > 1)
                DrawSwitchArrows(b);
            else
                switchLeft = switchRight = Rectangle.Empty;
            menu.drawMouse(b);
        }

        private static void DrawSwitchArrows(SpriteBatch b)
        {
            int x = Game1.getMouseX(ui_scale: true), y = Game1.getMouseY(ui_scale: true);
            Ui.Sprite(b, Ui.ArrowLeft, switchLeft.X, switchLeft.Y + 2, switchLeft.Contains(x, y) ? 4.3f : 4f);
            Ui.Sprite(b, Ui.ArrowRight, switchRight.X, switchRight.Y + 2, switchRight.Contains(x, y) ? 4.3f : 4f);
        }
    }
}
