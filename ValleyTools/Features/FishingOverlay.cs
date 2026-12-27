using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.Locations;
using StardewValley.ItemTypeDefinitions;
using StardewValley.Locations;
using StardewValley.Menus;
using StardewValley.Tools;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Fish finder: a small HUD panel in the top-left corner listing the fish you can catch here.</summary>
    internal sealed partial class FishingModule
    {
        private const string KeyFinder = "fishing.finder";
        /// <summary>1 (small) to 4 (large).</summary>
        private const string KeyFinderSize = "fishing.findersize";
        /// <summary>Only show the finder while a fishing rod is the held tool (missing key = on).</summary>
        private const string KeyFinderRod = "fishing.finderrod";

        /// <summary>Ticks between list rebuilds (time of day, weather and catches change slowly).</summary>
        private const int FinderRefreshTicks = 120;

        private const int FinderNameWidth = 150;

        /// <summary>Queries that roll dice; ignored so the list doesn't flicker.</summary>
        private static readonly HashSet<string> RandomQueryKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "RANDOM", "SYNCED_RANDOM", "SYNCED_CHOICE", "SYNCED_SUMMER_RAIN_RANDOM", "SYNCED_DAY_RANDOM",
        };

        /// <summary>Trash, seaweed and algae: never listed.</summary>
        private static readonly HashSet<string> NotFish = new() { "152", "153", "157", "167", "168", "169", "170", "171", "172" };

        private sealed class FinderFish
        {
            public ParsedItemData Data = null!;
            public string QualifiedId = "";
            public bool Caught;
            /// <summary>Display name shortened to the name column.</summary>
            public string ShortName = "";
        }

        private static readonly List<FinderFish> finderList = new();
        private static GameLocation? finderLocation;
        private static bool finderAnyMode;
        private static int finderBuiltTick = -9999;
        private static bool finderHasWater;

        private static IEnumerable<MenuOption> FinderRows()
        {
            yield return Toggle(KeyFinder, "Fish finder", "Shows the fish you can catch here in the top-left corner: green if you've caught it before, red if not. Follows \"Any fish, any time\". To see them in the water instead, use Show fish swimming.",
                "fish list hud overlay location caught collection", icon: "fishfinder");
            yield return Slider(KeyFinderSize, "Fish finder size", 1, 4, 2, v => v switch { 1 => "Small", 2 => "Normal", 3 => "Large", _ => "Huge" },
                "Size of the fish finder icons.", "fish finder scale bigger smaller", icon: "zoomout", available: () => On(KeyFinder));
            yield return FinderOddsRow();
            yield return new ToggleOption(KeyFinderRod, "Only with a fishing rod", () => Val(KeyFinderRod, 1) != 0, v => Set(KeyFinderRod, v))
            {
                Description = "Show the fish finder only while you're holding a fishing rod. Off shows it whenever there's water.",
                Keywords = "fish finder rod hold hide",
                Icon = "reel",
                Available = () => On(KeyFinder),
            };
        }

        public override void RenderedHud(SpriteBatch b)
        {
            if (!On(KeyFinder) || Game1.player == null || Game1.currentLocation == null)
                return;
            if (Val(KeyFinderRod, 1) != 0 && Game1.player.CurrentTool is not StardewValley.Tools.FishingRod)
                return;
            if (Game1.eventUp || Game1.CurrentEvent != null || Game1.activeClickableMenu != null || !Game1.displayHUD || Game1.fadeToBlack || Game1.game1.takingMapScreenshot)
                return;

            bool anyMode = On(KeyAnyFish);
            if (Game1.currentLocation != finderLocation || anyMode != finderAnyMode || Game1.ticks - finderBuiltTick >= FinderRefreshTicks || Game1.ticks < finderBuiltTick)
            {
                finderLocation = Game1.currentLocation;
                finderAnyMode = anyMode;
                finderBuiltTick = Game1.ticks;
                try
                {
                    BuildFinderList(Game1.currentLocation, anyMode);
                    // fish you still need first (stable, so the list's own order stays within each group)
                    var ordered = finderList.Where(f => !f.Caught).Concat(finderList.Where(f => f.Caught)).ToList();
                    finderList.Clear();
                    finderList.AddRange(ordered);
                }
                catch (Exception ex)
                {
                    finderList.Clear();
                    finderHasWater = false;
                    Monitor.LogOnce($"Fish finder couldn't read the fish for {Game1.currentLocation.NameOrUniqueName}: {ex.Message}", LogLevel.Trace);
                }
            }
            if (!finderHasWater)
                return;
            CountOdds(Game1.currentLocation, (uint)Game1.ticks);
            DrawFinder(b);
        }

        /************ list ************/

        private static void BuildFinderList(GameLocation location, bool anyMode)
        {
            finderList.Clear();
            finderHasWater = location.waterTiles != null && location.canFishHere();
            if (!finderHasWater)
                return;

            var ids = new List<string>();
            var seen = new HashSet<string>();
            var fishData = DataLoader.Fish(Game1.content);

            // the area the bobber is in, if the player is fishing right now
            string? area = null;
            if (!anyMode && Game1.player.CurrentTool is FishingRod { isFishing: true } rod
                && location.TryGetFishAreaForTile(rod.bobber.Value / 64f, out string areaId, out _))
                area = areaId;

            AddFromLocationData(location, location.GetData(), false, anyMode, area, fishData, ids, seen, 0);

            // farms can borrow another location's fish (e.g. the Riverland farm uses the forest's)
            if (location is Farm)
            {
                string[] over = location.GetMapPropertySplitBySpaces("FarmFishLocationOverride");
                if (over.Length > 0 && !string.IsNullOrWhiteSpace(over[0]))
                    AddFromLocationData(Game1.getLocationFromName(over[0]) ?? location, GameLocation.GetData(over[0]), true, anyMode, null, fishData, ids, seen, 1);
            }

            // the mines pick their own fish by floor
            if (location is MineShaft shaft)
            {
                string? mineFish = shaft.getMineArea() switch
                {
                    0 or 10 => "(O)158",
                    40 => "(O)161",
                    80 => "(O)162",
                    _ => null,
                };
                if (mineFish != null && seen.Add(mineFish))
                    ids.Add(mineFish);
            }

            foreach (string id in ids)
            {
                var data = ItemRegistry.GetData(id);
                if (data == null)
                    continue;
                finderList.Add(new FinderFish
                {
                    Data = data,
                    QualifiedId = data.QualifiedItemId,
                    Caught = Game1.player.fishCaught.ContainsKey(data.QualifiedItemId),
                    ShortName = Ui.Fit(data.DisplayName, FinderNameWidth, Game1.smallFont, 1f),
                });
            }
        }

        private static void AddFromLocationData(GameLocation location, LocationData? data, bool inherited, bool anyMode, string? area,
            Dictionary<string, string> fishData, List<string> ids, HashSet<string> seen, int depth)
        {
            IEnumerable<SpawnFishData> spawns = Game1.locationData.TryGetValue("Default", out var def) && def.Fish != null ? def.Fish : Enumerable.Empty<SpawnFishData>();
            if (data?.Fish != null)
                spawns = spawns.Concat(data.Fish);

            Season season = Game1.GetSeasonForLocation(location);
            foreach (var spawn in spawns)
            {
                if (spawn == null || (inherited && !spawn.CanBeInherited))
                    continue;

                if (!anyMode)
                {
                    if (spawn.FishAreaId != null && area != null && spawn.FishAreaId != area)
                        continue;
                    if (spawn.Season.HasValue && spawn.Season != season)
                        continue;
                    if (spawn.RequireMagicBait || Game1.player.FishingLevel < spawn.MinFishingLevel)
                        continue;
                    if (spawn.Condition != null && !GameStateQuery.CheckConditions(spawn.Condition, location, null, null, null, null, RandomQueryKeys))
                        continue;
                }

                var candidates = new List<string>();
                if (!string.IsNullOrWhiteSpace(spawn.ItemId))
                    candidates.Add(spawn.ItemId);
                if (spawn.RandomItemId != null)
                    candidates.AddRange(spawn.RandomItemId.Where(p => !string.IsNullOrWhiteSpace(p)));

                foreach (string raw in candidates)
                {
                    string query = raw.Trim();
                    // another location's fish list
                    if (query.StartsWith("LOCATION_FISH ", StringComparison.OrdinalIgnoreCase))
                    {
                        string[] parts = ArgUtility.SplitBySpace(query);
                        if (parts.Length > 1 && depth < 2)
                            AddFromLocationData(Game1.getLocationFromName(parts[1]) ?? location, GameLocation.GetData(parts[1]), true, anyMode, null, fishData, ids, seen, depth + 1);
                        continue;
                    }

                    var item = ItemRegistry.GetData(query);
                    if (item == null || item.IsErrorItem || item.GetItemTypeId() != "(O)" || item.Category != StardewValley.Object.FishCategory || NotFish.Contains(item.ItemId))
                        continue;
                    if (!fishData.TryGetValue(item.ItemId, out string? raw2))
                        continue;
                    string[] fields = raw2.Split('/');
                    if (ArgUtility.Get(fields, 1) == "trap")
                        continue; // crab pot catches
                    if (!anyMode)
                    {
                        if (spawn.CatchLimit > -1 && Game1.player.fishCaught.TryGetValue(item.QualifiedItemId, out int[] caught) && caught.Length > 0 && caught[0] >= spawn.CatchLimit)
                            continue;
                        if (!spawn.IgnoreFishDataRequirements && !FishDataAllowsNow(fields, location))
                            continue;
                    }
                    if (seen.Add(item.QualifiedItemId))
                        ids.Add(item.QualifiedItemId);
                }
            }
        }

        /// <summary>The Data/Fish time, weather and level limits (like the game's own check).</summary>
        private static bool FishDataAllowsNow(string[] fields, GameLocation location)
        {
            string[] times = ArgUtility.SplitBySpace(ArgUtility.Get(fields, 5) ?? "");
            bool inTime = times.Length < 2;
            for (int i = 0; i + 1 < times.Length; i += 2)
            {
                if (int.TryParse(times[i], out int start) && int.TryParse(times[i + 1], out int end) && Game1.timeOfDay >= start && Game1.timeOfDay < end)
                {
                    inTime = true;
                    break;
                }
            }
            if (!inTime)
                return false;

            string weather = ArgUtility.Get(fields, 7) ?? "";
            bool rain = location.IsRainingHere();
            if ((weather == "rainy" && !rain) || (weather == "sunny" && rain))
                return false;

            return !int.TryParse(ArgUtility.Get(fields, 12), out int level) || Game1.player.FishingLevel >= level;
        }

        /************ drawing ************/

        private static void DrawFinder(SpriteBatch b)
        {
            const int pad = 16;
            const int gap = 4;
            int slot = 32 + 8 * Math.Clamp(Val(KeyFinderSize, 2), 1, 4);
            var font = Game1.smallFont;

            int caughtCount = finderList.Count(f => f.Caught);
            string title = finderList.Count == 0 ? Tr.T("No fish now") : Tr.F($"Fish {caughtCount}/{finderList.Count}");
            int titleH = (int)font.MeasureString("Ay").Y;

            int x0 = 16;
            int y0 = 16;
            // stay well clear of the bottom of the screen (toolbar, chat, HUD messages) and of the middle of the screen
            int maxBodyH = Math.Max(24, (int)(Game1.uiViewport.Height * 0.55f) - titleH - pad * 2);
            int maxBodyW = Math.Max(160, (int)(Game1.uiViewport.Width * 0.4f));
            bool withOdds = FinderOdds && odds.Count > 0;
            const int oddsWidth = 62;
            int nameWidth = FinderNameWidth + (withOdds ? oddsWidth : 0);

            // big lists (modded locations can have dozens of fish): shrink the slots, then cap and show "+N more"
            int count = finderList.Count;
            int rowsPerCol = 1, cols = 0, colW = slot;
            bool names = false;
            for (int size = slot; ; size -= 4)
            {
                slot = Math.Max(24, size);
                rowsPerCol = Math.Max(1, Math.Min(count, (maxBodyH + gap) / (slot + gap)));
                cols = count == 0 ? 0 : (count + rowsPerCol - 1) / rowsPerCol;
                names = cols <= 2 && count > 0; // names only when the list fits in two columns
                colW = slot + (names ? nameWidth + 8 : 0);
                if (cols * colW + Math.Max(0, cols - 1) * gap <= maxBodyW || slot <= 24)
                    break;
            }
            int maxCols = Math.Max(1, (maxBodyW + gap) / (colW + gap));
            int shown = count;
            int hidden = 0;
            if (cols > maxCols)
            {
                cols = maxCols;
                shown = rowsPerCol * cols - 1; // the last slot becomes "+N"
                hidden = count - shown;
            }

            int bodyW = cols * colW + Math.Max(0, cols - 1) * gap;
            int bodyH = count == 0 ? 0 : rowsPerCol * slot + (rowsPerCol - 1) * gap;
            int w = Math.Max(bodyW, (int)font.MeasureString(title).X) + pad * 2;
            int h = titleH + (bodyH > 0 ? 8 + bodyH : 0) + pad * 2;

            Ui.Panel(b, new Rectangle(x0, y0, w, h));
            Utility.drawTextWithShadow(b, title, font, new Vector2(x0 + pad, y0 + pad), Game1.textColor);

            var slotSource = Game1.getSourceRectForStandardTileSheet(Game1.menuTexture, 10);
            int mx = Game1.getMouseX(true);
            int my = Game1.getMouseY(true);
            FinderFish? hovered = null;

            int top = y0 + pad + titleH + 8;
            for (int i = 0; i < shown; i++)
            {
                var fish = finderList[i];
                int col = i / rowsPerCol;
                int row = i % rowsPerCol;
                var box = new Rectangle(x0 + pad + col * (colW + gap), top + row * (slot + gap), slot, slot);

                Color tint = fish.Caught ? new Color(150, 235, 130) : new Color(255, 160, 150);
                b.Draw(Game1.menuTexture, box, slotSource, tint);
                int inset = slot / 8;
                b.Draw(fish.Data.GetTexture(), new Rectangle(box.X + inset, box.Y + inset, slot - inset * 2, slot - inset * 2), fish.Data.GetSourceRect(), Color.White);

                string? chance = withOdds ? OddsText(fish.QualifiedId) : null;
                if (names && chance != null)
                    Utility.drawTextWithShadow(b, chance, font, new Vector2(box.Right + 8, box.Y + (slot - titleH) / 2 + 2), chance == "0%" ? Game1.textColor * 0.45f : Game1.textColor);
                int nameX = box.Right + 8 + (withOdds ? oddsWidth : 0);
                if (names)
                {
                    string name = fish.ShortName;
                    Utility.drawTextWithShadow(b, name, font, new Vector2(nameX, box.Y + (slot - titleH) / 2 + 2),
                        fish.Caught ? new Color(40, 110, 30) : new Color(160, 40, 30));
                }

                var hit = names ? new Rectangle(box.X, box.Y, colW, slot) : box;
                if (hit.Contains(mx, my))
                    hovered = fish;
            }

            if (hidden > 0)
            {
                int col = shown / rowsPerCol, row = shown % rowsPerCol;
                var box = new Rectangle(x0 + pad + col * (colW + gap), top + row * (slot + gap), slot, slot);
                b.Draw(Game1.menuTexture, box, slotSource, Color.White);
                string more = $"+{hidden}";
                var size = font.MeasureString(more) * (slot < 40 ? 0.7f : 1f);
                Utility.drawTextWithShadow(b, more, font, new Vector2(box.Center.X - size.X / 2, box.Center.Y - size.Y / 2 + 2), Game1.textColor, slot < 40 ? 0.7f : 1f);
                if (box.Contains(mx, my) && Game1.activeClickableMenu == null)
                {
                    IClickableMenu.drawHoverText(b, Tr.F($"{hidden} more fish here. The ones you haven't caught are listed first."), font);
                    return;
                }
            }

            if (hovered != null && Game1.activeClickableMenu == null)
                IClickableMenu.drawHoverText(b, FinderTip(hovered), font, boldTitleText: hovered.Data.DisplayName);
        }
    }
}
