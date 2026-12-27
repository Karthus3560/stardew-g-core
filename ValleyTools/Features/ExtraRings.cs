using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Inventories;
using StardewValley.Menus;
using StardewValley.Monsters;
using StardewValley.Objects;
using ValleyTools.Framework;

namespace ValleyTools.Features;

/// <summary>Extra equipment lives in the save's native global inventories, one per farmer.
/// No item reconstruction, synthetic fused rings, or changes to the two vanilla slots.</summary>
internal static partial class ExtraRings
{
    /// <summary>The most extra rings (20 with the game's own two).</summary>
    internal const int Count = 18;
    /// <summary>How many fit in the farmer panel; the others sit in the box beside the menu.</summary>
    private const int InPanel = 4;
    private const int DefaultCount = 4;
    internal const string EnabledKey = "items.extrarings";
    internal const string CountKey = "items.ringslots";
    private static int Limit => ModEntry.Instance?.Config?.Cheats is { } settings
        ? ConfiguredLimit(settings) : DefaultCount;
    /// <summary>The place in the list "+2, +4, +6 ..." of the chosen number.</summary>
    internal static int SlotChoice(CheatSettings settings) => Math.Clamp((settings.Get(CountKey, DefaultCount) + 1) / 2, 1, Count / 2) - 1;
    private static int ConfiguredLimit(CheatSettings settings) =>
        OtherRings || settings.Get(EnabledKey) == 0 ? 0 : (SlotChoice(settings) + 1) * 2;

    // Places in the saved list. 0..3 worn and 4..7 the return queue date from the time of four rings and must keep that meaning;
    // the later rings follow behind them: worn 8..21, their return queue 22..35. The queue never gives equipment effects.
    private static int WornAt(int i) => i < InPanel ? i : InPanel + i;
    private static int QueueAt(int i) => i < InPanel ? InPanel + i : Count + i;
    private static Ring? Worn(Inventory? slots, int i) => At(slots, WornAt(i));
    private static Ring? Pending(Inventory? slots, int i) => At(slots, QueueAt(i));
    private static void Put(Inventory slots, int at, Ring? ring)
    {
        while (slots.Count <= at) slots.Add(null);
        slots[at] = ring;
    }
    private static bool Visible(Inventory? slots, int i, int limit) =>
        i < limit || Worn(slots, i) != null || Pending(slots, i) != null;

    internal static void ReturnDisabled(Farmer f)
    {
        if (f.CursorSlotItem != null) return;
        ReturnTrinket(f);
        var slots = Read(f);
        if (slots == null) return;
        int limit = Limit;
        bool moved = false;
        for (int i = Count - 1; i >= 0; --i)
        {
            if (i >= limit && Worn(slots, i) is { } old && Pending(slots, i) == null)
            {
                f.Equip<Ring>(old, null!, _ => Park(slots, i, old));
                moved = true;
            }
            TryReturn(slots, i, f.Items, f.MaxItems);
        }
        if (moved && Enumerable.Range(0, Count).Any(i => Pending(slots, i) != null))
            Game1.showRedMessage(Tr.T("Backpack full. Collect unequipped rings on the inventory page."));
    }

    private static void Park(Inventory slots, int i, Ring ring)
    {
        ring.onDetachedFromParent();
        slots[WornAt(i)] = null;
        Put(slots, QueueAt(i), ring);
    }

    private static void TryReturn(Inventory slots, int index, IList<Item> items, int max)
    {
        if (Pending(slots, index) is not { } ring) return;
        for (int i = 0; i < Math.Min(items.Count, max); ++i)
        {
            if (items[i] != null) continue;
            ring.onDetachedFromParent();
            slots[QueueAt(index)] = null;
            items[i] = ring;
            return;
        }
    }
    // The game may assign the saved multiplayer ID after constructing the farmer.
    private sealed class FarmerKey { public long Id; public string? Value; }
    private static readonly ConditionalWeakTable<Farmer, FarmerKey> Keys = new();
    private static string Key(Farmer f)
    {
        var key = Keys.GetOrCreateValue(f);
        if (key.Value == null || key.Id != f.UniqueMultiplayerID)
        {
            key.Id = f.UniqueMultiplayerID;
            key.Value = "K4rthus.StardewGCore/Rings/" + key.Id;
        }
        return key.Value;
    }

    private static Inventory? Read(Farmer f) =>
        f.team != null && f.team.globalInventories.TryGetValue(Key(f), out var slots) ? slots : null;

    private static Ring? At(Inventory? slots, int index) =>
        slots != null && index < slots.Count ? slots[index] as Ring : null;

    internal static void Install(Harmony h, IModHelper helper)
    {
        HarmonyMethod Hook(string name) => new(typeof(ExtraRings), name);
        void After(Type type, string method, string hook) =>
            h.Patch(AccessTools.Method(type, method), postfix: Hook(hook));

        After(typeof(Farmer), nameof(Farmer.GetEquippedItems), nameof(Equipment));
        After(typeof(Farmer), nameof(Farmer.GetEffectsOfRingMultiplier), nameof(Multiplier));
        After(typeof(Farmer), nameof(Farmer.isWearingRing), nameof(Wearing));
        After(typeof(Farmer), nameof(Farmer.getNumberOfWornRingsWithID), nameof(Number));
        After(typeof(Farmer), "updateCommon", nameof(Tick));
        After(typeof(GameLocation), "onMonsterKilled", nameof(Kill));
        helper.Events.GameLoop.SaveLoaded += (_, _) =>
        {
            var f = Game1.player;
            f.buffs.Dirty = true;
            var slots = Read(f);
            for (int i = 0; i < Count; ++i)
                Worn(slots, i)?.onEquip(f);
        };
        helper.Events.Player.Warped += (_, e) =>
        {
            if (!e.IsLocalPlayer) return;
            var slots = Read(e.Player);
            for (int i = 0; i < Count; ++i)
            {
                var ring = Worn(slots, i);
                ring?.onLeaveLocation(e.Player, e.OldLocation);
                ring?.onNewLocation(e.Player, e.NewLocation);
            }
        };

        OtherRings = helper.ModRegistry.IsLoaded(WearMoreRings);
        var page = typeof(InventoryPage);
        h.Patch(AccessTools.Method(page, "draw", new[] { typeof(SpriteBatch) }), prefix: Hook(nameof(BeforeDraw)), transpiler: Hook(nameof(BeforeCursor)), finalizer: Hook(nameof(AfterDraw)));
        h.Patch(AccessTools.Constructor(page, new[] { typeof(int), typeof(int), typeof(int), typeof(int) }),
            postfix: Hook(nameof(Layout)));
        h.Patch(AccessTools.Method(typeof(GameMenu), "draw", new[] { typeof(SpriteBatch) }),
            prefix: Hook(nameof(ExpandFrame)), finalizer: Hook(nameof(RestoreFrame)));
        After(page, "performHoverAction", nameof(Hover));
        foreach (string name in new[] { "receiveLeftClick", "receiveRightClick" })
            h.Patch(AccessTools.Method(page, name), prefix: Hook(nameof(Click)));
        SideOverlay.AfterGrid += DrawTight;
        PanelReady = true;
    }

    private static void Equipment(Farmer __instance, ref IEnumerable<Item> __result)
    {
        if (Read(__instance) is { Count: > 0 } slots)
            __result = __result.Concat(AllWorn(slots));
    }

    private static IEnumerable<Ring> AllWorn(Inventory slots)
    {
        for (int i = 0; i < Count && WornAt(i) < slots.Count; ++i)
            if (Worn(slots, i) is { } ring)
                yield return ring;
    }

    private static void Multiplier(Farmer __instance, string __0, ref int __result)
    {
        __result += Effects(Read(__instance), __0, true);
    }

    private static void Number(Farmer __instance, string __0, ref int __result)
    {
        __result += Effects(Read(__instance), __0, false);
    }

    private static int Effects(Inventory? slots, string id, bool multiplier)
    {
        if (slots == null) return 0;
        int total = 0;
        for (int i = 0; i < Count && WornAt(i) < slots.Count; ++i)
            if (Worn(slots, i) is { } ring)
                total += multiplier ? ring.GetEffectsOfRingMultiplier(id) : (ring.GetsEffectOfRing(id) ? 1 : 0);
        return total;
    }

    private static void Wearing(Farmer __instance, string __0, ref bool __result)
    {
        if (__result) return;
        __result = Effects(Read(__instance), __0, false) > 0;
    }

    private static void Tick(Farmer __instance, GameTime __0, GameLocation __1)
    {
        if (!__instance.IsLocalPlayer || __1 == null || Read(__instance) is not { } slots) return;
        for (int i = 0; i < Count && WornAt(i) < slots.Count; ++i)
            Worn(slots, i)?.update(__0, __1, __instance);
    }

    private static void Kill(GameLocation __instance, Farmer? __0, Monster __1)
    {
        if (__0 == null || Read(__0) is not { } slots) return;
        for (int i = 0; i < Count && WornAt(i) < slots.Count; ++i)
            Worn(slots, i)?.onMonsterSlay(__1, __instance, __0);
    }

    private static bool Click(InventoryPage __instance, int x, int y)
    {
        if (!PanelReady) return true;
        var look = LookOf(__instance);
        if (look.Tight && look.Opener.Contains(x, y))
        {
            boxOpen.Value = !boxOpen.Value;
            Game1.playSound("smallSelect");
            return false;
        }
        if (TrinketCell(look, 1).Contains(x, y)) return ClickTrinket(Game1.player);
        if (!Mastered && TrinketCell(look, 0).Contains(x, y)) return false;
        int i = HitCell(look, x, y);
        if (i < 0) return !(look.Tight && look.Strip.Contains(x, y)); // the open box lies over the backpack
        if (!Visible(Read(Game1.player), i, Limit)) { Game1.playSound("cancel"); return false; }
        var f = Game1.player;
        if (f.CursorSlotItem is not (null or Ring))
        {
            Game1.playSound("cancel");
            return false;
        }
        var incoming = f.CursorSlotItem as Ring;
        var existing = Read(f);
        if (Pending(existing, i) is { } pending)
        {
            if (incoming != null) { Game1.playSound("cancel"); return false; }
            pending.onDetachedFromParent();
            existing![QueueAt(i)] = null;
            f.CursorSlotItem = pending;
            Game1.playSound("smallSelect");
            return false;
        }
        if (i >= Limit && incoming != null) { Game1.playSound("cancel"); return false; }
        var old = Worn(existing, i);
        if (old == null && incoming == null) return false;
        var slots = f.team.GetOrCreateGlobalInventory(Key(f));
        if (Worn(slots, i) != old) return false;
        f.Equip<Ring>(old!, incoming!, value =>
        {
            f.CursorSlotItem = null;
            old?.onDetachedFromParent();
            value?.onDetachedFromParent();
            Put(slots, WornAt(i), value);
            f.CursorSlotItem = old;
        });
        Game1.playSound("crit");
        return false;
    }
}
