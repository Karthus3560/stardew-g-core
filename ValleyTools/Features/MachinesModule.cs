using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Objects;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Machines page: every machine type you have placed (vanilla and modded), grouped by kind, each with its own
    /// "finish instantly" switch; plus all machines at once and a machine aura that finishes the ones near you.</summary>
    internal sealed partial class MachinesModule : FeatureModule
    {
        /// <summary>All machines at once (the key the old Items page row used, so saved settings carry over).</summary>
        private const string AllKey = "items.instantmachines";
        private const string AuraKey = "machines.aura";
        private const string ShowAllKey = "machines.showall";
        /// <summary>Per machine type: "machines.instant.(BC)12".</summary>
        private const string TypePrefix = "machines.instant.";

        private const string ArtisanGroup = "Artisan goods";
        private const string RefiningGroup = "Refining & crafting";
        private const string NatureGroup = "Farm & nature";
        private const string OtherGroup = "Other machines";
        private const string ModdedGroup = "From other mods";
        private static readonly string[] GroupOrder = { ArtisanGroup, RefiningGroup, NatureGroup, OtherGroup, ModdedGroup };

        private static readonly Dictionary<string, string> VanillaGroups = new()
        {
            // artisan goods
            ["(BC)12"] = ArtisanGroup, ["(BC)15"] = ArtisanGroup, ["(BC)16"] = ArtisanGroup, ["(BC)17"] = ArtisanGroup,
            ["(BC)19"] = ArtisanGroup, ["(BC)24"] = ArtisanGroup, ["(BC)163"] = ArtisanGroup, ["(BC)246"] = ArtisanGroup,
            ["(BC)Dehydrator"] = ArtisanGroup, ["(BC)FishSmoker"] = ArtisanGroup,
            // refining & crafting
            ["(BC)13"] = RefiningGroup, ["(BC)HeavyFurnace"] = RefiningGroup, ["(BC)114"] = RefiningGroup, ["(BC)20"] = RefiningGroup,
            ["(BC)25"] = RefiningGroup, ["(BC)90"] = RefiningGroup, ["(BC)182"] = RefiningGroup, ["(BC)21"] = RefiningGroup,
            ["(BC)265"] = RefiningGroup, ["(BC)BaitMaker"] = RefiningGroup, ["(BC)158"] = RefiningGroup, ["(BC)117"] = RefiningGroup,
            // farm & nature
            ["(BC)10"] = NatureGroup, ["(BC)105"] = NatureGroup, ["(BC)264"] = NatureGroup, ["(BC)154"] = NatureGroup,
            ["(BC)DeluxeWormBin"] = NatureGroup, ["(BC)MushroomLog"] = NatureGroup, ["(BC)128"] = NatureGroup, ["(BC)9"] = NatureGroup,
            ["(BC)231"] = NatureGroup, ["(BC)101"] = NatureGroup, ["(BC)254"] = NatureGroup, ["(BC)156"] = NatureGroup,
            ["(BC)160"] = NatureGroup, ["(BC)280"] = NatureGroup,
        };

        public override string Id => "machines";
        public override string Name => "Machines";
        public override string Icon => "machines";
        public override bool HasPage => false; // its rows live on Items, Chests & Machines

        /************ which machines ************/

        /// <summary>A placed object that works like a machine (has machine rules, or is a cask). Sprinklers and the auto-grabber are left out.</summary>
        private static bool IsMachine(SObject? obj)
            => obj != null && obj.bigCraftable.Value && !obj.IsSprinkler() && obj.QualifiedItemId != "(BC)165" && (obj is Cask || obj.GetMachineData() != null);

        private static string GroupOf(string qid)
        {
            if (VanillaGroups.TryGetValue(qid, out string? group))
                return group;
            string id = qid.StartsWith("(BC)", StringComparison.Ordinal) ? qid[4..] : qid;
            // modded ids follow "{ModId}_Name" or contain dots; vanilla ids are plain numbers or plain words
            return id.Contains('.') || id.Contains('_') ? ModdedGroup : OtherGroup;
        }

        private static string TypeKey(string qid) => TypePrefix + qid;

        /// <summary>Machine types switched on one by one.</summary>
        private static HashSet<string> TypesOn()
        {
            var set = new HashSet<string>();
            foreach (var pair in S.Values)
            {
                if (pair.Value != 0 && pair.Key.StartsWith(TypePrefix, StringComparison.Ordinal))
                    set.Add(pair.Key[TypePrefix.Length..]);
            }
            return set;
        }

        /************ ticks ************/

        public override void Update(uint ticks)
        {
            if (!Context.IsWorldReady || !Context.IsMainPlayer || ticks % 10 != 0)
                return; // the host owns machine timers

            if (ticks % 300 == 60 && On(BatteryKey))
                CollectBatteries();

            bool all = On(AllKey);
            var types = all ? null : TypesOn();
            int aura = Val(AuraKey);
            if (!all && types!.Count == 0 && aura <= 0)
                return;

            var here = Game1.currentLocation;
            if (here != null)
            {
                if (all || types!.Count > 0)
                    FinishMachines(here, obj => all || types!.Contains(obj.QualifiedItemId));
                if (aura > 0 && Game1.player != null)
                {
                    var center = Game1.player.Tile;
                    float reach = aura + 0.5f;
                    FinishMachines(here, obj => Vector2.Distance(obj.TileLocation, center) <= reach);
                }
            }

            if ((all || types!.Count > 0) && ticks % 300 == 150)
            {
                Utility.ForEachLocation(location =>
                {
                    FinishMachines(location, obj => all || types!.Contains(obj.QualifiedItemId));
                    return true;
                });
            }
        }

        /// <summary>Make the working machines that <paramref name="want"/> picks ready to collect. Returns how many.</summary>
        private static int FinishMachines(GameLocation location, Func<SObject, bool> want)
        {
            int count = 0;
            foreach (var obj in location.objects.Values)
            {
                if (!IsMachine(obj) || obj.heldObject.Value == null || obj.readyForHarvest.Value || !want(obj))
                    continue;

                if (obj is Cask cask)
                {
                    // casks age by days: finish at iridium quality
                    cask.heldObject.Value.Quality = SObject.bestQuality;
                    cask.daysToMature.Value = 0;
                }
                else if (obj.MinutesUntilReady <= 0)
                    continue; // waiting for its own trigger (a new day, an input...)

                obj.MinutesUntilReady = 0;
                obj.readyForHarvest.Value = true;
                obj.showNextIndex.Value = obj.GetMachineData()?.ShowNextIndexWhenReady ?? false;
                obj.onReadyForHarvest();
                if (obj.lightSource != null)
                {
                    location.removeLightSource(obj.lightSource.Id);
                    obj.lightSource = null;
                }
                count++;
            }
            return count;
        }

        /// <summary>Finish every placed machine of one type, in every location, right now. Returns how many.</summary>
        private static int FinishType(string qid)
        {
            int n = 0;
            Utility.ForEachLocation(location =>
            {
                n += FinishMachines(location, obj => obj.QualifiedItemId == qid);
                return true;
            });
            return n;
        }

        /// <summary>A small row under a machine type: finish all of that type now (one time).</summary>
        private static ActionsOption FinishTypeRow(string qid, string name)
            => new("machines.finish." + qid, Tr.F($"Finish every {name} now"), Do("Finish now", () =>
            {
                int n = FinishType(qid);
                Game1.addHUDMessage(new HUDMessage(n > 0 ? Tr.F($"{n} x {name} ready to collect.") : Tr.F($"No {name} is working right now.")) { noIcon = true });
            }, "furnace"))
            {
                Description = Tr.F($"Every {name} that is working right now, everywhere, is ready to collect at once (one time)."),
                Keywords = $"{name} finish collect ready now {qid}",
                HostOnly = true,
                Icon = "item:" + qid,
                IconSize = 32,
            };

        /************ counts ************/

        private sealed class TypeCount
        {
            public int Placed;
            public int Working;
            public int Ready;
        }

        /// <summary>Every placed machine type, everywhere, with how many are working and ready.</summary>
        private static Dictionary<string, TypeCount> CountPlaced()
        {
            var counts = new Dictionary<string, TypeCount>();
            if (!Context.IsWorldReady)
                return counts;
            Utility.ForEachLocation(location =>
            {
                foreach (var obj in location.objects.Values)
                {
                    if (!IsMachine(obj))
                        continue;
                    if (!counts.TryGetValue(obj.QualifiedItemId, out var c))
                        counts[obj.QualifiedItemId] = c = new TypeCount();
                    c.Placed++;
                    if (obj.readyForHarvest.Value)
                        c.Ready++;
                    else if (obj.heldObject.Value != null)
                        c.Working++;
                }
                return true;
            });
            return counts;
        }

        /// <summary>Every machine type the game knows (vanilla and modded), for "Show every machine type".</summary>
        private static IEnumerable<string> AllTypes()
        {
            IDictionary<string, StardewValley.GameData.Machines.MachineData>? data = null;
            try
            {
                data = DataLoader.Machines(Game1.content);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Couldn't read the machine list: {ex.Message}", LogLevel.Trace);
            }
            var list = new List<string>();
            if (data != null)
                list.AddRange(data.Keys.Where(k => k.StartsWith("(BC)", StringComparison.Ordinal) && k != "(BC)165"));
            if (!list.Contains("(BC)163"))
                list.Add("(BC)163"); // casks
            return list;
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            yield return new HeaderOption("All machines");
            yield return Toggle(AllKey, "Every machine finishes instantly",
                "Kegs, furnaces, casks and every other machine (modded too) are ready to collect right after you load them. To pick only some machines, leave this off and switch them on one by one below.",
                "keg furnace cask preserves jar artisan instant all machines", hostOnly: true, icon: "instantmachines");
            yield return Slider(AuraKey, "Machine aura", 0, 10, 0, v => v == 0 ? Tr.T("Off") : Tr.F($"{v} tile radius"),
                "Machines near you finish as you walk past them, like the growth aura for crops.",
                "aura nearby radius walk machines instant", hostOnly: true, icon: "machineaura");
            yield return new ActionsOption("machines.finishnow", "Finish everything now", Do("Finish now", () =>
            {
                int n = 0;
                Utility.ForEachLocation(location =>
                {
                    n += FinishMachines(location, _ => true);
                    return true;
                });
                Game1.addHUDMessage(new HUDMessage(n > 0 ? Tr.F($"{n} machines are ready to collect.") : Tr.T("No machines are working right now.")) { noIcon = true });
            }, "furnace"))
            {
                Description = "Every machine that is working right now, everywhere, is ready to collect at once (one time).",
                Keywords = "finish collect ready machines now",
                HostOnly = true,
                Icon = "machinefinish",
            };
            yield return SpeedRow();
            yield return BatteryRow();
            yield return Toggle(ShowAllKey, "Show every machine type",
                "Also list machines you haven't placed yet (vanilla and modded), so you can switch them on in advance.",
                "list all machines modded", icon: "search");

            var placed = CountPlaced();
            var types = new HashSet<string>(placed.Keys);
            if (On(ShowAllKey))
                types.UnionWith(AllTypes());

            if (types.Count == 0)
            {
                yield return new NoteOption("machines.none", "You haven't placed any machines yet. Place one, or turn on 'Show every machine type'.");
                yield break;
            }

            var rows = types
                .Select(qid => (Qid: qid, Name: ItemRegistry.GetDataOrErrorItem(qid).DisplayName, Group: GroupOf(qid)))
                .Where(t => !string.IsNullOrWhiteSpace(t.Name))
                .ToList();
            foreach (string group in GroupOrder)
            {
                var inGroup = rows.Where(r => r.Group == group).OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
                if (inGroup.Count == 0)
                    continue;
                yield return new HeaderOption(group);
                foreach (var (qid, name, _) in inGroup)
                {
                    string key = TypeKey(qid);
                    string state = placed.TryGetValue(qid, out var c)
                        ? Tr.F($"{c.Placed} placed: {c.Working} working, {c.Ready} ready to collect.")
                        : "None placed yet.";
                    yield return new ToggleOption(key, name, () => On(key), v => Set(key, v))
                    {
                        Description = Tr.F($"{state} On: every {name} finishes as soon as it is loaded."),
                        Keywords = $"{name} machine instant {qid}",
                        HostOnly = true,
                        Icon = "item:" + qid,
                        Available = () => !On(AllKey),
                    };
                    yield return TypeSpeedRow(qid, name);
                    if (c != null)
                        yield return FinishTypeRow(qid, name);
                }
            }
        }
    }
}
