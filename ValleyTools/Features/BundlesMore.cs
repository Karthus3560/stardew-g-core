using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Characters;
using StardewValley.Menus;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>Bundles outside the Community Center: Joja's community projects and the raccoons' requests.</summary>
    internal sealed partial class BundlesModule
    {
        /************ Joja ************/

        /// <summary>The projects on Joja's form, in its order, with what each one does.</summary>
        private static readonly (string Room, string Name, string Icon, string Result)[] JojaProjects =
        {
            ("Vault", "Bus", "item:(O)DesertTotem", "Repairs the bus to the desert."),
            ("BoilerRoom", "Minecarts", "minecart", "Repairs the minecarts."),
            ("CraftsRoom", "Bridge", "item:(O)388", "Repairs the bridge to the quarry."),
            ("Pantry", "Greenhouse", "item:(O)24", "Restores the greenhouse."),
            ("FishTank", "Panning", "item:(T)Pan", "Removes the glittering boulder by the mountain lake."),
        };

        private const string TheaterMail = "ccMovieTheater";
        private const string JojaFinishedEvent = "502261";

        private static bool Pending(string mail)
            => Game1.player.mailForTomorrow.Contains(mail) || Game1.player.mailForTomorrow.Contains(mail + "%&NL&%");

        /// <summary>One project a night, as in the game: only one crew can come.</summary>
        private static bool JojaBusy => Pending("ccMovieTheaterJoja") || JojaProjects.Any(p => Pending("joja" + p.Room));

        private static bool JojaDone(string room) => Utility.doesAnyFarmerHaveOrWillReceiveMail("cc" + room);

        private static void OrderJoja(string room)
        {
            if (JojaBusy || JojaDone(room))
                return;
            Game1.addMailForTomorrow("joja" + room, noLetter: true, sendToEveryone: true);
            Game1.addMailForTomorrow("cc" + room, noLetter: true, sendToEveryone: true);
            Game1.playSound("reward");
            Mod.RebuildMenu();
        }

        /// <summary>What Morris does when you buy the theater.</summary>
        private static void OrderTheater()
        {
            if (JojaBusy || Game1.player.hasOrWillReceiveMail(TheaterMail))
                return;
            Game1.addMailForTomorrow(TheaterMail, noLetter: true, sendToEveryone: true);
            Game1.addMailForTomorrow("ccMovieTheaterJoja", noLetter: true, sendToEveryone: true);
            if (Game1.player.team.theaterBuildDate.Value < 0)
                Game1.player.team.theaterBuildDate.Set(Game1.Date.TotalDays + 1);
            Game1.playSound("reward");
            Mod.RebuildMenu();
        }

        private static IEnumerable<MenuOption> JojaRows()
        {
            yield return new HeaderOption("Joja community projects");
            yield return new NoteOption("bundles.joja", "This farm joined Joja. Projects here are free; one is built each night.");
            foreach (var (room, name, icon, result) in JojaProjects)
            {
                yield return new ActionsOption("bundles.joja." + room, name,
                    new Act(() => Pending("joja" + room) ? "Tonight" : JojaDone(room) ? "Done" : "Build",
                        () => OrderJoja(room), () => !JojaDone(room) && !JojaBusy, "reward"))
                {
                    Icon = icon,
                    HostOnly = true,
                    Description = Tr.T(result) + Tr.T(" Built tonight without paying Joja. Can't be undone."),
                    Keywords = "joja project bundle community development morris " + room,
                };
            }
            yield return new ActionsOption("bundles.joja.theater", "Movie theater",
                new Act(() => Pending("ccMovieTheaterJoja") ? "Tonight" : Game1.player.hasOrWillReceiveMail(TheaterMail) ? "Done" : "Build",
                    OrderTheater, () => Game1.player.eventsSeen.Contains(JojaFinishedEvent) && !Game1.player.hasOrWillReceiveMail(TheaterMail) && !JojaBusy, "reward"))
            {
                Icon = "joja",
                HostOnly = true,
                Description = "Builds the movie theater without paying Joja. Opens up once all five projects are done and you've seen Joja's celebration in town. Can't be undone.",
                Keywords = "joja movie theater cinema morris",
            };
        }

        /************ raccoons ************/

        private const int RaccoonWait = 7;

        private static Raccoon? MrRaccoon
            => Game1.getLocationFromName("Forest")?.characters.OfType<Raccoon>().FirstOrDefault(r => !r.mrs_raccoon.Value);

        private static int RaccoonDaysLeft
        {
            get
            {
                var world = Game1.netWorldState.Value;
                if (world.TimesFedRaccoons == 0)
                    return 0;
                return Math.Max(0, RaccoonWait - (world.Date.TotalDays - world.DaysPlayedWhenLastRaccoonBundleWasFinished));
            }
        }

        /// <summary>The raccoon's request. Its season is only picked when you talk to him, so pick it the same way here, just for reading.</summary>
        private static Bundle? RaccoonRequest()
        {
            var world = Game1.netWorldState.Value;
            int season = world.SeasonOfCurrentRacconBundle;
            try
            {
                if (season == -1)
                    world.SeasonOfCurrentRacconBundle = (Game1.seasonIndex + (Game1.dayOfMonth > 21 ? 1 : 0)) % 4;
                return Raccoon.GetBundle();
            }
            catch (Exception ex)
            {
                Mod.LogOnce("raccoon-request", $"Couldn't read the raccoon's request: {ex.Message}");
                return null;
            }
            finally
            {
                if (season == -1)
                    world.SeasonOfCurrentRacconBundle = season;
            }
        }

        private static string RaccoonNeeds(Bundle bundle)
        {
            return string.Join(", ", bundle.ingredients.Where(i => !i.completed).Select(i =>
            {
                string name = i.preservesId != null
                    ? Utility.CreateFlavoredItem(i.id, i.preservesId, i.quality, i.stack)?.DisplayName ?? i.id
                    : new BundleIngredient(i.category?.ToString() ?? i.id, 1, i.quality, false).Text;
                return i.stack > 1 ? $"{name} x{i.stack}" : name;
            }));
        }

        /// <summary>The game's steps when the last item goes in, and its reward.</summary>
        private static void FinishRaccoon()
        {
            var raccoon = MrRaccoon;
            if (raccoon == null || raccoon.mutex.IsLocked() || RaccoonDaysLeft > 0)
                return;
            var world = Game1.netWorldState.Value;
            world.TimesFedRaccoons++;
            world.raccoonBundles[0] = false;
            world.raccoonBundles[1] = false;
            world.SeasonOfCurrentRacconBundle = -1;
            world.DaysPlayedWhenLastRaccoonBundleWasFinished = world.Date.TotalDays;
            var reward = raccoon.getBundleReward();
            if (reward != null)
            {
                string got = reward.Stack > 1 ? $"{reward.DisplayName} x{reward.Stack}" : reward.DisplayName;
                if (!Game1.player.addItemToInventoryBool(reward))
                    Game1.createItemDebris(reward, Game1.player.getStandingPosition(), 2, Game1.currentLocation);
                Game1.addHUDMessage(new HUDMessage($"{Tr.T("The raccoons thank you:")} {got}") { noIcon = true });
            }
            Game1.playSound("reward");
            Mod.RebuildMenu();
        }

        private static IEnumerable<MenuOption> RaccoonRows()
        {
            yield return new HeaderOption("Raccoons");
            if (!Game1.MasterPlayer.mailReceived.Contains("raccoonMovedIn") || MrRaccoon == null)
            {
                yield return new NoteOption("bundles.raccoon.locked", Game1.MasterPlayer.mailReceived.Contains("raccoonTreeFallen")
                    ? "Repair the big stump in Cindersap Forest and the raccoons move in."
                    : "Raccoon requests start after a big tree falls in Cindersap Forest one night. That needs the greenhouse.");
                yield break;
            }
            var bundle = RaccoonRequest();
            int days = RaccoonDaysLeft;
            string needs = bundle == null ? "" : RaccoonNeeds(bundle);
            yield return new ActionsOption("bundles.raccoon", "Raccoon request",
                new Act(() => "Complete", FinishRaccoon, () => RaccoonDaysLeft == 0 && MrRaccoon?.mutex.IsLocked() == false, "reward"),
                new Act(() => "Ask again now", () =>
                {
                    var world = Game1.netWorldState.Value;
                    world.DaysPlayedWhenLastRaccoonBundleWasFinished = world.Date.TotalDays - RaccoonWait;
                    Mod.RebuildMenu();
                }, () => RaccoonDaysLeft > 0, "bigSelect"))
            {
                DynamicLabel = () => $"{Tr.T("Raccoon request")} {Game1.netWorldState.Value.TimesFedRaccoons + 1}",
                Icon = IconOr("raccoon", "gift"),
                HostOnly = true,
                Description = (days > 0 ? Tr.F($"The raccoon asks again in {days} {(days == 1 ? "day" : "days")}; Ask again now skips the wait.") : Tr.F($"Wants: {needs}. Complete costs no items and gives you the reward."))
                    + Tr.T(" Each request also grows the raccoons' home and shop. Can't be undone."),
                Keywords = "raccoon bundle request forest stump tree reward " + needs,
            };
        }
    }
}
