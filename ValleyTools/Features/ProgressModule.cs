using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Quests;
using StardewValley.SpecialOrders;
using StardewValley.SpecialOrders.Objectives;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>Progress page: finish quests and special orders, top up special currencies, Ginger Island parrots, museum and stardrops.</summary>
    internal sealed partial class ProgressModule : FeatureModule
    {
        public override string Id => "progress";
        public override string Name => "Progress";
        public override string Icon => IconOr("progress", "trophy");
        public override bool TopTab => true;

        private static string IconOr(string wanted, string fallback) => Mod.Icons.ContainsKey(wanted) ? wanted : fallback;

        private static bool Ready => Context.IsWorldReady && Game1.player != null;

        /// <summary>Run a menu action safely and refresh the page afterwards.</summary>
        private static void Run(string what, Action action)
        {
            if (!Ready)
                return;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Monitor.Log($"Progress: '{what}' failed.\n{ex}", LogLevel.Error);
                Game1.showRedMessage(Tr.T("That didn't work (see the SMAPI log)."));
            }
            Mod.RebuildMenu();
        }

        public override IEnumerable<MenuOption> Build()
        {
            if (!Ready)
            {
                yield return new NoteOption("progress.noworld", "Load a save to see your progress.");
                yield break;
            }

            foreach (var row in this.QuestRows())
                yield return row;
            foreach (var row in this.CurrencyRows())
                yield return row;
            foreach (var row in IslandRows())
                yield return row;
            foreach (var row in MuseumRows())
                yield return row;
            foreach (var row in StardropRows())
                yield return row;
        }

        /************ quests ************/

        private IEnumerable<MenuOption> QuestRows()
        {
            yield return new HeaderOption("Active quests");
            var quests = Game1.player.questLog.Where(q => q != null).ToList();
            if (quests.Count == 0)
                yield return new NoteOption("progress.quest.none", "No quests in your journal.");
            for (int i = 0; i < quests.Count; i++)
            {
                Quest quest = quests[i];
                string name = SafeName(quest.GetName, "Quest");
                yield return new ActionsOption($"progress.quest.{quest.id.Value}.{i}", name,
                    new Act(() => quest.completed.Value ? "Done" : "Complete", () => Run("complete quest", () => CompleteQuest(quest)), () => !quest.completed.Value && Game1.player.questLog.Contains(quest), "questcomplete"))
                {
                    DynamicLabel = () => quest.completed.Value ? Tr.F($"{name} (reward waiting in journal)") : name,
                    Description = "Completes the quest the normal way: follow-up quests start and any reward goes to your journal to claim.",
                    Keywords = "quest journal finish complete reward",
                    Icon = "scroll",
                };
            }

            yield return new HeaderOption("Special orders");
            var orders = Game1.player.team.specialOrders.Where(o => o != null).ToList();
            if (orders.Count == 0)
                yield return new NoteOption("progress.order.none", "No special orders running.");
            for (int i = 0; i < orders.Count; i++)
            {
                SpecialOrder order = orders[i];
                string name = SafeName(order.GetName, "Special order");
                yield return new ActionsOption($"progress.order.{order.questKey.Value}.{i}", name,
                    new Act(() => order.questState.Value == SpecialOrderStatus.InProgress ? "Complete" : "Done", () => Run("complete special order", () => CompleteOrder(order)), () => order.questState.Value == SpecialOrderStatus.InProgress, "questcomplete"))
                {
                    DynamicLabel = () => order.questState.Value switch
                    {
                        SpecialOrderStatus.Complete => Tr.F($"{name} (complete)"),
                        SpecialOrderStatus.Failed => Tr.F($"{name} (failed)"),
                        _ => Tr.F($"{name} ({order.GetCompleteObjectivesCount()}/{order.objectives.Count} goals)"),
                    },
                    Description = "Marks every goal done so the order finishes and pays out the usual rewards.",
                    Keywords = "special order board qi quest finish complete",
                    HostOnly = true,
                    Icon = "calendar",
                };
            }
        }

        private static string SafeName(Func<string> get, string fallback)
        {
            try
            {
                string name = get();
                return string.IsNullOrWhiteSpace(name) ? fallback : name;
            }
            catch
            {
                return fallback;
            }
        }

        private static void CompleteQuest(Quest quest)
        {
            if (quest.completed.Value || !Game1.player.questLog.Contains(quest))
                return;
            quest.questComplete();
        }

        private static void CompleteOrder(SpecialOrder order)
        {
            if (!Ui.IsHost || order.questState.Value != SpecialOrderStatus.InProgress)
                return;

            foreach (OrderObjective objective in order.objectives.ToList())
            {
                if (objective == null || objective.failOnCompletion.Value)
                    continue;
                if (objective is DonateObjective donate)
                    donate.confirmed.Value = true;
                objective.SetCount(objective.GetMaxCount());
                objective.CheckCompletion(play_sound: false);
            }
            order.CheckCompletion();

            if (order.questState.Value == SpecialOrderStatus.InProgress)
            {
                // goals weren't registered yet (e.g. just accepted): finish it the way CheckCompletion does
                order.participants.TryAdd(Game1.player.UniqueMultiplayerID, true);
                foreach (long id in order.participants.Keys)
                    order.unclaimedRewards.TryAdd(id, true);
                order.HostHandleQuestEnd();
                Game1.player.team.completedSpecialOrders.Add(order.questKey.Value);
                order.questState.Value = SpecialOrderStatus.Complete;
            }
            Game1.dayTimeMoneyBox.questsDirty = true;
        }

        /************ currencies ************/

        private IEnumerable<MenuOption> CurrencyRows()
        {
            yield return new HeaderOption("Currencies");

            yield return new ActionsOption("progress.qigems", "Qi Gems",
                Do("-10", () => Run("qi gems", () => Game1.player.QiGems = Math.Max(0, Game1.player.QiGems - 10))),
                Do("+10", () => Run("qi gems", () => Game1.player.QiGems += 10), "purchase"),
                Do("+100", () => Run("qi gems", () => Game1.player.QiGems += 100), "purchase"))
            {
                DynamicLabel = () => Tr.F($"Qi Gems: {Game1.player.QiGems}"),
                Description = "Adds or removes Qi Gems (spent in Qi's Walnut Room).",
                Keywords = "qi gem currency walnut room",
                Icon = "item:(O)858",
            };

            yield return new ActionsOption("progress.walnuts", "Golden walnuts",
                Do("+1", () => Run("walnuts", () => AddWalnuts(1)), "purchase"),
                Do("+10", () => Run("walnuts", () => AddWalnuts(10)), "purchase"))
            {
                DynamicLabel = () => Tr.F($"Golden walnuts: {Game1.netWorldState.Value.GoldenWalnuts} to spend, {Math.Min(130, Game1.netWorldState.Value.GoldenWalnutsFound)}/130 found"),
                Description = "Adds walnuts to the shared stash and counts them as found (so Qi's door and the found total move too). The island's hint list still tracks the real ones.",
                Keywords = "golden walnut nut ginger island parrot currency",
                HostOnly = true,
                Icon = "item:(O)73",
            };

            yield return new ActionsOption("progress.clubcoins", "Casino Qi coins",
                Do("+100", () => Run("club coins", () => Game1.player.clubCoins += 100), "purchase"),
                Do("+1000", () => Run("club coins", () => Game1.player.clubCoins += 1000), "purchase"),
                Do("+10000", () => Run("club coins", () => Game1.player.clubCoins += 10000), "purchase"))
            {
                DynamicLabel = () => Tr.F($"Casino Qi coins: {Game1.player.clubCoins}"),
                Description = "Adds coins for the Calico Desert casino games and shop.",
                Keywords = "club coins casino qi coins calico desert",
                Icon = "dice",
            };
        }

        private static void AddWalnuts(int amount)
        {
            if (!Ui.IsHost)
                return;
            var world = Game1.netWorldState.Value;
            world.GoldenWalnuts += amount;
            // the found counter normally stops at 130
            if (world.GoldenWalnutsFound < 130)
                world.GoldenWalnutsFound = Math.Min(130, world.GoldenWalnutsFound + amount);
        }
    }
}
