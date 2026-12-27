using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Info page: the experience bar, floating "+XP" numbers and the level-up popup. Covers the five skills, Mastery and SpaceCore skills.</summary>
    internal sealed partial class InfoModule
    {
        private const string KeyXpBar = "info.xp.bar";
        private const string KeyXpGain = "info.xp.gain";
        private const string KeyXpLevel = "info.xp.levelup";
        private const string KeyXpAlways = "info.xp.always";

        private const double BarSeconds = 6;

        private static readonly string[] SkillNames = { "Farming", "Fishing", "Foraging", "Mining", "Combat" };
        private static readonly Rectangle[] SkillIconRects =
        {
            new(10, 428, 10, 10), new(20, 428, 10, 10), new(60, 428, 10, 10), new(30, 428, 10, 10), new(120, 428, 10, 10),
        };
        /// <summary>Each skill's own cozy colour: spring green, sky blue, moss, amethyst, rose.</summary>
        private static readonly Color[] SkillColors =
        {
            new(126, 200, 80), new(92, 172, 238), new(112, 168, 74), new(168, 120, 214), new(236, 96, 120),
        };
        private static readonly string[] SkillIcons = { "skill_farming", "skill_fishing", "skill_foraging", "skill_mining", "skill_combat" };
        private static readonly Color MasteryColor = new(240, 192, 64);

        /// <summary>A skill G-Core tracks: vanilla by index, SpaceCore by id.</summary>
        private sealed class SkillState
        {
            public string Key = "";
            public string Name = "";
            public int Xp = -1;
            public string IconName = "";
            public Texture2D? IconTex;
            public Rectangle IconSrc;
            public Color Color;
            public Func<int> ReadXp = () => 0;
            public int[] Curve = Array.Empty<int>();
        }

        private sealed class FloatText
        {
            public string Text = "";
            public Color Color;
            public double Age;
        }

        private readonly PerScreen<Dictionary<string, SkillState>> skills = new(() => new Dictionary<string, SkillState>());
        private readonly PerScreen<string> lastSkill = new(() => "");
        private readonly PerScreen<double> barShownAt = new(() => -100);
        private readonly PerScreen<List<FloatText>> floats = new(() => new List<FloatText>());
        private readonly PerScreen<(string Text, Color Color, SkillState Skill, double At)?> levelPopup = new();
        private readonly PerScreen<long> skillsFor = new(() => -1);
        private readonly PerScreen<Rectangle> barBounds = new(() => Rectangle.Empty);

        private static bool XpAnyOn => Val(KeyXpBar, 1) != 0 || Val(KeyXpGain, 1) != 0 || Val(KeyXpLevel, 1) != 0 || On(KeyXpAll);
        private static double Now => Game1.currentGameTime?.TotalGameTime.TotalSeconds ?? 0;

        private void HookXp()
        {
            Mod.Helper.Events.Display.RenderedWorld += (_, e) =>
            {
                if (Context.IsWorldReady && Val(KeyXpGain, 1) != 0 && !Game1.game1.takingMapScreenshot)
                    this.SafeDraw("XP numbers", () => this.DrawFloats(e.SpriteBatch));
            };
        }

        /************ tracking ************/

        private void BuildSkills()
        {
            var map = new Dictionary<string, SkillState>();
            var player = Game1.player;
            for (int i = 0; i < 5; i++)
            {
                int index = i;
                map[i.ToString()] = new SkillState
                {
                    Key = i.ToString(),
                    Name = SkillNames[i],
                    IconName = SkillIcons[i],
                    IconTex = Game1.mouseCursors,
                    IconSrc = SkillIconRects[i],
                    Color = SkillColors[i],
                    ReadXp = () => Game1.player.experiencePoints[index],
                    Curve = Enumerable.Range(1, 10).Select(Farmer.getBaseExperienceForLevel).ToArray(),
                };
            }
            foreach (var custom in SpaceCoreSkills())
                map[custom.Key] = custom;
            foreach (var s in map.Values)
                s.Xp = s.ReadXp();
            this.skills.Value = map;
            this.skillsFor.Value = (long)player.UniqueMultiplayerID;
        }

        /// <summary>Custom skills registered with SpaceCore (Magic, Cooking, Archaeology...), read by reflection so G-Core needs no SpaceCore reference.</summary>
        private static IEnumerable<SkillState> SpaceCoreSkills()
        {
            Type? skillsType = Mod.Helper.ModRegistry.IsLoaded("spacechase0.SpaceCore") ? HarmonyLib.AccessTools.TypeByName("SpaceCore.Skills") : null;
            if (skillsType == null)
                yield break;
            var list = skillsType.GetMethod("GetSkillList", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null) as string[];
            var getSkill = skillsType.GetMethod("GetSkill", BindingFlags.Public | BindingFlags.Static);
            var getXp = skillsType.GetMethod("GetExperienceFor", BindingFlags.Public | BindingFlags.Static);
            if (list == null || getSkill == null || getXp == null)
                yield break;
            foreach (string id in list)
            {
                object? skill = getSkill.Invoke(null, new object[] { id });
                if (skill == null)
                    continue;
                var t = skill.GetType();
                string name = t.GetMethod("GetName")?.Invoke(skill, null) as string ?? TeleportFeatures.Prettify(id);
                var icon = t.GetProperty("Icon")?.GetValue(skill) as Texture2D;
                int[] curve = t.GetProperty("ExperienceCurve")?.GetValue(skill) as int[] ?? Array.Empty<int>();
                var color = t.GetProperty("ExperienceBarColor")?.GetValue(skill) is Color c ? c : Color.MediumPurple;
                string skillId = id;
                yield return new SkillState
                {
                    Key = "sc:" + id,
                    Name = name,
                    IconName = icon == null ? "skill_custom" : "",
                    IconTex = icon,
                    IconSrc = icon?.Bounds ?? Rectangle.Empty,
                    Color = color,
                    Curve = curve,
                    ReadXp = () => getXp.Invoke(null, new object[] { Game1.player, skillId }) is int xp ? xp : 0,
                };
            }
        }

        private static int LevelFor(SkillState s, int xp)
        {
            int level = 0;
            while (level < s.Curve.Length && xp >= s.Curve[level])
                level++;
            return level;
        }

        private void UpdateXp(uint ticks)
        {
            if (!XpAnyOn || Game1.player == null)
                return;
            if (this.skillsFor.Value != (long)Game1.player.UniqueMultiplayerID || this.skills.Value.Count == 0)
            {
                this.BuildSkills();
                return;
            }
            if (ticks % 6 != 0)
                return;
            foreach (var s in this.skills.Value.Values)
            {
                int xp;
                try
                {
                    xp = s.ReadXp();
                }
                catch
                {
                    continue;
                }
                int gained = xp - s.Xp;
                if (gained == 0)
                    continue;
                int oldXp = s.Xp;
                s.Xp = xp;
                if (gained < 0)
                    continue; // a reset or another mod lowering XP: just follow it
                this.lastSkill.Value = s.Key;
                this.barShownAt.Value = Now;
                if (Val(KeyXpGain, 1) != 0)
                    this.floats.Value.Add(new FloatText { Text = $"+{gained} {Tr.T(s.Name)}", Color = s.Color });
                int oldLevel = LevelFor(s, oldXp), newLevel = LevelFor(s, xp);
                if (newLevel > oldLevel && Val(KeyXpLevel, 1) != 0)
                {
                    this.levelPopup.Value = (Tr.F($"{s.Name} level {newLevel}!"), s.Color, s, Now);
                    Game1.playSound("achievement");
                    Game1.addHUDMessage(new HUDMessage(Tr.F($"{s.Name} reached level {newLevel}. It takes effect after you sleep.")) { noIcon = true, timeLeft = 6000f });
                }
            }
        }

        /************ drawing ************/

        private void DrawFloats(SpriteBatch b)
        {
            var list = this.floats.Value;
            if (list.Count == 0 || Game1.player == null)
                return;
            double dt = Game1.currentGameTime?.ElapsedGameTime.TotalSeconds ?? 0.016;
            var font = Game1.smallFont;
            var basePos = Game1.GlobalToLocal(Game1.viewport, Game1.player.getStandingPosition() + new Vector2(0, -150));
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var f = list[i];
                f.Age += dt;
                if (f.Age > 1.6)
                {
                    list.RemoveAt(i);
                    continue;
                }
                float alpha = f.Age < 1.0 ? 1f : (float)(1 - (f.Age - 1.0) / 0.6);
                int stack = list.Count - 1 - i; // newer numbers sit lower, older ones have drifted up
                const float scale = 1.25f;
                Vector2 size = font.MeasureString(f.Text) * scale;
                var pos = basePos + new Vector2(-size.X / 2, (float)(-f.Age * 40) - stack * 4);
                // dark outline first so the number reads on any floor, grass or snow
                var outline = new Color(30, 20, 10) * (0.85f * alpha);
                for (int ox = -2; ox <= 2; ox += 2)
                {
                    for (int oy = -2; oy <= 2; oy += 2)
                    {
                        if (ox != 0 || oy != 0)
                            b.DrawString(font, f.Text, pos + new Vector2(ox, oy), outline, 0f, Vector2.Zero, scale, SpriteEffects.None, 0.99f);
                    }
                }
                b.DrawString(font, f.Text, pos, Color.Lerp(f.Color, Color.White, 0.25f) * alpha, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
            }
        }

        private void DrawXpBar(SpriteBatch b)
        {
            this.barBounds.Value = Rectangle.Empty;
            if (On(KeyXpAll))
            {
                this.DrawAllSkills(b);
                return;
            }
            if (Val(KeyXpBar, 1) == 0 || this.skills.Value.Count == 0)
                return;
            string key = this.lastSkill.Value;
            if (key.Length == 0)
            {
                if (Val(KeyXpAlways, 0) == 0)
                    return;
                key = GuessSkill();
            }
            double since = Now - this.barShownAt.Value;
            float alpha = 1f;
            if (Val(KeyXpAlways, 0) == 0)
            {
                if (since > BarSeconds + 1)
                    return;
                if (since > BarSeconds)
                    alpha = (float)(BarSeconds + 1 - since);
            }
            if (!this.skills.Value.TryGetValue(key, out var s))
                return;

            int xp = s.Xp, level = LevelFor(s, xp);
            int floor = level == 0 ? 0 : s.Curve[level - 1];
            int next = level < s.Curve.Length ? s.Curve[level] : -1;
            string label = $"{Tr.T(s.Name)} {level}";
            float fill;
            string tip;
            Color barColor = s.Color;
            bool masteryIcon = false;
            if (next > 0)
            {
                fill = (xp - floor) / (float)(next - floor);
                tip = Tr.F($"{s.Name} level {level}: {xp:N0} / {next:N0} XP ({next - xp:N0} to go)");
            }
            else if (s.Key.Length == 1 && Game1.player.Level >= 25)
            {
                // all skills maxed: show Mastery progress instead
                int mastery = MasteryTrackerMenu.getCurrentMasteryLevel();
                int have = (int)Game1.stats.Get("MasteryExp");
                int need = mastery >= 5 ? -1 : MasteryTrackerMenu.getMasteryExpNeededForLevel(mastery + 1);
                int from = MasteryTrackerMenu.getMasteryExpNeededForLevel(mastery);
                label = Tr.F($"Mastery {mastery}");
                barColor = MasteryColor;
                masteryIcon = true;
                fill = need > 0 ? (have - from) / (float)Math.Max(1, need - from) : 1f;
                tip = need > 0 ? Tr.F($"{s.Name} is maxed. Mastery {mastery}: {have:N0} / {need:N0} ({need - have:N0} to go)") : Tr.F($"{s.Name} is maxed and Mastery is complete.");
            }
            else
            {
                fill = 1f;
                tip = Tr.F($"{s.Name} is at its highest level.");
            }
            fill = Math.Clamp(fill, 0f, 1f);

            var font = Game1.smallFont;
            const int barW = 180, barH = 16, iconW = 48;
            int labelW = (int)font.MeasureString(label).X;
            int w = 14 + iconW + 10 + Math.Max(barW, labelW) + 16, h = 78;
            int x = 16, y = Game1.uiViewport.Height - h - 16;
            var panel = new Rectangle(x, y, w, h);
            this.barBounds.Value = panel;
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60), x, y, w, h, Color.White * alpha, 0.5f, drawShadow: false);
            var iconRect = new Rectangle(x + 14, y + (h - iconW) / 2, iconW, iconW);
            if (masteryIcon && Mod.Icons.ContainsKey("skill_mastery"))
                Ui.IconAt(b, "skill_mastery", iconRect.X, iconRect.Y, iconW, Color.White * alpha);
            else
                DrawSkillIcon(b, s, iconRect, alpha);
            int tx = x + 14 + iconW + 10;
            Utility.drawTextWithShadow(b, label, font, new Vector2(tx, y + 12), Color.Lerp(barColor, Game1.textColor, 0.55f) * alpha);
            DrawCozyBar(b, new Rectangle(tx, y + 48, barW, barH), fill, barColor, alpha);

            if (panel.Contains(Game1.getMouseX(), Game1.getMouseY()) && Game1.activeClickableMenu == null)
            {
                this.barShownAt.Value = Now; // keep it up while you read it
                IClickableMenu.drawHoverText(b, tip, font);
            }
        }

        private void DrawLevelPopup(SpriteBatch b)
        {
            if (this.levelPopup.Value is not { } pop)
                return;
            double age = Now - pop.At;
            if (age > 3.5)
            {
                this.levelPopup.Value = null;
                return;
            }
            float alpha = age < 0.25 ? (float)(age / 0.25) : age > 3 ? (float)((3.5 - age) / 0.5) : 1f;
            var font = Game1.dialogueFont;
            Vector2 size = font.MeasureString(pop.Text);
            int w = (int)size.X + 32 + 64, h = 84;
            int x = (Game1.uiViewport.Width - w) / 2;
            int y = (int)(Game1.uiViewport.Height * 0.22f) - (int)(Math.Min(age, 0.25) * 40);
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60), x, y, w, h, Color.White * alpha, 1f, drawShadow: true);
            DrawSkillIcon(b, pop.Skill, new Rectangle(x + 16, y + (h - 48) / 2, 48, 48), alpha);
            Utility.drawTextWithShadow(b, pop.Text, font, new Vector2(x + 72, y + (h - size.Y) / 2 + 4), Color.Lerp(pop.Color, Game1.textColor, 0.35f) * alpha);
        }

        /// <summary>The skill's own cozy icon, or the mod's icon for custom skills.</summary>
        private static void DrawSkillIcon(SpriteBatch b, SkillState s, Rectangle r, float alpha)
        {
            if (s.IconName.Length > 0 && Mod.Icons.ContainsKey(s.IconName))
                Ui.IconAt(b, s.IconName, r.X, r.Y, r.Width, Color.White * alpha);
            else if (s.IconTex != null)
                b.Draw(s.IconTex, Fit(s.IconSrc, r), s.IconSrc, Color.White * alpha);
        }

        /// <summary>A soft rounded bar: dark border, a pale track, the skill-coloured fill with a shine and a sparkle at its tip.</summary>
        private static void DrawCozyBar(SpriteBatch b, Rectangle r, float fill, Color color, float alpha)
        {
            var border = Color.Lerp(color, new Color(60, 35, 20), 0.7f) * alpha;
            var track = Color.Lerp(color, Color.White, 0.72f) * alpha;
            // rounded ends: the border is two rectangles crossed, one pixel-step in at the corners
            b.Draw(Game1.staminaRect, new Rectangle(r.X + 2, r.Y - 2, r.Width - 4, r.Height + 4), border);
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Y, r.Width, r.Height), border);
            b.Draw(Game1.staminaRect, new Rectangle(r.X + 2, r.Y + 1, r.Width - 4, r.Height - 2), track);
            int fw = (int)((r.Width - 4) * fill);
            if (fw > 0)
            {
                b.Draw(Game1.staminaRect, new Rectangle(r.X + 2, r.Y + 1, fw, r.Height - 2), color * alpha);
                b.Draw(Game1.staminaRect, new Rectangle(r.X + 2, r.Y + 2, fw, 3), Color.White * (0.45f * alpha));
                b.Draw(Game1.staminaRect, new Rectangle(r.X + 2, r.Bottom - 4, fw, 2), Color.Lerp(color, Color.Black, 0.25f) * alpha);
                if (fill < 1f)
                {
                    float pulse = 0.6f + 0.4f * (float)Math.Sin(Now * 4);
                    var tip = new Vector2(r.X + 2 + fw, r.Center.Y);
                    b.Draw(Game1.staminaRect, new Rectangle((int)tip.X - 1, (int)tip.Y - 4, 3, 9), Color.White * (pulse * alpha));
                    b.Draw(Game1.staminaRect, new Rectangle((int)tip.X - 4, (int)tip.Y - 1, 9, 3), Color.White * (pulse * alpha));
                }
            }
        }

        /// <summary>Which skill the held tool points to, for the always-on bar before any XP has been gained.</summary>
        private static string GuessSkill() => Game1.player.CurrentTool switch
        {
            StardewValley.Tools.FishingRod => "1",
            StardewValley.Tools.Pickaxe => "3",
            StardewValley.Tools.Axe => "2",
            StardewValley.Tools.MeleeWeapon w when !w.isScythe() => "4",
            _ => "0",
        };

        /************ rows ************/

        private IEnumerable<MenuOption> XpRows()
        {
            yield return new HeaderOption("Experience");
            yield return RowToggle(KeyXpBar, "Experience bar", "A bar in the bottom-left corner for the skill you just gained XP in: level, progress to the next one, and Mastery once every skill is maxed. Point at it for exact numbers. Modded SpaceCore skills (Magic, Cooking...) count too.",
                "xp experience bar skill level progress mastery spacecore", IconOr("xpbar", "xp"));
            yield return new ToggleOption(KeyXpAlways, "Keep the bar on screen", () => Val(KeyXpAlways, 0) != 0, v => Set(KeyXpAlways, v))
            {
                Description = "Off: the bar fades a few seconds after you gain XP. On: it stays, showing the last skill you used (or the one your tool belongs to).",
                Keywords = "xp bar always visible fade",
                Icon = IconOr("xpbar", "xp"),
            };
            yield return AllSkillsRow();
            yield return RowToggle(KeyXpGain, "XP numbers", "Each time you gain experience, \"+8 Mining\" rises over your head in the skill's colour.",
                "xp gain floating numbers experience", IconOr("xpgain", "xp"));
            yield return RowToggle(KeyXpLevel, "Level-up popup", "The moment a skill reaches a new level, a banner and a sound tell you, instead of waiting for the night (the level itself still applies after you sleep, like in the base game).",
                "level up popup banner sound skill", IconOr("levelup", "star"));
        }
    }
}
