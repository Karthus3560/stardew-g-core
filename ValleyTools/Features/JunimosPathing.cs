using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using StardewValley;

namespace ValleyTools.Features
{
    /// <summary>Walking around things: the crew goes straight when nothing is in the way, otherwise follows an A* route
    /// over tiles you could walk on yourself (no water, buildings, fences, trees, rocks or placed objects). Routes are planned a few per tick
    /// and refreshed when the goal moves or every few seconds.</summary>
    internal sealed partial class JunimosModule
    {
        private const int MaxSearch = 3500;     // tiles explored per route
        private const int RoutesPerTick = 2;
        private const int RouteRefresh = 150;   // ticks

        private readonly Dictionary<Point, bool> walkable = new();
        private GameLocation? walkableLocation;
        private int walkableTick = -1000;
        private int routeBudget;
        private int routeBudgetTick = -1;

        private static Point TileOf(Vector2 pixel) => new((int)Math.Floor(pixel.X / Game1.tileSize), (int)Math.Floor(pixel.Y / Game1.tileSize));
        private static Vector2 Center(Point tile) => new(tile.X * Game1.tileSize + 32, tile.Y * Game1.tileSize + 36);

        private bool Walkable(GameLocation location, Point tile)
        {
            if (this.walkableLocation != location || Game1.ticks - this.walkableTick > 90 || Game1.ticks < this.walkableTick)
            {
                this.walkable.Clear();
                this.walkableLocation = location;
                this.walkableTick = Game1.ticks;
            }
            if (this.walkable.TryGetValue(tile, out bool ok))
                return ok;
            var v = new Vector2(tile.X, tile.Y);
            ok = location.isTileOnMap(tile.X, tile.Y) && !OpenWater(location, tile)
                 && !location.IsTileBlockedBy(v, CollisionMask.All & ~(CollisionMask.Farmers | CollisionMask.Characters), CollisionMask.All)
                 && !Collides(location, tile);
            this.walkable[tile] = ok;
            return ok;
        }

        /// <summary>Water without a bridge over it (a bridge is a tile on the Buildings layer you can walk on).</summary>
        private static bool OpenWater(GameLocation location, Point tile)
            => location.isWaterTile(tile.X, tile.Y) && !location.hasTileAt(tile.X, tile.Y, "Buildings");

        /// <summary>The game's own collision check, the one that stops you: map tiles, buildings, bushes, furniture, parked cars.</summary>
        private static bool Collides(GameLocation location, Point tile)
        {
            try
            {
                var box = new Rectangle(tile.X * Game1.tileSize + 16, tile.Y * Game1.tileSize + 16, 32, 32);
                return location.isCollidingPosition(box, Game1.viewport, isFarmer: false, damagesFarmer: 0, glider: false, character: null,
                    pathfinding: true, projectile: false, ignoreCharacterRequirement: true, skipCollisionEffects: true);
            }
            catch (Exception ex)
            {
                ModEntry.Instance.LogOnce("onionling-collision-" + location.NameOrUniqueName, $"Onionling collision check in {location.NameOrUniqueName} failed: {ex.Message}");
                return location.isWaterTile(tile.X, tile.Y);
            }
        }

        /// <summary>Whether a straight walk is clear, ignoring the start and end tiles (the target itself may be a tree or rock).</summary>
        private bool ClearLine(GameLocation location, Vector2 from, Vector2 to)
        {
            Point start = TileOf(from), end = TileOf(to);
            Vector2 d = to - from;
            float len = d.Length();
            if (len < 1f)
                return true;
            Vector2 side = new Vector2(-d.Y, d.X) / len * 12f;
            int steps = (int)(len / 8f) + 1;
            for (int i = 1; i < steps; i++)
            {
                Vector2 p = from + d * (i / (float)steps);
                foreach (var q in new[] { p, p + side, p - side })
                {
                    Point t = TileOf(q);
                    if (t != start && t != end && !this.Walkable(location, t))
                        return false;
                }
            }
            return true;
        }

        /// <summary>Where to head next on the way to the goal: the goal itself, a route tile, the current spot while
        /// waiting for a route, or null when there is no way on foot.</summary>
        private Vector2? NextWaypoint(GameLocation location, Junimo j, Vector2 goal, float reach)
        {
            Point from = TileOf(j.Pos), to = TileOf(goal);
            if (from == to || this.ClearLine(location, j.Pos, goal))
            {
                j.Path = null;
                j.PathFailed = false;
                return goal;
            }

            bool stale = j.PathGoal != to || Game1.ticks - j.PathTick > RouteRefresh || Game1.ticks < j.PathTick
                         || (j.Path != null && j.Path.Count == 0);
            if (stale)
            {
                if (this.routeBudgetTick != Game1.ticks)
                {
                    this.routeBudgetTick = Game1.ticks;
                    this.routeBudget = RoutesPerTick;
                }
                if (this.routeBudget <= 0)
                    return j.Path is { Count: > 0 } old ? Center(old[0]) : j.Pos;
                this.routeBudget--;
                j.Path = this.FindRoute(location, from, to, goal, reach);
                j.PathGoal = to;
                j.PathTick = Game1.ticks;
                j.PathFailed = j.Path == null;
            }
            if (j.PathFailed || j.Path == null)
                return null;

            while (j.Path.Count > 0 && Vector2.Distance(j.Pos, Center(j.Path[0])) < 10f)
                j.Path.RemoveAt(0);
            // skip ahead to the farthest route tile it can walk to in a straight line
            for (int k = Math.Min(j.Path.Count - 1, 6); k > 0; k--)
            {
                if (this.ClearLine(location, j.Pos, Center(j.Path[k])))
                {
                    j.Path.RemoveRange(0, k);
                    break;
                }
            }
            return j.Path.Count == 0 ? goal : Center(j.Path[0]);
        }

        private static readonly Point[] Steps =
        {
            new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(1, -1), new(-1, 1), new(-1, -1),
        };

        /// <summary>A* over tiles (8 directions, no cutting corners). Ends on the goal tile, or when the goal itself is
        /// blocked (a tree, a rock) on a tile next to it that is close enough to work from.</summary>
        private List<Point>? FindRoute(GameLocation location, Point from, Point to, Vector2 goal, float reach)
        {
            bool goalOpen = this.Walkable(location, to);
            var open = new PriorityQueue<Point, float>();
            var cost = new Dictionary<Point, float> { [from] = 0f };
            var came = new Dictionary<Point, Point>();
            open.Enqueue(from, 0f);
            int explored = 0;
            while (open.TryDequeue(out var cur, out _))
            {
                bool there = cur == to || (!goalOpen && Math.Abs(cur.X - to.X) <= 1 && Math.Abs(cur.Y - to.Y) <= 1
                                                           && Vector2.Distance(Center(cur), goal) <= Math.Max(reach, 40f) + 27f);
                if (there)
                {
                    var route = new List<Point>();
                    for (var p = cur; p != from; p = came[p])
                        route.Add(p);
                    route.Reverse();
                    return route;
                }
                if (++explored > MaxSearch)
                    return null;
                float here = cost[cur];
                foreach (var s in Steps)
                {
                    var next = new Point(cur.X + s.X, cur.Y + s.Y);
                    if (!this.Walkable(location, next))
                        continue;
                    bool diagonal = s.X != 0 && s.Y != 0;
                    if (diagonal && (!this.Walkable(location, new Point(cur.X + s.X, cur.Y)) || !this.Walkable(location, new Point(cur.X, cur.Y + s.Y))))
                        continue;
                    float c = here + (diagonal ? 1.414f : 1f);
                    if (cost.TryGetValue(next, out float known) && known <= c)
                        continue;
                    cost[next] = c;
                    came[next] = cur;
                    int dx = Math.Abs(next.X - to.X), dy = Math.Abs(next.Y - to.Y);
                    open.Enqueue(next, c + Math.Max(dx, dy) + 0.414f * Math.Min(dx, dy));
                }
            }
            return null;
        }
    }
}
