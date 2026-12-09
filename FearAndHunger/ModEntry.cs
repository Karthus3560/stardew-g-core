using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData;
using SObject = StardewValley.Object;

namespace FearAndHunger
{
    internal sealed class ModEntry : Mod
    {
        public static ModEntry Instance = null!;
        public ModConfig Config = null!;
        private readonly Dictionary<string, Texture2D> icons = new();
        private bool slept, passedOut, wasDead;

        public override void Entry(IModHelper helper)
        {
            Tr.Init(helper);
            Instance = this;
            this.Config = helper.ReadConfig<ModConfig>();

            var ev = helper.Events;
            ev.GameLoop.GameLaunched += this.OnGameLaunched;
            ev.GameLoop.SaveLoaded += (_, _) =>
            {
                Needs.Load();
                Shadows.NewDay();
                if (this.Config.Enabled)
                    Bottles.GiveStarter();
            };
            ev.GameLoop.Saving += (_, _) => { Shadows.ClearAttackers(); Needs.Save(); };
            ev.GameLoop.DayEnding += (_, _) => { this.slept = true; this.passedOut = Game1.player.passedOut; Shadows.Clear(); Shadows.StopDread(); Shadows.ResetMusic(); };
            ev.GameLoop.DayStarted += this.OnDayStarted;
            ev.GameLoop.TimeChanged += (_, _) => { if (this.Active) Needs.Tick(); };
            ev.GameLoop.UpdateTicked += (_, e) =>
            {
                if (!this.Active)
                    return;
                Shadows.Update(1f / 60f);
                this.CheckRevive();
                if (e.IsMultipleOf(60))
                    Needs.CheckCompany();
            };
            ev.GameLoop.ReturnedToTitle += (_, _) => { Shadows.Clear(); Shadows.StopDread(); Shadows.ResetMusic(); };
            ev.Player.Warped += (_, e) => { if (e.IsLocalPlayer) Shadows.Clear(); };
            ev.Input.ButtonPressed += this.OnButtonPressed;
            ev.Display.RenderedWorld += (_, e) => { if (this.Active) Shadows.DrawWorld(e.SpriteBatch); };
            ev.Display.RenderedHud += (_, e) =>
            {
                if (!this.Active || Game1.eventUp)
                    return;
                Shadows.DrawScreen(e.SpriteBatch);
                Hud.Draw(e.SpriteBatch);
            };
            ev.Display.RenderedActiveMenu += (_, e) => { if (this.Active && this.Config.FoodTips) FoodTip.Draw(e.SpriteBatch, FoodTip.HoveredInMenu()); };
            ev.Display.RenderedHud += (_, e) => { if (this.Active && this.Config.FoodTips && Game1.activeClickableMenu == null) FoodTip.Draw(e.SpriteBatch, FoodTip.HoveredInToolbar()); };
            ev.Content.AssetRequested += Bottles.OnAssetRequested;
            ev.Content.AssetRequested += this.OnAudioRequested;
            ev.Content.LocaleChanged += (_, _) => helper.GameContent.InvalidateCache("Data/Objects");   // the bottles' names and descriptions

            var harmony = new Harmony(this.ModManifest.UniqueID);
            harmony.Patch(AccessTools.Method(typeof(Farmer), nameof(Farmer.doneEating)),
                prefix: new HarmonyMethod(typeof(ModEntry), nameof(DoneEatingPrefix)),
                postfix: new HarmonyMethod(typeof(ModEntry), nameof(DoneEatingPostfix)));
            harmony.Patch(AccessTools.Method(typeof(Farmer), nameof(Farmer.getMovementSpeed)),
                postfix: new HarmonyMethod(typeof(ModEntry), nameof(MovementSpeedPostfix)));

            helper.ConsoleCommands.Add("fh_set", "Set a need. Usage: fh_set <hunger|thirst|sanity> <0-100>", (_, a) =>
            {
                if (!Context.IsWorldReady || a.Length < 2 || !float.TryParse(a[1], out float v))
                {
                    this.Monitor.Log("Usage: fh_set <hunger|thirst|sanity> <0-100> (load a save first)", LogLevel.Info);
                    return;
                }
                this.SetNeed(a[0], v);
                this.Monitor.Log(this.Status(english: true), LogLevel.Info);
            });
            helper.ConsoleCommands.Add("fh_spawn", "Test the shadows. Usage: fh_spawn <peek|shade|gore|voice|villager|clear>", (_, a) =>
            {
                if (Context.IsWorldReady && a.Length > 0)
                    this.Test(a[0]);
            });
            helper.ConsoleCommands.Add("fh_bottle", "Get a bottle. Usage: fh_bottle <empty|clean|dirty>", (_, a) =>
            {
                if (Context.IsWorldReady)
                    this.GiveTestBottle(a.Length > 0 ? a[0] : "clean");
            });
        }

        public bool Active => this.Config.Enabled && Context.IsWorldReady;

        public Texture2D? Icon(string name)
        {
            if (this.icons.TryGetValue(name, out var t))
                return t;
            string file = Path.Combine(this.Helper.DirectoryPath, "assets", name + ".png");
            if (!File.Exists(file))
                return null;
            return this.icons[name] = this.Helper.ModContent.Load<Texture2D>($"assets/{name}.png");
        }

        /// <summary>Fear slows you down: half speed at 0% sanity.</summary>
        private static void MovementSpeedPostfix(Farmer __instance, ref float __result)
        {
            if (!__instance.IsLocalPlayer || Game1.eventUp || !Context.IsWorldReady)
                return;
            float f = Needs.SpeedFactor;
            if (f < 1f)
                __result = Math.Max(1f, __result * f);
        }

        private static void DoneEatingPrefix(Farmer __instance, out SObject? __state)
            => __state = __instance.mostRecentlyGrabbedItem != null && __instance.IsLocalPlayer ? __instance.itemToEat as SObject : null;

        private static void DoneEatingPostfix(SObject? __state)
        {
            if (__state == null)
                return;
            try
            {
                if (Instance.Config.Enabled)
                    Needs.Ate(__state);
                Bottles.AfterDrink(__state);
            }
            catch (Exception ex)
            {
                Instance.Monitor.Log($"Eating hook failed: {ex}", LogLevel.Error);
            }
        }

        private void OnDayStarted(object? sender, DayStartedEventArgs e)
        {
            Shadows.NewDay();
            Needs.NewDay();
            if (this.slept && this.Active)
                Needs.Overnight(this.passedOut);
            this.slept = false;
        }

        private void OnButtonPressed(object? sender, ButtonPressedEventArgs e)
        {
            if (!Context.IsPlayerFree || !e.Button.IsActionButton() || !Bottles.IsBottle(Game1.player.CurrentItem))
                return;
            if (Bottles.TryFill(e.Cursor.GrabTile))
                this.Helper.Input.Suppress(e.Button);
        }

        /************ clinic ************/

        /// <summary>After passing out from fear or dying: wake at Harvey's clinic, patched up.</summary>
        public void WakeAtClinic(string message)
        {
            Shadows.Clear();
            Game1.warpFarmer("Hospital", 20, 12, false);
            var p = Game1.player;
            p.health = Math.Max(1, (int)(p.maxHealth * 0.75f));
            p.Stamina = Math.Max(p.Stamina, p.MaxStamina / 2f);
            Needs.Sanity = 50;
            Needs.Hunger = Math.Max(Needs.Hunger, 40);
            Needs.Thirst = Math.Max(Needs.Thirst, 40);
            DelayedAction.functionAfterDelay(() => Game1.drawObjectDialogue(message), 1500);
        }

        /// <summary>The game revives you after a death; make sure you come back at 75% health and 50% sanity.</summary>
        private void CheckRevive()
        {
            var p = Game1.player;
            if (p.health <= 0 || Game1.killScreen)
            {
                this.wasDead = true;
                return;
            }
            if (this.wasDead && Context.IsPlayerFree)
            {
                this.wasDead = false;
                Shadows.Clear();
                p.health = Math.Max(p.health, (int)(p.maxHealth * 0.75f));
                Needs.Sanity = Math.Max(Needs.Sanity, 50);
                Game1.addHUDMessage(new HUDMessage(Tr.T("You're alive. Your mind feels a little clearer."), HUDMessage.newQuest_type));
            }
        }

        /// <summary>Our sounds. Each cue picks one of its takes at random; fh_dread is a quiet loop under the music.</summary>
        private void OnAudioRequested(object? sender, AssetRequestedEventArgs e)
        {
            if (!e.NameWithoutLocale.IsEquivalentTo("Data/AudioChanges"))
                return;
            e.Edit(asset =>
            {
                var data = asset.AsDictionary<string, AudioCueData>().Data;
                string dir = Path.Combine(this.Helper.DirectoryPath, "assets", "sounds");
                if (!Directory.Exists(dir))
                    return;
                var files = Directory.GetFiles(dir, "*.wav").Concat(Directory.GetFiles(dir, "*.ogg"));
                foreach (var group in files.GroupBy(f => Path.GetFileNameWithoutExtension(f)!.Split('_').Take(2).Aggregate((x, y) => x + "_" + y)))
                {
                    bool loop = group.Key == "fh_dread";
                    data[group.Key] = new AudioCueData
                    {
                        Id = group.Key,
                        FilePaths = group.OrderBy(f => f).ToList(),
                        Category = loop ? "Music" : "Sound",
                        Looped = loop,
                        StreamedVorbis = loop,
                    };
                }
            });
        }

        /************ test actions ************/

        private void SetNeed(string which, float v)
        {
            v = Math.Clamp(v, 0, 100);
            switch (which.ToLowerInvariant())
            {
                case "hunger": Needs.Hunger = v; break;
                case "thirst": Needs.Thirst = v; break;
                case "sanity": Needs.Sanity = v; break;
            }
        }

        private void Test(string what)
        {
            switch (what.ToLowerInvariant())
            {
                case "peek": Shadows.Peek(); break;
                case "shade": Shadows.Spawn(null); break;
                case "gore": Shadows.Spawn("gore"); break;
                case "voice": Shadows.Voice(); break;
                case "villager":
                    if (!Shadows.VillagersNotice(true))
                        Game1.showRedMessage(Tr.T("No villager nearby."));
                    break;
                case "clear": Shadows.Clear(); break;
            }
        }

        private void GiveTestBottle(string kind)
        {
            Bottles.Give(Bottles.Make(kind.ToLowerInvariant() switch
            {
                "empty" => Bottles.Empty,
                "dirty" => Bottles.Dirty(3),
                _ => Bottles.Clean(3),
            }));
        }

        public override object GetApi() => new FearAndHungerApi();

        /// <summary>The three bars as one line, for the F7 test page (translated) or the console (English).</summary>
        private string Status(bool english = false)
        {
            string h = Needs.Hunger.ToString("0"), t = Needs.Thirst.ToString("0"), s = Needs.Sanity.ToString("0");
            return english
                ? $"Hunger {h}%  ·  Thirst {t}%  ·  Sanity {s}%"
                : Tr.T("Hunger {{hunger}}%  ·  Thirst {{thirst}}%  ·  Sanity {{sanity}}%", new { hunger = h, thirst = t, sanity = s });
        }

        /************ settings ************/

        private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
        {
            var gcore = this.Helper.ModRegistry.GetApi<IStardewGCoreApi>("K4rthus.StardewGCore");
            // GMCM is required (the plain on/off menu); G-Core is optional and adds the title-screen grid, guide and test buttons.
            this.RegisterGmcm();
            if (gcore != null)
                this.RegisterGCore(gcore);
        }

        /// <summary>The difficulty values saved in config.json (index 0-2); never translated.</summary>
        private static readonly string[] Difficulties = { "Gentle", "Normal", "Harsh" };

        /// <summary>The difficulty names as the player reads them, in the same order as <see cref="Difficulties"/>.</summary>
        private static string[] DifficultyNames() => new[] { Tr.T("Gentle"), Tr.T("Normal"), Tr.T("Harsh") };

        private static string DifficultyName(string value)
        {
            int i = Array.IndexOf(Difficulties, value);
            return i < 0 ? value : DifficultyNames()[i];
        }

        /// <summary>G-Core keeps these texts as given, so they're translated once, in the language the game started in.</summary>
        private void RegisterGCore(IStardewGCoreApi api)
        {
            var m = this.ModManifest;
            var c = this.Config;
            Func<Texture2D?> I(string n) => () => this.Icon(n);
            string[] pct4 = { "100%", "50%", "20%", "0%" };
            api.RegisterAddon(m, Tr.T("Fear and Hunger"), Tr.T("Hunger, thirst, sanity and the shadows. Turn it on and tune it."), I("logo"), () => this.Helper.WriteConfig(this.Config));
            api.AddTitleButton(m, Tr.T("How it works"), Tr.T("Every number: what drains hunger, thirst and sanity, what brings them back, and what the monsters do."), Tr.T("Read"), Guide.Open, I("test"));
            api.AddTitleToggle(m, Tr.T("Enable Fear and Hunger"), Tr.T("Turn the whole mod on or off."), () => c.Enabled, v => c.Enabled = v, I("logo"));
            api.AddTitleChoice(m, Tr.T("Difficulty"), Tr.T("How fast hunger, thirst and sanity drain."), DifficultyNames(), () => c.Difficulty, v => c.Difficulty = v, I("test"));
            api.AddTitleToggle(m, Tr.T("Hunger"), Tr.T("Food fills it. Poisonous food doesn't."), () => c.Hunger, v => c.Hunger = v, I("hunger"));
            api.AddTitleToggle(m, Tr.T("Thirst"), Tr.T("Drains faster than hunger. Water, drinks, soups and fruit fill it."), () => c.Thirst, v => c.Thirst = v, I("thirst"));
            api.AddTitleToggle(m, Tr.T("Sanity"), Tr.T("Drops slowly, faster at night, in the mines and when hungry, thirsty or hurt. Rest, food, clean water, people and pets restore it. Off = no monsters at all."), () => c.Sanity, v => c.Sanity = v, I("sanity"));
            api.AddTitleToggle(m, Tr.T("Monsters rise and watch"), Tr.T("Under 80% sanity the God of Flesh appears to warn you. Under 35% the big monsters rise, scream and vanish. The world darkens, you blink, and they move when you do."), () => c.Hallucinations, v => c.Hallucinations = v, I("monster_icon"));
            api.AddTitleToggle(m, Tr.T("Monsters hunt you"), Tr.T("At 30% sanity or less they climb out and creep after you. You can hit them, but they don't die: they get angrier and faster."), () => c.ShadowAttacks, v => c.ShadowAttacks = v, I("monster_icon"));
            api.AddTitleToggle(m, Tr.T("Fear slows you"), Tr.T("Under 40% sanity you move slower, down to half speed at 0%."), () => c.FearSlows, v => c.FearSlows = v, I("sanity"));
            api.AddTitleToggle(m, Tr.T("Voices and warnings"), Tr.T("Warnings in the chat from 70% sanity, voices and threats lower down, taunts when you hit them."), () => c.Messages, v => c.Messages = v, I("sanity"));
            api.AddTitleToggle(m, Tr.T("Dread music"), Tr.T("Below 90% sanity the valley's music slows and darkens; below 55% a low horror drone joins it."), () => c.Music, v => c.Music = v, I("sanity"));
            api.AddTitleToggle(m, Tr.T("Comfort from others"), Tr.T("Being near people (more with your partner), talking to them, and your pets and animals restore sanity."), () => c.Comfort, v => c.Comfort = v, I("sleep"));
            api.AddTitleToggle(m, Tr.T("Villagers notice"), Tr.T("Villagers react when you look unwell or when something attacks you."), () => c.VillagerReactions, v => c.VillagerReactions = v, I("sleep"));
            api.AddTitleToggle(m, Tr.T("Start with a water bottle"), Tr.T("Get a full bottle the first time you load a farm with the mod."), () => c.StartWithBottle, v => c.StartWithBottle = v, I("bottle_clean"));
            api.AddTitleToggle(m, Tr.T("Food tooltips"), Tr.T("Show how much hunger, thirst and sanity an item restores when you hover it. Turn off if it clashes with other UI mods."), () => c.FoodTips, v => c.FoodTips = v, I("hunger"));

            // in-game test page (F7 > Add-ons)
            api.AddGameSection(m, Tr.T("Fear and Hunger: try everything"));
            api.AddGameText(m, () => this.Config.Enabled ? this.Status() : Tr.T("Fear and Hunger is turned off (title screen > Settings)."));
            api.AddGameButtons(m, Tr.T("How it works"), Tr.T("Every number: what drains and what restores each bar, and what the monsters do."), new[] { Tr.T("Read the guide") }, _ => Guide.Open(), I("test"));
            api.AddGameButtons(m, Tr.T("Hunger"), Tr.T("Set your hunger."), pct4, i => Needs.Hunger = new[] { 100, 50, 20, 0 }[i], I("hunger"));
            api.AddGameButtons(m, Tr.T("Thirst"), Tr.T("Set your thirst."), pct4, i => Needs.Thirst = new[] { 100, 50, 20, 0 }[i], I("thirst"));
            api.AddGameButtons(m, Tr.T("Sanity"), Tr.T("Under 80: the prophet warns you. Under 35: they rise and scream. 30 or less: they hunt you. Lower: darker, slower, more of them."), new[] { "100%", "75%", "50%", "34%", "20%", "0%" }, i => Needs.Sanity = new[] { 100, 75, 50, 34, 20, 0 }[i], I("sanity"));
            api.AddGameButtons(m, Tr.T("Monsters"), Tr.T("Make one happen right now. Hit a hunter with a weapon to make it angry."), new[] { Tr.T("Rise"), Tr.T("Hunter"), Tr.T("Prophet"), Tr.T("Voice"), Tr.T("Clear") }, i => this.Test(new[] { "peek", "shade", "gore", "voice", "clear" }[i]), I("monster_icon"));
            api.AddGameButtons(m, Tr.T("Villagers"), Tr.T("The nearest villager notices you acting strange."), new[] { Tr.T("React") }, _ => this.Test("villager"), I("sleep"));
            api.AddGameButtons(m, Tr.T("Bottles"), Tr.T("Get a bottle. Fill one at a well or sink (clean) or any outside water (dirty)."), new[] { Tr.T("Empty"), Tr.T("Clean"), Tr.T("Dirty") }, i => this.GiveTestBottle(new[] { "empty", "clean", "dirty" }[i]), I("bottle_empty"));
            api.AddGameButtons(m, Tr.T("Time"), Tr.T("Run the drain as if time passed."), new[] { Tr.T("+1 hour"), Tr.T("Sleep") }, i =>
            {
                if (i == 0)
                    for (int n = 0; n < 6; n++)
                        Needs.Tick();
                else
                    Needs.Overnight(false);
            }, I("test"));
        }

        private void RegisterGmcm()
        {
            var api = this.Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
            if (api == null)
                return;
            var m = this.ModManifest;
            api.Register(m, () => this.Config = new ModConfig(), () => this.Helper.WriteConfig(this.Config), titleScreenOnly: true);
            api.AddSectionTitle(m, () => Tr.T("Fear and Hunger"));
            api.AddBoolOption(m, () => this.Config.Enabled, v => this.Config.Enabled = v, () => Tr.T("Enable Fear and Hunger"));
            // the stored values stay English ("Gentle"...); only what GMCM shows is translated
            api.AddTextOption(m, () => Difficulties[Math.Clamp(this.Config.Difficulty, 0, 2)], v => this.Config.Difficulty = Math.Max(0, Array.IndexOf(Difficulties, v)), () => Tr.T("Difficulty"), () => Tr.T("How fast hunger, thirst and sanity drain."), Difficulties, DifficultyName);
            api.AddBoolOption(m, () => this.Config.Hunger, v => this.Config.Hunger = v, () => Tr.T("Hunger"));
            api.AddBoolOption(m, () => this.Config.Thirst, v => this.Config.Thirst = v, () => Tr.T("Thirst"));
            api.AddBoolOption(m, () => this.Config.Sanity, v => this.Config.Sanity = v, () => Tr.T("Sanity"));
            api.AddBoolOption(m, () => this.Config.Hallucinations, v => this.Config.Hallucinations = v, () => Tr.T("Monsters rise and watch"));
            api.AddBoolOption(m, () => this.Config.ShadowAttacks, v => this.Config.ShadowAttacks = v, () => Tr.T("Monsters hunt you"));
            api.AddBoolOption(m, () => this.Config.FearSlows, v => this.Config.FearSlows = v, () => Tr.T("Fear slows you"));
            api.AddBoolOption(m, () => this.Config.Messages, v => this.Config.Messages = v, () => Tr.T("Voices and warnings"));
            api.AddBoolOption(m, () => this.Config.Music, v => this.Config.Music = v, () => Tr.T("Dread music"));
            api.AddBoolOption(m, () => this.Config.Comfort, v => this.Config.Comfort = v, () => Tr.T("Comfort from others"));
            api.AddBoolOption(m, () => this.Config.VillagerReactions, v => this.Config.VillagerReactions = v, () => Tr.T("Villagers notice"));
            api.AddBoolOption(m, () => this.Config.StartWithBottle, v => this.Config.StartWithBottle = v, () => Tr.T("Start with a water bottle"));
            api.AddBoolOption(m, () => this.Config.FoodTips, v => this.Config.FoodTips = v, () => Tr.T("Food tooltips"), () => Tr.T("Show how much hunger, thirst and sanity an item restores when you hover it. Turn off if it clashes with other UI mods."));
        }
    }
}
