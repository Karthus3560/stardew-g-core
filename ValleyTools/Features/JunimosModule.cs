using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>Junimos page: a crew of purely visual Junimos (never real NPCs, never saved) that follow the local
    /// player and do chores nearby. The crew itself lives in JunimosCrew.cs, the chores in JunimosJobs.cs.</summary>
    internal sealed partial class JunimosModule : FeatureModule
    {
        public override string Id => "junimos";
        public override string Name => "Onionlings";
        public override string Icon => "junimo";
        public override bool TopTab => true;

        private const string OnKey = "junimos.on";
        private const string CountKey = "junimos.count";
        private const string ColorKey = "junimos.color";
        private const string SpeedKey = "junimos.speed";
        private const string VariedKey = "junimos.varied";
        private const string PickupKey = "junimos.pickup";
        private const string DebrisKey = "junimos.debris";
        private const string LogsKey = "junimos.logs";
        private const string TreesKey = "junimos.trees";
        private const string SaplingsKey = "junimos.saplings";
        private const string MiningKey = "junimos.mining";
        private const string BouldersKey = "junimos.boulders";
        private const string WaterKey = "junimos.water";
        private const string HarvestKey = "junimos.harvest";
        private const string CrabPotsKey = "junimos.crabpots";
        private const string AreaKey = "junimos.area";
        private const string RadiusKey = "junimos.radius";
        private const string ChestKey = "junimos.chest";
        private const string MatchKey = "junimos.matchtools";
        private const string SharePowersKey = "junimos.sharepowers";

        private const int DefaultCount = 3;
        private const int DefaultSpeed = 5;
        private const int DefaultRadius = 6;

        private static readonly string[] AreaNames = { "Around me", "Whole location", "Marked area" };
        private enum Area { AroundMe, WholeLocation, Marked }

        private bool migrated;

        /************ settings ************/

        /// <summary>A toggle whose missing key counts as on.</summary>
        private static bool OnByDefault(string key) => Val(key, 1) != 0;

        private static int CrewSize => Math.Clamp(Val(CountKey, DefaultCount), 1, 10);
        private static int WorkSpeed => MatchTools ? ToolSpeed(Math.Max(AxeLevel, PickLevel)) : Math.Clamp(Val(SpeedKey, DefaultSpeed), 1, 10);

        /// <summary>"Match my tools": the crew is only as strong and quick as your own axe and pickaxe.</summary>
        private static bool MatchTools => On(MatchKey);
        private static bool SharePowers => On(SharePowersKey);

        /// <summary>Your best axe / pickaxe upgrade level (0 basic .. 4 iridium), or -1 if you don't carry one.</summary>
        private static int AxeLevel = 4, PickLevel = 4;

        /// <summary>Tool level to crew speed: basic 2 (slow) .. iridium 10 (fast); no tool at all is the slowest.</summary>
        private static int ToolSpeed(int level) => Math.Clamp(2 + level * 2, 1, 10);

        private static void RefreshToolLevels()
        {
            int axe = -1, pick = -1;
            foreach (var item in Game1.player.Items)
            {
                if (item is StardewValley.Tools.Axe a)
                    axe = Math.Max(axe, a.UpgradeLevel);
                else if (item is StardewValley.Tools.Pickaxe p)
                    pick = Math.Max(pick, p.UpgradeLevel);
            }
            AxeLevel = axe;
            PickLevel = pick;
        }
        private static Area WorkArea => (Area)Math.Clamp(Val(AreaKey), 0, 2);
        private static int Radius => Math.Clamp(Val(RadiusKey, DefaultRadius), 3, 20);

        private static bool WantPickup => OnByDefault(PickupKey);
        private static bool WantDebris => On(DebrisKey) && Context.IsMainPlayer;
        private static bool WantLogs => On(LogsKey) && Context.IsMainPlayer;
        private static bool WantTrees => On(TreesKey) && Context.IsMainPlayer;
        private static bool WantMining => On(MiningKey) && Context.IsMainPlayer;
        private static bool WantBoulders => On(BouldersKey) && Context.IsMainPlayer;
        private static bool WantWater => On(WaterKey) && Context.IsMainPlayer;
        private static bool WantHarvest => On(HarvestKey) && Context.IsMainPlayer;
        private static bool WantCrabPots => On(CrabPotsKey) && Context.IsMainPlayer;
        private static bool AnyWorldJob => WantDebris || WantLogs || WantTrees || WantMining || WantBoulders || WantWater || WantHarvest || WantCrabPots;

        /// <summary>Move the old single "Junimo helper" settings (Specials page) over once.</summary>
        private void MigrateOldSettings()
        {
            this.migrated = true;
            var values = S.Values;
            bool changed = false;
            if (values.TryGetValue("specials.junimo", out int wasOn))
            {
                if (!values.ContainsKey(OnKey))
                {
                    Set(OnKey, wasOn != 0);
                    if (!values.ContainsKey(CountKey))
                        Set(CountKey, 1); // it used to be a single helper
                }
                values.Remove("specials.junimo");
                changed = true;
            }
            if (values.TryGetValue("specials.junimocolor", out int color))
            {
                if (!values.ContainsKey(ColorKey))
                    Set(ColorKey, color >= 6 ? RainbowChoice : Math.Max(0, color));
                values.Remove("specials.junimocolor");
                changed = true;
            }

            var config = Mod.Config;
            if (config.ToggleHotkeys.TryGetValue("specials.junimo", out var keys))
            {
                config.ToggleHotkeys.Remove("specials.junimo");
                config.ToggleHotkeys.TryAdd(OnKey, keys);
                changed = true;
            }
            int fav = config.Favourites.IndexOf("specials.junimo");
            if (fav >= 0)
            {
                config.Favourites[fav] = OnKey;
                changed = true;
            }
            if (changed)
                Mod.SaveConfig();
        }

        /************ hooks ************/

        public override void Update(uint ticks)
        {
            if (!this.migrated)
                this.MigrateOldSettings();
            if (Game1.activeClickableMenu is ToolsMenu menu && menu.CurrentPageId == this.Id)
                this.pageSeenTick = Game1.ticks;
            this.UpdateCrew();
        }

        public override void RenderedWorld(SpriteBatch b)
        {
            this.DrawMark(b);
            this.DrawPlan(b);
        }

        /// <summary>The crew is drawn with the people and trees, so it goes behind whatever stands in front of it.</summary>
        public override void RenderedSorted(SpriteBatch b)
        {
            this.DrawCrew(b);
            this.DrawFishing(b);
        }

        public override void DayStarted()
        {
            this.blacklist.Clear();
            this.fishCaughtToday = 0;
            this.fullChests.Clear();
        }

        /************ marked area ************/

        private string? markLocation;
        private Vector2? markA;
        private Vector2? markB;
        private int pageSeenTick = -1000;

        private bool HasMark => this.markA.HasValue && this.markB.HasValue && this.markLocation != null;

        private void MarkCorner()
        {
            var player = Game1.player;
            if (player?.currentLocation == null)
                return;
            var tile = player.Tile;
            if (!this.markA.HasValue || this.markB.HasValue || this.markLocation != player.currentLocation.NameOrUniqueName)
            {
                this.markA = tile;
                this.markB = null;
                this.markLocation = player.currentLocation.NameOrUniqueName;
                Game1.showGlobalMessage(Tr.T("Corner A marked. Walk to the opposite corner and press again."));
            }
            else
            {
                this.markB = tile;
                var r = this.MarkRect()!.Value;
                Game1.showGlobalMessage(Tr.F($"Work area marked: {r.Width} x {r.Height} tiles."));
            }
            this.candidatesTick = -1000; // rescan now
        }

        private void ClearMark()
        {
            this.markA = this.markB = null;
            this.markLocation = null;
            this.candidatesTick = -1000;
        }

        /// <summary>The marked rectangle in tiles (corner B is the player while only A is set).</summary>
        private Rectangle? MarkRect()
        {
            if (!this.markA.HasValue || this.markLocation == null)
                return null;
            var a = this.markA.Value;
            var b = this.markB ?? Game1.player.Tile;
            int x = (int)Math.Min(a.X, b.X), y = (int)Math.Min(a.Y, b.Y);
            return new Rectangle(x, y, (int)Math.Abs(a.X - b.X) + 1, (int)Math.Abs(a.Y - b.Y) + 1);
        }

        private void DrawMark(SpriteBatch b)
        {
            // while the Junimos page is open, and for a few seconds after closing it
            if (Game1.ticks - this.pageSeenTick > 300 || this.markLocation != Game1.currentLocation?.NameOrUniqueName)
                return;
            var rect = this.MarkRect();
            if (rect == null)
                return;
            var r = rect.Value;
            var topLeft = Game1.GlobalToLocal(Game1.viewport, new Vector2(r.X * Game1.tileSize, r.Y * Game1.tileSize));
            var box = new Rectangle((int)topLeft.X, (int)topLeft.Y, r.Width * Game1.tileSize, r.Height * Game1.tileSize);
            float pulse = 0.6f + 0.25f * (float)Math.Sin(Game1.currentGameTime.TotalGameTime.TotalMilliseconds / 300.0);
            var color = (this.markB.HasValue ? new Color(150, 230, 120) : new Color(255, 222, 130)) * pulse;
            b.Draw(Game1.staminaRect, box, color * 0.18f);
            const int t = 4;
            b.Draw(Game1.staminaRect, new Rectangle(box.X, box.Y, box.Width, t), color);
            b.Draw(Game1.staminaRect, new Rectangle(box.X, box.Bottom - t, box.Width, t), color);
            b.Draw(Game1.staminaRect, new Rectangle(box.X, box.Y, t, box.Height), color);
            b.Draw(Game1.staminaRect, new Rectangle(box.Right - t, box.Y, t, box.Height), color);
        }

        private string MarkStatus()
        {
            if (!Context.IsWorldReady || !this.markA.HasValue)
                return "none";
            if (!this.markB.HasValue)
                return "corner A set";
            var r = this.MarkRect()!.Value;
            return $"{r.Width} x {r.Height}";
        }

        /************ menu ************/

        private static ToggleOption ToggleOn(string key, string label, string description, string keywords, string icon, bool hostOnly = false)
            => new(key, label, () => OnByDefault(key), v => Set(key, v))
            {
                Description = description,
                Keywords = keywords,
                Icon = icon,
                HostOnly = hostOnly,
            };

        /// <summary>A proposed icon if its png exists, else an existing stand-in.</summary>
        private static string IconOr(string wanted, string fallback) => Mod.Icons.ContainsKey(wanted) ? wanted : fallback;

        public override IEnumerable<MenuOption> Build()
        {
            yield return new HeaderOption("Crew");
            yield return Toggle(OnKey, "Onionling crew",
                "Little Onionlings, G-Core's spring-onion helpers, follow you and do the chores you pick below with their own tools. They walk around things, are only drawn on your screen and are never saved.",
                "onionling onionlings onion gnion junimo helper pet follower crew collect", icon: "junimo");
            yield return Slider(CountKey, "Crew size", 1, 10, DefaultCount, v => v == 1 ? Tr.T("1 Onionling") : Tr.F($"{v} Onionlings"),
                "How many Onionlings come along.", "junimo count number how many", icon: IconOr("junimocrew", "junimo"));
            yield return new ChoiceOption(ColorKey, "Crew colour", ColorChoices, () => Val(ColorKey), v => Set(ColorKey, v))
            {
                Icon = "rainbow",
                Description = "One colour for all, a mix of colours, a random colour for each Onionling, or rainbow Onionlings that keep changing. Only their leaves change colour.",
                Keywords = "junimo color colour rainbow mixed",
            };
            yield return Slider(SpeedKey, "Work speed", 1, 10, DefaultSpeed, v => v switch { <= 2 => "Slow", <= 4 => "Easy", <= 6 => "Normal", <= 8 => "Quick", _ => "Fast" },
                "How fast the crew walks and works. Greyed out while 'Match my tools' is on.", "junimo speed fast slow", icon: "speed",
                available: () => !MatchTools);
            yield return Toggle(MatchKey, "Match my tools",
                "The crew is only as good as your own tools: they chop with your best axe and mine with your best pickaxe, "
                + "work at that tool's pace (basic is slow, iridium is fast), and skip what your tools can't break yet: "
                + "large stumps need copper, hollow logs and boulders need steel, meteorites need gold. No axe or pickaxe on you means no chopping or mining.",
                "junimo tools level upgrade fair balance weak strong", icon: IconOr("axe", "falltree"));
            yield return Toggle(SharePowersKey, "Crew uses my tool cheats",
                "Off: the crew's hits are their own. On: your One-hit destroy, Chain chop and Ignore tool level also work for every Onionling swing "
                + "(Chain chop then fells whole groves at once).",
                "junimo cheats chain chop one hit tool level share powers", icon: IconOr("axe", "falltree"));
            yield return ToggleOn(VariedKey, "Own pace each",
                "Each Onionling gets its own pace, a bit faster or slower than the rest.",
                "junimo speed random different", IconOr("dice", "clover"));

            yield return new HeaderOption("Jobs");
            yield return ToggleOn(PickupKey, "Pick up items",
                "Fetch forage, spring onions and items lying on the ground. Things you dropped yourself stay put.",
                "junimo forage pickup collect items debris", "basket");
            yield return Toggle(DebrisKey, "Clear debris",
                "Cut weeds, break twigs and smash small stones. Stones in the mines belong to the Mining job. Drops are collected.",
                "junimo weeds twigs stones clean farm fiber", hostOnly: true, icon: "broom");
            yield return Toggle(LogsKey, "Chop stumps & logs",
                "Chop large stumps and hollow logs into hardwood.",
                "junimo hardwood stump log axe wood", hostOnly: true, icon: IconOr("axe", "falltree"));
            yield return Toggle(TreesKey, "Chop trees",
                "Fell full-grown trees and clear their stumps. Tapped trees and fruit trees are left alone.",
                "junimo trees wood sap seeds axe timber", hostOnly: true, icon: "falltree");
            yield return Toggle(SaplingsKey, "Clear saplings too",
                "With tree chopping on, also pull up tree seeds and young saplings. Off keeps them growing.",
                "junimo saplings seeds young trees", hostOnly: true, icon: "sprout");
            yield return Toggle(MiningKey, "Mining",
                "Break rocks, ore and gem nodes, here and in the mines. Ladders show up as usual.",
                "junimo mine rocks ore gems stone pickaxe ladder", hostOnly: true, icon: "pickaxe");
            yield return Toggle(BouldersKey, "Big boulders",
                "With mining on, also break big boulders, meteorites and large mine rocks.",
                "junimo boulder meteorite large rock", hostOnly: true, icon: "boulder");
            yield return Toggle(WaterKey, "Water crops",
                "Water dry crops in the work area. Other ways: Auto-water every morning (Farm), Watering aura (Tools & Reach).",
                "junimo water crops watering can", hostOnly: true, icon: "wateringcan");
            yield return Toggle(HarvestKey, "Harvest crops",
                "Harvest ripe crops. Flowers stay for your bees.",
                "junimo harvest crops pick ripe", hostOnly: true, icon: "wheat");
            yield return Toggle(CrabPotsKey, "Crab pots",
                "Empty crab pots that have a catch and bait empty ones from your bag (or the harvest chest when delivering there). "
                + "Without bait they only empty them.",
                "junimo crab pot bait trap fishing catch", hostOnly: true, icon: IconOr("crabpot", "fish"));

            yield return new HeaderOption("Work area & delivery");
            yield return new ChoiceOption(AreaKey, "Work area", AreaNames, () => (int)WorkArea, v => Set(AreaKey, v))
            {
                Icon = "reach",
                Description = "Where the crew looks for work: around you, anywhere in this location, or inside the area you mark.",
                Keywords = "junimo area radius range location mark",
            };
            yield return Slider(RadiusKey, "Radius", 3, 20, DefaultRadius, v => Tr.F($"{v} tiles"),
                "How far from you the crew works in 'Around me' mode.", "junimo radius range distance", icon: "reach");
            yield return new ActionsOption("junimos.mark", "Mark area",
                new Act(() => this.markA.HasValue && !this.markB.HasValue ? "Mark corner B" : "Mark corner A", this.MarkCorner),
                Do("Clear mark", this.ClearMark))
            {
                DynamicLabel = () => Tr.F($"Mark area ({this.MarkStatus()})"),
                Icon = IconOr("markarea", "pin"),
                Description = "Marks the tile you stand on: press once at one corner and again at the opposite one. Kept until you quit. Without a mark the crew works around you.",
                Keywords = "junimo mark area corner rectangle",
            };

            yield return Toggle(ChestKey, "Deliver to harvest chest",
                "Put what the crew collects into the Farm page's harvest chest instead of your bag. Falls back to your bag when it's full. "
                + "Crab pot bait is also taken from the chest first.",
                "junimo chest storage deliver", hostOnly: true, icon: "chest");

            foreach (var row in this.BuildFishing())
                yield return row;
            foreach (var row in this.BuildPlanner())
                yield return row;
        }
    }
}
