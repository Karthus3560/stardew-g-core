using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// Settings pages for installed expansions on G-Core's title screen (Settings button), in place of Generic Mod Config Menu:
    /// friendly names, hints and icons, grouped into small pages. Values are changed where the expansion keeps them (its
    /// Content Patcher pack, or its own config for a C# mod), the same way GMCM does, so GMCM isn't needed.
    /// Stardew Valley Expanded, Ridgeside Village, East Scarp, Weather Wonders, Tractor Mod, Automate, Adventurer's Guild
    /// Expanded, Distant Lands (Witch Swamp Overhaul) and Stardew Aquarium. A mod with a single page shows its settings
    /// straight away instead of one button.
    /// </summary>
    internal static class ExpansionSettings
    {
        /// <summary>One setting. <see cref="Choices"/> is null for an On/Off setting (shown as <see cref="Names"/> if given).
        /// With <see cref="Member"/> set, it's an On/Off for one value of a list setting.</summary>
        private sealed record Setting(string Key, string Label, string Hint, string Icon, string[]? Choices = null, string[]? Names = null, string? Member = null);

        /// <summary>A page of settings. <see cref="Source"/> picks which of the expansion's sources holds them (null: the first).</summary>
        private sealed record Group(string Name, string Hint, string Icon, Setting[] Settings, string? Source = null);

        /// <summary>A place an expansion keeps settings: a Content Patcher pack id, or a C# mod with the class and member holding its config.</summary>
        private sealed record Source(string Id, string? Type = null, string? Member = null, string? Refresh = null);

        /// <summary>An expansion; <see cref="Short"/> is its name in page titles.</summary>
        private sealed record Expansion(string Id, string Name, string Short, string Description, string Icon, Source[] Sources, Group[] Groups);

        private static readonly string[] Tiles = Enumerable.Range(1, 156).Select(i => i.ToString()).ToArray();
        private static readonly string[] CaveTiles = Enumerable.Range(1, 24).Select(i => i.ToString()).ToArray();
        private static readonly string[] Prices = Enumerable.Range(0, 21).Select(i => (i * 5).ToString()).ToArray();
        private static readonly string[] Bools = { "true", "false" };

        private static readonly Group[] SveGroups =
        {
            new("Look", "Seasonal touches, fences, shadows, mist and menus.", "sve_look", new Setting[]
            {
                new("SeasonalEdits", "Seasonal touches", "Fall leaves on roofs and snow on fences, signs and plants in winter.", "season"),
                new("ReplaceDefaultFences", "Matching wood fences", "Your normal fences look like the fences SVE uses around town.", "sve_fence"),
                new("ReplaceHardwoodFences", "Matching hardwood fences", "Your hardwood fences look like SVE's town fences too.", "sve_fence"),
                new("ImmersiveShadows", "Building shadows", "Shadows under buildings and large objects.", "sve_look"),
                new("MistEffects", "Rain mist", "Mist on many maps on rainy days. Turn off if rainy days lag.", "sve_mist"),
                new("UseGaldoranThemeAllTimes", "Galdoran menus everywhere", "Use the Galdoran look for menus in every location.", "sve_look"),
                new("DisableGaldoranTheme", "No Galdoran menus", "Never use the Galdoran look for menus (if another mod styles them).", "sve_look"),
            }),
            new("Kitchens & portraits", "New kitchens, other machine looks and portrait choices.", "sve_portrait", new Setting[]
            {
                new("RetexturedFarmhouseKitchen", "New farmhouse kitchens", "SVE's redesigned kitchen in every farmhouse upgrade.", "sve_kitchen"),
                new("AlternativeCraftables", "Alternative machines", "New look for the furnace, kiln, bee house, keg, seed maker, cheese press and mayonnaise machine.", "machines"),
                new("OlderSophiaPortraits", "Older Sophia portraits", "Sophia's portraits look older.", "sve_portrait"),
                new("VanillaSandyPortraits", "Game's own Sandy portraits", "Use the base game's Sandy (or another mod's) instead of SVE's.", "sve_portrait"),
            }),
            new("Map", "Where things are: the grove warp, shortcuts and clutter.", "sve_map", new Setting[]
            {
                new("WarpLocation", "Enchanted Grove warp", "Default: below the bunny statue. Custom: at the tile set below. Grandpa's Shed: off the farm.", "sve_signpost",
                    new[] { "default", "custom", "Grandpa's Shed" }, new[] { "Default", "Custom", "Grandpa's Shed" }),
                new("EnchantedGroveWarpX", "Grove warp: column", "Tile column of the warp when the warp is Custom.", "sve_signpost", Tiles),
                new("EnchantedGroveWarpY", "Grove warp: row", "Tile row of the warp when the warp is Custom.", "sve_signpost", Tiles),
                new("OriginalMinesEntrance", "Old mines entrance", "Brings back the original mine entrance on the mountain, a shorter walk.", "sve_signpost"),
                new("ShorterPathToBlueMoonVineyard", "Shorter path to Blue Moon Vineyard", "The forest warp to the vineyard sits closer to your farm.", "sve_signpost"),
                new("RemoveWineryDecorations", "Empty winery", "Removes the fixed decorations in the winery so you can place your own.", "sve_wine"),
                new("RemoveObjectsFromGrandpasShed", "Clear the greenhouse", "Removes the fixed plants, boxes and barrels inside the greenhouse.", "sve_map"),
                new("RemoveSouthernCactusesFromDesert", "Fewer desert cactuses", "Removes some cactuses in the desert so kegs and machines fit.", "sve_map"),
                new("GaldoranGemMuseumMoveable", "Galdoran Gem to the museum", "Lets you donate the Galdoran Gem to the museum (fixes a soft lock from SVE 1.15.5).", "sve_map"),
            }),
            new("Challenge", "Harder bundles, crafting, buildings and monsters.", "sve_challenge", new Setting[]
            {
                new("SVECommunityBundles", "SVE bundles", "SVE items in the Community Center bundles. New saves only.", "sve_bundle"),
                new("HardSVECommunityBundles", "Hard SVE bundles", "Harder SVE bundles. New saves only.", "sve_bundle"),
                new("BalancedCrafting", "Balanced crafting", "Some recipes need more or different materials, some get easier.", "sve_tools"),
                new("HarderBuildingConstruction", "Pricier buildings", "Buildings cost more money and materials.", "sve_tools"),
                new("StrongerMonsters", "Stronger monsters", "Monsters hit twice as hard and have a bit more health; Shadow Brutes and Mummies much more.", "sve_challenge"),
                new("ChallengingMarshlands", "Harder Forbidden Maze", "More ghosts and swamp golems in the maze, and more forage.", "sve_maze_hard"),
                new("ChallengingHighlandsCavern", "Harder Highlands cavern", "More monsters, and more gems and minerals.", "sve_cavern_hard"),
                new("ChallengingBadlands", "Harder Crimson Badlands", "Far more monsters in the Badlands. Heavy on weak PCs.", "sve_badlands_hard"),
            }),
            new("Other", "Shops, mature events and settings for weak PCs.", "sve_tools", new Setting[]
            {
                new("MatureEvents", "Mature events", "10 extra events with very serious topics and dark themes. Off unless you choose them.", "sve_mature"),
                new("DisableSVEJojaMartShop", "Game's own JojaMart stock", "Drops SVE's JojaMart changes so other shop mods win.", "joja"),
                new("LowMemoryBadlands", "Light Badlands", "Far fewer monsters in the Crimson Badlands, for weak devices.", "sve_light"),
                new("LowMemoryHighlands", "Light Highlands", "Far fewer monsters in the Highlands, for weak devices.", "sve_light"),
            }),
        };

        private static readonly Group[] RsvGroups =
        {
            new("Story & people", "How the story unfolds and who shows up where.", "rsv_story", new Setting[]
            {
                new("ProgressiveStory", "Story at its own pace", "Some events happen counting from the day you installed Ridgeside, not all at once.", "rsv_story"),
                new("EasyIntroduction", "Easy introductions", "Ridgeside villagers aren't part of the \"meet everyone\" quest.", "rsv_story"),
                new("RSVNPCSAttendFestivals", "Villagers at festivals", "Ridgeside villagers come to Pelican Town festivals.", "festival"),
                new("ExpandedFestivalMaps", "Bigger festival maps", "Festival maps made bigger to fit everyone. Off: old placements, which may clash with other mods.", "festival"),
                new("EnableTouristNPCs", "Hotel tourists", "Tourist visitors in the hotel.", "rsv_tourist"),
                new("ShowVillagersOnMap", "Villagers on the map", "Shows where Ridgeside villagers are on its map.", "villagermap"),
            }),
            new("Cable car & map", "The cable car, the bus stop, the world map and music.", "rsv_cablecar", new Setting[]
            {
                new("RepeatCableCarCutscene", "Cable car ride scene", "Plays the cable car ride scene each time you ride.", "rsv_cablecar"),
                new("EnableOtherNPCsInCableCar", "Others ride the cable car", "Other villagers (also from SVE, East Scarp and more) can ride along.", "rsv_cablecar"),
                new("PoleAtBackwoods", "Cable car pole in the Backwoods", "Shows the cable car pole in the Backwoods.", "rsv_cablecar"),
                new("EnableBetterBusStop", "Better bus stop", "Ridgeside's own bus stop map. May clash with other bus stop mods.", "rsv_bus"),
                new("SeasonalRSVMap", "Seasonal Ridgeside map", "The Ridgeside world map changes with the seasons.", "season"),
                new("ShowRSVCustomMap", "Ridgeside map button", "A button on the world map that shows Ridgeside's own map.", "mapmarks"),
                new("EnableRidgesideMusic", "Ridgeside music", "Ridgeside's own music.", "tractor_sound"),
            }),
            new("Odd jobs", "What the Odd Jobs helpers charge.", "rsv_jobs", new Setting[]
            {
                new("OddJobsWateringPrice", "Watering, per crop", "Gold the watering service costs for each crop.", "wateringcan", Prices),
                new("OddJobsFencePrice", "Fence fixing, per fence", "Gold the fence fixing service costs for each fence.", "fence", Prices),
                new("OddJobsPetPrice", "Petting, per animal", "Gold the petting service costs for each animal.", "petpet", Prices),
            }),
        };

        private const string EsCore = "Lemurkat.EastScarp";
        private const string EsNpcs = "Lemurkat.EastScarpNPCs";

        private static readonly Group[] EsGroups =
        {
            new("Farm & map", "The Meadow farm, tide pools, the town map, the obelisk, goats and music.", "es_lighthouse", new Setting[]
            {
                new("EnableMeadowFarm", "Meadow farm", "The farmable meadow between East Scarp and the Deep Mountains.", "es_farm"),
                new("WalkTidePools", "Walk on tide pools", "You and villagers can walk across the tide pools. You can still fish there.", "es_tidepool"),
                new("TownMap", "Town map", "Default: matches whatever town map you have. Karmylla or Vanilla: that style.", "sve_map", new[] { "default", "karmylla", "vanilla" }, new[] { "Default", "Karmylla", "Vanilla" }),
                new("ObeliskOptions", "Obelisk style", "Pick the look of East Scarp's obelisk.", "es_obelisk", new[] { "vanilla", "glass", "garden", "Yri", "Juffuffles" }, new[] { "Vanilla", "Glass", "Garden", "Yri", "Juffuffles" }),
                new("GoatSkin", "Goat look", "Original: dark void goats. Revised: the new goat look.", "es_goat", new[] { "original", "revised" }, new[] { "Original", "Revised" }),
                new("PlayCustomMusic", "East Scarp music", "East Scarp's own music.", "tractor_sound"),
            }, EsCore),
            new("Crops & farm cave", "Extra crops, giant chocofruit, perfection and the farm cave trapdoor.", "es_farm", new Setting[]
            {
                new("EnableAdditionalCrops", "Extra crops", "Extra crops and their recipes.", "es_farm"),
                new("AllowGiantChocoFruit", "Giant chocofruit", "Chocofruit can grow into a giant crop.", "giantcrop"),
                new("ExcludeObjects", "Leave out of perfection", "East Scarp's fish and crops don't count for perfection.", "es_noperfect"),
                new("farmcave_trapdoorx", "Trapdoor: column", "Where the trapdoor sits in your farm cave (tile column).", "es_trapdoor", CaveTiles),
                new("farmcave_trapdoory", "Trapdoor: row", "Where the trapdoor sits in your farm cave (tile row).", "es_trapdoor", CaveTiles),
                new("farmcave_exitx", "Trapdoor exit: column", "Where you come out of the trapdoor (same column is best).", "es_trapdoor", CaveTiles),
                new("farmcave_exity", "Trapdoor exit: row", "Where you come out of the trapdoor (one row below is best).", "es_trapdoor", CaveTiles),
            }, EsCore),
            new("Villagers", "Special orders, story, portraits and outfits.", "es_villagers", new Setting[]
            {
                new("EnableSpecialOrders", "Special orders", "East Scarp's special orders on the board.", "order_board"),
                new("TrentonFamilyDrama", "Trenton family story", "The Trenton family's drama events.", "es_villagers"),
                new("EnableTristan", "Tristan", "Adds Tristan as a villager.", "es_villagers"),
                new("GenderNeutral", "Gender-neutral words", "Villagers use gender-neutral words for you.", "es_villagers"),
                new("FestivalOutfits", "Festival outfits", "Villagers wear their own outfits at festivals.", "es_outfit"),
                new("NyapuPortraits", "Nyapu portraits", "Portraits in Nyapu's style: for everyone, only the animals, or off.", "sve_portrait", Bools.Concat(new[] { "animals" }).ToArray(), new[] { "On", "Off", "Animals" }),
                new("NoSirMemeDuck", "No duck jokes", "Your duck stops the grape jokes and won't call you \"sir\".", "es_duck"),
            }, EsNpcs),
            new("Friends", "Which animals and Zuzu City people you can befriend.", "es_duck", new Setting[]
            {
                new("FriendableAnimals", "Befriend: Emperor Duck", "Emperor Duck can be befriended.", "es_duck", Member: "EmperorDuck"),
                new("FriendableAnimals", "Befriend: Empress Duck", "Empress Duck can be befriended.", "es_duck", Member: "EmpressDuck"),
                new("FriendableAnimals", "Befriend: Lady Sheba", "Lady Sheba the cat can be befriended.", "es_duck", Member: "LadyShebaCat"),
                new("FriendableAnimals", "Befriend: Little Gruff", "Little Gruff the goat can be befriended.", "es_duck", Member: "LittleGruff"),
                new("FriendableAnimals", "Befriend: Happy Slime", "Happy Slime can be befriended.", "es_duck", Member: "HappySlime"),
                new("FriendableZuzuNPCs", "Befriend: Stella", "Stella from Zuzu City can be befriended.", "es_villagers", Member: "Stella"),
                new("FriendableZuzuNPCs", "Befriend: Kennedy", "Kennedy from Zuzu City can be befriended.", "es_villagers", Member: "Kennedy"),
            }, EsNpcs),
            new("Romance", "Rival heart events, and who stays just a friend.", "es_heart", new Setting[]
            {
                new("RivalHearts", "Rivals: Rosa & Juliet", "Rival heart events for Rosa and Juliet.", "es_heart", Member: "RosaJuliet"),
                new("RivalHearts", "Rivals: Aideen & Mateo", "Rival heart events for Aideen and Mateo.", "es_heart", Member: "AideenMateo"),
                new("RivalHearts", "Rivals: Tristan & Shane", "Rival heart events for Tristan and Shane.", "es_heart", Member: "TristanShane"),
                new("KeepNonDatable", "Just friends: Jasper", "Jasper can't be dated; his 14-heart events unlock as a friend.", "es_heart", Member: "Jasper"),
                new("KeepNonDatable", "Just friends: Juliet", "Juliet can't be dated; her 14-heart events unlock as a friend.", "es_heart", Member: "Juliet"),
                new("KeepNonDatable", "Just friends: Kataryna", "Kataryna can't be dated; her 14-heart events unlock as a friend.", "es_heart", Member: "Kataryna"),
                new("KeepNonDatable", "Just friends: Aideen", "Aideen can't be dated; their 14-heart events unlock as a friend.", "es_heart", Member: "Aideen"),
                new("KeepNonDatable", "Just friends: Jade", "Jade can't be dated; their 14-heart events unlock as a friend.", "es_heart", Member: "Jade"),
                new("KeepNonDatable", "Just friends: Tristan", "Tristan can't be dated; his 14-heart events unlock as a friend.", "es_heart", Member: "Tristan"),
            }, EsNpcs),
        };

        private static readonly Group[] WwGroups =
        {
            new("Rain", "Drizzle, deluge, muddy rain, acid rain, rain-snow mix and cloudy days.", "ww_rain", new Setting[]
            {
                new("Drizzle", "Drizzle", "Light drizzle days can happen.", "ww_drizzle"),
                new("Cloudy", "Cloudy days", "Grey, cloudy days can happen.", "ww_cloudy"),
                new("Deluge", "Deluge", "Heavy downpour days can happen.", "ww_deluge"),
                new("DelugeSpawnDebris", "Deluge: debris", "Deluges wash up debris and trash.", "ww_deluge"),
                new("MuddyRain", "Muddy rain", "Muddy rain days can happen.", "ww_mud"),
                new("MuddyRainFertilizeDirt", "Muddy rain: fertilizes", "Muddy rain fertilizes your soil.", "ww_mud"),
                new("AcidRain", "Acid rain", "Acid rain days can happen.", "ww_acid"),
                new("AcidRainDamageCrops", "Acid rain: kills crops", "Acid rain can kill crops.", "ww_acid"),
                new("RainSnowMix", "Rain-snow mix", "Days of rain and snow together can happen.", "ww_rainsnow"),
            }),
            new("Storms", "Blizzards, hail, dry lightning and earthquakes.", "ww_storm", new Setting[]
            {
                new("Blizzard", "Blizzard", "Blizzard days can happen.", "ww_blizzard"),
                new("BlizzardSlowdownPlayer", "Blizzard: slows you", "You walk slower in a blizzard.", "ww_blizzard"),
                new("BlizzardDensity", "Blizzard: thickness", "How thick the snow is. High is heavier on your PC.", "ww_blizzard", new[] { "Low", "Medium", "High" }),
                new("Hailstorm", "Hailstorm", "Hailstorm days can happen.", "ww_hail"),
                new("HailstormDamagePlayer", "Hailstorm: hurts you", "Hail hurts you when you're outside.", "ww_hail"),
                new("DryLightning", "Dry lightning", "Lightning without rain can happen.", "ww_drylightning"),
                new("Earthquake", "Earthquakes", "An earthquake can happen at night.", "ww_quake"),
            }),
            new("Heat & mist", "Heatwaves and misty days.", "ww_heat", new Setting[]
            {
                new("Heatwave", "Heatwave", "Heatwave days can happen.", "ww_heat"),
                new("HeatwaveMoreFireflies", "Heatwave: fireflies", "More fireflies on heatwave nights.", "ww_heat"),
                new("HeatwaveDrainsStamina", "Heatwave: tires you", "Heatwaves slowly drain your energy outside.", "ww_heat"),
                new("HeatwaveDryWater", "Heatwave: drought", "In a heatwave, sprinklers don't water your crops.", "ww_heat"),
                new("HeatwaveMusic", "Heatwave: music", "Its own music on heatwave days.", "tractor_sound"),
                new("Mist", "Mist", "Misty days can happen.", "sve_mist"),
                new("MistMusic", "Mist: music", "Its own music on misty days.", "tractor_sound"),
            }),
            new("Blood moon", "Blood moon nights: monsters, weaker you, music and sound.", "ww_bloodmoon", new Setting[]
            {
                new("BloodMoon", "Blood moon", "Blood moon nights can happen.", "ww_bloodmoon"),
                new("BloodMoonSpawnMonsters", "Blood moon: monsters", "Monsters come out on blood moon nights.", "ww_bloodmoon"),
                new("BloodMoonSkillDebuff", "Blood moon: weaker", "Lower attack and defense on blood moon nights.", "ww_bloodmoon"),
                new("BloodMoonMusic", "Blood moon: music", "Its own music on blood moon nights.", "tractor_sound"),
                new("BloodMoonSoundEffect", "Blood moon: sound", "A spooky sound when the blood moon rises.", "tractor_sound"),
            }),
            new("Blue & harvest moon", "Blue moon and harvest moon nights.", "ww_moon", new Setting[]
            {
                new("BlueMoon", "Blue moon", "Blue moon nights can happen.", "ww_bluemoon"),
                new("BlueMoonLuckBuff", "Blue moon: luck", "Extra luck on blue moon nights.", "ww_bluemoon"),
                new("BlueMoonMusic", "Blue moon: music", "Its own music on blue moon nights.", "tractor_sound"),
                new("BlueMoonSoundEffect", "Blue moon: sound", "A sound when the blue moon rises.", "tractor_sound"),
                new("HarvestMoon", "Harvest moon", "Harvest moon nights can happen.", "ww_harvestmoon"),
                new("HarvestMoonBoostGrow", "Harvest moon: growth", "Crops and trees grow faster on harvest moon nights.", "ww_harvestmoon"),
                new("HarvestMoonSkillBuff", "Harvest moon: skills", "Better farming and foraging on harvest moon nights.", "ww_harvestmoon"),
                new("HarvestMoonMusic", "Harvest moon: music", "Its own music on harvest moon nights.", "tractor_sound"),
                new("HarvestMoonSoundEffect", "Harvest moon: sound", "A sound when the harvest moon rises.", "tractor_sound"),
            }),
            new("Look & sound", "Fog colour, layers, shaders, snow style, wind and the clock moon.", "ww_look", new Setting[]
            {
                new("FogColorOptions", "Fog colour", "Dynamic: the colour changes with the weather. Or pick one colour.", "sve_mist",
                    new[] { "DynamicDefault", "DynamicCoF", "White", "Gray", "Blue", "FogWhiteCoF", "FogGrayCoF", "FogBlueCoF", "FogGreenCoF" },
                    new[] { "Dynamic", "Dynamic (CoF)", "White", "Grey", "Blue", "White (CoF)", "Grey (CoF)", "Blue (CoF)", "Green (CoF)" }),
                new("LayerOpacityOptions", "Fog strength", "How strong fog and colour tints look.", "sve_mist", new[] { "Low", "Medium", "High" }),
                new("ScrollSpeedOptions", "Fog speed", "How fast fog and other layers drift.", "sve_mist", new[] { "Slow", "Medium", "Fast" }),
                new("Shaders", "Shader effects", "Effects such as the heatwave shimmer.", "ww_look"),
                new("SnowStyle", "Snow style", "On the game's own snow days: normal snow, or Weather Wonders' rain-and-snow look.", "ww_snow", new[] { "Vanilla", "Custom" }, new[] { "Normal", "Mixed" }),
                new("Wind", "Wind gusts", "Shows Weather Wonders' wind gusts on the game's own windy days too.", "ww_wind", new[] { "Enabled", "Disabled" }, new[] { "On", "Off" }),
                new("ClockIcons", "Moon on the clock", "The clock shows tonight's moon.", "ww_moon", new[] { "Enabled", "Disabled" }, new[] { "On", "Off" }),
            }),
        };

        private const string Ax = "StandardAttachments.Axe.", Hoe = "StandardAttachments.Hoe.", Pick = "StandardAttachments.PickAxe.", Scy = "StandardAttachments.Scythe.";
        private const string Sword = "StandardAttachments.MeleeSword.", Club = "StandardAttachments.MeleeBlunt.", Dagger = "StandardAttachments.MeleeDagger.", Att = "StandardAttachments.";

        private static string[] Range(int from, int to, int step) => Enumerable.Range(0, (to - from) / step + 1).Select(i => (from + i * step).ToString()).ToArray();

        private static readonly Group[] TractorGroups =
        {
            new("Tractor", "How far it reaches, how fast it drives, and riding safely.", "tractor", new Setting[]
            {
                new("Distance", "Reach", "How many tiles around the tractor its tools work on.", "tractor", Range(0, 16, 1), Range(0, 16, 1).Select(v => v + " tiles").ToArray()),
                new("TractorSpeed", "Speed", "Speed bonus while riding (normal walking speed is 0).", "speed", Range(-5, 10, 1)),
                new("MagneticRadius", "Pick-up range", "How far the tractor pulls in items (64 is one tile).", "magnet", Range(0, 960, 64), Range(0, 960, 64).Select(v => int.Parse(v) / 64 + " tiles").ToArray()),
                new("HighlightRadius", "Show its reach", "Highlights the tiles the tractor will work on.", "farmranges"),
                new("InvincibleOnTractor", "Safe while riding", "Nothing can hurt you while you're on the tractor.", "tractor"),
                new("CanSummonWithoutGarage", "Summon without a garage", "Call the tractor even if you haven't built its garage.", "tractor"),
            }),
            new("Garage & sound", "Garage price and materials, and the tractor's sounds.", "tractor_garage", new Setting[]
            {
                new("BuildPrice", "Garage price", "What Robin charges for the tractor garage.", "money",
                    new[] { "0", "25000", "50000", "75000", "100000", "150000", "200000", "300000", "500000", "1000000" }),
                new("RequireBuildMaterials", "Garage needs materials", "The garage also needs building materials, not just gold.", "tractor_garage"),
                new("SoundEffects", "Engine sound", "The sound the tractor makes: a tractor, a horse, or none.", "tractor_sound", new[] { "Tractor", "Horse", "None" }),
                new("SoundEffectsVolume", "Engine volume", "How loud the tractor's engine is.", "tractor_sound", Range(0, 100, 5), Range(0, 100, 5).Select(v => v + "%").ToArray()),
                new("ToolUseSoundLimit", "Tool sounds", "How often tool sounds play while the tractor works.", "tractor_sound", new[] { "Default", "OncePerTick", "Unlimited" }, new[] { "Default", "Fewer", "All" }),
            }),
            new("Tools it uses", "Which items in your hand the tractor uses.", "wateringcan", new Setting[]
            {
                new(Att + "WateringCan.Enable", "Watering can", "Waters crops around the tractor.", "wateringcan"),
                new(Att + "Seeds.Enable", "Seeds", "Plants seeds in tilled soil.", "seedbag"),
                new(Att + "Fertilizer.Enable", "Fertilizer", "Spreads fertilizer on tilled soil.", "tr_fertilizer"),
                new(Att + "GrassStarter.Enable", "Grass starter", "Plants grass starters.", "seedbag"),
                new(Att + "SeedBagMod.Enable", "Seed bag", "Uses the Seed Bag mod's bag, if you have it.", "seedbag"),
                new(Att + "MilkPail.Enable", "Milk pail", "Milks animals you drive past.", "tr_milkpail"),
                new(Att + "Shears.Enable", "Shears", "Shears animals you drive past.", "tr_shears"),
                new(Att + "Slingshot.Enable", "Slingshot", "Fires the slingshot as you drive.", "tr_slingshot"),
            }),
            new("Axe: trees", "What the axe does to trees, saplings and stumps.", "axe", new Setting[]
            {
                new(Ax + "CutTreeStumps", "Cut stumps", "Chops tree stumps.", "axe"),
                new(Ax + "CutGrownTrees", "Cut grown trees", "Chops down full-grown trees.", "axe"),
                new(Ax + "CutTappedTrees", "Cut tapped trees", "Also chops trees with a tapper on them.", "axe"),
                new(Ax + "ClearTreeSeeds", "Clear tree seeds", "Removes tree seeds planted in the ground.", "axe"),
                new(Ax + "ClearTreeSaplings", "Clear tree saplings", "Removes young trees.", "axe"),
                new(Ax + "CutGrownFruitTrees", "Cut grown fruit trees", "Chops down full-grown fruit trees.", "axe"),
                new(Ax + "ClearFruitTreeSeeds", "Clear fruit tree seeds", "Removes fruit tree saplings just planted.", "axe"),
                new(Ax + "ClearFruitTreeSaplings", "Clear fruit tree saplings", "Removes young fruit trees.", "axe"),
            }),
            new("Axe & hoe", "The axe on bushes, crops and debris, and what the hoe does.", "hoe", new Setting[]
            {
                new(Ax + "ClearDebris", "Axe: clear debris", "Chops twigs and wood debris.", "axe"),
                new(Ax + "CutBushes", "Axe: cut bushes", "Chops bushes.", "axe"),
                new(Ax + "CutGiantCrops", "Axe: cut giant crops", "Chops giant crops.", "axe"),
                new(Ax + "ClearDeadCrops", "Axe: clear dead crops", "Removes dead crops.", "axe"),
                new(Ax + "ClearLiveCrops", "Axe: clear growing crops", "Removes crops that are still growing. Careful!", "axe"),
                new(Hoe + "TillDirt", "Hoe: till soil", "Tills the ground.", "hoe"),
                new(Hoe + "ClearWeeds", "Hoe: clear weeds", "Removes weeds.", "hoe"),
                new(Hoe + "DigArtifactSpots", "Hoe: artifact spots", "Digs up artifact spots.", "tr_artifact"),
                new(Hoe + "DigSeedSpots", "Hoe: seed spots", "Digs up seed spots.", "tr_artifact"),
                new(Hoe + "HarvestGinger", "Hoe: ginger", "Digs up wild ginger.", "tr_ginger"),
            }),
            new("Pickaxe", "What the pickaxe breaks and clears.", "pickaxe", new Setting[]
            {
                new(Pick + "BreakMineStones", "Break stones", "Breaks stones in the mines.", "pickaxe"),
                new(Pick + "BreakMineContainers", "Break crates", "Breaks crates and barrels in the mines.", "pickaxe"),
                new(Pick + "HarvestMineSpawns", "Pick up mine items", "Collects items lying in the mines.", "pickaxe"),
                new(Pick + "ClearBouldersAndMeteorites", "Boulders & meteorites", "Breaks boulders and meteorites.", "pickaxe"),
                new(Pick + "ClearWeeds", "Clear weeds", "Removes weeds.", "pickaxe"),
                new(Pick + "ClearDeadCrops", "Clear dead crops", "Removes dead crops.", "pickaxe"),
                new(Pick + "ClearDirt", "Untill empty soil", "Turns empty tilled soil back to ground.", "pickaxe"),
                new(Pick + "ClearDirtWithFertilizer", "Untill fertilized soil", "Also untills soil that has fertilizer.", "pickaxe"),
                new(Pick + "ClearFlooring", "Remove paths", "Removes floors and paths.", "pickaxe"),
                new(Pick + "ClearObjects", "Remove placed objects", "Removes placed objects like chests and machines. Careful!", "pickaxe"),
            }),
            new("Scythe: harvest", "What the scythe harvests.", "scythe", new Setting[]
            {
                new(Scy + "HarvestCrops", "Crops", "Harvests ripe crops.", "scythe"),
                new(Scy + "HarvestFlowers", "Flowers", "Harvests flowers.", "scythe"),
                new(Scy + "HarvestForage", "Forage", "Picks up forage.", "scythe"),
                new(Scy + "HarvestFruitTrees", "Fruit trees", "Harvests fruit from fruit trees.", "scythe"),
                new(Scy + "HarvestTreeSeeds", "Tree seeds", "Shakes seeds out of trees.", "scythe"),
                new(Scy + "HarvestTreeMoss", "Tree moss", "Scrapes moss off trees.", "au_moss"),
                new(Scy + "HarvestGreenRainBushes", "Green rain bushes", "Harvests bushes from the green rain.", "scythe"),
                new(Scy + "HarvestMachines", "Machines", "Collects finished items from machines.", "machines"),
            }),
            new("Scythe & weapons", "The scythe on grass and weeds, and what weapons do.", "swordplus", new Setting[]
            {
                new(Scy + "HarvestNonBlueGrass", "Scythe: grass", "Cuts grass (gives hay if you have a silo).", "scythe"),
                new(Scy + "HarvestBlueGrass", "Scythe: blue grass", "Cuts blue grass.", "scythe"),
                new(Scy + "ClearWeeds", "Scythe: weeds", "Cuts weeds.", "scythe"),
                new(Scy + "ClearDeadCrops", "Scythe: dead crops", "Removes dead crops.", "scythe"),
                new(Sword + "AttackMonsters", "Sword: attack monsters", "Swings at monsters around the tractor.", "swordplus"),
                new(Sword + "HarvestGrass", "Sword: cut grass", "Cuts grass.", "swordplus"),
                new(Dagger + "AttackMonsters", "Dagger: attack monsters", "Stabs monsters around the tractor.", "swordplus"),
                new(Dagger + "HarvestGrass", "Dagger: cut grass", "Cuts grass.", "swordplus"),
                new(Club + "AttackMonsters", "Club: attack monsters", "Swings at monsters around the tractor.", "swordplus"),
                new(Club + "BreakMineContainers", "Club: break crates", "Breaks crates and barrels in the mines.", "swordplus"),
            }),
        };

        private static readonly string[] HutChoices = { "AutoDetect", "Ignore", "MoveIntoChests", "MoveIntoHut" };
        private static readonly string[] HutNames = { "Auto", "Leave", "To chests", "To the hut" };

        private static readonly Group[] AutomateGroups =
        {
            new("Automation", "Turn it on or off, how often it runs, and chests.", "automate", new Setting[]
            {
                new("Enabled", "Automate machines", "Machines next to chests fill and empty themselves.", "automate"),
                new("AutomationInterval", "Check every", "How often machines are checked. Less often is lighter on your PC.", "timespeed",
                    new[] { "15", "30", "60", "120", "180", "300", "600" }, new[] { "0.25 sec", "0.5 sec", "1 sec", "2 sec", "3 sec", "5 sec", "10 sec" }),
                new("ChestsEnabledByDefault", "Chests join in", "Chests next to machines are used. Off: chests are left alone unless you turn them on in GMCM.", "chest"),
                new("CollectTreeMoss", "Collect tree moss", "Moss is taken off wild trees next to chests. Leave it on the trees to improve nearby mushroom logs.", "au_moss"),
                new("MinMinutesForFairyDust", "Fairy dust: min time", "Fairy dust only goes into machines with at least this much time left.", "au_fairydust",
                    new[] { "10", "20", "30", "60", "120", "180", "300", "600", "1200" }, new[] { "10 min", "20 min", "30 min", "1 hour", "2 hours", "3 hours", "5 hours", "10 hours", "20 hours" }),
                new("WarnForMissingBridgeMod", "Warn about bridge mod", "A warning in the log when a machine mod needs a missing compatibility patch for Automate.", "automate"),
            }),
            new("Junimo huts", "What Junimo huts do with gems, fertilizer and seeds.", "junimohut", new Setting[]
            {
                new("JunimoHutBehaviorForGems", "Gems", "Auto: Automate decides. Leave: not moved. To chests: from the hut into chests. To the hut: from chests into the hut.", "jh_gem", HutChoices, HutNames),
                new("JunimoHutBehaviorForFertilizer", "Fertilizer", "Auto: Automate decides. Leave: not moved. To chests: from the hut into chests. To the hut: from chests into the hut.", "tr_fertilizer", HutChoices, HutNames),
                new("JunimoHutBehaviorForSeeds", "Seeds", "Auto: Automate decides. Leave: not moved. To chests: from the hut into chests. To the hut: from chests into the hut.", "seedbag", HutChoices, HutNames),
            }),
        };

        private static readonly Group[] AgeGroups =
        {
            new("General", "Festivals, music and portraits.", "age_guild", new Setting[]
            {
                new("AllowFestivals", "Guild members at festivals", "The new guild members come to festivals. Turn off if a festival map clashes with another mod.", "festival"),
                new("UseCustomMusic", "Guild music", "Its own music in events. Off: the game's own music.", "tractor_sound"),
                new("UseNyapuPortraits", "Nyapu portraits", "Portraits in Nyapu's style.", "sve_portrait"),
            }),
            new("Monster basement", "Where the monster basement entrances are. Only matters once you've unlocked it.", "age_basement", new Setting[]
            {
                new("FarmBasementEntrance", "Entrance on the farm", "An entrance on your farm too. Off: only at the bus stop (turn off on custom farm maps).", "farmsign"),
                new("FarmBasementXPosition", "Farm door: column", "Tile column of the entrance on your farm.", "age_basement", Tiles),
                new("FarmBasementYPosition", "Farm door: row", "Tile row of the entrance on your farm.", "age_basement", Tiles),
                new("BusStopBasementXPosition", "Bus stop door: column", "Tile column of the entrance at the bus stop.", "age_basement", Tiles),
                new("BusStopBasementYPosition", "Bus stop door: row", "Tile row of the entrance at the bus stop.", "age_basement", Tiles),
            }),
        };

        private static readonly Group[] SwampGroups =
        {
            new("Witch Swamp", "The swamp's look and its paths to the Forbidden Maze.", "dl_swamp", new Setting[]
            {
                new("Recolor", "Swamp colour", "The swamp's colours.", "dl_palette", new[] { "default", "crimson", "void", "green" }, new[] { "Default", "Crimson", "Void", "Green" }),
                new("Darker Ambient Light", "Darker light", "The swamp is darker and moodier.", "dl_palette"),
                new("Water Overlay", "Swamp water look", "Its own look for the swamp water.", "tile_water"),
                new("Better BetterWater Compatibility", "Works with Better Water", "Fits in with the Better Water mod.", "dl_swamp"),
                new("Add Path to Forbidden Maze map", "Path to the Forbidden Maze", "A path to SVE's Forbidden Maze on the left of the swamp, near Zic's campfire.", "dl_hedge"),
                new("Overwrite Forbidden Maze map warps", "Skip the Forbidden Maze", "The witch's cave and the swamp link straight to each other, past SVE's Forbidden Maze.", "dl_hedge"),
            }),
        };

        private static readonly Group[] AquariumGroups =
        {
            new("Aquarium", "Animations, portraits and the special orders.", "aq_tank", new Setting[]
            {
                new("LegendaryFishAnimation", "Legendary fish animated", "Legendary fish in the tanks are animated.", "aq_legendary"),
                new("SpicyLavaEelAnimation", "Spicy lava eel animated", "The lava eel in its tank is animated.", "aq_eel"),
                new("SpecialOrdersDifficulty", "Special order difficulty", "How hard the aquarium's special orders are.", "order_board", new[] { "Easy", "Medium", "Hard", "Hell" }),
                new("CustomSpecialBoardBackground", "Order board background", "The background of the aquarium's order board: the game's own, or style 1 or 2.", "order_board", new[] { "vanilla", "1", "2" }, new[] { "Game's", "Style 1", "Style 2" }),
                new("CustomSpecialBoardSprite", "Own order board look", "The aquarium's order board has its own look.", "order_board"),
                new("Nyapu's Portraits", "Nyapu portraits", "Portraits in Nyapu's style.", "sve_portrait"),
            }),
        };

        private static readonly Expansion[] Expansions =
        {
            new("FlashShifter.StardewValleyExpandedCP", "Stardew Valley Expanded", "SVE", "SVE's own settings: look, map, challenge and more. Changes apply at once.",
                "sve_map", new[] { new Source("FlashShifter.StardewValleyExpandedCP") }, SveGroups),
            new("Rafseazz.RidgesideVillage", "Ridgeside Village", "Ridgeside", "Ridgeside's own settings: story, cable car, map and odd jobs.",
                "rsv_cablecar", new[] { new Source("Rafseazz.RidgesideVillage", "RidgesideVillage.ModEntry", "Config") }, RsvGroups),
            new(EsCore, "East Scarp", "East Scarp", "East Scarp's own settings: farm and map, villagers, friends and romance.",
                "es_lighthouse", new[] { new Source(EsCore), new Source(EsNpcs) }, EsGroups),
            new("Kana.WeatherWonders", "Weather Wonders", "Weather Wonders", "Turn each weather and moon on or off, and set the fog look. Best changed here before loading a save.",
                "ww_storm", new[] { new Source("Kana.WeatherWonders") }, WwGroups),
            new("Pathoschild.TractorMod", "Tractor Mod", "Tractor", "The tractor's reach and speed, its garage and sounds, and what each tool does.",
                "tractor", new[] { new Source("Pathoschild.TractorMod", "Pathoschild.Stardew.TractorMod.ModEntry", "Config", "UpdateConfig") }, TractorGroups),
            new("Pathoschild.Automate", "Automate", "Automate", "Machines next to chests: on or off, how often, chests, fairy dust and Junimo huts.",
                "automate", new[] { new Source("Pathoschild.Automate", "Pathoschild.Stardew.Automate.ModEntry", "Config", "ReloadConfig") }, AutomateGroups),
            new("supert.adventureguildexpanded", "Adventurer's Guild Expanded", "Guild", "The guild's festivals, music and portraits, and where the monster basement entrances are.",
                "age_guild", new[] { new Source("supert.adventureguildexpanded") }, AgeGroups),
            new("Aimon111.WitchSwampOverhaulCP", "Distant Lands: Witch Swamp", "Witch Swamp", "The Witch Swamp's colours, light, water and its paths to SVE's Forbidden Maze.",
                "dl_swamp", new[] { new Source("Aimon111.WitchSwampOverhaulCP") }, SwampGroups),
            new("Gervig91.StardewAquariumCP", "Stardew Aquarium", "Aquarium", "Fish animations and portraits (and the special order settings, when the aquarium offers them).",
                "aq_tank", new[] { new Source("Gervig91.StardewAquariumCP") }, AquariumGroups),
        };

        public static void Register(IModHelper helper, IMonitor monitor)
        {
            foreach (var expansion in Expansions)
            {
                if (helper.ModRegistry.Get(expansion.Id) == null)
                    continue;

                // Content Patcher loads its packs on the first game tick, so wait for them (up to ~10 seconds). The entry
                // is only added once every source's settings can really be read; if an update changed how the mod keeps
                // them, there's no entry (so no buttons that do nothing) and the log says why.
                int ticks = 0;
                EventHandler<UpdateTickedEventArgs>? wait = null;
                wait = (_, _) =>
                {
                    var sources = expansion.Sources
                        .Where(s => helper.ModRegistry.IsLoaded(s.Id))
                        .ToDictionary(s => s.Id, s => Open(helper, s, monitor));
                    bool works = sources.Count > 0 && sources.All(p => p.Value != null);
                    if (!works && ++ticks < 600)
                        return;
                    helper.Events.GameLoop.UpdateTicked -= wait;
                    if (!works)
                    {
                        monitor.Log($"{expansion.Name} is installed, but G-Core couldn't reach its settings (maybe an update changed how "
                            + $"they're kept). Its page is hidden; use Generic Mod Config Menu for {expansion.Name}'s settings.", LogLevel.Warn);
                        return;
                    }
                    Build(helper, monitor, expansion, sources!);
                };
                helper.Events.GameLoop.UpdateTicked += wait;
            }
        }

        private static IExpansionSettings? Open(IModHelper helper, Source source, IMonitor monitor)
            => source.Type != null
                ? ModConfigSettings.For(helper, source.Id, source.Type, source.Member!, monitor, source.Refresh)
                : ContentPackSettings.For(helper, source.Id, monitor);

        private static void Build(IModHelper helper, IMonitor monitor, Expansion expansion, Dictionary<string, IExpansionSettings> sources)
        {
            var manifest = helper.ModRegistry.Get(expansion.Id)!.Manifest;
            void Save()
            {
                foreach (var source in sources.Values)
                {
                    try
                    {
                        source.Save();
                    }
                    catch (Exception ex)
                    {
                        monitor.Log($"Couldn't apply the {expansion.Name} settings: {ex}", LogLevel.Error);
                    }
                }
            }

            var main = Addons.Get(manifest, create: true);
            main.Name = expansion.Name;
            main.Description = expansion.Description;
            main.Icon = () => Ui.Icon(expansion.Icon);
            main.OnSave = Save;

            if (expansion.Groups.Length == 1 && sources.TryGetValue(expansion.Groups[0].Source ?? expansion.Sources[0].Id, out var only))
            {
                foreach (var s in expansion.Groups[0].Settings)
                {
                    if (only.Has(s.Key))
                        main.TitleRows.Add(RowFor(s, only));
                }
                return;
            }

            foreach (var group in expansion.Groups)
            {
                if (!sources.TryGetValue(group.Source ?? expansion.Sources[0].Id, out var settings))
                    continue; // that part of the expansion isn't installed
                var page = new Addon(manifest) { Name = expansion.Short + ": " + group.Name, Description = group.Hint, Icon = () => Ui.Icon(group.Icon), OnSave = Save, Back = main };
                foreach (var s in group.Settings)
                {
                    if (settings.Has(s.Key)) // a setting a later version dropped isn't shown
                        page.TitleRows.Add(RowFor(s, settings));
                }
                if (page.TitleRows.Count == 0)
                    continue;
                main.TitleRows.Add(new AddonRow
                {
                    Kind = AddonRowKind.Button,
                    Label = group.Name,
                    Hint = group.Hint,
                    Choices = new[] { "Open" },
                    Icon = () => Ui.Icon(group.Icon),
                    Click = () =>
                    {
                        StardewValley.Game1.playSound("bigSelect");
                        TitleMenu.subMenu = new TitleSettingsMenu(monitor, page);
                    },
                });
            }
        }

        private static AddonRow RowFor(Setting s, IExpansionSettings settings)
        {
            Func<Texture2D?> icon = () => Ui.Icon(s.Icon);
            if (s.Member != null)
            {
                return new AddonRow
                {
                    Kind = AddonRowKind.Toggle,
                    Label = s.Label,
                    Hint = s.Hint,
                    GetBool = () => settings.Contains(s.Key, s.Member),
                    SetBool = v => settings.SetContains(s.Key, s.Member, v),
                    Icon = icon,
                };
            }
            if (s.Choices == null)
            {
                return new AddonRow
                {
                    Kind = AddonRowKind.Toggle,
                    Label = s.Label,
                    Hint = s.Hint,
                    GetBool = () => string.Equals(settings.Get(s.Key), "true", StringComparison.OrdinalIgnoreCase),
                    SetBool = v => settings.Set(s.Key, v ? "true" : "false"),
                    Icon = icon,
                };
            }
            return new AddonRow
            {
                Kind = AddonRowKind.Choice,
                Label = s.Label,
                Hint = s.Hint,
                Choices = s.Names ?? s.Choices,
                GetInt = () => Math.Max(0, Array.FindIndex(s.Choices, v => string.Equals(v, settings.Get(s.Key), StringComparison.OrdinalIgnoreCase))),
                SetInt = i => settings.Set(s.Key, s.Choices[Math.Clamp(i, 0, s.Choices.Length - 1)]),
                Icon = icon,
            };
        }
    }
}
