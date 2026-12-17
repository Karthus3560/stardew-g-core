# Installed mods and what Generic Mod Config Menu controls

Taken from the SMAPI log of 15 Dec 2026 (SMAPI 4.5.2, Stardew 1.6.15): 27 code mods and 23 content packs.
"In GMCM" means the mod shows a page in Generic Mod Config Menu (title screen or in game: Esc > the cog at the bottom left, or "Mod Options").

## What you have

| Group | Mods |
|---|---|
| Expansions (new places and people) | Stardew Valley Expanded, Ridgeside Village, East Scarp, Downhill Project, Distant Lands - Witch Swamp Overhaul, Adventurer's Guild Expanded, Stardew Aquarium |
| Weather | Weather Wonders (with its framework Cloudy Skies) |
| Your own mods | Stardew G-Core, G Squad, Fear and Hunger, Monster Hunt, Outfit Perks, Hollow Lake Farm |
| Other gameplay | Central Station (one station for boat, bus and train to every mod's places), More Nightly Events |
| Frameworks only (needed by the others, nothing to set) | Content Patcher, SpaceCore, Farm Type Manager, Custom Companions, Custom NPC Exclusions, Esca's Modding Plugins, MEEP, HxW and Lumisteria tilesheets |
| SMAPI's own | Console Commands, Save Backup, Generic Mod Config Menu |

So yes: mostly expansions plus Weather Wonders, and your own six mods.

## In GMCM, mod by mod

### Stardew Valley Expanded (32 options)
- Look: seasonal map edits, replace default fences / hardwood fences, immersive shadows, mist, retextured farmhouse kitchen, Galdoran theme (always / off), older Sophia portraits, vanilla Sandy portraits.
- Map: where you arrive (warp location and Enchanted Grove spot), original mines entrance, shorter path to Blue Moon Vineyard, remove winery decorations, remove objects from Grandpa's shed, remove southern desert cactuses, movable Galdoran gem museum.
- Difficulty: SVE community bundles (on) and a hard version, balanced crafting, harder building construction, stronger monsters, challenging Marshlands / Highlands cavern / Badlands.
- Other: mature events, disable SVE JojaMart shop, alternative craftables, low-memory Badlands and Highlands.

### Ridgeside Village (16 options)
- Story: progressive story, easy introduction (meet everyone faster).
- Villagers: show them on the map, RSV villagers at festivals, tourist NPCs, other NPCs in the cable car.
- Map and music: expanded festival maps, better bus stop, pole at Backwoods, seasonal map, RSV custom map, RSV music, repeat the cable car scene.
- Odd jobs prices: watering 5, fence 10, pet 10.

### East Scarp (2 pages, 25 options)
- Locations: Meadow farm on/off, walk the tide pools, town map style, obelisk options, farm cave trapdoor and exit position, custom music, extra crops, giant choco fruit, goat skin style, exclude objects.
- NPCs: special orders, the Trenton family drama, which animals you can befriend (ducks, cat, goat, slime), rival hearts, gender-neutral option, keep non-datable, Tristan on/off, spouse patio exit, Nyapu portraits, festival outfits, "no Sir Meme Duck".

### Weather Wonders (45 options)
- Each weather on/off: acid rain, blizzard, cloudy, deluge, drizzle, dry lightning, hailstorm, heatwave, mist, muddy rain, rain/snow mix, earthquake.
- What each weather does:
  - acid rain hurts crops;
  - blizzard slows you, and its density is Low / Medium / High;
  - deluge leaves debris;
  - hail hurts you;
  - heatwave drains stamina, dries water and adds fireflies;
  - muddy rain fertilises dirt.
- Moons: blood moon (monsters, skill debuff), blue moon (luck buff), harvest moon (growth and skill buff), each with its own music and sound switches.
- Look: clock icons, wind, snow style, fog colour (9 choices), shaders, scroll speed, layer opacity, weather music.

### Cloudy Skies (Weather Wonders' framework, 7 options)
Shaders on/off (and which to disable), weather TV channel, weather tooltip, custom Ginger Island art.

### Adventurer's Guild Expanded (8 options)
Festivals, custom music, Nyapu portraits, farm basement entrance and its position, bus stop basement position.

### Distant Lands - Witch Swamp (6 options)
Recolour (default / crimson / void / green), water overlay, darker light, path to the Forbidden Maze, maze warps, BetterWater compatibility.

### Downhill Project
Main: build the bridge (on/off). Reset code: the reset key (F9).

### Stardew Aquarium (2 options)
Legendary fish animation, Nyapu portraits.

### Central Station (2 options)
Require Pam for the bus; require Pam at all.

### Your mods
- **Stardew G-Core:** menu key and every power key, menu style, buttons in the pause menu, title screen options. All cheats are in its own F7 menu, not GMCM.
- **Fear and Hunger (15):** master switch, difficulty, rate, hunger / thirst / sanity each on/off, hallucinations, shadow attacks, fear slows you, messages, music, comfort, villager reactions, start with a bottle, food tips.
- **Monster Hunt (6):** difficulty, boss health bar, attack warnings, effects, cave spawn chance, spawn key.
- **Outfit Perks (2):** on/off, buttons.

### Frameworks with a GMCM page
- **SpaceCore:** custom skill page, wallet style and side, All Professions support, social interaction key.
- **Esca's Modding Plugins:** bed placement everywhere, pass out safely everywhere, mini-fridges everywhere.
- **Farm Type Manager:** console commands, content packs on/off, log messages, monster limit per location.
- **Content Patcher:** debug mode (F3).
- **Lumisteria Tilesheets:** interior style.

## Not in GMCM
- **G Squad:** has 7 settings (menu key F8, orders key G, bombs hurt the squad, delivery, quips, fell grown trees, level speed), but only in its `config.json`.
- **Stardew Aquarium code:** debug commands and donation check key, in `config.json` only.
- No settings at all: Hollow Lake Farm, More Nightly Events, SVE code, East Scarp C# and Barber Shop, Ridgeside's companion and FTM packs, Downhill NPCs and extras, Custom Companions, Custom NPC Exclusions, MEEP, tilesheets, Console Commands, Save Backup.

## Key clashes (fixed 15 Dec 2026)
- **F8** was both G Squad's menu key and Downhill's reset key. Downhill's reset key is now **F9**.
- **G** was both G Squad's orders key and G-Core's Shockwave key. G-Core's Shockwave key is now **V**.
- No other mod uses F9 or V. GMCM itself has no open key set (None), so open it from the menu.
