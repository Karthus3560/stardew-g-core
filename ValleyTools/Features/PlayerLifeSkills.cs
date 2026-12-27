using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Constants;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Professions and masteries, applied the way the level-up screen, the Statue of Uncertainty and the mastery pedestals do.</summary>
    internal static partial class PlayerLife
    {
        private static readonly string[] SkillIcons = { "hoe", "fish", "leaf", "pickaxe", "combat" };

        /************ professions ************/

        // Profession ids: skill * 6 + (0,1) at level 5; +(2,3) follow the first level-5 pick, +(4,5) the second.
        private static int Lv5(int skill, int i) => skill * 6 + i;
        private static int Lv10(int skill, int branch, int i) => skill * 6 + 2 + branch * 2 + i;

        private static bool Has(int profession) => Game1.player.professions.Contains(profession);

        /// <summary>0 or 1 for the chosen level-5 profession, -1 if none.</summary>
        private static int Branch(int skill) => Has(Lv5(skill, 0)) ? 0 : Has(Lv5(skill, 1)) ? 1 : -1;

        private static string ProfName(int profession)
        {
            try
            {
                return LevelUpMenu.getProfessionTitleFromNumber(profession);
            }
            catch
            {
                return "#" + profession;
            }
        }

        private static string ProfText(int profession)
        {
            try
            {
                var lines = LevelUpMenu.getProfessionDescription(profession);
                return lines.Count == 0 ? ProfName(profession) : $"{lines[0]}: {string.Join(" ", lines.Skip(1)).Trim()}";
            }
            catch
            {
                return ProfName(profession);
            }
        }

        private static string Lv10Name(int skill, int i)
        {
            int branch = Branch(skill);
            return branch < 0 ? "-" : ProfName(Lv10(skill, branch, i));
        }

        private static IEnumerable<MenuOption> BuildProfessions()
        {
            yield return new HeaderOption("Professions");
            if (TreeMod != null)
                yield break; // that mod's own rules decide; BuildPrestige adds the note
            yield return new NoteOption("player.prof.note", "Pick at level 5 and 10. Switching or resetting works like the Statue of Uncertainty, for free.");
            for (int s = 0; s < PlayerFeatures.SkillNames.Length; s++)
            {
                int skill = s;
                string name = PlayerFeatures.SkillNames[skill];
                string icon = SkillIcons[skill];

                yield return new ActionsOption($"player.prof.{skill}.5", Tr.F($"{name} Lv 5"),
                    new ActionsOption.Act(() => ProfName(Lv5(skill, 0)), () => ChooseLv5(skill, 0), () => CanLv5(skill, 0)),
                    new ActionsOption.Act(() => ProfName(Lv5(skill, 1)), () => ChooseLv5(skill, 1), () => CanLv5(skill, 1)),
                    new ActionsOption.Act(() => "Reset", () => ResetSkill(skill), () => Enumerable.Range(skill * 6, 6).Any(Has), "dog_bark"))
                {
                    Icon = icon,
                    DynamicLabel = () => Tr.F($"{name} Lv 5: {(Branch(skill) < 0 ? "none" : ProfName(Lv5(skill, Branch(skill))))}"),
                    Description = Tr.F($"Needs {name} level 5. {ProfText(Lv5(skill, 0))} {ProfText(Lv5(skill, 1))} Switching also drops the level-10 pick that came from it. Reset removes all {name} professions; the game asks you to choose again tonight."),
                    Keywords = "profession skill reset respec " + name,
                };

                yield return new ActionsOption($"player.prof.{skill}.10", Tr.F($"{name} Lv 10"),
                    new ActionsOption.Act(() => Lv10Name(skill, 0), () => ChooseLv10(skill, 0), () => CanLv10(skill, 0)),
                    new ActionsOption.Act(() => Lv10Name(skill, 1), () => ChooseLv10(skill, 1), () => CanLv10(skill, 1)))
                {
                    Icon = icon,
                    DynamicLabel = () => Tr.F($"{name} Lv 10: {Lv10Current(skill)}"),
                    Description = Tr.F($"Needs {name} level 10 and a level-5 pick. ")
                        + Tr.F($"After {ProfName(Lv5(skill, 0))}: {ProfText(Lv10(skill, 0, 0))} {ProfText(Lv10(skill, 0, 1))} ")
                        + Tr.F($"After {ProfName(Lv5(skill, 1))}: {ProfText(Lv10(skill, 1, 0))} {ProfText(Lv10(skill, 1, 1))}"),
                    Keywords = "profession skill " + name,
                };
            }
        }

        private static string Lv10Current(int skill)
        {
            for (int b = 0; b < 2; b++)
                for (int i = 0; i < 2; i++)
                    if (Has(Lv10(skill, b, i)))
                        return ProfName(Lv10(skill, b, i));
            return "none";
        }

        private static bool CanLv5(int skill, int i) => PlayerFeatures.SkillLevel(skill) >= 5 && !Has(Lv5(skill, i));

        private static bool CanLv10(int skill, int i)
        {
            int branch = Branch(skill);
            return branch >= 0 && PlayerFeatures.SkillLevel(skill) >= 10 && !Has(Lv10(skill, branch, i));
        }

        private static void ChooseLv5(int skill, int i)
        {
            if (!CanLv5(skill, i))
                return;
            // drop the other level-5 pick and any level-10 pick (they belong to a branch)
            GameLocation.RemoveProfession(Lv5(skill, 1 - i));
            for (int b = 0; b < 2; b++)
                for (int j = 0; j < 2; j++)
                    GameLocation.RemoveProfession(Lv10(skill, b, j));
            AddProfession(Lv5(skill, i));
            Game1.player.newLevels.RemoveWhere(p => p.X == skill && p.Y == 5);
            LevelUpMenu.AddMissedProfessionChoices(Game1.player); // asks for the level-10 pick tonight if it was dropped
        }

        private static void ChooseLv10(int skill, int i)
        {
            if (!CanLv10(skill, i))
                return;
            int branch = Branch(skill);
            for (int b = 0; b < 2; b++)
                for (int j = 0; j < 2; j++)
                    GameLocation.RemoveProfession(Lv10(skill, b, j));
            AddProfession(Lv10(skill, branch, i));
            Game1.player.newLevels.RemoveWhere(p => p.X == skill && p.Y == 10);
        }

        /// <summary>Same as the level-up screen: add it, then the immediate perk (Fighter/Defender health) and a refill.</summary>
        private static void AddProfession(int profession)
        {
            var p = Game1.player;
            Claim(profession);
            if (p.professions.Contains(profession))
                return;
            p.professions.Add(profession);
            if (profession == 24)
                p.maxHealth += 15;
            else if (profession == 27)
                p.maxHealth += 25;
            p.health = p.maxHealth;
            p.stamina = p.MaxStamina;
            Game1.addHUDMessage(new HUDMessage(Tr.F($"Profession: {ProfName(profession)}")) { noIcon = true });
        }

        /// <summary>Like the Statue of Uncertainty: remove all of the skill's professions (and their perks), then queue the choices for tonight.</summary>
        private static void ResetSkill(int skill)
        {
            for (int id = skill * 6; id < skill * 6 + 6; id++)
                GameLocation.RemoveProfession(id);
            LevelUpMenu.AddMissedProfessionChoices(Game1.player);
            Game1.addHUDMessage(new HUDMessage(Tr.F($"{PlayerFeatures.SkillNames[skill]} professions reset. Choose again when you sleep.")) { noIcon = true });
        }

        /************ masteries ************/

        private static readonly string[] MasteryIcons = { "item:(W)66", "item:(T)AdvancedIridiumRod", "item:(O)MysticTreeSeed", "item:(BC)HeavyFurnace", "item:(BC)MiniForge" };

        /// <summary>What each pedestal hands out (items, then crafting recipes), as in the game's mastery menu.</summary>
        private static readonly (string[] Items, string[] Recipes)[] MasteryRewards =
        {
            (new[] { "(W)66" }, new[] { "Statue Of Blessings" }),
            (new[] { "(T)AdvancedIridiumRod" }, new[] { "Challenge Bait" }),
            (Array.Empty<string>(), new[] { "Mystic Tree Seed", "Treasure Totem" }),
            (Array.Empty<string>(), new[] { "Statue Of The Dwarf King", "Heavy Furnace" }),
            (Array.Empty<string>(), new[] { "Anvil", "Mini-Forge" }),
        };

        private static readonly string[] MasteryGifts =
        {
            "Iridium Scythe and the Statue of Blessings recipe",
            "Advanced Iridium Rod and the Challenge Bait recipe",
            "Mystic Tree Seed and Treasure Totem recipes",
            "Statue of the Dwarf King and Heavy Furnace recipes",
            "Anvil and Mini-Forge recipes, and a trinket slot",
        };

        private static readonly string[] MasteryStrings = { "Farming_Mastery", "Fishing_Mastery", "Foraging_Mastery", "Mining_Mastery", "Trinkets_Description" };

        private static int MasteryExp => (int)Game1.player.stats.Get(StatKeys.MasteryExp);
        private static int MasteryLevel => MasteryTrackerMenu.getCurrentMasteryLevel();
        private static int MasterySpent => (int)Game1.player.stats.Get(StatKeys.MasteryLevelsSpent);
        private static bool HasMastery(int skill) => Game1.player.stats.Get(StatKeys.Mastery(skill)) != 0;

        private static string MasteryPerk(int skill)
        {
            try
            {
                return Game1.content.LoadString("Strings\\1_6_Strings:" + MasteryStrings[skill]).Replace("\n", " ").Trim();
            }
            catch
            {
                return "";
            }
        }

        private static IEnumerable<MenuOption> BuildMasteries()
        {
            yield return new HeaderOption("Masteries");
            yield return new ActionsOption("player.mastery.level", "Mastery",
                ActionsOption.Do("+1 level", AddMasteryLevel, "discoverMineral"))
            {
                Icon = "crown",
                DynamicLabel = () => Tr.F($"Mastery Lv {MasteryLevel}/5 ({Math.Max(0, MasteryLevel - MasterySpent)} to spend, {MasteryExp:N0} xp)"),
                Description = "Mastery XP comes from skill XP once a skill is maxed; each mastery level is one point to spend on a perk. This adds the XP for the next level (max 5).",
                Keywords = "mastery xp points level",
            };
            for (int s = 0; s < PlayerFeatures.SkillNames.Length; s++)
            {
                int skill = s;
                string name = PlayerFeatures.SkillNames[skill];
                yield return new ActionsOption($"player.mastery.{skill}", Tr.F($"{name} mastery"),
                    new ActionsOption.Act(() => HasMastery(skill) ? "Unlocked" : "Unlock", () => UnlockMastery(skill), () => !HasMastery(skill), "newArtifact"))
                {
                    Icon = MasteryIcons[skill],
                    Description = Tr.F($"{MasteryPerk(skill)} Gives the {MasteryGifts[skill]}. Uses a mastery point; if you have none, adds the mastery XP for one. Can't be undone."),
                    Keywords = "mastery perk pedestal " + name,
                };
            }
        }

        private static void AddMasteryLevel()
        {
            int level = MasteryLevel;
            if (level >= 5)
            {
                Game1.playSound("cancel");
                return;
            }
            int need = MasteryTrackerMenu.getMasteryExpNeededForLevel(level + 1) - MasteryExp;
            if (need > 0)
                Game1.player.stats.Increment(StatKeys.MasteryExp, need);
        }

        /// <summary>What the mastery pedestal's claim button does (minus the cave's visuals when you're elsewhere).</summary>
        private static void UnlockMastery(int skill)
        {
            var p = Game1.player;
            if (HasMastery(skill))
                return;
            if (MasteryLevel - MasterySpent <= 0)
                AddMasteryLevel();

            var drop = new List<Item>();
            var (items, recipes) = MasteryRewards[skill];
            foreach (string recipe in recipes)
                p.craftingRecipes.TryAdd(recipe, 0);
            foreach (string id in items)
            {
                Item item = ItemRegistry.Create(id);
                if (!p.addItemToInventoryBool(item))
                    drop.Add(item);
            }
            foreach (Item item in drop)
                Game1.createItemDebris(item, p.getStandingPosition(), 2);

            p.stats.Increment(StatKeys.Mastery(skill), 1);
            if (skill == 4)
                p.stats.Set("trinketSlots", 1);
            if (MasterySpent < MasteryLevel)
                p.stats.Increment(StatKeys.MasteryLevelsSpent, 1);

            if (Game1.currentLocation?.Name == "MasteryCave")
            {
                Game1.currentLocation.removeTemporarySpritesWithID(8765 + skill);
                MasteryTrackerMenu.addSkillFlairPlaque(skill);
                if (MasteryTrackerMenu.hasCompletedAllMasteryPlaques())
                    MasteryTrackerMenu.addSpiritCandles();
            }
            Game1.addHUDMessage(new HUDMessage(Tr.F($"{PlayerFeatures.SkillNames[skill]} mastery unlocked.")) { noIcon = true });
        }
    }
}
