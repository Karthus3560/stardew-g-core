using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Starter farm layouts drawn as text grids: the built-in ones, and your own from the mod's layouts folder.
    /// Legend: . crop bed, I iridium sprinkler, N iridium sprinkler with a pressure nozzle, Q quality sprinkler, B basic sprinkler,
    /// # path, H Junimo Hut, C scarecrow, _ cleared and left empty, space or - left alone.</summary>
    internal sealed partial class JunimosModule
    {
        private const string PlanLayoutKey = "junimos.plan.layout";
        private const string ScarecrowId = "(BC)8";
        private const string NozzleId = "(O)915";

        private sealed class PlanLayout
        {
            public string Name = "";
            public string About = "";
            public string[] Rows = Array.Empty<string>();
            public bool Custom;
            public int Width => this.Rows.Length == 0 ? 0 : this.Rows.Max(r => r.Length);
            public int Height => this.Rows.Length;
            public char At(int x, int y) => y >= 0 && y < this.Rows.Length && x >= 0 && x < this.Rows[y].Length ? this.Rows[y][x] : ' ';
        }

        private static List<PlanLayout>? builtInLayouts;
        private List<PlanLayout> layouts = new();
        private int layoutsTick = -100000;

        /// <summary>Index 0 is "Auto" (the original planner, no template); 1.. are the templates.</summary>
        private List<PlanLayout> Layouts()
        {
            if (Game1.ticks - this.layoutsTick > 600 || Game1.ticks < this.layoutsTick || this.layouts.Count == 0)
            {
                this.layoutsTick = Game1.ticks;
                builtInLayouts ??= MakeBuiltIns();
                this.layouts = builtInLayouts.Concat(LoadCustomLayouts()).ToList();
            }
            return this.layouts;
        }

        private string[] LayoutNames() => new[] { "Auto (best sprinkler I have)" }.Concat(this.Layouts().Select(l => l.Name)).ToArray();

        /// <summary>The chosen template, or null for Auto.</summary>
        private PlanLayout? ChosenLayout()
        {
            int i = Val(PlanLayoutKey);
            var list = this.Layouts();
            return i >= 1 && i <= list.Count ? list[i - 1] : null;
        }

        /************ built-in layouts ************/

        private static List<PlanLayout> MakeBuiltIns() => new()
        {
            new PlanLayout
            {
                Name = "Hut square, iridium (17x17)",
                About = "3 x 3 blocks of 5 x 5 with an iridium sprinkler in each, one-tile paths, the hut and 4 scarecrows in the middle block. 192 crops, all in the hut's reach.",
                Rows = SquareGrid(5, 3, 'I'),
            },
            new PlanLayout
            {
                Name = "Hut cross, iridium + nozzle (17x17)",
                About = "4 corner blocks of 7 x 7 (iridium sprinkler with a pressure nozzle), a 3-wide path cross with the hut in the middle and 4 scarecrows on the cross. 192 crops.",
                Rows = Cross(),
            },
            new PlanLayout
            {
                Name = "Big square, iridium + nozzle (23x23)",
                About = "3 x 3 blocks of 7 x 7 (iridium sprinkler with a pressure nozzle), the hut in the middle block. 384 crops; the outer edge is past the hut's reach and the far corners past the scarecrows.",
                Rows = SquareGrid(7, 3, 'N'),
            },
            new PlanLayout
            {
                Name = "Hut square, quality (19x19)",
                About = "5 x 5 blocks of 3 x 3 with a quality sprinkler in each, paths between them, the hut in the middle block and scarecrows on 4 path crossings. 192 crops.",
                Rows = SquareGrid(3, 5, 'Q', crossingScarecrows: true),
            },
            new PlanLayout
            {
                Name = "Hut lattice, basic (17x17)",
                About = "Basic sprinklers in a diamond pattern so every bed touches one, no paths, the hut and 4 scarecrows in the middle. For early game.",
                Rows = BasicLattice(),
            },
        };

        private static string[] ToRows(char[,] g)
        {
            int w = g.GetLength(0), h = g.GetLength(1);
            var rows = new string[h];
            for (int y = 0; y < h; y++)
            {
                var line = new char[w];
                for (int x = 0; x < w; x++)
                    line[x] = g[x, y];
                rows[y] = new string(line);
            }
            return rows;
        }

        /// <summary>The middle block: floor (path) all round, the 3 x 2 hut centred with a path tile in front of its door,
        /// scarecrows in the corners when there's room.</summary>
        private static void HutBlock(char[,] g, int ox, int oy, int cell)
        {
            for (int y = 0; y < cell; y++)
                for (int x = 0; x < cell; x++)
                    g[ox + x, oy + y] = '#';
            int hx = ox + (cell - 3) / 2, hy = oy + Math.Max(0, (cell - 3) / 2);
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 3; x++)
                    g[hx + x, hy + y] = 'H';
            if (cell >= 5)
            {
                g[ox, oy] = g[ox + cell - 1, oy] = g[ox, oy + cell - 1] = g[ox + cell - 1, oy + cell - 1] = 'C';
            }
        }

        private static string[] SquareGrid(int cell, int n, char sprinkler, bool crossingScarecrows = false)
        {
            int period = cell + 1, size = n * cell + (n - 1);
            var g = new char[size, size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int bx = x % period, by = y % period;
                    g[x, y] = bx == cell || by == cell ? '#' : bx == cell / 2 && by == cell / 2 ? sprinkler : '.';
                }
            }
            int mid = n / 2 * period;
            HutBlock(g, mid, mid, cell);
            if (crossingScarecrows)
            {
                int a = cell, b = size - 1 - cell;
                g[a, a] = g[b, a] = g[a, b] = g[b, b] = 'C';
            }
            return ToRows(g);
        }

        private static string[] Cross()
        {
            const int size = 17;
            var g = new char[size, size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    g[x, y] = x is >= 7 and <= 9 || y is >= 7 and <= 9 ? '#' : '.';
            foreach (int s in new[] { 3, 13 })
                foreach (int t in new[] { 3, 13 })
                    g[s, t] = 'N';
            for (int y = 7; y <= 8; y++)
                for (int x = 7; x <= 9; x++)
                    g[x, y] = 'H';
            g[8, 3] = g[8, 13] = g[3, 8] = g[13, 8] = 'C';
            return ToRows(g);
        }

        private static string[] BasicLattice()
        {
            const int size = 17;
            var g = new char[size, size];
            static bool Middle(int x, int y) => x is >= 6 and <= 10 && y is >= 6 and <= 10;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    g[x, y] = !Middle(x, y) && (x + 2 * y) % 5 == 0 ? 'B' : '_';
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (g[x, y] != '_' || Middle(x, y))
                        continue;
                    bool wet = (x > 0 && g[x - 1, y] == 'B') || (x < size - 1 && g[x + 1, y] == 'B')
                               || (y > 0 && g[x, y - 1] == 'B') || (y < size - 1 && g[x, y + 1] == 'B');
                    if (wet)
                        g[x, y] = '.';
                }
            }
            HutBlock(g, 6, 6, 5);
            return ToRows(g);
        }

        /************ your own layouts ************/

        private const string LayoutChars = ".INQB#HC_ -";

        /// <summary>Text files in the mod's layouts folder: optional "name:" and "about:" lines, "//" comments, then the grid.</summary>
        private static IEnumerable<PlanLayout> LoadCustomLayouts()
        {
            string dir = Path.Combine(ModEntry.Instance.Helper.DirectoryPath, "layouts");
            if (!Directory.Exists(dir))
                yield break;
            foreach (string file in Directory.GetFiles(dir, "*.txt").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                PlanLayout? layout = null;
                try
                {
                    var rows = new List<string>();
                    string name = Path.GetFileNameWithoutExtension(file), about = "";
                    foreach (string raw in File.ReadAllLines(file))
                    {
                        string line = raw.TrimEnd();
                        string trimmed = line.TrimStart();
                        if (trimmed.StartsWith("//"))
                            continue;
                        if (trimmed.StartsWith("name:", StringComparison.OrdinalIgnoreCase))
                            name = trimmed[5..].Trim();
                        else if (trimmed.StartsWith("about:", StringComparison.OrdinalIgnoreCase))
                            about = trimmed[6..].Trim();
                        else if (line.Length > 0)
                            rows.Add(new string(line.Select(c => LayoutChars.IndexOf(c) >= 0 ? c : char.ToUpperInvariant(c) is var u && LayoutChars.IndexOf(u) >= 0 ? u : ' ').ToArray()));
                    }
                    if (rows.Count > 0 && rows.Max(r => r.Length) <= MaxPlanSide && rows.Count <= MaxPlanSide)
                        layout = new PlanLayout { Name = Tr.T("Mine: ") + name, About = about.Length > 0 ? about : Tr.F($"Your layout from {Path.GetFileName(file)}."), Rows = rows.ToArray(), Custom = true };
                    else
                        ModEntry.Instance.LogOnce("layout-" + file, $"Starter farm layout {Path.GetFileName(file)} is empty or bigger than {MaxPlanSide} x {MaxPlanSide}; skipped.");
                }
                catch (Exception ex)
                {
                    ModEntry.Instance.LogOnce("layout-" + file, $"Couldn't read starter farm layout {Path.GetFileName(file)}: {ex.Message}");
                }
                if (layout != null)
                    yield return layout;
            }
        }

        /************ template plan ************/

        /// <summary>Fill <paramref name="p"/> from a template centred on <paramref name="center"/>.</summary>
        private void BuildTemplatePlan(GameLocation location, FarmPlan p, PlanLayout layout, Point center, Func<Vector2, CellKind, bool> usable)
        {
            int w = layout.Width, h = layout.Height;
            var area = new Rectangle(center.X - w / 2, center.Y - h / 2, w, h);
            p.Area = area;
            p.Layout = layout.Name;
            bool paths = p.FloorId != null;

            // the hut: all H tiles, which must form the building's footprint
            var hutTiles = new List<Point>();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (layout.At(x, y) == 'H')
                        hutTiles.Add(new Point(area.X + x, area.Y + y));
            Rectangle hut = Rectangle.Empty;
            Point door = new(-1, -1);
            if (hutTiles.Count > 0)
            {
                int minX = hutTiles.Min(t => t.X), minY = hutTiles.Min(t => t.Y);
                var rect = new Rectangle(minX, minY, hutTiles.Max(t => t.X) - minX + 1, hutTiles.Max(t => t.Y) - minY + 1);
                if (!On(PlanHutKey))
                    p.HutNote = "hut switched off";
                else if (!location.IsBuildableLocation())
                    p.HutNote = "no hut: buildings can't go here";
                else if (!Game1.buildingData.TryGetValue(HutType, out var data))
                    p.HutNote = "no hut: building data missing";
                else if (rect.Width != Math.Max(1, data.Size.X) || rect.Height != Math.Max(1, data.Size.Y) || hutTiles.Count != rect.Width * rect.Height)
                    p.HutNote = Tr.F($"no hut: the H tiles must be a {data.Size.X} x {data.Size.Y} block");
                else
                {
                    var front = new Point(rect.X + rect.Width / 2, rect.Bottom);
                    bool free = hutTiles.All(t => usable(new Vector2(t.X, t.Y), CellKind.Hut)) && usable(new Vector2(front.X, front.Y), CellKind.Free);
                    if (!free)
                        p.HutNote = "no hut: something is in the way";
                    else
                    {
                        hut = rect;
                        door = front;
                        p.HutJob = new PlanCell { Tile = new Vector2(rect.X, rect.Y), Kind = CellKind.Hut };
                        p.HutPixel = new Vector2(front.X * Game1.tileSize + 32, front.Y * Game1.tileSize + 24);
                    }
                }
            }

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    char ch = layout.At(x, y);
                    var tile = new Vector2(area.X + x, area.Y + y);
                    var cell = new PlanCell { Tile = tile };
                    switch (ch)
                    {
                        case '.': cell.Kind = CellKind.Bed; break;
                        case 'I': cell.Kind = CellKind.Sprinkler; cell.Item = IridiumSprinkler; break;
                        case 'N': cell.Kind = CellKind.Sprinkler; cell.Item = IridiumSprinkler; cell.Nozzle = true; break;
                        case 'Q': cell.Kind = CellKind.Sprinkler; cell.Item = QualitySprinkler; break;
                        case 'B': cell.Kind = CellKind.Sprinkler; cell.Item = BasicSprinkler; break;
                        case '#': cell.Kind = paths ? CellKind.Path : CellKind.Free; break;
                        case 'C': cell.Kind = CellKind.Scarecrow; cell.Item = ScarecrowId; break;
                        case 'H': cell.Kind = hut.Contains((int)tile.X, (int)tile.Y) ? CellKind.Hut : CellKind.Free; break;
                        case '_': cell.Kind = CellKind.Free; break;
                        default: continue;
                    }
                    // keep the hut's doorway walkable
                    if ((int)tile.X == door.X && (int)tile.Y == door.Y && cell.Kind != CellKind.Path)
                    {
                        cell.Kind = CellKind.Free;
                        cell.Item = null;
                        cell.Nozzle = false;
                    }
                    this.AddCell(p, cell, usable);
                }
            }
            // a doorway outside the template still has to stay clear
            if (door.X >= 0 && !area.Contains(door))
                this.AddCell(p, new PlanCell { Tile = new Vector2(door.X, door.Y), Kind = CellKind.Free }, usable);
        }

        /// <summary>Add a cell, checking whether it can be used and counting it.</summary>
        private void AddCell(FarmPlan p, PlanCell cell, Func<Vector2, CellKind, bool> usable)
        {
            cell.Blocked = !usable(cell.Tile, cell.Kind);
            p.Cells.Add(cell);
            if (cell.Blocked)
            {
                p.BlockedCount++;
                return;
            }
            switch (cell.Kind)
            {
                case CellKind.Bed: p.Beds++; break;
                case CellKind.Sprinkler: p.Sprinklers++; break;
                case CellKind.Path: p.Paths++; break;
                case CellKind.Scarecrow: p.Scarecrows++; break;
            }
            if (cell.Item != null)
                p.Needs[cell.Item] = p.Needs.GetValueOrDefault(cell.Item) + 1;
            if (cell.Nozzle)
                p.Needs[NozzleId] = p.Needs.GetValueOrDefault(NozzleId) + 1;
        }

        /************ mini preview (menu) ************/

        private static readonly Color PictureBed = new(120, 78, 40);
        private static readonly Color PicturePath = new(196, 190, 170);
        private static readonly Color PictureFree = new(120, 170, 80);

        /// <summary>The chosen layout as a little picture, with the game's own sprinkler, scarecrow and hut sprites, and its description beside it.</summary>
        private void DrawLayoutPicture(SpriteBatch b, Rectangle area)
        {
            var layout = this.ChosenLayout();
            string[] rows;
            string about;
            if (layout != null)
            {
                rows = layout.Rows;
                about = $"{Tr.T(layout.Name)}, {layout.Width} x {layout.Height}. {Tr.T(layout.About)}";
            }
            else
            {
                rows = Context.IsWorldReady && this.PreviewPlan() is { Problem: null } pv ? PlanToRows(pv) : SquareGrid(5, 3, 'I');
                about = "Auto: blocks around the best sprinkler you have, sized by Farm area. The picture shows what it would make here now.";
            }
            int w = rows.Length == 0 ? 0 : rows.Max(r => r.Length), h = rows.Length;
            if (w == 0 || h == 0)
                return;
            int cell = Math.Clamp(Math.Min(area.Height / h, (area.Width / 2) / w), 3, 14);
            var pic = new Rectangle(area.X, area.Y + (area.Height - cell * h) / 2, cell * w, cell * h);
            Ui.Fill(b, new Rectangle(pic.X - 4, pic.Y - 4, pic.Width + 8, pic.Height + 8), new Color(60, 35, 20) * 0.5f);

            char At(int x, int y) => y < rows.Length && x < rows[y].Length ? rows[y][x] : ' ';
            var hut = Rectangle.Empty;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    char c = At(x, y);
                    var r = new Rectangle(pic.X + x * cell, pic.Y + y * cell, cell, cell);
                    Color? color = c switch
                    {
                        '.' or 'I' or 'N' or 'Q' or 'B' => PictureBed,
                        '#' or 'C' => PicturePath,
                        '_' or 'H' => PictureFree,
                        _ => null,
                    };
                    if (color is { } col)
                    {
                        Ui.Fill(b, r, col);
                        if (cell >= 6 && c == '.')
                            Ui.Fill(b, new Rectangle(r.X + cell / 3, r.Y + cell / 3, Math.Max(1, cell / 3), Math.Max(1, cell / 3)), new Color(80, 150, 60)); // a sprout
                    }
                    if (c == 'H')
                        hut = hut == Rectangle.Empty ? r : Rectangle.Union(hut, r);
                }
            }
            // sprites on top
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    string? id = At(x, y) switch
                    {
                        'I' or 'N' => IridiumSprinkler,
                        'Q' => QualitySprinkler,
                        'B' => BasicSprinkler,
                        'C' => ScarecrowId,
                        _ => null,
                    };
                    if (id == null)
                        continue;
                    int size = Math.Max(cell + 4, (int)(cell * 1.4f));
                    var box = new Rectangle(pic.X + x * cell + cell / 2 - size / 2, pic.Y + y * cell + cell / 2 - size / 2, size, size);
                    if (!GameIcons.TryDraw(b, "item:" + id, box, Color.White))
                        Ui.Fill(b, new Rectangle(pic.X + x * cell, pic.Y + y * cell, cell, cell), id == ScarecrowId ? ScarecrowColor : SprinklerColor);
                }
            }
            if (hut != Rectangle.Empty && !DrawHutSprite(b, hut))
                Ui.Fill(b, hut, HutColor);

            // the description beside it
            int textX = pic.Right + 24;
            int textW = area.Right - textX;
            if (textW > 120)
            {
                string text = Game1.parseText(about, Game1.smallFont, textW);
                Utility.drawTextWithShadow(b, text, Game1.smallFont, new Vector2(textX, area.Y + 4), Game1.textColor);
            }
        }

        /// <summary>The Junimo Hut's own sprite over its footprint (the roof reaches up above it).</summary>
        private static bool DrawHutSprite(SpriteBatch b, Rectangle footprint)
        {
            try
            {
                if (!Game1.buildingData.TryGetValue(HutType, out var data) || data.Texture == null)
                    return false;
                var tex = Game1.content.Load<Texture2D>(data.Texture);
                var src = data.SourceRect.IsEmpty ? new Rectangle(0, 0, Math.Min(tex.Width, 48), tex.Height) : data.SourceRect;
                float scale = footprint.Width / (float)src.Width;
                int hgt = (int)(src.Height * scale);
                b.Draw(tex, new Rectangle(footprint.X, footprint.Bottom - hgt, footprint.Width, hgt), src, Color.White);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>A built plan as text rows (for the Auto picture).</summary>
        private static string[] PlanToRows(FarmPlan p)
        {
            var g = new char[p.Area.Width, p.Area.Height];
            for (int y = 0; y < p.Area.Height; y++)
                for (int x = 0; x < p.Area.Width; x++)
                    g[x, y] = ' ';
            foreach (var cell in p.Cells)
            {
                int x = (int)cell.Tile.X - p.Area.X, y = (int)cell.Tile.Y - p.Area.Y;
                if (x < 0 || y < 0 || x >= p.Area.Width || y >= p.Area.Height)
                    continue;
                g[x, y] = cell.Kind switch
                {
                    CellKind.Bed => '.',
                    CellKind.Sprinkler => cell.Item == QualitySprinkler ? 'Q' : cell.Item == BasicSprinkler ? 'B' : 'I',
                    CellKind.Path => '#',
                    CellKind.Hut => 'H',
                    CellKind.Scarecrow => 'C',
                    _ => '_',
                };
            }
            return ToRows(g);
        }
    }
}
