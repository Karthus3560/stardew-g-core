# G-Core next update: in-game test checklist

Everything below is built and installed in your Mods folder, but none of it has been tried in the game. Open the menu with F7. Tick each item when it works, or note what went wrong next to it.

Most items need only G-Core. The teleport checks also need **Stardew Valley Expanded** and **Stardew Aquarium**.

---

## 1. Teleport no longer lands out of bounds (the bug fix)

**Needs:** Stardew Valley Expanded and Stardew Aquarium.
**Where:** Teleport page, location tiles (Book look) or list (Classic look).

For each place below: double-click it (or click it, then press "Teleport here").
**Should happen:** you land on walkable floor inside the map, never in the black void or inside a wall, and you can walk away without no-clip.

- [ ] Andy's House
- [ ] Aquarium Pufferchick Room
- [ ] Atlantis
- [ ] Crimson Badlands
- [ ] Stardew Aquarium Sewer
- [ ] Stardew Aquarium Swamp
- [ ] Stardew Valley Museum & Library
- [ ] One vanilla indoor place (Pierre's) and one vanilla outdoor place (Beach): they should land where they did before.

If one still lands badly, note the place and roughly where you appeared.

## 2. Find villager

**Where:** Villagers page > Find & control, the "Find villager" row above the Villager picker.

- [ ] Click the box and type part of a name (e.g. "abi"). **Should happen:** the Villager row below switches to Abigail, and the label shows "1 match" or "1 of N".
- [ ] Type a modded villager's name (an SVE one). **Should happen:** they're found too.
- [ ] Type something that matches several people (e.g. "a") and press Tab a few times. **Should happen:** it cycles through the matches.
- [ ] Press Enter. **Should happen:** the menu closes and you're teleported next to them.
- [ ] Shift+Enter (as host). **Should happen:** they're brought next to you instead.
- [ ] While typing, press E and F7. **Should happen:** the letters go into the box and the menu stays open. Esc, or clicking elsewhere, stops typing.
- [ ] With a controller (if you use one): clicking the box opens the on-screen keyboard.

## 3. No energy for wasted swings

**Where:** Tools & Reach page > Convenience. Turn it on and watch your energy bar.

- [ ] Hit empty ground with the pickaxe or axe. **Should happen:** no energy used.
- [ ] Water soil that's already wet. **Should happen:** no energy used.
- [ ] Hit a stone, a tree or dry soil. **Should happen:** energy is used as normal.

## 4. Auto gates

**Where:** Farm page > Buildings.

- [ ] Walk up to a closed gate. **Should happen:** it opens before you reach it.
- [ ] Walk through and two tiles past it. **Should happen:** it closes behind you.
- [ ] Stop with an animal standing in the gateway. **Should happen:** it stays open until the gateway is clear.
- [ ] Ride a horse through a gate.

## 5. Auto animal doors (host only)

**Where:** Animals page > Herd.

- [ ] Sleep and start a new day. **Should happen:** every coop and barn animal door is open in the morning.
- [ ] Wait until after 6pm. **Should happen:** each door closes once all its animals are inside.
- [ ] Leave an animal outside (fenced off) until midnight. **Should happen:** it's warped home and the door closes.

## 6. Fishing: catch meter speed

**Where:** Fishing page > Catching, "Catch meter fill speed" and "Catch meter drain speed". Make sure Auto-reel and Instant catch are off.

- [ ] Set fill speed to 200%. **Should happen:** the meter fills about twice as fast.
- [ ] Set drain speed to "Never drains". **Should happen:** the meter doesn't go down when the fish leaves the bar.
- [ ] Put both back to Normal. **Should happen:** the minigame behaves like the base game.

## 7. Fishing: quality by rod

**Where:** Fishing page > Catches & treasure, "Fish quality" set to "Better with better rods".

- [ ] Catch about 10 fish with a fiberglass or better rod. **Should happen:** a few more silver or gold fish than usual. It's a chance, so it won't be every catch.
- [ ] Back on Normal. **Should happen:** quality works the way it always has.

## 8. Fishing: refill bait and tackle

**Where:** Fishing page > Catches & treasure, "Refill bait and tackle".

- [ ] Fish until your rod's bait runs out, with more of the same bait in your backpack. **Should happen:** a new stack goes on and a message says so.
- [ ] Use up the tackle, with another of the same kind in your backpack. **Should happen:** it's replaced when it breaks.

## 9. Queen of Sauce and Traveling Cart reminders

**Where:** Info & View page > Daily notes.

- [ ] Start a Sunday. **Should happen:** a "new recipe on TV" message, and a Traveling Cart message.
- [ ] Start a Wednesday. **Should happen:** a "rerun" message.
- [ ] Start a Friday. **Should happen:** a Traveling Cart message.

## 10. Move a waypoint

**Where:** Teleport page > Waypoints.

- [ ] Save a waypoint, walk somewhere else, press "Move here". **Should happen:** "Go" now takes you to the new spot, and the name updates. A name you typed yourself (in config.json) is kept.

## 11. Seed burst shape

**Where:** Tools & Reach page > Area tools. Set Seed burst to 5x5, and Seed burst shape to Auto.

- [ ] Plant green bean or hops seeds at the start of a tilled row. **Should happen:** they fill the row in a line, away from you, stopping at the first gap.
- [ ] Plant parsnip seeds. **Should happen:** a 5x5 square as before.
- [ ] Try shape Line with parsnips, and shape Square with beans.

## 12. Grow everything: bushes and pots

**Where:** Farm page > Crops, "Grow now". Needs Cornucopia (or another Custom Bush pack) for the modded-bush check.

- [ ] A young tea bush. **Should happen:** it's grown up; on days 22-28 it has leaves to pick.
- [ ] A crop and a tea sapling in garden pots. **Should happen:** both grow.
- [ ] A Cornucopia bush, in the ground and in its planter. **Should happen:** it's grown and in bloom when in season.
- [ ] A wild salmonberry bush. **Should happen:** it's left as it was.

## 13. Tree and bush info on hover

**Where:** Info & View page > Look closer (on by default).

- [ ] Point at a wild tree's base. **Should happen:** its stage, and fertilized / tapped / seed if they apply.
- [ ] Point at a fruit tree. **Should happen:** days to mature, or fruit quality with days to the next step, plus fruit count or season.
- [ ] Point at a tea bush and a Cornucopia bush, in the ground and in a pot. **Should happen:** days to mature or "Ready to pick".
- [ ] Point at a wild berry bush. **Should happen:** no tooltip.

## 14. Sell prices on hover

**Where:** Info & View page > Look closer (on by default).

- [ ] Point at a crop, a fruit tree and a working keg. **Should happen:** the tooltip has a "Sells for ..." line.
- [ ] With CJB Show Item Sell Price or UI Info Suite installed. **Should happen:** no doubled boxes; G-Core's line sits only inside its own tooltip.

## 15. Grow: switches by type

**Where:** Farm page > Crops, the "Grow:" switches under Grow everything.

- [ ] Turn off Grow: crops and Grow: bushes and planters, keep Grow: fruit trees on, press "Grow now". **Should happen:** only fruit trees grow; crops and tea bushes stay as they were.
- [ ] Turn only Grow: crops on. **Should happen:** only crops grow (in pots too).
- [ ] With Grow: crops off, stand in the growth aura (Tools & Reach page). **Should happen:** crops don't grow from it.

## 16. Fruit tree quality

**Where:** Farm page > Crops, "Fruit tree quality" (next to Better quality). Set it to "Strong".

- [ ] Sleep a few nights next to a young mature fruit tree (normal quality fruit by age). **Should happen:** some of the new fruit comes out silver or gold, not all of it.
- [ ] Set it back to Off. **Should happen:** fruit quality follows the tree's age only.

## 17. Arrival spot per place

**Where:** Teleport page > Locations, the "Arrival in ..." row at the top.

- [ ] Stand somewhere in Pierre's, press Use my spot, leave, then teleport to Pierre's. **Should happen:** you arrive on that exact tile.
- [ ] Press Reset while in Pierre's. **Should happen:** teleports go back to the normal door spot.

## 18. Teleport self-check (SMAPI console)

**Needs:** a loaded save; SVE (and Stardew Aquarium once installed) for a useful test.

- [ ] Type `gcore_warpcheck` in the SMAPI console window. **Should happen:** a line like "Teleport check: 180 places fine, 0 with your own arrival spot, 2 that need a look", then a list of the places that need a look. Send me that list.

## 19. Expansion names and villagers

**Needs:** Ridgeside Village and East Scarp installed.

- [ ] Open Teleport > Locations and scroll through. **Should happen:** every name reads as plain words; no "Custom_", underscores, dots or "WarpRoom" entries.
- [ ] Look for "Scarp Inn". **Should happen:** two entries, "Scarp Inn (Bath)" and "Scarp Inn (Village)".
- [ ] In Find villager, type "Marlon". **Should happen:** "Marlon" and "Marlon Fay" (SVE's), never two plain "Marlon"s.
- [ ] With the birthday reminder on, sleep into Fall 7. **Should happen:** one message, "Birthdays today: Morgan, Rosa and Michael!".

## 20. Weather from Weather Wonders

**Needs:** Weather Wonders installed (it brings Cloudy Skies).

- [ ] Open Time > Weather and cycle Tomorrow's weather. **Should happen:** after Green rain come Acid Rain, Blizzard, Blood Moon ... Rain-Snow Mix, each name once (no extra "Sunny").
- [ ] Pick Mist and sleep. **Should happen:** the next morning is misty, and the clock's weather icon is the grey mist one.
- [ ] Plan Heatwave three days ahead and sleep through. **Should happen:** that day is a heatwave (the plan isn't dropped overnight).
- [ ] Without Weather Wonders. **Should happen:** only the game's six weathers, and no error in the log.

## 21. Icons under the clock

- [ ] Leave a tool with Clint (with Instant tool upgrades off). **Should happen:** its icon appears under the clock; pointing at it says the days left; on pickup day it gets a gold !.
- [ ] Order a building or house upgrade from Robin. **Should happen:** Robin's face, "N days left".
- [ ] Spring 15 (or Fall 8). **Should happen:** a berry icon; clicking it lists the places with the most bushes.
- [ ] After Willy's boat is fixed, on a day before island rain. **Should happen:** the island icon; nothing on sunny days.
- [ ] On a villager's birthday. **Should happen:** their face; it goes away after you give them a gift; clicking it lists loved gifts you carry.
- [ ] With the luck badge on. **Should happen:** the row sits under the badge, not on top of it.
- [ ] Click an icon. **Should happen:** your tool doesn't swing.
- [ ] During a cutscene or with the HUD hidden. **Should happen:** no icons.

## 22. Experience bar

- [ ] Break a rock. **Should happen:** "+N Mining" rises over your head, and a Mining bar appears bottom-left, then fades after about 6 seconds.
- [ ] Point at the bar. **Should happen:** "Mining level 5: 4,200 / 4,800 XP (600 to go)", and the bar stays while you point at it.
- [ ] Gain enough XP to level up. **Should happen:** a "Mining level 6!" banner with a sound, and a message that it takes effect after you sleep.
- [ ] Turn on Keep the bar on screen. **Should happen:** the bar stays, showing the skill you used last.
- [ ] With all skills at 10. **Should happen:** the bar shows Mastery progress.
- [ ] With a SpaceCore skill mod (e.g. Magic). **Should happen:** its XP shows with its own icon and colour.

## 23. Cozy icons and more ranges

- [ ] Have a birthday or a house upgrade going. **Should happen:** the icons sit left of the journal "!", bigger, and don't cover the game's notes under the clock.
- [ ] Hold a sprinkler near placed ones. **Should happen:** blue tiles with drops; each tile is a clear blue framed square; tiles two would water are red with a little x; dry tilled soil gets a faint grey dot.
- [ ] Hold a bee house. **Should happen:** a pink diamond with little bees, 5 steps out.
- [ ] Hold a mushroom log. **Should happen:** a 15x15 square in coral with mushrooms.
- [ ] Hold a cherry bomb, bomb, mega bomb. **Should happen:** an orange circle that grows with each.
- [ ] Point at a placed sprinkler and hold Ctrl. **Should happen:** every sprinkler's range shows, overlaps in red.
- [ ] Point at a Junimo hut. **Should happen:** its 17x17 area in green with little spirits; other huts show faintly.
- [ ] Gain XP. **Should happen:** the bar shows the skill's own cute icon and colour.

## 24. Item notes

- [ ] Point at a stack of Parsnip Seeds in the toolbar. **Should happen:** a card left of the game's tooltip: "Sells for 10g (120g for 12)" and "Parsnip sells for 35g".
- [ ] Point at a sapling. **Should happen:** "Cherry sells for 80g, each fruit".
- [ ] Point at a mineral you haven't donated. **Should happen:** "The museum wants this".
- [ ] Point at an item you've never shipped. **Should happen:** "Never shipped (counts for the collection)".
- [ ] Open Pierre's shop and point at seeds. **Should happen:** the harvest price, no sell price.
- [ ] Open your inventory and a chest. **Should happen:** the same card above the cursor; with Bundle hints on, the bundle line too.

## 25. Social tab extras

- [ ] Open the Social tab with someone part-way to a heart. **Should happen:** their next heart is partly filled from the bottom.
- [ ] Point at someone's hearts. **Should happen:** "Name: 1,130 points. 120 more to 5 hearts."
- [ ] Give someone a gift, then open the Social tab. **Should happen:** a little gift on their portrait.
- [ ] On a villager's birthday, before gifting them. **Should happen:** a cake on their portrait; it turns into a gift once you give one.
- [ ] Scroll the list. **Should happen:** hearts and marks move with the rows.

## 26. Side buttons in the game menu

- [ ] Open the game menu. **Should happen:** a column of round buttons on the left: G-Core, Calendar, Help Wanted (and Special Orders / Mr. Qi once unlocked). No G-Core tab at the end of the tab row any more.
- [ ] Point at each. **Should happen:** its name as a tip.
- [ ] Click Calendar, then close it. **Should happen:** the calendar opens; closing it returns to the same menu tab.
- [ ] Click Help Wanted on a day with no request. **Should happen:** "Nothing is posted today", no error.
- [ ] Click Help Wanted on a day with a request. **Should happen:** you can accept it as at the board in town.
- [ ] Settings > Calendar and board buttons off. **Should happen:** only the G-Core button stays.

## 27. Animal markers

- [ ] In the morning, look at your animals. **Should happen:** a bobbing heart-hand over each one; it goes away once you pet it.
- [ ] A cow, goat or sheep with produce ready. **Should happen:** a thought bubble with the milk or wool instead of the hand; it goes away once collected.
- [ ] Chickens and pigs. **Should happen:** never a produce bubble (their eggs and truffles land on the ground).
- [ ] Your pet before petting it today. **Should happen:** the heart-hand over it.
- [ ] Pet bowl empty. **Should happen:** a little drop bobs over it; it goes away once filled.
- [ ] Turn on Skip best friends. **Should happen:** no hand over animals with full friendship.

## 28. Map marks

- [ ] Turn on Villagers on the map, talk to someone, open the map. **Should happen:** their head is grey with a little check; point at it: "Name - talked today".
- [ ] Take a Help Wanted delivery quest, open the map. **Should happen:** a bobbing gold ! over that villager; "Name - your quest".
- [ ] On a villager's birthday. **Should happen:** a cake by their head; "Name - birthday today!".
- [ ] Open the map tab. **Should happen:** the side buttons (G-Core, Calendar...) are hidden there.

## 29. Fruit trees & cave
- [x] With 8 max fruit and 5 a day, a cherry tree out of season (all year on) carries 4 fruit, and all 4 show on the tree.
- [x] With "Every fruit", the bat cave spawns modded fruit (e.g. Northern Limequat, Ridge Cherry). Mod items that only claim to be fruit are not spawned.
- [ ] Shake a tree holding more than 3 fruit: all of them drop.
- [ ] Mushroom cave with "Fruit in the mushroom cave too": fruit appears and the cave shows its "ready" mark.
- [ ] Sapling growth speed x28: a new sapling is grown the next morning.

## 30. Fish in the water
- [x] At the Mountain lake, fish swim under the surface (ripples pass over them) all over the lake, with no errors.
- [x] Fish you haven't caught glow violet, and the glow shows through the water.
- [ ] A legendary or hard fish glows gold (e.g. the Mountain lake's Legend in spring rain, using a test save).
- [ ] Farm pond, mines lava and Ginger Island: fish show and no errors.
- [ ] Turning "Show fish swimming" off removes them at once.

## 31. Everything can be switched off
- [x] Build and load: no G-Core errors, all tool patches active (finalizer on clumps and giant crops).
- [ ] Settings > Turn everything off: Info & View helpers (XP bar, icon row, item notes, animal markers) are all off.
- [ ] Load a preset saved before this version: the Info & View helpers keep their current state.
- [ ] Junimos: crew chopping trees, switch Chop trees off: they stop at once. With Chain chop on and "Crew uses my tool cheats" off, a Junimo hit fells one tree only.
- [ ] Auto gates: walk through a gate, switch off before it closes: it closes.
- [ ] Railroad unlocked early: Close again blocks the path; the next morning it stays blocked.
- [ ] Use my weather plan off: a planned day gets the game's own weather.
- [ ] Title screen: Settings button off hides it; Skip the intro off brings the intro back next launch.
- [ ] Mushroom cave with Extra cave fruit at 5: about 5 fruit appear the next morning.

## 32. Menu layout
- [x] The menu opens; the top and side tabs are in the new order, and Villagers has its new icon.
- [ ] Each moved row shows in its new section, and no section header is left empty: Monsters > Spawning, Info & View > Camera & view, Farm (Growth / Crops / Fruit trees & cave), Fishing (4 sections), Combat > Damage, Time & Weather > Weather & luck.
- [ ] Favourites and hotkeys on moved rows still work.

## 33. Expansion settings (title screen): SVE, Ridgeside, East Scarp, Weather Wonders
- [ ] With SVE installed, title Settings lists "Stardew Valley Expanded" with the map icon.
- [ ] Its Settings button shows four buttons: Look, Map, Challenge, Other, each with its own icon.
- [ ] Each page shows SVE's current values (compare with SVE's config.json).
- [ ] Change a setting, press Back: config.json changes and the log has no errors.
- [ ] Back on a group page returns to the SVE page; Back there returns to the main Settings page.
- [ ] Without SVE installed, there is no SVE entry and no errors.
- [ ] Ridgeside Village, East Scarp and Weather Wonders each have an entry with their pages; every page uses at most two columns and no name is cut off.
- [ ] Ridgeside: change an Odd jobs price, press Back: Ridgeside's config.json shows it.
- [ ] East Scarp: turn "Befriend: Stella" on, press Back: FriendableZuzuNPCs in East Scarp NPCs' config.json lists Stella.
- [ ] Weather Wonders: change the fog colour, press Back: its config.json shows it.
- [ ] Tractor Mod: change Reach and "Axe: cut bushes", press Back: TractorMod/config.json shows both; in a save, the tractor uses the new reach without a restart.
- [ ] Automate: turn "Automate machines" off, press Back, load a save: machines next to chests are no longer filled or emptied.
- [ ] Adventurer's Guild Expanded has two pages; the Witch Swamp and Stardew Aquarium open their settings straight away (no page buttons).
- [ ] Witch Swamp: set the swamp colour to Crimson, press Back: its config.json shows "crimson" and the swamp is red in a save.

## 34. Lookup (Info page)
- [ ] Point at an item in the toolbar and press L: the Lookup window opens for it.
- [ ] Open the inventory, point at an item, press L: Lookup opens; Esc returns to the inventory.
- [ ] Point at a villager in town and press L: their page shows birthday, hearts and loved gifts.
- [ ] Point at a farm animal, a pet and a monster in the mines: each opens its own page.
- [ ] Point at a crop, a fruit tree, a tree and a working keg: each shows growth or time left.
- [ ] Click an item or villager inside the window: its page opens; Back and right-click return.
- [ ] A seed's page names what it grows into; a fish's page says where and when it bites.
- [ ] Change the Lookup key in Settings > Power keys; turn Lookup off on the Info page: the key does nothing.

## 35. Extra backpack rows (Items page)
- [ ] With the 36-slot pack, a green pack shows on Pierre's counter; clicking it offers the Big Pack for 25,000g.
- [ ] Buying it takes the money, holds up the pack with the G-Core message, and the backpack has 48 slots. The counter then shows the gold Huge Pack, then the purple Iridium Pack; after that the spot is empty.
- [ ] Not enough money: the game's "not enough money" message, nothing changes.
- [ ] Inventory page: arrows beside rows 2-3 scroll the rows under the toolbar; the toolbar row never moves.
- [ ] Arrows also show in a chest, the crafting page and a shop (left side in shops), and work there.
- [ ] Set it to Unlocked: the backpack becomes 72 slots at once. Set it to Off: Pierre sells nothing new; rows you have stay.
- [ ] Sleep and reload: the extra rows and their items are still there.

## 36. Events tab
- [ ] During any event, Left Alt + S skips it (also an unskippable one); Left Ctrl + S stops it and sends you to bed, and it can happen again.
- [ ] Show event IDs on: a small message with the ID when an event starts.
- [ ] Heart events: pick a villager; the rows list hearts, place, seen state; hover shows the conditions with yes / not yet.
- [ ] Watch plays the event from anywhere; afterwards Watch again shows Last event. Forget / Mark seen flip the seen state; Repeat forgets it every morning.
- [ ] Ready now lists unseen unlocked events; Include seen events adds seen ones.
- [ ] Find: an event ID, mail (Send now arrives in the mailbox, Tomorrow the next day), a reply ID, a quest (Add / Complete).

## 37. Shop portraits
- [ ] Open Joja (SVE), Saloon, Krobus, an SVE vendor and an RSV shop from the Shops page: each shows its shopkeeper's portrait and greeting (window wide enough).

## 38. Stash button (inventory)
- [ ] Inventory page: a chest button with a green arrow sits under the sort button, clear of the backpack row arrows. Hover shows "Stash to nearby chests" with the radius.
- [ ] Next to a chest holding some of your items: click it, the items go in (toolbar row stays). No chest nearby: "No chests nearby."
- [ ] Holding an item on the cursor, the click does nothing special. Switch the row off: the button goes.

## 39. Cut down any bush (Farm > Bushes)
- [ ] On, with the basic axe: a town bush falls after a few swings and drops wood (2 / 4 / 8 by size) and gives foraging XP. A golden walnut bush can't be cut.
- [ ] Sleep 3 nights (default): the town bush is back. A bush cut on the farm stays gone. Never: nothing grows back.
- [ ] Off: bushes behave as in the game.

## 40. Water reflections and rain puddles (Info > Camera & view)
- [ ] Stand at a lake or river edge with water just below: your reflection shows upside down in it, rippling. Villagers and animals near water show too. Soft / Clear / Off change it.
- [ ] Rainy day: puddles of different shapes and sizes on dirt and stone paths, none under bushes, trees, objects or flooring. Raindrops make little rings in them.
- [ ] Walk through a puddle: rings; run through: droplets splash. Stand just above one: your reflection shows in it.
- [ ] Evening and night: puddles turn warm then dark; a lightning flash lights them up.
- [ ] The day after rain they shrink and are gone by about 11am. Rain puddles off: none.

## 41. Mail (Mail & phone tab)
- [ ] Give Clint a tool to upgrade, sleep until it's done: the morning it's ready a letter from Clint on his own paper holds the tool. Close the letter without taking it: it goes to your backpack.
- [ ] Put something in the lost and found (it happens when a farmhand item is lost): it comes in a letter from Lewis. Finish a quest with a gold reward: Lewis mails the gold the next morning.
- [ ] Gift by mail: pick a villager, Pack it, put one item in, close. Hearts change today, the rest of the stack comes back, they write back tomorrow. A second gift the same day is sent back.
- [ ] Sell by mail: pick a shop, only things it buys can go in; the money arrives by letter the next day. Geodes to Clint: 25g each, the contents come by letter the next day.
- [ ] Parcels on the way > Deliver now puts them all in the mailbox. Letter paper off: plain game letters.
- [ ] Modded senders (a modded shop or villager) use the lavender "modded" paper.

## 42. Phone and minecarts (Mail & phone tab)
- [ ] Pocket phone key (LeftAlt + P) opens the phone anywhere. "Order from a shop" > a kind of shop > a shop: ringing, the owner greets you with portrait, the shop opens. Buy something, close: "comes by mail tomorrow", and it's in the mailbox the next morning. "Right away": it goes to your backpack.
- [ ] "Post office" opens the Mail & phone tab.
- [ ] Use a minecart (repaired): the ticket board lists every minecart stop from the game and expansions, each with a picture; paid stops ask to buy a ticket; you arrive at the stop.
- [ ] Before repair it's still "out of order" unless "Every stop open" is on.
- [ ] Central Station installed: its ticket machines show the board titled Bus / Train / Boat tickets. "Mix in trains, buses and boats" on: the minecart also lists them.
- [ ] Ticket board off: the plain game list.

## 43. Living world (Info > Living world)
- [ ] Outdoors with Wind on: grass, crops, bushes and trees sway as gusts cross the screen; each step from Calm to Stormy is stronger; Off stops it. Wind alone (other rows off) still sways. Indoors and in the mines nothing sways.
- [ ] Autumn: leaves fall from trees and drift; spring: pink petals; summer day: yellow petals and fluff; winter (not snowing): snow motes. They land and fade. Season effects off: none.
- [ ] Autumn: fallen leaves lie on paths, grass and farm building roofs, more under trees and later in the month. Walk through them: they kick aside. A gust pushes them along. Fallen leaves off: none. Spring: a few petals.
- [ ] Clear summer/spring/autumn morning (around 8am) or late afternoon: soft light beams; none in rain, winter or at night. Sun rays off: none.
- [ ] Summer night, dry: fireflies glow near trees, and the night stays dark around them.
- [ ] A fruit tree with fruit on a windy day: now and then one fruit drops to the ground (once per tree a day). Fruit falls off: never.

## 44. Arcade cheats (Specials > Arcade cheats)
- [ ] Play Journey of the Prairie King, press F7: the cheat panel opens over the paused game (the G-Core menu doesn't open). F7 or Esc closes it. Clicks hit the row under the cursor (try another zoom level too).
- [ ] Can't die: enemies touch you, lives stay. Best gear: faster fire and run, spread pistol. Power-ups always on: rapid fire / spread / speed stay on. Freeze enemies: they stand still. One-shot kills: everything, bosses too, dies in one hit.
- [ ] +50 coins and +3 lives update the counters; Nuke clears the screen; Zombie mode starts; Skip wave ends the wave (not in a boss fight).
- [ ] Junimo Kart: never crash, ride into an obstacle and through it; fall into a gap: back at the checkpoint, lives unchanged (endless mode: no game over). Higher jumps. Finish this level goes to the next level on the map. +3 lives.
- [ ] Game speed 50%: both games run at half speed.

## 45. Comfort switches (QoL backlog)
- [ ] Farm care: during a storm with Lightning spares the farm on, crops and machines survive and rods still fill. No new debris: next morning no new weeds/stones on the farm. Wild trees don't spread: no new saplings next to grown trees. Tilled soil never decays: empty dry soil is still hoed the next day and after a season change.
- [ ] Sprinklers water sand: on the Beach farm a sprinkler can be placed on sand and waters hoed sand. Animal doors: stones put in front of a coop door are gone next morning. Grass grows back: animals leave a tuft. Grass spreading Lots: clearly more grass the next day (not in winter).
- [ ] Keep items and gold: faint in the mines, nothing lost and no gold taken; pass out at 2am away from home: no fee in the letter.
- [ ] Faster animations: eating and casting are quicker. Tool charging Instant: holding the hoe reaches full power at once. Instant dialogue text: villager lines appear whole. Map fades Very fast: door warps are near instant, cutscenes unchanged.
- [ ] Sounds: each mute row silences its sound (seagulls at the beach, the dog/cat, chickens in the coop).
- [ ] Legendary fish again: a caught legendary bites again. Self serve: Pierre's counter works while he's away (inside opening hours only). Click the map: clicking Town on the M map warps there; try an SVE / Ridgeside area.
- [ ] Leave the festival: in a festival the button asks the usual question and sends you home. Reset this map's natural features: asks first, then trees/bushes/grass come back from the map file; not offered to farmhands.
- [ ] Hearts never go down: ignore a pet and a farm animal for a day, their friendship doesn't drop.
