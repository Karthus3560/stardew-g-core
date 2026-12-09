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
                this.Monitor.Log(this.Status(), LogLevel.Info);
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
                Game1.addHUDMessage(new HUDMessage("You're alive. Your mind feels a little clearer.", HUDMessage.newQuest_type));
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
                        Game1.showRedMessage("No villager nearby.");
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

        private string Status()
            => $"Hunger {Needs.Hunger:0}%  ·  Thirst {Needs.Thirst:0}%  ·  Sanity {Needs.Sanity:0}%";

        /************ settings ************/

        private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
        {
            var gcore = this.Helper.ModRegistry.GetApi<IStardewGCoreApi>("K4rthus.StardewGCore");
            // GMCM is required (the plain on/off menu); G-Core is optional and adds the title-screen grid, guide and test buttons.
            this.RegisterGmcm();
            if (gcore != null)
                this.RegisterGCore(gcore);
        }

        private static readonly string[] Difficulties = { "Gentle", "Normal", "Harsh" };

        private void RegisterGCore(IStardewGCoreApi api)
        {
            var m = this.ModManifest;
            var c = this.Config;
            Func<Texture2D?> I(string n) => () => this.Icon(n);
            api.RegisterAddon(m, "Fear and Hunger", "Hunger, thirst, sanity and the shadows. Turn it on and tune it.", I("logo"), () => this.Helper.WriteConfig(this.Config));
            api.AddTitleButton(m, "How it works", "Every number: what drains hunger, thirst and sanity, what brings them back, and what the monsters do.", "Read", Guide.Open, I("test"));
            api.AddTitleToggle(m, "Enable Fear and Hunger", "Turn the whole mod on or off.", () => c.Enabled, v => c.Enabled = v, I("logo"));
            api.AddTitleChoice(m, "Difficulty", "How fast hunger, thirst and sanity drain.", Difficulties, () => c.Difficulty, v => c.Difficulty = v, I("test"));
            api.AddTitleToggle(m, "Hunger", "Food fills it. Poisonous food doesn't.", () => c.Hunger, v => c.Hunger = v, I("hunger"));
            api.AddTitleToggle(m, "Thirst", "Drains faster than hunger. Water, drinks, soups and fruit fill it.", () => c.Thirst, v => c.Thirst = v, I("thirst"));
            api.AddTitleToggle(m, "Sanity", "Drops slowly, faster at night, in the mines and when hungry, thirsty or hurt. Rest, food, clean water, people and pets restore it. Off = no monsters at all.", () => c.Sanity, v => c.Sanity = v, I("sanity"));
            api.AddTitleToggle(m, "Monsters rise and watch", "Under 80% sanity the God of Flesh appears to warn you. Under 35% the big monsters rise, scream and vanish. The world darkens, you blink, and they move when you do.", () => c.Hallucinations, v => c.Hallucinations = v, I("monster_icon"));
            api.AddTitleToggle(m, "Monsters hunt you", "At 30% sanity or less they climb out and creep after you. You can hit them, but they don't die: they get angrier and faster.", () => c.ShadowAttacks, v => c.ShadowAttacks = v, I("monster_icon"));
            api.AddTitleToggle(m, "Fear slows you", "Under 40% sanity you move slower, down to half speed at 0%.", () => c.FearSlows, v => c.FearSlows = v, I("sanity"));
            api.AddTitleToggle(m, "Voices and warnings", "Warnings in the chat from 70% sanity, voices and threats lower down, taunts when you hit them.", () => c.Messages, v => c.Messages = v, I("sanity"));
            api.AddTitleToggle(m, "Dread music", "Below 90% sanity the valley's music slows and darkens; below 55% a low horror drone joins it.", () => c.Music, v => c.Music = v, I("sanity"));
            api.AddTitleToggle(m, "Comfort from others", "Being near people (more with your partner), talking to them, and your pets and animals restore sanity.", () => c.Comfort, v => c.Comfort = v, I("sleep"));
            api.AddTitleToggle(m, "Villagers notice", "Villagers react when you look unwell or when something attacks you.", () => c.VillagerReactions, v => c.VillagerReactions = v, I("sleep"));
            api.AddTitleToggle(m, "Start with a water bottle", "Get a full bottle the first time you load a farm with the mod.", () => c.StartWithBottle, v => c.StartWithBottle = v, I("bottle_clean"));
            api.AddTitleToggle(m, "Food tooltips", "Show how much hunger, thirst and sanity an item restores when you hover it. Turn off if it clashes with other UI mods.", () => c.FoodTips, v => c.FoodTips = v, I("hunger"));

            // in-game test page (F7 > Add-ons)
            api.AddGameSection(m, "Fear and Hunger: try everything");
            api.AddGameText(m, () => this.Config.Enabled ? this.Status() : "Fear and Hunger is turned off (title screen > Settings).");
            api.AddGameButtons(m, "How it works", "Every number: what drains and what restores each bar, and what the monsters do.", new[] { "Read the guide" }, _ => Guide.Open(), I("test"));
            api.AddGameButtons(m, "Hunger", "Set your hunger.", new[] { "100%", "50%", "20%", "0%" }, i => Needs.Hunger = new[] { 100, 50, 20, 0 }[i], I("hunger"));
            api.AddGameButtons(m, "Thirst", "Set your thirst.", new[] { "100%", "50%", "20%", "0%" }, i => Needs.Thirst = new[] { 100, 50, 20, 0 }[i], I("thirst"));
            api.AddGameButtons(m, "Sanity", "Under 80: the prophet warns you. Under 35: they rise and scream. 30 or less: they hunt you. Lower: darker, slower, more of them.", new[] { "100%", "75%", "50%", "34%", "20%", "0%" }, i => Needs.Sanity = new[] { 100, 75, 50, 34, 20, 0 }[i], I("sanity"));
            api.AddGameButtons(m, "Monsters", "Make one happen right now. Hit a hunter with a weapon to make it angry.", new[] { "Rise", "Hunter", "Prophet", "Voice", "Clear" }, i => this.Test(new[] { "peek", "shade", "gore", "voice", "clear" }[i]), I("monster_icon"));
            api.AddGameButtons(m, "Villagers", "The nearest villager notices you acting strange.", new[] { "React" }, _ => this.Test("villager"), I("sleep"));
            api.AddGameButtons(m, "Bottles", "Get a bottle. Fill one at a well or sink (clean) or any outside water (dirty).", new[] { "Empty", "Clean", "Dirty" }, i => this.GiveTestBottle(new[] { "empty", "clean", "dirty" }[i]), I("bottle_empty"));
            api.AddGameButtons(m, "Time", "Run the drain as if time passed.", new[] { "+1 hour", "Sleep" }, i =>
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
            var c = this.Config;
            api.Register(m, () => this.Config = new ModConfig(), () => this.Helper.WriteConfig(this.Config), titleScreenOnly: true);
            api.AddSectionTitle(m, () => "Fear and Hunger");
            api.AddBoolOption(m, () => this.Config.Enabled, v => this.Config.Enabled = v, () => "Enable Fear and Hunger");
            api.AddTextOption(m, () => Difficulties[Math.Clamp(this.Config.Difficulty, 0, 2)], v => this.Config.Difficulty = Array.IndexOf(Difficulties, v), () => "Difficulty", () => "How fast hunger, thirst and sanity drain.", Difficulties);
            api.AddBoolOption(m, () => this.Config.Hunger, v => this.Config.Hunger = v, () => "Hunger");
            api.AddBoolOption(m, () => this.Config.Thirst, v => this.Config.Thirst = v, () => "Thirst");
            api.AddBoolOption(m, () => this.Config.Sanity, v => this.Config.Sanity = v, () => "Sanity");
            api.AddBoolOption(m, () => this.Config.Hallucinations, v => this.Config.Hallucinations = v, () => "Monsters rise and watch");
            api.AddBoolOption(m, () => this.Config.ShadowAttacks, v => this.Config.ShadowAttacks = v, () => "Monsters hunt you");
            api.AddBoolOption(m, () => this.Config.FearSlows, v => this.Config.FearSlows = v, () => "Fear slows you");
            api.AddBoolOption(m, () => this.Config.Messages, v => this.Config.Messages = v, () => "Voices and warnings");
            api.AddBoolOption(m, () => this.Config.Music, v => this.Config.Music = v, () => "Dread music");
            api.AddBoolOption(m, () => this.Config.Comfort, v => this.Config.Comfort = v, () => "Comfort from others");
            api.AddBoolOption(m, () => this.Config.VillagerReactions, v => this.Config.VillagerReactions = v, () => "Villagers notice");
            api.AddBoolOption(m, () => this.Config.StartWithBottle, v => this.Config.StartWithBottle = v, () => "Start with a water bottle");
            api.AddBoolOption(m, () => this.Config.FoodTips, v => this.Config.FoodTips = v, () => "Food tooltips", () => "Show how much hunger, thirst and sanity an item restores when you hover it. Turn off if it clashes with other UI mods.");
        }
    }
}
