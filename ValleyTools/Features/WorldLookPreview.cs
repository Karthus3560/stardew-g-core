using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>World Look page: every tree side by side, the way it looks now. Click one for its next look.</summary>
    internal sealed partial class WorldLookModule
    {
        internal sealed class TreePreview : IPreviewPanel
        {
            private const int TreeW = 48, TreeH = 96, ButtonHeight = 48;
            private static readonly string[] Seasons = { "spring", "summer", "fall", "winter" };
            private static readonly string[] SeasonNames = { "Spring", "Summer", "Fall", "Winter" };
            private static readonly Color[] Ground = { new(116, 176, 92), new(98, 162, 78), new(196, 152, 84), new(214, 226, 238) };

            private readonly List<(Rectangle Bounds, int Kind)> trees = new();
            private Rectangle seasonButton;
            /// <summary>The season shown, or null for the one it is here.</summary>
            private int? season;

            public int ClassicWidth => 560;

            private int Season => this.season ?? (Context.IsWorldReady && Game1.currentLocation != null ? (int)Game1.currentLocation.GetSeason() : 0);

            public void Update() => Refresh(); // the game's own update may be paused behind the menu

            public void Draw(SpriteBatch b, Rectangle area, Point mouse)
            {
                bool book = ToolsMenu.BookTheme;
                if (!book)
                    Ui.Panel(b, area);
                int pad = book ? 4 : 16;
                var inner = new Rectangle(area.X + pad, area.Y + pad, area.Width - pad * 2, area.Height - pad * 2);
                this.trees.Clear();
                this.seasonButton = Rectangle.Empty;
                if (inner.Width < TreeW * 2 || inner.Height < TreeH + ButtonHeight)
                    return;

                string season = SeasonNames[this.Season];
                int width = Math.Min(inner.Width, Ui.ButtonWidth(season));
                this.seasonButton = new Rectangle(inner.Right - width, inner.Bottom - ButtonHeight, width, ButtonHeight);
                Ui.Button(b, this.seasonButton, season, this.seasonButton.Contains(mouse));
                Ui.TextMid(b, Ui.Fit("Click a tree to change it.", inner.Width - width - 16), new Rectangle(inner.X, this.seasonButton.Y, inner.Width - width, ButtonHeight), 4, Ui.Disabled);

                var field = new Rectangle(inner.X, inner.Y, inner.Width, inner.Height - ButtonHeight - 8);
                Ui.Fill(b, field, new Color(92, 50, 22));
                field.Inflate(-4, -4);
                Ui.Fill(b, field, Ground[this.Season]);

                // the biggest whole-number size that fits, with as few rows as it takes
                int columns = 5, scale = 1;
                for (int c = 4; c <= Kinds.Length; c++)
                {
                    int lines = (Kinds.Length + c - 1) / c;
                    int s = Math.Min(field.Width / (c * (TreeW + 2)), field.Height / (lines * (TreeH + 2)));
                    if (s > scale || c == 4)
                        (columns, scale) = (c, Math.Max(1, s));
                }
                int rows = (Kinds.Length + columns - 1) / columns;
                for (int i = 0; i < Kinds.Length; i++)
                {
                    int row = i / columns, inRow = Math.Min(columns, Kinds.Length - row * columns);
                    int cx = field.X + (int)((i % columns + 0.5f) * field.Width / inRow), bottom = field.Y + (row + 1) * field.Height / rows - 4;
                    var box = new Rectangle(cx - TreeW * scale / 2, bottom - TreeH * scale, TreeW * scale, TreeH * scale);
                    if (box.Contains(mouse))
                        Ui.Fill(b, box, Color.White * 0.3f);
                    this.trees.Add((box, i));
                    this.DrawTree(b, i, box, scale);
                }
            }

            private void DrawTree(SpriteBatch b, int kind, Rectangle box, int scale)
            {
                var what = Kinds[kind];
                int theme = picks[kind], frame = theme != 0 && moving ? TreeArt.Frame(theme, kind, new Vector2(kind, 0)) : TreeArt.Still;
                void Part(Texture2D texture, Rectangle source, int x, int y)
                    => b.Draw(texture, new Vector2(box.X + x * scale, box.Y + y * scale), source, Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
                try
                {
                    if (what.Row >= 0)
                    {
                        var sheet = (theme == 0 ? null : TreeArt.Fruit(picks, frame)) ?? Game1.content.Load<Texture2D>("TileSheets\\fruitTrees");
                        Part(sheet, new Rectangle(384, what.Row * 80 + 48, 48, 32), 0, 64);
                        Part(sheet, new Rectangle(192 + this.Season * 48, what.Row * 80, 48, 80), 0, 16);
                        return;
                    }
                    string season = what.Key == "pine" && this.Season == 1 ? "spring" : Seasons[this.Season]; // pines look the same in summer
                    string name = what.Key == "mystic" ? "TerrainFeatures\\mystic_tree" : $"TerrainFeatures\\tree{what.GameId}_{season}";
                    var look = (theme == 0 ? null : TreeArt.Wild(theme, name, frame)?.Value) ?? Game1.content.Load<Texture2D>(name);
                    Part(look, new Rectangle(32, 96, 16, 32), 16, 64);
                    Part(look, new Rectangle(0, 0, 48, 96), 0, 0);
                }
                catch (Exception ex)
                {
                    ModEntry.Instance.Monitor.LogOnce($"World Look: the {what.Key} tree's picture couldn't be drawn:\n{ex}", LogLevel.Warn);
                }
            }

            private int TreeAt(int x, int y)
            {
                foreach (var (bounds, kind) in this.trees)
                    if (bounds.Contains(x, y))
                        return kind;
                return -1;
            }

            private void Step(int kind, int by)
            {
                if (!instance.Works())
                    return;
                Set(KeyOf(Kinds[kind]), (PickOf(Kinds[kind]) + by + Themes.Length) % Themes.Length);
                Game1.playSound("drumkit6");
            }

            public string? Click(int x, int y, Rectangle area)
            {
                if (this.seasonButton.Contains(x, y))
                {
                    this.season = (this.Season + 1) % 4;
                    Game1.playSound("smallSelect");
                }
                else if (this.TreeAt(x, y) is >= 0 and int kind)
                    Step(kind, 1);
                return null;
            }

            /// <summary>The wheel over a tree goes through its looks.</summary>
            public bool Scroll(int direction)
            {
                int kind = this.TreeAt(Game1.getMouseX(true), Game1.getMouseY(true));
                if (kind < 0)
                    return false;
                Step(kind, direction > 0 ? -1 : 1);
                return true;
            }

            public string? HoverText(int x, int y)
            {
                if (this.seasonButton.Contains(x, y))
                    return Tr.T("See the trees in another season.");
                return this.TreeAt(x, y) is >= 0 and int kind ? $"{Tr.T(Kinds[kind].Label)}: {Tr.T(Themes[picks[kind]])}" : null;
            }

            public void Dispose() { }
        }
    }
}
