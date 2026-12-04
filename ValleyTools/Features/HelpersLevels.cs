using System;
using StardewModdingAPI;
using StardewValley;

namespace ValleyTools.Features
{
    /// <summary>Helper levels: every villager gets better at working for you the more they do it (saved with your farm).</summary>
    internal sealed partial class HelpersModule
    {
        public const int MaxLevel = 10;
        private const string XpPrefix = "K4rthus.ValleyTools/HelperXP/";

        /// <summary>Total XP needed to reach each level (index = level).</summary>
        private static readonly int[] LevelXp = { 0, 0, 40, 100, 180, 300, 450, 650, 900, 1200, 1600 };

        internal static int Xp(string name)
            => Game1.MasterPlayer?.modData.TryGetValue(XpPrefix + name, out string? raw) == true && int.TryParse(raw, out int xp) ? xp : 0;

        internal static int LevelOf(string name)
        {
            int xp = Xp(name), level = 1;
            while (level < MaxLevel && xp >= LevelXp[level + 1])
                level++;
            return level;
        }

        /// <summary>Progress to the next level, 0..1 (1 at max level).</summary>
        internal static float LevelProgress(string name)
        {
            int level = LevelOf(name);
            if (level >= MaxLevel)
                return 1f;
            int from = LevelXp[level], to = LevelXp[level + 1];
            return Math.Clamp((Xp(name) - from) / (float)(to - from), 0f, 1f);
        }

        /// <summary>Hits harder: +10% damage per level.</summary>
        private static float Power(Hired h) => 1f + (h.Level - 1) * 0.10f;

        /// <summary>Works faster: 4% shorter pauses between actions per level (36% at level 10).</summary>
        private static int Cd(Hired h, int ticks) => Math.Max(6, (int)Math.Round(ticks * (1f - (h.Level - 1) * 0.04f)));

        /// <summary>Walks faster: speed 4 at level 1 up to 6 at level 10.</summary>
        private static int Speed(Hired h) => 4 + (h.Level - 1) * 2 / 9;

        private void Gain(Hired h, int xp)
        {
            if (!Context.IsMainPlayer || h.Level >= MaxLevel)
                return;
            string name = h.Npc.Name;
            int total = Xp(name) + xp;
            Game1.MasterPlayer.modData[XpPrefix + name] = total.ToString();
            int level = LevelOf(name);
            if (level <= h.Level)
                return;
            h.Level = level;
            h.Npc.speed = Speed(h);
            Game1.playSound("achievement");
            Game1.addHUDMessage(new HUDMessage($"{h.Npc.displayName}: {Framework.Tr.T("helper level")} {level}!", HUDMessage.achievement_type));
            if (h.Npc.currentLocation == Game1.currentLocation)
                h.Npc.showTextAboveHead(h.P.Line("levelup"), duration: 3000);
        }

        private static string LevelText(string name)
            => LevelOf(name) >= MaxLevel ? $"{Framework.Tr.T("Lv")} {MaxLevel} ({Framework.Tr.T("max")})" : $"{Framework.Tr.T("Lv")} {LevelOf(name)}";
    }
}
