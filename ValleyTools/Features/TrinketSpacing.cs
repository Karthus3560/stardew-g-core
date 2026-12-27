using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewValley.Companions;

namespace ValleyTools.Features;

/// <summary>Move only the drawn sprite and shadow. The simulation, net positions,
/// combat targeting and trinket effect timers continue to use vanilla coordinates.</summary>
internal static class TrinketSpacing
{
    private const System.Reflection.BindingFlags PrivateInstance =
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    private static readonly System.Reflection.FieldInfo? Flit = typeof(FlyingCompanion).GetField("extraPosition", PrivateInstance);
    private static readonly System.Reflection.FieldInfo? Perched = typeof(FlyingCompanion).GetField("perching", PrivateInstance);
    private sealed class Pair { public Companion? Partner; public bool Reverse; }
    private static readonly ConditionalWeakTable<Companion, Pair> Sides = new();

    internal static void Install(Harmony harmony)
    {
        var transpiler = new HarmonyMethod(typeof(TrinketSpacing), nameof(DrawPositions));
        foreach (var type in new[] { typeof(FlyingCompanion), typeof(HungryFrogCompanion) })
            harmony.Patch(AccessTools.DeclaredMethod(type, "Draw"), transpiler: transpiler);
    }

    private static IEnumerable<CodeInstruction> DrawPositions(IEnumerable<CodeInstruction> instructions)
    {
        var getter = AccessTools.PropertyGetter(typeof(Companion), nameof(Companion.Position));
        var render = AccessTools.Method(typeof(TrinketSpacing), nameof(SpritePosition));
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(getter))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = render;
            }
            yield return instruction;
        }
    }

    private static Vector2 SpriteOffset(Companion pet)
    {
        var lift = new Vector2(0, -4 * pet.height);
        if (pet is not FlyingCompanion) return lift + new Vector2(0, -32);
        return Flit?.GetValue(pet) is Vector2 offset ? lift + offset : lift;
    }

    private static bool Anchored(Companion pet) => pet is FlyingCompanion bird && Perched?.GetValue(bird) is true;

    private static Vector2 SpritePosition(Companion pet)
    {
        var position = pet.Position;
        var owner = pet.Owner;
        if (owner == null || owner.trinketItems.Count != 2) return position;
        var a = owner.trinketItems[0]?.GetEffect()?.Companion;
        var b = owner.trinketItems[1]?.GetEffect()?.Companion;
        if (a == null || b == null || a == b || (pet != a && pet != b) ||
            a.Owner != owner || b.Owner != owner ||
            a is not (FlyingCompanion or HungryFrogCompanion) || b is not (FlyingCompanion or HungryFrogCompanion))
            return position;
        var left = a.Position + SpriteOffset(a);
        var right = b.Position + SpriteOffset(b);
        var pair = Sides.GetOrCreateValue(a);
        if (pair.Partner != b || Math.Abs(left.X - right.X) >= 72 || Math.Abs(left.Y - right.Y) >= 96)
        {
            pair.Partner = b;
            pair.Reverse = left.X > right.X;
        }
        position.X += pair.Reverse
            ? Separation(right, left, pet == b, Anchored(b), Anchored(a))
            : Separation(left, right, pet == a, Anchored(a), Anchored(b));
        return position;
    }

    // Slot order breaks ties. Keep the same sides as the two flight paths cross
    // overhead, releasing the spacing gradually once their altitude differs.
    private static float Separation(Vector2 a, Vector2 b, bool first, bool perchA, bool perchB)
    {
        float dy = Math.Abs(b.Y - a.Y);
        if (dy >= 96 || Math.Abs(b.X - a.X) >= 72) return 0;
        float dx = b.X - a.X;
        float gap = MathHelper.SmoothStep(72f, 0f, Math.Clamp((dy - 64f) / 32f, 0f, 1f));
        if (dx >= gap) return 0;
        float push = (gap - dx) * MathHelper.SmoothStep(1f, 0f, Math.Clamp((dy - 72f) / 24f, 0f, 1f));
        if (perchA != perchB)
            return first ? (perchA ? 0 : -push) : (perchB ? 0 : push);
        return first ? -push / 2 : push / 2;
    }
}
