using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.TerrainFeatures;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Starter farm: a pop-up map of the current place where you pick the spot for the layout.</summary>
    internal sealed partial class JunimosModule
    {
        private void OpenPlanMap()
        {
            var location = Game1.player?.currentLocation;
            if (!Context.IsWorldReady || !Context.IsMainPlayer || location == null)
                return;
            if (!Farmable(location))
            {
                Game1.showRedMessage(Tr.T("Only on the farm (or other places where crops grow)."));
                return;
            }
            try
            {
                Game1.activeClickableMenu = new PlanMapMenu(this, location);
            }
            catch (Exception ex)
            {
                ModEntry.Instance.LogOnce("planmap", $"Couldn't open the planner map: {ex.Message}");
                Game1.showRedMessage(Tr.T("Couldn't draw this map."));
            }
        }

        private sealed class PlanMapMenu : IClickableMenu
        {
            private readonly JunimosModule module;
            private readonly GameLocation location;
            private readonly RenderTarget2D? image;
            private readonly float imageCell;
            private readonly int tilesWide, tilesHigh;
            private readonly List<(Rectangle Tiles, Color Color)> marks = new();

            private Rectangle mapBox, startButton, saveButton, aroundButton, backButton;
            private float zoom = 1f;
            private Vector2 view; // tile at the centre of the map box
            private Point? hover;
            private Point? picked;
            private FarmPlan? hoverPlan, pickedPlan;
            private Point hoverPlanAt = new(-1, -1);
            private int hoverPlanTick;
            private Point lastMouse;
            private bool panning;

            public PlanMapMenu(JunimosModule module, GameLocation location)
            {
                this.module = module;
                this.location = location;
                this.image = MapImage.Render(location, 4096, 4096, out this.imageCell, out this.tilesWide, out this.tilesHigh);
                if (module.HasPick(location))
                    this.picked = module.pickTile;
                var focus = this.picked ?? Game1.player.TilePoint;
                this.view = new Vector2(focus.X + 0.5f, focus.Y + 0.5f);
                this.pickedPlan = this.picked is { } p ? module.BuildPlan(location, p) : null;
                this.CollectMarks();
                this.Layout();
                this.zoom = 1f;
                this.ClampView();
            }

            /// <summary>Buildings, trees, stones and other things, as small marks on the map (read once).</summary>
            private void CollectMarks()
            {
                foreach (var building in this.location.buildings)
                    this.marks.Add((new Rectangle(building.tileX.Value, building.tileY.Value, building.tilesWide.Value, building.tilesHigh.Value), new Color(90, 50, 30) * 0.75f));
                foreach (var clump in this.location.resourceClumps)
                    this.marks.Add((new Rectangle((int)clump.Tile.X, (int)clump.Tile.Y, clump.width.Value, clump.height.Value), new Color(120, 90, 60) * 0.8f));
                foreach (var pair in this.location.terrainFeatures.Pairs)
                {
                    if (pair.Value is Tree or FruitTree)
                        this.marks.Add((new Rectangle((int)pair.Key.X, (int)pair.Key.Y, 1, 1), new Color(30, 110, 40) * 0.85f));
                }
                foreach (var pair in this.location.objects.Pairs)
                {
                    var obj = pair.Value;
                    var color = obj.IsWeeds() ? new Color(80, 160, 60) : obj.IsBreakableStone() ? new Color(140, 140, 140) : obj.IsTwig() ? new Color(150, 110, 60) : new Color(240, 220, 120);
                    this.marks.Add((new Rectangle((int)pair.Key.X, (int)pair.Key.Y, 1, 1), color * 0.8f));
                }
            }

            private void Layout()
            {
                var ui = Game1.uiViewport;
                int w = Math.Min(ui.Width - 64, 1500), h = ui.Height - 64;
                this.xPositionOnScreen = (ui.Width - w) / 2;
                this.yPositionOnScreen = (ui.Height - h) / 2;
                this.width = w;
                this.height = h;
                this.mapBox = new Rectangle(this.xPositionOnScreen + 32, this.yPositionOnScreen + 84, w - 64, h - 84 - 150);
                int by = this.yPositionOnScreen + h - 76;
                int x = this.xPositionOnScreen + 32;
                Rectangle Next(string text)
                {
                    var r = new Rectangle(x, by, Ui.ButtonWidth(text) + 16, 52);
                    x = r.Right + 12;
                    return r;
                }
                this.startButton = Next("Start here");
                this.saveButton = Next("Keep this spot");
                this.aroundButton = Next("Use where I stand");
                this.backButton = new Rectangle(this.xPositionOnScreen + w - 32 - (Ui.ButtonWidth("Back") + 16), by, Ui.ButtonWidth("Back") + 16, 52);
            }

            public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
            {
                base.gameWindowSizeChanged(oldBounds, newBounds);
                this.Layout();
                this.ClampView();
            }

            /// <summary>Screen pixels per tile.</summary>
            private float Ppt => Math.Min(this.mapBox.Width / (float)this.tilesWide, this.mapBox.Height / (float)this.tilesHigh) * this.zoom;

            private Vector2 ToScreen(float tx, float ty)
                => new(this.mapBox.Center.X + (tx - this.view.X) * this.Ppt, this.mapBox.Center.Y + (ty - this.view.Y) * this.Ppt);

            private Point? TileAt(int x, int y)
            {
                if (!this.mapBox.Contains(x, y))
                    return null;
                float tx = this.view.X + (x - this.mapBox.Center.X) / this.Ppt, ty = this.view.Y + (y - this.mapBox.Center.Y) / this.Ppt;
                var t = new Point((int)Math.Floor(tx), (int)Math.Floor(ty));
                return t.X >= 0 && t.Y >= 0 && t.X < this.tilesWide && t.Y < this.tilesHigh ? t : null;
            }

            private void ClampView()
            {
                float halfW = this.mapBox.Width / 2f / this.Ppt, halfH = this.mapBox.Height / 2f / this.Ppt;
                this.view.X = this.tilesWide <= halfW * 2 ? this.tilesWide / 2f : Math.Clamp(this.view.X, halfW, this.tilesWide - halfW);
                this.view.Y = this.tilesHigh <= halfH * 2 ? this.tilesHigh / 2f : Math.Clamp(this.view.Y, halfH, this.tilesHigh - halfH);
            }

            /************ input ************/

            public override void receiveScrollWheelAction(int direction)
            {
                int mx = Game1.getMouseX(), my = Game1.getMouseY();
                var before = this.TileAtF(mx, my);
                this.zoom = Math.Clamp(this.zoom * (direction > 0 ? 1.25f : 0.8f), 1f, 8f);
                if (before is { } b && this.mapBox.Contains(mx, my))
                {
                    // keep the tile under the cursor in place
                    this.view = new Vector2(b.X - (mx - this.mapBox.Center.X) / this.Ppt, b.Y - (my - this.mapBox.Center.Y) / this.Ppt);
                }
                this.ClampView();
                Game1.playSound("shiny4");
            }

            private Vector2? TileAtF(int x, int y)
                => this.mapBox.Contains(x, y) ? new Vector2(this.view.X + (x - this.mapBox.Center.X) / this.Ppt, this.view.Y + (y - this.mapBox.Center.Y) / this.Ppt) : null;

            public override void receiveLeftClick(int x, int y, bool playSound = true)
            {
                if (this.TileAt(x, y) is { } tile)
                {
                    this.picked = tile;
                    this.pickedPlan = this.module.BuildPlan(this.location, tile);
                    Game1.playSound("smallSelect");
                    return;
                }
                if (this.startButton.Contains(x, y) && this.picked != null)
                {
                    this.Keep();
                    Game1.playSound("bigSelect");
                    this.exitThisMenu(playSound: false);
                    this.module.StartPlan();
                }
                else if (this.saveButton.Contains(x, y) && this.picked != null)
                {
                    this.Keep();
                    Game1.playSound("smallSelect");
                    this.Back();
                }
                else if (this.aroundButton.Contains(x, y))
                {
                    this.module.pickLocation = null;
                    this.module.previewDirty = true;
                    Game1.playSound("smallSelect");
                    this.Back();
                }
                else if (this.backButton.Contains(x, y))
                {
                    Game1.playSound("bigDeSelect");
                    this.Back();
                }
            }

            public override void receiveRightClick(int x, int y, bool playSound = true)
            {
                this.panning = this.mapBox.Contains(x, y);
                this.lastMouse = new Point(x, y);
            }

            public override void receiveKeyPress(Keys key)
            {
                if (key == Keys.Escape || Game1.options.doesInputListContain(Game1.options.menuButton, key) && key != Keys.E)
                {
                    Game1.playSound("bigDeSelect");
                    this.Back();
                    return;
                }
                float step = 4f / this.zoom;
                switch (key)
                {
                    case Keys.Left or Keys.A: this.view.X -= step; break;
                    case Keys.Right or Keys.D: this.view.X += step; break;
                    case Keys.Up or Keys.W: this.view.Y -= step; break;
                    case Keys.Down or Keys.S: this.view.Y += step; break;
                    case Keys.OemPlus or Keys.Add: this.zoom = Math.Min(8f, this.zoom * 1.25f); break;
                    case Keys.OemMinus or Keys.Subtract: this.zoom = Math.Max(1f, this.zoom * 0.8f); break;
                    default: return;
                }
                this.ClampView();
            }

            public override void update(GameTime time)
            {
                base.update(time);
                int mx = Game1.getMouseX(), my = Game1.getMouseY();
                if (this.panning)
                {
                    if (Game1.input.GetMouseState().RightButton == ButtonState.Pressed)
                    {
                        this.view -= new Vector2(mx - this.lastMouse.X, my - this.lastMouse.Y) / this.Ppt;
                        this.ClampView();
                    }
                    else
                        this.panning = false;
                }
                this.lastMouse = new Point(mx, my);

                this.hover = this.panning ? null : this.TileAt(mx, my);
                if (this.hover is { } h && h != this.hoverPlanAt && Game1.ticks - this.hoverPlanTick >= 4)
                {
                    this.hoverPlanAt = h;
                    this.hoverPlanTick = Game1.ticks;
                    this.hoverPlan = this.module.BuildPlan(this.location, h);
                }
            }

            private void Keep()
            {
                if (this.picked is not { } p)
                    return;
                this.module.pickLocation = this.location.NameOrUniqueName;
                this.module.pickGame = Game1.uniqueIDForThisGame;
                this.module.pickTile = p;
                this.module.previewDirty = true;
            }

            private void Back()
            {
                this.exitThisMenu(playSound: false);
                ModEntry.Instance.OpenMenuAt(this.module.Id);
            }

            protected override void cleanupBeforeExit()
            {
                this.image?.Dispose();
                base.cleanupBeforeExit();
            }

            /************ drawing ************/

            private void FillTiles(SpriteBatch b, Rectangle tiles, Color color, int inset = 0)
            {
                var a = this.ToScreen(tiles.X, tiles.Y);
                var z = this.ToScreen(tiles.Right, tiles.Bottom);
                var r = new Rectangle((int)a.X + inset, (int)a.Y + inset, Math.Max(1, (int)z.X - (int)a.X - inset * 2), Math.Max(1, (int)z.Y - (int)a.Y - inset * 2));
                r = Rectangle.Intersect(r, this.mapBox);
                if (r.Width > 0 && r.Height > 0)
                    b.Draw(Game1.staminaRect, r, color);
            }

            private void Outline(SpriteBatch b, Rectangle tiles, Color color)
            {
                var a = this.ToScreen(tiles.X, tiles.Y);
                var z = this.ToScreen(tiles.Right, tiles.Bottom);
                var r = new Rectangle((int)a.X, (int)a.Y, (int)z.X - (int)a.X, (int)z.Y - (int)a.Y);
                const int t = 3;
                foreach (var edge in new[] { new Rectangle(r.X, r.Y, r.Width, t), new Rectangle(r.X, r.Bottom - t, r.Width, t), new Rectangle(r.X, r.Y, t, r.Height), new Rectangle(r.Right - t, r.Y, t, r.Height) })
                {
                    var c = Rectangle.Intersect(edge, this.mapBox);
                    if (c.Width > 0 && c.Height > 0)
                        b.Draw(Game1.staminaRect, c, color);
                }
            }

            private void DrawPlanCells(SpriteBatch b, FarmPlan p, float alpha)
            {
                if (p.Problem != null)
                    return;
                int inset = this.Ppt >= 12 ? 1 : 0;
                foreach (var cell in p.Cells)
                {
                    var tile = new Rectangle((int)cell.Tile.X, (int)cell.Tile.Y, 1, 1);
                    if (cell.Blocked)
                    {
                        this.FillTiles(b, tile, BlockedColor * (0.7f * alpha), inset);
                        continue;
                    }
                    var color = cell.Kind switch
                    {
                        CellKind.Bed => BedColor,
                        CellKind.Sprinkler => SprinklerColor,
                        CellKind.Path => PathColor,
                        CellKind.Hut => HutColor,
                        CellKind.Scarecrow => ScarecrowColor,
                        _ => FreeColor,
                    };
                    this.FillTiles(b, tile, color * ((cell.Kind == CellKind.Free ? 0.35f : 0.7f) * alpha), inset);
                }
                this.Outline(b, p.Area, new Color(255, 222, 130) * alpha);
            }

            public override void draw(SpriteBatch b)
            {
                b.Draw(Game1.fadeToBlackRect, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black * 0.6f);
                Ui.Panel(b, new Rectangle(this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height));
                string layout = this.module.ChosenLayout()?.Name ?? "Auto layout";
                string title = Tr.F($"Pick the starter farm spot: {this.location.DisplayName ?? this.location.NameOrUniqueName} ({layout})");
                Utility.drawTextWithShadow(b, Ui.Fit(title, this.width - 64, Game1.dialogueFont, 0.8f), Game1.dialogueFont,
                    new Vector2(this.xPositionOnScreen + 32, this.yPositionOnScreen + 28), Game1.textColor, 0.8f);

                Ui.Fill(b, this.mapBox, new Color(40, 25, 15));
                if (this.image != null)
                {
                    // the visible part of the map image
                    var tl = this.TileAtF(this.mapBox.Left, this.mapBox.Top) ?? Vector2.Zero;
                    float x0 = Math.Max(0, tl.X), y0 = Math.Max(0, tl.Y);
                    float x1 = Math.Min(this.tilesWide, this.view.X + this.mapBox.Width / 2f / this.Ppt);
                    float y1 = Math.Min(this.tilesHigh, this.view.Y + this.mapBox.Height / 2f / this.Ppt);
                    if (x1 > x0 && y1 > y0)
                    {
                        var src = new Rectangle((int)(x0 * this.imageCell), (int)(y0 * this.imageCell), Math.Max(1, (int)((x1 - x0) * this.imageCell)), Math.Max(1, (int)((y1 - y0) * this.imageCell)));
                        var a = this.ToScreen(src.X / this.imageCell, src.Y / this.imageCell);
                        var z = this.ToScreen(src.Right / this.imageCell, src.Bottom / this.imageCell);
                        b.Draw(this.image, new Rectangle((int)a.X, (int)a.Y, (int)z.X - (int)a.X, (int)z.Y - (int)a.Y), src, Color.White);
                    }
                }
                foreach (var (tiles, color) in this.marks)
                    this.FillTiles(b, tiles, color, tiles.Width == 1 && this.Ppt >= 8 ? (int)(this.Ppt / 4) : 0);

                // you
                var me = Game1.player.Tile;
                if (Game1.player.currentLocation == this.location)
                {
                    var pos = this.ToScreen(me.X + 0.5f, me.Y + 0.5f);
                    if (this.mapBox.Contains((int)pos.X, (int)pos.Y))
                    {
                        int r = Math.Max(5, (int)(this.Ppt / 2));
                        Ui.Fill(b, new Rectangle((int)pos.X - r - 2, (int)pos.Y - r - 2, r * 2 + 4, r * 2 + 4), Color.White);
                        Ui.Fill(b, new Rectangle((int)pos.X - r, (int)pos.Y - r, r * 2, r * 2), new Color(220, 40, 40));
                    }
                }

                if (this.pickedPlan != null)
                    this.DrawPlanCells(b, this.pickedPlan, 1f);
                if (this.hover != null && this.hoverPlan != null && this.hoverPlanAt != this.picked)
                    this.DrawPlanCells(b, this.hoverPlan, 0.6f);

                // info lines
                int infoY = this.mapBox.Bottom + 10;
                var show = this.hover != null ? this.hoverPlan : this.pickedPlan;
                string line1 = show == null
                    ? "Hover the map to see the layout there; click to pick the spot."
                    : show.Problem ?? Summary(show);
                Ui.Text(b, Ui.Fit(line1, this.mapBox.Width), this.mapBox.X, infoY, show?.Problem != null ? Color.DarkRed : null);
                Ui.Text(b, Ui.Fit("Click: pick the spot.  Mouse wheel or +/-: zoom.  Right-drag or arrow keys: move.  Red: skipped tiles. "
                                  + "Brown beds, blue sprinklers, grey paths, purple hut, yellow scarecrows.", this.mapBox.Width), this.mapBox.X, infoY + 30, Ui.Disabled);

                int mx = Game1.getMouseX(), my = Game1.getMouseY();
                bool canUse = this.picked != null && this.pickedPlan?.Problem == null;
                Ui.Button(b, this.startButton, "Start here", this.startButton.Contains(mx, my), canUse);
                Ui.Button(b, this.saveButton, "Keep this spot", this.saveButton.Contains(mx, my), canUse);
                Ui.Button(b, this.aroundButton, "Use where I stand", this.aroundButton.Contains(mx, my));
                Ui.Button(b, this.backButton, "Back", this.backButton.Contains(mx, my));
                this.drawMouse(b);
            }

            private static string Summary(FarmPlan p)
            {
                string text = Tr.F($"{p.Layout}: {p.Beds} beds, {p.Sprinklers} sprinklers");
                if (p.Scarecrows > 0)
                    text += Tr.F($", {p.Scarecrows} scarecrows");
                if (p.HutJob != null)
                    text += ", Junimo Hut";
                else if (p.HutNote != null)
                    text += $" ({Tr.T(p.HutNote)})";
                if (p.BlockedCount > 0)
                    text += Tr.F($", {p.BlockedCount} tiles skipped");
                return text + ".";
            }
        }
    }
}
