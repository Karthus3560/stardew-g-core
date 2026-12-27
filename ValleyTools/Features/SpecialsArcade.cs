using System;
using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Minigames;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// Cheats for the saloon arcade games, Journey of the Prairie King and Junimo Kart. Set them in the menu, or press the
    /// G-Core key while playing for a cheat panel (the game pauses while it's open).
    /// </summary>
    internal sealed partial class SpecialsModule
    {
        private const string PkGodKey = "arcade.pk.god";
        private const string PkGearKey = "arcade.pk.gear";
        private const string PkOneShotKey = "arcade.pk.oneshot";
        private const string PkFreezeKey = "arcade.pk.freeze";
        private const string PkPowerKey = "arcade.pk.power";
        private const string JkCrashKey = "arcade.jk.nocrash";
        private const string JkJumpKey = "arcade.jk.jump";
        private const string ArcadeSpeedKey = "arcade.speed";

        private static readonly string[] PkPowerChoices = { "Off", "Rapid fire", "Rapid fire + spread", "Rapid, spread + speed" };
        private static readonly string[] SpeedChoices = { "50%", "75%", "100%", "125%", "150%" };
        private static readonly float[] SpeedFactor = { 0.5f, 0.75f, 1f, 1.25f, 1.5f };

        private static int ArcadeSpeed => Math.Clamp(Val(ArcadeSpeedKey, 2), 0, SpeedChoices.Length - 1);

        private static readonly AccessTools.FieldRef<MineCart, int> KartLives = AccessTools.FieldRefAccess<MineCart, int>("livesLeft");
        private static readonly AccessTools.FieldRef<MineCart, int> KartMode = AccessTools.FieldRefAccess<MineCart, int>("gameMode");
        private static readonly AccessTools.FieldRef<MineCart, bool> KartFinish = AccessTools.FieldRefAccess<MineCart, bool>("reachedFinish");
        private static readonly AccessTools.FieldRef<MineCart, MineCart.MineCartCharacter> KartPlayer = AccessTools.FieldRefAccess<MineCart, MineCart.MineCartCharacter>("player");
        private static readonly AccessTools.FieldRef<MineCart, int> KartScreenHeight = AccessTools.FieldRefAccess<MineCart, int>("screenHeight");

        private static bool panelOpen;
        private static float? kartJumpDefault;
        private static string? panelMessage;
        private static int panelMessageTimer;

        /************ patches ************/

        private void PatchArcade(Harmony harmony)
        {
            this.TryPatch("arcade", () =>
            {
                var t = typeof(SpecialsModule);
                harmony.Patch(AccessTools.Method(typeof(AbigailGame), nameof(AbigailGame.tick)), prefix: new HarmonyMethod(t, nameof(PrairieTick_Prefix)));
                harmony.Patch(AccessTools.Method(typeof(AbigailGame), nameof(AbigailGame.playerDie)), prefix: new HarmonyMethod(t, nameof(PrairieDie_Prefix)));
                foreach (var type in new[] { typeof(AbigailGame.CowboyMonster), typeof(AbigailGame.Dracula), typeof(AbigailGame.Outlaw) })
                {
                    harmony.Patch(AccessTools.DeclaredMethod(type, nameof(AbigailGame.CowboyMonster.move)), prefix: new HarmonyMethod(t, nameof(PrairieMove_Prefix)));
                    harmony.Patch(AccessTools.DeclaredMethod(type, nameof(AbigailGame.CowboyMonster.takeDamage)), prefix: new HarmonyMethod(t, nameof(PrairieDamage_Prefix)));
                }
                harmony.Patch(AccessTools.Method(typeof(AbigailGame), nameof(AbigailGame.draw)), postfix: new HarmonyMethod(t, nameof(ArcadeDraw_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(MineCart), nameof(MineCart.draw)), postfix: new HarmonyMethod(t, nameof(ArcadeDraw_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(MineCart), nameof(MineCart.tick)), prefix: new HarmonyMethod(t, nameof(KartTick_Prefix)));
                harmony.Patch(AccessTools.Method(typeof(MineCart), nameof(MineCart.Die)), prefix: new HarmonyMethod(t, nameof(KartDie_Prefix)), postfix: new HarmonyMethod(t, nameof(KartDie_Postfix)));
            });

            var events = Mod.Helper.Events;
            events.Input.ButtonPressed += this.OnArcadeButton;
            events.GameLoop.UpdateTicked += (_, _) =>
            {
                if (panelMessageTimer > 0)
                    panelMessageTimer--;
                if (panelOpen && Game1.currentMinigame is not (AbigailGame or MineCart))
                    panelOpen = false;
            };
        }

        /// <summary>The minigames draw in plain screen pixels, so the panel does too, on top of the game.</summary>
        private static void ArcadeDraw_Postfix(SpriteBatch b)
        {
            if (!panelOpen && panelMessageTimer <= 0)
                return;
            try
            {
                b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
                if (panelOpen)
                    DrawArcadePanel(b);
                else
                    DrawArcadeHint(b);
                b.End();
            }
            catch (Exception ex)
            {
                Monitor.LogOnce($"Arcade cheats: drawing the panel failed.\n{ex}", LogLevel.Warn);
            }
        }

        /// <summary>Where the panel's parts were last drawn. The minigame draws at the zoom level's size, which can differ from the screen size seen during updates, so clicks are tested against what was drawn.</summary>
        private static readonly List<(PanelRow Row, int Index, Rectangle Box)> drawnBoxes = new();

        private static Rectangle Screen => new(0, 0, Game1.graphics.GraphicsDevice.Viewport.Width, Game1.graphics.GraphicsDevice.Viewport.Height);

        /// <summary>Scales a game tick's time for the speed setting.</summary>
        private static GameTime Scaled(GameTime time)
        {
            float f = SpeedFactor[ArcadeSpeed];
            if (Math.Abs(f - 1f) < 0.01f)
                return time;
            return new GameTime(time.TotalGameTime, TimeSpan.FromTicks((long)(time.ElapsedGameTime.Ticks * f)), time.IsRunningSlowly);
        }

        private static bool PrairieTick_Prefix(AbigailGame __instance, ref GameTime time, ref bool __result)
        {
            if (panelOpen)
            {
                __result = false;
                return false;
            }
            try
            {
                time = Scaled(time);
                if (On(PkGearKey))
                {
                    __instance.fireSpeedLevel = Math.Max(__instance.fireSpeedLevel, 3);
                    __instance.runSpeedLevel = Math.Max(__instance.runSpeedLevel, 2);
                    if (__instance.ammoLevel < 3)
                    {
                        __instance.bulletDamage += 3 - __instance.ammoLevel;
                        __instance.ammoLevel = 3;
                    }
                    __instance.spreadPistol = true;
                }
                int power = Val(PkPowerKey, 0);
                if (power > 0 && !AbigailGame.onStartMenu && AbigailGame.deathTimer <= 0f)
                {
                    Keep(__instance, AbigailGame.POWERUP_RAPIDFIRE);
                    if (power >= 2)
                        Keep(__instance, AbigailGame.POWERUP_SPREAD);
                    if (power >= 3)
                        Keep(__instance, AbigailGame.POWERUP_SPEED);
                }
            }
            catch (Exception ex)
            {
                Monitor.LogOnce($"Arcade cheats: Prairie King cheat failed.\n{ex}", LogLevel.Warn);
            }
            return true;
        }

        private static void Keep(AbigailGame game, int which)
            => game.activePowerups[which] = Math.Max(game.activePowerups.TryGetValue(which, out int left) ? left : 0, 5000);

        private static bool PrairieDie_Prefix() => !On(PkGodKey);

        private static bool PrairieMove_Prefix(ref bool __result)
        {
            if (!On(PkFreezeKey))
                return true;
            __result = false;
            return false;
        }

        private static void PrairieDamage_Prefix(ref int damage)
        {
            if (On(PkOneShotKey))
                damage = 999;
        }

        private static bool KartTick_Prefix(MineCart __instance, ref GameTime time, ref bool __result)
        {
            if (panelOpen)
            {
                __result = false;
                return false;
            }
            try
            {
                time = Scaled(time);
                var player = KartPlayer(__instance);
                if (player != null)
                {
                    // only touch the jump while the switch is on, and give the game's own value back when it goes off
                    if (On(JkJumpKey))
                    {
                        kartJumpDefault ??= player.jumpStrength;
                        player.jumpStrength = 420f;
                    }
                    else if (kartJumpDefault is float before)
                    {
                        player.jumpStrength = before;
                        kartJumpDefault = null;
                    }
                }
            }
            catch (Exception ex)
            {
                Monitor.LogOnce($"Arcade cheats: Junimo Kart cheat failed.\n{ex}", LogLevel.Warn);
            }
            return true;
        }

        /// <summary>Never crash: hitting things does nothing, and a fall puts you back at the checkpoint without losing a life.</summary>
        private static bool KartDie_Prefix(MineCart __instance, out int __state)
        {
            __state = -1;
            if (!On(JkCrashKey))
                return true;
            var player = KartPlayer(__instance);
            bool fell = player != null && player.position.Y > KartScreenHeight(__instance);
            if (!fell)
                return false; // rode through it
            // fall: respawn the way the lives mode does, with the life given back
            __state = KartMode(__instance);
            KartMode(__instance) = 3;
            KartLives(__instance)++;
            return true;
        }

        private static void KartDie_Postfix(MineCart __instance, int __state)
        {
            if (__state >= 0)
                KartMode(__instance) = __state;
        }

        /************ the cheat panel ************/

        private sealed record PanelRow(string Label, string? Key = null, string[]? Choices = null, int Fallback = 0, (string Text, Action Run)[]? Buttons = null);

        private static List<PanelRow> PanelRows()
        {
            var rows = new List<PanelRow>();
            if (Game1.currentMinigame is AbigailGame pk)
            {
                rows.Add(new PanelRow("Can't die", PkGodKey));
                rows.Add(new PanelRow("Best gear", PkGearKey));
                rows.Add(new PanelRow("One-shot kills", PkOneShotKey));
                rows.Add(new PanelRow("Freeze enemies", PkFreezeKey));
                rows.Add(new PanelRow("Power-ups always on", PkPowerKey, PkPowerChoices));
                rows.Add(new PanelRow("Game speed", ArcadeSpeedKey, SpeedChoices, 2));
                rows.Add(new PanelRow("", Buttons: new (string, Action)[]
                {
                    (Tr.T("+50 coins"), () => { pk.coins += 50; Say(Tr.T("+50 coins")); }),
                    (Tr.T("+3 lives"), () => { pk.lives = Math.Min(99, pk.lives + 3); Say(Tr.T("+3 lives")); }),
                }));
                rows.Add(new PanelRow("", Buttons: new (string, Action)[]
                {
                    ("Nuke", () => { panelOpen = false; pk.usePowerup(AbigailGame.POWERUP_NUKE); }),
                    ("Zombie mode", () => { panelOpen = false; pk.usePowerup(AbigailGame.POWERUP_ZOMBIE); }),
                    ("Skip wave", () => { panelOpen = false; SkipWave(pk); }),
                }));
            }
            else if (Game1.currentMinigame is MineCart kart)
            {
                rows.Add(new PanelRow("Never crash", JkCrashKey));
                rows.Add(new PanelRow("Higher jumps", JkJumpKey));
                rows.Add(new PanelRow("Game speed", ArcadeSpeedKey, SpeedChoices, 2));
                rows.Add(new PanelRow("", Buttons: new (string, Action)[]
                {
                    (Tr.T("+3 lives"), () => { KartLives(kart) = Math.Min(99, KartLives(kart) + 3); Say(Tr.T("+3 lives")); }),
                    ("Finish this level", () => { panelOpen = false; FinishKartLevel(kart); }),
                }));
            }
            return rows;
        }

        private static void Say(string text)
        {
            panelMessage = Tr.T(text);
            panelMessageTimer = 120;
            Game1.playSound("Cowboy_Secret");
        }

        private static void SkipWave(AbigailGame game)
        {
            if (AbigailGame.shootoutLevel)
            {
                Say(Tr.T("Not in a boss fight"));
                return;
            }
            foreach (var queue in game.spawnQueue)
                queue?.Clear();
            game.usePowerup(AbigailGame.POWERUP_NUKE);
            AbigailGame.waveTimer = 0;
        }

        private static void FinishKartLevel(MineCart kart)
        {
            if (kart.gameState != MineCart.GameStates.Ingame || KartFinish(kart))
                return;
            Game1.playSound("reward");
            KartFinish(kart) = true;
            kart.fadeDelta = 1f;
        }

        private static Rectangle PanelBounds(int rowCount)
        {
            int w = 760, h = 112 + rowCount * 60 + 40;
            var screen = Screen;
            return new Rectangle((screen.Width - w) / 2, (screen.Height - h) / 2, w, h);
        }

        /// <summary>Where each row's clickable parts are, for drawing and clicks alike.</summary>
        private static IEnumerable<(PanelRow Row, int Index, Rectangle Box)> PanelLayout(Rectangle panel, List<PanelRow> rows)
        {
            int y = panel.Y + 96;
            foreach (var row in rows)
            {
                if (row.Buttons != null)
                {
                    int x = panel.X + 40;
                    int each = (panel.Width - 80 - (row.Buttons.Length - 1) * 12) / row.Buttons.Length;
                    for (int i = 0; i < row.Buttons.Length; i++)
                    {
                        yield return (row, i, new Rectangle(x, y, each, 52));
                        x += each + 12;
                    }
                }
                else
                    yield return (row, -1, new Rectangle(panel.X + 32, y, panel.Width - 64, 52));
                y += 60;
            }
        }

        private static string PanelTitle => Game1.currentMinigame is MineCart ? "Junimo Kart cheats" : "Prairie King cheats";

        private static void DrawArcadePanel(SpriteBatch b)
        {
            var rows = PanelRows();
            var panel = PanelBounds(rows.Count);
            Ui.Fill(b, Screen, Color.Black * 0.45f);
            Ui.Panel(b, panel);
            string title = Tr.T(PanelTitle);
            var size = Game1.dialogueFont.MeasureString(title);
            Utility.drawTextWithShadow(b, title, Game1.dialogueFont, new Vector2(panel.Center.X - size.X / 2, panel.Y + 32), Game1.textColor);
            int mx = Game1.getMouseX(false), my = Game1.getMouseY(false);
            drawnBoxes.Clear();
            foreach (var (row, index, box) in PanelLayout(panel, rows))
            {
                drawnBoxes.Add((row, index, box));
                bool hover = box.Contains(mx, my);
                if (row.Buttons != null)
                {
                    Ui.Button(b, box, row.Buttons[index].Text, hover);
                    continue;
                }
                if (hover)
                    Ui.Fill(b, box, Color.Wheat * 0.35f);
                if (row.Choices == null)
                {
                    bool on = On(row.Key!);
                    Ui.Sprite(b, on ? Ui.CheckOn : Ui.CheckOff, box.X + 8, box.Y + 8);
                    Ui.TextMid(b, row.Label, box, 64);
                }
                else
                {
                    Ui.TextMid(b, row.Label, box, 8);
                    int v = Math.Clamp(Val(row.Key!, row.Fallback), 0, row.Choices.Length - 1);
                    string choice = Tr.T(row.Choices[v]);
                    var cs = Ui.Measure(choice);
                    Ui.Sprite(b, Ui.ArrowLeft, box.Right - (int)cs.X - 112, box.Y + 8);
                    Ui.Text(b, choice, box.Right - (int)cs.X - 56, box.Y + (int)((box.Height - cs.Y) / 2) + 2);
                    Ui.Sprite(b, Ui.ArrowRight, box.Right - 48, box.Y + 8);
                }
            }
            string hint = panelMessageTimer > 0 && panelMessage != null ? panelMessage : Tr.T("Paused. The G-Core key or Esc goes back.");
            var hs = Ui.Measure(hint);
            Utility.drawTextWithShadow(b, hint, Game1.smallFont, new Vector2(panel.Center.X - hs.X / 2, panel.Bottom - 52), Game1.textColor);
            b.Draw(Game1.mouseCursors, new Vector2(mx, my), Game1.getSourceRectForStandardTileSheet(Game1.mouseCursors, 0, 16, 16), Color.White, 0f, Vector2.Zero, 4f, SpriteEffects.None, 1f);
        }

        private static void DrawArcadeHint(SpriteBatch b)
        {
            if (panelMessage == null)
                return;
            var size = Game1.dialogueFont.MeasureString(panelMessage);
            var at = new Vector2((Screen.Width - size.X) / 2, 40);
            Utility.drawTextWithShadow(b, panelMessage, Game1.dialogueFont, at, Color.Gold * Math.Min(1f, panelMessageTimer / 30f));
        }

        private void OnArcadeButton(object? sender, ButtonPressedEventArgs e)
        {
            if (Game1.currentMinigame is not (AbigailGame or MineCart))
                return;
            if (Mod.Config.OpenMenuKey.JustPressed() || (panelOpen && e.Button == SButton.Escape))
            {
                panelOpen = !panelOpen;
                Game1.playSound(panelOpen ? "bigSelect" : "bigDeSelect");
                Mod.Helper.Input.Suppress(e.Button);
                return;
            }
            if (!panelOpen)
                return;
            Mod.Helper.Input.Suppress(e.Button);
            if (e.Button != SButton.MouseLeft && e.Button != SButton.MouseRight && e.Button != SButton.ControllerA)
                return;
            int mx = Game1.getMouseX(false), my = Game1.getMouseY(false);
            bool back = e.Button == SButton.MouseRight;
            foreach (var (row, index, box) in drawnBoxes.ToArray())
            {
                if (!box.Contains(mx, my))
                    continue;
                if (row.Buttons != null)
                {
                    Game1.playSound("smallSelect");
                    row.Buttons[index].Run();
                }
                else if (row.Choices == null)
                {
                    Set(row.Key!, !On(row.Key!));
                    Game1.playSound("drumkit6");
                }
                else
                {
                    int n = row.Choices.Length;
                    int v = Math.Clamp(Val(row.Key!, row.Fallback), 0, n - 1);
                    Set(row.Key!, (v + (back ? n - 1 : 1)) % n);
                    Game1.playSound("drumkit6");
                }
                return;
            }
        }

        /************ menu rows ************/

        private IEnumerable<MenuOption> ArcadeRows()
        {
            yield return new HeaderOption("Arcade cheats");
            yield return new NoteOption("arcade.note", Tr.F($"For the saloon's arcade machines. While playing, press the G-Core key ({Mod.Config.OpenMenuKey}) for a cheat panel; the game pauses while it's open."));
            yield return Toggle(PkGodKey, "Prairie King: can't die", "Enemies and their bullets can't kill you in Journey of the Prairie King.", "arcade prairie king cowboy abigail god invincible lives cheat", icon: "arcadegod");
            yield return Toggle(PkGearKey, "Prairie King: best gear", "Start every round with the best boots, gun, ammo and the spread pistol, as if you'd bought everything from the shop.", "arcade prairie king gear upgrades ammo boots gun spread cheat", icon: "arcadegear");
            yield return Toggle(PkOneShotKey, "Prairie King: one-shot kills", "Every hit kills, bosses included.", "arcade prairie king damage kill boss one shot cheat", icon: "arcadeoneshot");
            yield return Toggle(PkFreezeKey, "Prairie King: freeze enemies", "Enemies stand still and the bosses stop shooting.", "arcade prairie king freeze stop enemies cheat", icon: "arcadefreeze");
            yield return new ChoiceOption(PkPowerKey, "Prairie King: power-ups always on", PkPowerChoices, () => Math.Clamp(Val(PkPowerKey, 0), 0, PkPowerChoices.Length - 1), v => Set(PkPowerKey, v))
            {
                Description = "Keep power-ups running the whole game: rapid fire, then the eight-way spread shot, then the speed boots too.",
                Keywords = "arcade prairie king powerup rapid fire spread speed coffee cheat",
                Icon = "arcadepower",
            };
            yield return Toggle(JkCrashKey, "Junimo Kart: never crash", "Ride through obstacles and enemies; a fall puts you back at the last checkpoint without losing a life (in the endless mode too).", "arcade junimo kart minecart crash die fall lives cheat", icon: "arcadekart");
            yield return Toggle(JkJumpKey, "Junimo Kart: higher jumps", "The cart jumps higher.", "arcade junimo kart jump higher cheat", icon: "arcadejump");
            yield return new ChoiceOption(ArcadeSpeedKey, "Arcade game speed", SpeedChoices, () => ArcadeSpeed, v => Set(ArcadeSpeedKey, v))
            {
                Description = "Slow both arcade games down to make them easier, or speed them up.",
                Keywords = "arcade speed slow motion prairie king junimo kart cheat",
                Icon = "arcadespeed",
            };
        }
    }
}
