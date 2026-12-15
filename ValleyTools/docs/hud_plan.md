# G-Core Info HUD: replacing UI Info Suite

Goal: a player with G-Core never needs UI Info Suite. Every feature it has, done our way:
- reads game data, so expansions (SVE, Ridgeside, East Scarp...) and modded skills work;
- every piece has its own toggle on the Info page;
- settings save right away;
- correct in split-screen.

Background: [uiinfosuite_study.md](uiinfosuite_study.md) and [uiinfosuite_catalog.md](uiinfosuite_catalog.md).

## Our twists (what makes ours better, not a copy)
- **One clickable icon row.** The row sits under the clock, and clicking an icon does something:
  - the tool icon tells you when to pick it up and where;
  - the Robin icon shows what she's building;
  - the berry icon marks the nearest bushes.
  - Each icon can be turned off, and the whole row can sit left or right.
- **Reminders and icons work together.** A morning message and an icon for the same thing (birthdays, Queen of Sauce, the cart) are the same data. Players pick the message, the icon or both.
- **The XP bar knows every skill:** the five vanilla skills, Mastery past level 10, and SpaceCore custom skills (Magic, Cooking, Archaeology...).
- **Ranges for everything that has one:** modded sprinklers too. Overlaps show red, and gaps in sprinkler coverage show in a different colour.
- **Hover marks for whatever is still missing:** museum, shipping, bundles, and also the cooking and crafting collection, reusing what G-Core's Missing page already knows.

## Phases (each one is built, tested in game, and logged in next_changelog.md)

| # | Phase | What | Menu icon names |
|---|---|---|---|
| 1 | Icon row (**done**) | The shared row under the clock, with hover tips, clicks and per-icon toggles. The luck/weather badge stays as it is, with the row underneath. | `iconrow` |
| 2 | Status icons (**done**) | Tool at Clint's (days left / ready), Robin's building or house upgrade, wild berry season (from forage data), Ginger Island weather, and birthday heads that go away once gifted | `toolstatus`, `robinbuild`, `berries`, `islandweather`, `birthdaycake` |
| 3 | XP bar (**done**) | Bar for the current skill, floating "+XP", level-up popup and sound, Mastery and SpaceCore skills | `xpbar`, `xpgain`, `levelup` |
| 4 | More ranges (**done**) | Bee house, Junimo hut, mushroom log, mossy seed, bombs; red overlaps; hold a key to show all | `beerange`, `bombrange` |
| 5 | Hover marks (**done**) | "Museum wants this", "not shipped yet", stack price, and the crop's sell price when hovering seeds in a shop | `museummark`, `shipmark`, `seedprice` |
| 6 | Social tab (**done**) | The next heart drawn partly filled, and a gifted-today mark | `heartfill`, `giftmark` |
| 7 | Calendar and board anywhere (**done**, as side buttons) | A button on the inventory tab, and hotkeys for the calendar and Help Wanted | `billboard` |
| 8 | Animal markers (**done**) | Hand over unpetted animals and pets; bubble when produce is ready | `petmarker`, `producebubble` |
| 9 | Map extras (**done**) | Grey heads for villagers you've talked to today; a quest marker on daily-quest targets | `mapmarks` |

Already covered by G-Core:
- luck;
- tomorrow's weather;
- Queen of Sauce, cart and birthday reminders;
- crop, machine and tree hover;
- sell price;
- bundle hints;
- villagers on the map;
- skip intro.

**Menu icons:** all 20 are made (tools/sheets/sheet18.png and sheet19.png).

## Rules for every phase
- HUD drawing uses the game's own sprites at run time (items, Robin's sprite, weather), like G-Core's GameIcons; nothing from the game is copied into our files.
  The menu icons are our own ChatGPT-made art, cut with `tools/cut_sheet.py`.
- Hide during events, cutscenes, map screenshots and when the HUD is off.
- Every row gets an icon, a description, keywords and a test in test_checklist.md.
- No Harmony unless a phase can't be done without it (the Social tab may need a draw hook).
