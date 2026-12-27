using System;
using System.Collections.Generic;
using System.Linq;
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
        public int SpeedQuarters { get => this._SpeedQuarters; set => this._SpeedQuarters = Math.Clamp(value, 4, 16); }
        private int _SpeedQuarters = 4;
        /// <summary>Extra item pickup radius in tiles.</summary>
        public int MagnetTiles { get => this._MagnetTiles; set => this._MagnetTiles = Math.Clamp(value, 0, 21); }
        private int _MagnetTiles = 0;
        /// <summary>XP multiplier in quarter steps: 4 = x1.0.</summary>
        public int XpQuarters { get; set; } = 4;

        // Time
        public bool FreezeTime { get; set; }
        /// <summary>Index into <see cref="Features.TimeFeatures.SpeedSteps"/>; 3 = x1.</summary>
        public int TimeSpeedIndex { get; set; } = 3;

        // Tool powers
        /// <summary>0 = normal, 1..4 = 3x3 .. 9x9.</summary>
        public int HoeArea { get => this._HoeArea; set => this._HoeArea = Math.Clamp(value, 0, 4); }
        private int _HoeArea = 0;
        public int WaterArea { get => this._WaterArea; set => this._WaterArea = Math.Clamp(value, 0, 4); }
        private int _WaterArea = 0;
        public bool InfiniteWater { get; set; }
        /// <summary>Extra scythe sweep radius in tiles (0 = normal).</summary>
        public int ScytheRadius { get => this._ScytheRadius; set => this._ScytheRadius = Math.Clamp(value, 0, 15); }
        private int _ScytheRadius = 0;
        public bool ScytheHarvestAll { get; set; }
        public bool OneHitDestroy { get; set; }
        public bool IgnoreToolTier { get; set; }
        public bool ChainChop { get; set; }
        public bool AutoTool { get; set; }

        // Reach & aura
        public int ReachTiles { get => this._ReachTiles; set => this._ReachTiles = Math.Clamp(value, 0, 15); }
        private int _ReachTiles = 0;
        public int WaterAura { get => this._WaterAura; set => this._WaterAura = Math.Clamp(value, 0, 10); }
        private int _WaterAura = 0;
        public int GrowthAura { get => this._GrowthAura; set => this._GrowthAura = Math.Clamp(value, 0, 10); }
        private int _GrowthAura = 0;
        public bool ForageSense { get; set; }

        // Combat
        public bool OneHitKill { get; set; }
        public int DamageMultiplier { get; set; } = 1;
        public int CritChanceBonus { get; set; }
        /// <summary>Crit damage multiplier in quarter steps: 4 = x1.0.</summary>
        public int CritPowerQuarters { get => this._CritPowerQuarters; set => this._CritPowerQuarters = Math.Clamp(value, 4, 20); }
        private int _CritPowerQuarters = 4;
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

        /// <summary>Features that are on in a fresh config (they read their key with a fallback of 1). "Turn everything off" writes 0 for each.</summary>
        public static readonly string[] DefaultOnKeys =
        {
            "info.trees", "info.prices",
            "info.mark.price", "info.mark.seed", "info.mark.museum", "info.mark.ship",
            "info.social.hearts", "info.social.gifts",
            "info.iconrow", "info.icon.tool", "info.icon.robin", "info.icon.berries", "info.icon.island", "info.icon.birthday",
            "info.xp.bar", "info.xp.gain", "info.xp.levelup",
            "info.animals.pet", "info.animals.produce", "info.animals.bowl",
            "friends.mapmarks", "shops.return", "time.weather.useplan",
            "tools.stashbutton",
            "specials.reflections", "specials.puddles", "specials.seasonfx", "specials.sunrays", "specials.fireflies", "specials.fruitfall", "specials.leaflitter",
            "info.hover", "info.lookup", "info.foodtip", "info.bundleitems", "events.skip", "events.stop",
            "mail.paper", "mail.tools", "mail.lostfound", "mail.quests", "mail.phone", "mail.pocket", "mail.carts", "mail.travelboard",
            "craftmenu.search", "craftmenu.bulk", "friends.dayplans", "fishing.finderodds",
        };

        /// <summary>Default-on features players already had before they were listed above: an update leaves them as they are.</summary>
        private static readonly HashSet<string> ListedLate = new()
        {
            "info.hover", "info.lookup", "info.foodtip", "events.skip", "events.stop",
            "mail.paper", "mail.tools", "mail.lostfound", "mail.quests", "mail.phone", "mail.pocket", "mail.carts", "mail.travelboard",
            "craftmenu.search",
        };

        /// <summary>The default-on features that existed when these settings were last saved (null: saved before G-Core kept track).</summary>
        public List<string>? Known { get; set; }

        /// <summary>
        /// A feature that came with an update starts off in settings that already existed, so nothing new happens in a running game
        /// until the player turns it on. A new default-on feature only has to be in <see cref="DefaultOnKeys"/> for this.
        /// </summary>
        public void Settle()
        {
            this.Values ??= new();
            if (this.Known != null)
                foreach (string key in DefaultOnKeys)
                    if (!this.Known.Contains(key) && !ListedLate.Contains(key))
                        this.Values.TryAdd(key, 0);
            this.Known = new List<string>(DefaultOnKeys);
            this.JoinMinecarts();
        }

        /// <summary>"Minecarts before repair" and "Every stop open" are one switch now.</summary>
        private void JoinMinecarts()
        {
            if (this.Values.Remove("move.minecartany", out int any) && any != 0)
                this.Values["mail.cartsall"] = 1;
        }

        /// <summary>A config with every feature off, including the ones that are on by default.</summary>
        public static CheatSettings AllOff()
        {
            var settings = new CheatSettings();
            foreach (string key in DefaultOnKeys)
                settings.Values[key] = 0;
            return settings;
        }

        /// <summary>A preset saved before a default-on feature existed has no value for it: keep the current one instead of switching it back on.</summary>
        public CheatSettings LoadedOver(CheatSettings current)
        {
            var copy = this.Clone();
            copy.JoinMinecarts();
            foreach (string key in DefaultOnKeys)
                if (!copy.Values.ContainsKey(key) && current.Values.TryGetValue(key, out int v))
                    copy.Values[key] = v;
            return copy;
        }

        public CheatSettings Clone()
        {
            var copy = (CheatSettings)this.MemberwiseClone();
            copy.Values = new Dictionary<string, int>(this.Values);
            copy.Known = this.Known == null ? null : new List<string>(this.Known);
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

    /// <summary>What the player arranged on the Crafting Menu page. Recipes are kept as "r:Name" (crafting) or "c:Name" (cooking).</summary>
    public class CraftMenuConfig
    {
        /// <summary>Group ids in the player's order (crafting and cooking groups together). Groups that aren't listed follow in the standard order.</summary>
        public List<string> Groups { get; set; } = new();
        /// <summary>"My order": recipes in the player's order. Recipes that aren't listed follow in the game's order.</summary>
        public List<string> Order { get; set; } = new();
        public List<string> Pinned { get; set; } = new();
        public List<string> Hidden { get; set; } = new();
        /// <summary>Recipes the player moved to another group.</summary>
        public Dictionary<string, string> Moved { get; set; } = new();
        /// <summary>Tab set "My own": the groups without a tab of their own.</summary>
        public List<string> NoTab { get; set; } = new();
        /// <summary>The player changed a tab in "My own", so it's kept when another tab set is tried.</summary>
        public bool OwnTabs { get; set; }
        /// <summary>The tabs opened last (for "Opens on: Last tab").</summary>
        public string LastTab { get; set; } = "all";
        public string LastCookTab { get; set; } = "all";

        public void Repair()
        {
            this.Groups ??= new();
            this.Order ??= new();
            this.Pinned ??= new();
            this.Hidden ??= new();
            this.Moved ??= new();
            this.NoTab ??= new();
            this.LastTab ??= "all";
            this.LastCookTab ??= "all";
            foreach (var list in new[] { this.Groups, this.Order, this.Pinned, this.Hidden, this.NoTab })
                list.RemoveAll(x => x == null);
        }
    }

    public class ModConfig
    {
        public KeybindList OpenMenuKey { get; set; } = KeybindList.Parse("F7");
        public KeybindList ShockwaveKey { get; set; } = KeybindList.Parse("V"); // G is G Squad's orders key
        public KeybindList DashKey { get; set; } = KeybindList.Parse("Space");
        public KeybindList JumpKey { get; set; } = KeybindList.Parse("J");
        public KeybindList CursorTeleportKey { get; set; } = KeybindList.Parse("MouseMiddle");
        public KeybindList HorseKey { get; set; } = KeybindList.Parse("H");
        public KeybindList StashKey { get; set; } = KeybindList.Parse("K");
        /// <summary>Opens the list of every chest (when Open any chest from anywhere is on).</summary>
        public KeybindList ChestsKey { get; set; } = KeybindList.Parse("LeftAlt + C");
        /// <summary>Held while dragging a box to work (when Drag a box to work is on).</summary>
        public KeybindList DragKey { get; set; } = KeybindList.Parse("LeftControl");
        public KeybindList MinecartKey { get; set; } = new();
        /// <summary>Opens the Lookup window for whatever the cursor points at.</summary>
        public KeybindList LookupKey { get; set; } = KeybindList.Parse("L");
        /// <summary>Skips the event that's playing, even an unskippable one (Events page).</summary>
        public KeybindList EventSkipKey { get; set; } = KeybindList.Parse("LeftAlt + S");
        /// <summary>Stops a stuck event and sends you home (Events page).</summary>
        public KeybindList EventStopKey { get; set; } = KeybindList.Parse("LeftControl + S");

        /// <summary>Pocket phone: opens the telephone anywhere (Mail & phone page).</summary>
        public KeybindList PhoneKey { get; set; } = KeybindList.Parse("LeftAlt + P");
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

        /// <summary>Keep a copy of the settings outside the mod folder, so an update that replaces the folder doesn't lose them.</summary>
        public bool KeepSettings { get; set; } = true;

        /// <summary>Every save has its own <see cref="Cheats"/>. In config.json they're then the shared ones, which a save starts from.</summary>
        public bool SettingsPerSave { get; set; } = true;

        /// <summary>What a newly started farm begins with; null: G-Core's defaults.</summary>
        public CheatSettings? NewFarm { get; set; }

        public CheatSettings Cheats { get; set; } = new();
        public Dictionary<string, CheatSettings> Presets { get; set; } = new();
        public List<string> Favourites { get; set; } = new();

        /// <summary>Custom waypoints, keyed by save folder name.</summary>
        public Dictionary<string, List<Waypoint>> Waypoints { get; set; } = new();

        /// <summary>Teleport arrival tiles the player chose for a location (by location name), used before G-Core's own guess. Same for every save.</summary>
        public Dictionary<string, Waypoint> ArrivalSpots { get; set; } = new();

        /// <summary>The player's own groups and order for the tidy crafting menu (its switches are in <see cref="Cheats"/>).</summary>
        public CraftMenuConfig CraftMenu { get; set; } = new();

        /// <summary>Title screen settings (work before a save is loaded).</summary>
        public ValleyTools.Framework.TitleOptions Title { get; set; } = new();

        /// <summary>Puts back anything a hand-edited config.json left empty (null), so nothing downstream trips on it.</summary>
        public void Repair()
        {
            var fresh = new ModConfig();
            foreach (var prop in typeof(ModConfig).GetProperties())
            {
                if (prop.CanWrite && !prop.PropertyType.IsValueType && prop.GetValue(this) == null)
                    prop.SetValue(this, prop.GetValue(fresh));
            }
            this.Cheats.Settle();
            this.NewFarm?.Settle();
            foreach (var key in this.Presets.Where(p => p.Value == null).Select(p => p.Key).ToList())
                this.Presets.Remove(key);
            foreach (var preset in this.Presets.Values)
                preset.Values ??= new();
            this.Favourites.RemoveAll(f => f == null);
            this.CraftMenu.Repair();

            // Auto pet used to be part of Auto collect: give it its own value once, so it no longer follows the other row
            foreach (var set in this.Presets.Values.Append(this.Cheats))
                if (set.Values.TryGetValue("farm.animals.autocollect", out int collect))
                    set.Values.TryAdd("farm.animals.autopet", collect);
        }
    }
}
