# Nexus page draft (not published)

**Full page description (BBCode):** `docs/nexus/description.bbcode`, preview at https://karthus3560.github.io/stardew-g-core/nexus/preview.html. Images are served from GitHub Pages (`docs/nexus/`, made by `tools/nexus_banners.py`).

**Updates:** `manifest.json` has `GitHub:Karthus3560/stardew-g-core`, so SMAPI already reports new GitHub releases. Once the Nexus page exists, add `Nexus:<mod id>` to `UpdateKeys` too.

**Name:** Stardew G-Core
**Category:** Cheats
**Short description:** An all-in-one in-game toolbox (F7): cheats, a Junimo crew that farms and fishes for you, hire villagers to work by your side, teleports, checklists and more, all in Stardew's own style.

## Description
Stardew G-Core is a cheat and helper menu that looks like it belongs in the game. Press **F7** (or click the button next to the pause menu).

**Highlights**
- **Cheats on every page:** infinite energy and health, speed, time and weather, tool powers, combat, movement, items, cooking, friendship, animals and more. Search every option, pin favourites, save presets, or give any toggle its own hotkey.
- **Junimo crew:** up to 10 Junimos follow you, water, harvest, forage and fish with their own little rods. They can even build a starter farm from a layout you pick on the map.
- **Hire Help:** hire up to 3 villagers by the hour or for the day. Willy fishes, Clint mines, Abigail fights, Robin chops trees, Harvey patches you up. Strangers introduce themselves on the first job, everyone talks in their own voice, and they level up (1–10) the more they work for you.
- **Teleport** anywhere with a live map preview, waypoints, and early unlocks.
- **What Am I Missing?** shows the fish, crops, items and events you can still get this season.
- **Title screen Settings:** skip the intro, quiet title screen, faster loading, and quick links to your Mods folder, Saves folder and log.

**Requirements:** SMAPI 4.0+, Stardew Valley 1.6.15. Optional: Generic Mod Config Menu.

**Install:** unzip into `Stardew Valley/Mods`, run the game through SMAPI.

**Uninstall:** delete the `StardewGCore` folder. Your save stays playable; fish chests and gift boxes the mod placed become normal chests.

## Please read: what hasn't been tested
- **Multiplayer:** built to be host-safe (farmhands see world-changing options greyed out), but not tested with other players yet.
- **Big mod packs** (Stardew Valley Expanded, large Content Patcher packs): modded villagers, farms and shops are supported, but not tested with big packs yet.
If you play either way, please post what worked and what didn't in the Posts or Bugs tab. It really helps.

## Translations
All menu text is in `i18n/default.json`. Copy it to your language (for example `fr.json`), translate the values, and send it over. I'll add it with credit.

## Credits
- Made by K4rthus.
- Icons were made with AI image generation (ChatGPT) and cut and edited by hand.
- Thanks to Pathoschild for SMAPI and ConcernedApe for Stardew Valley.

## Screenshots (in `media/`)
1. `01_title.png`: the Settings button on the title screen
2. `02_title_settings.png`: title screen Settings
3. `03_menu_player.png`: the Stardew G-Core menu
4. `04_hire_help.png`: Hire Help with job icons and helper levels
5. `05_junimos.png`: Junimo crew settings
6. `06_junimo_fishing.gif`: a Junimo fishing next to its fish chest
7. `07_helper_intro.png`: a villager introducing themselves when hired
