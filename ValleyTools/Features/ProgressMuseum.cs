using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Locations;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>Museum: donation count, donate what you carry, and what's still missing.</summary>
    internal sealed partial class ProgressModule
    {
        private const int NoteLineLength = 70;

        private static LibraryMuseum? Museum => Game1.getLocationFromName("ArchaeologyHouse") as LibraryMuseum;

        private static IEnumerable<MenuOption> MuseumRows()
        {
            yield return new HeaderOption("Museum donations");

            yield return new ActionsOption("progress.museum.donate", "Donate everything you carry",
                new Act(() => "Donate", () => Run("museum donate", DonateAll), () => Museum != null && CountDonatable() > 0, "newArtifact"))
            {
                DynamicLabel = () => Tr.F($"Museum: {Game1.netWorldState.Value.MuseumPieces.Length}/{LibraryMuseum.totalArtifacts} donated ({CountDonatable()} in your bag)"),
                Description = "Gives Gunther every artifact and mineral in your backpack that the museum still needs, placed on free shelves. Collect the rewards from him as usual. Can't be undone (pieces can be moved, not taken back).",
                Keywords = "museum gunther donate artifact mineral collection library",
                HostOnly = true,
                Icon = "trophy",
            };

            var missing = MissingPieces();
            if (missing.Artifacts.Count == 0 && missing.Minerals.Count == 0)
            {
                yield return new NoteOption("progress.museum.full", "The collection is complete.");
                yield break;
            }

            int line = 0;
            foreach (string text in Wrap(Tr.T("Missing artifacts"), missing.Artifacts))
                yield return new NoteOption($"progress.museum.missing.{line++}", text);
            foreach (string text in Wrap(Tr.T("Missing minerals"), missing.Minerals))
                yield return new NoteOption($"progress.museum.missing.{line++}", text);
        }

        private static int donatableCache;
        private static int donatableTick = -1000;

        /// <summary>Distinct items in the backpack the museum still needs (recounted at most once a second; it's read every frame).</summary>
        private static int CountDonatable()
        {
            if (Game1.ticks - donatableTick < 60 && Game1.ticks >= donatableTick)
                return donatableCache;
            donatableTick = Game1.ticks;
            var museum = Museum;
            if (museum == null || Game1.player == null)
                return donatableCache = 0;
            return donatableCache = Game1.player.Items.Where(i => i != null && museum.isItemSuitableForDonation(i)).Select(i => i.QualifiedItemId).Distinct().Count();
        }

        private static void DonateAll()
        {
            if (!Ui.IsHost)
                return;
            var museum = Museum;
            if (museum == null)
                return;

            var player = Game1.player;
            int rewardsBefore = museum.getRewardsForPlayer(player).Count;
            var donated = new List<Item>();
            bool full = false;

            for (int slot = 0; slot < player.Items.Count; slot++)
            {
                var item = player.Items[slot];
                if (item == null || !museum.isItemSuitableForDonation(item))
                    continue;
                Vector2 spot = museum.getFreeDonationSpot();
                if (!museum.isTileSuitableForMuseumPiece((int)spot.X, (int)spot.Y))
                {
                    full = true;
                    break;
                }
                if (!museum.museumPieces.TryAdd(spot, item.ItemId))
                    continue;
                donated.Add(item.getOne());
                player.Items[slot] = item.ConsumeStack(1);
            }

            donatableTick = -1000;
            if (donated.Count == 0)
            {
                Game1.showRedMessage(full ? Tr.T("No free shelf spots left.") : Tr.T("Nothing in your bag the museum still needs."));
                return;
            }

            // what the donation menu does after each piece
            player.completeQuest("24");
            Game1.stats.checkForArchaeologyAchievements();
            int count = museum.museumPieces.Length;
            if (count >= LibraryMuseum.totalArtifacts)
                ChatInfo("MuseumComplete", player.farmName.Value);
            else if (count >= 40 && count - donated.Count < 40)
                ChatInfo("Museum40", player.farmName.Value);

            // same as closing the donation menu: grants flag/action rewards, item rewards wait at Gunther's counter
            int rewardsAfter = museum.getRewardsForPlayer(player).Count;
            string names = string.Join(", ", donated.Select(i => i.DisplayName));
            Game1.addHUDMessage(new HUDMessage(Tr.F($"Donated {donated.Count}: {names}"), HUDMessage.achievement_type));
            if (rewardsAfter > rewardsBefore)
                Game1.addHUDMessage(new HUDMessage(Tr.T("New museum reward waiting at Gunther's counter."), HUDMessage.newQuest_type));
            if (full)
                Game1.showRedMessage(Tr.T("The shelves are full; some items stayed in your bag."));
        }

        /// <summary>The game's "farm did X" chat line (Game1.multiplayer isn't public).</summary>
        private static void ChatInfo(string key, params string[] args)
        {
            try
            {
                if (HarmonyLib.AccessTools.Field(typeof(Game1), "multiplayer")?.GetValue(null) is Multiplayer mp)
                    mp.globalChatInfoMessage(key, args);
            }
            catch
            {
                // only a chat line
            }
        }

        private static (List<string> Artifacts, List<string> Minerals) MissingPieces()
        {
            var artifacts = new List<string>();
            var minerals = new List<string>();
            try
            {
                foreach (string id in ItemRegistry.RequireTypeDefinition("(O)").GetAllIds())
                {
                    string qualified = "(O)" + id;
                    if (!LibraryMuseum.IsItemSuitableForDonation(qualified))
                        continue;
                    var data = ItemRegistry.GetDataOrErrorItem(qualified);
                    if (data.Category is -2 or -12)
                        minerals.Add(data.DisplayName);
                    else
                        artifacts.Add(data.DisplayName);
                }
            }
            catch (Exception ex)
            {
                Monitor.Log($"Progress: couldn't list missing museum pieces.\n{ex}", StardewModdingAPI.LogLevel.Warn);
            }
            artifacts.Sort(StringComparer.CurrentCultureIgnoreCase);
            minerals.Sort(StringComparer.CurrentCultureIgnoreCase);
            return (artifacts, minerals);
        }

        /// <summary>Split a titled name list into short note lines.</summary>
        private static IEnumerable<string> Wrap(string title, List<string> names)
        {
            if (names.Count == 0)
                yield break;
            var sb = new StringBuilder($"{title} ({names.Count}): ");
            for (int i = 0; i < names.Count; i++)
            {
                string part = names[i] + (i < names.Count - 1 ? ", " : "");
                if (sb.Length + part.Length > NoteLineLength && sb.Length > 0)
                {
                    yield return sb.ToString().TrimEnd();
                    sb.Clear();
                    sb.Append("   ");
                }
                sb.Append(part);
            }
            if (sb.ToString().Trim().Length > 0)
                yield return sb.ToString().TrimEnd();
        }
    }
}
