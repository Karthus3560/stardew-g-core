using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.TerrainFeatures;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Info page: the icon row under the clock (tool at Clint's, Robin's building, berry season, island weather, birthdays).</summary>
    internal sealed partial class InfoModule
    {
        private const string KeyRow = "info.iconrow";
        private const string KeyIconTool = "info.icon.tool";
        private const string KeyIconRobin = "info.icon.robin";
        private const string KeyIconBerries = "info.icon.berries";
        private const string KeyIconIsland = "info.icon.island";
        private const string KeyIconBirthday = "info.icon.birthday";

        private const int IconSize = 52;
        private const int IconGap = 4;

        /// <summary>One icon in the row: what to draw, its tip, and what a click says.</summary>
        private sealed class HudIcon
        {
            public Action<SpriteBatch, Rectangle> Draw = (_, _) => { };
            public string Tip = "";
            public Action? Click;
            public Rectangle Bounds;
        }

        private readonly PerScreen<List<HudIcon>> rowIcons = new(() => new List<HudIcon>());
        private readonly PerScreen<int> rowBuiltAt = new(() => -1);
        private readonly PerScreen<Rectangle> badgeBounds = new(() => Rectangle.Empty);

        private static bool RowOn => Val(KeyRow, 1) != 0;
        private static bool IconOn(string key) => Val(key, 1) != 0;

        private void HookIconRow()
        {
            Mod.Helper.Events.Input.ButtonPressed += (_, e) =>
            {
                if (!Context.IsWorldReady || !RowOn || !Game1.displayHUD || Game1.eventUp || Game1.activeClickableMenu != null || e.Button != SButton.MouseLeft)
                    return;
                int mx = Game1.getMouseX(ui_scale: true), my = Game1.getMouseY(ui_scale: true); // the row is drawn in UI space
                foreach (var icon in this.rowIcons.Value)
                {
                    if (icon.Click != null && icon.Bounds.Contains(mx, my))
                    {
                        Mod.Helper.Input.Suppress(e.Button);
                        Game1.playSound("smallSelect");
                        this.SafeDraw("icon click", icon.Click);
                        return;
                    }
                }
            };
        }

        /// <summary>Rebuild the row's contents once a second (cheap game lookups; drawing reuses them every frame).</summary>
        private void RefreshRow()
        {
            var list = new List<HudIcon>();
            if (IconOn(KeyIconTool))
                this.SafeDraw("tool icon", () => AddToolIcon(list));
            if (IconOn(KeyIconRobin))
                this.SafeDraw("Robin icon", () => AddRobinIcon(list));
            if (IconOn(KeyIconBerries))
                this.SafeDraw("berry icon", () => AddBerryIcon(list));
            if (IconOn(KeyIconIsland))
                this.SafeDraw("island icon", () => AddIslandIcon(list));
            if (IconOn(KeyIconBirthday))
                this.SafeDraw("birthday icons", () => AddBirthdayIcons(list));
            this.rowIcons.Value = list;
        }

        /// <summary>The journal button's spot under the money box (where it would be, even while it's hidden).</summary>
        internal static Rectangle RowAnchor(DayTimeMoneyBox box)
        {
            var quest = box.questButton?.bounds ?? Rectangle.Empty;
            if (quest.Width > 0)
                return quest;
            return new Rectangle((int)box.position.X + 220, (int)box.position.Y + 240, 44, 46);
        }

        private void DrawIconRow(SpriteBatch b)
        {
            var box = Game1.dayTimeMoneyBox;
            if (box == null || Game1.player == null || Game1.game1.takingMapScreenshot || Game1.viewportFreeze || Game1.freezeControls)
                return;
            int second = (int)(Game1.currentGameTime?.TotalGameTime.TotalSeconds ?? 0);
            if (second != this.rowBuiltAt.Value)
            {
                this.rowBuiltAt.Value = second;
                this.RefreshRow();
            }
            var icons = this.rowIcons.Value;
            if (icons.Count == 0)
                return;

            // on the journal "!" line, growing to its left, so the game's own pop-ups under the clock stay clear
            var anchor = RowAnchor(box);
            int y = anchor.Center.Y - IconSize / 2;
            int x = anchor.Left - 10 - IconSize;
            HudIcon? hovered = null;
            foreach (var icon in icons)
            {
                icon.Bounds = new Rectangle(x, y, IconSize, IconSize);
                IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60), x - 4, y - 4, IconSize + 8, IconSize + 8, Color.White, 0.5f, drawShadow: false);
                icon.Draw(b, new Rectangle(x + 2, y + 2, IconSize - 4, IconSize - 4));
                if (icon.Bounds.Contains(Game1.getMouseX(), Game1.getMouseY()))
                    hovered = icon;
                x -= IconSize + IconGap + 8;
            }
            if (hovered != null && Game1.activeClickableMenu == null)
                IClickableMenu.drawHoverText(b, hovered.Tip + (hovered.Click != null ? Tr.T("\n(click for more)") : ""), Game1.smallFont);
        }

        /// <summary>Draw one of G-Core's own cozy icons into the slot (falls back to an older icon if the new one is missing).</summary>
        private static void Cozy(SpriteBatch b, string icon, string fallback, Rectangle r)
            => Ui.IconAt(b, Mod.Icons.ContainsKey(icon) ? icon : fallback, r.X, r.Y, r.Width);

        private static void Say(string text) => Game1.addHUDMessage(new HUDMessage(text) { noIcon = true, timeLeft = 6000f });

        private static Action<SpriteBatch, Rectangle> ItemSprite(string itemId, float alpha = 1f)
        {
            var data = ItemRegistry.GetDataOrErrorItem(itemId);
            var tex = data.GetTexture();
            var src = data.GetSourceRect();
            return (b, r) => b.Draw(tex, Fit(src, r), src, Color.White * alpha);
        }

        /// <summary>The largest rectangle with the source's shape that fits inside the target, centred.</summary>
        private static Rectangle Fit(Rectangle src, Rectangle target)
        {
            float scale = Math.Min(target.Width / (float)src.Width, target.Height / (float)src.Height);
            if (scale >= 1)
                scale = (float)Math.Floor(scale); // whole-pixel scales keep pixel art crisp
            int w = (int)(src.Width * scale), h = (int)(src.Height * scale);
            return new Rectangle(target.X + (target.Width - w) / 2, target.Y + (target.Height - h) / 2, w, h);
        }

        /************ tool at Clint's ************/

        private static void AddToolIcon(List<HudIcon> list)
        {
            var tool = Game1.player.toolBeingUpgraded.Value;
            if (tool == null)
                return;
            int days = Game1.player.daysLeftForToolUpgrade.Value;
            string name = tool.DisplayName;
            string tip = days <= 0 ? Tr.F($"Your {name} is ready at the Blacksmith.") : days == 1 ? Tr.F($"Clint finishes your {name} tomorrow.") : Tr.F($"Clint finishes your {name} in {days} days.");
            list.Add(new HudIcon
            {
                Tip = tip,
                Draw = (b, r) =>
                {
                    Cozy(b, "toolstatus", "toolupgrade", r);
                    if (days <= 0)
                        Utility.drawTextWithShadow(b, "!", Game1.dialogueFont, new Vector2(r.Right - 12, r.Y - 14), Color.Gold);
                },
                Click = days <= 0 ? () => Say(Tr.F($"Your {name} is ready: pick it up from Clint at the Blacksmith (open 9am to 4pm).")) : null,
            });
        }

        /************ Robin's building ************/

        private static void AddRobinIcon(List<HudIcon> list)
        {
            string? what = null;
            int days = Game1.player.daysUntilHouseUpgrade.Value;
            if (days > 0)
                what = "your house upgrade";
            else if (Game1.GetBuildingUnderConstruction() is { } building)
            {
                days = Math.Max(building.daysOfConstructionLeft.Value, building.daysUntilUpgrade.Value);
                string type = building.buildingType.Value;
                try
                {
                    type = StardewValley.TokenizableStrings.TokenParser.ParseText(building.GetData()?.Name ?? type) ?? type;
                }
                catch
                {
                    // keep the id
                }
                what = Tr.F($"the {type}");
            }
            if (what == null || days <= 0)
                return;
            string tip = days == 1 ? Tr.F($"Robin finishes {what} tomorrow.") : Tr.F($"Robin is building {what}: {days} days left.");
            list.Add(new HudIcon
            {
                Tip = tip,
                Draw = (b, r) => Cozy(b, "robinbuild", "hammer", r),
            });
        }

        /************ wild berries ************/

        private static int berryDay = -1;
        private static Dictionary<string, int> berryCounts = new();

        /// <summary>Medium bushes with fruit on them right now, per outdoor place. Read from the bushes themselves, so modded seasons and maps count.</summary>
        private static Dictionary<string, int> BerryBushes()
        {
            int today = Game1.Date.TotalDays * 100 + Game1.timeOfDay / 100;
            if (today == berryDay)
                return berryCounts;
            berryDay = today;
            var counts = new Dictionary<string, int>();
            foreach (var loc in Game1.locations)
            {
                if (!loc.IsOutdoors)
                    continue;
                int n = 0;
                foreach (var feature in loc.largeTerrainFeatures)
                {
                    if (feature is Bush bush && bush.size.Value == Bush.mediumBush && bush.tileSheetOffset.Value == 1 && bush.inBloom())
                        n++;
                }
                if (n > 0)
                    counts[TeleportFeatures.SafeName(loc)] = n;
            }
            berryCounts = counts;
            return counts;
        }

        private static void AddBerryIcon(List<HudIcon> list)
        {
            var counts = BerryBushes();
            if (counts.Count == 0)
                return;
            string berry = Game1.season == Season.Fall ? "(O)410" : "(O)296"; // blackberry in fall, salmonberry otherwise
            string name = ItemRegistry.GetDataOrErrorItem(berry).DisplayName;
            int total = counts.Values.Sum();
            var top = counts.OrderByDescending(p => p.Value).Take(4).Select(p => $"{p.Key} {p.Value}");
            string tip = Tr.F($"{name} season: {total} bushes have fruit.");
            list.Add(new HudIcon
            {
                Tip = tip,
                Draw = (b, r) => Cozy(b, "berries", "leaf", r),
                Click = () => Say(Tr.F($"{name} bushes with fruit: {string.Join(", ", top)}{(counts.Count > 4 ? Tr.T(" and more") : "")}.")),
            });
        }

        /************ Ginger Island weather ************/

        private static void AddIslandIcon(List<HudIcon> list)
        {
            if (!Game1.MasterPlayer.hasOrWillReceiveMail("willyBoatFixed"))
                return;
            string? weather = Game1.netWorldState.Value.GetWeatherForLocation("Island")?.WeatherForTomorrow;
            Rectangle src;
            Texture2D tex = Game1.mouseCursors;
            string word;
            switch (weather)
            {
                case Game1.weather_rain: src = new Rectangle(317 + 12 * 4, 421, 12, 8); word = "rain, so the island farm gets watered"; break;
                case Game1.weather_lightning: src = new Rectangle(317 + 12 * 5, 421, 12, 8); word = "storms, so the island farm gets watered"; break;
                case Game1.weather_green_rain: tex = Game1.mouseCursors_1_6; src = new Rectangle(243, 293, 12, 8); word = "green rain"; break;
                default: return; // sunny days need no reminder
            }
            string tip = Tr.F($"Ginger Island has {word} tomorrow.");
            list.Add(new HudIcon
            {
                Tip = tip,
                Draw = (b, r) => Cozy(b, "islandweather", "weather", r),
            });
        }

        /************ birthdays ************/

        private static void AddBirthdayIcons(List<HudIcon> list)
        {
            foreach (var npc in BirthdayVillagers())
            {
                if (!npc.isBirthday() || !Game1.player.friendshipData.TryGetValue(npc.Name, out var friendship) || friendship.GiftsToday > 0)
                    continue;
                var portrait = npc.Sprite?.Texture;
                var mug = npc.getMugShotSourceRect();
                string loved = LovedGiftsCarried(npc);
                string tip = Tr.F($"It's {npc.displayName}'s birthday. Gifts count eight times today.");
                list.Add(new HudIcon
                {
                    Tip = tip + (loved.Length > 0 ? Tr.F($"\nYou carry loved gifts: {loved}") : ""),
                    Draw = (b, r) =>
                    {
                        Cozy(b, "birthdaycake", "gift", r);
                        if (portrait != null)
                            b.Draw(portrait, Fit(mug, new Rectangle(r.Right - 18, r.Bottom - 18, 22, 22)), mug, Color.White); // whose birthday, as a little badge
                    },
                    Click = () => Say(loved.Length > 0 ? Tr.F($"For {npc.displayName} you have: {loved}.") : Tr.F($"You aren't carrying anything {npc.displayName} loves.")),
                });
            }
        }

        /************ rows ************/

        private IEnumerable<MenuOption> IconRowRows()
        {
            yield return new HeaderOption("Icons under the clock");
            yield return RowToggle(KeyRow, "Icon row", "A row of small icons under the clock, only when there's something to know. Point at one for details; click it for more.",
                "hud icons row clock ui info suite", IconOr("iconrow", "info"));
            yield return RowToggle(KeyIconTool, "Tool at Clint's", "Shows the tool Clint is upgrading and the days left, with a ! once it's ready to pick up.",
                "tool upgrade clint blacksmith days ready", IconOr("toolstatus", "toolupgrade"));
            yield return RowToggle(KeyIconRobin, "Robin's building", "While Robin builds or upgrades something, including your house, shows her face and the days left.",
                "robin carpenter building construction house upgrade days", IconOr("robinbuild", "hammer"));
            yield return RowToggle(KeyIconBerries, "Wild berry season", "While wild bushes have Salmonberries or Blackberries on them, shows the berry. Click to see which places have the most. Works with modded maps.",
                "salmonberry blackberry berry bush forage season", IconOr("berries", "leaf"));
            yield return RowToggle(KeyIconIsland, "Ginger Island weather", "Once Willy's boat is fixed, shows when it will rain or storm on Ginger Island tomorrow (so you know the island farm gets watered).",
                "ginger island weather rain forecast tomorrow parrot", IconOr("islandweather", "weather"));
            yield return RowToggle(KeyIconBirthday, "Birthday faces", "A face for each villager whose birthday it is, until you give them a gift. Point at it to see loved gifts you're carrying.",
                "birthday gift villager face portrait", IconOr("birthdaycake", "gift"));
        }

        /// <summary>Like RowToggle, but off until the player turns it on (older options keep their default).</summary>
        private static ToggleOption RowToggleOff(string key, string label, string description, string keywords, string icon)
            => new(key, label, () => On(key), v => Set(key, v ? 1 : 0)) { Description = description, Keywords = keywords, Icon = icon };

        private static ToggleOption RowToggle(string key, string label, string description, string keywords, string icon)
            => new(key, label, () => Val(key, 1) != 0, v => Set(key, v)) { Description = description, Keywords = keywords, Icon = icon };
    }
}
