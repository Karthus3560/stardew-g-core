# Next G-Core update: changes so far

Kept by the fixes session. Copy into CHANGELOG.md when the update ships. Nothing below has been tested in the game yet.

## New
- **Map marks** (Friends > "Talk, birthday and quest marks", with Villagers on the map on): villagers you've already talked to today turn grey with a little check, so you can see who's left to visit. A cake marks a birthday, and a bobbing gold ! marks the villager your quest is for. Point at a head: "Harvey - your quest", "Abigail - talked today".
- **Animal markers** (Info > Animal markers):
  - **Not petted yet**: a little heart-hand bobs over farm animals and pets you haven't petted today. "Skip best friends" hides it once friendship is full.
  - **Produce ready**: a thought bubble with the item (milk, wool...) over animals ready to collect with a tool.
  - **Empty pet bowl**: a little drop bobs over the pet bowl while it's empty.
- **Side buttons in the game menu**: the Stardew G-Core button moved from the end of the tab row to a column on the left side of the menu, as a bigger round button. Under it, new buttons with their own icons open the **Calendar**, the **Help Wanted** board, and the **Special Orders** and **Mr. Qi's** boards once you've unlocked them, from anywhere. Closing a board brings you back to the menu tab you were on. On narrow screens the column sits on the right instead, and on the world map it steps aside. Settings > "Calendar and board buttons" turns the board buttons off.
- **Social tab extras** (Info > Social tab):
  - **Fill the next heart**: the next heart fills up from the bottom as you earn friendship. Point at the hearts for the exact points and how many more you need ("Lewis: 1,130 points. 120 more to 5 hearts.").
  - **Gifted today mark**: a little gift on the portrait of anyone you've given a gift today, and a cake on anyone whose birthday it is and who hasn't had a gift from you yet.
- **Item notes** (Info > Item notes): point at an item in your toolbar, inventory, a chest or a shop, and a small card above it tells you what's worth knowing, each line with its own little icon:
  - **Sell price**: what it sells for, and what the whole stack is worth.
  - **Harvest price on seeds**: what the crop or fruit sells for, and how often it regrows. Works in shops, so you can pick the best seed.
  - **Museum wants this**: so you don't sell an artifact or mineral before donating it.
  - **Never shipped**: items that still count for the shipping collection.
  - The bundle hint now shows on the same card.
- **Cozy look for the HUD**: new hand-made icons in soft colours. Each skill has its own icon and colour (green farming, blue fishing, moss foraging, purple mining, rose combat, gold mastery). The experience bar is now a rounded bar with a little sparkle at its tip.
- **Icons moved next to the journal "!"**: the icon row now sits on the same line as the journal button, to its left, and the icons are bigger. They no longer cover the game's own notes under the clock.
- **More ranges** (Farm > Show ranges): besides sprinklers and scarecrows, bee houses (the flowers they reach), mushroom logs, bombs (blast area) and Junimo huts (point at one) now light up. Each kind has its own colour and a little marker on its tiles. Each tile is a clear framed square, like the game's placement square. While you hold one, the ones already placed show too, and tiles two of them cover turn red with a little x, so you can spread them out. Point at a placed one and hold Ctrl to see all of its kind. Two new options:
  - **Bomb blast area**: shows what a held bomb will reach.
  - **Mark dry soil**: while you hold a sprinkler, tilled soil that no sprinkler reaches gets a little grey drop.
- **Experience bar** (Info > Experience): when you gain XP, a bar in the bottom-left shows that skill's level and progress, then fades. Point at it for the exact numbers. With every skill maxed it shows Mastery progress. SpaceCore skills (Magic, Cooking and so on) count too. Its parts:
  - **Keep the bar on screen**: stops it fading.
  - **XP numbers**: "+8 Mining" rises over your head in the skill's colour.
  - **Level-up popup**: a banner and a sound the moment a skill reaches a new level, plus a note that it takes effect after you sleep.
- **Icons under the clock** (Info > Icons under the clock): a row of small icons that appears only when there's something to know. Point at one for details; some can be clicked for more. Each icon has its own switch. The first five:
  - **Tool at Clint's**: shows days left, with a ! once it's ready.
  - **Robin's building**: shows her face and the days left, house upgrades included.
  - **Wild berry season**: read from the bushes themselves, so modded maps count. Click to see the places with the most.
  - **Ginger Island rain tomorrow**: so you know the island farm gets watered.
  - **Birthday faces**: one per villager, gone once you've given a gift. Click to see loved gifts you're carrying.
- **Weather from weather mods.** With Weather Wonders (or any weather pack built on Cloudy Skies) installed, Time > Weather offers its weather too: Mist, Heatwave, Drizzle, Deluge, Hailstorm, Blizzard, Acid Rain, Muddy Rain, Blood Moon and more, for tomorrow and in the weekly plan. The morning forecast message names them too. New console command `gcore_weather` lists every weather; `gcore_weather Mist` sets tomorrow's.
- **Find villager** (Villagers page): type part of a name to pick a villager, modded ones too. Enter goes to them, Shift+Enter summons them (host only), and Tab jumps to the next match. Suggested by ziva002.
- **No energy for wasted swings** (Tools > Convenience): the hoe, pickaxe, axe and watering can cost no energy when a swing changes nothing (empty ground, tilled soil, wet soil). Suggested by ziva002.
- **Auto gates** (Farm > Buildings): gates open as you walk up and close behind you, unless something is standing in the gateway. Suggested by ziva002.
- **Auto animal doors** (Animals > Herd): doors open each morning. From 6pm each one closes once all its animals are home, and anyone still out at midnight is brought in first. Suggested by ziva002.
- **Catch meter fill and drain speed** (Fishing > Catching): two sliders for fishing by hand; drain can be turned off. Suggested by ziva002.
- **Fish quality: better with better rods** (Fishing > Catches): each catch has a chance to go up a quality step, from 5% (training rod) to 50% (advanced iridium). Suggested by ziva002.
- **Refill bait and tackle** (Fishing > Catches): empty bait is refilled from the backpack, and broken tackle is replaced with the same kind. Suggested by ziva002.
- **Queen of Sauce and Traveling Cart reminders** (Info > Daily notes): morning messages on show days and cart days. Suggested by ziva002.
- **Move a waypoint** (Teleport > Waypoints): a new Move here button puts a saved waypoint where you're standing. Names G-Core made are updated; names you chose are kept. Suggested by ziva002.
- **Seed burst shape** (Tools > Area tools): Auto (the default) plants trellis crops in a line and everything else in a square, or pick Square or Line. A line follows the row away from you and stops at the first gap. Suggested by ziva002.
- **Grow everything now covers bushes and pots**: tea bushes and modded bushes (Cornucopia and other Custom Bush packs) grow up and bloom in season, in the ground and in garden pots or modded planters. Wild berry bushes are left alone. Suggested by ziva002.
- **Tree and bush info on hover** (Info > Look closer): wild trees (growth stage, fertilized, tapped, seed), fruit trees (days to mature, fruit quality and days to the next step, fruit count, in season) and tea or modded bushes (days to mature, ready to pick), in pots too. Wild berry bushes are left out. Suggested by ziva002.
- **Sell prices on hover** (Info > Look closer): crop, tree, bush and machine tooltips add what the harvest or product sells for, with professions counted. It's a line inside G-Core's own tooltip, so it never stacks with another mod's price box. Suggested by ziva002.
- **Grow: switches by type** (Farm > Crops): Grow: crops, Grow: fruit trees and Grow: bushes and planters (all on by default) choose what Grow everything and Grow around me touch, next to the existing Grow: wild trees too. The growth aura follows Grow: crops. Suggested by ziva002.
- **Fruit tree quality** (Farm > Crops, next to Better quality): new fruit gets extra chances to be silver, gold or iridium on top of the tree's age-based quality, using the same odds as Better quality. Suggested by ziva002.
- **Arrival spot per place** (Teleport > Locations, top row): stand where you'd like to arrive and press Use my spot. Teleports to that place land there from then on, in every save; Reset goes back to automatic. For expansion maps G-Core can't be tested on. Suggested by ziva002.
- **Tested with expansions:** Stardew Valley Expanded, Ridgeside Village, East Scarp, Stardew Aquarium, Downhill Project, Adventurer's Guild Expanded, Distant Lands, Weather Wonders and Central Station all load alongside G-Core with no errors, and all 377 real places teleport to solid ground.
- **gcore_dumpworld** (SMAPI console): writes every location, NPC, event and shop the game has loaded, vanilla and modded, to world_dump.json in the G-Core folder.
- **gcore_warpcheck** (SMAPI console): checks the teleport arrival tile of every location, modded ones included, and lists any that aren't solid, walkable ground.

## Fixed

- **Expansion places and villagers read properly.** With Ridgeside Village, East Scarp, Stardew Aquarium, Downhill Project, Adventurer's Guild Expanded and Distant Lands, every place name in Teleport was checked in the live game: no codes, underscores or stray dots are left. Places that share a name now say which one they are ("Scarp Inn (Bath)", "Spa (Bath House Pool)").
- **Teleport > Locations** leaves out the expansions' behind-the-scenes rooms (where villagers wait until their story starts) and their date and festival stages: 66 with the expansions above.
- **Find villager** leaves out villagers who are still hidden away by an expansion and ones with no name yet ("???"), and SVE's own Marlon, Gunther and Morris show their full names so they can be told apart.
- **Birthdays:** when two or three villagers share a birthday (25 days do with the big expansions), the reminder now says it in one message ("Birthdays today: Morgan, Rosa and Michael!"), and the Progress page says who shares the day.

- Teleport > Locations no longer lists cutscene-only maps from expansions (picture backdrops and the like, 9 with the expansions above), which had no floor to stand on.
- **Teleport** no longer drops you outside the map or inside walls on some maps (mostly modded ones). The arrival tile is checked for solid, walkable ground, and the nearest good tile is used if it isn't. Reported by ziva002.

## Duplicate clean-up and new icons (from the duplicate and icon audit)
- Removed rows that did the same thing as another row. Favourites pinned on them now point at the row that stayed:
  - Teleport "Skull Cavern" and "Sewers" unlocks: use Progress > Unlocks > Skull Key / Rusty Key.
  - The second villager picker under Find & control.
- Merged rows:
  - "Birthday message" is now one choice: Off / Today / Today and tomorrow.
  - "Catch minigame" is now one choice: Normal / Auto-reel / Instant catch.
  - "Pet & feed" and "Collect to chest" are now buttons on the Every farm animal row.
- Renamed and moved:
  - "Sell price multiplier" (Shops) and "Value in world tooltips" (Info) no longer share the name "Sell price".
  - Bundle hints moved into Item notes (off by default for new players).
  - Finish construction now sits under Instant construction.
- Descriptions now cross-reference related rows:
  - The watering rows list the other ways to water.
  - Infinite health points to Untouchable.
  - Animals always happy points to Max all.
- About 150 rows that shared an icon or used a game-item sprite now have their own cozy icon. This includes all shop catalogue rows, masteries, special items, the Junimo rows, the Mines rows and the Settings rows.
- Removed old hidden rows (duplicate move speed, pickup radius and back-to-morning).
