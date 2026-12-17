# Round 3 audit: menu layout (read-only)

Scope: how the menu looks to the player after `MenuLayout.Moves`, not where the code builds each row.
Method: I simulated the builders plus `MenuLayout` (scratch `sim.py`, `outline.txt`). **Counts are static rows only.** Dynamic rows (waypoints, locations, villagers, quests, orders, shops, recipes, machines, monsters, animals, pets, missing-item catalogue, add-ons) are not counted, so real tabs are bigger, especially Teleport, Villagers, Monsters, Machines, Cooking, Shops, Bundles and Missing. The simulator is approximate. It missed `friends.mapmarks` and `specials.zoom`, which I added by hand. Settings and add-on pages are not covered.

## 1. Tabs now (static rows / sections)

Order as drawn: Favourites, then side ribbons, then top tabs.

| # | Tab | Purpose | Rows | Sect. |
|---|---|---|---|---|
| 1 | Favourites | pinned rows | n/a | n/a |
| 2 | Player | survive, skills, money, buffs | 13 | 4 |
| 3 | Time & Weather | clock, weather, luck, date | 10 | 4 |
| 4 | Tools & Reach | tool areas, scythe, auras, chests | 23 | 7 |
| 5 | Combat | damage, defence, shockwave | 14 | 3 |
| 6 | Movement | speed, noclip, jump, horse, minecart | 12 | 2 |
| 7 | Teleport | waypoints and locations | 4 | 2 |
| 8 | Farm | crops, harvest, fruit/cave, buildings | 34 | 4 |
| 9 | Villagers | friendship, find, romance, per-villager | 11 | 4 |
| 10 | Animals | herd, Marnie's shop, pets | 13 | 3 |
| 11 | Fishing | auto fishing, bite, finder, catches | 21 | 6 |
| 12 | Mines | floor jump, danger, digging | 15 | 4 |
| 13 | Monsters | spawner | 7 | 1 |
| 14 | Items | spawner, backpack, geodes | 5 | 3 |
| 15 | Machines | machine speed and per-type | 5 | 1 |
| 16 | Cooking & Crafting | kitchen, recipes | 9 | 2 |
| 17 | Bundles | room and bundle buttons | 2 | 0 |
| top | Progress | quests, orders, currencies, unlocks, parrots | 10 | 7 |
| top | Info & View | HUD and notes | 30 | 7 |
| top | Junimos | helper crew | 31 | 5 |
| top | G Squad | after Junimos | n/a | n/a |
| top | Shops | shop options + shop list | 5 | 1 |
| top | What Am I Missing? | catalogue | 2 | 0 |
| top | Add-ons, Settings | | n/a | n/a |

### Answers

- **Overlap, worth combining:**
  - Combat and Monsters. They are related, but Monsters is mostly a dynamic spawner list, so keep it separate and put it **right after Combat**. Move the two monster rows to it (section 3).
  - Mines. Its "Monsters" section is a single row (`mines.peaceful`). It goes to the Monsters tab.
  - Bundles and Progress. Bundles is progress by nature. Keep the tab, since the dynamic bundle list is large, but put it directly after Progress.
  - Items and Machines. Machines' only row is `items.instantmachines`, so it's "items-ish", but the dynamic per-type list justifies the tab. Keep both and put them next to Cooking.
- **Too big, split:**
  - **Farm** (34 static rows). Its Crops section (11 rows) mixes growth speed, season rules and giant crops. Split the *section* (section 3), not the tab.
  - **Info & View** (30) and **Junimos** (31). They are fine because the sections are clear. Junimos' last section, the experimental starter farm (9 rows), is correctly last.
  - **Tools & Reach** (23 rows, 7 sections). OK once the single-row section is gone.
  - **Fishing** (21 rows, 6 sections). Merge sections (section 3).
- **New tab needed?**
  - **Cave/Fruit.** No. It has 6 rows. Keep "Fruit trees & cave" as a Farm section, but move `farm.fruitquality` into it.
  - **Weather.** No. It has 4 static rows plus the plan rows. Keep it as a Time & Weather section.
  - **Animals.** Already exists.
  - Net: no new tabs.
- **Nearly empty:** Bundles (2 static), What Am I Missing? (2), Teleport (4), Items (5), Machines (5), Shops (5), Progress (10). All are driven by dynamic rows, so they are fine. Only **Items** is really thin. Consider moving `items.instantmachines` and `farm.craftchests` so the Items/Machines/Cooking trio reads as one group.
- **Tab order.** Currently mixes "me" tabs with world tabs, and Monsters/Mines are separated from Combat. Proposed order below.
- **Icons and names.**
  - **Villagers** uses the `gift` icon, which reads as "Items/Gifts". Use a heart or villager portrait icon (`portrait:` sprites exist).
  - The module is `Friends` in code and the tab is "Villagers". Keep "Villagers" and don't change ids.
  - "Cooking & Crafting" is long for a ribbon, so "Cooking" is enough. The page contains `farm.craftchests`, so "Crafting" also fits.
  - "What Am I Missing?" is good but long. Check ribbon clipping.
  - "Tools & Reach" is the best name found. Keep it.
  - "Info & View" is vague. "HUD & Info" would be clearer.

### Proposed tab list (order, name, purpose)

Side ribbons:

1. Favourites: pinned rows.
2. Player: survival, skills, money, buffs.
3. Movement: speed, jump, horse, minecart.
4. Teleport: waypoints, places, and (dynamic) unlocks.
5. Tools & Reach: tool power and auras.
6. Combat: damage and defence.
7. Monsters: spawner, pull, peaceful.
8. Mines: floors, ladders, danger.
9. Farm: crops, harvest, fruit and cave, buildings.
10. Animals: herd, shop, pets.
11. Fishing.
12. Villagers.
13. Items.
14. Machines.
15. Cooking & Crafting.
16. Time & Weather.

Top tabs:

17. Progress.
18. Bundles.
19. What Am I Missing?
20. Info & View.
21. Junimos.
22. G Squad.
23. Shops.
24. Add-ons.
25. Settings.

Rationale: personal stuff → combat chain → places → farm chain → social → items chain → world, then the top tabs, with all progress things together. This needs only the order array in `ModEntry`.

## 2. Row moves (misplaced rows)

| id | Now (page > section) | Should be | Why |
|---|---|---|---|
| `farm.fruitquality` | Farm > Harvest & water | Farm > Fruit trees & cave | Fruit-tree row sits away from the other fruit-tree rows. |
| `farm.nocrows` ("Scarecrow aura") | Farm > Harvest & water | Farm > Crops | It protects crops and is not harvest or water. |
| `farm.ranges` | Farm > Harvest & water | Info & View > Camera & view | It only shows overlays and has no farm effect. |
| `mines.monsters` ("Monster pull") | Combat > Defence & control | Monsters > Spawning | It deals with monsters, not with defence. |
| `mines.peaceful` | Mines > Monsters (1 row) | Monsters > Spawning | Removes a one-row section on the Mines tab. |
| `combat.hpbars`, `combat.bignumbers` | Combat > Defence & control | Info & View > Camera & view (or a new Combat section "Display") | They are display options, not defence. |
| `farm.instanttools` | Tools & Reach > Upgrades (1 row) | Tools & Reach > Convenience | Removes a one-row section. |
| `combat.shockwave`, `combat.blast` | Combat > Shockwave (2 rows) | Combat > Damage (after `combat.aura`) | A 2-row section with the same theme (area damage). |
| `fishing.visible`, `count`, `glow` | Fishing > Fish in the water | Fishing > Fish finder (rename "Fish finder & view") | `fishing.visible` and `fishing.finder` overlap (N5). Same player intent: seeing fish. |
| `fishing.instantbite`, `anyseason` | Fishing > Biting | Fishing > Catching (rename "Bite & minigame") | A 2-row section with the same intent. |
| `specials.golden` | Farm > Harvest & water | Items > Spawn (or leave) | It clones items on each harvest, so it is really an item cheat. Low priority. |
| `farm.craftchests` | Cooking > Kitchen | keep, but add a keyword "farm chest" | It's fine. A cooking tool fits Cooking. |
| `friends.tastes` | Info > Look closer | OK | Players look in Info. Keep. |
| `tp.unlock.*`, `player.special.*` | Progress > Unlocks | OK, but add a Teleport tab note "Unlocked places are on the Progress tab" | Players look for the railroad and skull key under Teleport first. The `tp.unlock.note` already exists but is built on a page the player may not open. |
| `specials.seedburst*` | Tools > Area tools | OK | |
| `specials.luckyday` | Time & Weather > Luck (1 row) | Time & Weather > Weather (rename "Weather & luck") | One-row section. |
| `junimos.chest` and `farm.chest` | Junimos / Farm | OK | Two different chests, but check descriptions (section 5). |
| `player.rest`, `player.restsanity`, `player.autoeat` | Player > Survival | OK | |

Checks that came out fine: Fishing extras and Specials are now merged into Fishing; Info helpers moved onto Info (`friends.tastes`, zoom, photo, nightvision); Tools & Reach vs Player vs Powers is clean; Junimos vs Farm chores is clean (Chores has no page).

## 3. Section fixes (inside a tab)

| Tab | Problem | Fix |
|---|---|---|
| Farm | Crops has 11 rows. It mixes the main switch, per-type switches, a radius slider, season rules and the giant chance. | Split into **Growth** (`farm.grow*`, radius) and **Crops** (`seasonproof`, `anyseason`, `giantchance`, `nocrows`). |
| Farm | The main switch `farm.grow` must come before its sub-options. | It is already first. Keep it. |
| Farm | "Harvest & water" holds 10 rows. | After the moves it has 7. Rename to "Harvest & water". |
| Tools & Reach | "Upgrades" has 1 row. | See the moves table. |
| Combat | "Shockwave" has 2 rows. | Merge into Damage. |
| Fishing | 6 sections. | Merge Biting into "Bite & minigame". Merge Fish in the water into "Fish finder & view". Result: Auto fishing, Bite & minigame, Catches & treasure, Fish finder & view (4 sections). Put the common ones first (auto fishing, minigame), and the rare ones (finder, view) last. |
| Mines | "Monsters" has 1 row. | Remove it (move `mines.peaceful`). |
| Mines | "Floor jump" mixes `mines.elevator`. | Fine. |
| Time & Weather | "Luck" has 1 row; "Date" is rare. | Merge Luck into Weather. Order: Clock, Weather & luck, Date. |
| Villagers | Section "Villagers" lists the per-villager rows under a tab called Villagers. | Rename the header "Per villager". |
| Info & View | `info.xp.*`, `info.icon.*`, `info.animals.*` are good. Seven sections, each 4–6 rows. | Fine. Order by popularity: Look closer, Daily notes, Experience, Icons under the clock, Animal markers, Item notes, Camera & view. |
| Progress | 7 sections, several single-row (Currencies has 3). | Keep, but put Unlocks first (most searched) and Parrots/Stardrops last. |
| Shops | One section, "Shop options", on top of the shop list. | Fine. |
| Items | "Geodes" has 2 rows. | Merge into "Backpack & supplies" and rename "Supplies & geodes". |
| Bundles | Room headers only. | Fine. |

## 4. Naming consistency

- **Label style.** Mixed. Nouns: "Fish finder", "Jump", "Dash", "Scythe". Verbs: "Instant bite", "Grow crops". "Show X": "Show ranges", "Show ladders", plus several HUD rows. Rule to follow: **nouns for switches** ("Fish finder"), and "Show" only for pure display rows. Specific rows to fix:
  - `farm.ranges` "Show ranges" → "Range overlay"; `mines.showladders` → "Show ladders" (OK).
  - `fishing.visible` → "Show fish swimming" (fine as pure display).
  - `Auto-pet & collect` (`animals.autocollect`, `AnimalsModule.cs:126`) → "Auto pet & collect" (consistent with other "Auto X" labels). Check against the sibling `animals.autocollect.hourly`.
- **Tab vs module names.** Module `Friends` / tab "Villagers"; module `Info` / "Info & View"; module `Farm`. Not a player-visible issue, but docs should use tab names.
- **On/Off wording.** Choice and slider rows use "Off", "Normal", "Game setting", "Next day". Standardise on **Off** for "disabled", **Normal** for "game default". Check that every slider's lowest value says "Off" (round 2: all have an Off or normal value, but wording varies).
- **Slider value text.** Mixed "x2", "2x", "200%". Pick "2x". Check the `*.mult` and speed sliders.
- **Descriptions that name old rows or places** (grep, checked):
  - `PlayerFeatures.cs:193` says "see Untouchable on the Combat page". It is valid (the row exists in Combat > Defence & control). OK.
  - `PlayerFeatures.cs:218` button "Max all (Lv 10)" is valid.
  - `AnimalsModule.cs:109, 117, 122` mention "Max all". Verify that the row in the herd section still has that button.
  - `AnimalsModule.cs:117` mentions "Pet & feed" and "Collect to bag". Verify that these buttons exist (they are action labels in the same row, so probably yes).
  - `AnimalsModule.cs:126` and `FarmCollect.cs:14` say "harvest chest" (`farm.chest` on Farm). Make sure the description says "Farm tab > Harvest & water".
  - `BundlesModule.cs:153` says "under Unlocks on the Progress tab". Valid.
  - `TeleportFeatures.cs:644` says "the movie theater comes from the Bundles tab". Valid.
  - `FarmModule.cs:205, 336` say "Shops page/tab". Valid, since those rows moved there.
  - `FarmQuality.cs:11`, `FarmExtrasModule.cs:20` (code comments) say "Farm page". They are comments only, so no player impact.
  - I found no description that points at a removed row such as `farm.cave.mushroomfruit`.
- **Settings page.** The Settings rows ("Button in game menu", "Calendar and board buttons", "Settings button on title screen", "Remember last page", "Menu style", "Page-turn animation") are consistent. "Settings button on title screen" is the long one. "Title-screen button" is shorter. The "Power keys" section lists toggles with hotkeys, and the note "Tip: right-click any On/Off option…" would be better as the first row.

## 5. Recommended changes, in order

Cheap = a `MenuLayout.Move` or a label/order change. Code = needs a code change.

1. **Cheap.** Move `mines.peaceful` and `mines.monsters` to Monsters > Spawning. This removes a one-row Mines section and puts monster rows in one place.
2. **Cheap.** Move `farm.fruitquality` to Fruit trees & cave. Move `farm.nocrows` to Crops.
3. **Cheap.** Move `farm.instanttools` to Convenience, and `combat.shockwave` and `combat.blast` into Damage. Merge Luck into Weather.
4. **Cheap.** Merge the Fishing sections into four (rename "Bite & minigame", "Fish finder & view").
5. **Cheap.** Rename "Villagers" section to "Per villager", merge Geodes into "Supplies & geodes".
6. **Cheap/Code.** Move `farm.ranges`, `combat.hpbars` and `combat.bignumbers` to Info & View > Camera & view. This is a Move, but the Info tab is already 30 rows. Optionally add a new section "Overlays".
7. **Cheap (code in `ModEntry`).** Reorder the tabs as proposed. Change the Villagers icon to a heart or portrait. Rename "Info & View" to "HUD & Info" (optional).
8. **Cheap.** Unify label style ("Range overlay", "Auto pet & collect"), slider value wording ("Off", "Normal", "2x").
9. **Code (small).** Split the Farm Crops section into Growth and Crops. This needs a header change in `FarmModule`. It could also be a Move that creates a new section.
10. **Code (small).** Add a Teleport tab note that unlocked places live on Progress, or mirror the railroad row there. Round 2 already warned about duplicates, so a note is safer than a mirror.

Not recommended: any new tab (Cave/Fruit, Weather), and merging Bundles/Missing/Items, because their dynamic content already fills them.
