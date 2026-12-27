using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace ValleyTools.Framework
{
    /// <summary>One row in the menu. Rows lay themselves out inside the bounds the menu gives them each frame.</summary>
    internal abstract class MenuOption
    {
        protected MenuOption(string id, string label)
        {
            this.Id = id;
            this.Label = label;
        }

        /// <summary>Stable id used for favourites (e.g. "player.energy").</summary>
        public string Id { get; }
        public string Label { get; }
        public Func<string>? DynamicLabel { get; init; }
        public string Description { get; init; } = "";
        /// <summary>Extra search words.</summary>
        public string Keywords { get; init; } = "";
        /// <summary>World-changing: only the host may use it in multiplayer.</summary>
        public bool HostOnly { get; init; }
        /// <summary>Optional extra availability check (e.g. a Harmony patch that failed).</summary>
        public Func<bool>? Available { get; init; }
        public string PageId { get; set; } = "";
        /// <summary>Icon name from assets/ shown at the start of the row (see <see cref="RowIcons"/>).</summary>
        public string? Icon { get; set; }
        /// <summary>Icon size in pixels (rows are 72 high).</summary>
        public int IconSize { get; init; } = 48;
        /// <summary>Draws in place of the label text (area right of the icon, up to the controls). Search still uses <see cref="Label"/>.</summary>
        public Action<SpriteBatch, Rectangle, bool>? CustomLabel { get; init; }

        public Rectangle Bounds { get; set; }
        public virtual int Height => 72;

        /// <summary>Book: rows of this type may be laid out as a grid of tiles (several across a column) instead of one per line.
        /// A row that says yes must draw itself as a tile when <see cref="AsTile"/> is set (its Bounds are then the tile).</summary>
        public virtual bool Tileable => false;

        private bool asTile;

        /// <summary>Set by the menu: the row is shown as a grid tile right now. Never true in the Classic look.</summary>
        public bool AsTile
        {
            get => this.asTile && ToolsMenu.BookTheme;
            set => this.asTile = value;
        }

        /// <summary>Book: draw the row's grid tile as picked (e.g. the location shown on the picture page).</summary>
        public virtual bool Highlighted => false;

        /// <summary>Book: left/right changes this row's value (sliders, steppers, choices), so it never moves the focus to the other page.</summary>
        public virtual bool UsesLeftRight => false;

        /// <summary>Space reserved at the row start for its icon.</summary>
        protected const int LabelX = 76;
        public virtual bool Favouritable => !this.NoStar;
        /// <summary>Set for rows that make no sense as a favourite (e.g. the Favourites page's own Edit button).</summary>
        public bool NoStar { get; init; }
        public virtual bool Focusable => true;

        /// <summary>Where the control column starts. The Book's columns can be narrow, so its labels may give up a little more room.</summary>
        protected int ControlX => ToolsMenu.BookTheme
            ? this.Bounds.X + Math.Clamp((int)(this.Bounds.Width * 0.47f), 220, Math.Max(220, this.Bounds.Width - 330))
            : this.Bounds.X + Math.Clamp((int)(this.Bounds.Width * 0.47f), 280, Math.Max(280, this.Bounds.Width - 340));
        protected int ControlRight => this.Bounds.Right - 56;

        public string DisplayLabel => Tr.T(this.DynamicLabel?.Invoke() ?? this.Label);

        /// <summary>A switch above this row that it depends on (e.g. the Info page's Hover notes). While it is off the row is
        /// greyed out and keeps its own setting for when the switch comes back on.</summary>
        public Func<bool>? ParentOn { get; set; }
        /// <summary>Shown after the label while <see cref="ParentOn"/> is off.</summary>
        public string ParentOffReason { get; set; } = "switched off above";

        public bool Enabled => (!this.HostOnly || Ui.IsHost) && (this.Available?.Invoke() ?? true) && (this.ParentOn?.Invoke() ?? true);

        public string DisabledReason => this.HostOnly && !Ui.IsHost ? Tr.T("host only")
            : this.ParentOn != null && !this.ParentOn() ? Tr.T(this.ParentOffReason)
            : Tr.T("unavailable");

        public bool Matches(string query)
            => this.DisplayLabel.Contains(query, StringComparison.OrdinalIgnoreCase)
            || this.Label.Contains(query, StringComparison.OrdinalIgnoreCase)
            || this.Keywords.Contains(query, StringComparison.OrdinalIgnoreCase);

        public void Draw(SpriteBatch b, Point mouse)
        {
            bool enabled = this.Enabled;
            this.DrawLabel(b, enabled);
            this.DrawControl(b, mouse, enabled);
        }

        protected virtual void DrawLabel(SpriteBatch b, bool enabled)
        {
            string label = this.DisplayLabel;
            if (!enabled && !(this.ParentOn != null && !this.ParentOn()))
                label += $" ({this.DisabledReason})"; // a row greyed by a switch above says why in its tooltip, so the label stays whole
            this.DrawIconAndLabel(b, label, this.ControlX - 16, enabled);
        }

        /// <summary>Draw the row icon and a label that never runs past <paramref name="right"/>.</summary>
        protected void DrawIconAndLabel(SpriteBatch b, string label, int right, bool enabled)
        {
            if (this.Icon != null)
            {
                Ui.IconAt(b, this.Icon, this.Bounds.X + 14 + (48 - this.IconSize) / 2, this.Bounds.Center.Y - this.IconSize / 2, this.IconSize, enabled ? null : Color.Gray * 0.7f);
            }
            if (this.CustomLabel != null)
            {
                int left = this.Bounds.X + Math.Max(LabelX, 14 + this.IconSize + 14);
                this.CustomLabel(b, new Rectangle(left, this.Bounds.Y, Math.Max(0, right - left), this.Bounds.Height), enabled);
                return;
            }
            Ui.Label(b, label, this.Bounds, LabelX, right - this.Bounds.X - LabelX, enabled ? Game1.textColor : Ui.Disabled);
        }

        protected abstract void DrawControl(SpriteBatch b, Point mouse, bool enabled);

        public virtual void OnClick(int x, int y) { }
        public virtual void OnHeld(int x, int y) { }
        public virtual void OnRelease() { }
        /// <summary>Gamepad left/right.</summary>
        public virtual void OnAdjust(int direction) { }
        /// <summary>Book: the keyboard/gamepad focus just moved onto this row.</summary>
        public virtual void OnFocused() { }
        /// <summary>Used by the favourites strip. Return false if the row needs its page.</summary>
        public virtual bool QuickActivate() => false;
        /// <summary>For the favourites strip: true/false for toggles, null otherwise.</summary>
        public virtual bool? ChipState => null;
        /// <summary>Point the gamepad cursor should jump to when this row gets focus.</summary>
        public virtual Point FocusPoint => new(this.ControlX + 20, this.Bounds.Center.Y);

        protected Rectangle Centered(int x, int width, int height) => new(x, this.Bounds.Center.Y - height / 2, width, height);
    }

    /// <summary>A section title. Not interactive.</summary>
    internal sealed class HeaderOption : MenuOption
    {
        public HeaderOption(string label) : base("header." + label, label) { }

        /// <summary>Search results: the header names the tab a row lives on, with the tab's icon and the section inside it.</summary>
        public HeaderOption(string tab, string tabIcon, string? section) : base("header.search." + tab + "." + section, tab)
        {
            this.TabIcon = tabIcon;
            this.Section = section;
        }

        public string? TabIcon { get; }
        public string? Section { get; }

        // Book: the section text fitted to the room left in the column (cached per width)
        private int sectionWidth = -1;
        private string sectionShown = "";

        public override int Height => 68;
        public override bool Favouritable => false;
        public override bool Focusable => false;

        protected override void DrawLabel(SpriteBatch b, bool enabled)
        {
            string label = Tr.T(this.Label);
            int x = this.Bounds.X + 12;
            bool book = ToolsMenu.BookTheme;
            if (this.TabIcon != null)
            {
                Ui.IconAt(b, this.TabIcon, x, this.Bounds.Y + 10, 48);
                x += 60;
            }
            int textWidth = StardewValley.BellsAndWhistles.SpriteText.getWidthOfString(label);
            if (book && x + textWidth > this.Bounds.Right - 12)
            {
                // a narrow book column: the dialogue font, shortened to fit
                Utility.drawTextWithShadow(b, Ui.Fit(label, this.Bounds.Right - 12 - x, Game1.dialogueFont), Game1.dialogueFont, new Vector2(x, this.Bounds.Y + 18), Game1.textColor);
                return;
            }
            StardewValley.BellsAndWhistles.SpriteText.drawString(b, label, x, this.Bounds.Y + 16);
            x += textWidth;
            if (!string.IsNullOrEmpty(this.Section))
            {
                string section = ">  " + Tr.T(this.Section);
                var pos = new Vector2(x + 16, this.Bounds.Y + 22);
                if (book)
                {
                    // shorten (or drop) the section rather than run past the column
                    int room = this.Bounds.Right - 12 - (int)pos.X;
                    if (room < 60)
                        return;
                    if (this.sectionWidth != room)
                    {
                        this.sectionWidth = room;
                        this.sectionShown = Ui.Fit(section, room, Game1.dialogueFont);
                    }
                    section = this.sectionShown;
                }
                Utility.drawTextWithShadow(b, section, Game1.dialogueFont, pos, new Color(120, 70, 30));
                x = (int)(pos.X + Game1.dialogueFont.MeasureString(section).X) - 20;
            }
            int lineX = x + 32;
            if (lineX < this.Bounds.Right - 16)
            {
                if (book)
                    Almanac.DashedH(b, lineX, this.Bounds.Center.Y + 6, this.Bounds.Right - lineX - 12, 3, Almanac.Leader);
                else
                    Ui.Fill(b, new Rectangle(lineX, this.Bounds.Center.Y + 6, this.Bounds.Right - lineX - 12, 4), new Color(180, 120, 60) * 0.6f);
            }
        }

        protected override void DrawControl(SpriteBatch b, Point mouse, bool enabled) { }
    }

    /// <summary>A small text line (hints, notes).</summary>
    internal sealed class NoteOption : MenuOption
    {
        public NoteOption(string id, string text) : base(id, text) { }
        public override int Height => 44;
        public override bool Favouritable => false;
        public override bool Focusable => false;
        /// <summary>True when the last draw had to shorten the note; the menu then shows the whole note on hover.</summary>
        public bool Cut { get; private set; }
        protected override void DrawLabel(SpriteBatch b, bool enabled)
        {
            string shown = Ui.Fit(this.DisplayLabel, this.Bounds.Width - 40);
            this.Cut = shown != this.DisplayLabel;
            Ui.TextMid(b, shown, this.Bounds, 20, Ui.Disabled);
        }
        protected override void DrawControl(SpriteBatch b, Point mouse, bool enabled) { }
    }

    internal sealed class ToggleOption : MenuOption
    {
        private readonly Func<bool> get;
        private readonly Action<bool> set;

        public ToggleOption(string id, string label, Func<bool> get, Action<bool> set) : base(id, label)
        {
            this.get = get;
            this.set = set;
        }

        private Rectangle Box => ToolsMenu.BookTheme ? this.Centered(this.ControlX, 40, 40) : this.Centered(this.ControlX, 36, 36);
        public override bool? ChipState => this.get();

        protected override void DrawControl(SpriteBatch b, Point mouse, bool enabled)
        {
            var box = this.Box;
            if (ToolsMenu.BookTheme)
                Almanac.CheckBox(b, box, this.get(), enabled, this.Bounds.Contains(mouse));
            else
                Ui.Sprite(b, this.get() ? Ui.CheckOn : Ui.CheckOff, box.X, box.Y, 4f, enabled ? Color.White : Color.Gray * 0.6f);
            string state = this.get() ? Tr.T("On") : Tr.T("Off");
            string? key = HotkeyLabel?.Invoke(this.Id);
            if (key != null)
                state += $"   [{key}]";
            state = Ui.Fit(state, this.ControlRight - box.Right - 16);
            Ui.TextMid(b, state, this.Bounds, box.Right + 16 - this.Bounds.X, enabled ? Game1.textColor : Ui.Disabled);
        }

        /// <summary>Returns the hotkey bound to a toggle id, if any.</summary>
        public static Func<string, string?>? HotkeyLabel { get; set; }

        /// <summary>For a switch that lets you open something: its hotkey opens it (switching it on first) instead of flipping the switch.</summary>
        public Action? HotkeyOpens { get; init; }

        public void Toggle()
        {
            this.set(!this.get());
            Game1.playSound("drumkit6");
        }

        public override void OnClick(int x, int y) => this.Toggle();
        public override void OnAdjust(int direction) => this.Toggle();
        public override bool QuickActivate()
        {
            this.Toggle();
            return true;
        }
        public override Point FocusPoint => this.Box.Center;
    }

    /// <summary>An integer slider. Use an index for non-linear scales.</summary>
    internal sealed class SliderOption : MenuOption
    {
        private readonly int min;
        private readonly int max;
        private readonly Func<int> get;
        private readonly Action<int> set;
        private readonly Func<int, string> format;
        private bool dragging;

        public SliderOption(string id, string label, int min, int max, Func<int> get, Action<int> set, Func<int, string>? format = null) : base(id, label)
        {
            this.min = min;
            this.max = max;
            this.get = get;
            this.set = set;
            this.format = format ?? (v => v.ToString());
        }

        /// <summary>Called once when the user lets go of the knob (for expensive apply steps).</summary>
        public Action? OnCommit { get; init; }

        private Rectangle Track => ToolsMenu.BookTheme
            ? this.Centered(this.ControlX, Math.Max(80, Math.Min(320, this.ControlRight - this.ControlX - 160)), 24) // room for the value tag ("Normal", "Whole map")
            : this.Centered(this.ControlX, Math.Max(120, Math.Min(320, this.ControlRight - this.ControlX - 130)), 24);

        protected override void DrawControl(SpriteBatch b, Point mouse, bool enabled)
        {
            var track = this.Track;
            var tint = enabled ? Color.White : Color.Gray * 0.6f;
            if (ToolsMenu.BookTheme)
            {
                float a = enabled ? 1f : 0.55f;
                float bt = this.max == this.min ? 0 : (this.get() - this.min) / (float)(this.max - this.min);
                int bookKnobX = track.X + (int)(bt * (track.Width - 40));
                // book: a parchment groove, honey-filled up to the knob, and a dark value tag
                Almanac.Box(b, track, 8, 3, Almanac.Slot * a, Almanac.SlotEdge * a);
                if (bookKnobX + 20 > track.X + 6)
                    Almanac.RoundRect(b, new Rectangle(track.X + 3, track.Y + 3, bookKnobX + 20 - track.X - 3, track.Height - 6), 5, Almanac.Fill * a, Almanac.Corners.Left);
                Ui.Sprite(b, Ui.SliderKnob, bookKnobX, track.Y, 4f, tint);
                Almanac.ValueTag(b, this.format(this.get()), track.Right + 16, this.Bounds.Center.Y, this.ControlRight - track.Right - 16, enabled);
                return;
            }
            Microsoft.Xna.Framework.Rectangle src = Ui.SliderTrack;
            StardewValley.Menus.IClickableMenu.drawTextureBox(b, Game1.mouseCursors, src, track.X, track.Y, track.Width, track.Height, tint, 4f, false, -1f);
            float t = this.max == this.min ? 0 : (this.get() - this.min) / (float)(this.max - this.min);
            int knobX = track.X + (int)(t * (track.Width - 40));
            Ui.Sprite(b, Ui.SliderKnob, knobX, track.Y, 4f, tint);
            Ui.TextMid(b, Ui.Fit(this.format(this.get()), this.ControlRight - track.Right - 16), this.Bounds, track.Right + 16 - this.Bounds.X, enabled ? Game1.textColor : Ui.Disabled);
        }

        private void SetFromX(int x)
        {
            var track = this.Track;
            float t = (x - track.X - 20) / (float)Math.Max(1, track.Width - 40);
            int value = this.min + (int)Math.Round(Math.Clamp(t, 0f, 1f) * (this.max - this.min));
            if (value != this.get())
            {
                this.set(value);
                Game1.playSound("shiny4");
            }
        }

        public override void OnClick(int x, int y)
        {
            var track = this.Track;
            if (x >= track.X - 8 && x <= track.Right + 8)
            {
                this.dragging = true;
                this.SetFromX(x);
            }
        }

        public override void OnHeld(int x, int y)
        {
            if (this.dragging)
                this.SetFromX(x);
        }

        public override void OnRelease()
        {
            if (this.dragging)
                this.OnCommit?.Invoke();
            this.dragging = false;
        }

        public override void OnAdjust(int direction)
        {
            int value = Math.Clamp(this.get() + direction, this.min, this.max);
            if (value != this.get())
            {
                this.set(value);
                Game1.playSound("shiny4");
                this.OnCommit?.Invoke();
            }
        }

        public override Point FocusPoint => this.Track.Center;
        public override bool UsesLeftRight => true;
    }

    /// <summary>A value with - and + buttons.</summary>
    internal sealed class StepperOption : MenuOption
    {
        private readonly Func<string> value;
        private readonly Action<int> step;

        public StepperOption(string id, string label, Func<string> value, Action<int> step) : base(id, label)
        {
            this.value = value;
            this.step = step;
        }

        private Rectangle Minus => this.Centered(this.ControlX, 28, 32);
        private Rectangle Plus => this.Centered(this.ControlX + 28 + (ToolsMenu.BookTheme ? Math.Clamp(this.ControlRight - this.ControlX - 56, 70, 130) : 130), 28, 32);

        protected override void DrawControl(SpriteBatch b, Point mouse, bool enabled)
        {
            var tint = enabled ? Color.White : Color.Gray * 0.6f;
            Ui.Sprite(b, Ui.MinusBtn, this.Minus.X, this.Minus.Y, 4f, tint);
            Ui.Sprite(b, Ui.PlusBtn, this.Plus.X, this.Plus.Y, 4f, tint);
            string text = this.value();
            var size = Ui.Measure(text);
            int cx = this.Minus.Right + (this.Plus.X - this.Minus.Right) / 2;
            Ui.TextMid(b, text, this.Bounds, cx - (int)(size.X / 2) - this.Bounds.X, enabled ? Game1.textColor : Ui.Disabled);
        }

        public override void OnClick(int x, int y)
        {
            if (this.Minus.Contains(x, y))
                this.OnAdjust(-1);
            else if (this.Plus.Contains(x, y))
                this.OnAdjust(1);
        }

        public override void OnAdjust(int direction)
        {
            this.step(direction);
            Game1.playSound("smallSelect");
        }

        public override Point FocusPoint => this.Plus.Center;
        public override bool UsesLeftRight => true;
    }

    /// <summary>Pick one of several named values with arrows.</summary>
    internal sealed class ChoiceOption : MenuOption
    {
        private readonly string[] choices;
        private readonly Func<int> get;
        private readonly Action<int> set;

        public ChoiceOption(string id, string label, string[] choices, Func<int> get, Action<int> set) : base(id, label)
        {
            this.choices = choices;
            this.get = get;
            this.set = set;
        }

        private Rectangle Left => this.Centered(this.ControlX, 36, 33);
        /// <summary>The right arrow sits at the end of the control column, so long choices have room.</summary>
        private Rectangle Right => this.Centered(Math.Max(this.ControlX + 36 + (ToolsMenu.BookTheme ? 90 : 180), this.ControlRight - 36), 36, 33);

        protected override void DrawControl(SpriteBatch b, Point mouse, bool enabled)
        {
            var tint = enabled ? Color.White : Color.Gray * 0.6f;
            Ui.Sprite(b, Ui.ArrowLeft, this.Left.X, this.Left.Y, 3f, tint);
            Ui.Sprite(b, Ui.ArrowRight, this.Right.X, this.Right.Y, 3f, tint);
            int i = this.get();
            string text = i >= 0 && i < this.choices.Length ? this.choices[i] : "?";
            text = Ui.Fit(text, this.Right.X - this.Left.Right - 16);
            var size = Ui.Measure(text);
            int cx = this.Left.Right + (this.Right.X - this.Left.Right) / 2;
            Ui.TextMid(b, text, this.Bounds, cx - (int)(size.X / 2) - this.Bounds.X, enabled ? Game1.textColor : Ui.Disabled);
        }

        public override void OnClick(int x, int y)
        {
            if (this.Left.Contains(x, y))
                this.OnAdjust(-1);
            else if (this.Right.Contains(x, y))
                this.OnAdjust(1);
        }

        public override void OnAdjust(int direction)
        {
            int n = this.choices.Length;
            int current = Math.Max(0, this.get());
            this.set(((current + direction) % n + n) % n);
            Game1.playSound("drumkit6");
        }

        public override Point FocusPoint => this.Right.Center;
        public override bool UsesLeftRight => true;
    }

    /// <summary>A tall row that draws a picture (e.g. a layout preview). Not interactive.</summary>
    internal sealed class PictureOption : MenuOption
    {
        private readonly int height;
        private readonly Action<SpriteBatch, Rectangle> draw;

        public PictureOption(string id, int height, Action<SpriteBatch, Rectangle> draw) : base(id, "")
        {
            this.height = height;
            this.draw = draw;
        }

        public override int Height => this.height;
        public override bool Favouritable => false;
        public override bool Focusable => false;

        protected override void DrawLabel(SpriteBatch b, bool enabled)
        {
            var area = new Rectangle(this.Bounds.X + LabelX, this.Bounds.Y + 6, Math.Max(0, this.ControlRight - this.Bounds.X - LabelX), this.Bounds.Height - 12);
            try
            {
                this.draw(b, area);
            }
            catch (Exception ex)
            {
                ModEntry.Instance.LogOnce("picture-" + this.Id, $"Couldn't draw {this.Id}: {ex.Message}");
            }
        }

        protected override void DrawControl(SpriteBatch b, Point mouse, bool enabled) { }
    }

    /// <summary>A block an add-on draws itself, across the whole row.</summary>
    internal sealed class CustomOption : MenuOption
    {
        private readonly int height;
        private readonly Action<SpriteBatch, Rectangle, Point> draw;
        private readonly Action<int, int>? click;
        private readonly Func<int, int, string?>? hover;
        private bool failed;

        public CustomOption(string id, int height, Action<SpriteBatch, Rectangle, Point> draw, Action<int, int>? click, Func<int, int, string?>? hover) : base(id, "")
        {
            this.height = height;
            this.draw = draw;
            this.click = click;
            this.hover = hover;
        }

        public override int Height => this.height;
        public override bool Favouritable => false;
        public override bool Focusable => false;

        private Rectangle Area => new(this.Bounds.X + 12, this.Bounds.Y, Math.Max(0, this.Bounds.Width - 24), this.Bounds.Height);

        protected override void DrawLabel(SpriteBatch b, bool enabled) { }

        protected override void DrawControl(SpriteBatch b, Point mouse, bool enabled)
        {
            if (this.failed)
                return;
            try
            {
                this.draw(b, this.Area, mouse);
            }
            catch (Exception ex)
            {
                this.failed = true;
                ModEntry.Instance.LogOnce("custom-" + this.Id, $"Couldn't draw {this.Id}: {ex}");
            }
        }

        public override void OnClick(int x, int y)
        {
            try
            {
                this.click?.Invoke(x, y);
            }
            catch (Exception ex)
            {
                ModEntry.Instance.LogOnce("customclick-" + this.Id, $"{this.Id} click failed: {ex}");
            }
        }

        public string? HoverText(int x, int y)
        {
            try
            {
                return this.hover?.Invoke(x, y);
            }
            catch
            {
                return null;
            }
        }
    }

    /// <summary>A row with its own text box (e.g. Find villager). Click it to type; the menu sends keys to the one that is active.</summary>
    internal sealed class TextInputOption : MenuOption
    {
        /// <summary>The text row that has the keyboard right now, if any.</summary>
        public static TextInputOption? Active;

        private readonly TextBox box;
        private readonly Action<string> changed;
        private readonly Action<string>? submit;
        private readonly Action? next;
        private string last;

        public string Placeholder { get; init; } = "Type here";
        /// <summary>For longer text than a name: the box then scrolls along with what's typed.</summary>
        public int MaxLength
        {
            init
            {
                string text = this.last;
                this.box.textLimit = value;
                this.box.limitWidth = false;
                this.box.Text = text;
            }
        }

        public TextInputOption(string id, string label, string initial, Action<string> changed, Action<string>? submit = null, Action? next = null) : base(id, label)
        {
            this.box = new TextBox(Game1.content.Load<Texture2D>("LooseSprites\\textBox"), null, Game1.smallFont, Game1.textColor)
            {
                textLimit = 24,
                Text = initial ?? "",
            };
            this.last = this.box.Text;
            this.changed = changed;
            this.submit = submit;
            this.next = next;
        }

        public override bool Favouritable => false;
        public bool IsActive => Active == this;

        private Rectangle Box => this.Centered(this.ControlX, Math.Max(120, this.ControlRight - this.ControlX), 48);

        protected override void DrawControl(SpriteBatch b, Point mouse, bool enabled)
        {
            var r = this.Box;
            this.box.X = r.X;
            this.box.Y = r.Y;
            this.box.Width = r.Width;
            this.box.Draw(b);
            if (string.IsNullOrEmpty(this.box.Text) && !this.box.Selected)
                Ui.TextMid(b, Ui.Fit(Tr.T(this.Placeholder), r.Width - 24), r, 16, Ui.Disabled);
        }

        public override void OnClick(int x, int y)
        {
            if (this.Enabled)
                this.Start();
        }

        public override bool QuickActivate()
        {
            return false;
        }

        public void Start()
        {
            if (Active != null && Active != this)
                Active.Stop();
            Active = this;
            this.box.Selected = true;
            Game1.playSound("smallSelect");
        }

        public void Stop()
        {
            if (Active == this)
                Active = null;
            this.box.Selected = false;
        }

        /// <summary>A key pressed while this row is typing. Letters go to the text box on their own.</summary>
        public void Key(Keys key)
        {
            switch (key)
            {
                case Keys.Escape:
                    this.Stop();
                    break;
                case Keys.Tab:
                    this.next?.Invoke();
                    break;
                case Keys.Enter:
                    this.Stop();
                    this.submit?.Invoke(this.box.Text ?? "");
                    break;
            }
        }

        /// <summary>Called every frame by the menu while this row is active.</summary>
        public void Update()
        {
            if (Game1.options.gamepadControls)
            {
                // the on-screen keyboard owns the input; when it closes, typing is over
                if (!this.box.Selected && Game1.textEntry == null)
                    this.Stop();
            }
            else if (!this.box.Selected || Game1.keyboardDispatcher.Subscriber != this.box)
            {
                // something in the game's click handling can drop the keyboard subscriber; take it back
                this.box.Selected = false;
                this.box.Selected = true;
            }
            string text = this.box.Text ?? "";
            if (text != this.last)
            {
                this.last = text;
                this.changed(text);
            }
        }

        public override Point FocusPoint => this.Box.Center;
    }

    /// <summary>A row of buttons.</summary>
    internal sealed class ActionsOption : MenuOption
    {
        public sealed record Act(Func<string> Text, Action Run, Func<bool>? Enabled = null, string Sound = "smallSelect");

        private readonly List<Act> actions;
        private readonly List<Rectangle> rects = new();
        private int focused;

        public ActionsOption(string id, string label, params Act[] actions) : base(id, label)
        {
            this.actions = new List<Act>(System.Linq.Enumerable.Where(actions, a => a != null)); // a builder may leave out an optional button with null
        }

        public static Act Do(string text, Action run, string sound = "smallSelect") => new(() => text, run, null, sound);

        private void Layout()
        {
            this.rects.Clear();
            const int gap = 8;
            int available = this.ControlRight - this.ControlX;
            var widths = new List<int>();
            foreach (var act in this.actions)
                widths.Add(act.Text() is { Length: > 0 } text ? Ui.ButtonWidth(text) : 0); // empty text hides the button
            int total = -gap;
            foreach (int w in widths)
                total += w + gap;
            if (total > available && widths.Count > 0)
            {
                // squeeze evenly; Ui.Button fits the text
                int each = Math.Max(48, (available - gap * (widths.Count - 1)) / widths.Count);
                for (int i = 0; i < widths.Count; i++)
                    widths[i] = each;
            }
            int x = this.ControlX;
            foreach (int w in widths)
            {
                if (w == 0)
                {
                    this.rects.Add(Rectangle.Empty);
                    continue;
                }
                this.rects.Add(this.Centered(x, w, 48));
                x += w + gap;
            }
        }

        protected override void DrawControl(SpriteBatch b, Point mouse, bool enabled)
        {
            this.Layout();
            for (int i = 0; i < this.actions.Count; i++)
            {
                if (this.rects[i].IsEmpty)
                    continue;
                bool on = enabled && (this.actions[i].Enabled?.Invoke() ?? true);
                Ui.Button(b, this.rects[i], this.actions[i].Text(), this.rects[i].Contains(mouse), on);
            }
        }

        public override void OnClick(int x, int y)
        {
            this.Layout();
            for (int i = 0; i < this.rects.Count; i++)
            {
                if (this.rects[i].Contains(x, y))
                {
                    this.Run(i);
                    return;
                }
            }
        }

        private void Run(int i)
        {
            var act = this.actions[i];
            if (!(act.Enabled?.Invoke() ?? true))
            {
                Game1.playSound("cancel");
                return;
            }
            this.focused = i;
            Game1.playSound(act.Sound);
            act.Run();
        }

        public override void OnAdjust(int direction)
        {
            this.focused = Math.Clamp(this.focused + direction, 0, this.actions.Count - 1);
            this.Layout();
            if (this.focused < this.rects.Count)
                Game1.setMousePosition(this.rects[this.focused].Center, true);
        }

        /// <summary>Book: whether left/right still has a button to move to in that direction (else the focus may go to the other page).</summary>
        public bool CanStep(int direction)
        {
            int next = this.focused + direction;
            return next >= 0 && next < this.actions.Count;
        }

        public override bool QuickActivate()
        {
            if (this.actions.Count != 1)
                return false;
            this.Run(0);
            return true;
        }

        public override Point FocusPoint
        {
            get
            {
                this.Layout();
                return this.rects.Count > 0 ? this.rects[Math.Min(this.focused, this.rects.Count - 1)].Center : base.FocusPoint;
            }
        }
    }

    /// <summary>Rebind a key: click, then press a key/button.</summary>
    internal sealed class KeybindOption : MenuOption
    {
        private readonly Func<string> current;
        public KeybindOption(string id, string label, Func<string> current, Action<SButton?> set) : base(id, label)
        {
            this.current = current;
            this.Set = set;
        }

        /// <summary>Apply a new button; null clears the binding (only when <see cref="AllowClear"/>).</summary>
        public Action<SButton?> Set { get; }
        public bool AllowClear { get; init; }
        public bool Capturing { get; set; }
        public Action? StartCapture { get; init; }
        public override bool Favouritable => false;

        private Rectangle Btn => this.Centered(this.ControlX, Math.Max(160, Ui.ButtonWidth(this.Text)), 48);
        private string Text => this.Capturing ? "Press a key..." : this.current();

        protected override void DrawControl(SpriteBatch b, Point mouse, bool enabled)
            => Ui.Button(b, this.Btn, this.Text, this.Btn.Contains(mouse), enabled, this.Capturing);

        public override void OnClick(int x, int y)
        {
            if (this.Btn.Contains(x, y))
            {
                Game1.playSound("bigSelect");
                this.StartCapture?.Invoke();
            }
        }

        public override Point FocusPoint => this.Btn.Center;
    }
}
