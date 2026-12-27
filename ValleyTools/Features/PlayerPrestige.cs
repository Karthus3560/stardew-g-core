using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// All professions at once, and prestige: give a skill's ten levels up for a star and climb them again.
    /// Both remember on the farmer what they changed, so both can be taken back. Mods that rebuild the profession tree keep it to themselves.
    /// </summary>
    internal static partial class PlayerLife
    {
        private const string AllProfKey = "player.prof.all";
        private const string PrestigeKey = "player.prestige";
        /// <summary>On the farmer: the professions "All professions" added, separated by commas.</summary>
        private const string AddedKey = "K4rthus.StardewGCore/AddedProfessions";
        /// <summary>On the farmer, per skill: one "xp:professions" per star, separated by ';'.</summary>
        private const string StarsKey = "K4rthus.StardewGCore/Prestige.";
        private const int BonusPerStar = 10, MaxStars = 10;

        private static CheatSettings Cheats => ModEntry.Instance.Config.Cheats;
        private static bool AllOn => Cheats.Get(AllProfKey) != 0;
        private static bool PrestigeOn => Cheats.Get(PrestigeKey) != 0;

        private static readonly (string Id, string Name)[] TreeMods =
        {
            ("DaLion.Professions", "Walk of Life"),
            ("KediDili.VanillaPlusProfessions", "Vanilla Plus Professions"),
        };

        /// <summary>The installed mod that has its own levels 11-20 and profession tree, or null.</summary>
        private static string? TreeMod { get; } = TreeMods.FirstOrDefault(m => ModEntry.Instance.Helper.ModRegistry.IsLoaded(m.Id)).Name;

        /************ all professions ************/

        private static HashSet<int> Added
        {
            get => Game1.player.modData.TryGetValue(AddedKey, out string? list)
                ? list.Split(',').Select(t => int.TryParse(t, out int id) ? id : -1).Where(id => id != -1).ToHashSet() : new HashSet<int>();
            set
            {
                if (value.Count == 0)
                    Game1.player.modData.Remove(AddedKey);
                else
                    Game1.player.modData[AddedKey] = string.Join(",", value);
            }
        }

        /// <summary>A profession choice is waiting for tonight: leave the skill alone until it's made.</summary>
        private static bool ChoicePending(int skill) => Game1.player.newLevels.Any(p => p.X == skill && p.Y is (5 or 10));

        /// <summary>Keep the farmer's professions in line with the switch. Called now and then while a save is open.</summary>
        internal static void UpdateProfessions()
        {
            if (TreeMod != null || Game1.activeClickableMenu is LevelUpMenu || Game1.newDay)
                return;
            bool any = Game1.player.modData.ContainsKey(AddedKey);
            if (!AllOn && !any)
                return;
            var p = Game1.player;
            var added = Added;
            int before = added.Count;
            added.RemoveWhere(id => !p.professions.Contains(id)); // taken off elsewhere, for example at the Statue of Uncertainty
            if (!AllOn)
            {
                foreach (int id in added)
                    RemoveAny(id);
                Added = new HashSet<int>();
                if (added.Count > 0)
                    Say(Tr.T("The extra professions are gone; the ones you chose stay."));
                return;
            }

            int gained = 0;
            for (int skill = 0; skill < 5; skill++)
            {
                if (ChoicePending(skill))
                    continue;
                int level = p.GetUnmodifiedSkillLevel(skill);
                int count = level >= 10 ? 6 : level >= 5 ? 2 : 0;
                for (int id = skill * 6; id < skill * 6 + count; id++)
                    gained += Give(id, added);
            }
            foreach (var (id, _) in CustomProfessions(true))
                gained += Give(id, added);
            if (gained > 0 || added.Count != before)
                Added = added;
            if (gained > 0)
                Say(string.Format(Tr.T("Professions added: {0}. You have every one your levels allow."), gained));
        }

        private static int Give(int id, HashSet<int> added)
        {
            var p = Game1.player;
            if (!p.professions.Add(id))
                return 0;
            added.Add(id);
            if (id is 24 or 27)
            {
                int plus = id == 24 ? 15 : 25;
                p.maxHealth += plus;
                p.health += plus;
            }
            else if (id >= 30 || id < 0)
                CustomPerk(id, "DoImmediateProfessionPerk");
            return 1;
        }

        private static void RemoveAny(int id)
        {
            if (id is >= 0 and < 30)
                GameLocation.RemoveProfession(id);
            else if (Game1.player.professions.Remove(id))
                CustomPerk(id, "UndoImmediateProfessionPerk");
        }

        /************ skills from other mods (SpaceCore) ************/

        private static void CustomPerk(int id, string method)
        {
            foreach (var (have, profession) in CustomProfessions(false))
                if (have == id)
                    profession.GetType().GetMethod(method)?.Invoke(profession, null);
        }

        /// <summary>Professions of skills added through SpaceCore; with <paramref name="reached"/> only those your level allows and with no choice waiting.</summary>
        private static List<(int Id, object Profession)> CustomProfessions(bool reached)
        {
            var found = new List<(int, object)>();
            Type? skills = ModEntry.Instance.Helper.ModRegistry.IsLoaded("spacechase0.SpaceCore") ? AccessTools.TypeByName("SpaceCore.Skills") : null;
            if (skills == null)
                return found;
            const BindingFlags any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            if (skills.GetMethod("GetSkillList", any)?.Invoke(null, null) is not string[] ids || skills.GetMethod("GetSkill", any) is not { } getSkill || skills.GetMethod("GetSkillLevel", any) is not { } getLevel)
                return found;
            var waiting = (skills.GetProperty("NewLevels", any)?.GetValue(null) as IEnumerable)?.OfType<KeyValuePair<string, int>>().Select(n => n.Key).ToHashSet();
            foreach (string id in ids)
            {
                object? skill = getSkill.Invoke(null, new object[] { id });
                if (skill == null || reached && (waiting == null || waiting.Contains(id)))
                    continue;
                int level = getLevel.Invoke(null, new object[] { Game1.player, id }) is int l ? l : 0;
                if (skill.GetType().GetProperty("ProfessionsForLevels")?.GetValue(skill) is not IEnumerable pairs)
                    continue;
                foreach (object pair in pairs)
                {
                    var type = pair.GetType();
                    if (reached && (type.GetProperty("Level")?.GetValue(pair) is not int need || level < need))
                        continue;
                    foreach (string side in new[] { "First", "Second" })
                    {
                        object? profession = type.GetProperty(side)?.GetValue(pair);
                        if (profession?.GetType().GetMethod("GetVanillaId")?.Invoke(profession, null) is int number)
                            found.Add((number, profession));
                    }
                }
            }
            return found;
        }

        /************ prestige ************/

        private static List<string> Stars(int skill)
            => Game1.player.modData.TryGetValue(StarsKey + skill, out string? list) && list.Length > 0 ? list.Split(';').ToList() : new List<string>();

        internal static int StarCount(Farmer who, int skill)
            => who.modData.TryGetValue(StarsKey + skill, out string? list) && list.Length > 0 ? list.Count(c => c == ';') + 1 : 0;

        /// <summary>XP earned with the stars of that skill counted in.</summary>
        internal static int WithStars(Farmer who, int skill, int amount)
            => PrestigeOn && TreeMod == null && StarCount(who, skill) is > 0 and var stars ? (int)Math.Round(amount * (1 + stars * BonusPerStar / 100f)) : amount;

        private static bool CanPrestige(int skill)
            => Context.IsWorldReady && PrestigeOn && TreeMod == null && Game1.player.GetUnmodifiedSkillLevel(skill) >= 10 && !Game1.player.newLevels.Any(p => p.X == skill) && StarCount(Game1.player, skill) < MaxStars;

        private static void SetLevel(int skill, int level)
        {
            var p = Game1.player;
            var field = skill switch { 0 => p.farmingLevel, 1 => p.fishingLevel, 2 => p.foragingLevel, 3 => p.miningLevel, _ => p.combatLevel };
            field.Value = level;
        }

        /// <summary>Health that combat levels gave so far: 5 for each one but 5 and 10, once you've slept on it.</summary>
        private static int CombatHealth()
        {
            var p = Game1.player;
            return 5 * Enumerable.Range(1, Math.Min(10, p.GetUnmodifiedSkillLevel(4))).Count(l => l is not (5 or 10) && !p.newLevels.Contains(new Point(4, l)));
        }

        private static void AskPrestige(int skill)
        {
            if (!CanPrestige(skill))
                return;
            string name = Tr.T(PlayerFeatures.SkillNames[skill]);
            string text = string.Format(Tr.T("{0} goes back to level 0 and you climb it again. You keep your professions and recipes, choose another one at levels 5 and 10, and earn {1}% more {0} XP for good. The Mastery Cave stays closed, and mastery XP waits, until all five skills are at level 10 again. You can take it back."), name, BonusPerStar)
                + (skill == 4 ? " " + Tr.T("The health from combat levels comes back as you climb.") : "");
            var back = Game1.activeClickableMenu;
            int wrap = Math.Min(900, Game1.uiViewport.Width - 160);
            Game1.activeClickableMenu = new ConfirmationDialog(Game1.parseText(text, Game1.dialogueFont, wrap), _ =>
            {
                Prestige(skill);
                Game1.activeClickableMenu = back;
            }, _ => Game1.activeClickableMenu = back);
        }

        internal static void Prestige(int skill)
        {
            if (!CanPrestige(skill))
                return;
            var p = Game1.player;
            var stars = Stars(skill);
            var added = Added; // those belong to the All professions switch
            stars.Add($"{p.experiencePoints[skill]}:{string.Join("|", p.professions.Where(id => id >= skill * 6 && id < skill * 6 + 6 && !added.Contains(id)))}");
            p.modData[StarsKey + skill] = string.Join(";", stars);
            if (skill == 4)
            {
                p.maxHealth -= CombatHealth();
                p.health = Math.Min(p.health, p.maxHealth);
            }
            SetLevel(skill, 0);
            p.experiencePoints[skill] = 0;
            Game1.playSound("newArtifact");
            Say(string.Format(Tr.T("{0}: prestige {1}. Level 0 again, with {2}% more XP."), Tr.T(PlayerFeatures.SkillNames[skill]), stars.Count, stars.Count * BonusPerStar));
        }

        /// <summary>Give the last star back: the level, XP and professions from before it (or the XP you have now, if that's more).</summary>
        internal static void UndoPrestige(int skill)
        {
            var p = Game1.player;
            var stars = Stars(skill);
            if (stars.Count == 0 || TreeMod != null)
                return;
            string[] last = stars[^1].Split(':');
            stars.RemoveAt(stars.Count - 1);
            if (stars.Count == 0)
                p.modData.Remove(StarsKey + skill);
            else
                p.modData[StarsKey + skill] = string.Join(";", stars);

            int xp = Math.Max(int.TryParse(last[0], out int was) ? was : 15000, p.experiencePoints[skill]);
            int health = skill == 4 ? CombatHealth() : 0;
            p.newLevels.RemoveWhere(n => n.X == skill);
            p.experiencePoints[skill] = xp;
            SetLevel(skill, 10);
            if (skill == 4)
            {
                p.maxHealth += CombatHealth() - health;
                p.health = Math.Min(p.health, p.maxHealth);
            }

            var before = (last.Length > 1 ? last[1] : "").Split('|').Select(t => int.TryParse(t, out int id) ? id : -1).ToHashSet();
            var added = Added;
            for (int id = skill * 6; id < skill * 6 + 6; id++)
            {
                if (before.Contains(id))
                    Give(id, new HashSet<int>());
                else if (!added.Contains(id))
                    GameLocation.RemoveProfession(id);
            }
            LevelUpMenu.AddMissedProfessionChoices(p);
            Game1.playSound("achievement");
            Say(string.Format(Tr.T("{0} is back at level 10, with the professions from before."), Tr.T(PlayerFeatures.SkillNames[skill])));
        }

        /************ the level-up screen ************/

        private static HashSet<int>? ownedBefore;
        private static readonly AccessTools.FieldRef<LevelUpMenu, bool>? choiceReady = Field<bool>("hasUpdatedProfessions");
        private static readonly AccessTools.FieldRef<LevelUpMenu, List<int>>? choices = Field<List<int>>("professionsToChoose");
        private static readonly AccessTools.FieldRef<LevelUpMenu, List<string>>? leftText = Field<List<string>>("leftProfessionDescription");
        private static readonly AccessTools.FieldRef<LevelUpMenu, List<string>>? rightText = Field<List<string>>("rightProfessionDescription");
        private static readonly AccessTools.FieldRef<LevelUpMenu, int>? menuLevel = Field<int>("currentLevel");
        private static readonly AccessTools.FieldRef<LevelUpMenu, int>? menuSkill = Field<int>("currentSkill");

        private static AccessTools.FieldRef<LevelUpMenu, T>? Field<T>(string name)
        {
            try
            {
                return AccessTools.FieldRefAccess<LevelUpMenu, T>(name);
            }
            catch
            {
                return null;
            }
        }

        internal static void PatchPrestige(Harmony harmony)
        {
            if (TreeMod != null)
                return;
            harmony.Patch(AccessTools.Method(typeof(LevelUpMenu), nameof(LevelUpMenu.update)), prefix: new HarmonyMethod(typeof(PlayerLife), nameof(LevelUp_Prefix)));
            harmony.Patch(AccessTools.Method(typeof(LevelUpMenu), nameof(LevelUpMenu.getImmediateProfessionPerk)), prefix: new HarmonyMethod(typeof(PlayerLife), nameof(Perk_Prefix)));
        }

        /// <summary>With both level-5 professions the game only ever offers the first branch at level 10: offer the one that has something new.</summary>
        private static void LevelUp_Prefix(LevelUpMenu __instance)
        {
            if (!__instance.isProfessionChooser || !__instance.isActive)
                return;
            ownedBefore = Game1.player.professions.ToHashSet();
            if (choiceReady == null || choices == null || leftText == null || rightText == null || menuLevel == null || menuSkill == null
                || choiceReady(__instance) || menuLevel(__instance) != 10)
                return;
            int skill = menuSkill(__instance);
            if (skill is < 0 or > 4 || !Has(Lv5(skill, 0)) || !Has(Lv5(skill, 1)))
                return;
            int branch = Has(Lv10(skill, 0, 0)) && Has(Lv10(skill, 0, 1)) ? 1 : 0;
            choices(__instance).Clear();
            choices(__instance).Add(Lv10(skill, branch, 0));
            choices(__instance).Add(Lv10(skill, branch, 1));
            leftText(__instance) = LevelUpMenu.getProfessionDescription(Lv10(skill, branch, 0));
            rightText(__instance) = LevelUpMenu.getProfessionDescription(Lv10(skill, branch, 1));
            choiceReady(__instance) = true;
        }

        /// <summary>Choosing a profession you already have gives its health only once.</summary>
        private static bool Perk_Prefix(int whichProfession)
        {
            Claim(whichProfession);
            return ownedBefore?.Contains(whichProfession) != true;
        }

        /// <summary>You chose this one yourself: it stays when "All professions" goes off.</summary>
        private static void Claim(int id)
        {
            var added = Added;
            if (added.Remove(id))
                Added = added;
        }

        /************ rows ************/

        private static IEnumerable<MenuOption> BuildPrestige()
        {
            if (TreeMod != null)
            {
                yield return new NoteOption("player.prof.treemod", string.Format(Tr.T("Professions can't be changed here: {0} has its own profession tree and its own rules for it."), TreeMod));
                yield break;
            }
            yield return new ToggleOption(AllProfKey, "All professions at once", () => AllOn, v => Cheats.Set(AllProfKey, v ? 1 : 0))
            {
                Icon = IconOr("allprofessions", "crown"),
                Description = "Every profession your skill levels allow, both sides of each choice, also for skills added by other mods. You still make your own choice first when the game asks for it. Switch it off and only the ones you chose are left. Before you remove G-Core, switch it off, or the extra ones stay.",
                Keywords = "profession all both every skill level 5 10 custom",
            };
            yield return new ToggleOption(PrestigeKey, "Prestige", () => PrestigeOn, v => Cheats.Set(PrestigeKey, v ? 1 : 0))
            {
                Icon = IconOr("prestige", "crown"),
                Description = Tr.F($"Lets you start a level 10 skill over from level 0 for {BonusPerStar}% more XP in it each time, up to {MaxStars} times. You keep your professions and choose another at levels 5 and 10, so you can earn them all. Switched off, the extra XP stops and nothing else changes."),
                Keywords = "prestige reset skill loop star level again",
            };
            for (int s = 0; s < PlayerFeatures.SkillNames.Length; s++)
            {
                int skill = s;
                string name = PlayerFeatures.SkillNames[skill];
                yield return new ActionsOption($"player.prestige.{skill}", Tr.F($"{name} prestige"),
                    new ActionsOption.Act(() => "Start over", () => AskPrestige(skill), () => CanPrestige(skill)),
                    new ActionsOption.Act(() => "Take back", () => UndoPrestige(skill), () => Context.IsWorldReady && StarCount(Game1.player, skill) > 0))
                {
                    Icon = SkillIcons[skill],
                    DynamicLabel = () => Context.IsWorldReady && StarCount(Game1.player, skill) is > 0 and var n ? Tr.F($"{name} prestige: {n} (+{n * BonusPerStar}% XP)") : Tr.F($"{name} prestige"),
                    Description = Tr.F($"Start over needs {name} level 10 with no choice waiting for tonight. Take back returns the level, XP and professions from before your last start over."),
                    Keywords = "prestige reset skill " + name,
                };
            }
        }
    }
}
