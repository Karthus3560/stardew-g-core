# UI Info Suite 2 v2.3.7: feature catalog

Reference notes for G-Core. Source: `Stardew Valley/_reference/UIInfoSuite2/UIInfoSuite2/`, about 8,800 .cs lines.
Manifest `Annosz.UiInfoSuite2`, minimum SMAPI 4.0.5. Everything below is in our own words; no code was copied.
See [uiinfosuite_study.md](uiinfosuite_study.md) for the comparison with G-Core.

## Architecture
- **Entry**
  - Hooks ReturnedToTitle, SaveLoaded, Saved and GameLaunched.
  - Display.Rendering resets the icon row every frame.
  - If Deluxe Journal is installed, it leaves room for the quest-log button.
  - On launch it registers a level-up sound (assets/LevelUp.wav), its GMCM page, and the Custom Bush API.
- **Options**
  - Global `config.json`:
    - options tab on/off;
    - "default settings from this save";
    - calendar key B, billboard key H;
    - range keys LeftCtrl, and LeftCtrl+LeftAlt for all.
  - Per-save feature toggles live in `data/<SaveFolder>.json`.
    - They load on SaveLoaded and are written only on Saved, so changes made before quitting without sleeping are lost.
    - Split-screen players share one set.
- **Event pattern:** each feature has `ToggleOption(bool)`, which unhooks every handler and re-hooks the ones it needs. Child options are greyed out while their parent is off.
- **Icon row**
  - Icons stack right to left under the clock:
    - x = play-area width − 70 − 48 × (icons so far);
    - y = 290 with zoom buttons, else 260;
    - another 65 px left when the quest-log button shows.
  - Icons are 40×40, and hover text uses the game's hover box.
  - Drawing is skipped during events, viewport freezes, map screenshots and hidden HUD.
- **No Harmony patches.**
  - One reflection call reads the private CommunityCenter `bundlesIngredientsInfo`.
  - `DataCache` and `Reflector` are unused.

## 1. Options tab
- An extra tab after Exit in the Esc menu: a scrolling page of checkboxes.
- It is injected into `GameMenu.pages` with workarounds for the map page and window resizing.
- The per-save toggles exist only here, not in GMCM.

## 2. Icon row
Hosts features 3 to 10 (see Architecture).

## 3. Luck of the day
- Dice icon, coloured by `DailyLuck`:
  - above 0.07, or 0.02 to 0.07: good (green);
  - −0.02 to 0.02: neutral;
  - exactly 0: white;
  - −0.07 to −0.02, or below −0.07: bad (grey, faded).
- An option shows the exact value instead.
- Always shown.

## 4. Weather tomorrow
- Shows for rain, storm, snow and green rain; hidden for sun, wind, festival and wedding.
- Source: the host reads `Game1.weatherForTomorrow`, and farmhands read the net world state, run through `getWeatherModificationsForDate`.
- A second icon with a parrot shows Ginger Island's forecast once Willy's boat is fixed.
- The icon is built from the game's sprite sheets plus its own frame image.

## 5. Queen of Sauce
- TV icon on days 7, 14, 21, 28 and 3, 10, 17, 24, after day 5 of play, if you don't know the recipe. It hides once learned.
- **Hack:** it calls the TV's protected `getWeeklyRecipe()`, which can teach the recipe, so it removes the recipe again if one was added.

## 6. Tool upgrade status
- Icon of `toolBeingUpgraded`, with hover "N days" or "ready" from `daysLeftForToolUpgrade`. Includes the trash-can upgrade.
- Local player only.

## 7. Robin's building
- Robin's face. Shows `daysUntilHouseUpgrade` first, then `GetBuildingUnderConstruction()` (the larger of construction and upgrade days).
- Refreshes every second while you're in Robin's shop.

## 8. Seasonal berries
- Hard-coded dates: Salmonberry spring 15–18, Blackberry fall 8–11, Hazelnut fall 15+ (optional).
- Ignores modded forage.

## 9. Traveling merchant
- Cart icon when `Forest.ShouldTravelingMerchantVisitToday()`.
- Optionally hidden after you open a non-hat shop in the Forest. That "visited" state isn't saved.
- Night Market and Desert Festival aren't covered.

## 10. Birthdays
- One head icon per villager whose birthday it is and whom you've met.
- Optionally skipped at max hearts.
- Removed once `GiftsToday > 0`.

## 11. Experience bar, XP gain and level-up
- **The bar** sits bottom-left and shows the skill icon, the level and the fill. Hovering it shows earned/needed.
- **Which skill:** guessed from the held tool. A rod is Fishing, a pickaxe Mining, a weapon (not the scythe) Combat. On the farm without an axe it's Farming; anything else is Foraging.
- **Level thresholds:** 100, 380, 770, 1300, 2150, 3300, 4800, 6900, 10000, 15000. At level 10 the bar hides unless Level Extender is installed.
- **"Exp N" text** floats above the player; the text is hard-coded English.
- **Level-up popup** appears with its own sound.
- **Gaps:** no Mastery, no Luck skill, no SpaceCore skills, and the fade timing depends on frame rate.

## 12. Crop / machine / tree tooltips
- Hover box at the cursor (or the grab tile on a gamepad), checked every 4 ticks.
- **Buildings:** input and output chests, such as the Mill.
- **Machines:** big craftables with something inside. Shows the item, then hours and minutes; past 1600 minutes it shows days. Casks show days left. Crab pots aren't covered.
- **Crops:**
  - days left (sum of phase days);
  - name (wild seeds handled);
  - watered;
  - fertiliser, with Ultimate Fertilizer stacks.
- **Trees:** type, stump, stage n/5 and fertilised.
- **Fruit trees:** days to mature, then each fruit's next day from its conditions.
- **Tea bushes:** mature at 20 days, fruit from day 22.
- **Custom Bush** support.
- **Bugs:**
  - drop chance prints a literal "2F";
  - Custom Bush always counts to day 22;
  - only the first fruit is used.

## 13. Effect ranges
- Tile overlay, white with red where ranges overlap.
- **When it shows:**
  - while holding a scarecrow, sprinkler, bee house, mushroom log, mossy seed, or bomb (optional);
  - when pointing at a Junimo hut;
  - with Ctrl / Ctrl+Alt held over a placed item (optional).
- **Ranges:**

  | Item | Range |
  |---|---|
  | Junimo hut | square, 8 |
  | Bee house | circle 4.19, plus 5 along the axes |
  | Scarecrow | the game's radius (9, deluxe 17) |
  | Sprinkler | the game's own sprinkler tiles |
  | Mushroom log | square, 7 |
  | Mossy seed | square, 5 |
  | Cherry bomb | circle, 3.39 |
  | Bomb | circle, 5.52 |
  | Mega bomb | circle, 7.45 |

- **Bugs:**
  - turning the main option on or off overwrites the Ctrl option;
  - the scarecrow "show all" mask is wrong;
  - held-key ranges probably only flash.

## 14. Item hover extras
- **What it shows:** a side box next to the game's tooltip with:
  - unit and stack sell price;
  - harvest price for seeds and saplings;
  - Gunther's head if the museum wants it (`isItemSuitableForDonation`);
  - a shipping-bin icon if not shipped yet (fish and skill books excluded);
  - a coloured bundle banner if a bundle still needs it.
- **Where it works:** toolbar, inventory and chest menus only.
- **Bugs:**
  - the bundle-name cache never refreshes;
  - the "items required for bundles" option exists but does nothing;
  - it creates a fake Gunther if he's missing.

## 15. Shop harvest prices
In any shop, hovering seeds shows a box with the crop's base sell price.

## 16. Accurate hearts
- On the Social tab, the next heart is partly filled: 4×4-pixel blocks, 12.5 friendship points each.
- The Social tab index (2) is hard-coded.

## 17. Today's gifts
- Grey gift mark on Social tab rows when gifted today and fewer than 2 gifts this week.
- So a second weekly gift given today shows no mark.

## 18. Villagers on the map
- Heads on the map at their world-map spot, same region only:
  - grey once you've talked to them today;
  - a quest mark if a daily quest targets them;
  - hovering lists the names.
- The Social tab gets "track on map" checkboxes.
- **Compatibility:**
  - turned off when NPC Map Locations is installed;
  - skips Ridgeside's own map.
- **Multiplayer:** only the host sees correct positions.
- **Bug:** the checkbox loop has no bounds check.

## 19. Animal markers
- A bobbing hand over unpetted farm animals and pets.
- A thought bubble with the produce when it's ready to collect (truffles excluded).
- Optionally hidden at max friendship.

## 20. Calendar and billboard
- A billboard picture on the inventory tab: the left half opens the Calendar, the right half the Help Wanted board.
- Keys B and H when free.
- Moved for Bigger Backpack.
- **Hack:** it sets an empty daily quest objective to "wat?" to avoid a crash.

## 21. Skip intro
Esc on the title intro jumps to the buttons. Always on.

## 22. GMCM page
Only the global settings (tab on/off, default-save template, keybinds), not the feature toggles.

## Cross-cutting
- **Split-screen:** Robin, merchant, berry, weather, Queen of Sauce and villager-map state are shared between screens. Options load and save on screen 0 only.
- **Unused code:** DataCache, Reflector, the ShowItemsRequiredForBundles option, and the sprinkler enum cases.
