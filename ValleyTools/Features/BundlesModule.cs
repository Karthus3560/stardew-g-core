using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>Bundles page: Community Center rooms and bundles of this save, with buttons to finish them.</summary>
    internal sealed partial class BundlesModule : FeatureModule
    {
        /// <summary>The Missing Bundle in the abandoned JojaMart.</summary>
        private const int JojaMartArea = 6;

        public override string Id => "bundles";
        public override string Name => "Bundles";
        public override string Icon => IconOr("bundle", "basket");
        public override bool HasPage => false; // its rows live on Progress

        private static string IconOr(string wanted, string fallback) => Mod.Icons.ContainsKey(wanted) ? wanted : fallback;

        /************ hooks ************/

        public override void DayStarted() => TeleportFeatures.ReapplyUnlocks();

        /************ game state ************/

        private static CommunityCenter? Center => Game1.getLocationFromName("CommunityCenter") as CommunityCenter;

        private static bool IsJoja => Game1.MasterPlayer.mailReceived.Contains("JojaMember");

        private static bool CanReadNotes
            => Game1.MasterPlayer.hasOrWillReceiveMail("canReadJunimoText") || Game1.player.hasOrWillReceiveMail("canReadJunimoText");

        private static bool JojaMartOpen => Utility.HasAnyPlayerSeenEvent("191393");

        private static BundleInfo? Find(int index) => BundleInfo.ReadAll().FirstOrDefault(b => b.Index == index);

        /// <summary>Someone has this room's Junimo note open right now.</summary>
        private static bool IsBusy(int area)
        {
            var cc = Center;
            return cc != null && area >= 0 && area < cc.bundleMutexes.Count && cc.bundleMutexes[area].IsLocked();
        }

        private static bool RoomDone(int area)
        {
            if (area == JojaMartArea)
                return Game1.MasterPlayer.hasOrWillReceiveMail("ccMovieTheater");
            var cc = Center;
            return cc != null && area < cc.areasComplete.Count && cc.areasComplete[area];
        }

        /************ completing ************/

        /// <summary>Fill every slot and queue the reward, as JunimoNoteMenu does when the last item goes in.</summary>
        private static void FillBundle(int index)
        {
            var world = Game1.netWorldState.Value;
            if (world.Bundles.FieldDict.TryGetValue(index, out var slots))
            {
                for (int i = 0; i < slots.Count; i++)
                    slots[i] = true;
            }
            world.BundleRewards[index] = true;
        }

        private static void CompleteBundles(IEnumerable<int> indexes)
        {
            var cc = Center;
            if (cc == null)
            {
                Game1.showRedMessage(Tr.T("The Community Center isn't loaded."));
                return;
            }

            var areas = new HashSet<int>();
            foreach (int index in indexes)
            {
                var bundle = Find(index);
                if (bundle == null || bundle.Complete || IsBusy(bundle.Area))
                    continue;
                FillBundle(index);
                areas.Add(bundle.Area);
            }
            if (areas.Count == 0)
                return;

            cc.checkForNewJunimoNotes();
            Game1.addHUDMessage(new HUDMessage(Tr.T("Bundle complete!")) { noIcon = true });

            // let the game finish any room that now has every bundle done
            var all = BundleInfo.ReadAll();
            foreach (int area in areas)
            {
                if (all.Where(b => b.Area == area).All(b => b.Complete) && !RoomDone(area))
                    FinishRoom(cc, area);
            }
            Mod.RebuildMenu();
        }

        /// <summary>The game's room-complete steps (JunimoNoteMenu.checkIfBundleIsComplete).</summary>
        private static void FinishRoom(CommunityCenter cc, int area)
        {
            try
            {
                if (area == JojaMartArea)
                {
                    // mail for tomorrow + theater build date; the cutscene only plays if you're standing in the abandoned JojaMart
                    Game1.RequireLocation<AbandonedJojaMart>("AbandonedJojaMart").restoreAreaCutscene();
                    return;
                }

                if (ReferenceEquals(Game1.currentLocation, cc))
                {
                    // inside: same as the game, including the restore cutscene
                    Game1.activeClickableMenu?.exitThisMenu(false);
                    cc.markAreaAsComplete(area);
                    cc.areaCompleteReward(area);
                    cc.restoreAreaCutscene(area);
                }
                else
                {
                    // elsewhere: markAreaAsComplete only works inside, so set the room flag directly;
                    // the room is restored the next time someone walks in, and rewards go to the missed-rewards chest
                    cc.areasComplete[area] = true;
                    cc.areaCompleteReward(area);
                }
                Game1.addHUDMessage(new HUDMessage(Tr.F($"{BundleInfo.RoomDisplayName(area)} complete!")) { noIcon = true });
            }
            catch (Exception ex)
            {
                Monitor.Log($"Couldn't finish room {area}:\n{ex}", LogLevel.Error);
            }
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            if (!Context.IsWorldReady)
                yield break;

            yield return Toggle(FromChestsKey, "Hand in from chests", "A From chests button on a bundle's page hands in everything your chests have for it, wherever they are. Items with a small chest on them can also be clicked one by one. The lowest quality that counts goes first. Works where the game lets you hand things in: the Community Center, the abandoned JojaMart and the raccoon.",
                "bundle chests donate deposit hand in automatic community center", icon: IconOr("bundlechests", "chest"));

            foreach (var row in IsJoja ? JojaRows() : CenterRows())
                yield return row;
            foreach (var row in RaccoonRows())
                yield return row;
        }

        private static IEnumerable<MenuOption> CenterRows()
        {
            if (!CanReadNotes)
            {
                yield return new NoteOption("bundles.locked", "Bundles open once you can read the Junimo notes (Forest Magic, under Unlocks below).");
                yield break;
            }
            var cc = Center;
            if (cc == null)
            {
                yield return new NoteOption("bundles.nocc", "The Community Center isn't loaded.");
                yield break;
            }

            yield return new NoteOption("bundles.howto", "Completing a bundle costs no items or gold. Rewards wait in the room's note.");
            yield return new NoteOption("bundles.howto2", "Finish a room inside the Community Center to see the restore scene.");

            var all = BundleInfo.ReadAll();
            foreach (int area in BundleInfo.AreaOrder)
            {
                var bundles = all.Where(b => b.Area == area).ToList();
                if (bundles.Count == 0)
                    continue;
                if (area == JojaMartArea && !JojaMartOpen)
                    continue;

                int a = area;
                string room = BundleInfo.RoomDisplayName(area);
                yield return new HeaderOption(room);

                string roomResult = area switch
                {
                    0 => "Restores the greenhouse.",
                    1 => "Repairs the bridge to the quarry.",
                    2 => "Removes the glittering boulder by the mountain lake.",
                    3 => "Repairs the minecarts.",
                    4 => "Repairs the bus to the desert.",
                    5 => "A thank-you letter tomorrow raises friendship with the villagers.",
                    _ => "Builds the movie theater (starts tomorrow).",
                };
                yield return new ActionsOption($"bundles.room.{area}", room,
                    new Act(() => RoomDone(a) ? "Done" : "Complete room",
                        () => CompleteBundles(BundleInfo.ReadAll().Where(b => b.Area == a && !b.Complete).Select(b => b.Index).ToList()),
                        () => !RoomDone(a) && !IsBusy(a), "achievement"))
                {
                    DynamicLabel = () =>
                    {
                        var now = BundleInfo.ReadAll().Where(b => b.Area == a).ToList();
                        return Tr.F($"{room}: {now.Count(b => b.Complete)}/{now.Count} bundles");
                    },
                    Icon = "star",
                    HostOnly = true,
                    Description = Tr.F($"Completes every bundle left in the {room} and lets the game finish the room. {roomResult} Can't be undone."),
                    Keywords = "bundle community center room complete junimo " + room,
                };

                foreach (var bundle in bundles)
                {
                    int index = bundle.Index;
                    string reward = bundle.RewardText;
                    yield return new ActionsOption($"bundles.b.{index}", bundle.Name,
                        new Act(() => Find(index)?.Complete == true ? "Done" : "Complete",
                            () => CompleteBundles(new[] { index }),
                            () => Find(index)?.Complete == false && !IsBusy(a), "newArtifact"))
                    {
                        DynamicLabel = () =>
                        {
                            var now = Find(index);
                            return now == null ? bundle.Name : $"{now.Name} ({now.DoneCount}/{now.Slots})";
                        },
                        Icon = bundle.Icon ?? "gift",
                        HostOnly = true,
                        Description = Tr.F($"{bundle.ColourName} bundle in the {room}. {bundle.MissingText}")
                            + (reward.Length > 0 ? Tr.F($" Reward: {reward}.") : "")
                            + (bundle.Complete ? "" : " Can't be undone."),
                        Keywords = $"bundle community center {room} {bundle.ColourName} "
                            + string.Join(" ", bundle.Ingredients.Select(i => i.Text)),
                    };
                }
            }
        }
    }
}
