using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Monsters;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;

namespace ValleyTools.Features
{
    /// <summary>The Harmony patches Stardew G-Core needs. Each one is applied and run inside try/catch:
    /// if a patch fails, only its own feature is switched off (shown as "unavailable" in the menu).</summary>
    internal static class Patches
    {
        private static IMonitor monitor = null!;
        private static readonly HashSet<string> active = new();

        public const string Xp = "xp";
        public const string AreaTools = "area-tools";
        public const string Scythe = "scythe";
        public const string SkipGrass = "skip-grass";
        public const string Trees = "trees";
        public const string Clumps = "clumps";
        public const string GiantCrops = "giant-crops";
        public const string Stones = "stones";
        public const string Damage = "damage";
        public const string Hurt = "hurt";

        /// <summary>Set while the skill editor grants XP, so the multiplier doesn't apply to it.</summary>
        public static bool BypassXp { get; set; }

        public static bool XpPatched => IsActive(Xp);

        public static bool IsActive(string key) => active.Contains(key);

        private static CheatSettings S => ModEntry.Instance.Config.Cheats;

        public static void Apply(string id, IMonitor log)
        {
            monitor = log;
            var h = new Harmony(id);

            Try(Xp, () => h.Patch(AccessTools.Method(typeof(Farmer), nameof(Farmer.gainExperience)), prefix: Hook(nameof(GainExperience_Prefix))));
            Try(AreaTools, () => h.Patch(AccessTools.Method(typeof(Tool), "tilesAffected"), postfix: Hook(nameof(TilesAffected_Postfix))));
            Try(Scythe, () => h.Patch(AccessTools.Method(typeof(MeleeWeapon), nameof(MeleeWeapon.DoDamage)), postfix: Hook(nameof(DoDamage_Postfix))));
            Try(SkipGrass, () => h.Patch(AccessTools.Method(typeof(Grass), nameof(Grass.performToolAction)), prefix: Hook(nameof(Grass_Prefix))));
            Try(Trees, () => h.Patch(AccessTools.Method(typeof(Tree), nameof(Tree.performToolAction)), prefix: Hook(nameof(Tree_Prefix))));
            Try(Clumps, () => h.Patch(AccessTools.Method(typeof(ResourceClump), nameof(ResourceClump.performToolAction)), prefix: Hook(nameof(Hardness_Prefix)), finalizer: Hook(nameof(Hardness_Finalizer))));
            Try(GiantCrops, () => h.Patch(AccessTools.Method(typeof(GiantCrop), nameof(GiantCrop.performToolAction)), prefix: Hook(nameof(Hardness_Prefix)), finalizer: Hook(nameof(Hardness_Finalizer))));
            Try(Stones, () => h.Patch(AccessTools.Method(typeof(Pickaxe), nameof(Pickaxe.DoFunction)), prefix: Hook(nameof(Pickaxe_Prefix))));
            Try(Damage, () => h.Patch(
                AccessTools.Method(typeof(GameLocation), nameof(GameLocation.damageMonster), new[] { typeof(Rectangle), typeof(int), typeof(int), typeof(bool), typeof(float), typeof(int), typeof(float), typeof(float), typeof(bool), typeof(Farmer), typeof(bool) }),
                prefix: Hook(nameof(DamageMonster_Prefix))));
            Try(Hurt, () => h.Patch(AccessTools.Method(typeof(Farmer), nameof(Farmer.takeDamage)), prefix: Hook(nameof(TakeDamage_Prefix))));

            ChainBreak.Apply(h, monitor);

            monitor.Log($"Patches active: {string.Join(", ", active)}", LogLevel.Trace);
        }

        private static HarmonyMethod Hook(string name) => new(typeof(Patches), name);

        private static void Try(string key, Action patch)
        {
            try
            {
                patch();
                active.Add(key);
            }
            catch (Exception ex)
            {
                monitor.Log($"Feature '{key}' disabled: its game patch failed.\n{ex}", LogLevel.Warn);
            }
        }

        /// <summary>Run patch code; on error switch the feature off instead of breaking the game.</summary>
        private static void Guard(string key, Action body)
        {
            if (!active.Contains(key))
                return;
            try
            {
                body();
            }
            catch (Exception ex)
            {
                active.Remove(key);
                monitor.Log($"Feature '{key}' disabled after an error.\n{ex}", LogLevel.Error);
            }
        }

        /************ XP ************/

        private static void GainExperience_Prefix(Farmer __instance, int which, ref int howMuch)
        {
            if (BypassXp || howMuch <= 0)
                return;
            int amount = howMuch;
            Guard(Xp, () =>
            {
                int q = S.XpQuarters;
                if (q != 4 && __instance.IsLocalPlayer)
                    amount = Math.Max(1, (int)Math.Round(amount * q / 4f));
                if (__instance.IsLocalPlayer)
                    amount = PlayerLife.WithStars(__instance, which, amount);
            });
            howMuch = amount;
        }

        /************ area hoe / watering can ************/

        private static void TilesAffected_Postfix(Tool __instance, Vector2 tileLocation, Farmer who, ref List<Vector2> __result)
        {
            var result = __result;
            Guard(AreaTools, () =>
            {
                int size = __instance switch
                {
                    Hoe => S.HoeArea,
                    WateringCan => S.WaterArea,
                    _ => 0,
                };
                if (HandyModule.Working)
                    size = 0; // a dragged box keeps to its own tiles
                if (size <= 0 || who == null || !who.IsLocalPlayer)
                    return;
                var location = who.currentLocation;
                var set = new HashSet<Vector2>(result);
                for (int dx = -size; dx <= size; dx++)
                {
                    for (int dy = -size; dy <= size; dy++)
                    {
                        var tile = new Vector2(tileLocation.X + dx, tileLocation.Y + dy);
                        if (set.Contains(tile))
                            continue;
                        // the hoe only touches safe tiles: never chests, machines, saplings or paths
                        if (__instance is Hoe && location != null && !PowerFeatures.SafeForHoe(location, tile))
                            continue;
                        set.Add(tile);
                        result.Add(tile);
                    }
                }
            });
        }

        /************ scythe sweep ************/

        private static void DoDamage_Postfix(MeleeWeapon __instance, GameLocation location, Farmer who)
            => Guard(Scythe, () => PowerFeatures.ScytheSweep(__instance, location, who));

        /// <summary>"Scythe skips grass": the scythe's own swing (not only the sweep) leaves grass alone. Swords, bombs and other tools still cut it.</summary>
        private static bool Grass_Prefix(Tool t, int explosion, ref bool __result)
        {
            bool skip = false;
            Guard(SkipGrass, () => skip = explosion <= 0 && t is MeleeWeapon weapon && weapon.isScythe() && PowerFeatures.SkipGrassOn);
            if (!skip)
                return true;
            __result = false;
            return false;
        }

        /************ one-hit trees + chain chop ************/

        private static bool chaining;

        /// <summary>Run something that chops trees without setting off another Chain chop.</summary>
        internal static void WhileChaining(Action action)
        {
            bool was = chaining;
            chaining = true;
            try
            {
                action();
            }
            finally
            {
                chaining = was;
            }
        }

        /// <summary>Set while a Junimo of the crew swings its tool and "Crew uses my tool cheats" is off: your tool cheats then leave the hit alone.</summary>
        internal static bool CrewSwing;

        /// <summary>Set by a helper mod while its crew swings and should share your tool cheats (see <see cref="NotYourTool"/>).</summary>
        internal static bool CrewShare;

        /// <summary>A tool the player isn't holding (not the current tool, not in the backpack): a helper mod's own axe or pickaxe
        /// that names you as its last user (Onionlings does). Your tool cheats leave its hits alone unless <see cref="CrewShare"/> is set.</summary>
        private static bool NotYourTool(Tool t, Farmer who)
        {
            if (CrewShare || ReferenceEquals(t, who.CurrentTool))
                return false;
            foreach (var item in who.Items)
            {
                if (ReferenceEquals(item, t))
                    return false;
            }
            return true;
        }

        /// <summary>Whether this swing is the player's own: not a helper's, not Auto-mine's, not one hit of a running chain.</summary>
        internal static bool YourSwing(Tool t, Farmer who)
            => !chaining && who != null && who.IsLocalPlayer && !CrewSwing && !NotYourTool(t, who);

        private static void Tree_Prefix(Tree __instance, Tool t, int explosion, Vector2 tileLocation)
        {
            Guard(Trees, () =>
            {
                if (t == null || explosion > 0 || __instance.health.Value <= -99f)
                    return;
                var who = t.getLastFarmerToUse();
                if (who == null || !who.IsLocalPlayer || CrewSwing || NotYourTool(t, who))
                    return;

                if (S.OneHitDestroy && __instance.health.Value > 1f)
                    __instance.health.Value = 1f;

                if (S.ChainChop && !chaining && t is Axe && !__instance.stump.Value && __instance.growthStage.Value >= 5)
                {
                    chaining = true;
                    try
                    {
                        PowerFeatures.ChainChop(__instance, t, tileLocation);
                    }
                    finally
                    {
                        chaining = false;
                    }
                }
            });
        }

        /************ boulders, logs, stumps, giant crops ************/

        private static void Hardness_Prefix(TerrainFeature __instance, Tool t, ref int __state)
        {
            __state = -1;
            if (t == null)
                return;
            int saved = -1;
            string key = __instance is GiantCrop ? GiantCrops : Clumps;
            Guard(key, () =>
            {
                var who = t.getLastFarmerToUse();
                if (who != null && !who.IsLocalPlayer || CrewSwing || who != null && NotYourTool(t, who))
                    return;
                if (S.IgnoreToolTier || S.OneHitDestroy)
                {
                    saved = t.UpgradeLevel;
                    t.UpgradeLevel = Math.Max(t.UpgradeLevel, 4);
                }
                if (S.OneHitDestroy)
                {
                    if (__instance is GiantCrop crop)
                    {
                        if (crop.health.Value > 0.5f)
                            crop.health.Value = 0.5f;
                    }
                    else if (__instance is ResourceClump clump && clump.health.Value > 0.5f)
                        clump.health.Value = 0.5f;
                }
            });
            __state = saved;
        }

        private static Exception? Hardness_Finalizer(Tool t, int __state, Exception? __exception)
        {
            if (t != null && __state >= 0)
                t.UpgradeLevel = __state;
            return __exception;
        }

        /************ one-hit stones ************/

        private static void Pickaxe_Prefix(GameLocation location, int x, int y, Farmer who)
        {
            Guard(Stones, () =>
            {
                if (!S.OneHitDestroy || who == null || !who.IsLocalPlayer || CrewSwing)
                    return;
                if (location.Objects.TryGetValue(new Vector2(x / 64, y / 64), out var obj) && obj.IsBreakableStone() && obj.MinutesUntilReady > 1)
                    obj.MinutesUntilReady = 1;
            });
        }

        /************ combat ************/

        private static void DamageMonster_Prefix(ref int minDamage, ref int maxDamage, ref float critChance, ref float critMultiplier, Farmer who)
        {
            if (who == null || !who.IsLocalPlayer || !active.Contains(Damage))
                return;
            try
            {
                var s = S;
                if (s.OneHitKill)
                {
                    minDamage = maxDamage = 999_999;
                    return;
                }
                if (s.DamageMultiplier > 1)
                {
                    minDamage = (int)Math.Min(int.MaxValue / 4L, (long)minDamage * s.DamageMultiplier);
                    maxDamage = (int)Math.Min(int.MaxValue / 4L, (long)maxDamage * s.DamageMultiplier);
                }
                if (s.CritChanceBonus > 0)
                    critChance = Math.Min(1f, critChance + s.CritChanceBonus / 100f);
                if (s.CritPowerQuarters != 4)
                    critMultiplier *= s.CritPowerQuarters / 4f;
            }
            catch (Exception ex)
            {
                active.Remove(Damage);
                monitor.Log($"Combat powers disabled after an error.\n{ex}", LogLevel.Error);
            }
        }

        private static bool TakeDamage_Prefix(Farmer __instance, Monster damager)
        {
            if (!active.Contains(Hurt))
                return true;
            try
            {
                return !(S.Untouchable && __instance.IsLocalPlayer);
            }
            catch
            {
                active.Remove(Hurt);
                return true;
            }
        }

        public static IEnumerable<string> Active => active.ToList();
    }
}
