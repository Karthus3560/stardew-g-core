using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Characters;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Info page: the luck/weather badge and the birthday reminder.</summary>
    internal sealed partial class InfoModule
    {
        private static readonly string[] SeasonKeys = { "spring", "summer", "fall", "winter" };

        private bool badgeDirty = true;
        private string luckWord = "";
        private Color luckColor = Color.White;
        private Texture2D? weatherTexture;
        private Rectangle weatherSource;
        private string weatherWord = "";
        private string luckDetail = "";

        private DayTimeMoneyBox? reflectedBox;
        private IReflectedField<int>? questNoteTimer;
        private IReflectedField<int>? goldCoinTimer;

        /************ badge ************/

        private void RefreshBadge()
        {
            this.badgeDirty = false;
            double luck = Game1.player.DailyLuck;
            (this.luckWord, this.luckColor) = luck switch
            {
                > 0.07 => ("Great luck", new Color(40, 140, 40)),
                > 0.02 => ("Good luck", new Color(70, 130, 50)),
                >= -0.02 => ("So-so luck", Game1.textColor),
                >= -0.07 => ("Bad luck", new Color(170, 80, 40)),
                _ => ("Awful luck", new Color(180, 30, 30)),
            };
            this.luckDetail = Tr.F($"Today's luck: {luck * 100:+0.0;-0.0;0}%");

            string weather = Game1.weatherForTomorrow ?? "Sun";
            int season = Game1.dayOfMonth >= 28 ? (Game1.seasonIndex + 1) % 4 : Game1.seasonIndex;
            this.weatherTexture = Game1.mouseCursors;
            int icon;
            switch (weather)
            {
                case Game1.weather_rain: icon = 4; this.weatherWord = "rain"; break;
                case Game1.weather_lightning: icon = 5; this.weatherWord = "storms"; break;
                case Game1.weather_snow: icon = 7; this.weatherWord = "snow"; break;
                case Game1.weather_debris: icon = season == 2 ? 6 : season == 3 ? 7 : 3; this.weatherWord = "wind"; break;
                case Game1.weather_festival: icon = 1; this.weatherWord = "a festival"; break;
                case Game1.weather_wedding: icon = 0; this.weatherWord = "a wedding"; break;
                case Game1.weather_green_rain: icon = -1; this.weatherWord = "green rain"; break;
                default: icon = 2; this.weatherWord = weather == Game1.weather_sunny ? "sun" : (Framework.CustomWeather.NameOf(weather) ?? weather).ToLowerInvariant(); break;
            }
            if (icon < 0)
            {
                this.weatherTexture = Game1.mouseCursors_1_6;
                this.weatherSource = new Rectangle(243, 293, 12, 8);
            }
            else
                this.weatherSource = new Rectangle(317 + 12 * icon, 421, 12, 8);
        }

        private void DrawBadge(SpriteBatch b)
        {
            var box = Game1.dayTimeMoneyBox;
            if (box == null || Game1.player == null)
                return;
            if (this.badgeDirty || this.luckWord.Length == 0)
                this.RefreshBadge();

            // compact panel: [clover] luck word | tomorrow [icon], right-aligned under the clock box
            var font = Game1.smallFont;
            string luck = Tr.T(this.luckWord);
            Vector2 luckSize = font.MeasureString(luck);
            string tomorrow = Tr.T("Tmrw");
            Vector2 tmrwSize = font.MeasureString(tomorrow);
            int height = 52;
            int width = 12 + 28 + 6 + (int)luckSize.X + 14 + (int)tmrwSize.X + 6 + 36 + 14;
            int right = (int)box.position.X + DayTimeMoneyBox.width - 12;
            int x = Math.Max(0, right - width);
            int y = (int)box.position.Y + DayTimeMoneyBox.height + 8;
            if (this.VanillaNoteShowing(box))
                y += 84; // the game's own quest/coin pop-ups sit right under the box
            if (RowOn && this.rowIcons.Value.Count > 0)
                y = Math.Max(y, RowAnchor(box).Bottom + 10); // below the icon row on the journal line

            var panel = new Rectangle(x, y, width, height);
            this.badgeBounds.Value = panel;
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60), panel.X, panel.Y, panel.Width, panel.Height, Color.White, 0.5f, drawShadow: false);
            int cx = x + 12;
            Ui.IconAt(b, "clover", cx, y + (height - 28) / 2, 28);
            cx += 34;
            Utility.drawTextWithShadow(b, luck, font, new Vector2(cx, y + (height - luckSize.Y) / 2 + 2), this.luckColor);
            cx += (int)luckSize.X + 14;
            Utility.drawTextWithShadow(b, tomorrow, font, new Vector2(cx, y + (height - tmrwSize.Y) / 2 + 2), Game1.textColor * 0.8f);
            cx += (int)tmrwSize.X + 6;
            if (this.weatherTexture != null)
                b.Draw(this.weatherTexture, new Vector2(cx, y + (height - 24) / 2), this.weatherSource, Color.White, 0f, Vector2.Zero, 3f, SpriteEffects.None, 1f);

            if (panel.Contains(Game1.getMouseX(), Game1.getMouseY()) && Game1.activeClickableMenu == null)
                IClickableMenu.drawHoverText(b, Tr.F($"{this.luckDetail}\nTomorrow: {this.weatherWord}"), font);
        }

        /// <summary>True while the game shows its own pop-up right under the clock box.</summary>
        private bool VanillaNoteShowing(DayTimeMoneyBox box)
        {
            if (box.questPingTimer > 0)
                return true;
            if (!ReferenceEquals(box, this.reflectedBox))
            {
                this.reflectedBox = box;
                this.questNoteTimer = Mod.Helper.Reflection.GetField<int>(box, "questNotificationTimer", required: false);
                this.goldCoinTimer = Mod.Helper.Reflection.GetField<int>(box, "goldCoinTimer", required: false);
            }
            return (this.questNoteTimer?.GetValue() ?? 0) > 0 || (this.goldCoinTimer?.GetValue() ?? 0) > 0;
        }

        /************ birthdays ************/

        private static void AnnounceBirthdays(bool includeTomorrow)
        {
            string season = Game1.currentSeason;
            int day = Game1.dayOfMonth;
            string nextSeason = day >= 28 ? SeasonKeys[(Game1.seasonIndex + 1) % 4] : season;
            int nextDay = day >= 28 ? 1 : day + 1;

            // with expansions several villagers can share a birthday (up to three with SVE, Ridgeside and East Scarp), so each day gets one message
            var villagers = BirthdayVillagers();
            var today = villagers.Where(n => n.Birthday_Season == season && n.Birthday_Day == day).ToList();
            var tomorrow = includeTomorrow ? villagers.Where(n => n.Birthday_Season == nextSeason && n.Birthday_Day == nextDay).ToList() : new List<NPC>();

            if (today.Count == 1)
            {
                string gifts = LovedGiftsCarried(today[0]);
                Game1.addHUDMessage(new HUDMessage(Tr.F($"Today is {today[0].displayName}'s birthday!") + (gifts.Length > 0 ? Tr.F($" You have: {gifts}") : "")) { noIcon = true, timeLeft = 8000f });
            }
            else if (today.Count > 1)
            {
                Game1.addHUDMessage(new HUDMessage(Tr.F($"Birthdays today: {JoinNames(today)}!")) { noIcon = true, timeLeft = 9000f });
                foreach (var npc in today)
                {
                    string gifts = LovedGiftsCarried(npc);
                    if (gifts.Length > 0)
                        Game1.addHUDMessage(new HUDMessage(Tr.F($"For {npc.displayName} you have: {gifts}")) { noIcon = true, timeLeft = 8000f });
                }
            }

            if (tomorrow.Count == 1)
                Game1.addHUDMessage(new HUDMessage(Tr.F($"Tomorrow is {tomorrow[0].displayName}'s birthday.")) { noIcon = true, timeLeft = 6000f });
            else if (tomorrow.Count > 1)
                Game1.addHUDMessage(new HUDMessage(Tr.F($"Birthdays tomorrow: {JoinNames(tomorrow)}.")) { noIcon = true, timeLeft = 7000f });
        }

        /// <summary>"Abigail", "Abigail and Claire", "Morgan, Rosa and Michael".</summary>
        private static string JoinNames(List<NPC> npcs)
        {
            var names = npcs.Select(n => n.displayName).ToList();
            return names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];
        }

        /************ TV and cart reminders ************/

        private static void AnnounceShows(bool tv, bool cart)
        {
            int dayOfWeek = Game1.dayOfMonth % 7; // 0 Sunday, 3 Wednesday, 5 Friday
            if (tv && (dayOfWeek == 0 || dayOfWeek == 3) && !Utility.isFestivalDay())
            {
                string text = dayOfWeek == 0
                    ? "The Queen of Sauce has a new recipe on TV today."
                    : "The Queen of Sauce rerun is on TV today.";
                Game1.addHUDMessage(new HUDMessage(text) { noIcon = true, timeLeft = 7000f });
            }
            if (cart && CartToday())
                Game1.addHUDMessage(new HUDMessage(Tr.T("The Traveling Cart is in Cindersap Forest today, 6am to 8pm.")) { noIcon = true, timeLeft = 7000f });
        }

        private static bool CartToday()
        {
            if (Game1.getLocationFromName("Forest") is StardewValley.Locations.Forest forest)
            {
                try
                {
                    return forest.ShouldTravelingMerchantVisitToday();
                }
                catch
                {
                    // fall through to the usual days
                }
            }
            int dayOfWeek = Game1.dayOfMonth % 7;
            return dayOfWeek == 0 || dayOfWeek == 5;
        }

        private static List<NPC> BirthdayVillagers()
        {
            var list = new List<NPC>();
            var seen = new HashSet<string>();
            Utility.ForEachVillager(npc =>
            {
                try
                {
                    if (npc is not Child && npc.CanSocialize && !string.IsNullOrEmpty(npc.Birthday_Season) && seen.Add(npc.Name))
                        list.Add(npc);
                }
                catch
                {
                    // skip NPCs with broken data
                }
                return true;
            });
            return list;
        }

        /// <summary>Up to three loved gifts for this villager that the player is carrying.</summary>
        private static string LovedGiftsCarried(NPC npc)
        {
            var names = new List<string>();
            foreach (var item in Game1.player.Items)
            {
                if (item is not StardewValley.Object obj || !obj.canBeGivenAsGift())
                    continue;
                try
                {
                    int taste = npc.getGiftTasteForThisItem(obj);
                    if ((taste == NPC.gift_taste_love || taste == NPC.gift_taste_stardroptea) && !names.Contains(obj.DisplayName))
                        names.Add(obj.DisplayName);
                }
                catch
                {
                    // ignore items the taste check can't handle
                }
            }
            return names.Count > 3 ? string.Join(", ", names.Take(3)) + $" +{names.Count - 3}" : string.Join(", ", names);
        }
    }
}
