using System;
using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using StardewValley.WorldMaps;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Villagers on the map: each villager's head is drawn where they are on the game's world map.</summary>
    internal sealed partial class FriendsModule
    {
        private const string MapVillagers = "friends.mapvillagers";

        /// <summary>Ticks between position updates while the map is open.</summary>
        private const int MapRefreshTicks = 30;

        /// <summary>Head icon size on the map (16px sprite at 2x).</summary>
        private const int HeadSize = 32;

        private sealed class MapMarker
        {
            public NPC Npc = null!;
            /// <summary>Pixel position relative to the map's top-left corner.</summary>
            public Vector2 Offset;
        }

        private static readonly List<MapMarker> mapMarkers = new();
        private static MapPage? markersPage;
        private static int markersTick = -9999;
        private static string? hoveredNames;

        private void PatchVillagerMap(Harmony harmony)
        {
            this.TryPatch(MapVillagers, () => harmony.Patch(
                AccessTools.Method(typeof(MapPage), nameof(MapPage.draw), new[] { typeof(SpriteBatch) }),
                prefix: new HarmonyMethod(typeof(FriendsModule), nameof(MapPage_Draw_Prefix)),
                postfix: new HarmonyMethod(typeof(FriendsModule), nameof(MapPage_Draw_Postfix))));
        }

        private ToggleOption VillagerMapRow()
            => Toggle(MapVillagers, "Villagers on the map", "Open the map to see where every villager is right now. Point at a head to see the name.",
                "map where find npc location track world", icon: "villagermap", available: () => this.IsPatched(MapVillagers));

        /// <summary>Find the hovered villager first, so the map's own place tooltip can step aside.</summary>
        private static void MapPage_Draw_Prefix(MapPage __instance)
        {
            hoveredNames = null;
            if (!On(MapVillagers))
                return;
            Guard(instance, MapVillagers, () =>
            {
                RefreshMarkers(__instance);
                int mx = Game1.getMouseX(true);
                int my = Game1.getMouseY(true);
                List<string>? names = null;
                foreach (var marker in mapMarkers)
                {
                    var box = MarkerBox(__instance, marker);
                    if (box.Contains(mx, my))
                        (names ??= new List<string>()).Add(marker.Npc.displayName);
                }
                if (names != null)
                {
                    hoveredNames = string.Join("\n", names);
                    __instance.hoverText = "";
                }
            });
        }

        private static void MapPage_Draw_Postfix(MapPage __instance, SpriteBatch b)
        {
            if (!On(MapVillagers))
                return;
            Guard(instance, MapVillagers, () =>
            {
                foreach (var marker in mapMarkers)
                {
                    var npc = marker.Npc;
                    var tex = npc.Sprite?.Texture;
                    if (tex == null)
                        continue;
                    var mug = npc.getMugShotSourceRect();
                    var src = new Rectangle(mug.X, mug.Y, mug.Width, Math.Min(mug.Height, 16));
                    var box = MarkerBox(__instance, marker);
                    // soft shadow so heads stand out on busy map art
                    b.Draw(Game1.shadowTexture, new Vector2(box.Center.X, box.Bottom - 2), Game1.shadowTexture.Bounds, Color.White * 0.6f,
                        0f, new Vector2(Game1.shadowTexture.Bounds.Center.X, Game1.shadowTexture.Bounds.Center.Y), 2f, SpriteEffects.None, 1f);
                    b.Draw(tex, box, src, Color.White);
                }
                if (hoveredNames != null)
                    IClickableMenu.drawHoverText(b, hoveredNames, Game1.smallFont);
            });
        }

        private static Rectangle MarkerBox(MapPage page, MapMarker marker)
            => new((int)(page.mapBounds.X + marker.Offset.X) - HeadSize / 2, (int)(page.mapBounds.Y + marker.Offset.Y) - HeadSize / 2 - 8, HeadSize, HeadSize);

        /// <summary>Recompute villager positions when the map opens and a couple of times per second after.</summary>
        private static void RefreshMarkers(MapPage page)
        {
            if (page == markersPage && Game1.ticks - markersTick < MapRefreshTicks && Game1.ticks >= markersTick)
                return;
            markersPage = page;
            markersTick = Game1.ticks;
            mapMarkers.Clear();

            var stack = new Dictionary<Point, int>();
            foreach (var npc in Villagers())
            {
                var location = npc.currentLocation;
                if (location == null)
                    continue;
                Point tile = npc.TilePoint;
                tile = new Point(Math.Max(0, tile.X), Math.Max(0, tile.Y));
                MapAreaPositionWithContext? pos;
                try
                {
                    pos = WorldMapManager.GetPositionData(location, tile);
                }
                catch
                {
                    continue;
                }
                if (pos == null || pos.Value.Data.Region.Id != page.mapRegion.Id)
                    continue;

                Vector2 px = pos.Value.GetMapPixelPosition();
                // spread villagers standing at the same spot (e.g. inside one building)
                var key = new Point((int)px.X / 8, (int)px.Y / 8);
                stack.TryGetValue(key, out int n);
                stack[key] = n + 1;
                if (n > 0)
                    px += new Vector2((n % 2 == 1 ? 1 : -1) * ((n % 6 + 1) / 2) * 18, n / 6 * 20); // +1, -1, +2, -2, +3, then a row lower
                mapMarkers.Add(new MapMarker { Npc = npc, Offset = px });
            }
        }
    }
}
