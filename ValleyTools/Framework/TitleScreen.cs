using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.BellsAndWhistles;
using StardewValley.Menus;

namespace ValleyTools.Framework
{
    /// <summary>Settings that work before a save is loaded (kept in config.json).</summary>
    public class TitleOptions
    {
        /// <summary>Skip the logo splash and the title intro; go straight to the buttons.</summary>
        public bool SkipIntro { get; set; }
        /// <summary>Extra loading steps per frame: 0 normal, 1 x2, 2 x4, 3 x8.</summary>
        public int FastLoading { get; set; }
        /// <summary>Mute the title screen music.</summary>
        public bool QuietTitle { get; set; }
    }

    /// <summary>Adds a Settings button to the title screen, plus the start-up options it controls.</summary>
    internal sealed class TitleScreen
    {
        private readonly IModHelper helper;
        private readonly IMonitor monitor;
        private static TitleOptions Opt => ModEntry.Instance.Config.Title;
        private Rectangle settingsButton;
        private TitleMenu? seenTitle;
        private bool loaderDone;

        public TitleScreen(IModHelper helper, IMonitor monitor)
        {
            this.helper = helper;
            this.monitor = monitor;
            if (Opt.SkipIntro)
                TitleMenu.SkipSplashScreens = true;
            helper.Events.Display.RenderedActiveMenu += this.OnRendered;
            helper.Events.Input.ButtonPressed += this.OnButton;
            helper.Events.GameLoop.UpdateTicked += this.OnTick;
        }

        private static TitleMenu? Title => Game1.activeClickableMenu as TitleMenu;

        private static bool ButtonsShowing(TitleMenu t) =>
            TitleMenu.subMenu == null && !t.isTransitioningButtons && t.titleInPosition && t.buttonsToShow >= 4 && t.buttons.Count > 0;

        private void OnTick(object? sender, UpdateTickedEventArgs e)
        {
            try
            {
                // faster loading: run the game's own loading steps a few extra times per frame
                if (Game1.gameMode == Game1.loadingMode && Game1.currentLoader != null && Opt.FastLoading > 0)
                {
                    if (!this.loaderDone)
                    {
                        int extra = (1 << Opt.FastLoading) - 1;
                        for (int i = 0; i < extra && Game1.gameMode == Game1.loadingMode && Game1.currentLoader != null; i++)
                            if (!Game1.currentLoader.MoveNext())
                            {
                                this.loaderDone = true; // the game sees the end itself on its next update
                                break;
                            }
                    }
                }
                else
                    this.loaderDone = false;

                var title = Title;
                if (title == null)
                {
                    this.seenTitle = null;
                    return;
                }
                if (title != this.seenTitle)
                {
                    this.seenTitle = title;
                    if (Opt.SkipIntro && !title.titleInPosition)
                        title.skipToTitleButtons();
                }
                if (Opt.QuietTitle && Game1.currentSong?.IsPlaying == true && TitleMenu.subMenu is null or TitleSettingsMenu)
                    Game1.changeMusicTrack("none");
            }
            catch (Exception ex)
            {
                this.monitor.LogOnce($"Title screen helper failed: {ex}", LogLevel.Warn);
            }
        }

        private void OnRendered(object? sender, RenderedActiveMenuEventArgs e)
        {
            this.settingsButton = Rectangle.Empty;
            var title = Title;
            if (title == null || !ButtonsShowing(title))
                return;
            try
            {
                var b = e.SpriteBatch;
                var first = title.buttons[0].bounds;
                var last = title.buttons[^1].bounds;
                const string text = "Settings";
                int w = SpriteText.getWidthOfString(text) + 100, h = 76;
                this.settingsButton = new Rectangle((first.X + last.Right) / 2 - w / 2, first.Y - h - 20, w, h);
                bool hover = this.settingsButton.Contains(Game1.getMouseX(), Game1.getMouseY());
                var r = this.settingsButton;
                IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(384, 396, 15, 15), r.X, r.Y, r.Width, r.Height, hover ? Ui.Highlight : Color.White, 4f, true);
                if (Ui.Icon("settings") is { } gear)
                    b.Draw(gear, new Rectangle(r.X + 20, r.Center.Y - 22, 44, 44), Color.White);
                SpriteText.drawString(b, text, r.X + 76, r.Center.Y - SpriteText.getHeightOfString(text) / 2 + 2);
                title.drawMouse(b);
            }
            catch (Exception ex)
            {
                this.monitor.LogOnce($"Title screen button failed to draw: {ex}", LogLevel.Warn);
            }
        }

        private void OnButton(object? sender, ButtonPressedEventArgs e)
        {
            if (Title == null || (e.Button != SButton.MouseLeft && e.Button != SButton.ControllerA))
                return;
            // the button is drawn in UI coordinates, so compare with the UI-scaled mouse position
            if (this.settingsButton.Contains(Game1.getMouseX(), Game1.getMouseY()))
            {
                this.helper.Input.Suppress(e.Button);
                Game1.playSound("bigSelect");
                TitleMenu.subMenu = new TitleSettingsMenu(this.monitor);
            }
        }
    }

    /// <summary>The title screen's quick settings page.</summary>
    internal sealed class TitleSettingsMenu : IClickableMenu
    {
        private readonly IMonitor monitor;
        private readonly Row[] rows;
        private Rectangle closeButton;
        private static TitleOptions Opt => ModEntry.Instance.Config.Title;
        private static readonly string[] SpeedNames = { "Normal", "x2", "x4", "x8" };

        private const int W = 1000, RowH = 84, Top = 112;

        private enum Kind { Toggle, Choice, Button }

        private sealed record Row(Kind Kind, string Icon, string Fallback, string Title, string Hint, Func<string> Value, Action<int> Change);

        public TitleSettingsMenu(IMonitor monitor)
            : base(0, 0, W, 0)
        {
            this.monitor = monitor;
            this.rows = new[]
            {
                new Row(Kind.Toggle, "set_skip", "speed", "Skip the intro", "Go straight to the title buttons when the game starts.",
                    () => Opt.SkipIntro ? "On" : "Off", _ =>
                    {
                        Opt.SkipIntro = !Opt.SkipIntro;
                        TitleMenu.SkipSplashScreens = Opt.SkipIntro || TitleMenu.SkipSplashScreens;
                    }),
                new Row(Kind.Toggle, "set_music", "settings", "Quiet title screen", "No music on the title screen.",
                    () => Opt.QuietTitle ? "On" : "Off", _ =>
                    {
                        Opt.QuietTitle = !Opt.QuietTitle;
                        if (!Opt.QuietTitle)
                            Game1.changeMusicTrack("MainTheme");
                    }),
                new Row(Kind.Choice, "set_loading", "timespeed", "Loading speed", "Loads saves faster. If a save loads oddly, use Normal.",
                    () => SpeedNames[Math.Clamp(Opt.FastLoading, 0, 3)], dir => Opt.FastLoading = (Opt.FastLoading + dir + 4) % 4),
                new Row(Kind.Button, "set_mods", "toolbox", "Mods folder", "Add or remove mods here, then restart the game.",
                    () => "Open", _ => this.OpenFolder(ModsFolder())),
                new Row(Kind.Button, "set_saves", "chest", "Saves folder", "Back up or copy your farms.",
                    () => "Open", _ => this.OpenFolder(Constants.SavesPath)),
                new Row(Kind.Button, "set_log", "scroll", "SMAPI log", "The file to share when something goes wrong.",
                    () => "Open", _ => this.OpenFolder(Path.Combine(Constants.DataPath, "ErrorLogs"), "SMAPI-latest.txt")),
            };
            this.height = Top + this.rows.Length * RowH + 100;
            this.Center();
        }

        private void Center()
        {
            this.xPositionOnScreen = Game1.uiViewport.Width / 2 - this.width / 2;
            this.yPositionOnScreen = Math.Max(48, Game1.uiViewport.Height / 2 - this.height / 2 - 24);
        }

        private static string ModsFolder() =>
            Path.GetDirectoryName(Path.GetFullPath(ModEntry.Instance.Helper.DirectoryPath).TrimEnd('\\', '/'))!;

        private void OpenFolder(string folder, string? select = null)
        {
            try
            {
                string file = select != null ? Path.Combine(folder, select) : "";
                string args = select != null && File.Exists(file) ? $"/select,\"{file}\"" : $"\"{folder}\"";
                Process.Start(new ProcessStartInfo("explorer.exe", args) { UseShellExecute = true });
                Game1.playSound("openBox");
            }
            catch (Exception ex)
            {
                this.monitor.Log($"Couldn't open {folder}: {ex.Message}", LogLevel.Warn);
                Game1.playSound("cancel");
            }
        }

        public override bool readyToClose() => true;

        private Rectangle RowBox(int i) => new(this.xPositionOnScreen + 36, this.yPositionOnScreen + Top + i * RowH, this.width - 72, RowH - 8);

        private static Rectangle ControlBox(Rectangle row) => new(row.Right - 236, row.Y + 10, 220, row.Height - 20);

        public override void draw(SpriteBatch b)
        {
            int x = this.xPositionOnScreen, y = this.yPositionOnScreen;
            int mx = Game1.getMouseX(), my = Game1.getMouseY();
            b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.35f);
            IClickableMenu.drawTextureBox(b, x, y, this.width, this.height, Color.White);
            SpriteText.drawStringWithScrollCenteredAt(b, "Stardew G-Core Settings", x + this.width / 2, y - 28);
            if (Ui.Icon("logo") is { } logo)
                b.Draw(logo, new Rectangle(x + 36, y + 36, 56, 56), Color.White);
            Ui.Text(b, Ui.Fit("Quick settings for starting the game. They're saved right away.", this.width - 150), x + 108, y + 52, Ui.Disabled);

            for (int i = 0; i < this.rows.Length; i++)
            {
                var row = this.rows[i];
                var box = this.RowBox(i);
                if (i > 0)
                    Ui.Fill(b, new Rectangle(box.X + 8, box.Y - 5, box.Width - 16, 2), new Color(150, 110, 70) * 0.35f);
                if (box.Contains(mx, my))
                    Ui.Fill(b, box, Color.Wheat * 0.3f);

                if ((Ui.Icon(row.Icon) ?? Ui.Icon(row.Fallback)) is { } tex)
                    b.Draw(tex, new Rectangle(box.X + 8, box.Center.Y - 24, 48, 48), Color.White);

                Ui.Text(b, row.Title, box.X + 72, box.Y + 6);
                Ui.Text(b, Ui.Fit(row.Hint, box.Width - 72 - 250), box.X + 72, box.Y + 40, Ui.Disabled);

                var control = ControlBox(box);
                switch (row.Kind)
                {
                    case Kind.Button:
                        Ui.Button(b, control, row.Value(), control.Contains(mx, my));
                        break;
                    case Kind.Choice:
                    {
                        b.Draw(Game1.mouseCursors, new Vector2(control.X, control.Center.Y - 20), Ui.ArrowLeft, Color.White, 0f, Vector2.Zero, 3.6f, SpriteEffects.None, 1f);
                        b.Draw(Game1.mouseCursors, new Vector2(control.Right - 44, control.Center.Y - 20), Ui.ArrowRight, Color.White, 0f, Vector2.Zero, 3.6f, SpriteEffects.None, 1f);
                        string value = row.Value();
                        var size = Game1.smallFont.MeasureString(value);
                        Ui.Text(b, value, control.Center.X - (int)size.X / 2, control.Center.Y - (int)size.Y / 2 + 2);
                        break;
                    }
                    default:
                    {
                        bool on = row.Value() == "On";
                        var check = new Vector2(control.Right - 52, control.Center.Y - 18);
                        b.Draw(Game1.mouseCursors, check, on ? Ui.CheckOn : Ui.CheckOff, Color.White, 0f, Vector2.Zero, 4f, SpriteEffects.None, 1f);
                        string word = on ? "On" : "Off";
                        var size = Game1.smallFont.MeasureString(word);
                        Ui.Text(b, word, (int)check.X - 16 - (int)size.X, control.Center.Y - (int)size.Y / 2 + 2, on ? Game1.textColor : Ui.Disabled);
                        break;
                    }
                }
            }

            const string done = "Done";
            int bw = Ui.ButtonWidth(done) + 60;
            this.closeButton = new Rectangle(x + this.width / 2 - bw / 2, y + this.height - 84, bw, 56);
            Ui.Button(b, this.closeButton, done, this.closeButton.Contains(mx, my));
        }

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            if (this.closeButton.Contains(x, y))
            {
                this.Close();
                return;
            }
            for (int i = 0; i < this.rows.Length; i++)
            {
                var box = this.RowBox(i);
                if (!box.Contains(x, y))
                    continue;
                var row = this.rows[i];
                var control = ControlBox(box);
                switch (row.Kind)
                {
                    case Kind.Button:
                        if (control.Contains(x, y))
                            row.Change(0);
                        return;
                    case Kind.Choice:
                        row.Change(x < control.Center.X ? -1 : 1);
                        Game1.playSound("shwip");
                        break;
                    default:
                        row.Change(1);
                        Game1.playSound("drumkit6");
                        break;
                }
                ModEntry.Instance.SaveConfig();
                return;
            }
        }

        private void Close()
        {
            ModEntry.Instance.SaveConfig();
            TitleMenu.subMenu = null;
            Game1.playSound("bigDeSelect");
        }

        public override void receiveKeyPress(Keys key)
        {
            if (key == Keys.Escape)
                this.Close();
        }

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) => this.Center();
    }
}
