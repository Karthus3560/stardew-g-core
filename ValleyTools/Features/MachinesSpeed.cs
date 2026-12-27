using System;
using System.Linq;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Machines page: how fast machines work (all of them, or one type), and lightning rods that hand in their batteries.</summary>
    internal sealed partial class MachinesModule
    {
        private const string SpeedKey = "machines.speed";
        /// <summary>Per machine type: 0 = like all machines, 1 = normal, 2 and up = faster.</summary>
        private const string SpeedPrefix = "machines.speed.";
        private const string BatteryKey = "machines.batteries";
        private const string RodId = "(BC)9";

        private static readonly float[] Speeds = { 1f, 1.25f, 1.5f, 2f, 3f, 4f, 5f, 10f };

        public override void Patch(Harmony harmony)
        {
            this.TryPatch(SpeedKey, () => harmony.Patch(
                AccessTools.Method(typeof(SObject), nameof(SObject.OutputMachine)),
                postfix: new HarmonyMethod(typeof(MachinesModule), nameof(OutputMachine_Postfix))));
            this.TryPatch(SpeedKey + ".tapper", () => harmony.Patch(
                AccessTools.Method(typeof(Tree), nameof(Tree.UpdateTapperProduct)),
                prefix: new HarmonyMethod(typeof(MachinesModule), nameof(Tapper_Prefix)), postfix: new HarmonyMethod(typeof(MachinesModule), nameof(Tapper_Postfix))));
            instance = this;
        }

        private static MachinesModule instance = null!;

        private static float SpeedOf(string qid)
        {
            int own = Val(SpeedPrefix + qid);
            return Speeds[Math.Clamp(own > 0 ? own - 1 : Val(SpeedKey), 0, Speeds.Length - 1)];
        }

        /// <summary>Whole ten-minute steps, and never below one: a machine that worked still takes a moment.</summary>
        private static int Faster(int minutes, float speed) => Math.Max(10, (int)Math.Round(minutes / speed / 10f) * 10);

        private static void OutputMachine_Postfix(SObject __instance, bool __result, bool probe, bool heldObjectOnly)
        {
            if (!__result || probe || heldObjectOnly || !Context.IsMainPlayer)
                return;
            Guard(instance, SpeedKey, () =>
            {
                float speed = SpeedOf(__instance.QualifiedItemId);
                if (speed <= 1f)
                    return;
                if (__instance is Cask cask)
                    cask.agingRate.Value *= speed; // casks count days, not minutes
                else if (__instance.MinutesUntilReady > 10)
                    __instance.MinutesUntilReady = Faster(__instance.MinutesUntilReady, speed);
            });
        }

        private static void Tapper_Prefix(SObject tapper, out SObject? __state) => __state = tapper?.heldObject.Value;

        private static void Tapper_Postfix(SObject tapper, SObject? __state)
        {
            if (tapper?.heldObject.Value == null || ReferenceEquals(tapper.heldObject.Value, __state) || !Context.IsMainPlayer)
                return;
            Guard(instance, SpeedKey + ".tapper", () =>
            {
                float speed = SpeedOf(tapper.QualifiedItemId);
                if (speed > 1f && tapper.MinutesUntilReady > 10)
                    tapper.MinutesUntilReady = Faster(tapper.MinutesUntilReady, speed);
            });
        }

        private static string SpeedText(int step) => step == 0 ? "Normal" : $"x{Speeds[Math.Clamp(step, 0, Speeds.Length - 1)]:0.##}";

        private MenuOption SpeedRow() => Slider(SpeedKey, "Machine speed", 0, Speeds.Length - 1, 0, SpeedText,
            "How fast every machine works, modded ones, tappers and casks too. It counts for what you load from now on; work already going keeps its time. Each machine type below can have its own speed. In co-op it counts for machines the host loads.",
            "machine speed faster keg furnace time all", hostOnly: true, icon: Mod.Icons.ContainsKey("machinespeed") ? "machinespeed" : "machineaura", available: () => this.IsPatched(SpeedKey) && !On(AllKey));

        private MenuOption TypeSpeedRow(string qid, string name) => Slider(SpeedPrefix + qid, Tr.F($"{name}: speed"), 0, Speeds.Length, 0, v => v == 0 ? Tr.T("Like all") : SpeedText(v - 1),
            Tr.F($"How fast every {name} works, for what you load from now on. Like all: follows Machine speed at the top."),
            $"{name} machine speed faster {qid}", hostOnly: true, icon: "item:" + qid, available: () => this.IsPatched(SpeedKey) && !On(AllKey) && !On(TypeKey(qid)));

        /************ lightning rods ************/

        private static MenuOption BatteryRow() => Toggle(BatteryKey, "Collect battery packs",
            "Battery packs that are ready in lightning rods, anywhere, go to your harvest chest by themselves (pick it on the Farm page). When the chest is full they stay in the rods.",
            "battery pack lightning rod collect auto storm", hostOnly: true, icon: Mod.Icons.ContainsKey("batterycollect") ? "batterycollect" : "item:(O)787");

        internal static int CollectBatteries()
        {
            int n = 0;
            Chest? chest = null;
            Utility.ForEachLocation(location =>
            {
                foreach (var rod in location.objects.Values)
                {
                    if (rod.QualifiedItemId != RodId || !rod.readyForHarvest.Value || rod.heldObject.Value is not { } battery)
                        continue;
                    chest ??= FarmActions.HarvestChest();
                    if (chest == null || FarmActions.StoreInChest(chest, battery) != null)
                        return false;
                    rod.heldObject.Value = null;
                    rod.readyForHarvest.Value = false;
                    rod.showNextIndex.Value = false;
                    n++;
                }
                return true;
            });
            if (n > 0)
                FarmActions.Notify(n == 1 ? Tr.T("A battery pack went to your harvest chest.") : Tr.F($"{n} battery packs went to your harvest chest."));
            return n;
        }
    }
}
