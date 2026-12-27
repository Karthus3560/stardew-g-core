using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects.Trinkets;
using ValleyTools.Framework;

namespace ValleyTools.Features;

internal static partial class ExtraRings
{
    internal const string TrinketKey = "items.secondtrinket";
    private const string Owned = "K4rthus.StardewGCore/SecondTrinket";
    internal static bool PanelReady { get; private set; }
    private static bool Mastered => Game1.player.stats.Get("trinketSlots") > 0;
    private static bool SecondOn => Mastered && !OtherRings && ModEntry.Instance.Config.Cheats.Get(TrinketKey) != 0;

    private static Trinket? Waiting(Farmer f) =>
        f.team.globalInventories.TryGetValue(Key(f) + "/return", out var inv) && inv.Count > 0 ? inv[0] as Trinket : null;

    // Vanilla's net list applies/unapplies effects and saves the actual rolled item.
    // Never trim slots supplied by another mod.
    private static void ReturnTrinket(Farmer f)
    {
        var list = f.trinketItems;
        bool moved = false;
        if (!SecondOn && f.modData.ContainsKey(Owned) && list.Count <= 2)
        {
            if (list.Count == 2 && list[1] is { } old)
            {
                var queue = f.team.GetOrCreateGlobalInventory(Key(f) + "/return");
                if (queue.Count > 0 && queue[0] != null) return;
                ExchangeSecond(list, null);
                if (queue.Count == 0) queue.Add(old); else queue[0] = old;
                moved = true;
            }
            if (list.Count == 2) list.RemoveAt(1);
            f.modData.Remove(Owned);
        }
        if (Waiting(f) is not { } pending) return;
        for (int i = 0; i < Math.Min(f.Items.Count, f.MaxItems); i++)
        {
            if (f.Items[i] != null) continue;
            pending.onDetachedFromParent();
            f.team.GetOrCreateGlobalInventory(Key(f) + "/return")[0] = null;
            f.Items[i] = pending;
            return;
        }
        if (moved) Game1.showRedMessage(Tr.T("Backpack full. Pick up the trinket from its tinted slot."));
    }

    private static bool ClickTrinket(Farmer f)
    {
        if (Waiting(f) is { } pending)
        {
            if (f.CursorSlotItem != null) return false;
            pending.onDetachedFromParent();
            f.team.GetOrCreateGlobalInventory(Key(f) + "/return")[0] = null;
            f.CursorSlotItem = pending;
            Game1.playSound("dwop");
            return false;
        }
        var list = f.trinketItems;
        var old = list.Count > 1 ? list[1] : null;
        if (!SecondOn || f.CursorSlotItem is not (null or Trinket))
        {
            Game1.playSound("cancel");
            return false;
        }
        var next = f.CursorSlotItem as Trinket;
        if (old == null && next == null) return false;
        if (list.Count < 2) f.modData[Owned] = "1";
        f.CursorSlotItem = null;
        f.CursorSlotItem = ExchangeSecond(list, next);
        Game1.playSound(next == null ? "dwop" : "clank");
        return false;
    }

    private static Trinket? ExchangeSecond(IList<Trinket> list, Trinket? next)
    {
        while (list.Count < 2) list.Add(null!);
        var old = list[1];
        next?.onDetachedFromParent();
        old?.onDetachedFromParent();
        list[1] = next!;
        return old;
    }

    private static Rectangle RingSlot(Rectangle a, int i) => new(a.X + i % 2 * 64, a.Y + i / 2 * 64, 64, 64);
    private static Rectangle TrinketSlot(Rectangle a, int i) => RingSlot(a, 6 + i);
    private static Rectangle Clothes(Rectangle a, int row) => new(a.X + 300, a.Y + row * 64, 64, 64);
    private static Rectangle Portrait(Rectangle a) => new(a.X + 142, a.Y + 4, 144, 216);
    private static Rectangle Stat(Rectangle a, int row) => new(a.X + 400, a.Y + 46 * row, 376, 46);
    internal static Rectangle Shortcut(InventoryPage page, int index) =>
        new(LookOf(page).Anchor.X + 400 + index * 62, LookOf(page).Anchor.Y + 192, 56, 56);
    private static int HitCell(Look a, int x, int y)
    {
        for (int i = 0; i < Count; ++i)
            if (RingCell(a, i).Contains(x, y)) return i;
        return -1;
    }

    private static void PlacePanel(InventoryPage __instance, Rectangle a)
    {
        foreach (var c in __instance.equipmentIcons)
        {
            c.bounds = c.name switch
            {
                "Left Ring" => RingSlot(a, 0), "Right Ring" => RingSlot(a, 1),
                "Hat" => Clothes(a, 0), "Shirt" => Clothes(a, 1),
                "Pants" => Clothes(a, 2), "Boots" => Clothes(a, 3),
                "Trinket" when c.myID == 120 => TrinketSlot(a, 0),
                _ => c.bounds
            };
        }
        __instance.portrait.bounds = Portrait(a);
        // Native snappy-menu navigation needs real components for the new cells.
        int[] grid = { 102, 103, 83102, 83103, 83104, 83105, 120, 83107 };
        int[] clothes = { 101, 108, 109, 104 };
        for (int i = 0; i < grid.Length; ++i)
        {
            int id = grid[i];
            var cell = __instance.equipmentIcons.Find(c => c.myID == id);
            if (cell == null)
            {
                cell = new ClickableComponent(RingSlot(a, i), CellName) { myID = id };
                __instance.equipmentIcons.Add(cell);
            }
            cell.leftNeighborID = i % 2 == 0 ? -1 : grid[i - 1];
            cell.rightNeighborID = i % 2 == 0 ? grid[i + 1] : clothes[i / 2];
            cell.upNeighborID = i < 2 ? Game1.player.MaxItems - 12 + i : grid[i - 2];
            cell.downNeighborID = i < 6 ? grid[i + 2] : -1;
            cell.fullyImmutable = true;
        }
        for (int i = 0; i < clothes.Length; ++i)
        {
            var cell = __instance.equipmentIcons.Find(c => c.myID == clothes[i]);
            if (cell == null) continue;
            cell.leftNeighborID = grid[2 * i + 1];
            cell.rightNeighborID = 105;
            cell.upNeighborID = i == 0 ? Game1.player.MaxItems - 7 : clothes[i - 1];
            cell.downNeighborID = i == 3 ? -1 : clothes[i + 1];
        }
    }

    // The frame reaches below the panel, as far as the screen allows.
    private sealed record Frame(InventoryPage Page, int Height);
    private static Frame? stretched;
    private static void ExpandFrame(GameMenu __instance, out Frame? __state)
    {
        __state = null;
        if (!PanelReady || (uint)__instance.currentTab >= (uint)__instance.pages.Count ||
            __instance.pages[__instance.currentTab] is not InventoryPage page || !PanelOn(page)) return;
        int want = LookOf(page).Anchor.Y + PanelHeight + 80 - page.yPositionOnScreen - page.height;
        int extra = Math.Min(want, Game1.uiViewport.Height - page.yPositionOnScreen - page.height - 4);
        if (extra <= 0) return;
        stretched = __state = new Frame(page, page.height);
        page.height += extra;
    }

    private static void RestoreFrame(Frame? __state)
    {
        if (__state != null) __state.Page.height = __state.Height;
        stretched = null;
    }

    // Branch around only vanilla's portrait and four text lines. Keep the original
    // equipment, backpack, hover cards, held item, trash and organizer drawing.
    private static IEnumerable<CodeInstruction> BeforeCursor(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var code = instructions.ToList();
        int first = code.FindIndex(i => i.LoadsField(AccessTools.Field(typeof(Game1), nameof(Game1.timeOfDay)))) - 1;
        int end = code.FindIndex(i => i.LoadsField(AccessTools.Field(typeof(InventoryPage), "organizeButton"))) - 1;
        if (first < 0 || end <= first || code[first].opcode != OpCodes.Ldarg_1 || code[end].opcode != OpCodes.Ldarg_0)
            throw new InvalidOperationException("Unsupported inventory draw layout");
        var resume = generator.DefineLabel();
        code[end].labels.Add(resume);
        var start = new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code[first]);
        code.InsertRange(first, new[] { start, new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ExtraRings), nameof(DrawPanel))),
            new CodeInstruction(OpCodes.Brtrue, resume) });
        return code;
    }

    private static void Slot(SpriteBatch b, Rectangle cell, Item? item, int tile, bool locked, bool pending)
    {
        b.Draw(Game1.menuTexture, cell, Game1.getSourceRectForStandardTileSheet(Game1.menuTexture, item == null ? tile : 10),
            locked ? Color.Gray : pending ? Color.LightSalmon : Color.White);
        if (locked) Ui.IconAt(b, "lock", cell.X + 16, cell.Y + 16, 32);
        else
        {
            bool hover = cell.Contains(Game1.getOldMouseX(), Game1.getOldMouseY());
            item?.drawInMenu(b, cell.Location.ToVector2(), hover ? 1.08f : 1f);
            if (hover) b.Draw(Game1.staminaRect, cell, Color.White * 0.17f);
        }
    }

    private static readonly string[] StatIcons = { "farmsign", "money", "sellprice", "calendar" };
    private static string StatText(int i) => i switch
    {
        0 => Game1.content.LoadString("Strings\\UI:Inventory_FarmName", Game1.player.farmName),
        1 => Utility.getNumberWithCommas(Game1.player.Money) + "g",
        2 => Game1.player.totalMoneyEarned.ToString("N0") + "g",
        _ => Utility.getDateString()
    };

    private static bool DrawPanel(InventoryPage page, SpriteBatch b)
    {
        if (!PanelReady) return false;
        var look = LookOf(page);
        if (!look.Panel) return false;
        var a = look.Anchor;
        var f = Game1.player;
        if (!Mastered) Slot(b, TrinketSlot(a, 0), null, 70, true, false);
        DrawExtra(b, look, 0);

        var portrait = Portrait(a);
        bool dark = Game1.timeOfDay >= 1900;
        b.Draw(dark ? Game1.nightbg : Game1.daybg, portrait, Color.White);
        int frame = f.bathingClothes.Value ? 108 : 0;
        bool wasUi = FarmerRenderer.isDrawingForUI;
        try
        {
            FarmerRenderer.isDrawingForUI = true;
            f.FarmerRenderer.draw(b, new FarmerSprite.AnimationFrame(0, frame, false, false),
                frame, new Rectangle(0, f.bathingClothes.Value ? 576 : 0, 16, 32),
                new Vector2(portrait.X + 36, portrait.Y + 36), Vector2.Zero, 0.8f, 2, Color.White, 0f, 1.125f, f);
        }
        finally { FarmerRenderer.isDrawingForUI = wasUi; }
        string name = Ui.Fit(f.Name, 156);
        Utility.drawTextWithShadow(b, name, Game1.smallFont,
            new Vector2(portrait.Center.X - Game1.smallFont.MeasureString(name).X / 2, portrait.Bottom + 2), Game1.textColor);
        b.Draw(Game1.staminaRect, new Rectangle(a.X + 381, a.Y + 4, 3, 244), Color.SaddleBrown * .4f);
        b.Draw(Game1.staminaRect, new Rectangle(a.X + 384, a.Y + 4, 2, 244), Color.White * .4f);
        for (int i = 0; i < 4; i++)
        {
            var r = Stat(a, i);
            Ui.IconAt(b, StatIcons[i], r.X, r.Y + 3, 40);
            var font = i == 0 ? Game1.dialogueFont : Game1.smallFont;
            string text = StatText(i);
            var dim = font.MeasureString(text);
            float scale = Math.Min(1f, (r.Width - 54) / Math.Max(1, dim.X));
            b.DrawString(font, text, new Vector2(r.X + 52, r.Center.Y - dim.Y * scale / 2), Game1.textColor,
                0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
        }
        return true;
    }

    private static void Hover(InventoryPage __instance, int x, int y)
    {
        if (!PanelReady) return;
        var a = LookOf(__instance);
        var f = Game1.player;
        Item? item = null;
        string? tip = a.Tight && a.Opener.Contains(x, y) ? Tr.T("Extra rings") : null;
        int i = HitCell(a, x, y);
        if (i >= 0)
        {
            var slots = Read(f);
            item = Pending(slots, i) ?? Worn(slots, i);
            tip = Pending(slots, i) != null ? Tr.T("Unequipped. Click to collect.") :
                i >= Limit ? string.Format(Tr.T("Locked: F7 > Items > {0}"), Tr.T("Extra rings")) : string.Format(Tr.T("Extra ring {0}"), i + 1);
        }
        for (int k = 0; k < 2; k++)
        {
            if (!TrinketCell(a, k).Contains(x, y)) continue;
            var pending = k == 1 ? Waiting(f) : null;
            item = pending ?? (f.trinketItems.Count > k ? f.trinketItems[k] : null);
            tip = pending != null ? Tr.T("Unequipped. Click to collect.") :
                !Mastered ? Tr.T("Requires Combat Mastery") : k == 1 && !SecondOn ? string.Format(Tr.T("Locked: F7 > Items > {0}"), Tr.T("Second trinket")) : Tr.T("Trinket");
        }
        for (int k = 0; k < 4 && a.Panel; k++)
            if (Stat(a.Anchor, k).Contains(x, y))
                tip = string.Format(Tr.T("{0}: {1}"), Tr.T(k switch { 0 => "Farm", 1 => "Current funds", 2 => "Total farm earnings", _ => "Date" }), StatText(k));
        if (tip == null) return;
        __instance.hoveredItem = item;
        __instance.hoverAmount = 0;
        __instance.hoverTitle = item?.DisplayName ?? "";
        __instance.hoverText = item?.getDescription() ?? tip;
    }
}
