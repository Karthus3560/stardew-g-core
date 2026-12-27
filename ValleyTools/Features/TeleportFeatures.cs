using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Network.NetEvents;
using StardewValley.TerrainFeatures;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    internal static class TeleportFeatures
    {
        /// <summary>The location shown in the preview panel.</summary>
        public static string? Selected { get; set; }

        private static string SaveKey => Constants.SaveFolderName ?? "default";

        public static List<Waypoint> Waypoints(ModEntry mod)
        {
            if (!mod.Config.Waypoints.TryGetValue(SaveKey, out var list))
                mod.Config.Waypoints[SaveKey] = list = new List<Waypoint>();
            return list;
        }

        public static List<GameLocation> AllLocations()
        {
            var list = new List<GameLocation>();
            Utility.ForEachLocation(loc =>
            {
                if (!string.IsNullOrEmpty(loc?.NameOrUniqueName))
                    list.Add(loc);
                return true;
            }, includeInteriors: true, includeGenerated: false);
            return list
                .GroupBy(l => l.NameOrUniqueName)
                .Select(g => g.First())
                .OrderBy(SafeName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static string SafeNameOf(string locationName)
        {
            var loc = Game1.getLocationFromName(locationName);
            return loc != null ? SafeName(loc) : locationName;
        }

        /// <summary>The name shown for a place. When two places would read the same ("Scarp Inn", "Spa", "Ridgeside Event Hall"), the second part of the id is added so they can be told apart.</summary>
        public static string SafeName(GameLocation loc)
        {
            string name = BaseName(loc);
            try
            {
                NameCounts ??= BuildNameCounts();
                if (NameCounts.TryGetValue(name, out int n) && n > 1)
                {
                    string id = string.IsNullOrWhiteSpace(loc.Name) ? loc.NameOrUniqueName : loc.Name;
                    var shown = new HashSet<string>(name.Split(' '), StringComparer.OrdinalIgnoreCase) { "Custom", "Ridgeside", "RSV", "East", "Scarp", "Temp" };
                    string extra = string.Join(" ", Prettify(id).Split(' ').Where(w => !shown.Contains(w)));
                    if (extra.Length > 0)
                        return $"{name} ({extra})";
                }
            }
            catch
            {
                // fall back to the plain name
            }
            return name;
        }

        /// <summary>How many places share each plain name; built once a day (see <see cref="ResetReachable"/>).</summary>
        private static Dictionary<string, int>? NameCounts;

        private static Dictionary<string, int> BuildNameCounts()
        {
            // walk the locations directly: AllLocations() sorts by SafeName, which would come back here
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>();
            Utility.ForEachLocation(l =>
            {
                string key = l?.NameOrUniqueName ?? "";
                if (key.Length > 0 && seen.Add(key) && !IsBackstage(key))
                {
                    string n = BaseName(l!);
                    counts[n] = counts.TryGetValue(n, out int c) ? c + 1 : 1;
                }
                return true;
            }, includeInteriors: true, includeGenerated: false);
            return counts;
        }

        /// <summary>Places expansions use behind the scenes, not somewhere to visit: rooms where NPCs wait until their story starts
        /// (SVE's "Custom_Claire_WarpRoom", Ridgeside's "RSVHiddenWarp", East Scarp's "TNPCWaitingWarpRoom") and stages used only
        /// inside a cutscene (date scenes, "picture" maps, festival copies).</summary>
        public static bool IsBackstage(string name) => Backstage.IsMatch(name ?? "");

        private static readonly System.Text.RegularExpressions.Regex Backstage = new(
            @"(WarpRoom|HiddenWarp|AwayWarp|Date(_|$)|Pic$|PictureMap|BadlandsMap|_Temp$|_static$|_Event$|_OFF$|_ON$|_Ball$|_CookOff$|_Fashion$|_Birthday$|_NightParty$|WeddingReception|SpiritEve$|OldRSVKids|KiarraPick|ZuzuCableCarView|EmberNight|GuntherExpedition|CP_Temp|^DH\.Event_)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        /// <summary>The place's own display name, or a readable version of its id when it has none.</summary>
        private static string BaseName(GameLocation loc)
        {
            string id = string.IsNullOrWhiteSpace(loc.Name) ? loc.NameOrUniqueName : loc.Name; // never show a building's long unique id
            try
            {
                string name = loc.DisplayName;
                // modded maps (Stardew Valley Expanded and others) often have no display name, so the game shows the raw id like "Custom_ForestWest"
                if (string.IsNullOrWhiteSpace(name) || name == loc.Name || name == loc.NameOrUniqueName || name.Contains('?') || name.StartsWith("[") || name.Contains("no translation"))
                    return Prettify(id);
                // Downhill Project's names end in a full stop; "RSV Aquarium Room" reads better as "Ridgeside Aquarium Room"
                return System.Text.RegularExpressions.Regex.Replace(name.Trim().TrimEnd('.'), @"\bRSV\b", "Ridgeside");

            }
            catch
            {
                return Prettify(id);
            }
        }

        /// <summary>Turn an internal map id into a readable name: "Custom_ForestWest" → "Forest West", "FlashShifter.SVECP_AdventurerSummit" → "Adventurer Summit".</summary>
        internal static string Prettify(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return id;
            string s = id;
            int dot = s.LastIndexOf('.');
            if (dot >= 0 && dot < s.Length - 1)
            {
                s = s[(dot + 1)..];
                int cp = s.IndexOf("CP_", StringComparison.Ordinal);
                if (cp >= 0)
                    s = s[(cp + 3)..];
            }
            foreach (string prefix in new[] { "Custom_", "custom_", "Custom" })
            {
                if (s.Length > prefix.Length && s.StartsWith(prefix, StringComparison.Ordinal))
                {
                    s = s[prefix.Length..];
                    break;
                }
            }
            s = s.Replace('_', ' ').Replace('-', ' ');
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (i > 0 && c != ' ' && s[i - 1] != ' ')
                {
                    char p = s[i - 1];
                    bool lowerToUpper = char.IsLower(p) && char.IsUpper(c);
                    bool acronymEnd = char.IsUpper(p) && char.IsUpper(c) && i + 1 < s.Length && char.IsLower(s[i + 1]);
                    bool digitEdge = char.IsDigit(c) != char.IsDigit(p);
                    if (lowerToUpper || acronymEnd || digitEdge)
                        sb.Append(' ');
                }
                sb.Append(c);
            }
            // tidy words: "Ridgeside RSV Road" -> "Ridgeside Road", "Ridgeside Ridgeside Village" -> "Ridgeside Village", "GE Zinnia Room" -> "Guild Zinnia Room"
            var words = new List<string>();
            foreach (string w in sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (words.Count > 0 && string.Equals(words[^1], w, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (w == "RSV" && words.Contains("Ridgeside"))
                    continue;
                words.Add(words.Count == 0 && w == "GE" ? "Guild" : w);
            }
            string result = string.Join(" ", words);
            return result.Length == 0 ? id : char.ToUpperInvariant(result[0]) + result[1..];
        }

        /// <summary>Find a sensible arrival tile: the farmhouse door, a warp that leads in, or the tile inside an exit.
        /// Every candidate is checked for solid, walkable ground (some warps, mostly from modded maps, point into walls or the void).</summary>
        public static Point EntryTile(GameLocation loc)
        {
            TryEntryTile(loc, out var tile);
            return tile;
        }

        /// <summary>Places with no solid ground anywhere and no way in (cutscene backdrops, "picture" maps), by name. Filled as places are checked; cleared each day.</summary>
        private static readonly Dictionary<string, bool> Reachable = new();

        public static void ResetReachable()
        {
            Reachable.Clear();
            NameCounts = null;
            warpsInto = null;
            toCheck = null;
        }

        /// <summary>Every warp in the world by the place it leads to, in <see cref="AllLocations"/> order, for the daily check of every place.</summary>
        private static Dictionary<string, List<Point>>? warpsInto;
        /// <summary>Places still to check today; null until the list is made.</summary>
        private static Queue<GameLocation>? toCheck;

        private static Dictionary<string, List<Point>> WarpsInto()
        {
            var map = new Dictionary<string, List<Point>>();
            foreach (var other in AllLocations())
            {
                foreach (var warp in other.warps)
                {
                    if (warp.TargetName == null)
                        continue;
                    if (!map.TryGetValue(warp.TargetName, out var spots))
                        map[warp.TargetName] = spots = new List<Point>();
                    spots.Add(new Point(warp.TargetX, warp.TargetY));
                }
            }
            return map;
        }

        /// <summary>Check one more place each tick, so the first menu of the day doesn't have to check them all at once.</summary>
        public static void CheckNext()
        {
            if (toCheck == null)
            {
                toCheck = new Queue<GameLocation>(AllLocations());
                return;
            }
            if (toCheck.Count > 0)
                IsReachable(toCheck.Dequeue());
        }

        /// <summary>Whether teleporting to this place makes sense: it has a tile to stand on. Cutscene-only maps from expansions don't.</summary>
        public static bool IsReachable(GameLocation loc)
        {
            string key = loc.NameOrUniqueName;
            if (!Reachable.TryGetValue(key, out bool ok))
                Reachable[key] = ok = ModEntry.Instance.Config.ArrivalSpots.ContainsKey(key) || (!IsBackstage(key) && TryEntryTile(loc, out _, warpsInto ??= WarpsInto()));
            return ok;
        }

        /// <summary>Like <see cref="EntryTile"/>, but returns false (with a best guess in <paramref name="tile"/>) when no standable tile was found.</summary>
        public static bool TryEntryTile(GameLocation loc, out Point tile, Dictionary<string, List<Point>>? into = null)
        {
            tile = new Point(5, 5);
            try
            {
                // the player's own pick for this place wins
                if (ModEntry.Instance.Config.ArrivalSpots.TryGetValue(loc.NameOrUniqueName, out var spot))
                {
                    tile = new Point(spot.X, spot.Y);
                    return true;
                }

                var candidates = new List<Point>();
                if (loc is Farm farm)
                    candidates.Add(farm.GetMainFarmHouseEntry());
                if (loc is FarmHouse house)
                    candidates.Add(house.getEntryLocation());

                string name = loc.NameOrUniqueName;
                if ((into ?? WarpsInto()).TryGetValue(name, out var spots))
                    candidates.AddRange(spots);
                foreach (var warp in loc.warps)
                {
                    // step in from the exit: warps sit on or just past the map edge
                    candidates.Add(new Point(warp.X, warp.Y - 1));
                    candidates.Add(new Point(warp.X, warp.Y + 1));
                    candidates.Add(new Point(warp.X + 1, warp.Y));
                    candidates.Add(new Point(warp.X - 1, warp.Y));
                }

                // exact spots first, then the nearest good tile around each one
                foreach (var c in candidates)
                {
                    if (CanStand(loc, c))
                    {
                        tile = c;
                        return true;
                    }
                }
                foreach (var c in candidates)
                {
                    var near = NearestStandable(loc, c, 6);
                    if (near != null)
                    {
                        tile = near.Value;
                        return true;
                    }
                }

                var back = loc.Map?.GetLayer("Back");
                if (back != null)
                {
                    var middle = new Point(back.LayerWidth / 2, back.LayerHeight / 2);
                    var found = NearestStandable(loc, middle, Math.Max(back.LayerWidth, back.LayerHeight));
                    if (found != null)
                    {
                        tile = found.Value;
                        return true;
                    }
                }
                if (candidates.Count > 0)
                    tile = candidates[0];
            }
            catch (Exception ex)
            {
                ModEntry.Instance.LogOnce("entry-" + loc.NameOrUniqueName, $"Couldn't find an entry tile for {loc.NameOrUniqueName}: {ex.Message}");
            }
            return false;
        }

        /// <summary>A tile the player can arrive on: inside the map, floor underneath, nothing solid on it, not water.</summary>
        internal static bool CanStand(GameLocation loc, Point p)
        {
            try
            {
                var back = loc.Map?.GetLayer("Back");
                if (back == null || p.X < 0 || p.Y < 0 || p.X >= back.LayerWidth || p.Y >= back.LayerHeight)
                    return false;
                if (back.Tiles[p.X, p.Y] == null)
                    return false; // the black void around a map
                var t = new Vector2(p.X, p.Y);
                return loc.isTilePassable(t)
                    && loc.isTileLocationOpen(t)
                    && !loc.isWaterTile(p.X, p.Y)
                    && !loc.IsTileOccupiedBy(t);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>The closest tile to <paramref name="center"/> (ring by ring) the player can stand on, or null within <paramref name="radius"/>.</summary>
        internal static Point? NearestStandable(GameLocation loc, Point center, int radius)
        {
            for (int r = 1; r <= radius; r++)
            {
                Point? best = null;
                int bestDist = int.MaxValue;
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r)
                            continue;
                        var p = new Point(center.X + dx, center.Y + dy);
                        int d = dx * dx + dy * dy;
                        if (d < bestDist && CanStand(loc, p))
                        {
                            best = p;
                            bestDist = d;
                        }
                    }
                }
                if (best != null)
                    return best;
            }
            return null;
        }

        private static bool CanWarp()
        {
            if (Game1.eventUp || Game1.isFestival() || Game1.player.passedOut)
            {
                Game1.showRedMessage(Tr.T("Can't teleport during an event."));
                return false;
            }
            return true;
        }

        public static void WarpTo(string locationName, Point tile)
        {
            if (!CanWarp())
                return;
            var loc = Game1.getLocationFromName(locationName);
            if (loc == null)
            {
                Game1.showRedMessage(Tr.F($"Location '{locationName}' isn't available."));
                return;
            }
            Game1.activeClickableMenu?.exitThisMenu(false);
            Game1.playSound("wand");
            Game1.warpFarmer(loc.NameOrUniqueName, tile.X, tile.Y, 2, loc.isStructure.Value);
        }

        public static void WarpTo(GameLocation loc) => WarpTo(loc.NameOrUniqueName, EntryTile(loc));

        public static IEnumerable<MenuOption> Build(ModEntry mod)
        {
            yield return new HeaderOption("Waypoints");
            yield return new ActionsOption("tp.save", "Save this spot", Do("Save waypoint", () =>
            {
                var loc = Game1.currentLocation;
                if (loc == null)
                    return;
                var tile = Game1.player.TilePoint;
                Waypoints(mod).Add(new Waypoint { Name = $"{SafeName(loc)} ({tile.X}, {tile.Y})", Location = loc.NameOrUniqueName, X = tile.X, Y = tile.Y });
                mod.SaveConfig();
                mod.RebuildMenu();
            }, "newRecipe"))
            { Description = "Remember where you're standing now. Waypoints are saved per farm.", Keywords = "waypoint bookmark" };

            var waypoints = Waypoints(mod);
            if (waypoints.Count == 0)
                yield return new NoteOption("tp.nowp", "No waypoints on this farm yet.");
            foreach (var wp in waypoints.ToList())
            {
                yield return new ActionsOption("tp.wp." + wp.Location + "." + wp.X + "." + wp.Y, wp.Name,
                    Do("Go", () => WarpTo(wp.Location, new Point(wp.X, wp.Y)), "wand"),
                    Do("Move here", () =>
                    {
                        var loc = Game1.currentLocation;
                        if (loc == null)
                            return;
                        var tile = Game1.player.TilePoint;
                        string oldAuto = $"{SafeNameOf(wp.Location)} ({wp.X}, {wp.Y})";
                        if (wp.Name == oldAuto)
                            wp.Name = $"{SafeName(loc)} ({tile.X}, {tile.Y})"; // only rename names G-Core made itself
                        wp.Location = loc.NameOrUniqueName;
                        wp.X = tile.X;
                        wp.Y = tile.Y;
                        mod.SaveConfig();
                        mod.RebuildMenu();
                        Game1.playSound("newRecipe");
                    }, "newRecipe"),
                    Do("Delete", () =>
                    {
                        Waypoints(mod).Remove(wp);
                        mod.SaveConfig();
                        mod.RebuildMenu();
                    }, "trashcan"))
                { Description = Tr.F($"Waypoint in {wp.Location} at tile {wp.X}, {wp.Y}. Move here puts it where you're standing now."), Keywords = "waypoint edit move " + wp.Location };
            }

            foreach (var row in UnlockRows())
                yield return row;

            yield return new HeaderOption("Locations");
            yield return new NoteOption("tp.progressnote", "Opening new places early (railroad, island boat, desert bus and more) is on the Progress tab, under Unlocks.");
            yield return new ActionsOption("tp.arrival", "Arrival spot here",
                Do("Use my spot", () =>
                {
                    var loc = Game1.currentLocation;
                    if (loc == null)
                        return;
                    var tile = Game1.player.TilePoint;
                    mod.Config.ArrivalSpots[loc.NameOrUniqueName] = new Waypoint { Name = SafeName(loc), Location = loc.NameOrUniqueName, X = tile.X, Y = tile.Y };
                    mod.SaveConfig();
                    mod.RebuildMenu();
                    Game1.playSound("newRecipe");
                }, "newRecipe"),
                Do("Reset", () =>
                {
                    var loc = Game1.currentLocation;
                    if (loc != null && mod.Config.ArrivalSpots.Remove(loc.NameOrUniqueName))
                    {
                        mod.SaveConfig();
                        mod.RebuildMenu();
                    }
                }, "trashcan"))
            {
                DynamicLabel = () =>
                {
                    var loc = Game1.currentLocation;
                    if (loc == null)
                        return "Arrival spot here";
                    return mod.Config.ArrivalSpots.TryGetValue(loc.NameOrUniqueName, out var s)
                        ? Tr.F($"Arrival in {SafeName(loc)}: your spot ({s.X}, {s.Y})")
                        : Tr.F($"Arrival in {SafeName(loc)}: automatic");
                },
                Description = "If teleporting to the place you're in puts you somewhere odd (some expansion maps), stand where you'd like to arrive and press Use my spot. Teleports to this place then land there, in every save. Reset goes back to the automatic spot.",
                Keywords = "arrival spot teleport fix warp location edit coordinates expansion",
                Icon = "waypointedit",
            };
            foreach (var loc in AllLocations())
            {
                if (IsReachable(loc))
                    yield return new LocationOption(loc);
            }
        }

        /************ self-check ************/

        /// <summary>Console command gcore_warpcheck: works out the arrival tile for every location and lists the ones where it isn't solid, walkable ground.</summary>
        public static void CheckAll(StardewModdingAPI.IMonitor log)
        {
            if (!Context.IsWorldReady)
            {
                log.Log("Load a save first.", LogLevel.Info);
                return;
            }
            int ok = 0, custom = 0, backstage = 0;
            var bad = new List<string>();
            var hidden = new List<string>();
            var all = AllLocations();
            var warpedInto = new HashSet<string>(all.SelectMany(l => l.warps.Select(w => w.TargetName)));
            foreach (var loc in all)
            {
                try
                {
                    if (ModEntry.Instance.Config.ArrivalSpots.ContainsKey(loc.NameOrUniqueName))
                    {
                        custom++;
                        continue;
                    }
                    if (IsBackstage(loc.NameOrUniqueName))
                        backstage++;
                    else if (TryEntryTile(loc, out var tile))
                        ok++;
                    else if (warpedInto.Contains(loc.NameOrUniqueName))
                        bad.Add($"{SafeName(loc)} [{loc.NameOrUniqueName}] -> tile {tile.X}, {tile.Y}");
                    else
                        hidden.Add($"{SafeName(loc)} [{loc.NameOrUniqueName}]");
                }
                catch (Exception ex)
                {
                    bad.Add($"{loc.NameOrUniqueName}: error {ex.Message}");
                }
            }
            log.Log($"Teleport check: {ok} places fine, {custom} with your own arrival spot, {backstage} behind-the-scenes rooms and stages left out, {hidden.Count} more cutscene-only maps left out of the list, {bad.Count} that need a look.", LogLevel.Info);
            foreach (string line in hidden)
                log.Log("  left out: " + line, LogLevel.Info);
            foreach (string line in bad)
                log.Log("  needs a look: " + line, LogLevel.Warn);
        }

        /************ unlock places ************/

        /// <summary>Our own flag so the railroad stays open after a reload (the game keeps that state only in memory before Summer 3).</summary>
        private const string RailroadFlag = "K4rthus.ValleyTools_RailroadOpen";

        private sealed record Place(string Key, string Name, string Icon, Func<bool> Unlocked, Action Unlock, string Description);

        private static bool MasterMail(string id) => Game1.MasterPlayer.mailReceived.Contains(id);

        private static void MailEveryone(string id)
        {
            if (!Game1.player.mailReceived.Contains(id))
                Game1.player.mailReceived.Add(id);
            Game1.player.team.RequestSetMail(PlayerActionTarget.All, id, MailType.Received, add: true);
        }

        private static Netcode.NetBool? RailroadBlock()
            => Game1.getLocationFromName("Mountain") is Mountain mountain
                ? HarmonyLib.AccessTools.Field(typeof(Mountain), "railroadAreaBlocked")?.GetValue(mountain) as Netcode.NetBool
                : null;

        private static ResourceClump? SecretWoodsLog()
            => Game1.getLocationFromName("Forest") is Forest forest
                ? forest.resourceClumps.FirstOrDefault(c => c.parentSheetIndex.Value == ResourceClump.hollowLogIndex && c.Tile.X < 4 && c.Tile.Y < 10)
                : null;

        /// <summary>Called each morning (and after loading): keeps the railroad open if we opened it early.</summary>
        public static void ReapplyUnlocks()
        {
            if (!Ui.IsHost || !MasterMail(RailroadFlag))
                return;
            var block = RailroadBlock();
            if (block != null && block.Value)
                block.Value = false;
        }

        private static IEnumerable<Place> Places() => new[]
        {
            new Place("desert", "Bus to the desert", "sun",
                () => MasterMail("ccVault"),
                () => MailEveryone("ccVault"),
                "Repairs the bus (Pam drives from tomorrow). The game uses the Vault reward flag for this, so the Vault counts as rewarded; its bundles stay as they are. Can't be undone."),
            new Place("island", "Ginger Island boat", "unlock",
                () => MasterMail("willyBoatFixed") && Game1.player.mailReceived.Contains("willyBackRoomInvitation"),
                () =>
                {
                    MailEveryone("willyBackRoomInvitation");
                    MailEveryone("willyBoatTicketMachine");
                    MailEveryone("willyBoatHull");
                    MailEveryone("willyBoatAnchor");
                    if (!Game1.player.mailReceived.Contains("willyBoatFixed"))
                        Game1.player.mailReceived.Add("willyBoatFixed");
                },
                "Opens Willy's back room and fixes the boat (hull, anchor and ticket machine), so you can buy a ticket. Can't be undone."),
            new Place("railroad", "Railroad", "boulder",
                () => !(RailroadBlock()?.Value ?? false),
                () =>
                {
                    if (!Game1.player.mailReceived.Contains(RailroadFlag))
                        Game1.player.mailReceived.Add(RailroadFlag);
                    var block = RailroadBlock();
                    if (block != null)
                        block.Value = false;
                },
                "Clears the rocks on the mountain path, like the Summer 3 earthquake. Kept open on this save by Stardew G-Core until the game opens it for good; Close again blocks it until then."),
            new Place("woods", "Secret Woods", "axe",
                () => SecretWoodsLog() == null,
                () =>
                {
                    var log = SecretWoodsLog();
                    if (log != null && Game1.getLocationFromName("Forest") is Forest forest)
                        forest.resourceClumps.Remove(log);
                },
                "Removes the large log in the Cindersap Forest. You don't get the hardwood it would drop. Can't be undone."),
            new Place("witch", "Witch's Hut", "potion",
                () => (MasterMail("witchStatueGone") || (Game1.getLocationFromName("Railroad") as Railroad)?.witchStatueGone.Value == true) && MasterMail("henchmanGone"),
                () =>
                {
                    if (Game1.getLocationFromName("Railroad") is Railroad railroad)
                        railroad.witchStatueGone.Value = true;
                    if (!Game1.player.mailReceived.Contains("witchStatueGone"))
                        Game1.player.mailReceived.Add("witchStatueGone");
                    Game1.netWorldState.Value.IsGoblinRemoved = true;
                    Game1.player.removeQuest("27");
                    MailEveryone("henchmanGone");
                    var swamp = Game1.getLocationFromName("WitchSwamp");
                    if (swamp != null)
                    {
                        swamp.characters.RemoveWhere(npc => npc.Name == "Henchman");
                        swamp.removeTile(20, 29, "Buildings");
                    }
                },
                "Lifts the railroad statue (as the Dark Talisman does) and sends the goblin guard away (as Void Mayonnaise does). Can't be undone."),
            new Place("quarry", "Quarry", "hammer",
                () => MasterMail("ccCraftsRoom"),
                () =>
                {
                    MailEveryone("ccCraftsRoom");
                    if (Game1.currentLocation is Mountain mountain)
                    {
                        var restored = HarmonyLib.AccessTools.Field(typeof(Mountain), "bridgeRestored");
                        if (restored?.GetValue(mountain) is false)
                            HarmonyLib.AccessTools.Method(typeof(Mountain), "restoreBridge")?.Invoke(mountain, null);
                    }
                },
                "Repairs the mountain bridge. The game uses the Crafts Room reward flag for this, so the Crafts Room counts as rewarded; its bundles stay as they are. Can't be undone."),
        };

        /// <summary>"Close again": undo our early railroad unlock (only before the game opens the railroad itself).</summary>
        private static ActionsOption.Act RelockRailroad() => new(() => "Close again", () =>
        {
            Game1.player.mailReceived.Remove(RailroadFlag);
            Game1.player.team.RequestSetMail(PlayerActionTarget.All, RailroadFlag, MailType.Received, add: false);
            var block = RailroadBlock();
            if (block != null)
                block.Value = true;
            Game1.addHUDMessage(new HUDMessage(Tr.T("The railroad path is blocked again.")) { noIcon = true });
        }, () => MasterMail(RailroadFlag) && Game1.stats.DaysPlayed < 31);

        private static IEnumerable<MenuOption> UnlockRows()
        {
            yield return new HeaderOption("Unlock places");
            foreach (var place in Places())
            {
                var p = place;
                yield return new ActionsOption("tp.unlock." + p.Key, p.Name,
                    new Act(() => Safe(p.Unlocked) ? "Unlocked" : "Unlock", () =>
                    {
                        if (Safe(p.Unlocked))
                            return;
                        try
                        {
                            p.Unlock();
                            Game1.addHUDMessage(new HUDMessage(Tr.F($"{p.Name} unlocked.")) { noIcon = true });
                        }
                        catch (Exception ex)
                        {
                            Game1.showRedMessage(Tr.F($"Couldn't unlock {p.Name}."));
                            ModEntry.Instance.Monitor.Log($"Unlocking {p.Name} failed:\n{ex}", LogLevel.Error);
                        }
                    }, () => !Safe(p.Unlocked), "secret1"),
                    p.Key == "railroad" ? RelockRailroad() : null!)
                {
                    Icon = p.Icon,
                    HostOnly = true,
                    Description = p.Description,
                    Keywords = "unlock access open place " + p.Key,
                };
            }
            yield return new NoteOption("tp.unlock.note", "Wizard's basement needs 4 hearts with the Wizard; the movie theater is under Bundles on this page.");
        }

        private static bool Safe(Func<bool> check)
        {
            try
            {
                return check();
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>A location row: click to preview it, "Go" to warp. In the Book it is a grid tile (pin and name on up to two lines,
    /// centred): click to preview it on the picture page, double-click (or the action key / A while it has the focus) to warp.</summary>
    internal sealed class LocationOption : MenuOption
    {
        private const double DoubleClickMs = 450;
        private const int TileIcon = 36;

        /// <summary>The tile clicked last and when, for double-clicks.</summary>
        private static string? lastClicked;
        private static double lastClickTime = -1;

        private readonly string name;
        // the tile's name wrapped to its width (rebuilt only when the width changes)
        private int wrapWidth = -1;
        private string line1 = "", line2 = "";
        private int line1Width, line2Width;

        public LocationOption(GameLocation loc) : base("tp.loc." + loc.NameOrUniqueName, TeleportFeatures.SafeName(loc))
        {
            this.name = loc.NameOrUniqueName;
            this.Description = loc.isStructure.Value ? Tr.F($"Building interior ({this.name}). Click to preview.") : Tr.F($"{this.name}. Click to preview.");
            this.Keywords = this.name;
        }

        public override int Height => 64;
        public override bool Tileable => true;
        public override bool Highlighted => TeleportFeatures.Selected == this.name;

        /// <summary>Row only: at the end of the controls (tiles have no button).</summary>
        private Rectangle Go => new(this.ControlRight - 76, this.Bounds.Center.Y - 22, 72, 44);

        protected override void DrawLabel(SpriteBatch b, bool enabled)
        {
            if (this.AsTile)
            {
                this.DrawTile(b, enabled);
                return;
            }
            if (TeleportFeatures.Selected == this.name)
                Ui.Fill(b, new Rectangle(this.Bounds.X + 2, this.Bounds.Y + 6, 6, this.Bounds.Height - 12), new Color(150, 80, 190));
            this.DrawIconAndLabel(b, this.Label, this.Go.X - 12, enabled);
        }

        /// <summary>Book tile: the pin, then the name on up to two lines, all centred (the menu draws the card and its highlight).</summary>
        private void DrawTile(SpriteBatch b, bool enabled)
        {
            var r = this.Bounds;
            int width = r.Width - 20;
            if (width != this.wrapWidth)
            {
                this.wrapWidth = width;
                string[] parts = Game1.parseText(this.Label, Game1.smallFont, width).Split('\n');
                this.line1 = Ui.Fit(parts[0], width);
                this.line2 = parts.Length > 1 ? Ui.Fit(string.Join(" ", parts, 1, parts.Length - 1), width) : "";
                this.line1Width = (int)Game1.smallFont.MeasureString(this.line1).X;
                this.line2Width = this.line2.Length > 0 ? (int)Game1.smallFont.MeasureString(this.line2).X : 0;
            }
            int lineHeight = Game1.smallFont.LineSpacing;
            int text = lineHeight * (this.line2.Length > 0 ? 2 : 1);
            int icon = Math.Clamp(r.Height - 14 - text, 16, TileIcon);
            int block = icon + 6 + text;
            int y = r.Y + Math.Max(4, (r.Height - block) / 2);
            if (this.Icon != null)
                Ui.IconAt(b, this.Icon, r.Center.X - icon / 2, y, icon, enabled ? null : Color.Gray * 0.7f);
            y += icon + 6;
            Color ink = enabled ? Game1.textColor : Ui.Disabled;
            Utility.drawTextWithShadow(b, this.line1, Game1.smallFont, new Vector2(r.Center.X - this.line1Width / 2, y), ink);
            if (this.line2.Length > 0)
                Utility.drawTextWithShadow(b, this.line2, Game1.smallFont, new Vector2(r.Center.X - this.line2Width / 2, y + lineHeight), ink);
        }

        protected override void DrawControl(SpriteBatch b, Point mouse, bool enabled)
        {
            if (!this.AsTile)
                Ui.Button(b, this.Go, "Go", this.Go.Contains(mouse), enabled);
        }

        private GameLocation? Location => Game1.getLocationFromName(this.name);

        public override void OnClick(int x, int y)
        {
            if (this.AsTile)
            {
                // a second click on the same tile soon after the first teleports
                double now = Game1.currentGameTime?.TotalGameTime.TotalMilliseconds ?? 0;
                bool twice = lastClicked == this.name && lastClickTime >= 0 && now - lastClickTime <= DoubleClickMs;
                lastClicked = this.name;
                lastClickTime = now;
                if (twice)
                {
                    lastClicked = null;
                    this.QuickActivate();
                    return;
                }
            }
            else if (this.Go.Contains(x, y))
            {
                this.QuickActivate();
                return;
            }
            TeleportFeatures.Selected = this.name;
            Game1.playSound("smallSelect");
        }

        public override void OnAdjust(int direction) => TeleportFeatures.Selected = this.name;

        /// <summary>Book: moving the focus onto a tile previews it, so the action key / A then teleports to what the page shows.</summary>
        public override void OnFocused()
        {
            if (this.AsTile)
                TeleportFeatures.Selected = this.name;
        }

        public override bool QuickActivate()
        {
            var loc = this.Location;
            if (loc != null)
                TeleportFeatures.WarpTo(loc);
            return true;
        }

        public override Point FocusPoint => this.AsTile ? this.Bounds.Center : new(this.Bounds.X + 60, this.Bounds.Center.Y);
    }

    /// <summary>Renders a map of the selected location from the game's own tilesheets. Classic: a small card beside the list.
    /// Book: the whole left page: the name, the map as large as the page allows, an info line and the actions ("Teleport here"
    /// and a bookmark star), or a friendly empty state before anything is picked.</summary>
    internal sealed class TeleportPreview : IPreviewPanel
    {
        private static readonly Point ClassicSize = new(400, 360);
        // Book picture page
        private const int NameHeight = 48, InfoHeight = 30, ButtonHeight = 56, Gap = 10, StarButton = 56;

        private RenderTarget2D? image;
        private string? rendered;
        private Point renderedSize;
        /// <summary>Book: the map size the left page has room for (set while drawing, rendered on the next update).</summary>
        private Point bookSize;
        private string info = "";
        /// <summary>The favourite id of the rendered location (the same id as its row's star).</summary>
        private string favId = "";
        private Rectangle warpButton;

        // Book: text and layout cached per render and page size, not per frame
        private string bookTitle = "", bookCaption = "";
        private int renderVersion, laidVersion = -1;
        private Rectangle laidArea;
        private string fittedTitle = "", caption1 = "", caption2 = "";
        private float titleScale = 1f;
        private Vector2 titlePos, caption1Pos, caption2Pos;
        private Rectangle frame, picture, mapBox, starButton;
        // Book: empty state
        private int emptyWidth = -1;
        private string emptyTitle = "", emptyHint = "";
        private int emptyTitleWidth;
        private Point emptyHintSize;

        public void Update()
        {
            // Classic shows where you are until you pick a place; the Book shows its empty state instead
            string? want = ToolsMenu.BookTheme ? TeleportFeatures.Selected : TeleportFeatures.Selected ?? Game1.currentLocation?.NameOrUniqueName;
            Point size = ToolsMenu.BookTheme ? this.bookSize : ClassicSize;
            if (want == null || size.X <= 0 || (want == this.rendered && size == this.renderedSize))
                return;
            this.rendered = want;
            this.renderedSize = size;
            this.favId = "tp.loc." + want;
            TeleportFeatures.Selected = want;
            this.Render(Game1.getLocationFromName(want), size);
        }

        private void Render(GameLocation? loc, Point size)
        {
            this.image?.Dispose();
            this.image = null;
            this.info = "";
            this.bookTitle = loc != null ? TeleportFeatures.SafeName(loc) : "";
            this.bookCaption = "";
            this.renderVersion++;
            if (loc == null)
                return;
            try
            {
                this.image = MapImage.Render(loc, size.X, size.Y, out _, out int tw, out int th);
                this.info = Tr.F($"{tw} x {th} tiles") + (loc.IsOutdoors ? Tr.T(", outdoors") : Tr.T(", indoors"));
                this.bookCaption = $"{loc.NameOrUniqueName} - {this.info}";
            }
            catch (Exception ex)
            {
                this.image = null;
                ModEntry.Instance.LogOnce("preview-" + loc.NameOrUniqueName, $"No preview for {loc.NameOrUniqueName}: {ex.Message}");
            }
        }

        public void Draw(SpriteBatch b, Rectangle area, Point mouse)
        {
            if (ToolsMenu.BookTheme)
            {
                this.DrawBook(b, area, mouse);
                return;
            }
            Ui.Panel(b, area);
            var loc = this.rendered != null ? Game1.getLocationFromName(this.rendered) : null;
            string title = loc != null ? TeleportFeatures.SafeName(loc) : "Pick a location";
            Utility.drawTextWithShadow(b, Ui.Fit(title, area.Width - 40, Game1.dialogueFont, 0.8f), Game1.dialogueFont, new Vector2(area.X + 20, area.Y + 16), Game1.textColor, 0.8f);

            var box = new Rectangle(area.X + 20, area.Y + 68, area.Width - 40, area.Height - 68 - 120);
            Ui.Fill(b, box, new Color(60, 30, 20) * 0.25f);
            if (this.image != null)
            {
                float s = Math.Min(box.Width / (float)this.image.Width, box.Height / (float)this.image.Height);
                int w = (int)(this.image.Width * s), h = (int)(this.image.Height * s);
                b.Draw(this.image, new Rectangle(box.Center.X - w / 2, box.Center.Y - h / 2, w, h), Color.White);
            }
            else if (loc != null)
                Ui.TextMid(b, "No preview available", box, 16, Ui.Disabled);

            if (loc != null)
            {
                Ui.Text(b, Ui.Fit($"{loc.NameOrUniqueName} - {this.info}", area.Width - 40), area.X + 20, box.Bottom + 10, Ui.Disabled);
                this.warpButton = new Rectangle(area.X + 20, area.Bottom - 72, area.Width - 40, 52);
                Ui.Button(b, this.warpButton, "Teleport here", this.warpButton.Contains(mouse));
            }
            else
                this.warpButton = Rectangle.Empty;
        }

        /// <summary>Book: lay out the picture page for the page size and the current render. The map takes all the height the
        /// name, info line and buttons leave and the full page width, keeping its shape; the whole block is centred on the page
        /// so the text hugs the map instead of leaving bands around it.</summary>
        private void LayoutBook(Rectangle area)
        {
            this.laidArea = area;
            this.laidVersion = this.renderVersion;
            bool narrow = area.Width < 320;

            // info line: one line, or two on a narrow page
            int lineHeight = Game1.smallFont.LineSpacing;
            this.caption1 = this.caption2 = "";
            if (this.bookCaption.Length > 0)
            {
                string[] parts = Game1.parseText(this.bookCaption, Game1.smallFont, area.Width).Split('\n');
                this.caption1 = Ui.Fit(parts[0], area.Width);
                if (parts.Length > 1)
                    this.caption2 = Ui.Fit(string.Join(" ", parts, 1, parts.Length - 1), area.Width);
            }
            int infoHeight = Math.Max(InfoHeight, this.caption2.Length > 0 ? lineHeight * 2 + 4 : 0);

            int availH = Math.Max(40, area.Height - NameHeight - infoHeight - ButtonHeight - Gap * 3);
            int availW = area.Width;
            // ask for a render that fills the room (re-rendered only when the page size changes)
            var want = new Point(Math.Min(availW - 8, 1200), Math.Min(availH - 8, 1000));
            if (Math.Abs(want.X - this.bookSize.X) > 8 || Math.Abs(want.Y - this.bookSize.Y) > 8)
                this.bookSize = want;

            int w, h;
            if (this.image != null)
            {
                float s = Math.Min((availW - 8) / (float)this.image.Width, (availH - 8) / (float)this.image.Height);
                w = Math.Max(1, (int)(this.image.Width * s));
                h = Math.Max(1, (int)(this.image.Height * s));
            }
            else
            {
                // no map (yet): a plain frame of a sensible shape
                w = availW - 8;
                h = Math.Min(availH - 8, w * 2 / 3);
            }

            int block = NameHeight + Gap + h + 8 + Gap + infoHeight + Gap + ButtonHeight;
            int top = area.Y + Math.Max(0, (area.Height - block) / 2);

            // name (narrow pages put the star beside it)
            int nameRoom = narrow ? area.Width - StarButton - 8 : area.Width;
            this.titleScale = narrow ? 0.8f : 1f;
            this.fittedTitle = Ui.Fit(this.bookTitle.Length > 0 ? this.bookTitle : "Pick a location", nameRoom, Game1.dialogueFont, this.titleScale);
            int titleWidth = (int)(Game1.dialogueFont.MeasureString(this.fittedTitle).X * this.titleScale);
            float titleHeight = Game1.dialogueFont.MeasureString("Ay").Y * this.titleScale;
            this.titlePos = new Vector2(narrow ? area.X : area.Center.X - titleWidth / 2, top + (NameHeight - titleHeight) / 2);

            // the framed map
            this.mapBox = new Rectangle(area.X, top + NameHeight + Gap, area.Width, h + 8);
            this.frame = new Rectangle(area.Center.X - (w + 8) / 2, this.mapBox.Y, w + 8, h + 8);
            this.picture = new Rectangle(this.frame.X + 4, this.frame.Y + 4, w, h);

            // info line, centred under the map
            int cy = this.frame.Bottom + Gap + 2;
            this.caption1Pos = new Vector2(area.Center.X - (int)Game1.smallFont.MeasureString(this.caption1).X / 2, cy);
            this.caption2Pos = new Vector2(area.Center.X - (int)Game1.smallFont.MeasureString(this.caption2).X / 2, cy + lineHeight);

            // actions: "Teleport here" and the bookmark star
            int by = this.frame.Bottom + Gap + infoHeight + Gap;
            if (narrow)
            {
                this.warpButton = new Rectangle(area.X, by, area.Width, ButtonHeight);
                this.starButton = new Rectangle(area.Right - StarButton, top + (NameHeight - StarButton) / 2, StarButton, StarButton);
            }
            else
            {
                int bw = Math.Min(area.Width - StarButton - Gap, 420);
                int x0 = area.Center.X - (bw + Gap + StarButton) / 2;
                this.warpButton = new Rectangle(x0, by, bw, ButtonHeight);
                this.starButton = new Rectangle(x0 + bw + Gap, by, StarButton, ButtonHeight);
            }
        }

        /// <summary>Book: the left page is the picture page, drawn straight on the paper (no panel of its own).</summary>
        private void DrawBook(SpriteBatch b, Rectangle area, Point mouse)
        {
            if (area.Width < 80 || area.Height < 160)
            {
                this.warpButton = this.starButton = Rectangle.Empty;
                return;
            }
            string? selected = TeleportFeatures.Selected;
            if (selected == null)
            {
                this.warpButton = this.starButton = Rectangle.Empty;
                this.DrawEmpty(b, area);
                return;
            }
            if (area != this.laidArea || this.laidVersion != this.renderVersion)
                this.LayoutBook(area);
            bool ready = this.rendered == selected; // a new pick renders on the next update

            if (ready)
                Utility.drawTextWithShadow(b, this.fittedTitle, Game1.dialogueFont, this.titlePos, Game1.textColor, this.titleScale);

            Almanac.Box(b, this.frame, 4, 4, Almanac.Paper, Almanac.Outline);
            if (ready && this.image != null)
                b.Draw(this.image, this.picture, Color.White);
            else if (ready)
                Ui.TextMid(b, "No preview available", this.mapBox, Math.Max(16, (this.mapBox.Width - (int)Ui.Measure(Tr.T("No preview available")).X) / 2), Almanac.Muted);
            if (!ready)
                return;

            if (this.caption1.Length > 0)
                Almanac.Small(b, this.caption1, (int)this.caption1Pos.X, (int)this.caption1Pos.Y, Almanac.Muted);
            if (this.caption2.Length > 0)
                Almanac.Small(b, this.caption2, (int)this.caption2Pos.X, (int)this.caption2Pos.Y, Almanac.Muted);

            Ui.Button(b, this.warpButton, "Teleport here", this.warpButton.Contains(mouse), true, false, this.warpButton.Width >= 240 ? "teleport" : null);
            bool fav = ModEntry.Instance.Config.Favourites.Contains(this.favId);
            bool overStar = this.starButton.Contains(mouse);
            StardewValley.Menus.IClickableMenu.drawTextureBox(b, Game1.mouseCursors, Ui.ButtonBox, this.starButton.X, this.starButton.Y, this.starButton.Width, this.starButton.Height, overStar ? Color.Wheat : Color.White, 4f, false, -1f);
            Ui.IconAt(b, fav ? "star" : "star_empty", this.starButton.Center.X - 16, this.starButton.Center.Y - 16, 32, Color.White * (fav || overStar ? 1f : 0.6f));
        }

        /// <summary>Book: nothing picked yet: the page's icon, "Pick a location" and a short hint, centred on the page.</summary>
        private void DrawEmpty(SpriteBatch b, Rectangle area)
        {
            const int icon = 96;
            if (area.Width != this.emptyWidth)
            {
                this.emptyWidth = area.Width;
                this.emptyTitle = Ui.Fit("Pick a location", area.Width, Game1.dialogueFont);
                this.emptyTitleWidth = (int)Game1.dialogueFont.MeasureString(this.emptyTitle).X;
                this.emptyHint = Game1.parseText(Tr.T("Click a place on the right page to see its map here. Double-click a place to go straight there."), Game1.smallFont, Math.Max(80, Math.Min(area.Width - 24, 460)));
                var size = Game1.smallFont.MeasureString(this.emptyHint);
                this.emptyHintSize = new Point((int)size.X, (int)size.Y);
            }
            int titleHeight = (int)Game1.dialogueFont.MeasureString("Ay").Y;
            int block = icon + 16 + titleHeight + 10 + this.emptyHintSize.Y;
            int y = area.Y + Math.Max(0, (area.Height - block) / 2);
            Ui.IconAt(b, "teleport", area.Center.X - icon / 2, y, icon, Color.White * 0.85f);
            y += icon + 16;
            Utility.drawTextWithShadow(b, this.emptyTitle, Game1.dialogueFont, new Vector2(area.Center.X - this.emptyTitleWidth / 2, y), Game1.textColor);
            y += titleHeight + 10;
            Almanac.Small(b, this.emptyHint, area.Center.X - this.emptyHintSize.X / 2, y, Almanac.Muted);
        }

        public string? Click(int x, int y, Rectangle area)
        {
            if (this.warpButton.Contains(x, y) && this.rendered != null && (!ToolsMenu.BookTheme || this.rendered == TeleportFeatures.Selected))
            {
                var loc = Game1.getLocationFromName(this.rendered);
                if (loc != null)
                    TeleportFeatures.WarpTo(loc);
                return null;
            }
            if (ToolsMenu.BookTheme && this.starButton.Contains(x, y) && this.rendered != null && this.rendered == TeleportFeatures.Selected)
                return this.favId;
            return null;
        }

        public string? HoverText(int x, int y)
        {
            if (!ToolsMenu.BookTheme || !this.starButton.Contains(x, y) || this.rendered == null)
                return null;
            return ModEntry.Instance.Config.Favourites.Contains(this.favId) ? Tr.T("Remove from favourites") : Tr.T("Add to favourites");
        }

        public void Dispose()
        {
            this.image?.Dispose();
            this.image = null;
            this.rendered = null;
            this.renderedSize = Point.Zero;
            this.laidVersion = -1;
            this.emptyWidth = -1;
        }
    }
}
