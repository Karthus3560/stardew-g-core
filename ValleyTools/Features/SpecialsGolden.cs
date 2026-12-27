using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using StardewValley;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>
    /// Golden touch: which ground items may be doubled. Only drops made on this computer while the game is producing
    /// something (a crop, a tree, a rock, a dig, a monster, a barrel, a trash can) are noted as fresh. Everything else on
    /// the ground (dropped or thrown by a player, left over from a full bag, a broken machine or chest and what was in it,
    /// anything that came from another player's game) was never noted, so it can't be doubled.
    /// </summary>
    internal sealed partial class SpecialsModule
    {
        /// <summary>Fresh drops, with the one item id among them that only hands back what was planted ("" for none).</summary>
        private static readonly ConditionalWeakTable<Debris, string> freshDrops = new();

        /// <summary>What the game is doing right now, innermost last: producing or not, and the planted item it may hand back.</summary>
        private static readonly Stack<(bool Making, string Planted)> making = new();

        /// <summary>Whether this ground item is a new drop, not something that was in a bag, a chest or placed in the world.</summary>
        internal static bool IsFreshDrop(Debris debris)
        {
            if (!freshDrops.TryGetValue(debris, out string? planted))
                return false;
            if (planted.Length == 0)
                return true;
            string? id = debris.item?.QualifiedItemId ?? ItemRegistry.QualifyItemId(debris.itemId.Value);
            return id != planted;
        }

        /// <summary>Run a G-Core action whose drops are new items (a cut bush's wood, fruit shaken off by the wind).</summary>
        internal static void MakeDrops(Action action)
        {
            making.Push((true, ""));
            try
            {
                action();
            }
            finally
            {
                EndMaking();
            }
        }

        private static void PatchGoldenSources(Harmony harmony)
        {
            static HarmonyMethod H(string name) => new(typeof(SpecialsModule), name);
            var made = H(nameof(Making_Prefix));
            var kept = H(nameof(NotMaking_Prefix));
            var end = H(nameof(EndMaking));

            // every class of the game that has its own version of the method (the mines, the volcano, the island...)
            void Each(Type root, string method, HarmonyMethod prefix)
            {
                var found = root.Assembly.GetTypes().Where(root.IsAssignableFrom)
                    .SelectMany(AccessTools.GetDeclaredMethods)
                    .Where(m => m.Name == method && !m.IsAbstract && !m.IsStatic)
                    .ToList();
                if (found.Count == 0)
                    throw new MissingMethodException(root.Name, method);
                foreach (var m in found)
                    harmony.Patch(m, prefix: prefix, finalizer: end);
            }

            // every new ground item sets up its pieces here. Not the constructors: they're so small that a game method patched
            // by another mod can have its own copy of them built in, and a patch on them would never run there.
            harmony.Patch(AccessTools.Method(typeof(Debris), nameof(Debris.InitializeChunks)), postfix: H(nameof(NewDebris_Postfix)));

            Each(typeof(Crop), nameof(Crop.harvest), made);
            Each(typeof(HoeDirt), nameof(HoeDirt.performToolAction), made);
            Each(typeof(Grass), nameof(Grass.performToolAction), made);
            Each(typeof(GiantCrop), nameof(GiantCrop.performToolAction), made);
            Each(typeof(ResourceClump), nameof(ResourceClump.performToolAction), made);
            Each(typeof(ResourceClump), nameof(ResourceClump.destroy), made);
            foreach (string method in new[] { nameof(Tree.performToolAction), nameof(Tree.tickUpdate), nameof(Tree.shake), nameof(Tree.instantDestroy) })
                Each(typeof(Tree), method, made);
            foreach (string method in new[] { nameof(FruitTree.performToolAction), nameof(FruitTree.tickUpdate), nameof(FruitTree.shake) })
                Each(typeof(FruitTree), method, H(nameof(FruitTree_Prefix)));
            Each(typeof(Bush), nameof(Bush.shake), made); // cutting a tea bush only hands the sapling back, so that isn't listed

            foreach (string method in new[] { nameof(GameLocation.OnStoneDestroyed), nameof(GameLocation.monsterDrop), nameof(GameLocation.digUpArtifactSpot), nameof(GameLocation.checkForBuriedItem), nameof(GameLocation.CheckGarbage) })
                Each(typeof(GameLocation), method, made);
            Each(typeof(BreakableContainer), nameof(BreakableContainer.releaseContents), made);
            Each(typeof(SObject), nameof(SObject.cutWeed), made);
            Each(typeof(SObject), nameof(SObject.performToolAction), H(nameof(ObjectHit_Prefix)));
            Each(typeof(SObject), nameof(SObject.onExplosion), H(nameof(ObjectHit_Prefix)));

            // these give back what a player put there, also when they run inside one of the above
            Each(typeof(SObject), nameof(SObject.performRemoveAction), kept);
            Each(typeof(Tree), "performSeedDestroy", kept);
        }

        private static void Making_Prefix() => making.Push((true, ""));

        private static void NotMaking_Prefix() => making.Push((false, ""));

        /// <summary>Fruit and wood are new; the sapling a fruit tree gives back isn't.</summary>
        private static void FruitTree_Prefix(FruitTree __instance) => making.Push((true, "(O)" + __instance.treeId.Value));

        /// <summary>Weeds, twigs, stones, dig spots and supply crates make new drops; anything else is a placed object.</summary>
        private static void ObjectHit_Prefix(SObject __instance)
            => making.Push((__instance.IsWeeds() || __instance.IsTwig() || __instance.IsBreakableStone()
                || __instance.QualifiedItemId is "(O)590" or "(O)SeedSpot"
                || (__instance.Name ?? "").Contains("SupplyCrate"), ""));

        private static void EndMaking()
        {
            if (making.Count > 0)
                making.Pop();
        }

        private static void NewDebris_Postfix(Debris __instance)
        {
            if (making.Count > 0 && making.Peek() is { Making: true } now)
                freshDrops.AddOrUpdate(__instance, now.Planted);
        }
    }
}
