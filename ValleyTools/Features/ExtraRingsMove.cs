using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Objects;
using ValleyTools.Framework;

namespace ValleyTools.Features;

/// <summary>Moving over from Wear More Rings. While that mod is installed it keeps every ring nested in one ring in the left slot;
/// without it, they would stay stuck in there. The rings go into the game's two slots, G-Core's extra slots, or the return queue.
/// When there isn't room for all of them they stay where they are, so none is ever dropped or lost.</summary>
internal static partial class ExtraRings
{
    private const string OtherRingsMap = WearMoreRings + "/slot-map";

    /// <summary>The nested ring Wear More Rings left behind (worn, or put in the backpack since), or null.</summary>
    private static CombinedRing? LeftBehind(Farmer f)
    {
        if (OtherRings || !f.modData.TryGetValue(OtherRingsMap, out string? map))
            return null;
        // its note lists the place of every ring inside: when that doesn't fit, this is a ring the player fused at the forge
        var places = Places(map).OrderBy(n => n).ToList();
        bool Fits(CombinedRing r) => places.SequenceEqual(Enumerable.Range(0, r.combinedRings.Count));
        foreach (var worn in new[] { f.leftRing.Value, f.rightRing.Value })
            if (worn is CombinedRing nest && Fits(nest))
                return nest;
        // the forge never puts more than two rings into one
        return f.Items.OfType<CombinedRing>().FirstOrDefault(r => r.combinedRings.Count > 2 && Fits(r));
    }

    private static IEnumerable<int> Places(string map) => map.Split(',').Select(p => int.TryParse(p, out int n) ? n : -1).Where(n => n >= 0);

    internal static bool CanMoveRings => PanelReady && Context.IsWorldReady && LeftBehind(Game1.player) != null;

    /// <summary>Unpack the rings. Returns how many found a place. Every ring has its place in the save before any ring's effect starts,
    /// so an error in one of them (say, from another mod's ring) can't lose the others.</summary>
    internal static int MoveRings()
    {
        var f = Game1.player;
        if (LeftBehind(f) is not { } nest)
            return 0;
        var rings = Places(f.modData[OtherRingsMap]).Select(n => nest.combinedRings[n]).Where(r => r != null).ToList();
        bool left = ReferenceEquals(f.leftRing.Value, nest), right = !left && ReferenceEquals(f.rightRing.Value, nest);
        if (left || right)
            Try(() => nest.onUnequip(f));

        int limit = Limit;
        var slots = f.team.GetOrCreateGlobalInventory(Key(f));
        while (slots.Count < Count * 2)
            slots.Add(null);
        // where everything goes, decided before anything moves
        var plan = new List<(Ring Ring, Action Put, bool Worn)>();
        bool leftFree = left || f.leftRing.Value == null, rightFree = right || f.rightRing.Value == null;
        var taken = new HashSet<int>();
        bool Free(int i) => !taken.Contains(i) && Worn(slots, i) == null && Pending(slots, i) == null;
        foreach (var ring in rings)
        {
            if (leftFree)
            {
                leftFree = false;
                plan.Add((ring, () => f.leftRing.Value = ring, true));
            }
            else if (rightFree)
            {
                rightFree = false;
                plan.Add((ring, () => f.rightRing.Value = ring, true));
            }
            else if (FirstFree(i => i < limit && Free(i)) is { } worn)
            {
                taken.Add(worn);
                plan.Add((ring, () => Put(slots, WornAt(worn), ring), true));
            }
            else if (FirstFree(Free) is { } queue)
            {
                taken.Add(queue);
                plan.Add((ring, () => Put(slots, QueueAt(queue), ring), false));
            }
        }
        if (plan.Count < rings.Count)
        {
            // not even the return queue has room: leave the rings together until there is
            if (left || right)
                Try(() => nest.onEquip(f));
            return 0;
        }

        nest.combinedRings.Clear();
        if (left)
            f.leftRing.Value = null;
        else if (right)
            f.rightRing.Value = null;
        else
            f.Items[f.Items.IndexOf(nest)] = null;
        foreach (var (ring, put, _) in plan)
        {
            ring.onDetachedFromParent();
            put();
        }
        f.modData.Remove(OtherRingsMap);
        foreach (var (ring, _, worn) in plan)
            if (worn)
                Try(() => ring.onEquip(f));
        f.buffs.Dirty = true;
        ModEntry.Instance.Monitor.Log($"Moved {plan.Count} rings over from Wear More Rings.", LogLevel.Info);
        return plan.Count;
    }

    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            ModEntry.Instance.Monitor.Log($"A ring caused an error while moving over from Wear More Rings: {ex}", LogLevel.Warn);
        }
    }

    private static int? FirstFree(Func<int, bool> free)
    {
        for (int i = 0; i < Count; i++)
            if (free(i))
                return i;
        return null;
    }

    /// <summary>With Extra rings on, the move happens by itself.</summary>
    internal static void MoveRingsIfOn()
    {
        if (Limit == 0 || !CanMoveRings)
            return;
        int moved = MoveRings();
        if (moved > 0)
            Game1.showGlobalMessage(string.Format(Tr.T("{0} rings moved over from Wear More Rings."), moved));
    }
}
