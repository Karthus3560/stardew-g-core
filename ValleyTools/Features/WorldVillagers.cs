using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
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
            Utility.ForEachVillager(npc =>
            {
                if (npc.currentLocation != null && seen.Add(npc.Name))
                    list.Add((npc.Name, string.IsNullOrWhiteSpace(npc.displayName) ? npc.Name : npc.displayName));
                return true;
            });
            cache = list.OrderBy(p => p.Item2, StringComparer.CurrentCultureIgnoreCase).ToList();
            return cache;
        }

        public static void Forget()
        {
            cache = new();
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
                Game1.showRedMessage("Not during an event or festival.");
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
                Game1.showRedMessage("Pick a villager first.");
                return;
            }
            if (Busy())
                return;
            if (loc.IsTemporary || loc is MineShaft || loc is VolcanoDungeon)
            {
                // temporary levels are thrown away, and anyone inside them with it
                Game1.showRedMessage("Villagers can't be brought into the mines or other temporary areas.");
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
            Game1.addHUDMessage(new HUDMessage($"{npc.displayName} is here. They'll stay off their schedule until tomorrow.") { noIcon = true });
        }

        /// <summary>Warp the player next to the villager.</summary>
        public static void GoTo()
        {
            var npc = Current();
            var loc = npc?.currentLocation;
            if (npc == null || loc == null)
            {
                Game1.showRedMessage("That villager isn't anywhere you can go right now.");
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
