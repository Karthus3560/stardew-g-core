using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Characters;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>
    /// Villagers page: one villager tracked in a small panel, everyone's plans for the day, and icons over the villagers
    /// you can still talk to or give a gift today.
    /// </summary>
    internal sealed partial class FriendsModule
    {
        private const string TrackOn = "friends.track";
        private const string TrackData = "K4rthus.StardewGCore/TrackedVillager";
        private const string TodayMarks = "friends.todaymarks";
        private const string DayPlans = "friends.dayplans";
        private static readonly string[] MarkModes = { "Off", "Talk", "Gift", "Talk and gift" };

        /************ day plans ************/

        /// <summary>One stop of a villager's day.</summary>
        internal sealed record PlanStop(int Time, string LocationName, string Place, Point Tile);

        /// <summary>Where they go today and when, oldest first; empty when they stay in or when the host hasn't shared it (a farmhand in co-op).</summary>
        internal static List<PlanStop> PlanOf(NPC npc)
        {
            var stops = new List<PlanStop>();
            var schedule = npc.Schedule;
            if (schedule == null)
                return stops;
            foreach (var (time, path) in schedule.OrderBy(p => p.Key))
            {
                string location = path?.targetLocationName ?? "";
                if (location.Length == 0)
                    continue;
                string? place = Game1.getLocationFromName(location)?.DisplayName;
                if (string.IsNullOrWhiteSpace(place) || place == location)
                    place = TeleportFeatures.Prettify(location);
                if (stops.Count > 0 && stops[^1].LocationName == location)
                    continue; // moving about in the same place
                stops.Add(new PlanStop(time, location, place, path!.targetTile));
            }
            return stops;
        }

        internal static bool DayPlansOn => Val(DayPlans, 1) != 0;

        /// <summary>"9:00 am Pelican Town · 5:00 pm Stardrop Saloon", or why there is no plan.</summary>
        internal static string PlanText(NPC npc)
        {
            var stops = PlanOf(npc);
            if (stops.Count > 0)
                return string.Join(" · ", stops.Select(s => $"{Game1.getTimeOfDayString(Math.Max(600, s.Time))} {s.Place}"));
            return Context.IsMainPlayer ? Tr.T("Stays where they are today") : Tr.T("Only the host's game knows");
        }

        private static void OpenPlans()
        {
            var page = new LookupPage { Title = Tr.T("Where everyone goes today"), Subtitle = $"{Utility.getSeasonNameFromNumber((int)Game1.season)} {Game1.dayOfMonth}", Icon = "villagermap" };
            foreach (var npc in Villagers().Where(n => n.currentLocation != null && !TeleportFeatures.IsBackstage(n.currentLocation.NameOrUniqueName)).OrderBy(n => n.displayName, StringComparer.CurrentCultureIgnoreCase))
                page.Add(npc.displayName, PlanText(npc), "portrait:" + npc.Name);
            Game1.activeClickableMenu = new LookupMenu(page, null);
        }

        /************ tracking ************/

        private static string? Tracked
        {
            get => Game1.player != null && Game1.player.modData.TryGetValue(TrackData, out string? name) ? name : null;
            set
            {
                if (value == null)
                    Game1.player.modData.Remove(TrackData);
                else
                    Game1.player.modData[TrackData] = value;
            }
        }

        private static void Track()
        {
            var npc = WorldVillagers.Current();
            if (npc == null)
                return;
            Tracked = npc.Name;
            Set(TrackOn, true);
            Mod.RebuildMenu();
        }

        /// <summary>Lines and direction for the panel, worked out four times a second.</summary>
        private static (NPC Npc, List<string> Lines)? panel;
        private static int panelTick = -1000;

        private static void ReadPanel()
        {
            panelTick = Game1.ticks;
            panel = null;
            if (Tracked is not { Length: > 0 } name || Game1.getCharacterFromName(name) is not { } npc)
                return;
            var lines = new List<string>();
            string where = WorldVillagers.Where(npc);
            if (npc.currentLocation == Game1.currentLocation)
            {
                int far = (int)Vector2.Distance(npc.Tile, Game1.player.Tile);
                where = $"{Tr.T("Here")}, {far} {Tr.T("tiles away")}";
            }
            lines.Add(where);
            var next = PlanOf(npc).FirstOrDefault(s => s.Time > Game1.timeOfDay);
            if (next != null)
                lines.Add($"{Game1.getTimeOfDayString(next.Time)}: {next.Place}");
            var (talk, gift) = StillToday(npc);
            if (talk || gift)
                lines.Add(talk && gift ? Tr.T("Talk and gift still open") : talk ? Tr.T("Not talked to today") : Tr.T("Can still get a gift"));
            panel = (npc, lines);
        }

        private static void DrawTracked(SpriteBatch b)
        {
            if (!On(TrackOn) || Game1.eventUp || !Game1.displayHUD || Game1.activeClickableMenu != null || Game1.game1.takingMapScreenshot)
                return;
            if (Game1.ticks - panelTick >= 15 || Game1.ticks < panelTick)
                ReadPanel();
            if (panel is not { } p)
                return;
            var font = Game1.smallFont;
            const int face = 64, pad = 14, line = 30;
            int text = Math.Max((int)font.MeasureString(p.Npc.displayName).X, p.Lines.Max(l => (int)font.MeasureString(l).X));
            int w = pad * 2 + face + 22 + text, h = pad * 2 + Math.Max(face, line * (p.Lines.Count + 1));
            var box = new Rectangle(16, (int)(Game1.uiViewport.Height * 0.62f) - h / 2, w, h);
            Ui.Panel(b, box);
            var head = new Rectangle(box.X + pad, box.Y + pad, face, face);
            Ui.IconAt(b, "portrait:" + p.Npc.Name, head.X, head.Y, face);
            int tx = head.Right + 10, ty = box.Y + pad;
            Utility.drawTextWithShadow(b, p.Npc.displayName, font, new Vector2(tx, ty), Game1.textColor);
            foreach (string l in p.Lines)
            {
                ty += line;
                Utility.drawTextWithShadow(b, l, font, new Vector2(tx, ty), new Color(110, 85, 60));
            }
            // an arrow at the panel's edge points the way while they're on your map
            if (p.Npc.currentLocation == Game1.currentLocation && Vector2.Distance(p.Npc.Tile, Game1.player.Tile) > 6)
            {
                var to = p.Npc.Position - Game1.player.Position;
                float angle = (float)Math.Atan2(to.Y, to.X) + MathHelper.PiOver2; // the picture points up
                b.Draw(Game1.mouseCursors, new Vector2(box.Right + 30, box.Center.Y), new Rectangle(412, 495, 5, 4), Color.White, angle, new Vector2(2.5f, 2f), 8f, SpriteEffects.None, 1f);
            }
        }

        /************ still to talk to or gift today ************/

        /// <summary>How long the speech bubble over a villager still shows.</summary>
        private static readonly HarmonyLib.AccessTools.FieldRef<NPC, int> SpeechTimer = HarmonyLib.AccessTools.FieldRefAccess<NPC, int>("textAboveHeadTimer");

        internal static (bool Talk, bool Gift) StillToday(NPC npc)
        {
            var who = Game1.player;
            if (npc is Child || !npc.CanSocialize || !who.friendshipData.TryGetValue(npc.Name, out var friendship))
                return (false, false);
            bool gift = npc.CanReceiveGifts() && (On(GiftsAnyDay)
                || friendship.GiftsToday == 0 && (friendship.GiftsThisWeek < 2 || who.spouse == npc.Name || npc.isBirthday()));
            return (!friendship.TalkedToToday, gift);
        }

        public override void RenderedWorld(SpriteBatch b)
        {
            int mode = Val(TodayMarks);
            if (mode == 0 || Game1.eventUp || Game1.currentLocation == null || Game1.game1.takingMapScreenshot)
                return;
            foreach (var npc in Game1.currentLocation.characters)
            {
                if (!npc.IsVillager || npc.IsInvisible || npc.isSleeping.Value)
                    continue;
                var (talk, gift) = StillToday(npc);
                talk &= (mode & 1) != 0;
                gift &= (mode & 2) != 0;
                if (!talk && !gift || SpeechTimer(npc) > 0 || npc.IsEmoting)
                    continue;
                float bob = (float)Math.Sin(Game1.currentGameTime.TotalGameTime.TotalSeconds * 3 + npc.id) * 4f;
                var box = npc.GetBoundingBox();
                var at = Game1.GlobalToLocal(Game1.viewport, new Vector2(box.Center.X, box.Bottom - npc.Sprite.SpriteHeight * 4 - 12 + bob));
                const int size = 40;
                int n = (talk ? 1 : 0) + (gift ? 1 : 0), x = (int)at.X - n * size / 2, y = (int)at.Y - size;
                // the game's own talk and gift pointers, so they're known at a glance
                if (talk)
                {
                    b.Draw(Game1.mouseCursors, new Rectangle(x, y, size, size), new Rectangle(64, 0, 16, 16), Color.White);
                    x += size;
                }
                if (gift)
                    b.Draw(Game1.mouseCursors, new Rectangle(x, y, size, size), new Rectangle(48, 0, 16, 16), Color.White);
            }
        }

        /************ rows ************/

        private static string IconOr(string wanted, string fallback) => Mod.Icons.ContainsKey(wanted) ? wanted : fallback;

        private static IEnumerable<MenuOption> TodayRows()
        {
            yield return new HeaderOption("Today");
            yield return new ChoiceOption(TodayMarks, "Still to talk to or gift", MarkModes, () => Math.Clamp(Val(TodayMarks), 0, MarkModes.Length - 1), v => Set(TodayMarks, v))
            {
                Description = "A small icon over villagers near you who you haven't talked to today, or who can still get a gift from you (one a day and two a week, more for your spouse and on birthdays).",
                Keywords = "villager npc talk gift today icon marker over head friendship",
                Icon = IconOr("todaymarks", "gift"),
            };
            if (!Context.IsWorldReady)
                yield break;
            yield return new ActionsOption("friends.plans", "Where everyone goes today", new Act(() => "Open", OpenPlans, null, "bigSelect"))
            {
                Description = "Opens a list with every villager's plans for today: where they go and when they set off.",
                Keywords = "schedule plan today villager where when npc routine",
                Icon = IconOr("dayplans", "villagermap"),
            };
            yield return new ToggleOption(DayPlans, "Day plans in Lookup", () => DayPlansOn, v => Set(DayPlans, v))
            {
                Description = "Looking up a villager also shows where they go today and when.",
                Keywords = "schedule plan today lookup villager npc",
                Icon = "magnifier",
            };
            yield return new ActionsOption("friends.trackpick", "Track the selected villager", new Act(() => "Track", Track, () => WorldVillagers.Current() != null))
            {
                DynamicLabel = () => Tracked is { Length: > 0 } name ? $"{Tr.T("Tracking")} {Game1.getCharacterFromName(name)?.displayName ?? name}" : "Track the selected villager",
                Description = "Tracks the villager picked above, in the small panel.",
                Keywords = "track follow villager npc where panel hud",
                Icon = "villagertrack",
            };
            yield return new ToggleOption(TrackOn, "Tracked villager on screen", () => On(TrackOn), v => { Set(TrackOn, v); panelTick = -1000; })
            {
                Description = "A small panel on the left shows where the tracked villager is, where they go next and when, and whether you can still talk to them or give a gift. An arrow points the way while they're on your map.",
                Keywords = "track follow villager npc where panel hud screen arrow",
                Icon = "villagertrack",
                Available = () => Tracked != null,
            };
        }
    }
}
