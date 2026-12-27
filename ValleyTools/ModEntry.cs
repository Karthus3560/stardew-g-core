using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Menus;
using ValleyTools.Features;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools
{
    public sealed class ModEntry : Mod
    {
        internal static ModEntry Instance { get; private set; } = null!;
        internal ModConfig Config { get; private set; } = null!;
        internal Framework.TitleScreen? TitleScreen { get; private set; }
        internal Dictionary<string, Texture2D> Icons { get; } = new();

        /// <summary>Feature pages that live in their own files (see <see cref="FeatureModule"/>).</summary>
        internal FeatureModule[] Modules { get; private set; } =
        {
            new FarmModule(),
            new FriendsModule(),
            new EventsModule(),
            new MailModule(),
            new AnimalsModule(),
            new FishingModule(),
            new MinesModule(),
            new MonstersModule(),
            new ItemsModule(),
            new MachinesModule(),
            new RestJumpModule(),
            new FarmExtrasModule(),
            new ChoresModule(),
            new MinesCombatExtras(),
            new PlayerExtrasModule(),
            new HandyModule(),
            new CookingModule(),
            new CraftMenuModule(),
            new BundlesModule(),
            new WorldModule(),
            new ProgressModule(),
            new SpecialsModule(),
            new InfoModule(),
            new WorldLookModule(),
            new JunimosModule(), // "classic" Onionlings: only when the Onionlings mod isn't installed (see Entry)
            new ShopsModule(),
            new MissingModule(),
            new AddonsModule(),
        };

        private readonly HashSet<string> loggedOnce = new();
        private readonly HashSet<string> failedFeatures = new();

        public override void Entry(IModHelper helper)
        {
            Instance = this;
            // the Onionling crew has its own mod now: with it installed, G-Core's built-in copy stays out (no second crew, no second tab)
            if (helper.ModRegistry.IsLoaded(OnionlingsId))
                this.Modules = this.Modules.Where(m => m is not JunimosModule).ToArray();
            try
            {
                bool fresh = !Framework.SettingsBackup.HasConfigFile(helper);
                this.Config = helper.ReadConfig<ModConfig>();
                // the folder was replaced by an update: put the settings back
                if (fresh && Framework.SettingsBackup.Read(helper, this.Monitor) is { } kept)
                {
                    this.Config = kept;
                    this.Monitor.Log("No config.json in the mod folder (an update replaced it?), so your G-Core settings were put back from the copy. To start over instead, use Settings > Reset > All settings.", LogLevel.Info);
                }
            }
            catch (Exception ex)
            {
                this.Monitor.Log($"config.json couldn't be read, so G-Core starts with default settings this time (your file is left as it is). Fix or delete it to get your settings back.\n{ex.Message}", LogLevel.Error);
                this.Config = new ModConfig();
                this.configUnreadable = true;
            }
            this.Config.Repair();
            this.MigrateFavourites();
            this.saveSettings = new Framework.SaveSettings(this);
            this.SaveConfig(); // also brings the copy up to date
            Framework.Tr.Init(helper);
            this.Guard("Title screen", () => this.TitleScreen = new Framework.TitleScreen(helper, this.Monitor));
            Patches.Apply(this.ModManifest.UniqueID, this.Monitor);
            var harmony = new HarmonyLib.Harmony(this.ModManifest.UniqueID + ".modules");
            Framework.SideOverlay.AfterFrame = this.DrawSideButtons;
            this.Guard("Menu overlays", () => Framework.SideOverlay.Init(helper, this.Monitor, harmony));
            foreach (var module in this.Modules)
                this.Guard($"{module.Name} patches", () => module.Patch(harmony));

            helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;
            helper.Events.GameLoop.UpdateTicked += this.OnUpdateTicked;
            helper.Events.GameLoop.SaveLoaded += (_, _) => PlayerFeatures.ResetState();
            // autorun.txt in the mod folder: G-Core console commands to run once after a save loads (one per line), then the file is removed
            helper.Events.GameLoop.SaveLoaded += (_, _) =>
            {
                string file = System.IO.Path.Combine(helper.DirectoryPath, "autorun.txt");
                if (!System.IO.File.Exists(file))
                    return;
                string[] lines = System.IO.File.ReadAllLines(file);
                System.IO.File.Delete(file);
                foreach (string line in lines)
                {
                    string[] words = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    switch (words.FirstOrDefault())
                    {
                        case "gcore_weather": TimeFeatures.WeatherCommand(words.Skip(1).ToArray(), this.Monitor); break;
                        case "gcore_warpcheck": TeleportFeatures.CheckAll(this.Monitor); break;
                        case "gcore_dumpworld": Framework.WorldDump.Run(helper, this.Monitor); break;
                    }
                }
            };
            helper.Events.GameLoop.DayStarted += (_, _) =>
            {
                // one-time welcome so new players know where the menu is
                if (this.Config.ShownWelcome)
                    return;
                this.Config.ShownWelcome = true;
                this.SaveConfig();
                Game1.addHUDMessage(new HUDMessage(Framework.Tr.T("Stardew G-Core is ready: press") + " " + this.Config.OpenMenuKey + " " + Framework.Tr.T("to open it."), HUDMessage.newQuest_type) { timeLeft = 8000 });
            };
            helper.ConsoleCommands.Add("gcore_dumpworld", "Writes every location, NPC, event and shop the game has loaded (vanilla and modded) to world_dump.json in the G-Core folder.", (_, _) => Framework.WorldDump.Run(this.Helper, this.Monitor));
            helper.ConsoleCommands.Add("gcore_weather", "Lists every weather, the game's and any from weather mods like Weather Wonders. Add a name or id to set tomorrow's weather, for example: gcore_weather Mist", (_, args) => TimeFeatures.WeatherCommand(args, this.Monitor));
            helper.ConsoleCommands.Add("gcore_warpcheck", "Checks the teleport arrival tile of every location (modded ones too) and lists any that aren't solid, walkable ground. Load a save first.", (_, _) => TeleportFeatures.CheckAll(this.Monitor));
            helper.Events.GameLoop.DayStarted += (_, _) => PlayerFeatures.ResetState();
            helper.Events.GameLoop.DayStarted += (_, _) => TeleportFeatures.ResetReachable();
            helper.Events.GameLoop.ReturnedToTitle += (_, _) => TeleportFeatures.Selected = null;
            helper.Events.Input.ButtonsChanged += this.OnButtonsChanged;
            helper.Events.Input.ButtonPressed += this.OnButtonPressed;
            helper.Events.Input.ButtonPressed += this.OnSideButtonPressed;
            helper.Events.Display.RenderingActiveMenu += (_, _) => MenuSidebar.Clear(); // laid out again as the menu draws, unless it's hidden
            helper.Events.Display.RenderedActiveMenu += this.OnRenderedActiveMenu;
            helper.Events.Display.RenderedWorld += this.OnRenderedWorld;
            helper.Events.Display.RenderedStep += this.OnRenderedStep;
            helper.Events.Display.RenderedHud += (_, e) =>
            {
                if (Context.IsWorldReady)
                    foreach (var module in this.Modules)
                        this.Guard($"{module.Name} HUD", () => module.RenderedHud(e.SpriteBatch));
            };
            helper.Events.GameLoop.DayStarted += (_, _) =>
            {
                foreach (var module in this.Modules)
                    this.Guard($"{module.Name} day start", module.DayStarted);
            };

            ToggleOption.HotkeyLabel = id => this.Config.ToggleHotkeys.TryGetValue(id, out var key) && key.IsBound ? key.ToString() : null;
        }

        /************ helpers ************/

        /// <summary>True when config.json couldn't be read: the defaults are used, and the user's file is never overwritten.</summary>
        private bool configUnreadable;

        private Framework.SaveSettings saveSettings = null!;

        internal void SaveConfig()
        {
            if (this.configUnreadable)
                return;
            this.saveSettings.Write(() =>
            {
                this.Helper.WriteConfig(this.Config);
                Framework.SettingsBackup.Write(this.Helper, this.Monitor, this.Config);
            });
        }

        internal void LogOnce(string key, string message, LogLevel level = LogLevel.Warn)
        {
            if (this.loggedOnce.Add(key))
                this.Monitor.Log(message, level);
        }

        /// <summary>Toggle rows by id, for toggle hotkeys used outside the menu.</summary>
        private Dictionary<string, ToggleOption>? toggles;

        private ToggleOption? FindToggle(string id)
        {
            this.toggles ??= this.CreatePages()
                .Where(p => p.Id != "teleport")
                .SelectMany(p => p.Build())
                .OfType<ToggleOption>()
                .GroupBy(t => t.Id)
                .ToDictionary(g => g.Key, g => g.First());
            return this.toggles.TryGetValue(id, out var toggle) ? toggle : null;
        }

        internal void OnHotkeysChanged() => this.SaveConfig();

        internal void RebuildMenu()
        {
            if (Game1.activeClickableMenu is ToolsMenu menu)
                menu.Rebuild();
        }

        /// <summary>Run one feature's tick; if it throws, switch only that feature off.</summary>
        private void Guard(string feature, Action action)
        {
            if (this.failedFeatures.Contains(feature))
                return;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                this.failedFeatures.Add(feature);
                this.Monitor.Log($"{feature} stopped after an error and is disabled until restart:\n{ex}", LogLevel.Error);
            }
        }

        /************ menu ************/

        private List<MenuPage> CreatePages()
        {
            // every page's own rows (pages that are no longer shown too); MenuLayout decides where each row appears
            var raw = new Dictionary<string, Func<IEnumerable<MenuOption>>>
            {
                ["player"] = () => PlayerFeatures.Build(this),
                ["time"] = () => TimeFeatures.Build(this),
                ["tools"] = () => PowerFeatures.BuildTools(this),
                ["reach"] = () => PowerFeatures.BuildReach(this),
                ["combat"] = () => PowerFeatures.BuildCombat(this),
                ["movement"] = () => PowerFeatures.BuildMovement(this),
                ["teleport"] = () => TeleportFeatures.Build(this),
            };
            foreach (var m in this.Modules)
                raw[m.Id] = m.Build;
            Func<IEnumerable<MenuOption>> Rows(string id) => () => MenuLayout.Rows(id, raw);

            return InTabOrder(new List<MenuPage>
            {
                new("favourites", "Favourites", "star", () => Enumerable.Empty<MenuOption>()),
                new("player", "Player", "player", Rows("player")),
                new("skills", "Skills", TabIcon("tabskills", "levelup"), Rows("skills")),
                new("time", "Time & Weather", "time", Rows("time")),
                new("tools", "Tools & Reach", "tools", Rows("tools")),
                new("mapreset", "Map Reset", TabIcon("tabmapreset", "resetmap"), Rows("mapreset")),
                new("combat", "Combat", "combat", Rows("combat")),
                new("movement", "Movement", "movement", Rows("movement")),
                new("teleport", "Teleport", "teleport", Rows("teleport")) { Preview = new TeleportPreview() },
            }
            .Concat(this.ModulePages(Rows))
            .Append(new MenuPage("settings", "Settings", "settings", this.BuildSettings))
            .ToList());
        }

        /// <summary>Tab order: you, then fighting, then places, then the farm, then people, then things, then the world.
        /// Only these pages swap places among themselves; every other page (top tabs, add-ons, Settings) keeps its slot.</summary>
        private static readonly string[] TabOrder =
        {
            "favourites", "player", "skills", "movement", "teleport", "tools", "mapreset", "farm", "animals", "fishing", "items", "combat", "time",
            "monsters", "mines", "friends", "cooking", "craftmenu",
        };

        /// <summary>A tab's own picture, or one we already have until it's drawn.</summary>
        private string TabIcon(string wanted, string until) => this.Icons.ContainsKey(wanted) ? wanted : until;

        private static List<MenuPage> InTabOrder(List<MenuPage> pages)
        {
            var slots = Enumerable.Range(0, pages.Count).Where(i => Array.IndexOf(TabOrder, pages[i].Id) >= 0).ToList();
            var sorted = slots.Select(i => pages[i]).OrderBy(p => Array.IndexOf(TabOrder, p.Id)).ToList();
            for (int k = 0; k < slots.Count; k++)
                pages[slots[k]] = sorted[k];
            return pages;
        }

        /// <summary>The feature pages, then the add-on pages. G Squad (hiring helpers, which used to be G-Core's Hire Help) gets
        /// Hire Help's old place among the top tabs.</summary>
        private IEnumerable<MenuPage> ModulePages(Func<string, Func<IEnumerable<MenuOption>>> rows)
        {
            var addons = Framework.Addons.List.Where(a => a.PageName != null && a.GameRows.Count > 0).Select(a =>
                new MenuPage("addon." + a.Mod.UniqueID, a.PageName!, a.PageIcon.Length > 0 ? a.PageIcon : Framework.Addons.IconKey(a, null, -1) ?? "toolbox", () => AddonsModule.Rows(a))
                {
                    Side = !string.Equals(a.Mod.UniqueID, GSquadId, StringComparison.OrdinalIgnoreCase)
                           && !string.Equals(a.Mod.UniqueID, OnionlingsId, StringComparison.OrdinalIgnoreCase),
                }).ToList();
            var squad = addons.FirstOrDefault(p => p.Id == "addon." + GSquadId);
            var onionlings = addons.FirstOrDefault(p => p.Id == "addon." + OnionlingsId);
            foreach (var m in this.Modules.Where(m => m.HasPage && (m is not AddonsModule || Framework.Addons.AnyGameRows)))
            {
                yield return new MenuPage(m.Id, m.Name, m.Icon, rows(m.Id)) { Side = !m.TopTab, Preview = m.CreatePreview() };
                if (m is InfoModule)
                    yield return new MenuPage("view", "View & Sound", TabIcon("tabview", "camera"), rows("view"));
                // G Squad sits right after the Onionlings tab: G-Core's classic one, or the Onionlings mod's in its place
                if (m is JunimosModule && squad != null)
                    yield return squad;
                if (m is InfoModule && !this.Modules.Any(x => x is JunimosModule))
                {
                    if (onionlings != null)
                        yield return onionlings;
                    if (squad != null)
                        yield return squad;
                }
            }
            foreach (var page in addons.Where(p => p != squad && p != onionlings))
                yield return page;
        }

        /// <summary>G Squad: hire villagers to follow you and work (replaces G-Core's old Hire Help).</summary>
        internal const string GSquadId = "K4rthus.GSquad";

        /// <summary>Onionlings: the crew of little spring-onion helpers, which used to be built into G-Core. Its tab is G-Core's Onionlings cheat page.</summary>
        internal const string OnionlingsId = "K4rthus.Onionlings";

        /// <summary>Open Stardew G-Core on a given page (e.g. back to Shops after a shop closes).</summary>
        /// <summary>Favourites that pointed at rows removed as duplicates now point at the row that stayed.</summary>
        private void MigrateFavourites()
        {
            var favs = this.Config.Favourites;
            bool changed = false;
            for (int i = favs.Count - 1; i >= 0; i--)
            {
                if (!MenuLayout.FavouriteAliases.TryGetValue(favs[i], out string? to))
                    continue;
                if (favs.Contains(to))
                    favs.RemoveAt(i);
                else
                    favs[i] = to;
                changed = true;
            }
            if (changed)
                this.SaveConfig();
        }

        internal void OpenMenuAt(string pageId)
        {
            Game1.activeClickableMenu = new ToolsMenu(this, this.CreatePages(), MenuLayout.PageNow(pageId));
        }

        private void OpenMenu()
        {
            if (Game1.activeClickableMenu is GameMenu gameMenu)
                gameMenu.exitThisMenuNoSound();
            string? start = this.Config.RememberLastPage ? this.Config.LastPage : null;
            Game1.activeClickableMenu = new ToolsMenu(this, this.CreatePages(), MenuLayout.PageNow(start));
        }

        private IEnumerable<MenuOption> BuildSettings()
        {
            yield return new HeaderOption("Menu");
            KeybindOption? key = null;
            key = new KeybindOption("settings.key", "Open menu key", () => this.Config.OpenMenuKey.ToString(), b =>
            {
                if (b.HasValue)
                    this.Config.OpenMenuKey = new KeybindList(b.Value);
            })
            {
                Description = "Click, then press the key or controller button that should open Stardew G-Core. Esc cancels.",
                StartCapture = () => (Game1.activeClickableMenu as ToolsMenu)?.StartCapture(key!),
                Keywords = "hotkey keybind",
            };
            yield return key;
            yield return new ToggleOption("settings.gamebutton", "Button in inventory", () => this.Config.ShowGameMenuButton, v => this.Config.ShowGameMenuButton = v)
            { Description = "Show a Stardew G-Core button on the inventory page." };
            yield return new ToggleOption("settings.boardbuttons", "Calendar and board buttons", () => this.Config.ShowBoardButtons, v => this.Config.ShowBoardButtons = v)
            { Description = "On the inventory page, show buttons that open the Calendar, the Help Wanted board, and the Special Orders boards (once you've unlocked them) from anywhere. Closing one brings you back to the menu.", Keywords = "calendar billboard help wanted quest special orders qi board sidebar" };
            yield return new ToggleOption("settings.titlebutton", "Settings button on title screen", () => this.Config.Title.ShowButton, v => this.Config.Title.ShowButton = v)
            { Description = "Show a Settings button above the title screen buttons (Skip the intro, Quiet title screen, Loading speed and add-on title pages). Off: those settings are still in Generic Mod Config Menu.", Keywords = "title screen start settings button" };
            yield return new ToggleOption("settings.lastpage", "Remember last page", () => this.Config.RememberLastPage, v => this.Config.RememberLastPage = v)
            { Description = "Reopen the menu on the page you used last." };
            yield return new ChoiceOption("settings.theme", "Menu style", new[] { "Classic", "Book" }, () => Math.Clamp(this.Config.MenuTheme, 0, 1), v =>
            {
                this.Config.MenuTheme = v;
                (Game1.activeClickableMenu as ToolsMenu)?.ApplyTheme();
            })
            { Description = "Classic is the game-style window; Book shows the menu as an open almanac.", Keywords = "theme look book classic almanac" };
            yield return new ToggleOption("settings.animations", "Page-turn animation", () => this.Config.MenuAnimations, v => this.Config.MenuAnimations = v)
            {
                Description = "Play a short page turn when you switch pages (Book style only).",
                Available = () => this.Config.MenuTheme == 1,
                Keywords = "animation",
            };

            yield return new HeaderOption("Power keys");
            foreach (var (id, label, get, set) in new (string, string, Func<KeybindList>, Action<KeybindList>)[]
            {
                ("settings.key.shockwave", "Shockwave key", () => this.Config.ShockwaveKey, v => this.Config.ShockwaveKey = v),
                ("settings.key.dash", "Dash key", () => this.Config.DashKey, v => this.Config.DashKey = v),
                ("settings.key.jump", "Jump key", () => this.Config.JumpKey, v => this.Config.JumpKey = v),
                ("settings.key.cursor", "Teleport-to-cursor key", () => this.Config.CursorTeleportKey, v => this.Config.CursorTeleportKey = v),
                ("settings.key.horse", "Horse whistle key", () => this.Config.HorseKey, v => this.Config.HorseKey = v),
                ("settings.key.stash", "Stash to chests key", () => this.Config.StashKey, v => this.Config.StashKey = v),
                ("settings.key.chests", "All chests key", () => this.Config.ChestsKey, v => this.Config.ChestsKey = v),
                ("settings.key.drag", "Drag a box key", () => this.Config.DragKey, v => this.Config.DragKey = v),
                ("settings.key.minecart", "Minecart key", () => this.Config.MinecartKey, v => this.Config.MinecartKey = v),
                ("settings.key.lookup", "Lookup key", () => this.Config.LookupKey, v => this.Config.LookupKey = v),
                ("settings.key.eventskip", "Skip event key", () => this.Config.EventSkipKey, v => this.Config.EventSkipKey = v),
                ("settings.key.eventstop", "Stop stuck event key", () => this.Config.EventStopKey, v => this.Config.EventStopKey = v),
                ("settings.key.phone", "Pocket phone key", () => this.Config.PhoneKey, v => this.Config.PhoneKey = v),
            })
            {
                KeybindOption? opt = null;
                opt = new KeybindOption(id, label, () => get().IsBound ? get().ToString() : Framework.Tr.T("(none)"), b => set(b.HasValue ? new KeybindList(b.Value) : new KeybindList()))
                {
                    AllowClear = true,
                    Description = "Click, then press a key. Backspace clears it. The power must also be switched on in its page.",
                    StartCapture = () => (Game1.activeClickableMenu as ToolsMenu)?.StartCapture(opt!),
                    Keywords = "hotkey keybind",
                };
                yield return opt;
            }
            yield return new NoteOption("settings.togglenote", "Tip: right-click any On/Off option to give it its own hotkey.");

            yield return new HeaderOption("Presets");
            yield return new NoteOption("settings.presetnote", "A preset stores every cheat and power toggle and slider.");
            yield return new ActionsOption("settings.preset.new", "New preset", Do("Save current", () =>
            {
                int n = 1;
                while (this.Config.Presets.ContainsKey(Framework.Tr.F($"Preset {n}")))
                    n++;
                this.Config.Presets[Framework.Tr.F($"Preset {n}")] = this.Config.Cheats.Clone();
                this.SaveConfig();
                this.RebuildMenu();
            }, "newRecipe"))
            { Description = "Save the current cheat settings as a new preset." };

            foreach (string name in this.Config.Presets.Keys.OrderBy(k => k).ToList())
            {
                yield return new ActionsOption("settings.preset." + name, name,
                    Do("Load", () =>
                    {
                        if (this.Config.Presets.TryGetValue(name, out var preset))
                        {
                            this.Config.Cheats = preset.LoadedOver(this.Config.Cheats);
                            PlayerFeatures.ResetState();
                            this.SaveConfig();
                            Game1.showGlobalMessage(Framework.Tr.F($"Loaded {name}"));
                        }
                    }, "bigSelect"),
                    Do("Overwrite", () =>
                    {
                        this.Config.Presets[name] = this.Config.Cheats.Clone();
                        this.SaveConfig();
                        Game1.showGlobalMessage(Framework.Tr.F($"Saved {name}"));
                    }, "newRecipe"),
                    Do("Delete", () =>
                    {
                        this.Config.Presets.Remove(name);
                        this.SaveConfig();
                        this.RebuildMenu();
                    }, "trashcan"))
                { Description = "Load, overwrite or delete this preset.", Keywords = "preset" };
            }

            yield return new HeaderOption("Saves");
            yield return new ToggleOption("settings.persave", "Separate settings per save", () => this.Config.SettingsPerSave, this.saveSettings.SetSeparate)
            {
                Description = "Every save keeps its own gameplay settings: what you change here only counts for this save, and new features from an update start off in it. Off: all saves share one set. Keys, menu look, favourites, presets and the Crafting Menu's layout are always shared.",
                Keywords = "save file separate independent own settings per farm shared",
                Icon = "keepsettings",
            };
            yield return new ActionsOption("settings.newfarm", "New farms start with",
                Do("These settings", () =>
                {
                    this.Config.NewFarm = this.Config.Cheats.Clone();
                    this.SaveConfig();
                    Game1.showGlobalMessage(Framework.Tr.T("New farms will start with a copy of these settings"));
                }, "newRecipe"),
                Do("G-Core's defaults", () =>
                {
                    this.Config.NewFarm = null;
                    this.SaveConfig();
                    Game1.showGlobalMessage(Framework.Tr.T("New farms will start with G-Core's defaults"));
                }, "bigDeSelect"))
            {
                Description = "What a farm you start from now on begins with. G-Core's defaults unless you pick \"These settings\", which copies what this save has now.",
                Keywords = "new farm save start settings copy default",
                Available = () => this.Config.SettingsPerSave,
            };

            yield return new HeaderOption("Reset");
            yield return new ToggleOption("settings.keep", "Keep settings when updating", () => this.Config.KeepSettings, v => this.Config.KeepSettings = v)
            {
                Description = "Keeps a copy of your G-Core settings outside the mod folder. If an update (or a mod manager) replaces the folder, they're put back at the next start.",
                Keywords = "keep settings update config backup reset lost restore",
                Icon = "keepsettings",
            };
            yield return new ActionsOption("settings.defaults", "All settings", Do("Start over", () => Game1.activeClickableMenu = new ConfirmationDialog(
                Game1.parseText(Framework.Tr.T("Set every G-Core setting back to how it was when first installed? Favourites, presets, keys and waypoints go too."), Game1.dialogueFont, 800), _ =>
                {
                    this.Config = new ModConfig { ShownWelcome = true };
                    this.saveSettings.Restarted();
                    PlayerFeatures.ResetState();
                    this.SaveConfig();
                    Game1.exitActiveMenu();
                }), "trashcan"))
            { Description = "Everything back to how G-Core comes when just installed. Asks first. Deleting config.json alone isn't enough, because the kept settings come back. Your other saves keep their own settings.", Keywords = "factory default reset all settings start over" };
            yield return new ActionsOption("settings.reset", "All cheats", Do("Turn everything off", () =>
            {
                this.Config.Cheats = CheatSettings.AllOff();
                PlayerFeatures.ResetState();
                this.SaveConfig();
            }, "trashcan"))
            { Description = "Turn every feature off and set every slider back to normal, including the Info helpers that start on. Favourites, presets and waypoints are kept." };
        }

        /// <summary>The add-on API other mods get with <c>ModRegistry.GetApi</c>.</summary>
        public override object GetApi() => new Framework.StardewGCoreApi();

        /************ events ************/

        private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
        {
            this.Guard("Generic Mod Config Menu", () => Framework.ConfigMenu.Register(this));
            this.Guard("Expansion settings", () => Features.ExpansionSettings.Register(this.Helper, this.Monitor));
            foreach (string file in System.IO.Directory.GetFiles(System.IO.Path.Combine(this.Helper.DirectoryPath, "assets"), "*.png"))
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(file);
                try
                {
                    this.Icons[name] = this.Helper.ModContent.Load<Texture2D>($"assets/{name}.png");
                }
                catch (Exception ex)
                {
                    this.Monitor.Log($"Missing icon {name}: {ex.Message}", LogLevel.Warn);
                }
            }
        }

        private bool menuWasOpen;

        private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
        {
            // the menu saves when it closes, but not when another menu or a warp replaces it: catch that too
            bool menuOpen = Game1.activeClickableMenu is ToolsMenu or Features.CraftMenuModule.CraftMenuEditor;
            if (this.menuWasOpen && !menuOpen)
                this.SaveConfig();
            this.menuWasOpen = menuOpen;
            if (e.Ticks == 60) // every mod has started and made its patches by now
                Framework.WarmUp.Start();
            if (!Context.IsWorldReady)
                return;
            var cheats = this.Config.Cheats;
            this.Guard("Player cheats", () => PlayerFeatures.Update(cheats, e.Ticks));
            double elapsed = Game1.currentGameTime?.ElapsedGameTime.TotalMilliseconds ?? 0;
            this.Guard("Time control", () => TimeFeatures.Update(cheats, elapsed));
            this.Guard("Powers", () => PowerFeatures.Update(e.Ticks));
            this.Guard("Teleport list", TeleportFeatures.CheckNext);
            foreach (var module in this.Modules)
                this.Guard(module.Name, () => module.Update(e.Ticks));
        }

        private void OnButtonsChanged(object? sender, ButtonsChangedEventArgs e)
        {
            if (!Context.IsWorldReady)
                return;
            if (Context.IsPlayerFree)
                this.HandlePowerKeys();
            if (!this.Config.OpenMenuKey.JustPressed())
                return;
            if (Game1.currentMinigame is StardewValley.Minigames.AbigailGame or StardewValley.Minigames.MineCart)
                return; // the arcade cheat panel takes the key there

            if (Game1.activeClickableMenu is ToolsMenu menu)
            {
                if (menu.IsTyping)
                    return;
                menu.exitThisMenu();
            }
            else if (Context.IsPlayerFree || Game1.activeClickableMenu is GameMenu)
                this.OpenMenu();
            else
                return;
            this.Helper.Input.SuppressActiveKeybinds(this.Config.OpenMenuKey);
        }

        private void HandlePowerKeys()
        {
            var c = this.Config;
            var s = c.Cheats;
            this.Guard("Power keys", () =>
            {
                if (s.Shockwave && c.ShockwaveKey.JustPressed())
                {
                    this.Helper.Input.SuppressActiveKeybinds(c.ShockwaveKey);
                    PowerFeatures.Shockwave();
                }
                if (s.DashTiles > 0 && c.DashKey.JustPressed())
                {
                    this.Helper.Input.SuppressActiveKeybinds(c.DashKey);
                    PowerFeatures.Dash(s.DashTiles);
                }
                if (s.CursorTeleport && c.CursorTeleportKey.JustPressed())
                {
                    this.Helper.Input.SuppressActiveKeybinds(c.CursorTeleportKey);
                    PowerFeatures.TeleportToCursor(this.Helper.Input.GetCursorPosition().Tile);
                }
                if (s.HorseWhistle && c.HorseKey.JustPressed())
                {
                    this.Helper.Input.SuppressActiveKeybinds(c.HorseKey);
                    PowerFeatures.WhistleHorse();
                }
                foreach (var (id, keys) in c.ToggleHotkeys.ToList())
                {
                    if (!keys.JustPressed())
                        continue;
                    var toggle = this.FindToggle(id);
                    if (toggle == null || !toggle.Enabled)
                        continue;
                    this.Helper.Input.SuppressActiveKeybinds(keys);
                    if (toggle.HotkeyOpens != null)
                    {
                        if (toggle.ChipState != true)
                        {
                            toggle.Toggle();
                            this.SaveConfig();
                        }
                        toggle.HotkeyOpens();
                        return;
                    }
                    toggle.Toggle();
                    PlayerFeatures.ResetState();
                    Game1.showGlobalMessage($"{toggle.DisplayLabel}: {(toggle.ChipState == true ? Framework.Tr.T("ON") : Framework.Tr.T("OFF"))}");
                    this.SaveConfig();
                }
            });
        }

        private void OnRenderedWorld(object? sender, RenderedWorldEventArgs e)
        {
            if (Context.IsWorldReady && this.Config.Cheats.ForageSense)
                this.Guard("Forage sense", () => PowerFeatures.DrawForageSense(e.SpriteBatch));
            if (Context.IsWorldReady)
                foreach (var module in this.Modules)
                    this.Guard($"{module.Name} world drawing", () => module.RenderedWorld(e.SpriteBatch));
        }

        private void OnRenderedStep(object? sender, RenderedStepEventArgs e)
        {
            if (e.Step != StardewValley.Mods.RenderSteps.World_Sorted || !Context.IsWorldReady)
                return;
            foreach (var module in this.Modules)
                this.Guard($"{module.Name} world drawing", () => module.RenderedSorted(e.SpriteBatch));
        }

        private void OnButtonPressed(object? sender, ButtonPressedEventArgs e)
        {
            if (Context.IsWorldReady && Context.IsPlayerFree)
            {
                var s = this.Config.Cheats;
                if (s.AutoTool && e.Button.IsUseToolButton())
                    this.Guard("Auto tool", () => PowerFeatures.AutoTool(e.Cursor.GrabTile));
                if (e.Button.IsActionButton() && s.Get(PowerFeatures.KeyDigNoHoe) != 0)
                {
                    bool dug = false;
                    this.Guard("Dig spots without a hoe", () => dug = PowerFeatures.DigByHand(e.Cursor.GrabTile));
                    if (dug)
                    {
                        this.Helper.Input.Suppress(e.Button);
                        return;
                    }
                }
                if (s.ReachTiles > 0 && e.Button.IsActionButton())
                {
                    bool done = false;
                    this.Guard("Long reach", () => done = PowerFeatures.Reach(e.Cursor.Tile));
                    if (done)
                        this.Helper.Input.Suppress(e.Button);
                }
                foreach (var module in this.Modules)
                    this.Guard($"{module.Name} buttons", () => module.ButtonPressed(e));
            }

        }

        /// <summary>Clicks on the side buttons. Runs after other mods: a click one of them already used isn't ours.</summary>
        [EventPriority(EventPriority.Low)]
        private void OnSideButtonPressed(object? sender, ButtonPressedEventArgs e)
        {
            if (Game1.activeClickableMenu is not GameMenu || this.Helper.Input.IsSuppressed(e.Button))
                return;
            if (e.Button != SButton.MouseLeft && e.Button != SButton.ControllerA)
                return;
            if (MenuSidebar.Click(Game1.getMouseX(true), Game1.getMouseY(true)))
                this.Helper.Input.Suppress(e.Button);
        }

        /// <summary>The side buttons, drawn with the game menu's frame so tooltips and other mods' controls end up above them.</summary>
        private void DrawSideButtons(SpriteBatch b, GameMenu menu)
        {
            bool boards = this.Config.ShowBoardButtons;
            // Do not keep clickable shortcuts when changing tabs.
            if (!ReferenceEquals(Game1.activeClickableMenu, menu) || menu.GetCurrentPage() is not InventoryPage || (!this.Config.ShowGameMenuButton && !boards))
            {
                MenuSidebar.Clear();
                return;
            }
            MenuSidebar.Draw(b, menu, this.Config.ShowGameMenuButton, boards, this.OpenMenu, Framework.Tr.F($"Stardew G-Core ({this.Config.OpenMenuKey})"));
        }

        private void OnRenderedActiveMenu(object? sender, RenderedActiveMenuEventArgs e)
        {
            if (Game1.activeClickableMenu is not GameMenu menu)
                MenuSidebar.Clear();
            else if (MenuSidebar.DrawTip(e.SpriteBatch))
                menu.drawMouse(e.SpriteBatch);
        }
    }
}
