# G-Core 1.10.1: separate settings per save, and works together with SDV-Radiance

## New
- New: every save has its own G-Core settings. What you change in one save no longer changes the others. A save you already had starts with the settings you have now. New farms start with G-Core's defaults, or with a copy of your settings if you pick that (Settings > Saves).
- New features from later updates start off in saves you already play, until you turn them on there.
- Keys, menu look, favourites, presets and the Crafting Menu's layout stay shared. Prefer one set for all saves, like before? Turn off "Separate settings per save" in Settings.
- New: Let Radiance lead (Info & View > Camera & view, shown only with SDV-Radiance installed, on by default). Where Radiance draws the same effect (water reflections, puddles, wind, petals and leaves in the air, sun rays, fireflies), G-Core's own stays away so nothing shows twice. Your G-Core settings are kept, and an effect you turn off in Radiance comes back from G-Core.
- Wind still knocks ripe fruit off fruit trees while Radiance moves the plants.

## Fixed
- Fixed: opening the G-Core menu with F7 also switched SDV-Radiance off, because both use F7. F7 now only opens G-Core. Radiance's own settings (F6) still have its on/off switch.

# G-Core 1.10.0: the crafting menu

Off until you turn it on. While it's off, the crafting menu is exactly the game's.

## New
- New page: Crafting Menu, right after Cooking & Crafting. Turn on Craft menu and the game's crafting page sorts itself into groups: Machines, Storage, Farming, Fishing, Combat & Rings, Food & Camping, Fences & Paths, Lighting, Decor & Signs, Totems & Travel and Other. Recipes from other mods are sorted too. No recipe file is changed, so turning it off puts everything back.
- New: Cook menu does the same for dishes, grouped by what they do for you.
- New: group tabs with their own icons, beside the menu or in its top row, plus a search button that finds recipes by name in your language.
- New: Tab set. Pick 7 tabs (the default), 5 tabs or all 11, or My own, where you switch each tab on or off. Recipes from a tab you don't keep move under the nearest one that's left, so nothing goes missing. Point at a tab to see which groups are in it.
- New: a live preview on the page. It's the game's real crafting menu drawn small, and every setting shows in it right away. Drag a recipe to a new spot, drop it on a tab to move it to that group, or drag the tabs to reorder the groups. Full size opens the preview as big as the real menu.
- New: how it looks and sorts is up to you. Group tabs, Group labels, Cell style, Recipe order (game order, small first, big first, name, most made or your own order) and Ready to craft (first, or only those).
- New: pin recipes to the front (point at one in the crafting menu and press P) and hide the ones you never make. Hidden recipes stay listed on the page, with a button to bring them back.
- New: Crafting cost and Crafting batch (Cooking & Crafting > Kitchen). Craft for 75%, 50% or 25% of the materials, or get x2, x3 or x5 from one craft. Works with recipes from other mods too, except the few that a mod replaces through SpaceCore: those keep their own cost and amount.

## Changed
- The Farm, Animals, Fishing and Items tabs in the G-Core menu moved from the side to the top row, so the side isn't so crowded.

## Fixed
- Fixed: on small windows the Classic menu's side tabs could run off the bottom of the screen. They now shrink to fit.

# G-Core 1.9.0 (from Nexus comments)

Includes the Chain chop fix first built as 1.8.1, which was never released. Every new feature is off until you turn it on, and Chain chop works as before until you change its new rows.

## New
- New: Swap farm cave (Farm > Fruit trees & cave). Change Demetrius' cave between fruit bats and mushrooms whenever you like. Mushrooms waiting in the boxes come to you, and fruit, machines and the dehydrator stay. Cave swap price makes it cost gold, if you want to earn it.
- New: Chain break (Tools & Reach > Destruction). Breaking a rock or ore node with your pickaxe also breaks the rocks connected to it. Normal drops, XP and ladders. You set how it behaves:
  - Rocks per swing: 5 to 100 (default 40).
  - Chain break range: 1 to 20 tiles from the rock you hit, or no limit (default).
  - Chain break hits: Everything (default), Ore and gems, or Same kind.
  - Energy per rock: Free (default, the chain takes one swing's energy), 25%, 50%, 75% or 100% of a swing for each extra rock.
- New: controls for Chain chop, on the same page. Trees per chop (5 to 100, default 40), Chain chop range (2 to 20 tiles, or no limit) and Chain chop clears stumps (on by default).
- New: Targeted Bait boost (Fishing > Bite & minigame): Off, +25%, +50%, +75% or Always. It's how often another fish is swapped for the one the bait was made from. On Always that fish bites every time, as long as it can be caught there right now.
- New: Giant crop quality (Farm > Crops). What giant crops drop can come out silver, gold or iridium, rolled piece by piece like Better quality.
- New: Trash can info on hover (Info & View > Look closer): Off, Contents and odds, Contents only or Odds only. Point at a town trash can to see what's inside today and the odds of a find with today's luck. Looking doesn't search it.

## Fixed
- Fixed: Chain chop left the stumps behind. Every tree it fells, and the one you chop, now has its stump cleared as soon as it lands, with the normal wood, sap, seeds and XP. Stumps that were already there and tapped trees are left alone.

# G-Core 1.8.0 (from Nexus comments)

Tested in game on the test save with Better Inventory 1.0.3, single player. Not tested: co-op, the energy cost of the fishing rod, the Start over button, controller.

## Fixed
- Fixed: the buttons beside the game menu, the stash button and the backpack row arrows no longer cover tooltips or other mods' controls. They're drawn under them now, and a click another mod already used is left alone.
- Fixed: the backpack row arrows hide when Extra backpack rows is off. They only stay while items still sit in rows G-Core added, so nothing gets stranded. Rows added by another mod are left to that mod.
- Fixed: turning Sell price (or another item note) off now works right away. Items you had already pointed at that day kept showing the old note.
- Fixed: settings going back to default after an update that replaces the mod folder. G-Core now keeps a copy outside the folder and puts it back at the next start. The first update to this version can't bring back settings that were already lost.
- Fixed: the item notes card covering the item's tooltip.

## New
- **Card position** (Info & View > Item notes): which side of the tooltip the notes card goes on, or a screen corner. It avoids tooltips wherever you put it.
- **Change fruit trees** (Farm > Fruit trees & cave): one switch for all of G-Core's fruit tree rows. Off, G-Core leaves fruit trees to the game and your other mods.
- **Plant fruit trees anywhere** (Farm > Fruit trees & cave): indoors, town, beach, desert. Host only.
- **Fruit trees need no clear space** (Farm > Fruit trees & cave): rocks, objects or crops around a sapling no longer stop it. Host only.
- **Giant crop chance** (Farm) can now be set to Never.
- **Tool energy cost** (Tools & Reach > Convenience): from free to x10.
- **Skull Cavern warrior** (Mines > Floor jump): Sir Shallot, an Onionling warrior, stands by the Skull Cavern's door, with his own drawings, portraits, sounds and lines. Open the door and reach floor 10, then talk to him: he opens a floor book with every tenth floor, 300 floors to a page, and sends you down with a spell. Each tenth floor you reach becomes a stop. Before that he just teases you. He leaves while an event plays. Off by default.
- **Keep settings when updating** and **All settings: Start over** (Settings > Reset).

# Shipped in 1.7.0 but missing from its changelog

## New
- **Modded weather now** (Time > Weather & luck, under Rain dance): with Weather Wonders, or any weather pack built on Cloudy Skies, installed, start its weathers right now: heat wave, mist, blizzard, hailstorm, deluge, blood moon, blue moon and the rest. Rainy ones water your crops. Moon weathers show from the evening; blood moon monsters only come when it's picked as tomorrow's weather. The row only shows when such a pack is installed. Host only.

# G-Core 1.6.1 (from Nexus feedback)

## Fixed
- Fixed: "Map fades" set to Fast or Very fast left the screen black after changing maps.
- Fixed: Auto collect only takes animal products now (eggs, milk, wool, truffles...), never crops, fruit or forage lying on the farm.
- Fixed: the Calendar and board buttons beside the game menu no longer cover it. They hide while a mod's settings page or a pop-up is open, and when there's no room beside the menu.

## New
- Favourites: drag a shortcut along the favourites strip to change the order (a plain click still opens it).
- Auto pet and Auto collect produce are now two separate switches (Animals > Herd). If you had "Auto pet & collect" on, both stay on.
- Animal chest (Animals > Herd): mark a chest for animal produce, so crops keep going to the harvest chest. Handy on two-map farms like SVE's Frontier Farm.
- Auto feed (Animals > Herd): each morning empty troughs in coops and barns get hay from your silos.
- Silo capacity (Animals > Herd): each silo holds up to 10 times more hay.

# Next G-Core update: changes so far

Kept by the fixes session. Copy into CHANGELOG.md when the update ships. Nothing below has been tested in the game yet.

## New
- **Water reflections** (Info > Camera & view; Soft by default, or Clear or Off): you, villagers, pets, horses, farm animals and monsters show upside down in lakes, rivers, the sea and rain puddles, rippling with the water. Made by G-Core itself (idea from Dynamic Reflections, none of its files).
- **Rain puddles** (Info > Camera & view, on by default): when it rains, puddles gather on dirt and stone paths in every outdoor place, modded ones too. Each has its own shape and size, from little splashes to big puddles over a few tiles, and they grow through the first hours of rain and dry up by late morning the next day. They take the sky's colour (blue by day, warm at dusk, dark at night, white in a lightning flash), raindrops ring them with ripples, walking through one sends out rings, and running splashes droplets.
- **Cut down any bush** (Farm > Bushes, off by default): the axe, even the basic one, cuts down any bush anywhere. Small bushes drop 2 wood, medium 4, large 8, with foraging XP. Golden walnut bushes are left alone. **Cut bushes grow back** (default 3 days, or Never): bushes cut away from your farm grow back in the same spot; ones on the farm stay gone. (Idea from Destroyable Bushes.)
- **Stash button in the inventory** (Tools > Chests, on by default): a button under the inventory's sort button puts backpack items into nearby chests that already hold them, the same as the stash key. (Idea from Convenient Inventory.)
- **Mail & phone (new tab):** a post system with letters you open from the mailbox, items attached.
  - **Delivered by mail** (each on by default): Clint mails your upgraded tool the morning it's done; the lost and found box is mailed to you; finished quests' gold comes in a letter from Lewis.
  - **Send by mail:** mail a gift to any villager you've met (counts like handing it over, with their usual gift limits, and they write back the next morning); mail things to sell to a shop that buys them (paid by letter the next day); mail geodes to Clint (25g each, the contents come back the next day). You pack a parcel box, and only things that fit are allowed in.
  - **Letter paper:** each sender writes on their own simple paper, a soft colour with a small mark in the corner (Clint, Lewis, the shops, the Adventurer's Guild, Willy, villagers, lost and found, the post office); modded people and shops share one design. Can be switched off.
  - **Phone:** two new numbers. "Order from a shop" lists every shop, modded ones too, grouped by kind; the shopkeeper answers with their portrait, the shop opens, and what you buy comes by mail the next morning (or right away, a setting). "Post office" opens this tab. **Pocket phone** key (LeftAlt + P) opens the phone anywhere.
  - **One minecart network:** every minecart goes to every minecart stop, the game's and each expansion's own lines (SVE, Ridgeside, East Scarp...). Each stop opens as its own mod says, or "Every stop open" opens them all. Buses, trains and boats keep their own stations; "Mix in trains, buses and boats" (off) joins them with Central Station.
  - **Ticket board:** minecarts and Central Station's bus, train and boat ticket machines show their stops as a board of cards, each with a picture of where it goes, prices under the names.
- **Comfort switches** (all off by default, each with its own icon):
  - **Farm page > Farm care:** lightning spares the farm (rods still charge), no new debris on the farm, wild trees don't spread seeds, tilled soil never decays, sprinklers water sand too (Beach farm and modded farms), animal doors kept clear every morning, grass grows back from grazing, grass spreading (Normal, More, Lots).
  - **Player page > Comfort:** keep items and gold when you faint or pass out at 2am, faster animations (eating, drinking, fishing casts), faster tool charging (2x, 3x, instant), instant dialogue text, shorter map fades.
  - **Info page > Sounds:** mute seagulls, crows, dogs, cats or chickens.
  - **Fishing:** legendary fish can be caught again. **Shops:** self serve (buy at the counter while the keeper is away, opening hours still apply). **Movement:** click the game's own map (M) to travel, modded areas too.
  - **Events > Festivals:** leave the festival now. **World > This map:** reset this map's natural features (asks first), for maps that an update changed mid-save.
  - **Hearts never go down** now also keeps the friendship of your pets and farm animals (your spouse was already covered).
- **Arcade cheats** (Specials > Arcade cheats, all off by default): for the saloon's Journey of the Prairie King and Junimo Kart. Press the G-Core key (F7) while playing for a cheat panel; the game pauses while it's open.
  - **Prairie King:** can't die, best gear (boots, gun, ammo and spread pistol), one-shot kills (bosses too), freeze enemies, power-ups always on (rapid fire, then spread, then speed). Panel buttons: +50 coins, +3 lives, nuke, zombie mode, skip wave.
  - **Junimo Kart:** never crash (ride through obstacles; a fall puts you back at the checkpoint without losing a life, endless mode too), higher jumps. Panel buttons: +3 lives, finish this level.
  - **Game speed** for both: 50% to 150%.
- **Living world** (Info > Living world): the outdoors moves.
  - **Wind** (Gentle by default; Off, Calm, Gentle, Breezy, Windy or Stormy; works on its own with the other effects off): gusts sweep across the screen and sway grass, crops, bushes and trees as they pass, with a soft leaf rustle near you. Stronger in autumn and on windy, rainy or stormy days; calm indoors, in the desert and in the mines.
  - **Season effects:** autumn leaves fall from the trees and drift on the wind; spring blows pink petals and fresh leaves; summer has yellow petals, pollen and dandelion fluff; winter has light snow motes on dry days. They land, lie for a moment and fade, and dim at dusk.
  - **Fallen leaves:** in autumn, leaves lie scattered over the ground, paths and farm building roofs, thicker under trees and as the month goes on (a few in late summer, petals in spring). Falling leaves land and stay, gusts push them along, and walking through them kicks them aside.
  - **Sun rays:** on clear mornings and late afternoons, soft beams of light slant across the outdoors, warm in summer and amber in autumn.
  - **Fireflies:** on dry summer nights they wander and glow near the trees.
  - **Fruit falls:** a strong gust can shake one ripe fruit off a fruit tree to the ground, at most once per tree a day.
- **New icons** for the Mail & phone tab and its rows, and 16 destination pictures for the ticket board; icons for the Living world rows.
- **New icons** for the Events tab and every row on it, the stash button, the bush rows, water reflections and the backpack rows.

- **Events (new tab):** everything about cutscenes in one place (ideas from Event Repeater and Event Lookup, built on the game's own event data, so modded events are included).
  - **While an event plays:** skip any event, even ones the game won't let you skip (Left Alt + S), stop a frozen event and go home to bed (Left Ctrl + S; it can happen again), and show each event's ID when it starts. Both keys can be changed in the key settings.
  - **Heart events:** pick a villager to list their heart events: the hearts needed, where it happens, seen or not, and every condition in plain words with whether you meet it.
  - **Ready now:** unseen events you've unlocked, with what's still needed at the moment (the hour, who's around, the weather...).
  - Every event row can **Watch** it right now from anywhere, **Forget** it so it happens again, **Mark seen**, or **Repeat** it every day. Watch again replays the last event you saw.
  - **Find:** search events by ID, place or villager; find mail to send now or tomorrow, forget or mark received; forget or add dialogue replies; find quests to add or complete.

- **Extra backpack rows (Items page):** up to three more rows past the game's 36 slots (48, 60 and 72).
  - **Sold at Pierre's** (the default): once you own the Deluxe Pack, click the pack spot on Pierre's counter like before. He sells the Big Pack (25,000g), then the Huge Pack (60,000g), then the Iridium Pack (120,000g), each shown on the counter in its own colour.
  - **Unlocked**: all 72 slots right away. **Off**: nothing new is sold (rows you already have stay).
  - Small up/down arrows beside your backpack (inventory, crafting, chests and shops) scroll the rows under the toolbar; the toolbar row stays put. The game's own Tab still cycles the toolbar through every row.

- **Lookup (Info page):** point at almost anything and press **L** (change it in Settings > Power keys). A window opens with everything worth knowing:
  - **Items:** sell price at each quality, energy and health, how the seed grows, where and when a fish bites, what recipes it's made from and used in, which machines it goes into or comes out of, who loves, likes, dislikes and hates it as a gift, the museum, shipping and bundles, and how many you have in your backpack and chests.
  - **Villagers:** birthday, hearts and points to the next heart, talked and gifts today, where they are now, and every loved and liked gift (the ones you're carrying are green).
  - **Farm animals and pets:** age, hearts, mood, petted and fed today, produce and sell price.
  - **Monsters:** health, damage, defense, XP, drops with their chances, and how many you've slain.
  - **Crops, trees, bushes and machines:** growth and days left, seasons, harvest, seed, what a machine is making and when it's ready.
  - Works in the world, on the toolbar, in the inventory, chests and shops. Click any item or villager in the window to look it up too; Back (or right-click) returns.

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
- **Favourites: Edit order** (Favourites page): an Edit order button at the top of the page. In Edit mode you drag the rows themselves into a new order, every favourite and not only the few that fit in the strip; the list scrolls while you hold a row near its edge. Click a row to pick it up and click where it should go, or with a controller press A, move it with the d-pad or stick and press A again (B puts it back). Done saves the order. This replaces 1.6.1's dragging along the favourites strip, which only reached the chips that fit on screen. Suggested by ravenlovespasta.
- **Reset map features is now a full section** (Tools & Reach > Reset map features), in place of the single "Reset this map's natural features" button. Tick what to touch: grown trees, saplings, bushes, grass, weeds, stones, twigs, forage, stumps, large logs, boulders, and (clear only) paths and floors, fences and gates, crops and tilled soil. Then press **Reset** (take them away and let the map place its own again), **Clear** (only take them away) or **Fill gaps** (the map places its own where the ground is free). Choose this map or every outdoor map; "Leave the farm alone" (on by default) keeps the farm safe. Nothing is ever placed over buildings, furniture, objects or paths. Host only, asks first.
- **Hover notes master switch** (Info > Look closer, on by default): one switch hides every hover note at once, the crop, machine, tree and bush tooltips with their prices and the whole item notes card. The rows under it go grey while it's off and keep their own settings for when it comes back on.
- **New icons:** Machine products, the item notes' Sell price and Hover notes have their own icons, and Machine info on hover and Every machine finishes instantly no longer share the keg.
- **Machine products in item notes** (Info > Item notes, off by default): point at an item to see what each machine would make from it and what that sells for, best first, with your professions counted: Keg, Preserves Jar, Dehydrator, Fish Smoker, Cheese Press, Furnace and modded machines too, read from the game's own machine rules. Machines that need several at once say how many. Off while UI Info Suite 2 is installed, since it has its own. Suggested by ravenlovespasta.
- **gcore_warpcheck** (SMAPI console): checks the teleport arrival tile of every location, modded ones included, and lists any that aren't solid, walkable ground.

## Fixed
- The Favourites page no longer shows the favourites strip above its own list of the same favourites. Every other page still has the strip.
- Classic look: a short note row near the bottom of the list could show up early, in the gap left by a row that didn't fit, so some rows looked missing. The list now stops at the first row that doesn't fit.
- **Tool cheats and helper mods:** One-hit destroy, Chain chop and Ignore tool level now only work on tools you're holding. A helper mod's own axe or pickaxe (the Onionlings mod's crew uses its own tools) no longer gets them, so one crew swing with Chain chop on can't fell a whole grove. G-Core's built-in crew still follows its "Crew uses my tool cheats" setting.
- **Item notes card** near the left screen edge with the toolbar at the top no longer covers the game's own tooltip; it moves to the bottom of the screen when there's no room beside it.
- **Arcade cheats and "Reset this map's natural features" were not shown anywhere.** The arcade rows now sit under Info & View > Arcade cheats, and the reset button under Tools & Reach > Convenience.
- **Extra backpack arrows:** clicking in the world where the arrows had been no longer gets swallowed or shuffles your inventory rows after the menu is closed.
- **Keep items and gold on death:** your gold now always comes back, even if another mod makes the rescue event fail.
- **Map click travel** is ignored during events and festivals (it could leave the event running with nobody in it).
- **Map fades** can no longer push the screen fade outside its range.
- **Fallen leaves** no longer look up tiles outside the map edge.
- **Keep animal doors clear** now only works on the farm and leaves grown trees, saplings you planted and giant crops alone (it clears stones, twigs, weeds, stumps, logs, boulders and new tree sprouts).
- **Sprinklers water sand too** now only takes over on tiles the map marks as no-sprinkler; everywhere else the game (and other sprinkler mods) water as usual.
- **Junimo Kart higher jumps** no longer touches the jump height while the switch is off, and gives the game's own value back when you turn it off.
- **Living world** effects are cleared when you return to the title screen, so nothing from one save drifts into the next; fireflies are fewer and softer.
- The comfort switches can no longer stop the rest of the Specials features if one of them fails.
- The reset-map messages are now translatable.
- **Legendary fish** row renamed to "Legendary fish: no catch limit" so it doesn't read like the "Any fish, any time" row.
- **Bomb blast area** and **Mark dry soil** (Info & View > Camera & view) were missing from the menu; they show now.
- **Mail parcels:** if a parcel's letter can't be shown, its items and gold are handed to you directly instead of being lost.
- **Cut bushes grow back:** setting it to Never no longer forgets the bushes you've cut; they grow back once you turn it on again. The basic axe always gets its real level back after cutting a bush.
- **A broken config.json** no longer stops G-Core loading: it starts with default settings, tells you in the SMAPI log, and leaves your file alone so you can fix it.
- **No-clip** is off during cutscenes and can no longer take you past the edge of the map.
- **Multiplayer:** wind sway no longer sends tree shake directions from every player, and only the host can set tomorrow's weather with gcore_weather.
- **Clearer row notes:** Extra backpack rows (empty slots 37+ before removing G-Core), Instant dialogue text (how it differs from the game's Dialogue Typing option), Hearts never go down (animals and pets get losses back overnight), Unlock every elevator floor (can't be undone), Freeze time (festivals and the 2am pass-out), Grass spreading and Cut bushes grow back (host's setting counts in multiplayer).
- **"Reset this map's natural features"** confirmation no longer opens half off the left edge of the screen; its text now wraps.
- **Book theme on big screens:** the book grows wider (up to 1840 px), staying clear of the clock and energy bars, so labels and buttons read in full instead of being cut to a few letters. Slider values ("Normal", "Off") have room too. On narrow screens it falls back to one page of rows sooner.
- **Shortened notes** (one-line hints under a heading) show the whole text when you point at them.
- "Back to Stardew G-Core after shopping" is now "Back to G-Core after shopping", so it fits.
- **Dusk light** for drifting things now uses the real clock minutes (it misjudged half-hour times).
- **Plant in any season** only applies for the host in multiplayer (a farmhand's out-of-season seeds died overnight).
- **Config safety:** a hand-edited config.json can no longer freeze the game with huge values for move speed, magnet, hoe and watering-can area, scythe sweep, long reach, auras or crit power. They are held to the slider ranges.
- **Shops opened from the Shops page now show their shopkeeper's portrait and greeting.** The game looked for the shopkeeper where you were standing, found nobody and opened the shop with no owner. Now the shop's own owner is used: villagers, custom shopkeeper portraits (SVE's Joja and vendors, Aquarium, East Scarp) and shops named after their keeper (RSV's Jeric, Lola, Malaya...). The Shops page rows show those portraits too. (The game hides shop portraits when the window is too narrow.)
- **Show fish swimming:** the fish now move exactly like the ones in fish tanks: their own idle and dart animations, the tank's darts and long glides, and the body bending with the tail swishing (eels wave along the whole body, squid push and sink). They also face the way they swim; before, they slid around stiffly and some swam backwards.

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

## Fruit trees & cave (Farm page, new section)
- Fruit a tree can hold: 1 to 12 (normal 3). Every fruit shows on the branches.
- New fruit each day: up to 12 per tree every morning.
- Fruit in every season: mature trees fruit all year, winter included.
- Sapling growth speed: up to x28, so saplings are ready the next day.
- Extra cave fruit each day: up to +30 items on the fruit bat cave floor.
- What the cave spawns: wild fruit, every fruit (modded too), fruit and mushrooms, or any forage.
- Fruit in the mushroom cave too: the mushroom cave also gets fruit.
- All of this works on modded fruit trees and modded fruit too.

## Fish in the water (Fishing page, new section)
- Show fish swimming (off by default): the fish you could catch right now swim under the water surface, across the whole lake, river or sea.
  - Each spot shows what really bites there now, using the game's own catch roll (season, time, weather, depth and fishing level).
  - Fish use their animated fish-tank sprites; modded fish with tank sprites show too.
  - They drift, then dart, then rest, at random sizes, and fade in and out.
- How many fish: 5% to 50% of the water tiles (default 20%).
- The Fish finder and Show fish swimming point to each other.
- Glow: rare fish (legendary, or difficulty 80 and up) shine gold through the water, with a sparkle. Optionally, fish you've never caught shine violet.

## Every feature can be switched off (second audit)
- "Turn everything off" now really turns everything off, including the Info & View helpers that start on (tree info, item notes, icon row, XP bar, animal markers and more). Loading an old preset no longer turns those back on.
- Junimo crew: switching a chore off stops jobs already in progress. New "Crew uses my tool cheats" (off by default): your One-hit destroy, Chain chop and Ignore tool level no longer work for the crew's swings unless you turn it on.
- Auto gates: switching it off closes the gates it had opened, so animals stay in.
- Railroad: the early unlock now has "Close again" (before the game opens it in Summer).
- Weather: new "Use my weather plan" switch; off, the game decides every day again and your plan is kept.
- Title screen: new "Settings button on title screen" switch (G-Core Settings page and Generic Mod Config Menu). Turning "Skip the intro" off now really brings the intro back.
- Golden touch at Off no longer does any work on harvests and pickups.
- The icon row can't be clicked while the HUD is hidden or during events.
- Infested floor: a jump that never arrived no longer leaves a later floor infested.
- Fruit trees & cave: "Extra cave fruit each day" now works with either cave (the separate mushroom-cave row is gone, and so is its hidden +3). "Fruit in every season" is greyed out while Plant in any season is on, since that already covers fruit trees. Renamed "Sapling growth speed" to "Fruit sapling growth". "New fruit each day" shows when the fruit-a-tree-can-hold limit caps it.
- Removed leftover code of rows dropped in the first audit (Skull Cavern and Sewers unlocks, second villager picker).

## Tidier menu (layout audit)
- New tab order. Top: Player, Movement, Teleport, Tools & Reach, Combat, Time & Weather. Side: Monsters, Mines, Farm, Animals, Fishing, Villagers, Items, Machines, Cooking, Bundles.
- Villagers has a heart-friend icon instead of the gift.
- Rows moved to where you'd look first:
  - Monster pull and Peaceful mines: Monsters > Spawning.
  - Range overlay, monster health bars and bigger damage numbers: Info & View > Camera & view.
  - Fruit tree quality: Farm > Fruit trees & cave.
  - Scarecrow aura: Farm > Crops.
  - Instant tool upgrades: Tools & Reach > Convenience.
  - Shockwave and Blast now: Combat > Damage.
  - Lucky day: Time & Weather > Weather & luck.
- Fewer, clearer sections:
  - Fishing has 4 sections: Auto fishing, Bite & minigame, Catches & treasure, Fish finder & view.
  - Farm's Crops section is split into Growth and Crops.
  - Items has one "Supplies & geodes" section.
  - On the Villagers tab, the per-villager list is now called "Per villager".
  - One-row sections are gone.
- The Teleport tab notes that unlocking places is on Progress > Unlocks.
- Renamed: "Show ranges" is now "Range overlay", and "Auto-pet & collect" is now "Auto pet & collect".

## Note for the Nexus page (with this upload)
- **Key changes:** the Shockwave key is now **V** for new installs (it was G). G is G Squad's orders key. If you already have G-Core, your saved key stays: change it in the F7 menu or in Generic Mod Config Menu.
- **Tip for Downhill Project users:** Downhill's reset key (F8) is the same as G Squad's menu key. Set Downhill's reset key to F9 in Generic Mod Config Menu.
- **Mod settings (SVE, Ridgeside Village, East Scarp, Weather Wonders, Tractor Mod, Automate, Adventurer's Guild Expanded, Distant Lands: Witch Swamp, Stardew Aquarium), how it works:**
  - G-Core doesn't change or ship any files of these mods. For each one you have installed, the title screen's **Settings** button gets its own entry, with its settings on small pages with icons.
  - A change is saved where that mod keeps it, exactly as Generic Mod Config Menu does it: SVE, East Scarp, Weather Wonders, Adventurer's Guild Expanded, the Witch Swamp and Stardew Aquarium through Content Patcher (into their own `config.json`); Ridgeside Village, Tractor Mod and Automate into their own config, and Tractor Mod and Automate then apply it with their own "settings changed" step. So GMCM and G-Core can be used side by side and always show the same values.
  - Needs: just the expansion itself. GMCM is optional.
  - Best changed on the title screen, before you load a save (Weather Wonders asks for this too). "SVE bundles" and "Hard SVE bundles" only count on a new save, which is SVE's own rule.
  - Not on G-Core's pages: East Scarp's spouse patio exit (a typed-in value), and Tractor Mod's and Automate's keys, garage materials list, and per-chest and per-machine options; use GMCM for those.
  - If an expansion update adds new settings, they show up in GMCM first and come to G-Core's pages with a G-Core update.
  - If an update ever stops G-Core from reaching an expansion's settings, that entry is hidden, the SMAPI log says why, and GMCM still works.

## Expansion settings in G-Core
- The title screen's Settings button now has an entry for each of these you have installed, with plain names, short hints and their own icons:
  - **Stardew Valley Expanded**: all 32 settings on 5 pages (Look, Kitchens & portraits, Map, Challenge, Other).
  - **Ridgeside Village**: all 16 settings on 3 pages (Story & people, Cable car & map, Odd jobs).
  - **East Scarp**: every setting but the spouse patio exit, as 36 switches on 5 pages (Farm & map, Crops & farm cave, Villagers, Friends, Romance). The friend and romance lists are simple on/off switches per character.
  - **Weather Wonders**: all 44 settings on 6 pages (Rain, Storms, Heat & mist, Blood moon, Blue & harvest moon, Look & sound).
  - **Tractor Mod**: 65 settings on 8 pages (Tractor, Garage & sound, Tools it uses, Axe: trees, Axe & hoe, Pickaxe, Scythe: harvest, Scythe & weapons).
  - **Automate**: 9 settings on 2 pages (Automation, Junimo huts).
  - **Adventurer's Guild Expanded**: 8 settings on 2 pages (General, Monster basement).
  - **Distant Lands: Witch Swamp**: 6 settings on one page.
  - **Stardew Aquarium**: its 2 settings on one page (fish animation, portraits). A mod with a single page now opens its settings straight away.
- Changes are saved the same way Generic Mod Config Menu saves them, so GMCM isn't needed for these.
- Settings have their own icons: every weather type, moon, music and sound row, tractor tool, Junimo hut item and expansion feature gets a picture that matches it (45 new icons).
