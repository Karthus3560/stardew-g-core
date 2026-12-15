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
