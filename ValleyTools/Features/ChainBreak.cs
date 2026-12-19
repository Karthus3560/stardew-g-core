using System;
using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Tools;

namespace ValleyTools.Features
{
    /// <summary>Chain break: breaking a rock with your pickaxe also breaks the rocks touching it. Each one is a real pickaxe hit, so drops, XP, ladders and stats are the game's own.</summary>
    internal static class ChainBreak
    {
        internal const string Key = "tools.chainbreak";

        internal const string KeyCount = "tools.chainbreak.count";
        internal const string KeyRange = "tools.chainbreak.range";
        internal const string KeyKind = "tools.chainbreak.kind";
        internal const string KeyEnergy = "tools.chainbreak.energy";

        /// <summary>One step on the "per swing" sliders (Chain break and Chain chop).</summary>
        internal const int CountStep = 5;
        internal const int DefaultCount = 40;

        /// <summary>The end of the range sliders: no limit.</summary>
        internal const int RangeNoLimit = 21;

        internal static readonly string[] Kinds = { "Everything", "Ore and gems", "Same kind" };

        private static CheatSettings S => ModEntry.Instance.Config.Cheats;

        /// <summary>The most rocks one swing breaks, the one you hit included.</summary>
        private static int Cap => Math.Max(1, S.Get(KeyCount, DefaultCount));

        internal static bool On => ModEntry.Instance.Config.Cheats.Get(Key) != 0;

        /// <summary>False when the game patch failed or the feature was switched off after an error.</summary>
        internal static bool Working { get; private set; }

        /// <summary>Your swing is being watched for the rock it breaks.</summary>
        private static bool listening;

        /// <summary>The rock your current swing broke, if it broke one.</summary>
        private static Vector2? broken;

        /// <summary>What kind of rock that was (see <see cref="KindOf"/>).</summary>
        private static string brokenKind = "";

        /// <summary>The rest of the chain is being hit.</summary>
        private static bool running;

        public static void Apply(Harmony harmony, IMonitor monitor)
        {
            try
            {
                harmony.Patch(AccessTools.Method(typeof(Pickaxe), nameof(Pickaxe.DoFunction)),
                    prefix: new HarmonyMethod(typeof(ChainBreak), nameof(Swing_Prefix)),
                    postfix: new HarmonyMethod(typeof(ChainBreak), nameof(Swing_Postfix)),
                    finalizer: new HarmonyMethod(typeof(ChainBreak), nameof(Swing_Finalizer)));
                harmony.Patch(AccessTools.Method(typeof(GameLocation), nameof(GameLocation.OnStoneDestroyed)),
                    postfix: new HarmonyMethod(typeof(ChainBreak), nameof(StoneDestroyed_Postfix)));
                Working = true;
            }
            catch (Exception ex)
            {
                monitor.Log($"Feature '{Key}' disabled: its game patch failed.\n{ex}", LogLevel.Warn);
            }
        }

        private static void Swing_Prefix(Pickaxe __instance, Farmer who)
        {
            if (running)
                return;
            broken = null;
            listening = Working && On && Patches.YourSwing(__instance, who);
        }

        private static void StoneDestroyed_Postfix(string stoneId, int x, int y)
        {
            if (!listening || running || broken != null)
                return;
            broken = new Vector2(x, y);
            brokenKind = KindOf(stoneId);
        }

        private static void Swing_Postfix(Pickaxe __instance, GameLocation location, int power, Farmer who)
        {
            if (running || !listening || broken is not { } start)
                return;
            running = true;
            float share = Math.Clamp(S.Get(KeyEnergy), 0, 100) / 100f, cost = 0f;
            int toolPower = who.toolPower.Value;
            try
            {
                foreach (var tile in Connected(location, start, brokenKind))
                {
                    if (share > 0f && cost > 0f && who.Stamina < cost * share + 1f)
                        break; // out of energy: stop here instead of wearing you out
                    if (!location.objects.TryGetValue(tile, out var rock) || !rock.IsBreakableStone())
                        continue;
                    rock.MinutesUntilReady = 1;
                    float stamina = who.Stamina;
                    // aimed at the middle of the tile, so the game's hit lands on this rock and no other
                    __instance.DoFunction(location, (int)tile.X * 64 + 32, (int)tile.Y * 64 + 32, power, who);
                    // the hit took its normal energy (with your energy settings): keep only the share the slider asks for
                    cost = Math.Max(0f, stamina - who.Stamina);
                    who.Stamina = stamina - cost * share;
                }
            }
            catch (Exception ex)
            {
                Working = false;
                ModEntry.Instance.Monitor.Log($"Feature '{Key}' disabled after an error.\n{ex}", LogLevel.Error);
            }
            finally
            {
                who.toolPower.Value = toolPower;
                running = false;
            }
        }

        private static void Swing_Finalizer()
        {
            if (!running)
            {
                listening = false;
                broken = null;
            }
        }

        /// <summary>Rocks that count as the same kind share this name: ore by what it drops, all plain rocks together, and a modded rock by its own id.</summary>
        private static string KindOf(string? id)
            => id == null ? PlainRock
                : id is "44" or "46" ? id // gem node and mystic stone
                : MinesCombatExtras.StoneDrops.TryGetValue(id, out string? drop) ? drop
                : int.TryParse(id, out _) ? PlainRock
                : id;

        private const string PlainRock = "rock";

        /// <summary>Rocks touching the broken one (corners count), and the ones touching those, nearest first, within the limits set in the menu.</summary>
        private static List<Vector2> Connected(GameLocation location, Vector2 start, string kind)
        {
            int cap = Cap, range = S.Get(KeyRange, RangeNoLimit), which = S.Get(KeyKind);
            if (range >= RangeNoLimit)
                range = int.MaxValue;
            var found = new List<Vector2>();
            var seen = new HashSet<Vector2> { start };
            var queue = new Queue<Vector2>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var at = queue.Dequeue();
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (found.Count >= cap - 1)
                            return found;
                        var tile = new Vector2(at.X + dx, at.Y + dy);
                        if (Math.Max(Math.Abs(tile.X - start.X), Math.Abs(tile.Y - start.Y)) > range)
                            continue;
                        if (!seen.Add(tile) || !location.objects.TryGetValue(tile, out var obj) || obj == null || !obj.IsBreakableStone())
                            continue;
                        if (which != 0)
                        {
                            string here = KindOf(obj.ItemId);
                            if (which == 1 ? here == PlainRock : here != kind)
                                continue;
                        }
                        found.Add(tile);
                        queue.Enqueue(tile);
                    }
                }
            }
            return found;
        }
    }
}
