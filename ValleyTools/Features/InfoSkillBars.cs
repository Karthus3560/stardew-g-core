using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Info page: a panel with a progress bar for every skill at once, skills from other mods included.</summary>
    internal sealed partial class InfoModule
    {
        private const string KeyXpAll = "info.xp.all";

        private static ToggleOption AllSkillsRow() => new(KeyXpAll, "Every skill at once", () => On(KeyXpAll), v => Set(KeyXpAll, v ? 1 : 0))
        {
            Description = "A panel in the bottom-left corner with a bar for every skill: its level and how far the next one is. Skills added by other mods (through SpaceCore, such as cooking) are in it too, and Mastery once all five skills are at level 10. It takes the place of the single experience bar.",
            Keywords = "xp experience all skills bars progress modded spacecore cooking mastery panel",
            Icon = IconOr("skillbars", "xpbar"),
        };

        /// <summary>The bottom-left messages start above the panel instead of under it.</summary>
        private static void MessageDraw_Prefix(ref int heightUsed)
        {
            if (heightUsed != 0 || !On(KeyXpAll) || allSkillsHeight.Value <= 64)
                return;
            heightUsed = allSkillsHeight.Value - 48;
        }

        private static readonly StardewModdingAPI.Utilities.PerScreen<int> allSkillsHeight = new(() => 0);

        private void DrawAllSkills(SpriteBatch b)
        {
            var all = this.skills.Value.Values.ToList();
            if (all.Count == 0)
                return;
            var font = Game1.smallFont;
            const int row = 34, icon = 28, bar = 110, pad = 14, gap = 8;
            bool mastery = Game1.player.Level >= 25;
            int count = all.Count + (mastery ? 1 : 0);
            // long lists (many skill mods) go into columns
            int perColumn = Math.Max(1, Math.Min(count, (int)(Game1.uiViewport.Height * 0.45f) / row));
            int columns = (count + perColumn - 1) / perColumn;
            int levelW = (int)font.MeasureString("10").X;
            int cell = icon + gap + levelW + gap + bar;
            int w = pad * 2 + columns * cell + (columns - 1) * 16, h = pad * 2 + perColumn * row;
            int x0 = 16, y0 = Game1.uiViewport.Height - h - 16;
            var panel = new Rectangle(x0, y0, w, h);
            allSkillsHeight.Value = h + 16;
            this.barBounds.Value = panel;
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60), x0, y0, w, h, Color.White, 0.5f, drawShadow: false);
            int mx = Game1.getMouseX(ui_scale: true), my = Game1.getMouseY(ui_scale: true);
            string? tip = null;
            for (int i = 0; i < count; i++)
            {
                var at = new Rectangle(x0 + pad + i / perColumn * (cell + 16), y0 + pad + i % perColumn * row, cell, row);
                float fill;
                string level, text;
                Color color;
                if (i == all.Count)
                {
                    int m = MasteryTrackerMenu.getCurrentMasteryLevel();
                    int have = (int)Game1.stats.Get("MasteryExp"), from = MasteryTrackerMenu.getMasteryExpNeededForLevel(m);
                    int need = m >= 5 ? -1 : MasteryTrackerMenu.getMasteryExpNeededForLevel(m + 1);
                    fill = need > 0 ? (have - from) / (float)Math.Max(1, need - from) : 1f;
                    level = m.ToString();
                    color = MasteryColor;
                    text = $"{Tr.T("Mastery")} {m}" + (need > 0 ? $": {have:N0} / {need:N0}" : "");
                    Ui.IconAt(b, IconOr("skill_mastery", "star"), at.X, at.Y + (row - icon) / 2, icon);
                }
                else
                {
                    var s = all[i];
                    int n = LevelFor(s, s.Xp), floor = n == 0 ? 0 : s.Curve[n - 1], next = n < s.Curve.Length ? s.Curve[n] : -1;
                    fill = next > 0 ? (s.Xp - floor) / (float)Math.Max(1, next - floor) : 1f;
                    level = n.ToString();
                    color = s.Color;
                    text = $"{Tr.T(s.Name)} {n}" + (next > 0 ? Tr.F($": {s.Xp:N0} / {next:N0} XP") : "");
                    DrawSkillIcon(b, s, new Rectangle(at.X, at.Y + (row - icon) / 2, icon, icon), 1f);
                }
                Utility.drawTextWithShadow(b, level, font, new Vector2(at.X + icon + gap, at.Y + 2), Game1.textColor);
                DrawCozyBar(b, new Rectangle(at.Right - bar, at.Y + row / 2 - 6, bar, 12), Math.Clamp(fill, 0f, 1f), color, 1f);
                if (at.Contains(mx, my))
                    tip = text;
            }
            if (tip != null && Game1.activeClickableMenu == null)
                IClickableMenu.drawHoverText(b, tip, font);
        }
    }
}
