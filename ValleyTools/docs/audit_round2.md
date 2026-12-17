# Stardew G-Core: audit round 2 (duplicates re-check and on/off coverage)

Read-only. Code state audited: commit `3252ae9` plus the uncommitted `Features/FarmFruit.cs`, `Features/FishingVisible.cs` and the small hooks in `FarmModule.cs` / `FishingModule.cs`. Paths are relative to `ValleyTools/`. Part 2 was done by three reviewers who each opened the handler bodies for their files; I re-checked the rows marked (checked) myself.

## Counts

| | |
|---|---|
| D1 to D11 from round 1 that took effect | 11 of 11 (details in 1.1) |
| New duplicate or overlap caused by the D1-D11 fixes | 0 real, 3 small leftovers (1.2) |
| Overlaps involving the new fruit, cave and visible-fish rows | 5 (N1 to N5) |
| Icons: rows still sharing one PNG | 6 pairs (was 56 PNG names / 113 rows). Every name in `RowIcons.Own` has a PNG; all 10 new fruit/fish icons exist |
| Features with no toggle at all | 2 (title-screen Settings button, railroad re-open) |
| Toggles that do not fully stop their feature | 8 (4 matter: Auto gates, Junimo jobs in flight, Junimo uses player cheats, reset button) |
| Default-on features (turn off by hand, and "Turn everything off" brings them back) | about 25 Info & View rows, plus Show fish swimming, G-Core and board buttons in the pause menu |
| Sliders / choices without an Off or normal value | 0 |
| Hotkeys that act while their feature is off | 0 |

---

# 1. Duplicates

## 1.1 Did the round 1 fixes take effect?

| Fix | Result | Evidence |
|---|---|---|
| D1 keys given twice | Took effect. `tp.unlock.skull` and `tp.unlock.sewers` are in `MenuLayout.Dropped`; moved rows also respect Dropped (`MenuLayout.cs:173`); favourites aliased | `MenuLayout.cs:25-26, 38-39`. Leftover: the two `Place(...)` entries still exist (`TeleportFeatures.cs:537, 545`) as dead code. Leftover overlap: `tp.unlock.witch` (`:581`) still includes the Dark Talisman effect, next to `player.special.darktalisman` |
| D2 villager picker | Took effect: `world.pick` dropped, aliased to `world.find` | `MenuLayout.cs:27, 40`. Dead code: the `world.pick` ChoiceOption and its `Moves` line are still there (`WorldModule.cs:~201`) |
| D3 birthday message | Took effect: one `info.birthdaymsg` ChoiceOption (Off / Today / Today and tomorrow) over the old two keys, which keep their saved values | `InfoModule.cs:126-133` |
| D4 animal buttons | Took effect: `animals.herd` now has Pet & feed, Collect to bag, Collect to chest, Max all; `farm.animals.care` and `.collect` rows are gone | `AnimalsModule.cs:~100-118`, aliases `MenuLayout.cs:39-40` |
| D5 minigame | Took effect: `fishing.minigame` (Normal / Auto-reel / Instant catch) replaces the two toggles; they still store as the old keys | `FishingModule.cs:204-212` |
| D6 health vs untouchable | Description cross-reference only (as proposed as the cheap option) | `PlayerFeatures.cs` |
| D7 sell-price labels | Took effect: "Sell price multiplier" (`items.sellmult`), "Value in world tooltips" (`info.prices`); `info.mark.price` keeps "Sell price" | `ItemsModule.cs`, `InfoModule.cs` |
| D8 bundle hint | Took effect: moved into the Item notes section as "Bundle hints" (default off) | `InfoItemCard.cs` (`RowToggleOff`) |
| D9 watering | Not changed (no code merge was proposed) | n/a |
| D10 build buttons | Took effect: Instant construction toggle moved above the Finish construction button | `FarmModule.cs` |
| D11 hidden rows | Took effect: the three builders are deleted | `Dropped` still lists `player.speed`, `player.magnet`, `specials.morning`, which no longer exist: remove those 3 lines (`MenuLayout.cs:22-24`) |
| Icons | Took effect: `RowIcons.Override` (table `Own` plus 5 prefixes) wins over a row's own icon (`ToolsMenu.cs:236`), and only applies when the PNG exists | see 1.4 |

### 1.2 New problems the fixes could have caused (checked)
- **Per-toggle hotkeys** (`ModEntry.cs:453-465`, `FindToggle`) bind to a toggle id. Hotkeys saved for the five removed toggles (`fishing.autoreel`, `fishing.instantcatch`, `info.birthdays`, `info.birthdaystomorrow`, plus any bound to the merged care/collect buttons) now find no row. `FavouriteAliases` fixes favourites, not hotkeys, and a ChoiceOption cannot be flipped by a hotkey. Low: confirm the hotkey list shows only existing rows, or drop dead bindings quietly.
- **Presets** saved before the merge still hold the old keys, and those keys still drive the code (the ChoiceOption writes them), so presets keep working.
- **Dead code**: the three leftovers named above (`Place` skull/sewers, `world.pick` builder, 3 stale `Dropped` lines). No duplicate row is visible to the player.

## 1.3 New rows against the old ones

### N1. Fruit in every season vs Plant in any season / Crops survive seasons (Farm)
- `farm.fruit.allyear` "Fruit in every season" (`FarmFruit.cs:190`, patches `FruitTree.IsInSeasonHere`, `:41`).
- `farm.anyseason` "Plant in any season" (`FarmModule.cs:62`, patches `GameLocation.SeedsIgnoreSeasonsHere`) and `farm.seasonproof` "Crops survive seasons" (`FarmModule.cs:53`).
In the base game `SeedsIgnoreSeasonsHere` is the greenhouse rule, and fruit trees ask the same question. If so, Plant in any season already makes fruit trees bear in winter and the new toggle adds nothing. I did not decompile the game to confirm. Action: check `FruitTree.IsInSeasonHere` in the game; if it already uses `SeedsIgnoreSeasonsHere`, fold the new toggle into the description of Plant in any season and delete it. If not, keep it and say so in the description ("works without Plant in any season").

### N2. Sapling growth speed vs "Grow: fruit trees" and the Growth aura (Farm)
- `farm.fruit.growth` (`FarmFruit.cs:193`): nightly multiplier on `daysUntilMature` of every fruit tree, everywhere.
- `farm.grow.fruittrees` (`FarmModule.cs:255`, "Grow: fruit trees"): a filter for the one-shot Grow buttons (and the growth aura) that grows fruit trees to full size at once.
Different jobs (steady speed-up vs instant), but both say "grow fruit trees". Action: keep both; rename `farm.fruit.growth` to "Fruit sapling growth" and give "Grow: fruit trees" a hint "Grow buttons only; see Sapling growth for the nightly speed-up". Keep them in different sections (they are: Crops vs Fruit trees & cave).

### N3. Fruit a tree can hold vs New fruit each day (Farm)
`farm.fruit.perday` (`FarmFruit.cs:187`) adds fruit through `TryAddFruit`, which stops at `farm.fruit.max`. With max left at 3, setting 12 per day gives at most 3. Not a duplicate, but the second slider looks broken until the first is raised. Action: show "capped by Fruit a tree can hold" in the perday value text when perday > max, or grey the extra values.

### N4. Extra cave fruit vs Fruit in the mushroom cave too (Farm)
`farm.cave.extra` (`FarmFruit.cs:196`) only acts for the bat cave; `farm.cave.mushroomfruit` (`:206`) makes the mushroom cave act, adding +3 on top of the extra count (`SpawnCaveFruit`, `:~130-140`). Two controls for one spawner with a hidden +3. Action: one ChoiceOption or one slider "Extra cave fruit each day" that works for both caves, and drop the +3 constant; keep `farm.cave.pool`.

### N5. Show fish swimming vs Fish finder (Fishing)
- `fishing.finder` (`FishingOverlay.cs:57`): a HUD list of the fish that can bite here, green if caught, red if not.
- `fishing.visible` (`FishingVisible.cs:278`) with `fishing.visible.glow` "Rare and not yet caught" (`:288`): the same fish as shadows in the water, with a violet glow for the ones missing from the collection.
Both answer "what can I catch here and have I caught it". The data comes from different calls (finder: the location's fish list; visible: it rolls `getFish` per spawn), so the two can disagree. The new rows follow "Any fish, any time" only if `GetFishFromLocationData` sees the magic-bait patch (unchecked). Not removable (one is a list, one is world art), but: put them under one header (they are adjacent already), cross-reference in the descriptions, and consider making the finder read the same fish source. `fishing.visible.count` is a slider with no Off; it is Available only when the toggle is on, which is fine.

## 1.4 Other checks
- **Icons now**: after `Override`, the only PNGs still shared are: `sprout` (Grow everything, Growth aura), `geode` (Hold to open, Clint's geode cracking), `falltree` (Chop trees, Chain chop), `boulder` (Big boulders, One-hit destroy), `wheat` (Harvest crops, Scythe harvests everything), `scroll` (quests, presets). Rows with game sprites left: `progress.island.*` (`item:(O)73`, `ProgressIsland.cs:71`), gem forges and machine rows (kept on purpose).
- No second overlap found between the new fruit rows and `farm.fruitquality` (quality vs quantity) or `farm.quality`.
- Round 1 "checked and not duplicates" list still holds (one map overlay, one item spawner, weather rows, sprinkler range).

---

# 2. On/off coverage

Method: every Harmony patch (about 95 `TryPatch` / `Patch` calls), every `Events.*` handler, every draw hook, every morning/hourly action and every hotkey was traced. "Gated" means the handler returns before doing anything when the key is off or at its normal value. Everything not listed below is gated.

## 2.1 Features with no toggle, or a toggle that does not fully stop them

### Farm
| file:line | what runs | why it cannot be turned off | suggested key | label | default |
|---|---|---|---|---|---|
| `Features/ChoresModule.cs:165-173` (`UpdateGates`), `:242` | Auto gates | Toggle works, but gates it already opened stay open (the list is no longer processed) until the next morning clears it. Animals can walk out | `farm.autogates` (existing) | Auto gates | Off. Fix: close the tracked gates when it is switched off |
| `Features/FarmExtrasModule.cs:107-116` (`DestroyCrop_Prefix`) | Auto-replant bookkeeping | Prefix runs unconditionally. It only touches crops the gated code tracked | `farm.replant` (existing) | Auto-replant | Off. Cosmetic: add `if (!ReplantOn) return;` |
| `Features/SpecialsPatches.cs:141-174, 192-195`; `SpecialsModule.cs:45` | Golden touch | Roll is gated, but five hot-path patches (every inventory add, `checkAction`, debris collect) still clone items and update counters when the slider is Off | `specials.golden` (existing) | Golden touch | Off. Fix: return at the top of `Harvest_Prefix`, `AddItem_Prefix`, `CheckAction_Prefix` when the value is 0 |

### Bundles / Teleport
| file:line | what runs | why it cannot be turned off | suggested key | label | default |
|---|---|---|---|---|---|
| `Features/BundlesModule.cs:26` -> `TeleportFeatures.cs:522` (`ReapplyUnlocks`) | Every morning, if the Railroad unlock button was ever used, the railroad is opened again | No switch and no undo (the mail flag stays in the save). Silent gameplay change | `teleport.keeprailroad` | Keep the railroad open | On only for saves that used the button (flag set), shown as a toggle on the Progress > Unlocks row |

### Fishing
| file:line | what runs | why it cannot be turned off | suggested key | label | default |
|---|---|---|---|---|---|
| `Features/FishingVisible.cs:55` (`VisibleOn`, fallback 1), patch `:60`, handler `:64`, spawn `:158-159` | Fish shadows under the water everywhere, glow overlay, and for every spawn the game's real catch roll (`getFish`, uses the game's random) | Toggle exists and fully stops the drawing, but it is **on by default** and the roll touches the game's random numbers and fishing state. If the draw throws, the code switches the toggle off and saves that | `fishing.visible` (existing) | Show fish swimming | Off (new, heavy, surprising) |
| `Features/FishingVisible.cs:64` | RenderedWorld glow handler | Subscribed even when the water patch failed, so the toggle is hidden but `VisibleOn` is still 1 | same | same | Off |
| `Features/FishingExtras.cs:51` (`Rate_Prefix`), `FishingModule.cs` (`ButtonPressed`) | Always hooked | Return at once at normal values; no effect | n/a | n/a | n/a (listed for completeness) |

### Animals / Items
| file:line | what runs | why it cannot be turned off | suggested key | label | default |
|---|---|---|---|---|---|
| `Features/AnimalsShop.cs:256` (`ScrollWheel_Postfix`) | Scroll in Marnie's list | Gated by menu identity, not by the toggle, so an open menu keeps scrolling after switching off | `animals.shop.any` (existing) | Any animal | Off. Cosmetic |
| `Features/ItemsModule.cs:121-132` | Free shopping | A shop already open when the toggle goes off keeps its zero prices until closed | `items.freeshop` (existing) | Free shopping | Off. Cosmetic |

### Info & View (everything below is gated, but defaults ON; see 2.3)
| file:line | what runs | why it cannot be turned off | suggested key | label | default |
|---|---|---|---|---|---|
| `Features/InfoHud.cs:47-62` | Click on the icon row | Handler checks only the row toggle. When the HUD is hidden (photo mode, events) the old icon bounds stay live, the click is suppressed and the icon's action fires | none (bug) | n/a | Add `Game1.displayHUD && !Game1.eventUp` to the handler |

### Time & Weather
| file:line | what runs | why it cannot be turned off | suggested key | label | default |
|---|---|---|---|---|---|
| `Features/TimeFeatures.cs:288-295, 112-119`, `ApplyPlanOnNewDay` `:57, 63-66, 171-185` | Weather plan | `time.weather` ("Tomorrow's weather") has no "Game decides" entry, and choosing one stores a plan in the save that is re-applied every new day, every tick on the host, with no master switch. Rows 2 to 7 do have "Game decides" | `time.weather.useplan` and entry 0 "Game decides" in `time.weather` | Use weather plan / Tomorrow's weather | On (the plan is empty until set) |

### Settings and title screen
| file:line | what runs | why it cannot be turned off | suggested key | label | default |
|---|---|---|---|---|---|
| `Framework/TitleScreen.cs:95-134` (draw, click), ctor `:37-46` | A "Settings" button added above the vanilla title buttons, capturing the click | No switch. It is also the only way to the title options (Skip intro, Quiet title, Loading speed) and add-on title pages | `settings.titlebutton` | Settings button on title screen | On (needs a way back, e.g. the Settings page or the GMCM entry) |
| `Framework/TitleScreen.cs:243` | Skip the intro | Turning it Off sets `SkipSplashScreens = Opt.SkipIntro \|\| SkipSplashScreens`, so it stays on until the game restarts | none (bug) | n/a | Restore the original value |
| `ModEntry.cs:361-367` (Reset), `:339` (preset Load); keys read as `Val(key, 1)` in `InfoModule.cs:60,90,105,111`, `InfoHud.cs:42-43`, `InfoXp.cs:67,74,183,186,236`, `InfoItemCard.cs:29-32`, `InfoSocial.cs:20-21`, `InfoAnimals.cs:27,40,71`, `InfoHover.cs:74,100` | "Turn everything off" | It replaces the settings with an empty object, so all keys with a default of 1 come back ON, which contradicts the row's "set every toggle back to normal". A preset saved before a key existed does the same | n/a | Turn everything off | Reset must write explicit 0 for every default-on key, or those keys must default to Off |
| `ModEntry.cs:276-279, 516-524` | G-Core button and Calendar / Help Wanted / Orders buttons in the vanilla pause menu | Both have switches but default ON | `settings.gamebutton`, `settings.boardbuttons` | Button in game menu / Calendar and board buttons | gamebutton On (it is the way in), boardbuttons Off |

### Junimos
| file:line | what runs | why it cannot be turned off | suggested key | label | default |
|---|---|---|---|---|---|
| `Features/JunimosJobs.cs:53-122, 394-428` (`UpdateJobs`, `StillThere`) | A Junimo that already has a job | Switching a chore off (Chop trees, Mining, Water, Harvest, Crab pots, Clear debris, Pick up) does not stop jobs in progress or queued up to 1 s: `StillThere` checks only that the target exists. Only the crew master toggle drops jobs | no new key | n/a | In `UpdateJobs`, call `GiveUp` when the job's own chore toggle is now off |
| `Features/JunimosJobs.cs:432-441` with `Features/Patches.cs:111-141, 163-221` | Your tool cheats applied to the crew | The crew's tools use `Game1.player`, so Chain chop (fells up to 40 trees per Junimo hit), One-hit destroy and Ignore tool level also affect them, and Ignore tool level defeats "Match my tools" | `junimos.sharepowers` | Crew uses my tool cheats | Off |
| `Features/JunimosPlannerJobs.cs:30-131`, `JunimosPlanner.cs:485-486` | Starter farm plan | While a plan runs the crew clears weeds, stones, stumps and boulders in the plan area whatever the chore toggles say, and Start plan switches the crew on | `junimos.plan.respect` | Plan respects chore toggles | Off (keeps today's behaviour). Stoppable with Stop plan, so low |
| `Features/JunimosModule.cs:147-153, 211-230` | Outline of the marked area | Drawn for about 5 s with the crew off. Draw only | none | n/a | cosmetic |

### Mines, Tools & Reach
| file:line | what runs | why it cannot be turned off | suggested key | label | default |
|---|---|---|---|---|---|
| `Features/MinesModule.cs:292-308` | Infested floor | `forceInfestedLevel` is never cleared if the jump fails or the day ends, so a later visit to that level, even in another save, can be infested | none (bug) | n/a | Clear on DayStarted and ReturnedToTitle |
| `Features/PowerFeatures.cs:126-164` vs `:499-500` | Dig spots without a hoe | Description says the scythe sweep digs; `ScytheSweep` returns early unless Scythe sweep > 0 or Scythe harvests everything is on | none (text) | n/a | Reword the description |
| `Features/Patches.cs:193-228` | Tool upgrade level raised by Hardness_Prefix | If the original method throws, the raised level leaks (edge case) | none | n/a | Restore in a finalizer |

## 2.2 Always on by design, no switch (judged not to change gameplay)
- All 10 patches in `Patches.cs:46-57`: attached, bodies gated by field (XP quarters != 4, area, scythe, skip grass, one-hit, damage, crit, untouchable).
- `FarmFruit.cs:47` (`TryAddFruit` transpiler): always replaces the limit 3 with `MaxFruitOnTree()`, which returns 3 at default. `FarmFruit.cs:71` draws extra fruit only when a tree holds more than 3. `FruitDayStarted` is a no-op at 1 / 1 / 0.
- `FarmModule.cs:99-101` season scope counter; `FarmQuality` transpiler (returns the input at step 0); `FishingModule` junk and bar patches (Normal = no-op); MinesCombatExtras nesting counter; `MonstersModule` loot patch (only for monsters it spawned); `PlayerExtrasModule` removes only its own custom buff each morning.
- Hotkeys (shockwave, dash, cursor teleport, horse, stash, jump) do nothing unless their feature is on. The minecart key is unbound by default. The F7 menu key, add-on API, autorun.txt developer hook and the one-time welcome message have no effect on play.
- Sliders and choices: every one has an Off or normal value that really disables it (checked: about 90 sliders, choices and toggles on 12 module groups). The new rows too: `farm.fruit.max` 3, `.perday` 1, `.growth` 1, `farm.cave.extra` 0, `fishing.visible.count` (under its toggle), glow Off.

## 2.3 Default-on features (switchable, but every fresh config shows them)
All gated and all fully stop when off, so the only issue is the default and the Reset button (2.1):
- Info & View: Tree and bush info (`info.trees`), Value in world tooltips (`info.prices`), the four Item notes (`info.mark.price/seed/museum/ship`), Social tab extras (`info.social.hearts/gifts`), Icon row and its five sub-icons (`info.iconrow`, `info.icon.tool/robin/berries/island/birthday`; the row also captures left clicks), XP bar, XP numbers, Level-up popup (`info.xp.bar/gain/levelup`, the popup plays a sound), animal markers (`info.animals.pet/produce/bowl`), `friends.mapmarks` (only visible once map heads are on).
- Show fish swimming (`fishing.visible`), Back to G-Core after shopping (`shops.return`, harmless).
- Junimo sub-toggles Pick up items, Own pace each and Trash catches default on but sit under crew toggles that default off.
Info & View default-on may be deliberate (the built-in HUD replaces UI Info Suite). If so keep it, but make Reset write the same defaults and add one "Info & View: all off" button.

## 2.4 One-shot buttons (fine, nothing to switch off)
- Animals: `animals.herd` (Pet & feed, Collect to bag, Collect to chest, Max all), per-animal and per-pet rows, `animals.pets.max`. Farm: Grow now, Grow here, Harvest chest (Mark, Harvest now), Finish construction. Cooking: Open kitchen, Learn all, Undo learned. Items: Open spawner, Upgrade backpack. Machines: Finish everything now, per-type finish. Bundles: Complete room, Complete bundle.
- Friends: Max hearts, per-villager steppers. World: Summon / Go to, Upgrade farmhouse, find text box. Progress: quests, special orders, Qi gems, walnuts, casino coins, island upgrades, Qi room door, museum donate, stardrops. Specials: Rain / Storm / Clear. Time: Set time, Season, Day, Year. Shops: all `shops.open.*` and `shops.menu.*`. Settings: presets New / Load / Overwrite / Delete, Reset.
- Junimos: Mark area, Open map, Start/Stop plan. Mines: Jump to floor, Infested floor, Unlock elevator floors (Dangerous Mines and Skull Cavern are real state toggles). Monsters: Clear, every spawn row. Combat: Blast now, all workshop rows. Player: Restore, All skills, skill steppers, Money, Special items, Appearance, rename, pet breeds, professions, mastery, Custom buff Apply/Clear. Tools & Movement: Minecart ride, Find item / Sort chests, romance and kids. Teleport: Save this spot, waypoints, arrival spot, unlocks, location rows (no hooks at all).

---

# 3. Recommended fixes, in order

1. **Reset button and defaults** (`ModEntry.cs:361-367`): make "Turn everything off" really turn off the ~25 default-on keys (or decide the defaults are Off for fresh installs).
2. **Show fish swimming default Off** (`FishingVisible.cs:55`), attach the glow handler only when the patch succeeded (`:64`), and do not persist an error switch-off silently.
3. **Junimo crew**: drop in-flight jobs when a chore is switched off (`JunimosJobs.cs:53-122`); add `junimos.sharepowers` (default Off) so Chain chop, One-hit and Ignore tool level stop affecting the crew.
4. **Auto gates**: close gates it opened when switched off (`ChoresModule.cs:165-173`).
5. **Railroad re-open** (`BundlesModule.cs:26`): add `teleport.keeprailroad`, or clear the flag when the button is pressed twice.
6. **Weather plan**: "Game decides" in `time.weather`, plus a `time.weather.useplan` master switch.
7. **Title-screen button**: add `settings.titlebutton` (default On) with a route back through the Settings page; fix the Skip-intro revert.
8. **Golden touch**: return early at value 0 in the five hot-path prefixes.
9. **Info & View**: gate the icon-row click on `Game1.displayHUD && !Game1.eventUp`.
10. **Duplicates**: verify N1 against the game (`FruitTree.IsInSeasonHere`), merge N4 into one control, relabel N2, note the cap in N3, cross-link N5. Delete the dead code from 1.1 (two `Place` entries, `world.pick` builder and its Moves line, three stale `Dropped` lines) and the unused hotkey bindings.
11. Small: clear `forceInfestedLevel` (`MinesModule.cs:292-308`), reword the Dig spots description, restore the tool level in a finalizer (`Patches.cs:193-228`), the `DestroyCrop_Prefix` guard.
