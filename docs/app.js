/* Stardew G-Core site. Every page of the mod is a tab, exactly where it sits in the game:
   general pages along the top, feature pages down the left. Site pages are on the right.
   Row: [icon, label, description, control]. Control: true/false = toggle, "text" = button, [..] = buttons. */
'use strict';

const REPO = 'https://github.com/Karthus3560/stardew-g-core';

const PAGES = [
  // ---------- top tabs (same order as the mod) ----------
  { id: 'home', name: 'Welcome', icon: 'star', where: 'top', intro: 'Pin options with the star to get one-click shortcuts here.', custom: 'home' },
  { id: 'player', name: 'Player', icon: 'player', where: 'top', intro: 'Your farmer: stats, skills, money and looks.', sections: [
    ['Stats', [
      ['energy', 'Infinite energy', 'Stamina never drops.', true],
      ['health', 'Infinite health', 'Nothing can knock you out.', true],
      ['potion', 'Heal now', 'Refills health and energy at once.', 'Heal'],
      ['speed', 'Move speed', 'Walk and run faster.', 'x1–x4'],
      ['magnet', 'Pickup radius', 'Items fly to you from further away.', '+0–20 tiles'],
      ['xp', 'XP multiplier', 'More (or less) skill XP from everything. A guarded Harmony patch.', 'x0.25–x10'],
    ]],
    ['Skills', [
      ['xp', 'Skill level editor', 'Raising a level grants real XP, so you still choose your professions.', ['−', '+']],
      ['crown', 'Max all skills', 'Every skill to level 10 in one click.', 'Max'],
      ['star', 'Professions', 'Pick or swap professions at any time.', 'Edit'],
      ['trophy', 'Mastery levels', 'Set your mastery progress.', 'Edit'],
    ]],
    ['Money & items', [
      ['money', 'Money buttons', 'Add gold in steps, or set an exact amount.', ['+1k', '+10k', '+100k']],
      ['key', 'Special items', 'Rusty Key, Skull Key, Club Card, Magnifying Glass, Dwarvish Translation Guide, Dark Talisman, Magic Ink and more.', 'Give'],
    ]],
    ['Looks & names', [
      ['mirror', 'Change appearance', 'Opens the character customiser.', 'Open'],
      ['nametag', 'Rename yourself and your farm', 'The game naming box, without the random-name button.', 'Rename'],
      ['petbowl', "Change your pet's breed", 'Any cat or dog breed, any time.', 'Pick'],
    ]],
  ]},
  { id: 'time', name: 'Time & Weather', icon: 'time', where: 'top', intro: 'The clock, the calendar and the sky.', sections: [
    ['Clock', [
      ['freeze', 'Freeze time', 'The clock stops until you turn it back on.', false],
      ['timespeed', 'Time speed', 'Slow the day down or speed it up.', 'x0.25–x8'],
      ['sundial', 'Set the time', 'Jump to any time of day.', 'Set'],
    ]],
    ['Weather', [
      ['weather', "Tomorrow's weather", 'Sun, rain, storm, wind, snow or green rain.', 'Pick'],
      ['calendar', '7-day weather plan', 'Plan a whole week of weather ahead.', 'Plan'],
      ['season', 'Season, day and year', 'Move the calendar wherever you like.', 'Set'],
    ]],
  ]},
  { id: 'tools', name: 'Tool powers', icon: 'tools', where: 'top', intro: 'Make every tool stronger and smarter.', sections: [
    ['Area', [
      ['hoe', 'Hoe area', 'Till a square at once.', 'up to 9x9'],
      ['wateringcan', 'Watering can area', 'Water a square at once.', 'up to 9x9'],
      ['infwater', 'Infinite water', 'The can never runs dry.', true],
      ['scythe', 'Scythe sweep', 'A bigger sweep radius and harvest-all.', true],
    ]],
    ['Strength', [
      ['axe', 'One-hit trees', 'Every tree falls in one swing.', false],
      ['pickaxe', 'One-hit stones, boulders and giant crops', 'No more chipping away.', false],
      ['unlock', 'Ignore tool tier', 'Break anything with any tool.', false],
      ['falltree', 'Chain-chop', 'Cutting one tree fells the connected ones.', false],
      ['toolbox', 'Auto tool switching', 'Picks the right tool for what you face.', true],
    ]],
  ]},
  { id: 'reach', name: 'Reach & aura', icon: 'reach', where: 'top', intro: 'Do things from far away, and help things grow around you.', sections: [
    ['Reach & aura', [
      ['hand', 'Interact from far away', 'Open, harvest and talk at a distance.', true],
      ['rainring', 'Watering aura', 'Crops around you water themselves.', false],
      ['sprout', 'Growth aura', 'Crops around you grow faster.', false],
      ['leaf', 'Forage sense', 'Shows forage nearby.', true],
      ['magnet', 'Pickup radius', 'Pull items in from further away.', '+0–20'],
    ]],
  ]},
  { id: 'combat', name: 'Combat', icon: 'combat', where: 'top', intro: 'Fight like a legend, or never get hit at all.', sections: [
    ['Damage', [
      ['skull', 'One-hit kills', 'Every monster falls in one hit.', false],
      ['swordplus', 'Damage multiplier', 'Hit harder.', 'x1–x10'],
      ['critburst', 'Crit chance and crit power', 'Land more and bigger crits.', 'Set'],
      ['blast', 'Shockwave key', 'A blast that hits every monster around you.', 'Key'],
    ]],
    ['Defence', [
      ['shield', 'Untouchable', 'Monsters cannot hurt you.', false],
    ]],
    ['Workshop', [
      ['hammer', 'Weapon workshop', 'Add enchantments and Galaxy Soul forges. Stacking several is experimental.', 'Open'],
      ['iridium', 'Ring fusion', 'Fuse any two rings.', 'Fuse'],
    ]],
  ]},
  { id: 'movement', name: 'Movement', icon: 'movement', where: 'top', intro: 'Get around the valley faster.', sections: [
    ['Movement', [
      ['ghost', 'Walk through walls', 'No collision at all.', false],
      ['dash', 'Dash', 'A quick burst of speed on a key.', true],
      ['cursor', 'Teleport to the cursor', 'Jump to where you point.', 'Key'],
      ['horseshoe', 'Whistle for your horse', 'Your horse comes running.', 'Key'],
    ]],
  ]},
  { id: 'teleport', name: 'Teleport', icon: 'teleport', where: 'top', intro: 'Go anywhere, with a live map preview drawn from the game.', sections: [
    ['Places', [
      ['teleport', 'Every location', 'Each one with a live map preview drawn from the game tilesheets at runtime. Modded places too.', 'Go'],
      ['waypoint', 'Waypoints', 'Save your own spots, per farm.', 'Save'],
    ]],
    ['Unlock early', [
      ['unlock', 'Unlock places early', "Desert bus, Skull Cavern, sewers, Ginger Island boat, railroad, Secret Woods, Witch's Hut and quarry.", 'Unlock'],
    ]],
  ]},
  { id: 'world', name: 'World', icon: 'world', where: 'top', intro: 'Villagers, buildings and the farmhouse.', sections: [
    ['Villagers', [
      ['villagermap', 'Summon or go to anyone', 'Pick any villager to bring them to you or go to them.', ['Summon', 'Go']],
      ['freeze', 'Freeze villagers', 'Everyone stays where they are.', false],
    ]],
    ['Buildings', [
      ['hammer', 'Upgrade the farmhouse', 'Up only, straight away.', 'Upgrade'],
      ['markarea', 'Build anywhere', 'Place buildings off the farm too.', false],
      ['pricetag', 'Free buildings', 'Robin and the Wizard build for free.', false],
    ]],
  ]},
  { id: 'progress', name: 'Progress', icon: 'progress', where: 'top', intro: 'Quests, collections and the big unlocks.', sections: [
    ['Progress', [
      ['scroll', 'Quests and special orders', 'Everything active, with what is left to do.', null],
      ['iridium', 'Qi Gems, golden walnuts and casino coins', 'Add as many as you need.', 'Add'],
      ['unlock', 'Ginger Island unlocks', "Free, no walnuts spent. Also Qi's Walnut Room door.", 'Unlock'],
      ['trophy', 'Donate everything to the museum', 'Hands over every item you carry that Gunther still needs.', 'Donate'],
      ['star_empty', 'Stardrop tracking', 'Which stardrops you have and where the rest are.', null],
    ]],
  ]},
  { id: 'info', name: 'Info', icon: 'info', where: 'top', intro: 'Useful info, right where you look.', sections: [
    ['On screen', [
      ['eye', 'Crop and machine info on hover', 'Days left, what is inside and when it is ready.', true],
      ['bundle', 'Bundle hints on items', 'Items still needed for a bundle are marked.', true],
      ['clover', 'Luck and weather badge', "Today's luck and tomorrow's weather at a glance.", true],
      ['gift', 'Birthday reminders', 'Today and tomorrow.', true],
    ]],
  ]},
  { id: 'junimos', name: 'Junimos', icon: 'junimo', where: 'top', intro: 'A crew of 1–10 Junimos that follow you and work.', sections: [
    ['The crew', [
      ['junimocrew', 'Crew size', 'One colour, mixed, a random colour for each, or rainbow.', '1–10'],
      ['speed', 'Work speed', "An own pace for each, or 'Match my tools': strength and pace follow your best axe and pickaxe, and they skip what your tools can't break yet.", 'Set'],
      ['markarea', 'Work area', 'Around you (radius 3–20), the whole location, or a rectangle you mark corner to corner.', 'Pick'],
      ['chest', 'Where loot goes', "Your bag or the Farm page's harvest chest.", 'Pick'],
    ]],
    ['Jobs', [
      ['basket', 'Pick up items', 'Everything lying around.', true],
      ['broom', 'Clear debris', 'Weeds, stones and twigs.', true],
      ['axe', 'Chop stumps, logs and trees', 'Optionally saplings too.', true],
      ['pickaxe', 'Mining', 'Optionally big boulders too.', false],
      ['wateringcan', 'Water crops', 'Every dry tile in the area.', true],
      ['wheat', 'Harvest crops and crab pots', 'Crab pots are emptied and re-baited.', true],
    ]],
    ['Fishing crew', [
      ['fish', 'Junimo fishing', 'They walk to open water, cast a little rod (swing, line, bobber, splash, "!" on the bite) and catch what really bites there, modded fish too.', true],
      ['chest', 'Fish chests', 'They carry each catch to a chest by the water and put down another when it is full: 50 Wood each, free, or straight to your bag.', 'Pick'],
      ['recycle', 'Throw back trash', 'Faster with your fishing level and the crew work speed. Catches do not count for your collection.', true],
    ]],
    ['Starter farm', [
      ['starterfarm', 'Build a starter farm', 'Clear the area, till beds around sprinklers, place scarecrows, lay paths and optionally a Junimo Hut in the middle. Use my items or Free. Cannot be undone.', 'Start', 'exp'],
      ['sprinkler', 'Layouts', 'Auto, Hut square with iridium (17x17), Hut cross with nozzles (17x17), Big square (23x23), quality sprinklers (19x19), basic lattice (17x17), with a mini picture.', 'Pick'],
      ['pin', 'Place on map', 'A pop-up map: zoom, drag, hover to see the layout anywhere (skipped tiles in red), click to pick the spot.', 'Map'],
      ['scroll', 'Your own layouts', 'Drop a text file in Mods/StardewGCore/layouts/: one character per tile. It shows up as "Mine: name".', null],
    ]],
  ]},
  { id: 'hire', name: 'Hire Help', icon: 'hire', where: 'top', intro: 'Hire up to 3 villagers to work by your side. After all, it is a business.', custom: 'hire' },
  { id: 'shops', name: 'Shops', icon: 'shops', where: 'top', intro: 'Open any shop from anywhere, even before it is unlocked.', sections: [
    ['Shops', [
      ['shopbag', 'Every shop in the game', 'Read from the game shop data, so modded shops show up too, grouped by area.', 'Open'],
      ['animals', "Marnie's animals", 'Buy animals from anywhere.', 'Open'],
      ['hammer', "Robin's and the Wizard's buildings", 'Order buildings from anywhere.', 'Open'],
      ['pickaxe', "Clint's tool upgrades and geodes", 'Upgrade tools and crack geodes from anywhere.', 'Open'],
      ['festival', 'Festival shops', 'Optional.', false],
      ['rewind', 'Back to G-Core after shopping', 'Escape in a shop brings you back to the menu.', true],
    ]],
  ]},
  { id: 'missing', name: 'What Am I Missing?', icon: 'missing', where: 'top', intro: 'Everything you can still do this season (or next). Reads the game data, so modded content shows up.', sections: [
    ['This season', [
      ['fish', "Fish you haven't caught", 'Where, when, weather, and what blocks you (level, rod, bait).', null],
      ['seedbag', 'Crops', 'Grow time, where to buy seeds, and a too-late warning.', null],
      ['leaf', 'Forage', 'What grows this season and where.', null],
      ['gift', 'Birthdays and festivals', 'Who and what is coming up.', null],
      ['bundle', 'Seasonal bundle items', 'Grab them before the season ends.', null],
      ['recipebook', 'Recipes not made yet', 'And collection counts.', null],
      ['eye', 'Hide done items', 'On by default.', true],
    ]],
  ]},
  { id: 'settings', name: 'Settings', icon: 'settings', where: 'top', intro: 'The menu, the title screen and your presets.', sections: [
    ['Menu', [
      ['key', 'Open key', 'F7 by default. Rebind it to any key or controller button.', 'F7'],
      ['settings', 'Game menu button', 'A G-Core button beside the game pause menu.', true],
      ['rewind', 'Remember the last page', 'Opens where you left off.', true],
      ['star', 'Favourites and hotkeys', 'Star any row for the favourites strip; right-click a toggle to give it its own hotkey.', null],
      ['search', 'Search everything', 'One box searches every option on every page.', null],
    ]],
    ['Presets', [
      ['chest', 'Presets', 'Save, load, overwrite and delete sets of options.', ['Save', 'Load']],
      ['recycle', 'Turn everything off', 'One click back to the vanilla game.', 'Reset'],
    ]],
    ['Title screen', [
      ['set_skip', 'Skip the intro and logos', 'Go straight to the title buttons.', true],
      ['set_music', 'Quiet title screen', 'No title music.', false],
      ['set_loading', 'Loading speed', 'x2, x4 or x8.', 'x4', 'exp'],
      ['set_mods', 'Open the Mods folder', 'A shortcut from the title screen.', 'Open'],
      ['set_saves', 'Open the Saves folder', 'A shortcut from the title screen.', 'Open'],
      ['set_log', 'Open the SMAPI log', 'Handy for bug reports.', 'Open'],
    ]],
    ['Everywhere else', [
      ['settings', 'Generic Mod Config Menu', 'If installed, the keys, menu options and title-screen options show up there too.', null],
      ['scroll', 'Translations', 'Every menu text is looked up in i18n/. See the Translate tab.', null],
      ['cursor', 'Mouse, keyboard and gamepad', 'LB/RB change page, D-pad moves and adjusts, A activates, Y adds a favourite, B closes.', null],
      ['info', 'Multiplayer', 'World-changing options only work for the host; farmhands see them greyed out.', null],
    ]],
  ]},

  // ---------- side tabs ----------
  { id: 'farm', name: 'Farm', icon: 'parsnip', where: 'side', intro: 'Crops, sprinklers and the harvest.', sections: [
    ['Crops', [
      ['sprout', 'Grow everything', 'On the farm, in every location, or just around you.', 'Grow'],
      ['season', 'Crops survive season changes', 'No more dead crops on the 1st.', false],
      ['basket', 'Morning auto-harvest', 'Into a chest you mark.', false],
      ['sprinkler', 'Bigger sprinklers', 'Every sprinkler covers more.', false],
      ['star', 'Better crop and forage quality', 'A balanced chance, never guaranteed.', false],
      ['scarecrow', 'Scarecrow aura', 'No crows.', true],
    ]],
    ['Building & crafting', [
      ['hammer', 'Instant construction', 'Including house upgrades.', false],
      ['chestcraft', 'Craft from every chest', 'Crafting and cooking use materials from every chest on the farm and in farm buildings.', true],
    ]],
  ]},
  { id: 'friends', name: 'Friends', icon: 'gift', where: 'side', intro: 'Hearts, gifts and where everyone is.', sections: [
    ['Friends', [
      ['villagermap', 'Villagers on the map', 'See everyone on the game map.', true],
      ['health', 'Max hearts', 'Everyone, in one click.', 'Max'],
      ['player', 'Hearts per villager', "Each row shows the villager's portrait and the game's heart row.", ['−', '+']],
      ['gift', 'Gifts any day', 'No weekly gift limit.', false],
      ['lock', 'Hearts never go down', 'No decay.', false],
      ['eye', 'Gift tastes on hover', 'Hover a villager to see what they love.', true],
    ]],
  ]},
  { id: 'animals', name: 'Animals', icon: 'animals', where: 'side', intro: 'Every animal, with its sprite, hearts and markers.', sections: [
    ['Your animals', [
      ['cow', 'Every farm animal', 'Hearts and petted, fed and produce-ready markers.', null],
      ['hand', 'Pet, collect, max and rename', 'One animal or the whole herd. Milk and wool without tools.', ['Pet', 'Collect']],
      ['health', 'Always happy', 'Mood stays at the top.', false],
      ['egg', 'Produce every day', 'Every animal, every morning.', false],
      ['hand', 'Auto-pet and auto-collect', 'Done for you each morning.', true],
      ['petbowl', 'Pets', 'Daily bowl refill and petting, plus a max-friendship button.', true],
    ]],
    ['Marnie', [
      ['animals', 'Any animal, exactly as you pick it', 'Blue, golden, void, brown or white chicken, dinosaur, ostrich and modded animals, ignoring unlocks.', 'Shop'],
      ['pricetag', 'Price', 'Normal price or free.', 'Normal'],
    ]],
  ]},
  { id: 'fishing', name: 'Fishing', icon: 'fish', where: 'side', intro: 'From the fish finder to perfect catches.', sections: [
    ['Find', [
      ['fishfinder', 'Fish finder', 'While you hold a rod: fish you can catch here, caught in green, not yet caught in light red. Long modded lists shrink and end in "+N".', true],
    ]],
    ['Catch', [
      ['reel', 'Auto fishing', 'Casts, hooks, reels, takes the treasure and repeats while you stand still facing water. Any key hands control back.', false],
      ['quickbite', 'Instant bite', 'No waiting.', false],
      ['magicbait', 'Any fish any time', 'Ignore season, weather and time.', false],
      ['reel', 'Auto-reel', 'Perfect catches.', false],
      ['hook', 'Instant catch', 'Skip the minigame.', false],
      ['barsize', 'Bigger catch bar', 'An easier minigame.', 'x1–x3'],
      ['fishslow', 'Slower fish', 'Fish move less.', false],
    ]],
    ['Loot', [
      ['treasureloot', 'Treasure chests', 'Normal, every catch or never.', 'Normal'],
      ['treasureloot', 'Treasure loot', 'Normal, bonus, rich or random.', 'Normal'],
      ['junk', 'Junk catches', 'Normal, never or always.', 'Normal'],
    ]],
  ]},
  { id: 'mines', name: 'Mines', icon: 'pickaxe', where: 'side', intro: 'Floors, ladders, ore and bombs.', sections: [
    ['Mines', [
      ['minefloor', 'Floor jump', 'The Mines, Skull Cavern and Volcano.', 'Go'],
      ['skull', 'Dangerous Mines and Skull Cavern', 'On or off.', false],
      ['bomb', 'Infinite bombs', 'Bombs are never used up.', false],
      ['ladder', 'A ladder in every rock', 'Every rock drops a way down.', false],
      ['rockladder', 'Ladder and shaft finder', 'Shows where they are.', true],
      ['geode', 'Ore and geode multiplier', 'More from every rock.', 'x1–x5'],
      ['monster', 'Monster repel or attract', 'Keep them away, or bring them on.', 'Normal'],
    ]],
  ]},
  { id: 'monsters', name: 'Monsters', icon: 'monster', where: 'side', intro: 'Spawn them for fun, loot or practice.', sections: [
    ['Monsters', [
      ['monster', 'Spawn any of 54 monsters', 'Around you, in any location.', 'Spawn'],
      ['modmonster', 'From other mods', 'Monsters added by content mods have their own list.', 'Spawn'],
      ['dice', 'Amount and strength', 'Amount 1–20, stronger spawns up to x10, loot on or off.', 'Set'],
      ['broom', 'Clear monsters', 'Spawned ones or all of them.', 'Clear'],
    ]],
  ]},
  { id: 'items', name: 'Items', icon: 'chest', where: 'side', intro: 'Spawn, sell and never run out.', sections: [
    ['Items', [
      ['spawner', 'Item spawner', 'Every item with real sprites, categories, search, quality and amount.', 'Open'],
      ['keg', 'Machines finish instantly', 'Kegs, furnaces, everything.', false],
      ['pricetag', 'Free shopping', 'Shops cost nothing.', false],
      ['money', 'Sell price multiplier', 'Earn more for everything.', 'x1–x10'],
      ['backpack', 'Full backpack', 'All 36 slots.', 'Upgrade'],
      ['seedbag', 'Never run out', 'Seeds, bait and tackle are never used up.', false],
      ['geode', 'Geodes at Clint', 'Hold to open many, and a faster geode animation.', true],
    ]],
  ]},
  { id: 'cooking', name: 'Cooking', icon: 'cookpot', where: 'side', intro: 'Cook anywhere, any dish, any quality.', sections: [
    ['Cooking', [
      ['cookpot', 'Kitchen anywhere', 'Open the kitchen wherever you are.', 'Open'],
      ['dishquality', 'Dish quality', 'Normal to Iridium, or Lucky.', 'Normal'],
      ['freecook', 'Free cooking and crafting', 'No ingredients needed.', false],
      ['recipebook', 'Recipe browser', 'Cooking and crafting recipes, known or not. Learn one or all, and undo.', 'Open'],
    ]],
  ]},
  { id: 'bundles', name: 'Bundles', icon: 'bundle', where: 'side', intro: 'Every Community Center bundle from your save, remixed too.', sections: [
    ['Bundles', [
      ['bundle', "What's missing", 'Every bundle with the items it still needs.', null],
      ['star', 'Complete a bundle or a whole room', 'One click.', 'Complete'],
    ]],
  ]},
  { id: 'specials', name: 'Specials', icon: 'crown', where: 'side', intro: 'Original powers you will not find in the base game.', sections: [
    ['Powers', [
      ['raindance', 'Rain dance', 'Change the weather right now.', 'Dance'],
      ['goldtouch', 'Golden touch', 'A chance to double what you gather.', false],
      ['bullettime', 'Bullet time', 'Monsters near you slow down.', false],
      ['seedburst', 'Seed burst', 'Plant a whole patch at once.', false],
      ['rewind', 'Back to morning', 'Clock only.', 'Rewind'],
      ['camera', 'Photo mode', 'Hide the HUD for screenshots.', 'Key'],
      ['luckyday', 'Lucky day', 'Max daily luck.', false],
      ['nightvision', 'Night vision', 'See in the dark.', false],
      ['zoomout', 'Zoom out to 10%', "Past the game's 75% limit.", '10%'],
    ]],
  ]},

  // ---------- site tabs (right) ----------
  { id: 'gallery', name: 'Gallery', icon: 'camera', where: 'site', intro: 'Straight from the game.', custom: 'gallery' },
  { id: 'download', name: 'Download', icon: 'backpack', where: 'site', intro: 'Install in a minute.', custom: 'download' },
  { id: 'roadmap', name: 'Roadmap', icon: 'scroll', where: 'site', intro: "What's done, and what's coming next.", custom: 'roadmap' },
  { id: 'changelog', name: 'Changelog', icon: 'calendar', where: 'site', intro: 'Every release.', custom: 'changelog' },
  { id: 'translate', name: 'Translate', icon: 'nametag', where: 'site', intro: 'Help bring Stardew G-Core to your language.', custom: 'translate' },
];

const SHOTS = [
  ['04_hire_help.png', 'Hire Help: job icons, helper levels and hourly or daily contracts'],
  ['06_junimo_fishing.gif', 'A Junimo fishing, with its fish chest by the water'],
  ['07_helper_intro.png', 'A stranger introduces themselves when you hire them'],
  ['05_junimos.png', 'The Junimo crew settings'],
  ['03_menu_player.png', 'The menu: tabs along the top and down the side'],
  ['01_title.png', 'The Settings button on the title screen'],
  ['02_title_settings.png', 'Title screen Settings'],
];

const JOBS = [
  ['job_fighter', 'Fighter', 'Attacks monsters near you with their own weapon.'],
  ['job_miner', 'Miner', 'Breaks stones and ore.'],
  ['job_farmhand', 'Farmhand', 'Waters, harvests and pulls weeds.'],
  ['job_fisher', 'Fisher', 'Fishes from the shore with rod, line and bobber.'],
  ['job_forager', 'Forager', 'Picks up forage.'],
  ['job_medic', 'Medic', "Patches you up when you're hurt."],
  ['job_lumberjack', 'Lumberjack', 'Chops wild trees (optional), stumps, big logs and twigs. Never fruit trees, tapped trees or saplings.'],
];

const HIRES = [
  ['Willy', ['job_fisher', 'job_forager'], 'The best fisher in town.'],
  ['Clint', ['job_miner', 'job_fighter'], 'Knows his way around a rock.'],
  ['Robin', ['job_lumberjack', 'job_farmhand'], 'Brings her own axe.'],
  ['Kent', ['job_fighter', 'job_lumberjack'], 'Old soldier, still sharp.'],
  ['Abigail', ['job_fighter', 'job_miner'], 'Loves a good adventure.'],
  ['Harvey', ['job_medic', 'job_forager'], 'Keeps you on your feet.'],
  ['Marnie', ['job_farmhand', 'job_forager'], 'Good with anything that grows.'],
  ['The Wizard', ['job_fighter', 'job_forager'], 'Mysterious, and very effective.'],
];

const ROADMAP = [
  ['1.0', 'now', 'First release', 'trophy', [
    'Every page you see on this site, 25 in all',
    'Junimo crew with fishing and a starter-farm builder',
    'Hire Help with 7 jobs, introductions, own lines and helper levels 1–10',
    'Title screen Settings, Generic Mod Config Menu, translations',
  ]],
  ['1.0.x', 'next', 'Listening to you', 'scroll', [
    'Fixes from your reports, especially multiplayer and big mod packs (Stardew Valley Expanded and large Content Patcher packs)',
    'Community translations, with credit',
    'Update checks through SMAPI (Nexus and GitHub)',
  ]],
  ['1.1', 'planned', 'Helpers grow up', 'hire', [
    'Perks at helper levels 5 and 10: a signature skill for each villager (Willy finds rarer fish, Robin fells whole groves, Harvey revives you once a day)',
    'New jobs: Rancher (feeds, pets and collects from your animals) and Cook (makes a meal for you at lunchtime)',
    'Weekly contracts and a work log of what each helper did today',
    'Helpers that remember you: new lines as their level and your friendship grow',
  ]],
  ['1.2', 'planned', 'Junimo builders', 'junimohut', [
    'Save your own farm as a layout from the map, then let the crew rebuild it anywhere',
    'More crew jobs: tap trees, fill and empty machines, pet animals, restock seed makers',
    'An undo for the starter farm',
    'Share layouts as a short code with friends',
  ]],
  ['1.3', 'idea', 'Creative mode', 'crown', [
    'A sandbox mode: free building, decorating and moving anything, no cost and no time passing',
    'A photo studio: freeze the world, hide the HUD, pick the time of day and weather',
    'More original powers on the Specials page',
  ]],
  ['Later', 'idea', 'For other modders', 'toolbox', [
    'A small API so other mods can add their own pages and rows to the G-Core menu',
    'Content Patcher tokens (helper levels, crew size) for content packs',
    'Controller-first polish for Steam Deck',
  ]],
];

// ---------------------------------------------------------------- helpers
const $ = (s, el = document) => el.querySelector(s);
const esc = s => String(s).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
const ico = n => `icons/${n}.png`;
const img = (n, cls = '') => `<img src="${ico(n)}" alt="" ${cls ? `class="${cls}"` : ''} loading="lazy" onerror="this.style.visibility='hidden'">`;

function control(c) {
  if (c === true || c === false) return `<span class="chk" role="checkbox" aria-checked="${c}" tabindex="0">${c ? '✓' : ''}</span>`;
  if (c == null) return '';
  return (Array.isArray(c) ? c : [c]).map(t => `<span class="pill">${esc(t)}</span>`).join('');
}
function row(r, page) {
  const [icon, label, desc, ctl, flag] = r;
  return `<div class="row">${img(icon)}<div><div class="lab">${esc(label)}${flag === 'exp' ? '<span class="badge exp">experimental</span>' : ''}</div>
    <div class="desc">${esc(desc)}</div>${page ? `<div class="where">${esc(page.name)}</div>` : ''}</div><div class="ctl">${control(ctl)}</div></div>`;
}
const section = (title, note) => `<div class="section"><h3>${esc(title)}</h3></div>${note ? `<p class="note">${note}</p>` : ''}`;
const countOptions = () => PAGES.reduce((n, p) => n + (p.sections || []).reduce((m, s) => m + s[1].length, 0), 0) + JOBS.length;

// ---------------------------------------------------------------- custom pages
const CUSTOM = {
  home() {
    const tops = PAGES.filter(p => p.where !== 'site' && p.id !== 'home');
    return `
      <div class="grid" style="grid-template-columns:1.4fr 1fr;align-items:center">
        <img class="hero-shot zoom" src="media/04_hire_help.png" alt="Stardew G-Core menu in game" data-cap="${esc(SHOTS[0][1])}">
        <div>
          <p style="font-size:21px;margin-top:0">Stardew G-Core is a cheat and helper menu that looks like it belongs in the game. Press <kbd>F7</kbd>, or click the button next to the pause menu.</p>
          <div class="stat"><span>${tops.length} pages</span><span>${countOptions()}+ options</span><span>156 original icons</span></div>
          <p style="font-size:18px">Stardew Valley 1.6.15 · SMAPI 4.0+ · Generic Mod Config Menu optional</p>
          <a class="btn big" href="${REPO}/releases/latest">${img('backpack')}Download 1.0.0</a>
        </div>
      </div>
      ${section('Highlights')}
      <div class="grid">
        ${card('junimo', 'Junimo crew', 'Up to 10 Junimos follow you, water, harvest, forage and fish with their own little rods. They can even build a starter farm from a layout you pick on the map.', 'junimos')}
        ${card('hire', 'Hire Help', 'Hire up to 3 villagers by the hour or day. Willy fishes, Clint mines, Robin chops, Harvey patches you up. Strangers introduce themselves, and everyone levels up from 1 to 10.', 'hire')}
        ${card('teleport', 'Teleport', 'Every location with a live map preview, your own waypoints, and early unlocks.', 'teleport')}
        ${card('missing', 'What Am I Missing?', 'The fish, crops, forage, birthdays and bundle items you can still get this season.', 'missing')}
        ${card('star', 'Cheats on every page', 'Energy, health, speed, time, weather, tools, combat, items and more. Search everything, pin favourites, save presets, give any toggle a hotkey.', 'player')}
        ${card('set_skip', 'Title screen Settings', 'Skip the intro, a quiet title screen, faster loading, and shortcuts to your Mods folder, Saves and log.', 'settings')}
      </div>
      ${section('Every page')}
      <div class="grid" style="grid-template-columns:repeat(auto-fill,minmax(190px,1fr))">
        ${tops.map(p => `<div class="card link" data-go="${p.id}"><h4>${img(p.icon)}${esc(p.name)}</h4></div>`).join('')}
      </div>`;
  },
  hire() {
    return `
      ${section('Hire someone', '50g an hour, or 250g for the whole day. Up to 3 at once. Anyone in the valley, modded villagers too. No hiring during events or festivals.')}
      ${HIRES.map(([n, jobs, line]) => `<div class="row">${img('player')}<div><div class="lab">${esc(n)}
        <span class="badge">Lv 1</span></div><div class="desc">${jobs.map(j => img(j)).join(' ')} ${esc(line)}</div></div>
        <div class="ctl"><span class="pill">1h 50g</span><span class="pill">3h 150g</span><span class="pill">4h 200g</span><span class="pill">Day 250g</span></div></div>`).join('')}
      ${section('Jobs')}
      ${JOBS.map(j => row([j[0], j[1], j[2], null])).join('')}
      ${section('Who can be hired')}
      ${row(['hire_who', 'Who can be hired', 'Everyone in the valley, all singles, or singles without shopkeepers.', 'Everyone'])}
      ${row(['hire_trees', 'Lumberjacks cut down grown trees', 'Off by default: stumps, logs and twigs only.', false])}
      ${row(['hire_hours', 'Price', '1, 3 or 4 hours (50g an hour) or the whole day (250g).', null])}
      ${section('Working together')}
      ${row(['nametag', 'Hiring is the introduction', 'A stranger says hi and introduces themselves when you hire them, which counts as meeting them.', null])}
      ${row(['villagermap', 'They follow you everywhere', "They leave their schedule and follow you using the game's path finding (not into festivals), with their own weapon or tool in their hands.", null])}
      ${row(['gift', 'Their own voice', 'Each vanilla villager has two jobs that fit them and their own lines. They brag when they do something awesome: a one-hit kill, a big monster, a gold-star forage, a rare fish.', null])}
      ${row(['satchel', 'Their bag', 'What they find goes to your bag, the nearest chest, or stays in their bag. Talk to them to open it, change their job, chat, gift or send them home.', null])}
      ${row(['sundial', 'End of the contract', 'They go home and rest for the day, with a bit of friendship for the work. Anything left in their bag comes to you, or to a gift box by your door with a letter the next morning.', null])}
      ${section('Helper levels')}
      ${row(['xp', 'Levels 1 to 10', 'Each villager gains XP for every fight, stone, crop, fish, tree and hour worked. Saved with your farm.', null])}
      ${row(['swordplus', 'Each level', 'Hits 10% harder, works 4% faster and walks a little quicker. A level badge with an XP bar in the hire list, and a cheer when they level up.', null])}`;
  },
  gallery() {
    return `<div class="shots">${SHOTS.map(([f, c]) => `<figure class="shot zoom" data-src="media/${f}" data-cap="${esc(c)}">
      <img src="media/${f}" alt="${esc(c)}" loading="lazy"><figcaption>${esc(c)}</figcaption></figure>`).join('')}</div>`;
  },
  download() {
    return `
      ${section('Install')}
      <ol class="steps">
        <li><span>Install <a href="https://smapi.io/">SMAPI</a> (4.0 or newer) for Stardew Valley 1.6.</span></li>
        <li><span><a href="${REPO}/releases/latest">Download Stardew G-Core</a> and unzip it into <code>Stardew Valley/Mods</code>.</span></li>
        <li><span>Run the game through SMAPI and press <kbd>F7</kbd> in game.</span></li>
      </ol>
      <div class="hero-buttons"><a class="btn big" href="${REPO}/releases/latest">${img('backpack')}Download 1.0.0</a>
        <a class="btn big ghost" href="https://www.nexusmods.com/stardewvalley/mods/56393">${img('star')}Nexus Mods</a>
        <a class="btn big ghost" href="${REPO}">${img('scroll')}Source code</a></div>
      ${section('Requirements')}
      ${row(['info', 'Stardew Valley 1.6.15', 'Tested with SMAPI 4.5.2.', null])}
      ${row(['settings', 'Generic Mod Config Menu', 'Optional: the general settings show up there too.', null])}
      ${section('Please read: not tested yet')}
      ${row(['junimocrew', 'Multiplayer', 'Built to be host-safe (farmhands see world-changing options greyed out), but not tested with other players yet.', null])}
      ${row(['modmonster', 'Big mod packs', 'Modded villagers, farms, shops and fish are supported, but not tested with Stardew Valley Expanded or large Content Patcher packs yet.', null])}
      <p class="note">If you play either way, please <a href="${REPO}/issues">tell us what worked and what didn't</a>. It really helps.</p>
      ${section('Uninstall')}
      ${row(['recycle', 'Delete the StardewGCore folder', 'Your save stays playable; fish chests and gift boxes the mod placed become normal chests.', null])}`;
  },
  roadmap() {
    return `<div class="grid" style="grid-template-columns:repeat(auto-fill,minmax(320px,1fr))">${ROADMAP.map(([v, state, title, icon, items]) =>
      `<div class="card"><h4>${img(icon)}${esc(v)}: ${esc(title)}<span class="phase ${state === 'now' ? 'now' : ''}">${state === 'now' ? 'released' : state}</span></h4>
       <ul>${items.map(i => `<li>${esc(i)}</li>`).join('')}</ul></div>`).join('')}</div>
      <p class="note">Plans can change with your feedback. Have an idea? <a href="${REPO}/issues">Open an issue</a>.</p>`;
  },
  changelog() {
    return `${section('1.0.0 · first release')}
      ${row(['star', 'The Stardew G-Core menu (F7)', 'Cheats and helpers on tabs along the top and down the side, with search, favourites, presets and per-option hotkeys.', null])}
      ${row(['progress', '25 pages', 'Player, Time & Weather, Tool powers, Reach & aura, Combat, Movement, Teleport, World, Progress, Info, Junimos, Hire Help, Shops, What Am I Missing?, Farm, Friends, Animals, Fishing, Mines, Monsters, Items, Cooking, Bundles, Specials and Settings.', null])}
      ${row(['junimo', 'Junimo crew', '1–10 Junimos that follow you and farm, forage and fish; a starter-farm builder with layouts, a map picker and your own layout files.', null])}
      ${row(['hire', 'Hire Help', 'Up to 3 villagers (modded too) by the hour or day; seven jobs, a weapon, their own lines, and helper levels 1–10.', null])}
      ${row(['set_skip', 'Title screen Settings', 'Skip the intro, quiet title, faster loading (experimental), and shortcuts to the Mods folder, Saves folder and SMAPI log.', null])}
      ${row(['settings', 'Everything else', 'Generic Mod Config Menu support, a first-start tip, and translation support (i18n/default.json).', null])}`;
  },
  translate() {
    return `${section('How to translate')}
      <ol class="steps">
        <li><span>Open <code>Mods/StardewGCore/i18n/default.json</code>. It lists all 1,535 menu texts.</span></li>
        <li><span>Copy it to your language's file name: <code>fr.json</code>, <code>de.json</code>, <code>es.json</code>, <code>pt.json</code>, <code>ru.json</code>, <code>zh.json</code>, <code>ja.json</code>, <code>ko.json</code>, <code>tr.json</code>, <code>it.json</code> or <code>hu.json</code>.</span></li>
        <li><span>Change only the values (the right side). The English text is the key, so leave the left side as it is.</span></li>
        <li><span>Send it over in a <a href="${REPO}/issues">GitHub issue</a> or a pull request. It ships in the next update, with credit.</span></li>
      </ol>
      <p class="note">Texts built while you play (with numbers or names in them) stay English for now.</p>`;
  },
};
function card(icon, title, text, go) {
  return `<div class="card${go ? ' link' : ''}" ${go ? `data-go="${go}"` : ''}><h4>${img(icon)}${esc(title)}</h4><p>${esc(text)}</p></div>`;
}

// ---------------------------------------------------------------- render
function renderTabs() {
  const tab = p => `<a class="tab" href="#${p.id}" data-id="${p.id}" aria-label="${esc(p.name)}">${img(p.icon)}<span class="tip">${esc(p.name)}</span></a>`;
  $('#toptabs').innerHTML = PAGES.filter(p => p.where === 'top').map(tab).join('');
  $('#sidetabs').innerHTML = PAGES.filter(p => p.where === 'side').map(tab).join('');
  $('#sitetabs').innerHTML = PAGES.filter(p => p.where === 'site').map(tab).join('');
}

function show(id) {
  const page = PAGES.find(p => p.id === id) || PAGES[0];
  document.querySelectorAll('.tab').forEach(t => t.classList.toggle('on', t.dataset.id === page.id));
  $('#page-title').textContent = page.name;
  $('#page-intro').innerHTML = `${img('star')}${esc(page.intro || '')}`;
  $('#rows').innerHTML = page.custom ? CUSTOM[page.custom]() : page.sections.map(([t, rows]) => section(t) + rows.map(r => row(r)).join('')).join('');
  $('#count').textContent = page.where === 'site' ? 'Single player' : `${page.name}`;
  $('#search').value = '';
}

function search(q) {
  q = q.trim().toLowerCase();
  if (!q) return show(location.hash.slice(1) || 'home');
  const hits = [];
  for (const p of PAGES) for (const [, rows] of p.sections || []) for (const r of rows)
    if ((r[1] + ' ' + r[2]).toLowerCase().includes(q)) hits.push(row(r, p));
  for (const j of JOBS) if ((j[1] + ' ' + j[2]).toLowerCase().includes(q)) hits.push(row([j[0], j[1], j[2], null], { name: 'Hire Help' }));
  document.querySelectorAll('.tab').forEach(t => t.classList.remove('on'));
  $('#page-title').textContent = 'Search';
  $('#page-intro').innerHTML = `${img('search')}${hits.length} option${hits.length === 1 ? '' : 's'} for “${esc(q)}”`;
  $('#rows').innerHTML = hits.join('') || '<p class="empty">Nothing found. Try "fish", "junimo" or "speed".</p>';
}

document.addEventListener('click', e => {
  const go = e.target.closest('[data-go]');
  if (go) { location.hash = go.dataset.go; $('#window').scrollIntoView({ block: 'start' }); return; }
  const chk = e.target.closest('.chk');
  if (chk) { const on = chk.getAttribute('aria-checked') !== 'true'; chk.setAttribute('aria-checked', on); chk.textContent = on ? '✓' : ''; return; }
  const z = e.target.closest('.zoom');
  const lb = $('#lightbox');
  if (z) { $('img', lb).src = z.dataset.src || z.src; $('p', lb).textContent = z.dataset.cap || ''; lb.hidden = false; return; }
  if (e.target.closest('#lightbox')) lb.hidden = true;
});
document.addEventListener('keydown', e => { if (e.key === 'Escape') $('#lightbox').hidden = true; });
$('#search').addEventListener('input', e => search(e.target.value));
window.addEventListener('hashchange', () => show(location.hash.slice(1)));
renderTabs();
show(location.hash.slice(1) || 'home');
