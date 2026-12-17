using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.TerrainFeatures;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// Fallen leaves: in autumn (and a few in late summer, petals in spring) leaves lie scattered over the ground, paths
    /// and farm building roofs, thicker under trees and as the season goes on. Gusts push them along and walking through
    /// them kicks them aside. Only drawn on your screen; the same spots for the whole day.
    /// </summary>
    internal sealed partial class SpecialsModule
    {
        private const string LitterKey = "specials.leaflitter";
        private static bool LitterOn => Val(LitterKey, 1) != 0;

        private sealed class Litter
        {
            public Vector2 Pos, Vel;
            public float Rot, Spin, Scale, Z, VZ;
            public Color Colour;
            public bool Petal, Roof;
        }

        private static readonly Dictionary<string, List<Litter>> litterByPlace = new();
        private static List<Litter>? litter;
        private const int MaxLitter = 5000;

        private static readonly Color[] FallenLeaves = { new(196, 88, 34), new(220, 138, 40), new(160, 54, 30), new(190, 156, 54), new(136, 78, 38), new(210, 110, 48), new(120, 70, 40) };

        /// <summary>How many leaves lie per tile here today, and whether they're petals.</summary>
        private static float LitterDensity(GameLocation loc, out bool petals)
        {
            petals = false;
            if (!LitterOn || !AliveHere(loc))
                return 0f;
            int day = Game1.dayOfMonth;
            switch (loc.GetSeason())
            {
                case Season.Fall:
                    return 0.12f + 0.26f * (day - 1) / 27f;
                case Season.Summer when day >= 22:
                    return 0.012f * (day - 21);
                case Season.Spring when !Game1.IsRainingHere(loc):
                    petals = true;
                    return 0.025f;
                default:
                    return 0f;
            }
        }

        private static bool LitterGround(GameLocation loc, int x, int y)
        {
            var map = loc.map;
            if (map == null || x < 0 || y < 0 || x >= map.Layers[0].LayerWidth || y >= map.Layers[0].LayerHeight)
                return false;
            if (map.GetLayer("Back")?.Tiles[x, y] == null || map.GetLayer("Buildings")?.Tiles[x, y] != null)
                return false;
            return !loc.isWaterTile(x, y);
        }

        private static Litter NewLitter(Random r, Vector2 pos, bool petal, bool roof)
            => new()
            {
                Pos = pos,
                Rot = (float)r.NextDouble() * MathF.Tau,
                Scale = petal ? 3f + (float)r.NextDouble() : 3.6f + (float)r.NextDouble() * 1.4f,
                Colour = petal ? SpringPetals[r.Next(SpringPetals.Length)] : FallenLeaves[r.Next(FallenLeaves.Length)],
                Petal = petal,
                Roof = roof,
            };

        /// <summary>Today's fallen leaves for this place, made once a day and kept as they're pushed around.</summary>
        private static void FindLitter(GameLocation loc)
        {
            string key = loc.NameOrUniqueName;
            if (litterByPlace.TryGetValue(key, out litter))
                return;
            litter = new List<Litter>();
            litterByPlace[key] = litter;
            float density = LitterDensity(loc, out bool petals);
            var back = loc.map?.GetLayer("Back");
            if (density <= 0f || back == null)
                return;
            var r = Utility.CreateRandom(Game1.uniqueIDForThisGame / 2, Game1.stats.DaysPlayed, Game1.hash.GetDeterministicHashCode(key));

            // a light scatter everywhere
            for (int y = 0; y < back.LayerHeight; y++)
            {
                for (int x = 0; x < back.LayerWidth; x++)
                {
                    if (r.NextDouble() >= density || !LitterGround(loc, x, y))
                        continue;
                    litter.Add(NewLitter(r, new Vector2(x * 64f + (float)r.NextDouble() * 64f, y * 64f + (float)r.NextDouble() * 64f), petals, false));
                }
            }

            // thicker under the trees
            if (!petals)
            {
                foreach (var pair in loc.terrainFeatures.Pairs)
                {
                    if (litter.Count >= MaxLitter)
                        break;
                    if (pair.Value is not (Tree { growthStage.Value: >= 5, stump.Value: false } or FruitTree { growthStage.Value: >= 4, stump.Value: false }))
                        continue;
                    int count = (int)(density * 90f * (0.6f + (float)r.NextDouble()));
                    for (int i = 0; i < count; i++)
                    {
                        float a = (float)r.NextDouble() * MathF.Tau, d = (float)Math.Sqrt(r.NextDouble()) * 150f;
                        var pos = new Vector2(pair.Key.X * 64f + 32f + MathF.Cos(a) * d * 1.2f, pair.Key.Y * 64f + 40f + MathF.Sin(a) * d * 0.7f);
                        if (LitterGround(loc, (int)(pos.X / 64f), (int)(pos.Y / 64f)))
                            litter.Add(NewLitter(r, pos, false, false));
                    }
                }
            }

            // on the farm buildings' roofs
            foreach (var building in loc.buildings)
            {
                if (litter.Count >= MaxLitter)
                    break;
                try
                {
                    AddRoofLitter(r, building, density, petals);
                }
                catch
                {
                    // an odd building texture: no leaves on it
                }
            }
            if (litter.Count > MaxLitter)
                litter.RemoveRange(MaxLitter, litter.Count - MaxLitter);
        }

        private static readonly Dictionary<(Texture2D, Rectangle), Color[]> roofPixels = new();

        private static void AddRoofLitter(Random r, StardewValley.Buildings.Building building, float density, bool petals)
        {
            if (building.isUnderConstruction() || building.texture?.Value is not { } tex)
                return;
            var src = building.getSourceRect();
            if (src.Width <= 0 || src.Height <= 0)
                return;
            if (!roofPixels.TryGetValue((tex, src), out var pixels))
            {
                pixels = new Color[src.Width * src.Height];
                tex.GetData(0, src, pixels, 0, pixels.Length);
                roofPixels[(tex, src)] = pixels;
            }
            int bottom = (building.tileY.Value + building.tilesHigh.Value) * 64;
            int top = bottom - src.Height * 4;
            int left = building.tileX.Value * 64;
            // the roof: the part of the sprite above the footprint (the walls and door are lower down)
            int roofBottomPx = Math.Max(0, src.Height - building.tilesHigh.Value * 16 + 4);
            if (roofBottomPx < 6)
                return;
            bool Solid(int px, int py) => px >= 0 && py >= 0 && px < src.Width && py < src.Height && pixels[py * src.Width + px].A > 220;
            int tries = (int)(src.Width * roofBottomPx / 256f * density * 6f) + 1;
            for (int i = 0; i < tries; i++)
            {
                int px = r.Next(src.Width), py = r.Next(roofBottomPx);
                if (!Solid(px, py) || !Solid(px - 3, py) || !Solid(px + 3, py) || !Solid(px, py - 3) || !Solid(px, py + 3))
                    continue;
                litter!.Add(NewLitter(r, new Vector2(left + px * 4, top + py * 4), petals, true));
            }
        }

        /// <summary>A drifting leaf or petal that landed joins today's fallen ones.</summary>
        private static bool SettleMote(GameLocation loc, Mote m)
        {
            if (litter == null || !LitterOn || litter.Count >= MaxLitter || m.Kind is not (MoteKind.Leaf or MoteKind.Petal))
                return false;
            if (!(loc.GetSeason() == Season.Fall || (m.Kind == MoteKind.Petal && loc.GetSeason() == Season.Spring)))
                return false;
            if (!LitterGround(loc, (int)(m.Pos.X / 64f), (int)(m.Pos.Y / 64f)))
                return false;
            litter.Add(new Litter
            {
                Pos = m.Pos,
                Rot = m.Rot,
                Scale = m.Kind == MoteKind.Petal ? 3f : 4f,
                Colour = m.Colour,
                Petal = m.Kind == MoteKind.Petal,
            });
            return true;
        }

        private static void UpdateLitter(GameLocation loc)
        {
            if (!LitterOn || !AliveHere(loc))
            {
                litter = null;
                return;
            }
            FindLitter(loc);
            if (litter == null || litter.Count == 0)
                return;
            var v = Game1.viewport;
            float lo = 0f, hi = 0f, push = 0f;
            int dir = 1;
            if (gust != null)
            {
                lo = gust.Front - 64f;
                hi = gust.Front + 64f;
                push = Math.Min(2.2f, gust.Strength);
                dir = gust.Dir;
            }
            var feet = Game1.player.StandingPixel.ToVector2();
            bool walking = Game1.player.isMoving() && !Game1.player.isRidingHorse() || Game1.player.isRidingHorse() && Game1.player.isMoving();
            float kickRange = Game1.player.isRidingHorse() ? 60f : 36f;

            foreach (var l in litter)
            {
                if (l.Pos.X < v.X - 128 || l.Pos.X > v.X + v.Width + 128 || l.Pos.Y < v.Y - 128 || l.Pos.Y > v.Y + v.Height + 128)
                    continue;
                if (push > 0f && l.Pos.X >= lo && l.Pos.X < hi && Rng.NextDouble() < 0.12 * push / (l.Roof ? 3f : 1f))
                {
                    l.Vel.X += dir * R(1.5f, 4.5f) * push;
                    l.Vel.Y += R(-0.8f, 0.8f) * push;
                    l.VZ = R(0.5f, 2.5f) * push;
                    l.Spin = R(-0.25f, 0.25f) * push;
                }
                if (walking && !l.Roof)
                {
                    var off = l.Pos - feet;
                    float d = off.Length();
                    if (d < kickRange && l.Z <= 0f)
                    {
                        if (d < 1f)
                            off = new Vector2(R(-1f, 1f), R(-1f, 1f));
                        off.Normalize();
                        l.Vel += off * R(1.5f, 3.2f);
                        l.VZ = R(1f, 2.6f);
                        l.Spin = R(-0.3f, 0.3f);
                    }
                }
                if (l.Vel.X != 0f || l.Vel.Y != 0f || l.Z > 0f || l.VZ > 0f)
                {
                    var next = l.Pos + l.Vel;
                    // roof leaves stay on the roof; ground leaves don't climb walls
                    if (l.Roof || LitterGround(loc, (int)(next.X / 64f), (int)(next.Y / 64f)))
                        l.Pos = next;
                    else
                        l.Vel = Vector2.Zero;
                    l.Z = Math.Max(0f, l.Z + l.VZ);
                    l.VZ = l.Z > 0f ? l.VZ - 0.18f : 0f;
                    l.Rot += l.Spin;
                    float friction = l.Z > 0f ? 0.97f : 0.86f;
                    l.Vel *= friction;
                    l.Spin *= friction;
                    if (l.Vel.LengthSquared() < 0.01f)
                        l.Vel = Vector2.Zero;
                }
            }
        }

        private static void DrawLitter(SpriteBatch b, bool roofs)
        {
            if (litter == null || litter.Count == 0 || Game1.game1.takingMapScreenshot)
                return;
            EnsureTextures();
            var v = Game1.viewport;
            float light = roofs && Game1.currentLocation is { } loc ? OutdoorLight(loc) : 1f;
            foreach (var l in litter)
            {
                if (l.Roof != roofs || l.Pos.X < v.X - 64 || l.Pos.X > v.X + v.Width + 64 || l.Pos.Y < v.Y - 64 || l.Pos.Y > v.Y + v.Height + 64)
                    continue;
                var screen = Game1.GlobalToLocal(v, l.Pos - new Vector2(0f, l.Z));
                var c = roofs ? new Color((int)(l.Colour.R * light), (int)(l.Colour.G * light), (int)(l.Colour.B * light)) : l.Colour;
                if (l.Z > 0f && !roofs)
                    b.Draw(petalTex, Game1.GlobalToLocal(v, l.Pos), null, Color.Black * 0.18f, 0f, new Vector2(1.5f, 1.5f), new Vector2(3f, 1.5f), SpriteEffects.None, 0f);
                if (l.Petal)
                    b.Draw(petalTex, screen, null, c, l.Rot, new Vector2(1.5f, 1.5f), new Vector2(l.Scale, l.Scale * 0.8f), SpriteEffects.None, 0f);
                else
                    b.Draw(leafTex, screen, null, c, l.Rot, new Vector2(3f, 2.5f), new Vector2(l.Scale, l.Scale * 0.75f), SpriteEffects.None, 0f);
            }
        }

        private MenuOption LitterRow()
            => new ToggleOption(LitterKey, "Fallen leaves", () => LitterOn, v => Set(LitterKey, v ? 1 : 0))
            {
                Description = "In autumn, leaves lie scattered over the ground, paths and farm building roofs, thicker under trees and as the season goes on. Gusts push them along and you kick them aside as you walk through. A few in late summer, petals in spring.",
                Keywords = "fallen leaves litter autumn fall ground roof kick petals cozy",
                Icon = "leaflitter",
            };
    }
}
