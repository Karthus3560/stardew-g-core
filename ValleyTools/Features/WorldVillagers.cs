using ValleyTools.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;

namespace ValleyTools.Features
{
    /// <summary>Villager helpers for the World page: pick a villager, bring them to you or go to them.</summary>
    internal static class WorldVillagers
    {
        /// <summary>Internal name of the villager picked on the page.</summary>
        public static string? Selected;

        private static List<(string Name, string Display)> cache = new();

        /// <summary>The villager list as of the last <see cref="Refresh"/> (the page's choice row keeps the same order).</summary>
        public static List<(string Name, string Display)> List() => cache;

        /// <summary>Re-read every villager currently in the world, sorted by display name. Called when the page is built.</summary>
        public static List<(string Name, string Display)> Refresh()
        {
            var seen = new HashSet<string>();
            var list = new List<(string, string)>();
            var where = new Dictionary<string, GameLocation>();
            Utility.ForEachVillager(npc =>
            {
                // skip villagers an expansion keeps out of sight until their story starts (SVE warp rooms, Ridgeside's hidden rooms)
                // and placeholder ones with no name yet ("???")
                if (npc.currentLocation == null || TeleportFeatures.IsBackstage(npc.currentLocation.NameOrUniqueName))
                    return true;
                string shown = string.IsNullOrWhiteSpace(npc.displayName) ? npc.Name : npc.displayName;
                if (shown.Contains("???") || shown.Contains("no translation"))
                    return true;
                if (seen.Add(npc.Name))
                {
                    list.Add((npc.Name, shown));
                    where[npc.Name] = npc.currentLocation;
                }
                return true;
            });
            // two villagers with the same name (SVE's own Marlon, Gunther or Dwarf next to the game's):
            // the expansion's copy shows its longer id ("Gunther Silvian", "Marlon Fay"), and any still alike get where they are
            for (int pass = 0; pass < 2; pass++)
            {
                var twice = list.GroupBy(p => p.Item2, StringComparer.CurrentCultureIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
                for (int i = 0; i < list.Count; i++)
                {
                    var (id, shown) = list[i];
                    if (!twice.Contains(shown))
                        continue;
                    if (pass == 0 && !string.Equals(id, shown, StringComparison.OrdinalIgnoreCase))
                        list[i] = (id, TeleportFeatures.Prettify(id));
                    else if (pass == 1)
                        list[i] = (id, $"{shown} ({TeleportFeatures.SafeName(where[id])})");
                }
            }
            cache = list.OrderBy(p => p.Item2, StringComparer.CurrentCultureIgnoreCase).ToList();
            return cache;
        }

        /************ search ************/

        /// <summary>What was typed in Find villager (kept while the menu rebuilds its rows).</summary>
        public static string Query = "";
        private static List<string> matches = new();
        private static int matchIndex;

        /// <summary>Pick the best match for the typed text: names that start with it first, then names that contain it.</summary>
        public static void Find(string text)
        {
            Query = text ?? "";
            string q = Query.Trim();
            matches = new();
            matchIndex = 0;
            if (q.Length == 0)
                return;
            var list = List();
            matches = list
                .Where(p => p.Display.StartsWith(q, StringComparison.CurrentCultureIgnoreCase) || p.Name.StartsWith(q, StringComparison.OrdinalIgnoreCase))
                .Concat(list.Where(p => p.Display.Contains(q, StringComparison.CurrentCultureIgnoreCase) || p.Name.Contains(q, StringComparison.OrdinalIgnoreCase)))
                .Select(p => p.Name)
                .Distinct()
                .ToList();
            if (matches.Count > 0)
                Selected = matches[0];
        }

        /// <summary>Tab while typing: the next villager that matches.</summary>
        public static void NextMatch()
        {
            if (matches.Count == 0)
                return;
            matchIndex = (matchIndex + 1) % matches.Count;
            Selected = matches[matchIndex];
            Game1.playSound("shiny4");
        }

        /// <summary>Enter while typing: go to the match (Shift+Enter summons, host only).</summary>
        public static void Submit(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return;
            if (matches.Count == 0)
            {
                Game1.playSound("cancel");
                return;
            }
            var kb = Microsoft.Xna.Framework.Input.Keyboard.GetState();
            bool shift = kb.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.LeftShift) || kb.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.RightShift);
            if (shift && Context.IsMainPlayer)
                Summon();
            else
                GoTo();
        }

        public static string FindLabel()
        {
            if (string.IsNullOrWhiteSpace(Query))
                return "Find villager";
            if (matches.Count == 0)
                return "Find villager: no match";
            return matches.Count == 1 ? Tr.T("Find villager: 1 match") : Tr.F($"Find villager: {matchIndex + 1} of {matches.Count}");
        }

        public static void Forget()
        {
            cache = new();
            Query = "";
            matches = new();
        }

        public static int SelectedIndex()
        {
            var list = List();
            if (list.Count == 0)
                return -1;
            int i = list.FindIndex(p => p.Name == Selected);
            if (i < 0)
            {
                Selected = list[0].Name;
                i = 0;
            }
            return i;
        }

        public static void Select(int index)
        {
            var list = List();
            if (index >= 0 && index < list.Count)
                Selected = list[index].Name;
        }

        public static NPC? Current()
        {
            SelectedIndex();
            return Selected == null ? null : Game1.getCharacterFromName(Selected, mustBeVillager: true);
        }

        public static string Where(NPC? npc)
        {
            if (npc?.currentLocation == null)
                return "nowhere right now";
            string place = npc.currentLocation.DisplayName;
            return string.IsNullOrWhiteSpace(place) ? npc.currentLocation.NameOrUniqueName : place;
        }

        private static bool Busy()
        {
            if (Game1.eventUp || Game1.CurrentEvent != null || Game1.isFestival() || Game1.player.passedOut)
            {
                Game1.showRedMessage(Tr.T("Not during an event or festival."));
                return true;
            }
            return false;
        }

        /// <summary>A tile next to <paramref name="center"/> a character can stand on, nearest first.</summary>
        private static Point FreeTileNear(GameLocation loc, Point center, Point avoid)
        {
            for (int r = 1; r <= 3; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r)
                            continue;
                        var t = new Vector2(center.X + dx, center.Y + dy);
                        if (t.X == avoid.X && t.Y == avoid.Y)
                            continue;
                        if (loc.isTileOnMap(t) && loc.isTilePassable(t) && !loc.IsTileOccupiedBy(t) && !loc.isWaterTile((int)t.X, (int)t.Y))
                            return new Point((int)t.X, (int)t.Y);
                    }
                }
            }
            return center;
        }

        /// <summary>Warp the villager next to the player and drop the rest of their day's route, the way the game does after a festival.</summary>
        public static void Summon()
        {
            var npc = Current();
            var loc = Game1.player.currentLocation;
            if (npc == null || loc == null)
            {
                Game1.showRedMessage(Tr.T("Pick a villager first."));
                return;
            }
            if (Busy())
                return;
            if (loc.IsTemporary || loc is MineShaft || loc is VolcanoDungeon)
            {
                // temporary levels are thrown away, and anyone inside them with it
                Game1.showRedMessage(Tr.T("Villagers can't be brought into the mines or other temporary areas."));
                return;
            }
            var tile = FreeTileNear(loc, Game1.player.TilePoint, Game1.player.TilePoint);
            npc.doingEndOfRouteAnimation.Value = false;
            npc.nextEndOfRouteMessage = null;
            npc.endOfRouteMessage.Value = null;
            npc.controller = null;
            npc.temporaryController = null;
            npc.queuedSchedulePaths.Clear();
            npc.isSleeping.Value = false;
            npc.Sprite?.StopAnimation();
            npc.Halt();
            Game1.warpCharacter(npc, loc, new Vector2(tile.X, tile.Y));
            npc.ignoreScheduleToday = true;
            npc.faceGeneralDirection(Utility.PointToVector2(Game1.player.StandingPixel), 0, false);
            Game1.activeClickableMenu?.exitThisMenu(false);
            Game1.playSound("wand");
            Game1.addHUDMessage(new HUDMessage(Tr.F($"{npc.displayName} is here. They'll stay off their schedule until tomorrow.")) { noIcon = true });
        }

        /// <summary>Warp the player next to the villager.</summary>
        public static void GoTo()
        {
            var npc = Current();
            var loc = npc?.currentLocation;
            if (npc == null || loc == null)
            {
                Game1.showRedMessage(Tr.T("That villager isn't anywhere you can go right now."));
                return;
            }
            if (Busy())
                return;
            var tile = FreeTileNear(loc, npc.TilePoint, npc.TilePoint);
            Game1.activeClickableMenu?.exitThisMenu(false);
            Game1.playSound("wand");
            Game1.warpFarmer(loc.NameOrUniqueName, tile.X, tile.Y, 2, loc.isStructure.Value);
        }
    }
}
