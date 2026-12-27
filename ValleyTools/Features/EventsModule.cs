using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Locations;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>
    /// The Events page: skip or stop any event, show event ids, each villager's heart events (seen or not, what they
    /// need), the events you could trigger today, watch any event again, events that repeat every day, and tools for
    /// mail, dialogue replies and quests. (Ideas from Event Repeater and Event Lookup, built on the game's own event
    /// data and precondition checks, so modded events are included.)
    /// </summary>
    internal sealed class EventsModule : FeatureModule
    {
        private const string KeyShowId = "events.showid";
        private const string KeySkip = "events.skip";
        private const string KeyStop = "events.stop";
        private const string KeyNpc = "events.npc";
        private const string KeyShowSeen = "events.showseen";
        /// <summary>Per save (in the player's mod data): event ids forgotten every morning so they can happen again.</summary>
        private const string RepeatData = "K4rthus.StardewGCore/events.repeat";

        public override string Id => "events";
        public override string Name => "Events";
        public override string Icon => "events";

        private static bool SkipOn => Val(KeySkip, 1) != 0;
        private static bool StopOn => Val(KeyStop, 1) != 0;

        /************ the game's events ************/

        private sealed record EventInfo(string Id, string Key, GameLocation Location, string[] Preconditions, List<(string Npc, int Hearts)> Hearts, bool Marker);

        private static List<EventInfo>? events;
        private static string lastEvent = "";
        private bool readFailed;
        private static string? watching;
        private static int forgetStoppedIn;
        private static string stoppedEvent = "";

        private static string eventQuery = "", mailQuery = "", replyQuery = "", questQuery = "";

        public override void DayStarted()
        {
            events = null;
            reading = null;
            var repeat = RepeatList();
            int removed = repeat.Count(id => Game1.player.eventsSeen.Remove(id));
            if (removed > 0)
                Monitor.Log($"Events: {removed} repeating event(s) can happen again today.", LogLevel.Trace);
        }

        /// <summary>Every event in every location's event data (all locations, modded ones too).</summary>
        private static List<EventInfo> Events()
        {
            while (events == null)
                ReadNext();
            return events;
        }

        /// <summary>The event data is read one place at a time, a place per tick, so the first menu of the day doesn't have to read it all at once.</summary>
        private static IEnumerator<GameLocation>? reading;

        private static void ReadNext()
        {
            reading ??= ReadEvents().GetEnumerator();
            if (!reading.MoveNext())
                reading = null;
        }

        /// <summary>Reads every place's events, pausing after each place, and sets <see cref="events"/> at the end.</summary>
        private static IEnumerable<GameLocation> ReadEvents()
        {
            var list = new List<EventInfo>();
            var seenIds = new HashSet<string>();
            foreach (var location in Game1.locations.ToList())
            {
                yield return location;
                Dictionary<string, string>? data;
                try
                {
                    if (!location.TryGetLocationEvents(out _, out data) || data == null)
                        continue;
                }
                catch
                {
                    continue;
                }
                foreach (string key in data.Keys)
                {
                    if (!key.Contains('/'))
                        continue; // a fork or a script piece, not an event that can start on its own
                    string[] parts = Event.SplitPreconditions(key);
                    if (parts.Length == 0 || string.IsNullOrWhiteSpace(parts[0]) || !seenIds.Add(parts[0]))
                        continue;
                    var pre = parts.Skip(1).ToArray();
                    var hearts = new List<(string, int)>();
                    bool marker = false;
                    foreach (string p in pre)
                    {
                        string[] args = ArgUtility.SplitBySpaceQuoteAware(p);
                        string name = Canonical(args[0]);
                        if (name == "Friendship")
                        {
                            for (int i = 1; i + 1 < args.Length; i += 2)
                                if (int.TryParse(args[i + 1], out int points))
                                    hearts.Add((args[i], points / 250));
                        }
                        else if (name == "Dating" && args.Length > 1)
                            hearts.Add((args[1], 8));
                        else if (name == "SendMail")
                            marker = true; // not an event: a hidden trigger that sends a letter
                    }
                    list.Add(new EventInfo(parts[0], key, location, pre, hearts, marker));
                }
            }
            events = list;
        }

        /************ preconditions in plain words ************/

        private static readonly Dictionary<string, string> Aliases = new()
        {
            ["e"] = "SawEvent", ["k"] = "NotSawEvent", ["h"] = "MissingPet", ["H"] = "IsHost", ["Hn"] = "HostMail", ["Hl"] = "NotHostMail",
            ["*"] = "WorldState", ["*n"] = "HostOrLocalMail", ["*l"] = "NotHostOrLocalMail", ["m"] = "EarnedMoney", ["M"] = "HasMoney",
            ["c"] = "FreeInventorySlots", ["C"] = "CommunityCenterOrWarehouseDone", ["X"] = "NotCommunityCenterOrWarehouseDone",
            ["D"] = "Dating", ["j"] = "DaysPlayed", ["J"] = "JojaBundlesDone", ["f"] = "Friendship", ["F"] = "NotFestivalDay",
            ["r"] = "Random", ["s"] = "Shipped", ["S"] = "SawSecretNote", ["q"] = "ChoseDialogueAnswers", ["n"] = "LocalMail",
            ["N"] = "GoldenWalnuts", ["l"] = "NotLocalMail", ["L"] = "InUpgradedHouse", ["t"] = "Time", ["w"] = "Weather",
            ["d"] = "NotDayOfWeek", ["O"] = "Spouse", ["o"] = "NotSpouse", ["R"] = "Roommate", ["Rf"] = "NotRoommate",
            ["v"] = "NpcVisible", ["p"] = "NpcVisibleHere", ["z"] = "NotSeason", ["B"] = "SpouseBed", ["b"] = "ReachedMineBottom",
            ["y"] = "Year", ["g"] = "Gender", ["i"] = "HasItem", ["a"] = "Tile", ["A"] = "NotActiveDialogueEvent", ["x"] = "SendMail",
            ["u"] = "DayOfMonth", ["U"] = "NotUpcomingFestival", ["G"] = "GameStateQuery",
        };

        private static string Canonical(string name)
        {
            name = name.TrimStart('!');
            return Aliases.TryGetValue(name, out string? full) ? full : name;
        }

        /// <summary>Conditions that depend on the moment (the hour, who's around, what you carry, luck), not on progress.</summary>
        private static bool Momentary(string name)
            => name is "Time" or "NpcVisibleHere" or "NpcVisible" or "HasItem" or "Random" or "FreeInventorySlots" or "Tile" or "Weather" or "NotDayOfWeek" or "DayOfWeek" or "HasMoney";

        private static string Npc(string name) => Game1.getCharacterFromName(name)?.displayName ?? name;

        private static string Time(string raw) => int.TryParse(raw, out int t) ? Game1.getTimeOfDayString(t) : raw;

        private static string Describe(string precondition)
        {
            string[] a = ArgUtility.SplitBySpaceQuoteAware(precondition);
            bool not = a[0].StartsWith('!');
            string name = Canonical(a[0]);
            string Arg(int i) => i < a.Length ? a[i] : "";
            string Rest(int from) => string.Join(", ", a.Skip(from));
            string text = name switch
            {
                "Friendship" => string.Join(", ", Enumerable.Range(0, (a.Length - 1) / 2).Select(i =>
                    Tr.F($"{(int.TryParse(Arg(2 + i * 2), out int pts) ? pts / 250 : 0)} hearts with {Npc(Arg(1 + i * 2))}"))),
                "Dating" => Tr.F($"dating {Npc(Arg(1))}"),
                "Spouse" => Tr.F($"married to {Npc(Arg(1))}"),
                "NotSpouse" => Tr.F($"not married to {Npc(Arg(1))}"),
                "Roommate" => Tr.T("has a roommate"),
                "NotRoommate" => Tr.T("no roommate"),
                "SawEvent" => Tr.F($"seen event {Rest(1)}"),
                "NotSawEvent" => Tr.F($"not seen event {Rest(1)}"),
                "Time" => Tr.F($"between {Time(Arg(1))} and {Time(Arg(2))}"),
                "Weather" => Arg(1) == "rainy" ? Tr.T("raining") : Arg(1) == "sunny" ? Tr.T("not raining") : Tr.F($"weather: {Rest(1)}"),
                "Season" => Tr.F($"season: {Rest(1)}"),
                "NotSeason" => Tr.F($"not in {Rest(1)}"),
                "DayOfWeek" => Tr.F($"on {Rest(1)}"),
                "NotDayOfWeek" => Tr.F($"not on {Rest(1)}"),
                "DayOfMonth" => Tr.F($"on day {Rest(1)} of the month"),
                "Year" => Arg(1) == "1" ? Tr.T("in year 1") : Tr.F($"year {Arg(1)} or later"),
                "DaysPlayed" => Tr.F($"played at least {Arg(1)} days"),
                "LocalMail" or "HostMail" or "HostOrLocalMail" => Tr.F($"has flag {Rest(1)}"),
                "NotLocalMail" or "NotHostMail" or "NotHostOrLocalMail" => Tr.F($"doesn't have flag {Rest(1)}"),
                "WorldState" => Tr.F($"world flag {Rest(1)}"),
                "HasItem" => Tr.F($"carrying {ItemRegistry.GetData(Arg(1))?.DisplayName ?? Arg(1)}"),
                "NpcVisibleHere" => Tr.F($"{Npc(Arg(1))} is here"),
                "NpcVisible" => Tr.F($"{Npc(Arg(1))} is out and about"),
                "Random" => float.TryParse(Arg(1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float chance) ? Tr.F($"{Math.Round(chance * 100)}% chance") : Tr.T("random chance"),
                "FreeInventorySlots" => Tr.F($"{Arg(1)} free backpack slots"),
                "HasMoney" => Tr.F($"carrying {Arg(1)}g"),
                "EarnedMoney" => Tr.F($"earned {Arg(1)}g in total"),
                "NotFestivalDay" => Tr.T("no festival today"),
                "FestivalDay" => Tr.T("a festival day"),
                "NotUpcomingFestival" => Tr.F($"no festival in the next {Arg(1)} days"),
                "UpcomingFestival" => Tr.F($"a festival in the next {Arg(1)} days"),
                "CommunityCenterOrWarehouseDone" => Tr.T("Community Center or Joja warehouse finished"),
                "NotCommunityCenterOrWarehouseDone" => Tr.T("Community Center and Joja warehouse not finished"),
                "JojaBundlesDone" => Tr.T("Joja warehouse finished"),
                "InUpgradedHouse" => Tr.F($"house upgraded {(a.Length > 1 ? Arg(1) : "2")}+ times"),
                "ChoseDialogueAnswers" => Tr.T("picked a certain answer earlier"),
                "Tile" => Tr.T("entering from a certain spot"),
                "Gender" => Arg(1) == "male" ? Tr.T("playing a male farmer") : Tr.T("playing a female farmer"),
                "ReachedMineBottom" => Tr.T("reached the bottom of the mines"),
                "GoldenWalnuts" => Tr.F($"found {Arg(1)} golden walnuts"),
                "Shipped" => Tr.T("shipped certain items"),
                "SawSecretNote" => Tr.F($"read secret note {Arg(1)}"),
                "MissingPet" => Tr.T("no pet yet"),
                "IsHost" => Tr.T("host player"),
                "SpouseBed" => Tr.T("spouse sleeps in your bed"),
                "Skill" => Tr.F($"{Arg(1)} level {Arg(2)}"),
                "GameStateQuery" => Tr.T("a special game condition"),
                "ActiveDialogueEvent" => Tr.T("a dialogue topic is active"),
                "NotActiveDialogueEvent" => Tr.T("a dialogue topic isn't active"),
                _ => precondition,
            };
            return not ? Tr.F($"NOT ({text})") : text;
        }

        private static bool Met(EventInfo e, string precondition)
        {
            try
            {
                return Event.CheckPrecondition(e.Location, e.Id, precondition);
            }
            catch
            {
                return false;
            }
        }

        private static string Conditions(EventInfo e, bool momentaryOnly = false)
        {
            var parts = new List<string>();
            foreach (string p in e.Preconditions)
            {
                string name = Canonical(ArgUtility.SplitBySpaceQuoteAware(p)[0]);
                if (name == "SendMail" || momentaryOnly && !Momentary(name))
                    continue;
                parts.Add($"{Tr.T(Describe(p))} ({(Met(e, p) ? Tr.T("yes") : Tr.T("not yet"))})");
            }
            return parts.Count == 0 ? Tr.T("No conditions.") : string.Join("; ", parts) + ".";
        }

        /// <summary>A villager's own events for the Lookup window: the seen ones in one line, then each one still to come with what it needs.</summary>
        internal static List<string> EventsOf(NPC npc, bool noSpoilers)
        {
            var lines = new List<string>();
            var own = Events().Where(e => !e.Marker && e.Hearts.Any(h => h.Npc == npc.Name)).OrderBy(e => e.Hearts.First(h => h.Npc == npc.Name).Hearts).ToList();
            if (own.Count == 0)
                return lines;
            int HeartsOf(EventInfo e) => e.Hearts.First(h => h.Npc == npc.Name).Hearts;
            var seen = own.Where(e => Seen(e.Id)).ToList();
            var coming = own.Where(e => !Seen(e.Id)).ToList();
            if (seen.Count > 0)
                lines.Add($"{Tr.T("Seen")}: {string.Join(", ", seen.Select(HeartsOf).Distinct())} {Tr.T("hearts")}");
            if (noSpoilers)
            {
                if (coming.Count > 0)
                    lines.Add($"{coming.Count} {Tr.T("still to see")}");
                return lines;
            }
            foreach (var e in coming)
            {
                var needs = new List<string>();
                foreach (string p in e.Preconditions)
                {
                    string[] words = ArgUtility.SplitBySpaceQuoteAware(p);
                    string name = Canonical(words[0]);
                    if (name is "SendMail" or "NotSawEvent" or "NotActiveDialogueEvent" || name == "Friendship" && words.Length == 3)
                        continue; // the hearts are said first
                    string need = Tr.T(Describe(p));
                    needs.Add(Momentary(name) ? need : $"{need} ({(Met(e, p) ? Tr.T("done") : Tr.T("not yet"))})");
                }
                string where = e.Location.DisplayName ?? e.Location.Name;
                lines.Add($"{HeartsOf(e)} {Tr.T("hearts")}, {where}" + (needs.Count > 0 ? ": " + string.Join("; ", needs) : ""));
            }
            return lines;
        }

        private static bool Seen(string id) => Game1.player.eventsSeen.Contains(id);

        /************ repeating events ************/

        private static List<string> RepeatList()
            => Game1.player?.modData.TryGetValue(RepeatData, out string? raw) == true && !string.IsNullOrWhiteSpace(raw)
                ? raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
                : new List<string>();

        private static void SaveRepeat(List<string> list)
        {
            if (list.Count == 0)
                Game1.player.modData.Remove(RepeatData);
            else
                Game1.player.modData[RepeatData] = string.Join(",", list.Distinct());
        }

        private static void ToggleRepeat(string id)
        {
            var list = RepeatList();
            if (!list.Remove(id))
            {
                list.Add(id);
                Game1.player.eventsSeen.Remove(id);
            }
            SaveRepeat(list);
            Mod.RebuildMenu();
        }

        /************ actions ************/

        private static void Watch(string id)
        {
            if (Game1.CurrentEvent != null || Game1.eventUp)
            {
                Game1.showRedMessage(Tr.T("An event is already playing."));
                return;
            }
            bool wasSeen = Seen(id);
            Game1.exitActiveMenu();
            watching = wasSeen ? null : id;
            if (!Game1.PlayEvent(id, checkPreconditions: false, checkSeen: false))
                Game1.showRedMessage(Tr.F($"Event {id} can't be played from here."));
        }

        private static void Forget(string id)
        {
            Game1.player.eventsSeen.Remove(id);
            Mod.RebuildMenu();
        }

        private static void MarkSeen(string id)
        {
            Game1.player.eventsSeen.Add(id);
            Mod.RebuildMenu();
        }

        private static ActionsOption EventRow(EventInfo e, string label, string? icon = null)
        {
            bool seen = Seen(e.Id);
            bool repeats = RepeatList().Contains(e.Id);
            string where = e.Location.DisplayName ?? e.Location.Name;
            return new ActionsOption("events.ev." + e.Id, label,
                Do("Watch", () => Watch(e.Id), "bigSelect"),
                seen ? Do("Forget", () => Forget(e.Id)) : Do("Mark seen", () => MarkSeen(e.Id)),
                Do(repeats ? "Stop repeating" : "Repeat", () => ToggleRepeat(e.Id)))
            {
                Description = Tr.F($"Event {e.Id} at {where}. {(seen ? Tr.T("Seen.") : Tr.T("Not seen yet."))}{(repeats ? Tr.T(" Repeats every day.") : "")}\nNeeds: {Conditions(e)}\n")
                    + Tr.T("Watch plays it now wherever you are (its conditions are skipped). Forget lets it happen again by itself. Repeat forgets it every morning."),
                Keywords = $"event {e.Id} {e.Location.Name} {where}",
                Icon = icon ?? (seen ? "heartfill" : "eye"),
            };
        }

        /************ hooks ************/

        public override void Update(uint ticks)
        {
            if (!Context.IsWorldReady)
                return;
            if (events == null && !this.readFailed)
            {
                try
                {
                    ReadNext();
                }
                catch (Exception)
                {
                    this.readFailed = true; // the page tries again and says what's wrong
                    reading = null;
                }
            }
            var current = Game1.CurrentEvent;
            if (current != null && current.id != lastEvent && !current.isFestival)
            {
                lastEvent = current.id;
                if (On(KeyShowId))
                    Game1.addHUDMessage(new HUDMessage(Tr.F($"Event {current.id}")) { noIcon = true });
            }
            if (current == null && watching != null)
                watching = null;
            if (forgetStoppedIn > 0 && --forgetStoppedIn == 0 && stoppedEvent.Length > 0)
                Game1.player.eventsSeen.Remove(stoppedEvent); // a stopped event never really happened
        }

        public override void Patch(HarmonyLib.Harmony harmony)
        {
            // G-Core only passes keys to pages while the player is free, and during an event they aren't
            Mod.Helper.Events.Input.ButtonsChanged += (_, _) =>
            {
                try
                {
                    EventKeys();
                }
                catch (Exception ex)
                {
                    Monitor.Log($"Event keys failed.\n{ex}", LogLevel.Warn);
                }
            };
        }

        private static void EventKeys()
        {
            var current = Game1.CurrentEvent;
            if (!Context.IsWorldReady || current == null || current.isFestival)
                return;
            if (SkipOn && Mod.Config.EventSkipKey.JustPressed())
            {
                Mod.Helper.Input.SuppressActiveKeybinds(Mod.Config.EventSkipKey);
                try
                {
                    current.skipEvent();
                    if (On(KeyShowId))
                        Game1.addHUDMessage(new HUDMessage(Tr.F($"Event {current.id} skipped")) { noIcon = true });
                }
                catch (Exception ex)
                {
                    Monitor.Log($"Couldn't skip event {current.id}.\n{ex}", LogLevel.Warn);
                }
            }
            else if (StopOn && Mod.Config.EventStopKey.JustPressed())
            {
                Mod.Helper.Input.SuppressActiveKeybinds(Mod.Config.EventStopKey);
                try
                {
                    string at = current.currentCommand >= 0 && current.currentCommand < current.eventCommands.Length ? current.eventCommands[current.currentCommand] : "?";
                    Monitor.Log($"Event {current.id} was stopped at the command: {at}", LogLevel.Info);
                    stoppedEvent = current.id;
                    forgetStoppedIn = 120;
                    current.exitEvent();
                    var home = Utility.getHomeOfFarmer(Game1.player);
                    var bed = home.GetPlayerBedSpot();
                    Game1.warpFarmer(home.NameOrUniqueName, bed.X, bed.Y, 2);
                    Game1.addHUDMessage(new HUDMessage(Tr.F($"Event {current.id} stopped. You're back home; it can happen again.")) { noIcon = true });
                }
                catch (Exception ex)
                {
                    Monitor.Log($"Couldn't stop event {current.id}.\n{ex}", LogLevel.Warn);
                }
            }
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            var rows = new List<MenuOption>();

            rows.Add(new HeaderOption("While an event plays"));
            rows.Add(new ToggleOption(KeySkip, "Skip any event", () => SkipOn, v => Set(KeySkip, v ? 1 : 0))
            {
                DynamicLabel = () => Mod.Config.EventSkipKey.IsBound ? $"{Tr.T("Skip any event")} ({Mod.Config.EventSkipKey})" : "Skip any event",
                Description = "Press the key to skip the event that's playing, even one the game won't let you skip, as if its skip button had been pressed (it still counts as seen and gives what skipping gives). Set the key under Settings > Keys.",
                Keywords = "event skip cutscene key repeater",
                Icon = "eventskip",
            });
            rows.Add(new ToggleOption(KeyStop, "Stop a stuck event", () => StopOn, v => Set(KeyStop, v ? 1 : 0))
            {
                DynamicLabel = () => Mod.Config.EventStopKey.IsBound ? $"{Tr.T("Stop a stuck event")} ({Mod.Config.EventStopKey})" : "Stop a stuck event",
                Description = "For an event that froze: the key ends it on the spot and takes you home to bed. It doesn't count as seen, so it can happen again; the command it stopped at goes to the SMAPI log.",
                Keywords = "event stop stuck frozen broken emergency key",
                Icon = "eventstop",
            });
            rows.Add(Toggle(KeyShowId, "Show event IDs", "When an event starts, a small message shows its ID (handy for the buttons below and for mod authors).", "event id number show debug", icon: "eventid"));

            if (!Context.IsWorldReady || Game1.player == null)
            {
                rows.Add(new NoteOption("events.noworld", "Load a save to see your events."));
                return rows;
            }

            List<EventInfo> all;
            try
            {
                all = Events();
            }
            catch (Exception ex)
            {
                Monitor.Log($"Couldn't read the event data.\n{ex}", LogLevel.Warn);
                rows.Add(new NoteOption("events.error", "Couldn't read the event data. See the SMAPI log."));
                return rows;
            }
            var byId = all.ToDictionary(e => e.Id);

            // watch again
            rows.Add(new HeaderOption("Watch again"));
            if (lastEvent.Length > 0 && byId.TryGetValue(lastEvent, out var last))
                rows.Add(EventRow(last, "Last event", "rewind"));
            else
                rows.Add(new NoteOption("events.nolast", "The last event you watch shows here, ready to play again."));
            var repeat = RepeatList();
            foreach (string id in repeat)
            {
                if (byId.TryGetValue(id, out var ev))
                    rows.Add(EventRow(ev, Tr.F($"Repeats: {ev.Location.DisplayName ?? ev.Location.Name} ({id})"), "rewind"));
                else
                    rows.Add(new ActionsOption("events.rep." + id, Tr.F($"Repeats: event {id}"), Do("Stop repeating", () => ToggleRepeat(id)))
                    {
                        Description = "This event isn't in the game data any more (its mod may be gone).",
                        Icon = "eventreplay",
                    });
            }

            // heart events per villager
            var villagers = all.SelectMany(e => e.Hearts.Select(h => h.Npc)).Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(n => Game1.getCharacterFromName(n) != null)
                .OrderBy(n => Npc(n), StringComparer.CurrentCultureIgnoreCase).ToList();
            rows.Add(new HeaderOption("Heart events"));
            if (villagers.Count > 0)
            {
                int pick = Math.Clamp(Val(KeyNpc), 0, villagers.Count - 1);
                string npc = villagers[pick];
                var list = all.Where(e => !e.Marker && e.Hearts.Any(h => h.Npc.Equals(npc, StringComparison.OrdinalIgnoreCase)))
                    .Select(e => (Event: e, Hearts: e.Hearts.First(h => h.Npc.Equals(npc, StringComparison.OrdinalIgnoreCase)).Hearts))
                    .OrderBy(x => x.Hearts).ToList();
                int seenCount = list.Count(x => Seen(x.Event.Id));
                rows.Add(new ChoiceOption(KeyNpc, "Villager", villagers.Select(Npc).ToArray(), () => pick, v => { Set(KeyNpc, v); Mod.RebuildMenu(); })
                {
                    Description = "Whose heart events to list: each one's hearts, where it happens, whether you've seen it and what it needs.",
                    Keywords = "event heart villager npc friendship cutscene lookup",
                    Icon = "portrait:" + npc,
                });
                rows.Add(new NoteOption("events.npcsum", Tr.F($"{Npc(npc)}: {seenCount} of {list.Count} heart events seen.")));
                foreach (var (ev, hearts) in list)
                    rows.Add(EventRow(ev, Tr.F($"{hearts} hearts: {ev.Location.DisplayName ?? ev.Location.Name}{(Seen(ev.Id) ? Tr.T(" (seen)") : "")}")));
            }
            else
                rows.Add(new NoteOption("events.nohearts", "No heart events found."));

            // ready now
            rows.Add(new HeaderOption("Ready now"));
            rows.Add(new ToggleOption(KeyShowSeen, "Include seen events", () => On(KeyShowSeen), v => { Set(KeyShowSeen, v); Mod.RebuildMenu(); })
            {
                Description = "Also list events you've seen whose conditions are met (to watch again).",
                Keywords = "event ready available seen",
                Icon = "eventready",
            });
            bool includeSeen = On(KeyShowSeen);
            var ready = all.Where(e => !e.Marker && (includeSeen || !Seen(e.Id)) && Game1.player.locationsVisited.Contains(e.Location.Name)
                    && e.Preconditions.All(p => Momentary(Canonical(ArgUtility.SplitBySpaceQuoteAware(p)[0])) || Canonical(ArgUtility.SplitBySpaceQuoteAware(p)[0]) == "SendMail" || Met(e, p)))
                .OrderBy(e => e.Location.DisplayName).Take(40).ToList();
            if (ready.Count == 0)
                rows.Add(new NoteOption("events.noready", "Nothing new can happen today from where you've been."));
            foreach (var ev in ready)
            {
                var row = EventRow(ev, $"{ev.Location.DisplayName ?? ev.Location.Name}: {(ev.Hearts.Count > 0 ? string.Join(", ", ev.Hearts.Select(h => Tr.F($"{Npc(h.Npc)} {h.Hearts} hearts"))) : Tr.F($"event {ev.Id}"))}");
                rows.Add(row);
            }
            rows.Add(new NoteOption("events.readynote", "Listed when everything but the moment is ready: hover a row to see what's still needed (the hour, who's around, what you carry, the weather)."));

            // find
            rows.Add(new HeaderOption("Find"));
            rows.Add(new TextInputOption("events.find", "Find an event", eventQuery, t => eventQuery = t ?? "", _ => Mod.RebuildMenu())
            {
                Placeholder = "ID, place or villager, then Enter",
                Description = "Type part of an event ID, a place or a villager's name and press Enter.",
                Keywords = "event find search id",
                Icon = "eventfind",
            });
            string q = eventQuery.Trim();
            if (q.Length > 0)
            {
                var found = all.Where(e => !e.Marker && (e.Id.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || e.Location.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || (e.Location.DisplayName ?? "").Contains(q, StringComparison.OrdinalIgnoreCase)
                        || e.Hearts.Any(h => h.Npc.Contains(q, StringComparison.OrdinalIgnoreCase) || Npc(h.Npc).Contains(q, StringComparison.OrdinalIgnoreCase))))
                    .Take(25).ToList();
                if (found.Count == 0)
                    rows.Add(new NoteOption("events.nofind", "No event matches."));
                foreach (var ev in found)
                    rows.Add(EventRow(ev, $"{ev.Id}: {ev.Location.DisplayName ?? ev.Location.Name}{(Seen(ev.Id) ? " (seen)" : "")}"));
            }

            this.MailRows(rows);
            this.ReplyRows(rows);
            this.QuestRows(rows);
            return rows;
        }

        private void MailRows(List<MenuOption> rows)
        {
            rows.Add(new TextInputOption("events.mail", "Find mail", mailQuery, t => mailQuery = t ?? "", _ => Mod.RebuildMenu())
            {
                Placeholder = "Letter or flag ID, then Enter",
                Description = "Type part of a letter's ID (or a mail flag) and press Enter: send it, or forget it so it can arrive or trigger again.",
                Keywords = "mail letter flag send forget repeater",
                Icon = "eventmail",
            });
            string q = mailQuery.Trim();
            if (q.Length == 0)
                return;
            Dictionary<string, string> mail;
            try
            {
                mail = DataLoader.Mail(Game1.content);
            }
            catch
            {
                mail = new();
            }
            var ids = mail.Keys.Where(k => k.Contains(q, StringComparison.OrdinalIgnoreCase)).OrderBy(k => k.Length).Take(12).ToList();
            if (!ids.Contains(q, StringComparer.OrdinalIgnoreCase))
                ids.Insert(0, q); // the exact text: a flag that isn't a letter
            foreach (string id in ids)
            {
                bool got = Game1.player.mailReceived.Contains(id);
                bool isLetter = mail.TryGetValue(id, out string? text);
                string preview = isLetter ? (text ?? "").Split('%')[0].Split("[#]")[0].Replace("^", " ").Replace("@", Game1.player.Name) : "";
                if (preview.Length > 160)
                    preview = preview[..160] + "...";
                rows.Add(new ActionsOption("events.m." + id, $"{id}{(got ? " (received)" : "")}",
                    isLetter ? Do("Send now", () => { Game1.player.mailbox.Add(id); Game1.playSound("newArtifact"); Mod.RebuildMenu(); }) : null!,
                    isLetter ? Do("Tomorrow", () => { Game1.player.mailForTomorrow.Add(id); Game1.playSound("smallSelect"); Mod.RebuildMenu(); }) : null!,
                    got ? Do("Forget", () => { Game1.player.mailReceived.Remove(id); Mod.RebuildMenu(); }) : Do("Mark received", () => { Game1.player.mailReceived.Add(id); Mod.RebuildMenu(); }))
                {
                    Description = isLetter ? Tr.F($"Letter: {preview}") : Tr.T("Not a letter: a flag the game and mods use to remember things. Marking or forgetting it can unlock or reset things."),
                    Icon = "eventmail",
                });
            }
        }

        private void ReplyRows(List<MenuOption> rows)
        {
            rows.Add(new TextInputOption("events.reply", "Dialogue reply ID", replyQuery, t => replyQuery = t ?? "", _ => Mod.RebuildMenu())
            {
                Placeholder = "Reply ID, then Enter",
                Description = "For advanced use: the game remembers some of your answers by ID. Forget one so the question is asked again, or add one.",
                Keywords = "dialogue answer response reply forget repeater",
                Icon = "eventreply",
            });
            string id = replyQuery.Trim();
            if (id.Length == 0)
                return;
            bool has = Game1.player.dialogueQuestionsAnswered.Contains(id);
            rows.Add(new ActionsOption("events.r." + id, Tr.F($"Reply {id}{(has ? Tr.T(" (answered)") : "")}"),
                has ? Do("Forget", () => { Game1.player.dialogueQuestionsAnswered.Remove(id); Mod.RebuildMenu(); })
                    : Do("Mark answered", () => { Game1.player.dialogueQuestionsAnswered.Add(id); Mod.RebuildMenu(); }))
            {
                Description = has ? "You gave this answer. Forget it to be asked again." : "You haven't given this answer.",
                Icon = "eventreply",
            });
        }

        private void QuestRows(List<MenuOption> rows)
        {
            rows.Add(new TextInputOption("events.quest", "Find a quest", questQuery, t => questQuery = t ?? "", _ => Mod.RebuildMenu())
            {
                Placeholder = "Quest name or ID, then Enter",
                Description = "Type part of a quest's name or ID and press Enter: add it to your journal, or complete one you have.",
                Keywords = "quest journal add complete finish repeater",
                Icon = "eventquest",
            });
            string q = questQuery.Trim();
            if (q.Length == 0)
                return;
            Dictionary<string, string> quests;
            try
            {
                quests = DataLoader.Quests(Game1.content);
            }
            catch
            {
                return;
            }
            var found = quests.Select(kv => (Id: kv.Key, Fields: kv.Value.Split('/')))
                .Where(x => x.Id.Contains(q, StringComparison.OrdinalIgnoreCase) || ArgUtility.Get(x.Fields, 1, "").Contains(q, StringComparison.OrdinalIgnoreCase))
                .Take(15).ToList();
            if (found.Count == 0)
                rows.Add(new NoteOption("events.noquest", "No quest matches."));
            foreach (var (qid, fields) in found)
            {
                bool has = Game1.player.hasQuest(qid);
                rows.Add(new ActionsOption("events.q." + qid, $"{ArgUtility.Get(fields, 1, qid)}{(has ? " (in journal)" : "")}",
                    has ? Do("Complete", () => { Game1.player.completeQuest(qid); Mod.RebuildMenu(); }) : Do("Add", () => { Game1.player.addQuest(qid); Mod.RebuildMenu(); }))
                {
                    Description = Tr.F($"Quest {qid}: {ArgUtility.Get(fields, 2, "")}"),
                    Icon = "eventquest",
                });
            }
        }
    }
}
