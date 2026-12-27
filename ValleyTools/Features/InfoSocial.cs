using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// Info page: Social tab extras. The next heart fills up from the bottom as you earn points,
    /// a little badge on the portrait says you've gifted them today (or that it's their birthday),
    /// and pointing at the hearts shows the exact points.
    /// </summary>
    internal sealed partial class InfoModule
    {
        private const string KeyHeartFill = "info.social.hearts";
        private const string KeyGiftMark = "info.social.gifts";

        private static bool HeartFillOn => Val(KeyHeartFill, 1) != 0;
        private static bool GiftMarkOn => Val(KeyGiftMark, 1) != 0;

        private static readonly Rectangle FullHeart = new(211, 428, 7, 6);
        private const int PointsPerHeart = 250;

        private void DrawSocialExtras(SpriteBatch b)
        {
            if (Game1.activeClickableMenu is not GameMenu game || game.GetCurrentPage() is not SocialPage page)
                return;

            string? tip = null;
            int mx = Game1.getMouseX(), my = Game1.getMouseY();
            for (int i = page.slotPosition; i < page.slotPosition + 5 && i < page.SocialEntries.Count && i < page.sprites.Count; i++)
            {
                var entry = page.SocialEntries[i];
                if (entry.IsPlayer || !Game1.player.friendshipData.TryGetValue(entry.InternalName, out var friendship))
                    continue;
                var portrait = page.sprites[i].bounds;
                var npc = Game1.getCharacterFromName(entry.InternalName);
                int maxHearts = npc != null ? Utility.GetMaximumHeartsForCharacter(npc) : 10;
                int points = friendship.Points;
                int hearts = points / PointsPerHeart;

                // where the game draws this person's hearts (two rows once there are more than 10)
                int rowY = portrait.Y + 64 - 28;
                Rectangle HeartRect(int n) => n < 10
                    ? new Rectangle(page.xPositionOnScreen + 320 - 4 + n * 32, rowY, 28, 24)
                    : new Rectangle(page.xPositionOnScreen + 320 - 4 + (n - 10) * 32, rowY + 28, 28, 24);

                if (HeartFillOn && hearts < maxHearts && points % PointsPerHeart > 0)
                {
                    // fill the next empty heart from the bottom, one sprite pixel row at a time (6 rows)
                    float part = (points % PointsPerHeart) / (float)PointsPerHeart;
                    int rows = Math.Clamp((int)Math.Ceiling(part * 6), 1, 6);
                    var r = HeartRect(hearts);
                    var src = new Rectangle(FullHeart.X, FullHeart.Y + 6 - rows, 7, rows);
                    b.Draw(Game1.mouseCursors, new Rectangle(r.X, r.Y + (6 - rows) * 4, 28, rows * 4), src, Color.White * 0.9f);
                }

                if (GiftMarkOn)
                {
                    string? badge = friendship.GiftsToday > 0 ? "giftmark" : npc != null && npc.isBirthday() ? "birthdaycake" : null;
                    if (badge != null && Mod.Icons.ContainsKey(badge))
                    {
                        var at = new Rectangle(portrait.X + 52, portrait.Y - 4, 34, 34); // top-right corner of the portrait (the slot itself spans the whole row)
                        Ui.IconAt(b, badge, at.X, at.Y, at.Width);
                        if (at.Contains(mx, my))
                            tip = badge == "giftmark"
                                ? Tr.F($"You gave {entry.DisplayName} a gift today.")
                                : Tr.F($"It's {entry.DisplayName}'s birthday! No gift from you yet.");
                    }
                }

                // pointing at the hearts: exact points
                var area = Rectangle.Union(HeartRect(0), HeartRect(Math.Min(Math.Max(maxHearts, 1), 10) - 1));
                if (maxHearts > 10)
                    area = Rectangle.Union(area, HeartRect(maxHearts - 1));
                if (HeartFillOn && area.Contains(mx, my))
                {
                    tip = hearts >= maxHearts
                        ? Tr.F($"{entry.DisplayName}: {points:N0} points, all {maxHearts} hearts.")
                        : Tr.F($"{entry.DisplayName}: {points:N0} points.\n{PointsPerHeart - points % PointsPerHeart:N0} more to {hearts + 1} hearts.");
                }
            }

            if (tip != null)
                IClickableMenu.drawHoverText(b, tip, Game1.smallFont);
            game.drawMouse(b);
        }

        private System.Collections.Generic.IEnumerable<MenuOption> SocialRows()
        {
            yield return new HeaderOption("Social tab");
            yield return RowToggle(KeyHeartFill, "Fill the next heart", "On the Social tab, the next heart fills up from the bottom as you earn friendship. Point at the hearts for the exact points and how many more you need.",
                "heart friendship points social tab progress fill exact", IconOr("heartfill", "heart"));
            yield return RowToggle(KeyGiftMark, "Gifted today mark", "On the Social tab, a little gift sits on the portrait of anyone you've given a gift today, and a cake on anyone whose birthday it is and who hasn't had a gift from you yet.",
                "gift today given social tab birthday cake mark", IconOr("giftmark", "gift"));
        }
    }
}
