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

        public static string SafeName(GameLocation loc)
        {
            try
            {
                string name = loc.DisplayName;
                return string.IsNullOrWhiteSpace(name) ? loc.NameOrUniqueName : name;
            }
            catch
            {
                return loc.NameOrUniqueName;
            }
        }

        /// <summary>Find a sensible arrival tile: the farmhouse door, a warp that leads in, or the tile inside an exit.</summary>
        public static Point EntryTile(GameLocation loc)
        {
            try
            {
                if (loc is Farm farm)
                    return farm.GetMainFarmHouseEntry();
                if (loc is FarmHouse house)
                    return house.getEntryLocation();

                string name = loc.NameOrUniqueName;
                foreach (var other in AllLocations())
                {
                    foreach (var warp in other.warps)
                    {
                        if (warp.TargetName == name)
                            return new Point(warp.TargetX, warp.TargetY);
                    }
                }
                foreach (var warp in loc.warps)
                {
                    var inside = new Point(warp.X, Math.Max(0, warp.Y - 1));
                    if (loc.isTileOnMap(inside))
                        return inside;
                }

                var back = loc.Map?.GetLayer("Back");
                if (back != null)
                {
                    var c = new Point(back.LayerWidth / 2, back.LayerHeight / 2);
                    for (int r = 0; r < 20; r++)
                    {
                        for (int dx = -r; dx <= r; dx++)
                        {
                            for (int dy = -r; dy <= r; dy++)
                            {
                                var t = new Vector2(c.X + dx, c.Y + dy);
                                if (loc.isTileOnMap(t) && loc.isTilePassable(t) && loc.isTileLocationOpen(t))
                                    return new Point((int)t.X, (int)t.Y);
                            }
                        }
                    }
                    return c;
                }
            }
            catch (Exception ex)
            {
                ModEntry.Instance.LogOnce("entry-" + loc.NameOrUniqueName, $"Couldn't find an entry tile for {loc.NameOrUniqueName}: {ex.Message}");
            }
            return new Point(5, 5);
        }

        private static bool CanWarp()
        {
            if (Game1.eventUp || Game1.isFestival() || Game1.player.passedOut)
            {
                Game1.showRedMessage("Can't teleport during an event.");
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
                Game1.showRedMessage($"Location '{locationName}' isn't available.");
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
                    Do("Delete", () =>
                    {
                        Waypoints(mod).Remove(wp);
                        mod.SaveConfig();
                        mod.RebuildMenu();
                    }, "trashcan"))
                { Description = $"Waypoint in {wp.Location} at tile {wp.X}, {wp.Y}.", Keywords = "waypoint " + wp.Location };
            }

            foreach (var row in UnlockRows())
                yield return row;

            yield return new HeaderOption("Locations");
            foreach (var loc in AllLocations())
                yield return new LocationOption(loc);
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
            new Place("skull", "Skull Cavern", "skull",
                () => Game1.player.hasSkullKey,
                () =>
                {
                    Game1.player.hasSkullKey = true;
                    Game1.player.addQuest("19");
                },
                "Gives the Skull Key, like reaching floor 120 of the mines. You still need the bus to reach the desert. Can't be undone."),
            new Place("sewers", "Sewers", "key",
                () => Game1.player.hasRustyKey,
                () => Game1.player.hasRustyKey = true,
                "Gives the Rusty Key, like donating 60 museum items. The sewer grate opens the first time you use it. Can't be undone."),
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
                "Clears the rocks on the mountain path, like the Summer 3 earthquake. Kept open on this save by Stardew G-Core until the game opens it for good."),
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
                            Game1.addHUDMessage(new HUDMessage($"{p.Name} unlocked.") { noIcon = true });
                        }
                        catch (Exception ex)
                        {
                            Game1.showRedMessage($"Couldn't unlock {p.Name}.");
                            ModEntry.Instance.Monitor.Log($"Unlocking {p.Name} failed:\n{ex}", LogLevel.Error);
                        }
                    }, () => !Safe(p.Unlocked), "secret1"))
                {
                    Icon = p.Icon,
                    HostOnly = true,
                    Description = p.Description,
                    Keywords = "unlock access open place " + p.Key,
                };
            }
            yield return new NoteOption("tp.unlock.note", "Wizard's basement needs 4 hearts with the Wizard; the movie theater comes from the Bundles tab.");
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

    /// <summary>A location row: click to preview it, "Go" to warp.</summary>
    internal sealed class LocationOption : MenuOption
    {
        private readonly string name;

        public LocationOption(GameLocation loc) : base("tp.loc." + loc.NameOrUniqueName, TeleportFeatures.SafeName(loc))
        {
            this.name = loc.NameOrUniqueName;
            this.Description = loc.isStructure.Value ? $"Building interior ({this.name}). Click to preview." : $"{this.name}. Click to preview.";
            this.Keywords = this.name;
        }

        public override int Height => 64;
        private Rectangle Go => new(this.ControlRight - 76, this.Bounds.Center.Y - 22, 72, 44);

        protected override void DrawLabel(SpriteBatch b, bool enabled)
        {
            bool selected = TeleportFeatures.Selected == this.name;
            if (selected)
                Ui.Fill(b, new Rectangle(this.Bounds.X + 2, this.Bounds.Y + 6, 6, this.Bounds.Height - 12), new Color(150, 80, 190));
            this.DrawIconAndLabel(b, this.Label, this.Go.X - 12, enabled);
        }

        protected override void DrawControl(SpriteBatch b, Point mouse, bool enabled)
            => Ui.Button(b, this.Go, "Go", this.Go.Contains(mouse), enabled);

        private GameLocation? Location => Game1.getLocationFromName(this.name);

        public override void OnClick(int x, int y)
        {
            if (this.Go.Contains(x, y))
            {
                this.QuickActivate();
                return;
            }
            TeleportFeatures.Selected = this.name;
            Game1.playSound("smallSelect");
        }

        public override void OnAdjust(int direction) => TeleportFeatures.Selected = this.name;

        public override bool QuickActivate()
        {
            var loc = this.Location;
            if (loc != null)
                TeleportFeatures.WarpTo(loc);
            return true;
        }

        public override Point FocusPoint => new(this.Bounds.X + 60, this.Bounds.Center.Y);
    }

    /// <summary>Renders a small map of the selected location from the game's own tilesheets.</summary>
    internal sealed class TeleportPreview : IPreviewPanel
    {
        private RenderTarget2D? image;
        private string? rendered;
        private string info = "";
        private Rectangle warpButton;

        public void Update()
        {
            string? want = TeleportFeatures.Selected ?? Game1.currentLocation?.NameOrUniqueName;
            if (want == null || want == this.rendered)
                return;
            this.rendered = want;
            TeleportFeatures.Selected = want;
            this.Render(Game1.getLocationFromName(want));
        }

        private void Render(GameLocation? loc)
        {
            this.image?.Dispose();
            this.image = null;
            this.info = "";
            if (loc == null)
                return;
            try
            {
                this.image = MapImage.Render(loc, 400, 360, out _, out int tw, out int th);
                this.info = $"{tw} x {th} tiles" + (loc.IsOutdoors ? ", outdoors" : ", indoors");
            }
            catch (Exception ex)
            {
                this.image = null;
                ModEntry.Instance.LogOnce("preview-" + loc.NameOrUniqueName, $"No preview for {loc.NameOrUniqueName}: {ex.Message}");
            }
        }

        public void Draw(SpriteBatch b, Rectangle area, Point mouse)
        {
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

        public void Click(int x, int y, Rectangle area)
        {
            if (this.warpButton.Contains(x, y) && this.rendered != null)
            {
                var loc = Game1.getLocationFromName(this.rendered);
                if (loc != null)
                    TeleportFeatures.WarpTo(loc);
            }
        }

        public void Dispose()
        {
            this.image?.Dispose();
            this.image = null;
            this.rendered = null;
        }
    }
}
