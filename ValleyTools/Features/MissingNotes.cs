using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>One note of the player's own list.</summary>
    internal sealed class PlayerNote
    {
        public string Text { get; set; } = "";
        public bool Done { get; set; }
        /// <summary>The clock time it reminds you at (900 = 9am), 0 for never.</summary>
        public int At { get; set; }
        /// <summary>Remind every day (and untick it each morning) instead of once.</summary>
        public bool Daily { get; set; }
        /// <summary>The last day it reminded, so it only does so once a day.</summary>
        public int Reminded { get; set; } = -1;
    }

    /// <summary>
    /// What Am I Missing: your own notes, with a tick and an optional reminder on the clock. Kept in SMAPI's data folder for each
    /// save and farmer, not in the save file, so a note is there at once and nothing is left behind in the save.
    /// </summary>
    internal static class MissingNotes
    {
        private const int MaxNotes = 40;
        private static readonly int[] Times = { 0, 700, 800, 900, 1000, 1100, 1200, 1300, 1400, 1500, 1600, 1700, 1800, 1900, 2000, 2100, 2200, 2300, 2400, 2500 };

        private static ModEntry Mod => ModEntry.Instance;
        private static List<PlayerNote> notes = new();
        private static string loadedFor = "";
        private static bool unreadable;
        private static string draft = "";

        private static string Key => $"notes-{Game1.uniqueIDForThisGame}-{Game1.player.UniqueMultiplayerID}";

        internal static List<PlayerNote> All
        {
            get
            {
                if (loadedFor == Key)
                    return notes;
                loadedFor = Key;
                unreadable = false;
                notes = new();
                draft = "";
                try
                {
                    notes = Mod.Helper.Data.ReadGlobalData<List<PlayerNote>>(Key) ?? new();
                    notes.RemoveAll(n => n == null);
                }
                catch (Exception ex)
                {
                    unreadable = true; // keep the file as it is
                    Mod.Monitor.Log($"Your notes for this save couldn't be read, so new ones aren't kept this time.\n{ex.Message}", LogLevel.Warn);
                }
                return notes;
            }
        }

        private static void Save()
        {
            if (unreadable)
                return;
            try
            {
                Mod.Helper.Data.WriteGlobalData(Key, notes.Count > 0 ? notes : null);
            }
            catch (Exception ex)
            {
                Mod.LogOnce("notes", $"Your notes couldn't be saved: {ex.Message}");
            }
        }

        private static void Change(Action change)
        {
            change();
            Save();
            Mod.RebuildMenu();
        }

        internal static void Add(string text)
        {
            text = text.Trim();
            if (text.Length == 0 || All.Count >= MaxNotes)
                return;
            draft = "";
            Game1.playSound("coin");
            Change(() => notes.Add(new PlayerNote { Text = text }));
        }

        /// <summary>Every daily note is open again in the morning.</summary>
        internal static void DayStarted()
        {
            bool any = false;
            foreach (var note in All.Where(n => n.Daily && n.Done))
            {
                note.Done = false;
                any = true;
            }
            if (any)
                Save();
        }

        /// <summary>Called when the clock moves: say which notes are due.</summary>
        internal static void TimeChanged()
        {
            int day = Game1.Date.TotalDays;
            bool any = false;
            foreach (var note in All)
            {
                if (note.Done || note.At == 0 || note.Reminded == day || Game1.timeOfDay < note.At)
                    continue;
                note.Reminded = day;
                if (!note.Daily)
                    note.At = 0;
                any = true;
                Game1.addHUDMessage(new HUDMessage($"{Tr.T("Note")}: {note.Text}") { noIcon = true, timeLeft = 8000f });
            }
            if (!any)
                return;
            Game1.playSound("questcomplete");
            Save();
        }

        internal static IEnumerable<MenuOption> Rows(bool showDone)
        {
            int open = All.Count(n => !n.Done);
            yield return new HeaderOption(All.Count == 0 ? "Your notes" : $"{Tr.T("Your notes")} ({open})");
            yield return new TextInputOption("missing.note.new", "New note", draft, t => draft = t, Add)
            {
                MaxLength = 80,
                Placeholder = "Type a note, then Enter",
                Description = "Write yourself a note or a thing to do and press Enter. Each note can be ticked off, and can remind you at a time of day, once or every day. Notes belong to this save.",
                Keywords = "note notes checklist todo reminder list alarm",
                Icon = "scroll",
            };
            foreach (var note in All.Where(n => showDone || !n.Done).OrderBy(n => n.Done).ToList())
            {
                var n = note;
                int index = notes.IndexOf(n);
                yield return new NoteRow($"missing.note.{index}", n,
                    () => Change(() => n.Done = !n.Done),
                    back => Change(() =>
                    {
                        n.At = Times[(Array.IndexOf(Times, n.At) + (back ? Times.Length - 1 : 1)) % Times.Length];
                        n.Reminded = -1;
                    }),
                    () => Change(() => n.Daily = !n.Daily),
                    () => Change(() => notes.Remove(n)));
            }
        }
    }

    /// <summary>One note: a box to tick, the text on up to two lines, and three small buttons (reminder time, every day, delete).</summary>
    internal sealed class NoteRow : MenuOption
    {
        private const int Size = 40;
        private readonly PlayerNote note;
        private readonly Action tick, daily, delete;
        private readonly Action<bool> time;

        public NoteRow(string id, PlayerNote note, Action tick, Action<bool> time, Action daily, Action delete) : base(id, note.Text)
        {
            (this.note, this.tick, this.time, this.daily, this.delete) = (note, tick, time, daily, delete);
            this.Keywords = "note checklist todo reminder";
            this.Description = $"{note.Text}\n{Tr.T("Tick the box when it's done. The clock picks when it reminds you: an hour later with each click, an hour earlier with Shift. The calendar makes it a daily note, open again each morning. The bin deletes it.")}";
        }

        public override int Height => 84;
        public override bool Favouritable => false;

        private Rectangle Box => new(this.Bounds.X + 20, this.Bounds.Center.Y - 18, 36, 36);
        private Rectangle Button(int fromRight) => new(this.ControlRight - (fromRight + 1) * Size - fromRight * 6, this.Bounds.Center.Y - Size / 2, Size, Size);

        protected override void DrawLabel(SpriteBatch b, bool enabled)
        {
            int left = this.Bounds.X + LabelX, width = Math.Max(60, this.Button(2).X - 12 - left);
            var font = Game1.smallFont;
            string[] lines = Game1.parseText(this.note.Text, font, width).Replace("\r", "").Split('\n');
            string when = this.note.At == 0 ? this.note.Daily ? Tr.T("Every day") : "" : Game1.getTimeOfDayString(this.note.At) + (this.note.Daily ? ", " + Tr.T("every day") : "");
            var shown = lines.Take(when.Length > 0 ? 1 : 2).ToList();
            if (lines.Length > shown.Count)
                shown[^1] = Ui.Fit(shown[^1] + " " + lines[shown.Count], width);
            if (when.Length > 0)
                shown.Add(when);
            int y = this.Bounds.Center.Y - shown.Count * 15;
            for (int i = 0; i < shown.Count; i++, y += 30)
                Utility.drawTextWithShadow(b, shown[i], font, new Vector2(left, y), this.note.Done || when.Length > 0 && i == shown.Count - 1 ? Ui.Disabled : Game1.textColor);
        }

        protected override void DrawControl(SpriteBatch b, Point mouse, bool enabled)
        {
            // the game's own check box
            b.Draw(Game1.mouseCursors, this.Box, new Rectangle(this.note.Done ? 236 : 227, 425, 9, 9), Color.White);
            void Icon(int n, string icon, bool lit)
            {
                var r = this.Button(n);
                bool over = r.Contains(mouse);
                int size = over ? Size : Size - 6;
                Ui.IconAt(b, icon, r.Center.X - size / 2, r.Center.Y - size / 2, size, lit || over ? null : Color.White * 0.4f);
            }
            Icon(2, "time", this.note.At > 0);
            Icon(1, "calendar", this.note.Daily);
            Icon(0, "trashcan", true);
        }

        public override void OnClick(int x, int y)
        {
            if (this.Button(0).Contains(x, y))
            {
                Game1.playSound("trashcan");
                this.delete();
                return;
            }
            bool clock = this.Button(2).Contains(x, y);
            if (!clock && !this.Button(1).Contains(x, y) && x > this.Button(2).X)
                return; // between the buttons
            Game1.playSound("drumkit6");
            if (clock)
                this.time(Game1.oldKBState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.LeftShift) || Game1.oldKBState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.RightShift));
            else if (this.Button(1).Contains(x, y))
                this.daily();
            else
                this.tick();
        }

        public override Point FocusPoint => this.Box.Center;
    }
}
