using System.Collections.Generic;
using StardewModdingAPI.Utilities;

namespace ValleyTools
{
    /// <summary>The cheat values a preset captures. Kept separate from UI settings so presets can copy it whole.</summary>
    public class CheatSettings
    {
        // Player
        public bool InfiniteEnergy { get; set; }
        public bool InfiniteHealth { get; set; }
        /// <summary>Movement speed in quarter steps: 4 = x1.0, 8 = x2.0.</summary>
        public int SpeedQuarters { get; set; } = 4;
        /// <summary>Extra item pickup radius in tiles.</summary>
        public int MagnetTiles { get; set; }
        /// <summary>XP multiplier in quarter steps: 4 = x1.0.</summary>
        public int XpQuarters { get; set; } = 4;

        // Time
        public bool FreezeTime { get; set; }
        /// <summary>Index into <see cref="Features.TimeFeatures.SpeedSteps"/>; 3 = x1.</summary>
        public int TimeSpeedIndex { get; set; } = 3;

        // Tool powers
        /// <summary>0 = normal, 1..4 = 3x3 .. 9x9.</summary>
        public int HoeArea { get; set; }
        public int WaterArea { get; set; }
        public bool InfiniteWater { get; set; }
        /// <summary>Extra scythe sweep radius in tiles (0 = normal).</summary>
        public int ScytheRadius { get; set; }
        public bool ScytheHarvestAll { get; set; }
        public bool OneHitDestroy { get; set; }
        public bool IgnoreToolTier { get; set; }
        public bool ChainChop { get; set; }
        public bool AutoTool { get; set; }

        // Reach & aura
        public int ReachTiles { get; set; }
        public int WaterAura { get; set; }
        public int GrowthAura { get; set; }
        public bool ForageSense { get; set; }

        // Combat
        public bool OneHitKill { get; set; }
        public int DamageMultiplier { get; set; } = 1;
        public int CritChanceBonus { get; set; }
        /// <summary>Crit damage multiplier in quarter steps: 4 = x1.0.</summary>
        public int CritPowerQuarters { get; set; } = 4;
        public bool Untouchable { get; set; }
        public bool Shockwave { get; set; }

        // Movement
        public bool NoClip { get; set; }
        public int DashTiles { get; set; }
        public bool CursorTeleport { get; set; }
        public bool HorseWhistle { get; set; }

        /// <summary>Settings of the newer feature pages (farm, fishing, mines, friends, items, specials), keyed like "farm.instantgrow". Booleans are 0/1.</summary>
        public Dictionary<string, int> Values { get; set; } = new();

        public int Get(string key, int fallback = 0) => this.Values.TryGetValue(key, out int v) ? v : fallback;

        public void Set(string key, int value) => this.Values[key] = value;

        public CheatSettings Clone()
        {
            var copy = (CheatSettings)this.MemberwiseClone();
            copy.Values = new Dictionary<string, int>(this.Values);
            return copy;
        }
    }

    public class Waypoint
    {
        public string Name { get; set; } = "";
        public string Location { get; set; } = "";
        public int X { get; set; }
        public int Y { get; set; }
    }

    public class ModConfig
    {
        public KeybindList OpenMenuKey { get; set; } = KeybindList.Parse("F7");
        public KeybindList ShockwaveKey { get; set; } = KeybindList.Parse("G");
        public KeybindList DashKey { get; set; } = KeybindList.Parse("Space");
        public KeybindList JumpKey { get; set; } = KeybindList.Parse("J");
        public KeybindList CursorTeleportKey { get; set; } = KeybindList.Parse("MouseMiddle");
        public KeybindList HorseKey { get; set; } = KeybindList.Parse("H");
        public KeybindList StashKey { get; set; } = KeybindList.Parse("K");
        public KeybindList MinecartKey { get; set; } = new();
        /// <summary>Hotkeys that flip a toggle row on/off, keyed by option id.</summary>
        public Dictionary<string, KeybindList> ToggleHotkeys { get; set; } = new();
        public bool ShowGameMenuButton { get; set; } = true;

        /// <summary>Calendar, Help Wanted and Special Orders buttons under the G-Core button in the game menu.</summary>
        public bool ShowBoardButtons { get; set; } = true;
        public bool RememberLastPage { get; set; } = true;
        /// <summary>The menu's look: 0 = Classic (the game-style window), 1 = Book (an open almanac).</summary>
        public int MenuTheme { get; set; } = 0;
        /// <summary>Play the page-turn animation when switching pages in the menu (Book style only).</summary>
        public bool MenuAnimations { get; set; } = true;
        /// <summary>Whether the one-time "press F7" tip was shown.</summary>
        public bool ShownWelcome { get; set; }
        public string LastPage { get; set; } = "player";

        public CheatSettings Cheats { get; set; } = new();
        public Dictionary<string, CheatSettings> Presets { get; set; } = new();
        public List<string> Favourites { get; set; } = new();

        /// <summary>Custom waypoints, keyed by save folder name.</summary>
        public Dictionary<string, List<Waypoint>> Waypoints { get; set; } = new();

        /// <summary>Teleport arrival tiles the player chose for a location (by location name), used before G-Core's own guess. Same for every save.</summary>
        public Dictionary<string, Waypoint> ArrivalSpots { get; set; } = new();

        /// <summary>Title screen settings (work before a save is loaded).</summary>
        public ValleyTools.Framework.TitleOptions Title { get; set; } = new();
    }
}
