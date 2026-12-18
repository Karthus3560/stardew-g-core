using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.GameData.Machines;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>
    /// Info page, item notes: what an item becomes in each machine that takes it (Keg, Preserves Jar, Dehydrator, Fish
    /// Smoker, modded machines...) and what that sells for, best first. Read from the game's machine data (Data/Machines),
    /// so modded machines and items are included. Off by default, and out of the way when UI Info Suite 2 is installed.
    /// </summary>
    internal sealed partial class InfoModule
    {
        private const string KeyMarkArtisan = "info.mark.artisan";
        private const int ArtisanMaxLines = 5;
        private static readonly Color ArtisanColor = new(140, 70, 120);

        private static bool? uiInfoSuite;

        /// <summary>UI Info Suite 2 (or a fork such as the Alternative) is loaded: it has its own artisan tooltip.</summary>
        private static bool UiInfoSuiteLoaded => uiInfoSuite ??= Mod.Helper.ModRegistry.GetAll().Any(m =>
            m.Manifest.UniqueID.Contains("UiInfoSuite", StringComparison.OrdinalIgnoreCase)
            || m.Manifest.Name.Replace(" ", "").Contains("UIInfoSuite", StringComparison.OrdinalIgnoreCase));

        private static bool MarkArtisan => On(KeyMarkArtisan) && !UiInfoSuiteLoaded;

        private sealed record ArtisanResult(string MachineId, string Machine, string Output, int Stack, int Price, int Need);

        /// <summary>One card line per machine that takes the item, best sell price per item put in first.</summary>
        private static IEnumerable<CardLine> ArtisanLines(Item item)
        {
            if (item.TypeDefinitionId != ItemRegistry.type_object || item is not SObject || Game1.player == null)
                return Array.Empty<CardLine>();
            var results = ArtisanResults(item);
            if (results.Count == 0)
                return Array.Empty<CardLine>();

            var lines = new List<CardLine>();
            foreach (var r in results.Take(ArtisanMaxLines))
            {
                string output = r.Stack > 1 ? $"{r.Stack}× {r.Output}" : r.Output;
                string machine = r.Need > 1 ? $"{r.Machine} ({r.Need}×)" : r.Machine;
                string price = r.Stack > 1 ? $"{r.Price * r.Stack:N0}g" : $"{r.Price:N0}g";
                lines.Add(new CardLine(IconOr("artisanprice", "keg"), $"{machine}: {output}  {price}", ArtisanColor, r.MachineId));
            }
            if (results.Count > ArtisanMaxLines)
                lines.Add(new CardLine(IconOr("artisanprice", "keg"), $"+{results.Count - ArtisanMaxLines} {Tr.T("more machines")}", ArtisanColor));
            return lines;
        }

        /// <summary>Ask every machine what it would make from the item. The game's own rules decide (tags, conditions,
        /// counts, price modifiers), in probe mode, so nothing in the world changes.</summary>
        private static List<ArtisanResult> ArtisanResults(Item item)
        {
            var results = new List<ArtisanResult>();
            Dictionary<string, MachineData> machines;
            try
            {
                machines = DataLoader.Machines(Game1.content);
            }
            catch
            {
                return results;
            }

            var who = Game1.player;
            var location = who.currentLocation ?? Game1.getFarm();
            var probe = item.getOne();
            probe.Stack = 999; // rules that need several at once (5 ore for a bar) still answer
            var savedRandom = Game1.random;
            Game1.random = new Random(item.QualifiedItemId.Length * 7919 + item.Quality); // random outputs stay put, and the game's own dice aren't rolled
            try
            {
                foreach (var (machineId, data) in machines)
                {
                    if (data?.OutputRules == null || data.OutputRules.Count == 0)
                        continue;
                    try
                    {
                        if (ItemRegistry.Create(machineId, allowNull: true) is not SObject machine)
                            continue;
                        machine.Location = location;
                        if (!MachineDataUtility.TryGetMachineOutputRule(machine, data, MachineOutputTrigger.ItemPlacedInMachine, probe, who, location, out var rule, out var trigger, out _, out _))
                            continue;
                        var outData = MachineDataUtility.GetOutputData(machine, data, rule, probe, who, location);
                        if (MachineDataUtility.GetOutputItem(machine, outData, probe, who, true, out _) is not SObject output)
                            continue;
                        if (output.QualifiedItemId == item.QualifiedItemId && output.Quality == item.Quality)
                            continue; // gives the same thing back (a Crystalarium copy, a Cask before aging)
                        int price = output.sellToStorePrice();
                        if (price <= 0)
                            continue;
                        int need = Math.Max(1, trigger?.RequiredCount ?? 1);
                        int stack = Math.Clamp(output.Stack, 1, 999);
                        results.Add(new ArtisanResult(machineId, machine.DisplayName, output.DisplayName, stack, price, need));
                    }
                    catch
                    {
                        // a modded machine whose rules can't be asked like this: leave it out
                    }
                }
            }
            finally
            {
                Game1.random = savedRandom;
            }

            // best value per item put in first; one line per machine name (a modded copy of the Keg says the same)
            return results
                .OrderByDescending(r => r.Price * r.Stack / (double)r.Need)
                .GroupBy(r => r.Machine)
                .Select(g => g.First())
                .ToList();
        }

        private static ToggleOption ArtisanRow() => new(KeyMarkArtisan, "Machine products", () => On(KeyMarkArtisan), v => Set(KeyMarkArtisan, v ? 1 : 0))
        {
            Description = "Point at an item: the note lists what each machine would make from it (Keg, Preserves Jar, Dehydrator, Fish Smoker, modded machines too) and what that sells for, best first. Your professions are counted. Off while UI Info Suite 2 is installed, since it has its own.",
            Keywords = "artisan keg jar preserves dehydrator smoker machine product wine juice jelly pickles price hover tooltip ui info suite",
            Icon = IconOr("artisanprice", "keg"),
            Available = () => !UiInfoSuiteLoaded,
        };
    }
}
