using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Netcode;
using StardewValley;
using StardewValley.BellsAndWhistles;
using StardewValley.Locations;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>Ginger Island parrot upgrades, unlocked one by one without spending walnuts.</summary>
    internal sealed partial class ProgressModule
    {
        /// <summary>Known upgrades in the order you normally buy them: perch name, row label, the mail flag the game sends.</summary>
        private static readonly (string Name, string Label, string Mail)[] KnownUpgrades =
        {
            ("Hut", "First parrot (Leo's hut)", "Island_FirstParrot"),
            ("Turtle", "Move the turtle (west side)", "Island_Turtle"),
            ("House", "Island farmhouse", "Island_UpgradeHouse"),
            ("House_Mailbox", "Farmhouse mailbox", "Island_UpgradeHouse_Mailbox"),
            ("Obelisk", "Farm obelisk", "Island_W_Obelisk"),
            ("ParrotPlatforms", "Parrot express", "Island_UpgradeParrotPlatform"),
            ("Resort", "Beach resort", "Island_Resort"),
            ("Bridge", "Dig site bridge (north)", "Island_UpgradeBridge"),
            ("Trader", "Island trader", "Island_UpgradeTrader"),
            ("VolcanoBridge", "Volcano bridge", "Island_VolcanoBridge"),
            ("VolcanoShortcutOut", "Volcano exit shortcut", "Island_VolcanoShortcutOut"),
        };

        private static IEnumerable<MenuOption> IslandRows()
        {
            yield return new HeaderOption("Island parrots");
            yield return new NoteOption("progress.island.note", "Unlocks for free (no walnuts spent). Most changes show up the next day, like when the parrots build them.");

            var perches = FindPerches();
            foreach (var (name, label, mail) in KnownUpgrades)
                yield return UpgradeRow(name, label, mail, perches);

            // upgrades added by mods
            foreach (var (perchName, entry) in perches)
            {
                if (KnownUpgrades.Any(k => k.Name == perchName))
                    continue;
                yield return UpgradeRow(perchName, perchName.Replace('_', ' '), null, perches);
            }

            yield return new ActionsOption("progress.island.qiroom", "Qi's Walnut Room door",
                new Act(() => IslandWest.IsQiWalnutRoomDoorUnlocked(out _) ? "Unlocked" : "Unlock", () => Run("qi room", UnlockQiRoom), () => !IslandWest.IsQiWalnutRoomDoorUnlocked(out _), "secret1"))
            {
                DynamicLabel = () => IslandWest.IsQiWalnutRoomDoorUnlocked(out _) ? "Qi's Walnut Room door (open)" : "Qi's Walnut Room door",
                Description = "The door opens at 100 found walnuts; this raises the found count to that (your walnuts to spend don't change).",
                Keywords = "qi walnut room door ginger island 100",
                HostOnly = true,
                Icon = "lock",
            };
        }

        private static MenuOption UpgradeRow(string name, string label, string? mail, Dictionary<string, (IslandLocation Location, ParrotUpgradePerch Perch)> perches)
        {
            bool IsDone()
            {
                if (perches.TryGetValue(name, out var entry) && IsComplete(entry.Perch))
                    return true;
                return mail != null && Game1.MasterPlayer.hasOrWillReceiveMail(mail);
            }

            bool canUnlock = perches.ContainsKey(name) || name.StartsWith("Volcano");
            return new ActionsOption("progress.island." + name, label,
                new Act(() => IsDone() ? "Unlocked" : "Unlock", () => Run("island upgrade", () => Unlock(name, mail, perches)), () => canUnlock && !IsDone(), "secret1"))
            {
                DynamicLabel = () => IsDone() ? Tr.F($"{label} (unlocked)") : label,
                Description = "Finishes this parrot upgrade as if you had paid the walnuts.",
                Keywords = "ginger island parrot upgrade walnut unlock " + name,
                HostOnly = true,
                Icon = "item:(O)73",
                IconSize = 40,
            };
        }

        private static bool IsComplete(ParrotUpgradePerch perch)
            => perch.currentState.Value == ParrotUpgradePerch.UpgradeState.Complete || (perch.onUpdateCompletionStatus?.Invoke() ?? false);

        /// <summary>Every parrot perch on the island, by upgrade name (the golden parrot is skipped).</summary>
        private static Dictionary<string, (IslandLocation Location, ParrotUpgradePerch Perch)> FindPerches()
        {
            var found = new Dictionary<string, (IslandLocation, ParrotUpgradePerch)>();
            foreach (var location in Game1.locations.OfType<IslandLocation>())
            {
                foreach (var perch in location.parrotUpgradePerches)
                {
                    string name = perch?.upgradeName.Value ?? "";
                    if (perch == null || name == "" || name == "GoldenParrot" || perch.requiredNuts.Value < 0)
                        continue;
                    found.TryAdd(name, (location, perch));
                }
            }
            return found;
        }

        private static void Unlock(string name, string? mail, Dictionary<string, (IslandLocation Location, ParrotUpgradePerch Perch)> perches)
        {
            if (!Ui.IsHost)
                return;

            if (name == "VolcanoBridge" || name == "VolcanoShortcutOut")
            {
                // the volcano's perches only exist while a floor is loaded; the mail flag rebuilds them unlocked
                if (mail != null && !Game1.MasterPlayer.hasOrWillReceiveMail(mail))
                    Game1.addMailForTomorrow(mail, noLetter: true, sendToEveryone: true);
                string field = name == "VolcanoBridge" ? "bridgeUnlocked" : "shortcutOutUnlocked";
                int level = name == "VolcanoBridge" ? 0 : 5;
                var info = AccessTools.Field(typeof(VolcanoDungeon), field);
                foreach (var dungeon in VolcanoDungeon.activeLevels.Where(d => d?.level.Value == level))
                {
                    if (info?.GetValue(dungeon) is NetBool flag)
                        flag.Value = true;
                    foreach (var perch in dungeon.parrotUpgradePerches)
                        perch.currentState.Value = ParrotUpgradePerch.UpgradeState.Complete;
                }
                Game1.playSound("secret1");
                return;
            }

            if (!perches.TryGetValue(name, out var entry) || IsComplete(entry.Perch))
                return;
            var (location, target) = entry;

            if (name == "Obelisk" && !ReferenceEquals(Game1.currentLocation, location) && location is IslandWest west)
            {
                // the game drops the reward totem at the perch in the *current* location; hand it over instead
                Game1.addMailForTomorrow("Island_W_Obelisk", noLetter: true, sendToEveryone: true);
                west.farmObelisk.Value = true;
                var totem = ItemRegistry.Create("(O)886");
                if (!Game1.player.addItemToInventoryBool(totem))
                    Game1.createItemDebris(totem, Game1.player.getStandingPosition(), 2, Game1.player.currentLocation);
            }
            else
                target.ApplyUpgrade();

            target.currentState.Value = ParrotUpgradePerch.UpgradeState.Complete;
            foreach (var perch in location.parrotUpgradePerches)
                perch.resetCache();
            Game1.playSound("secret1");
        }

        private static void UnlockQiRoom()
        {
            if (!Ui.IsHost)
                return;
            var world = Game1.netWorldState.Value;
            // the door compares (found - 1) with 100
            if (world.GoldenWalnutsFound < 101)
                world.GoldenWalnutsFound = 101;
        }
    }
}
