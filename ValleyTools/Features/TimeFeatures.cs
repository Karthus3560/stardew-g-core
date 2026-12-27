using System;
using System.Linq;
using System.Collections.Generic;
using StardewModdingAPI;
using StardewValley;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    internal static class TimeFeatures
    {
        public static readonly float[] SpeedSteps = { 0.25f, 0.5f, 0.75f, 1f, 1.5f, 2f, 3f, 4f, 6f, 8f };

        private static readonly string[] VanillaWeatherIds = { Game1.weather_sunny, Game1.weather_rain, Game1.weather_lightning, Game1.weather_debris, Game1.weather_snow, Game1.weather_green_rain };
        private static readonly string[] VanillaWeatherNames = { "Sunny", "Rain", "Storm", "Windy", "Snow", "Green rain" };

        /// <summary>The game's weather, then any custom weather from mods built on Cloudy Skies (Weather Wonders' mist, heatwave and so on). Re-read when the menu is built.</summary>
        private static string[] WeatherIds = VanillaWeatherIds;
        private static string[] WeatherNames = VanillaWeatherNames;

        /// <summary>For the gcore_weather command: list every weather, or set tomorrow's by id or name.</summary>
        public static void WeatherCommand(string[] args, StardewModdingAPI.IMonitor monitor)
        {
            RefreshWeatherList();
            if (args.Length > 0 && Context.IsWorldReady && !Context.IsMainPlayer)
            {
                monitor.Log("Only the host can set tomorrow's weather.", LogLevel.Warn);
                return;
            }
            if (args.Length == 0)
            {
                for (int i = 0; i < WeatherIds.Length; i++)
                    monitor.Log($"{WeatherNames[i]} = {WeatherIds[i]}", LogLevel.Info);
                monitor.Log($"Tomorrow: {Game1.weatherForTomorrow}", LogLevel.Info);
                return;
            }
            string want = string.Join(" ", args);
            int index = Array.FindIndex(WeatherIds, id => id.Equals(want, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
                index = Array.FindIndex(WeatherNames, n => n.Equals(want, StringComparison.OrdinalIgnoreCase));
            if (index < 0 || !Context.IsWorldReady)
            {
                monitor.Log($"No weather called '{want}' (or no save loaded). Type gcore_weather to see them.", LogLevel.Warn);
                return;
            }
            SetWeather(index);
            monitor.Log($"Tomorrow's weather set to {WeatherNames[index]} ({WeatherIds[index]}).", LogLevel.Info);
        }

        private static void RefreshWeatherList()
        {
            var custom = Framework.CustomWeather.All();
            WeatherIds = VanillaWeatherIds.Concat(custom.Select(c => c.Id)).ToArray();
            WeatherNames = VanillaWeatherNames.Concat(custom.Select(c => c.Name)).ToArray();
        }
        private static readonly string[] SeasonNames = { "Spring", "Summer", "Fall", "Winter" };

        private static double carry;

        /// <summary>Per-save weather plan on the main player's mod data: "totalDay=weatherId" pairs joined by '|'.</summary>
        private const string PlanKey = "ValleyTools.WeatherPlan";
        private const int PlanDays = 7;
        /// <summary>Master switch for the weather plan (on by default): off, the game rolls every day's weather itself.</summary>
        private const string UsePlanKey = "time.weather.useplan";
        private static bool UsePlan => ModEntry.Instance.Config.Cheats.Get(UsePlanKey, 1) != 0;
        private static int planCheckedDay = -1;
        private static ulong planCheckedGame;

        /// <summary>Runs every tick on the host while a save is loaded.</summary>
        public static void Update(CheatSettings s, double elapsedMs)
        {
            if (Ui.IsHost)
                ApplyPlanOnNewDay();

            if (!Ui.IsHost || !Game1.shouldTimePass())
            {
                carry = 0;
                return;
            }

            if (s.FreezeTime)
            {
                Game1.gameTimeInterval = 0;
                return;
            }

            float speed = SpeedSteps[Math.Clamp(s.TimeSpeedIndex, 0, SpeedSteps.Length - 1)];
            if (speed == 1f)
            {
                carry = 0;
                return;
            }
            // the game has already added this frame's elapsed time; add (or remove) the difference
            carry += elapsedMs * (speed - 1f);
            int whole = (int)carry;
            carry -= whole;
            Game1.gameTimeInterval = Math.Max(0, Game1.gameTimeInterval + whole);
        }

        private static void SetTime(int time)
        {
            int hours = time / 100, minutes = time % 100;
            if (minutes >= 60)
            {
                hours++;
                minutes -= 60;
            }
            time = Math.Clamp(hours * 100 + minutes / 10 * 10, 600, 2550);
            Game1.timeOfDay = time;
            Game1.gameTimeInterval = 0;
        }

        private static int WeatherIndex()
        {
            int i = Array.IndexOf(WeatherIds, Game1.weatherForTomorrow);
            return Math.Max(0, i);
        }

        private static void SetWeather(int index)
        {
            string id = WeatherIds[index];
            ApplyTomorrow(id);
            var plan = ReadPlan();
            plan[Game1.Date.TotalDays + 1] = id;
            WritePlan(plan);
        }

        private static void ApplyTomorrow(string id)
        {
            Game1.weatherForTomorrow = id;
            try
            {
                var weather = Game1.netWorldState.Value.GetWeatherForLocation("Default");
                if (weather != null)
                    weather.WeatherForTomorrow = id;
            }
            catch
            {
                // older/newer world state layout: the Game1 field above is still applied
            }
        }

        /************ weather plan ************/

        private static Dictionary<int, string> ReadPlan()
        {
            var plan = new Dictionary<int, string>();
            if (Game1.MasterPlayer?.modData.TryGetValue(PlanKey, out string raw) != true || string.IsNullOrEmpty(raw))
                return plan;
            foreach (string part in raw.Split('|', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] pair = part.Split('=', 2);
                if (pair.Length == 2 && int.TryParse(pair[0], out int day) && Array.IndexOf(WeatherIds, pair[1]) >= 0)
                    plan[day] = pair[1];
            }
            return plan;
        }

        private static void WritePlan(Dictionary<int, string> plan)
        {
            var master = Game1.MasterPlayer;
            if (master == null)
                return;
            int today = Game1.Date.TotalDays;
            var parts = new List<string>();
            foreach (var pair in plan)
            {
                if (pair.Key > today)
                    parts.Add($"{pair.Key}={pair.Value}");
            }
            if (parts.Count == 0)
                master.modData.Remove(PlanKey);
            else
                master.modData[PlanKey] = string.Join("|", parts);
        }

        /// <summary>Once per day, after the game has rolled tomorrow's weather, put the planned weather in its place.</summary>
        private static void ApplyPlanOnNewDay()
        {
            if (Game1.newDay || Game1.gameMode != Game1.playingGameMode)
                return;
            int today = Game1.Date.TotalDays;
            if (today == planCheckedDay && Game1.uniqueIDForThisGame == planCheckedGame)
                return;
            planCheckedDay = today;
            planCheckedGame = Game1.uniqueIDForThisGame;
            if (!UsePlan)
                return;
            RefreshWeatherList(); // so a planned modded weather isn't dropped as unknown
            var plan = ReadPlan();
            WritePlan(plan); // drops days that have passed
            if (plan.TryGetValue(today + 1, out string? id))
                ApplyTomorrow(id);
        }

        private static WorldDate DayAhead(int days)
        {
            var date = new WorldDate(Game1.Date);
            date.TotalDays += days;
            return date;
        }

        /// <summary>Weather that makes sense in a season (snow only in winter, green rain only in summer).</summary>
        private static List<int> WeatherFor(Season season)
        {
            var list = new List<int>();
            for (int i = 0; i < WeatherIds.Length; i++)
            {
                string id = WeatherIds[i];
                if (id == Game1.weather_snow && season != Season.Winter)
                    continue;
                if (id == Game1.weather_green_rain && season != Season.Summer)
                    continue;
                list.Add(i);
            }
            return list;
        }

        private static string DateLabel(int days)
        {
            var date = DayAhead(days);
            string when = days == 1 ? Tr.T("Tomorrow") : Tr.F($"In {days} days");
            return $"{when} ({SeasonNames[Math.Clamp((int)date.Season, 0, 3)]} {date.DayOfMonth})";
        }

        private static MenuOption PlanRow(int days)
        {
            int target = Game1.Date.TotalDays + days;
            var valid = WeatherFor(DayAhead(days).Season);
            var names = new List<string> { "Game decides" };
            foreach (int i in valid)
                names.Add(WeatherNames[i]);
            return new ChoiceOption($"time.weather.plan{days}", DateLabel(days), names.ToArray(),
                () =>
                {
                    if (!ReadPlan().TryGetValue(target, out string? id))
                        return 0;
                    int pos = valid.IndexOf(Array.IndexOf(WeatherIds, id));
                    return pos < 0 ? 0 : pos + 1;
                },
                choice =>
                {
                    var plan = ReadPlan();
                    if (choice <= 0)
                        plan.Remove(target);
                    else
                        plan[target] = WeatherIds[valid[choice - 1]];
                    WritePlan(plan);
                })
            {
                HostOnly = true,
                Icon = "calendar",
                Description = "Planned weather for this day, set the night before it. Festival days, the 1st of each season and a few story days keep their own weather.",
                Keywords = "weather plan forecast week rain storm snow sun wind",
            };
        }

        private static void SetSeason(int index)
        {
            Game1.season = (Season)index;
            try
            {
                Game1.setGraphicsForSeason(false);
            }
            catch (Exception ex)
            {
                ModEntry.Instance.LogOnce("season-gfx", $"Couldn't refresh season graphics: {ex.Message}");
            }
        }

        public static IEnumerable<MenuOption> Build(ModEntry mod)
        {
            CheatSettings S() => mod.Config.Cheats;

            yield return new HeaderOption("Clock");
            yield return new ToggleOption("time.freeze", "Freeze time", () => S().FreezeTime, v => S().FreezeTime = v)
            { HostOnly = true, Description = "Stop the clock. Days never end until you turn this off. On festival days the festival won't start while the clock is stopped, and you won't pass out at 2am.", Keywords = "stop pause clock" };
            yield return new SliderOption("time.speed", "Time speed", 0, SpeedSteps.Length - 1, () => S().TimeSpeedIndex, v => S().TimeSpeedIndex = v,
                v => SpeedSteps[v] switch { 1f => Tr.T("Normal"), < 1f => Tr.F($"x{SpeedSteps[v]:0.##} slower"), _ => Tr.F($"x{SpeedSteps[v]:0.##} faster") })
            { HostOnly = true, Description = "How fast in-game minutes pass (normal: 10 minutes every 7 seconds).", Keywords = "clock slow fast" };
            yield return new ActionsOption("time.set", "Set time",
                Do("6 AM", () => SetTime(600)),
                Do("Noon", () => SetTime(1200)),
                Do("6 PM", () => SetTime(1800)),
                Do("-1h", () => SetTime(Game1.timeOfDay - 100)),
                Do("+1h", () => SetTime(Game1.timeOfDay + 100)))
            {
                HostOnly = true,
                DynamicLabel = () => Tr.F($"Time: {Game1.getTimeOfDayString(Game1.timeOfDay)}"),
                Description = "Jump the clock. Latest is 1:50 AM (2 AM would make you pass out).",
                Keywords = "clock hour",
            };

            yield return new HeaderOption("Weather & luck");
            yield return new ToggleOption(UsePlanKey, "Use my weather plan", () => UsePlan, v => S().Set(UsePlanKey, v ? 1 : 0))
            {
                HostOnly = true,
                Description = "On: the days you plan below get that weather. Off: the game decides every day again; your plan is kept for when you turn it back on.",
                Keywords = "weather plan forecast off game decides",
            };
            RefreshWeatherList();
            bool modded = WeatherIds.Length > VanillaWeatherIds.Length;
            yield return new ChoiceOption("time.weather", "Tomorrow's weather", WeatherNames, WeatherIndex, SetWeather)
            {
                HostOnly = true,
                DynamicLabel = () => Context.IsWorldReady ? DateLabel(1) : "Tomorrow's weather",
                Description = "Festivals and weddings still use their own weather."
                    + (modded ? " The choices after Green rain come from your weather mods (Weather Wonders and others built on Cloudy Skies)." : ""),
                Keywords = "rain storm snow sun wind forecast plan",
            };
            if (Context.IsWorldReady)
            {
                for (int days = 2; days <= PlanDays; days++)
                    yield return PlanRow(days);
            }

            yield return new HeaderOption("Date");
            yield return new ChoiceOption("time.season", "Season", SeasonNames, () => (int)Game1.season, SetSeason)
            {
                HostOnly = true,
                Description = "Change the season now. Some visuals update after you sleep, and crops out of season die overnight like normal.",
                Keywords = "spring summer fall winter date",
            };
            yield return new SliderOption("time.day", "Day of month", 1, 28, () => Game1.dayOfMonth, v => Game1.dayOfMonth = v, v => Tr.F($"Day {v}"))
            { HostOnly = true, Description = "Change today's date. Birthdays and festivals follow the new day.", Keywords = "date calendar" };
            yield return new StepperOption("time.year", "Year", () => Tr.F($"Year {Game1.year}"), d => Game1.year = Math.Max(1, Game1.year + d))
            { HostOnly = true, Description = "Change the current year.", Keywords = "date" };
        }
    }
}
