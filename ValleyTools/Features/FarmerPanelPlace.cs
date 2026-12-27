using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features;

/// <summary>Where the farmer panel goes. Backpack mods show four or more rows, make the menu taller or add their own bar under the rows,
/// and move the game's equipment down, some while the page is made and some later. So the place is worked out from the page as it is now.
/// When the panel is off or has no room, the page keeps its own look and the extra slots sit in a small box beside the menu.</summary>
internal static partial class ExtraRings
{
    internal const string PanelKey = "items.farmerpanel";
    private const string WearMoreRings = "bcmpinc.WearMoreRings";
    private const int PanelHeight = 256, FirstExtraId = 83102, SecondTrinketId = 83107, LaterExtraId = 83110;
    private const string CellName = "GCoreEquipment";

    /// <summary>Wear More Rings keeps its rings in the game's left ring slot and draws its own slots on this page: G-Core's stand aside.</summary>
    internal static bool OtherRings { get; private set; }
    /// <summary>The farmer panel is switched on (it can still be out of room on one page).</summary>
    internal static bool PanelWanted => PanelReady && !OtherRings && ModEntry.Instance.Config.Cheats.Get(PanelKey, 1) != 0;

    private sealed class Look
    {
        /// <summary>The page's own equipment as it was made, measured from the page's corner.</summary>
        public readonly Dictionary<int, (Rectangle Bounds, int Up, int Down, int Left, int Right)> Own = new();
        public Rectangle Portrait;
        public bool Panel;
        /// <summary>How far another mod moved the equipment down.</summary>
        public int Moved;
        public Rectangle Anchor;
        public Rectangle Strip;
        public bool Trinket;
        /// <summary>The rings in the box: from which one, how many, and in how many columns.</summary>
        public int First, Shown, Columns = 2;
        /// <summary>No room beside the menu: the box opens over the backpack, with this button.</summary>
        public bool Tight;
        public Rectangle Opener;
        /// <summary>Where the page is when nothing is being drawn.</summary>
        public int Top;
    }

    private static readonly ConditionalWeakTable<InventoryPage, Look> Looks = new();

    /// <summary>True when this page shows the panel.</summary>
    internal static bool PanelOn(InventoryPage page) => PanelReady && LookOf(page).Panel;

    /// <summary>The box with the extra slots beside the menu; empty when there is none.</summary>
    internal static Rectangle StripBox(InventoryPage page) => PanelReady && LookOf(page) is { Tight: false } look ? look.Strip : Rectangle.Empty;

    private static readonly StardewModdingAPI.Utilities.PerScreen<bool> boxOpen = new();

    /// <summary>The page being drawn right now. Some backpack mods shift the page only while it draws, so its place is taken from before that.</summary>
    private static InventoryPage? drawing;

    private static int Top(InventoryPage p) => p == drawing && Looks.TryGetValue(p, out var look) ? look.Top : p.yPositionOnScreen;

    private static int BaseY(InventoryPage p) => Top(p) + IClickableMenu.borderWidth + IClickableMenu.spaceToClearTopBorder;

    private static ClickableComponent? Icon(InventoryPage page, string name) => page.equipmentIcons.Find(c => c.name == name);

    private static void Layout(InventoryPage __instance)
    {
        if (PanelReady)
            LookOf(__instance);
    }

    private static Look LookOf(InventoryPage page)
    {
        if (!Looks.TryGetValue(page, out var look))
        {
            look = new Look { Top = page.yPositionOnScreen };
            // a backpack mod may have moved everything down already
            look.Moved = Icon(page, "Left Ring") is { } first ? Math.Max(0, first.bounds.Y - BaseY(page) - 248) : 0;
            foreach (var c in page.equipmentIcons)
                look.Own[c.myID] = (Off(c.bounds, page, -1, -look.Moved), c.upNeighborID, c.downNeighborID, c.leftNeighborID, c.rightNeighborID);
            look.Portrait = Off(page.portrait.bounds, page, -1, -look.Moved);
            Looks.Add(page, look);
        }
        if (page != drawing)
            look.Top = page.yPositionOnScreen;
        Update(page, look);
        return look;
    }

    private static Rectangle Off(Rectangle r, InventoryPage page, int sign, int down = 0)
        => new(r.X + sign * page.xPositionOnScreen, r.Y + sign * Top(page) + down, r.Width, r.Height);

    private static void Update(InventoryPage page, Look look)
    {
        var ring = Icon(page, "Left Ring");
        var hat = Icon(page, "Hat");
        if (ring != null && look.Own.TryGetValue(ring.myID, out var ownRing))
        {
            int own = Off(ownRing.Bounds, page, 1).Y;
            // a mod that sets the places afresh puts the hat back in the game's column; one that shifts them moves ours
            bool afresh = !look.Panel || hat != null && look.Own.TryGetValue(hat.myID, out var ownHat) && hat.bounds.X == Off(ownHat.Bounds, page, 1).X;
            look.Moved = Math.Max(0, afresh ? ring.bounds.Y - own : look.Moved + ring.bounds.Y - look.Anchor.Y);
        }

        int bottom = 0;
        foreach (var slot in page.inventory.inventory)
            if (slot.visible && slot.bounds.Bottom < Game1.uiViewport.Height)
                bottom = Math.Max(bottom, slot.bounds.Bottom);
        int y = Math.Max(BaseY(page) + 240 + look.Moved, bottom + 44);
        var anchor = new Rectangle(page.xPositionOnScreen + 48, y, 64, 64);
        bool panel = PanelWanted && ring != null && hat != null && y + PanelHeight + 24 <= Game1.uiViewport.Height;
        bool changed = panel != look.Panel || panel && (anchor != look.Anchor || ring!.bounds != RingSlot(anchor, 0) || hat!.bounds != Clothes(anchor, 0));
        if (changed && !panel)
            GiveBack(page, look);
        look.Panel = panel;
        look.Anchor = anchor;
        if (changed)
        {
            page.equipmentIcons.RemoveAll(c => c.name == CellName);
            look.Strip = Rectangle.Empty;
            (look.Shown, look.Trinket) = (0, false);
            if (panel)
                PlacePanel(page, anchor);
        }
        PlaceStrip(page, look);
    }

    /// <summary>Put the game's own equipment back where the page (or the backpack mod) had it.</summary>
    private static void GiveBack(InventoryPage page, Look look)
    {
        page.equipmentIcons.RemoveAll(c => c.name == CellName);
        foreach (var c in page.equipmentIcons)
        {
            if (!look.Own.TryGetValue(c.myID, out var own))
                continue;
            c.bounds = Off(own.Bounds, page, 1, look.Moved);
            (c.upNeighborID, c.downNeighborID, c.leftNeighborID, c.rightNeighborID) = (own.Up, own.Down, own.Left, own.Right);
        }
        page.portrait.bounds = Off(look.Portrait, page, 1, look.Moved);
    }

    private static int CellId(int i) => i < InPanel ? FirstExtraId + i : LaterExtraId + i;

    /// <summary>The box beside the menu: all extra slots when the panel is off, or only the rings the panel has no room for.</summary>
    private static void PlaceStrip(InventoryPage page, Look look)
    {
        var f = Game1.player;
        var slots = Read(f);
        int first = look.Panel ? InPanel : 0, limit = Limit, last = 0;
        for (int i = first; i < Count; i++)
            if (Visible(slots, i, limit))
                last = i + 1;
        int shown = last == 0 ? 0 : (Math.Max(last, look.Panel ? 0 : InPanel) - first + 1) / 2 * 2;
        bool trinket = !look.Panel && (SecondOn || Waiting(f) != null || f.modData.ContainsKey(Owned) && f.trinketItems.Count > 1 && f.trinketItems[1] != null);
        Rectangle box = Rectangle.Empty, opener = Rectangle.Empty;
        bool tight = false;
        int columns = 2;
        if (shown > 0 || trinket)
        {
            // as high as the screen allows, then wider
            int top = Math.Max(4, Top(page) + 96);
            int most = Math.Max(2, (Game1.uiViewport.Height - 8 - 32 - (trinket ? 64 : 0)) / 64);
            while ((shown + columns - 1) / columns > most)
                columns++;
            int height = (shown + columns - 1) / columns * 64 + (trinket ? 64 : 0) + 32, width = columns * 64 + 32;
            top = Math.Max(4, Math.Min(top, Game1.uiViewport.Height - height - 4));
            var slot = page.inventory.inventory[0].bounds;
            tight = 4 + width > slot.X - (ItemsModule.PackToolsOn ? 32 : 0); // the small backpack buttons still fit in between
            box = new Rectangle(tight ? slot.X : Math.Max(4, page.xPositionOnScreen - width - 12), top, width, height);
            if (tight)
            {
                opener = new Rectangle(slot.X - 46, slot.Y + 186, 40, 40);
                if (!boxOpen.Value)
                    (box, shown, trinket) = (Rectangle.Empty, 0, false);
            }
        }
        (look.Tight, look.Opener) = (tight, opener);
        if (box == look.Strip && first == look.First && shown == look.Shown && columns == look.Columns && trinket == look.Trinket)
            return;
        (look.Strip, look.First, look.Shown, look.Columns, look.Trinket) = (box, first, shown, columns, trinket);
        page.equipmentIcons.RemoveAll(c => c.name == CellName && (!look.Panel || c.myID >= LaterExtraId));
        if (box == Rectangle.Empty)
            return;
        // cells for a gamepad's cursor, reached by going left from the backpack (or from the panel's rings)
        int into = shown > 0 ? CellId(first + Math.Min(columns, shown) - 1) : SecondTrinketId;
        int back = look.Panel ? 102 : 0;
        for (int n = 0; n < shown; n++)
        {
            page.equipmentIcons.Add(new ClickableComponent(RingCell(look, first + n), CellName)
            {
                myID = CellId(first + n),
                upNeighborID = n >= columns ? CellId(first + n - columns) : -1,
                downNeighborID = n + columns < shown ? CellId(first + n + columns) : trinket ? SecondTrinketId : -1,
                leftNeighborID = n % columns == 0 ? -1 : CellId(first + n - 1),
                rightNeighborID = n % columns == columns - 1 || n == shown - 1 ? back : CellId(first + n + 1),
                fullyImmutable = true
            });
        }
        if (trinket)
            page.equipmentIcons.Add(new ClickableComponent(TrinketCell(look, 1), CellName)
            {
                myID = SecondTrinketId,
                upNeighborID = shown > 0 ? CellId(first + shown - 1) : -1,
                downNeighborID = -1,
                leftNeighborID = -1,
                rightNeighborID = back,
                fullyImmutable = true
            });
        if (look.Panel)
        {
            foreach (var c in page.equipmentIcons)
                if (c.myID is 102 or FirstExtraId or FirstExtraId + 2 or 120)
                    c.leftNeighborID = into;
            return;
        }
        foreach (var slot in page.inventory.inventory)
            if (slot.leftNeighborID == 107 || slot.leftNeighborID >= FirstExtraId && slot.leftNeighborID <= LaterExtraId + Count)
                slot.leftNeighborID = into;
    }

    private static Rectangle RingCell(Look look, int i)
    {
        if (look.Panel && i < InPanel)
            return RingSlot(look.Anchor, i + 2);
        int n = i - look.First;
        return n < 0 || n >= look.Shown ? Rectangle.Empty
            : new(look.Strip.X + 16 + n % look.Columns * 64, look.Strip.Y + 16 + n / look.Columns * 64, 64, 64);
    }

    private static Rectangle TrinketCell(Look look, int k) => look.Panel ? TrinketSlot(look.Anchor, k)
        : k == 1 && look.Trinket ? new(look.Strip.Center.X - 32, look.Strip.Bottom - 16 - 64, 64, 64) : Rectangle.Empty;

    /// <summary>The box beside the menu is drawn first, so a held item and the tooltips go over it.</summary>
    private static void BeforeDraw(InventoryPage __instance, SpriteBatch b)
    {
        if (!PanelReady)
            return;
        drawing = __instance;
        RestoreFrame(stretched); // only the frame around the page is taller, the page itself keeps the height other mods gave it
        var look = LookOf(__instance);
        if (!look.Tight)
            DrawBox(b, look);
    }

    /// <summary>Over the backpack: the button for the box, and the box while it is open.</summary>
    private static void DrawTight(SpriteBatch b, InventoryMenu grid)
    {
        if (!PanelReady || Game1.activeClickableMenu is not GameMenu menu || menu.GetCurrentPage() is not InventoryPage page || !ReferenceEquals(page.inventory, grid)
            || LookOf(page) is not { Tight: true } look)
            return;
        bool over = look.Opener.Contains(Game1.getMouseX(ui_scale: true), Game1.getMouseY(ui_scale: true));
        IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(384, 373, 18, 18), look.Opener.X, look.Opener.Y, 40, 40, boxOpen.Value ? Color.LightGreen : AnyWaiting() ? Color.LightSalmon : over ? Color.Wheat : Color.White, 2f, false);
        Ui.IconAt(b, "extrarings", look.Opener.X + 6, look.Opener.Y + 6, 28);
        DrawBox(b, look);
    }

    /// <summary>Something taken off by a setting waits to be collected.</summary>
    private static bool AnyWaiting()
    {
        var f = Game1.player;
        var slots = Read(f);
        for (int i = 0; i < Count; i++)
            if (Pending(slots, i) != null)
                return true;
        return Waiting(f) != null;
    }

    private static void DrawBox(SpriteBatch b, Look look)
    {
        if (look.Strip == Rectangle.Empty)
            return;
        IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(384, 373, 18, 18),
            look.Strip.X, look.Strip.Y, look.Strip.Width, look.Strip.Height, Color.White, 4f, false);
        DrawExtra(b, look, look.First);
    }

    private static void AfterDraw() => drawing = null;

    /// <summary>Draw the ring cells from <paramref name="from"/> on: the panel draws its own four, the box the others.</summary>
    private static void DrawExtra(SpriteBatch b, Look look, int from)
    {
        var f = Game1.player;
        var slots = Read(f);
        for (int i = from; i < (look.Panel && from == 0 ? InPanel : Count); i++)
            if (RingCell(look, i) is { Width: > 0 } cell)
                Slot(b, cell, Pending(slots, i) ?? Worn(slots, i), 41, !Visible(slots, i, Limit), Pending(slots, i) != null);
        if (look.Panel && from > 0 || TrinketCell(look, 1) is not { Width: > 0 } last)
            return;
        var waiting = Waiting(f);
        var second = waiting ?? (f.trinketItems.Count > 1 ? f.trinketItems[1] : null);
        Slot(b, last, second, 70, !SecondOn && second == null, waiting != null);
    }
}
