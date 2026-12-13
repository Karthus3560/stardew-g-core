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
        internal FeatureModule[] Modules { get; } =
        {
            new FarmModule(),
            new FriendsModule(),
            new AnimalsModule(),
            new FishingModule(),
            new MinesModule(),
            new MonstersModule(),
            new ItemsModule(),
            new MachinesModule(),
            new RestJumpModule(),
            new FarmExtrasModule(),
            new MinesCombatExtras(),
            new PlayerExtrasModule(),
            new CookingModule(),
            new BundlesModule(),
            new WorldModule(),
            new ProgressModule(),
            new SpecialsModule(),
            new InfoModule(),
            new JunimosModule(),
            new ShopsModule(),
            new MissingModule(),
            new AddonsModule(),
        };

        private readonly HashSet<string> loggedOnce = new();
        private readonly HashSet<string> failedFeatures = new();
        private Rectangle gameMenuButton;

        public override void Entry(IModHelper helper)
        {
            Instance = this;
            this.Config = helper.ReadConfig<ModConfig>();
            this.MigrateFavourites();
            Framework.Tr.Init(helper);
            this.Guard("Title screen", () => this.TitleScreen = new Framework.TitleScreen(helper, this.Monitor));
            Patches.Apply(this.ModManifest.UniqueID, this.Monitor);
            var harmony = new HarmonyLib.Harmony(this.ModManifest.UniqueID + ".modules");
            foreach (var module in this.Modules)
                this.Guard($"{module.Name} patches", () => module.Patch(harmony));

            helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;
            helper.Events.GameLoop.UpdateTicked += this.OnUpdateTicked;
            helper.Events.GameLoop.SaveLoaded += (_, _) => PlayerFeatures.ResetState();
            helper.Events.GameLoop.DayStarted += (_, _) =>
            {
                // one-time welcome so new players know where the menu is
                if (this.Config.ShownWelcome)
                    return;
                this.Config.ShownWelcome = true;
                this.SaveConfig();
                Game1.addHUDMessage(new HUDMessage(Framework.Tr.T("Stardew G-Core is ready: press") + " " + this.Config.OpenMenuKey + " " + Framework.Tr.T("to open it."), HUDMessage.newQuest_type) { timeLeft = 8000 });
            };
            helper.Events.GameLoop.DayStarted += (_, _) => PlayerFeatures.ResetState();
            helper.Events.GameLoop.ReturnedToTitle += (_, _) => TeleportFeatures.Selected = null;
            helper.Events.Input.ButtonsChanged += this.OnButtonsChanged;
            helper.Events.Input.ButtonPressed += this.OnButtonPressed;
            helper.Events.Display.RenderedActiveMenu += this.OnRenderedActiveMenu;
            helper.Events.Display.RenderedWorld += this.OnRenderedWorld;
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

        internal void SaveConfig() => this.Helper.WriteConfig(this.Config);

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

            return new List<MenuPage>
            {
                new("favourites", "Favourites", "star", () => Enumerable.Empty<MenuOption>()),
                new("player", "Player", "player", Rows("player")),
                new("time", "Time & Weather", "time", Rows("time")),
                new("tools", "Tools & Reach", "tools", Rows("tools")),
                new("combat", "Combat", "combat", Rows("combat")),
                new("movement", "Movement", "movement", Rows("movement")),
                new("teleport", "Teleport", "teleport", Rows("teleport")) { Preview = new TeleportPreview() },
            }
            .Concat(this.ModulePages(Rows))
            .Append(new MenuPage("settings", "Settings", "settings", this.BuildSettings))
            .ToList();
        }

        /// <summary>The feature pages, then the add-on pages. G Squad (hiring helpers, which used to be G-Core's Hire Help) gets
        /// Hire Help's old place among the top tabs.</summary>
        private IEnumerable<MenuPage> ModulePages(Func<string, Func<IEnumerable<MenuOption>>> rows)
        {
            var addons = Framework.Addons.List.Where(a => a.PageName != null && a.GameRows.Count > 0).Select(a =>
                new MenuPage("addon." + a.Mod.UniqueID, a.PageName!, a.PageIcon.Length > 0 ? a.PageIcon : Framework.Addons.IconKey(a, null, -1) ?? "toolbox", () => AddonsModule.Rows(a))
                {
                    Side = !string.Equals(a.Mod.UniqueID, GSquadId, StringComparison.OrdinalIgnoreCase),
                }).ToList();
            var squad = addons.FirstOrDefault(p => !p.Side);
            foreach (var m in this.Modules.Where(m => m.HasPage && (m is not AddonsModule || Framework.Addons.AnyGameRows)))
            {
                yield return new MenuPage(m.Id, m.Name, m.Icon, rows(m.Id)) { Side = !m.TopTab };
                if (m is JunimosModule && squad != null)
                    yield return squad;
            }
            foreach (var page in addons.Where(p => p != squad))
                yield return page;
        }

        /// <summary>G Squad: hire villagers to follow you and work (replaces G-Core's old Hire Help).</summary>
        internal const string GSquadId = "K4rthus.GSquad";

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
                this.Helper.WriteConfig(this.Config);
        }

        internal void OpenMenuAt(string pageId)
        {
            Game1.activeClickableMenu = new ToolsMenu(this, this.CreatePages(), pageId);
        }

        private void OpenMenu()
        {
            if (Game1.activeClickableMenu is GameMenu gameMenu)
                gameMenu.exitThisMenuNoSound();
            string? start = this.Config.RememberLastPage ? this.Config.LastPage : null;
            Game1.activeClickableMenu = new ToolsMenu(this, this.CreatePages(), start);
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
            yield return new ToggleOption("settings.gamebutton", "Button in game menu", () => this.Config.ShowGameMenuButton, v => this.Config.ShowGameMenuButton = v)
            { Description = "Show a Stardew G-Core button beside the game's pause menu." };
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
                ("settings.key.minecart", "Minecart key", () => this.Config.MinecartKey, v => this.Config.MinecartKey = v),
            })
            {
                KeybindOption? opt = null;
                opt = new KeybindOption(id, label, () => get().IsBound ? get().ToString() : "(none)", b => set(b.HasValue ? new KeybindList(b.Value) : new KeybindList()))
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
                while (this.Config.Presets.ContainsKey($"Preset {n}"))
                    n++;
                this.Config.Presets[$"Preset {n}"] = this.Config.Cheats.Clone();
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
                            this.Config.Cheats = preset.Clone();
                            PlayerFeatures.ResetState();
                            this.SaveConfig();
                            Game1.showGlobalMessage($"Loaded {name}");
                        }
                    }, "bigSelect"),
                    Do("Overwrite", () =>
                    {
                        this.Config.Presets[name] = this.Config.Cheats.Clone();
                        this.SaveConfig();
                        Game1.showGlobalMessage($"Saved {name}");
                    }, "newRecipe"),
                    Do("Delete", () =>
                    {
                        this.Config.Presets.Remove(name);
                        this.SaveConfig();
                        this.RebuildMenu();
                    }, "trashcan"))
                { Description = "Load, overwrite or delete this preset.", Keywords = "preset" };
            }

            yield return new HeaderOption("Reset");
            yield return new ActionsOption("settings.reset", "All cheats", Do("Turn everything off", () =>
            {
                this.Config.Cheats = new CheatSettings();
                PlayerFeatures.ResetState();
                this.SaveConfig();
            }, "trashcan"))
            { Description = "Set every toggle and slider back to normal. Favourites, presets and waypoints are kept." };
        }

        /// <summary>The add-on API other mods get with <c>ModRegistry.GetApi</c>.</summary>
        public override object GetApi() => new Framework.StardewGCoreApi();

        /************ events ************/

        private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
        {
            this.Guard("Generic Mod Config Menu", () => Framework.ConfigMenu.Register(this));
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

        private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
        {
            if (!Context.IsWorldReady)
                return;
            var cheats = this.Config.Cheats;
            this.Guard("Player cheats", () => PlayerFeatures.Update(cheats, e.Ticks));
            double elapsed = Game1.currentGameTime?.ElapsedGameTime.TotalMilliseconds ?? 0;
            this.Guard("Time control", () => TimeFeatures.Update(cheats, elapsed));
            this.Guard("Powers", () => PowerFeatures.Update(e.Ticks));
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
                    toggle.Toggle();
                    PlayerFeatures.ResetState();
                    Game1.showGlobalMessage($"{toggle.Label}: {(toggle.ChipState == true ? "ON" : "OFF")}");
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

            if (!this.Config.ShowGameMenuButton || Game1.activeClickableMenu is not GameMenu || this.gameMenuButton == Rectangle.Empty)
                return;
            if (e.Button != SButton.MouseLeft && e.Button != SButton.ControllerA)
                return;
            if (this.gameMenuButton.Contains(Game1.getMouseX(true), Game1.getMouseY(true)))
            {
                this.Helper.Input.Suppress(e.Button);
                this.OpenMenu();
            }
        }

        private void OnRenderedActiveMenu(object? sender, RenderedActiveMenuEventArgs e)
        {
            if (!this.Config.ShowGameMenuButton || Game1.activeClickableMenu is not GameMenu menu)
            {
                this.gameMenuButton = Rectangle.Empty;
                return;
            }

            // a tab at the end of the game menu's own tab row, like the vanilla tabs
            int right = 0, top = menu.yPositionOnScreen + 16;
            foreach (var tab in menu.tabs)
            {
                if (tab.bounds.Right > right)
                {
                    right = tab.bounds.Right;
                    top = tab.bounds.Y;
                }
            }
            if (right == 0)
                right = menu.xPositionOnScreen + menu.width - 128;
            this.gameMenuButton = new Rectangle(right + 4, top, 64, 64);
            var b = e.SpriteBatch;
            bool hover = this.gameMenuButton.Contains(Game1.getMouseX(true), Game1.getMouseY(true));
            int lift = hover ? -4 : 0;
            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(384, 373, 18, 18),
                this.gameMenuButton.X, this.gameMenuButton.Y + lift, 64, 64, hover ? Color.Wheat : Color.White, 4f, false);
            Ui.IconAt(b, "logo", this.gameMenuButton.X + 10, this.gameMenuButton.Y + 10 + lift, 44);
            if (hover)
                IClickableMenu.drawHoverText(b, $"Stardew G-Core ({this.Config.OpenMenuKey})", Game1.smallFont);
            menu.drawMouse(b);
        }
    }
}
