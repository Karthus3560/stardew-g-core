using System;
using System.Collections.Generic;
using System.Linq;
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

        private const int W = 1000, Top = 112;
        /// <summary>Long pages become a grid of cards; the hovered card's full text shows in a box at the bottom.</summary>
        private int cols = 1, rowH = 84, infoH;

        private enum Kind { Toggle, Choice, Button }

        private sealed record Row(Kind Kind, string Icon, string Fallback, string Title, string Hint, Func<string> Value, Action<int> Change)
        {
            public Func<Texture2D?>? Tex { get; init; }
        }

        private readonly Addon? addon;

        public TitleSettingsMenu(IMonitor monitor, Addon? addon = null)
            : base(0, 0, W, 0)
        {
            this.monitor = monitor;
            this.addon = addon;
            this.rows = addon != null ? AddonRows(addon) : this.MainRows();
            this.Layout();
        }

        /// <summary>One column while it fits; otherwise two or three columns of compact cards.</summary>
        private void Layout()
        {
            int screenH = Game1.uiViewport.Height - 90, screenW = Game1.uiViewport.Width - 60;
            int n = this.rows.Length;
            this.cols = 1;
            this.rowH = 84;
            this.infoH = 0;
            this.width = W;
            this.height = Top + n * this.rowH + 100;
            if (this.height <= screenH && n <= 8)
            {
                this.Center();
                return;
            }
            this.rowH = 64;
            this.infoH = 92;
            for (this.cols = 2; this.cols <= 3; this.cols++)
            {
                this.width = Math.Min(screenW, this.cols == 2 ? 1180 : 1560);
                int lines = (n + this.cols - 1) / this.cols;
                this.height = Top + lines * this.rowH + this.infoH + 96;
                if (this.height <= screenH || this.cols == 3)
                    break;
            }
            this.Center();
        }

        /// <summary>The rows of an add-on's own page.</summary>
        private static Row[] AddonRows(Addon addon)
        {
            var list = new List<Row>();
            foreach (var r in addon.TitleRows)
            {
                var row = r;
                Func<Texture2D?>? tex = row.Icon ?? addon.Icon;
                list.Add(row.Kind switch
                {
                    AddonRowKind.Toggle => new Row(Kind.Toggle, "", "settings", row.Label, row.Hint,
                        () => Safe(() => row.GetBool!(), false) ? "On" : "Off",
                        _ => Addons.SafeRun(addon, () => row.SetBool!(!row.GetBool!()))) { Tex = tex },
                    AddonRowKind.Choice => new Row(Kind.Choice, "", "settings", row.Label, row.Hint,
                        () => row.Choices.Length == 0 ? "" : row.Choices[Math.Clamp(Safe(() => row.GetInt!(), 0), 0, row.Choices.Length - 1)],
                        dir => Addons.SafeRun(addon, () =>
                        {
                            int n = Math.Max(1, row.Choices.Length);
                            row.SetInt!(((row.GetInt!() + dir) % n + n) % n);
                        })) { Tex = tex },
                    _ => new Row(Kind.Button, "", "settings", row.Label, row.Hint,
                        () => row.Choices.FirstOrDefault() ?? "Go", _ => Addons.SafeRun(addon, () => row.Click?.Invoke())) { Tex = tex },
                });
            }
            return list.ToArray();
        }

        private static T Safe<T>(Func<T> get, T fallback)
        {
            try
            {
                return get();
            }
            catch
            {
                return fallback;
            }
        }

        private Row[] MainRows()
        {
            var main = new List<Row>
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
            foreach (var a in Addons.List.Where(a => a.TitleRows.Count > 0))
            {
                var addon = a;
                main.Add(new Row(Kind.Button, "", "toolbox", addon.Name, string.IsNullOrWhiteSpace(addon.Description) ? "Settings for this add-on." : addon.Description,
                    () => "Settings", _ =>
                    {
                        Game1.playSound("bigSelect");
                        TitleMenu.subMenu = new TitleSettingsMenu(this.monitor, addon);
                    }) { Tex = addon.Icon });
            }
            return main.ToArray();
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

        private Rectangle RowBox(int i)
        {
            const int gap = 16;
            int inner = this.width - 72;
            int w = (inner - gap * (this.cols - 1)) / this.cols;
            int c = i % this.cols, r = i / this.cols;
            return new(this.xPositionOnScreen + 36 + c * (w + gap), this.yPositionOnScreen + Top + r * this.rowH, w, this.rowH - 8);
        }

        private Rectangle ControlBox(Rectangle row) => this.ControlBox(row, null);

        /// <summary>In the grid, controls are as small as they can be: a bare checkbox, a short button.</summary>
        private Rectangle ControlBox(Rectangle row, Row? r)
        {
            if (this.cols == 1)
                return new(row.Right - 236, row.Y + 10, 220, row.Height - 20);
            int w = r?.Kind switch
            {
                Kind.Toggle => 52,
                Kind.Button => Ui.ButtonWidth(r.Value()) + 16,
                _ => 190,
            };
            return new(row.Right - w - 10, row.Y + 6, w, row.Height - 12);
        }

        public override void draw(SpriteBatch b)
        {
            int x = this.xPositionOnScreen, y = this.yPositionOnScreen;
            int mx = Game1.getMouseX(), my = Game1.getMouseY();
            b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.35f);
            IClickableMenu.drawTextureBox(b, x, y, this.width, this.height, Color.White);
            SpriteText.drawStringWithScrollCenteredAt(b, this.addon?.Name ?? "Stardew G-Core Settings", x + this.width / 2, y - 28);
            if (((this.addon != null ? Addons.SafeIcon(this.addon.Icon) : null) ?? Ui.Icon("logo")) is { } logo)
                b.Draw(logo, new Rectangle(x + 36, y + 36, 56, 56), Color.White);
            string intro = this.addon != null
                ? "Settings for this add-on. They're saved when you press Back."
                : "Quick settings for starting the game. They're saved right away.";
            Ui.Text(b, Ui.Fit(intro, this.width - 150), x + 108, y + 52, Ui.Disabled);

            Row? hovered = null;
            for (int i = 0; i < this.rows.Length; i++)
            {
                var row = this.rows[i];
                var box = this.RowBox(i);
                if (this.cols > 1)
                    Ui.Fill(b, box, new Color(255, 236, 190) * 0.35f);   // a card
                else if (i > 0)
                    Ui.Fill(b, new Rectangle(box.X + 8, box.Y - 5, box.Width - 16, 2), new Color(150, 110, 70) * 0.35f);
                if (box.Contains(mx, my))
                {
                    Ui.Fill(b, box, Color.Wheat * 0.3f);
                    hovered = row;
                }

                if ((Addons.SafeIcon(row.Tex) ?? Ui.Icon(row.Icon) ?? Ui.Icon(row.Fallback)) is { } tex)
                    b.Draw(tex, this.cols > 1 ? new Rectangle(box.X + 8, box.Center.Y - 22, 44, 44) : new Rectangle(box.X + 8, box.Center.Y - 24, 48, 48), Color.White);

                var control = this.ControlBox(box, row);
                int textW = control.X - box.X - 80;
                if (this.cols > 1)
                {
                    // title only; the full description is in the box at the bottom
                    var th = Game1.smallFont.MeasureString("A").Y;
                    Ui.Text(b, Ui.Fit(row.Title, textW), box.X + 66, box.Center.Y - (int)th / 2 + 2);
                }
                else
                {
                    Ui.Text(b, row.Title, box.X + 72, box.Y + 6);
                    Ui.Text(b, Ui.Fit(row.Hint, textW), box.X + 72, box.Y + 40, Ui.Disabled);
                }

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
                        var check = new Vector2(control.Right - 46, control.Center.Y - 18);
                        b.Draw(Game1.mouseCursors, check, on ? Ui.CheckOn : Ui.CheckOff, Color.White, 0f, Vector2.Zero, 4f, SpriteEffects.None, 1f);
                        if (this.cols > 1)
                            break;
                        string word = on ? "On" : "Off";
                        var size = Game1.smallFont.MeasureString(word);
                        Ui.Text(b, word, (int)check.X - 16 - (int)size.X, control.Center.Y - (int)size.Y / 2 + 2, on ? Game1.textColor : Ui.Disabled);
                        break;
                    }
                }
            }

            // the full text of the card under the mouse
            if (this.infoH > 0)
            {
                int lines = (this.rows.Length + this.cols - 1) / this.cols;
                var info = new Rectangle(x + 36, y + Top + lines * this.rowH + 4, this.width - 72, this.infoH - 12);
                Ui.Fill(b, info, new Color(150, 110, 70) * 0.15f);
                string text = hovered != null ? $"{hovered.Title}: {hovered.Hint}" : "Point at a setting to read what it does.";
                string wrapped = Game1.parseText(text, Game1.smallFont, info.Width - 32);
                var parts = wrapped.Split('\n');
                for (int l = 0; l < Math.Min(2, parts.Length); l++)
                    Ui.Text(b, l == 1 && parts.Length > 2 ? Ui.Fit(parts[1] + " " + parts[2], info.Width - 32) : parts[l], info.X + 16, info.Y + 10 + l * 36, hovered != null ? Game1.textColor : Ui.Disabled);
            }

            string done = this.addon != null ? "Back" : "Done";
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
                var control = this.ControlBox(box, row);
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
            if (this.addon is { } a)
            {
                if (a.OnSave != null)
                    Addons.SafeRun(a, a.OnSave);
                TitleMenu.subMenu = new TitleSettingsMenu(this.monitor);
                Game1.playSound("bigDeSelect");
                return;
            }
            ModEntry.Instance.SaveConfig();
            TitleMenu.subMenu = null;
            Game1.playSound("bigDeSelect");
        }

        public override void receiveKeyPress(Keys key)
        {
            if (key == Keys.Escape)
                this.Close();
        }

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) => this.Layout();
    }
}
