# UI Info Suite 2: what's in it, and what G-Core should take

Source studied: UI Info Suite 2 v2.3.7 (Annosz, latest release, Nov 2024), cloned read-only to
`Stardew Valley/_reference/UIInfoSuite2` (outside the repo). 22 features, about 5,000 lines of feature code.
The full per-feature notes (exact thresholds, data sources, bugs) are in [uiinfosuite_catalog.md](uiinfosuite_catalog.md).

**Licence:** the repo has no licence file, so its code is all-rights-reserved by default. We learn the ideas and
the game data each feature reads, and write our own code. Nothing is copied.

## Side by side

| UI Info Suite feature | What it does | G-Core today | Verdict |
|---|---|---|---|
| Luck icon | Dice icon under the clock, coloured by today's luck; hover for the spirits' message | Luck and weather badge (Info > Daily notes) | **Have** |
| Weather tomorrow | Icon for rain/storm/snow/green rain tomorrow, plus a second one for Ginger Island | Same badge, now with modded weather; no island forecast | **Small gap:** add Ginger Island |
| Queen of Sauce | TV icon on Sundays/Wednesdays when the recipe is new to you | Queen of Sauce reminder (message) | **Have** (message, not icon) |
| Traveling cart | Cart icon on cart days, optionally hidden once you've shopped | Traveling Cart reminder | **Have** |
| Birthdays | One head icon per villager with a birthday, gone once gifted | Birthday reminder, grouped for shared days | **Have** (message); the "gone once gifted" icon is nicer |
| Tool upgrade status | Icon of the tool at Clint's, hover "2 days left" / "ready" | Nothing (only instant upgrades) | **Gap** |
| Robin's building | Robin icon while a building or house upgrade is under way, with days left | Nothing (only "Finish construction") | **Gap** |
| Seasonal berries | Icon on Salmonberry (Spring 15-18) and Blackberry (Fall 8-11) days, Hazelnut optional | Nothing | **Gap** (easy) |
| Experience bar | Bar for the skill you're using, "+Exp" floating text, level-up popup and sound | Only an XP multiplier | **Gap** (biggest one) |
| Crop / machine / tree tooltips | Hover a crop, machine, tree, tea bush: days left, fertiliser, contents | Crop, machine, tree and bush info on hover, with sell prices and Custom Bush | **Have, better** (theirs has bugs we don't) |
| Effect ranges | Highlights tiles for sprinklers, scarecrows, bee houses, Junimo huts, mushroom logs, mossy seeds, bombs; overlaps in red | Sprinkler and scarecrow ranges | **Partial:** add bee house, Junimo hut, mushroom log, mossy seed, bombs, red overlap |
| Item hover extras | Sell price and stack price, harvest price for seeds, Gunther head if donatable, shipping-bin icon if not shipped yet, bundle banner | Sell prices on hover and bundle hints on items | **Partial:** add "museum wants this" and "not shipped yet" marks, and stack price |
| Shop harvest price | In shops, hovering seeds shows what the crop sells for | Not found | **Gap** (easy) |
| Accurate hearts | Social tab draws the next heart partly filled | Nothing | **Gap** |
| Today's gifts | Small gift mark on the Social tab for villagers gifted today | Gift tastes on hover; no mark | **Gap** (easy) |
| Villagers on the map | Heads on the map tab, grey if already talked to, quest marker | Villagers on the map | **Have** (check the grey/quest marks) |
| Animal markers | Hand icon over unpetted animals and pets; bubble with produce ready | Auto-pet & collect, Pet & feed animals | **Gap** for the markers (for people who pet by hand) |
| Calendar and billboard anywhere | Button on the inventory tab plus B/H keys | Nothing | **Gap** (easy) |
| Skip intro | Esc on the intro jumps to the title buttons | Title screen feature | **Have** |
| Options tab in the Esc menu | Its own tab of checkboxes, saved per save | G-Core's F7 menu | **Have** (different, ours is fuller) |

## What we'd build (proposal, nothing started)

Everything new goes on G-Core's own Info page, with one toggle each, like the rest of G-Core.

1. **A shared icon row under the clock.** Most gaps are small HUD icons, so one row they all share comes first.
   Our existing luck/weather badge would move into it. Learned from theirs:
   - it leaves room for the quest-log button;
   - it hides during events, cutscenes and map screenshots;
   - each icon gets a hover tip.
2. **Icons:** tool at Clint's, Robin building, wild berries (read from forage data, so it works with modded forage and not
   just their fixed dates), Ginger Island weather, and optionally birthday heads that vanish once you've given a gift.
3. **Experience bar**, with "+XP" text and a level-up popup. It should cover all five skills, Mastery past level 10,
   and SpaceCore custom skills (they skip all three).
4. **Effect ranges** extended to bee houses, Junimo huts, mushroom logs, mossy seeds and bombs, with overlaps in red.
5. **Hover marks:** a museum mark, a "not shipped yet" mark, stack price, and the harvest price for seeds in shops.
6. **Social tab:** partly filled next heart and a gifted-today mark.
7. **Calendar and billboard** from the inventory tab and on hotkeys.
8. **Animal markers** for unpetted animals and ready produce.

### Their mistakes to avoid
- Fixed dates and names everywhere (berries, tree types, Robin's sprite). Ours should read game data, so SVE,
  Ridgeside and the rest work.
- Bugs:
  - fruit-tree drop chance prints "2F";
  - modded bushes always count to day 22;
  - the bundle cache never refreshes;
  - the map checkbox loop can go out of range.
- The Queen of Sauce check calls the TV, which can teach you the recipe, and then removes it again.
  We already read the recipe data directly.
- Options are saved only when you sleep. G-Core saves at once.
- Split-screen: several icons share one state across both screens.
