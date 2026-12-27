using System.Collections.Generic;
using System.Linq;
using StardewValley;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>The seven stardrops: which ones you have, and grant a missing one.</summary>
    internal sealed partial class ProgressModule
    {
        private const int StardropStamina = 34;

        /// <summary>Mail flag the game sets for each stardrop, and where it normally comes from.</summary>
        private static readonly (string Mail, string Label)[] Stardrops =
        {
            ("CF_Fair", "Stardew Valley Fair (star tokens)"),
            ("CF_Mines", "Mines floor 100 chest"),
            ("CF_Spouse", "Spouse gift (married, max hearts)"),
            ("CF_Sewer", "Krobus's shop"),
            ("CF_Statue", "Old Master Cannoli (Secret Woods)"),
            ("CF_Fish", "Master Angler (every fish caught)"),
            ("museumComplete", "Museum collection reward"),
        };

        private static bool HasStardrop(string mail)
        {
            var player = Game1.player;
            if (player.hasOrWillReceiveMail(mail))
                return true;
            return mail == "CF_Mines" && player.chestConsumedMineLevels.TryGetValue(100, out bool consumed) && consumed;
        }

        private static IEnumerable<MenuOption> StardropRows()
        {
            yield return new HeaderOption("Your stardrops");
            yield return new NoteOption("progress.stardrop.count", "")
            {
                DynamicLabel = () => Tr.F($"Found {Stardrops.Count(s => HasStardrop(s.Mail))} of {Stardrops.Length}. Max energy now {Game1.player.MaxStamina}."),
            };

            foreach (var (mail, label) in Stardrops)
            {
                yield return new ActionsOption("progress.stardrop." + mail, label,
                    new Act(() => HasStardrop(mail) ? "Have it" : "Grant", () => Run("stardrop", () => GrantStardrop(mail)), () => !HasStardrop(mail), "stardrop"))
                {
                    DynamicLabel = () => HasStardrop(mail) ? Tr.F($"{label} (found)") : label,
                    Description = "Marks this stardrop as found and raises your max energy by 34, like eating it. The normal source won't give it again. Can't be undone here.",
                    Keywords = "stardrop max energy stamina " + mail,
                    Icon = "item:(O)434",
                };
            }
        }

        private static void GrantStardrop(string mail)
        {
            var player = Game1.player;
            if (HasStardrop(mail))
                return;
            player.mailReceived.Add(mail);
            if (mail == "CF_Mines")
                player.chestConsumedMineLevels[100] = true; // the floor 100 chest is empty from now on
            player.maxStamina.Value += StardropStamina;
            player.Stamina = player.MaxStamina;
            if (player.MaxStamina >= 508)
                player.mailReceived.Add("gotMaxStamina");
            Game1.addHUDMessage(new HUDMessage(Tr.F($"Stardrop: max energy +{StardropStamina}"), HUDMessage.stamina_type));
        }
    }
}
