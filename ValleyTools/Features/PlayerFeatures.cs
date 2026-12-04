using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Buffs;
using StardewValley.Network.NetEvents;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    internal static class PlayerFeatures
    {
        private const string BuffId = "K4rthus.ValleyTools.Boost";
        private static (float Speed, float Magnet) applied = (-1, -1);

        public static readonly string[] SkillNames = { "Farming", "Fishing", "Foraging", "Mining", "Combat" };

        /// <summary>Runs every tick while a save is loaded.</summary>
        public static void Update(CheatSettings s, uint ticks)
        {
            var p = Game1.player;
            if (p == null)
                return;

            if (s.InfiniteEnergy && p.Stamina < p.MaxStamina)
                p.Stamina = p.MaxStamina;
            if (s.InfiniteHealth && p.health < p.maxHealth)
                p.health = p.maxHealth;

            if (ticks % 15 == 0)
                EnsureBuff(s);
        }

        public static void ResetState() => applied = (-1, -1);

        /// <summary>Movement speed and magnet radius come from one hidden, endless buff, so the game's own stat code does the work.</summary>
        private static void EnsureBuff(CheatSettings s)
        {
            var p = Game1.player;
            float speed = (s.SpeedQuarters - 4) / 4f * 5f; // base run speed is 5
            float magnet = s.MagnetTiles >= 21 ? 64f * 400 : s.MagnetTiles * 64f; // 21 = whole map
            bool want = speed != 0 || magnet != 0;
            bool has = p.hasBuff(BuffId);

            if (!want)
            {
                if (has)
                    p.buffs.Remove(BuffId);
                applied = (0, 0);
                return;
            }
            if (has && applied == (speed, magnet))
                return;

            p.buffs.Remove(BuffId);
            var effects = new BuffEffects();
            effects.Speed.Value = speed;
            effects.MagneticRadius.Value = magnet;
            p.applyBuff(new Buff(BuffId, source: "Stardew G-Core", displaySource: "Stardew G-Core", duration: Buff.ENDLESS, effects: effects) { visible = false });
            applied = (speed, magnet);
        }

        public static int SkillLevel(int skill) => Game1.player.GetUnmodifiedSkillLevel(skill);

        public static void ChangeSkill(int skill, int direction)
        {
            var p = Game1.player;
            int level = SkillLevel(skill);
            int target = Math.Clamp(level + direction, 0, 10);
            if (target == level)
                return;

            if (target > level)
            {
                // grant real XP so the game queues the level-up and profession choice for tonight
                int need = Farmer.getBaseExperienceForLevel(target) - p.experiencePoints[skill];
                if (need > 0)
                {
                    Patches.BypassXp = true;
                    try { p.gainExperience(skill, need); }
                    finally { Patches.BypassXp = false; }
                }
            }
            else
            {
                switch (skill)
                {
                    case 0: p.farmingLevel.Value = target; break;
                    case 1: p.fishingLevel.Value = target; break;
                    case 2: p.foragingLevel.Value = target; break;
                    case 3: p.miningLevel.Value = target; break;
                    case 4: p.combatLevel.Value = target; break;
                }
                p.experiencePoints[skill] = target == 0 ? 0 : Farmer.getBaseExperienceForLevel(target);
                // drop pending level-ups above the new level
                for (int i = p.newLevels.Count - 1; i >= 0; i--)
                {
                    Point lv = p.newLevels[i];
                    if (lv.X == skill && lv.Y > target)
                        p.newLevels.RemoveAt(i);
                }
            }
        }

        private static void AddMoney(int amount)
        {
            var p = Game1.player;
            p.Money = (int)Math.Clamp((long)p.Money + amount, 0, int.MaxValue);
        }

        /************ special items ************/

        /// <summary>One wallet item / power from the game's Special Items &amp; Powers tab.</summary>
        private sealed record SpecialItem(string Key, string Name, string Icon, bool HostFlag, Func<bool> Owned, Action Give, string Description);

        private static bool MasterMail(string id) => Game1.MasterPlayer.mailReceived.Contains(id);

        /// <summary>Each entry sets what the game sets when you earn it (checked against Data/Powers and the game's own pickup code).</summary>
        private static IEnumerable<SpecialItem> SpecialItems() => new[]
        {
            new SpecialItem("forestmagic", "Forest Magic", "leaf", false,
                () => Game1.player.mailReceived.Contains("canReadJunimoText"),
                () => Game1.player.mailReceived.Add("canReadJunimoText"),
                "Lets you read the Junimo notes in the Community Center. Can't be undone."),
            new SpecialItem("dwarvish", "Dwarvish Translation Guide", "scroll", true,
                () => Game1.player.canUnderstandDwarves,
                () => Game1.player.canUnderstandDwarves = true,
                "Understand the Dwarf. Shared by the whole farm. Can't be undone."),
            new SpecialItem("rustykey", "Rusty Key", "key", true,
                () => Game1.player.hasRustyKey,
                () => Game1.player.hasRustyKey = true,
                "Opens the sewers. Shared by the whole farm. Can't be undone."),
            new SpecialItem("clubcard", "Club Card", "pricetag", false,
                () => Game1.player.hasClubCard,
                () => Game1.player.hasClubCard = true,
                "Gets you past the bouncer into the Casino. Can't be undone."),
            new SpecialItem("specialcharm", "Special Charm", "clover", false,
                () => Game1.player.hasSpecialCharm,
                () => Game1.player.hasSpecialCharm = true,
                "A small permanent boost to your daily luck. Can't be undone."),
            new SpecialItem("skullkey", "Skull Key", "skull", true,
                () => Game1.player.hasSkullKey,
                () =>
                {
                    Game1.player.hasSkullKey = true;
                    Game1.player.addQuest("19"); // the game adds this quest with the key
                },
                "Opens the Skull Cavern in the desert. Shared by the whole farm. Can't be undone."),
            new SpecialItem("magnifyingglass", "Magnifying Glass", "search", false,
                () => Game1.player.hasMagnifyingGlass,
                () =>
                {
                    Game1.player.hasMagnifyingGlass = true;
                    Game1.player.removeQuest("31"); // the game ends the thief quest here
                },
                "Lets you find Secret Notes. Can't be undone."),
            new SpecialItem("darktalisman", "Dark Talisman", "eye", false,
                () => Game1.player.hasDarkTalisman,
                () => Game1.player.hasDarkTalisman = true,
                "Lifts the curse on the railroad statue. The quest isn't marked done. Can't be undone."),
            new SpecialItem("magicink", "Magic Ink", "potion", false,
                () => Game1.player.hasMagicInk,
                () =>
                {
                    Game1.player.mailReceived.Add("hasPickedUpMagicInk");
                    Game1.player.hasMagicInk = true;
                },
                "Lets the Wizard build farm buildings for you. Can't be undone."),
            new SpecialItem("bear", "Bear's Knowledge", "wallet", false,
                () => Game1.player.eventsSeen.Contains("2120303"),
                () => Game1.player.eventsSeen.Add("2120303"),
                "Blackberries and salmonberries sell for three times as much. Marks the bear event as seen. Can't be undone."),
            new SpecialItem("springonion", "Spring Onion Mastery", "wallet", false,
                () => Game1.player.eventsSeen.Contains("3910979"),
                () => Game1.player.eventsSeen.Add("3910979"),
                "Spring onions sell for five times as much. Marks Jodi's event as seen. Can't be undone."),
            new SpecialItem("townkey", "Key To The Town", "key", false,
                () => Game1.player.HasTownKey,
                () => Game1.player.HasTownKey = true,
                "Opens every shop and house in town at any hour. Can't be undone."),
        };

        public static IEnumerable<MenuOption> Build(ModEntry mod)
        {
            CheatSettings S() => mod.Config.Cheats;

            yield return new HeaderOption("Survival");
            yield return new ToggleOption("player.energy", "Infinite energy", () => S().InfiniteEnergy, v => S().InfiniteEnergy = v)
            { Description = "Your energy stays full.", Keywords = "stamina" };
            yield return new ToggleOption("player.health", "Infinite health", () => S().InfiniteHealth, v => S().InfiniteHealth = v)
            { Description = "Your health stays full. Works like god mode against monsters.", Keywords = "god hp" };
            yield return new ActionsOption("player.restore", "Restore now", Do("Heal & refill", () =>
            {
                Game1.player.Stamina = Game1.player.MaxStamina;
                Game1.player.health = Game1.player.maxHealth;
            }, "healSound"))
            { Description = "Refill energy and health once." };

            yield return new HeaderOption("Movement");
            yield return new SliderOption("player.speed", "Move speed", 4, 16, () => S().SpeedQuarters, v => S().SpeedQuarters = v, v => $"x{v / 4f:0.##}")
            { Description = "Walk and run faster. Uses a hidden buff, so it stacks with coffee.", Keywords = "fast run walk" };
            yield return new SliderOption("player.magnet", "Pickup radius", 0, 21, () => S().MagnetTiles, v => S().MagnetTiles = v, v => v == 0 ? "Normal" : v == 21 ? "Whole map" : $"+{v} tiles")
            { Description = "Pull dropped items in from further away.", Keywords = "magnet magnetic" };

            yield return new HeaderOption("Skills");
            yield return new SliderOption("player.xp", "XP multiplier", 1, 40, () => S().XpQuarters, v => S().XpQuarters = v, v => $"x{v / 4f:0.##}")
            {
                Description = "Multiplies all skill XP you earn.",
                Keywords = "experience exp",
                Available = () => Patches.XpPatched,
            };
            for (int i = 0; i < SkillNames.Length; i++)
            {
                int skill = i;
                yield return new StepperOption($"player.skill.{skill}", SkillNames[skill], () => $"Lv {SkillLevel(skill)}", d => ChangeSkill(skill, d))
                {
                    DynamicLabel = () => $"{SkillNames[skill]} ({Game1.player.experiencePoints[skill]:N0} xp)",
                    Description = "Raising a level grants the XP, so you still pick professions when you sleep. Lowering keeps professions you already have.",
                    Keywords = "skill level",
                };
            }
            yield return new ActionsOption("player.skills.max", "All skills", Do("Max all (Lv 10)", () =>
            {
                for (int s = 0; s < SkillNames.Length; s++)
                    while (SkillLevel(s) < 10)
                        ChangeSkill(s, 1);
            }, "achievement"))
            { Description = "Raise every skill to level 10. Professions are chosen tonight.", Keywords = "skill level" };

            yield return new HeaderOption("Money");
            yield return new ActionsOption("player.money", "Money",
                Do("-10k", () => AddMoney(-10_000), "coin"),
                Do("+1k", () => AddMoney(1_000), "money"),
                Do("+10k", () => AddMoney(10_000), "money"),
                Do("+100k", () => AddMoney(100_000), "money"),
                Do("+1M", () => AddMoney(1_000_000), "money"))
            {
                DynamicLabel = () => $"Money: {Game1.player.Money:N0}g",
                Description = "Add or remove gold. With shared money in multiplayer this changes the team's wallet.",
                Keywords = "gold cash g",
            };

            yield return new HeaderOption("Special items");
            foreach (var item in SpecialItems())
            {
                var it = item;
                yield return new ActionsOption("player.special." + it.Key, it.Name,
                    new Act(() => it.Owned() ? "Owned" : "Give", () =>
                    {
                        if (it.Owned())
                            return;
                        it.Give();
                        Game1.addHUDMessage(new HUDMessage($"Got {it.Name}.") { noIcon = true });
                    }, () => !it.Owned(), "getNewSpecialItem"))
                {
                    Icon = it.Icon,
                    HostOnly = it.HostFlag,
                    Description = it.Description,
                    Keywords = "special item wallet power " + it.Key,
                };
            }

            foreach (var option in PlayerLife.Build(mod))
                yield return option;
        }
    }
}
