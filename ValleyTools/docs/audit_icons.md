# Audit: icons for the mod settings pages (read-only)

Source: `Features/ExpansionSettings.cs` (the 4th string of each `Setting`, and each `Group`). I checked every named icon against `assets/`: **all of them exist** (no broken names). Existing-icon suggestions below were found by grepping asset names; I did not view the images, so check the look before reusing one.

Rule I used: a row needs its own icon only if it is a *different feature* from the rest of its page. Sub-options ("X: music", "X: monsters", "Befriend: X", "Rivals: X", column/row pickers) should keep their parent's icon. **Music** and **sound** rows (11 on the Weather page, plus 3 more elsewhere) are a special case: they are one repeated concept, and `set_music` / `tractor_sound` already exist, so reuse them.

## 1. Icons that are plainly wrong

| Page | Row | Has | Problem | Fix |
|---|---|---|---|---|
| Storms | Blizzard, Blizzard: slows you, Blizzard: thickness | `ww_hotcold` | Hot/cold icon on a snow storm | new `ww_blizzard` (sheet A) |
| Look & sound | Snow style | `ww_hotcold` | Same | new `ww_snow` (sheet A) |
| Heat & mist | Mist, Mist: music | `ww_look` | "Look" icon on a weather row | existing `sve_mist` (music row: `set_music`) |
| SVE > Other | Light Badlands, Light Highlands | `sve_mist` | Mist icon on a low-memory option | new `sve_light` (sheet C) |
| Tractor > Tools it uses | Milk pail, Shears | `wateringcan` | Watering can for animal tools | new `tr_milkpail`, `tr_shears` (sheet B) |
| Tractor > Tools it uses | Slingshot | `swordplus` | Sword icon on a slingshot | new `tr_slingshot` (sheet B) |
| Tractor > Tractor | Show its reach | `tractor` | Same as the page | existing `farmranges` |
| SVE > Kitchens | New farmhouse kitchens | `sve_look` | Generic | new `sve_kitchen` (sheet C) |
| SVE > Other | Mature events | `sve_portrait` | Looks like a portrait toggle | new `sve_mature` (sheet C) |
| SVE > Look | Seasonal touches | `sve_fence` | The row covers roofs, signs and plants, not just fences | existing `season` |

## 2. Existing icons that already fit (cheap: change the string only)

| Page | Row | Use |
|---|---|---|
| Weather (all pages) | every "…: music" row | `set_music` |
| Weather (all pages) | every "…: sound" row | `tractor_sound` |
| RSV > Story & people | Villagers on the map | `villagermap` |
| RSV > Story & people | Villagers at festivals, Bigger festival maps | `festival` |
| RSV > Cable car & map | Ridgeside music | `set_music` |
| RSV > Cable car & map | Ridgeside map button | `mapmarks` |
| RSV > Cable car & map | Seasonal Ridgeside map | `season` |
| RSV > Odd jobs | Watering / Fence fixing / Petting | `wateringcan` / `fence` / `petpet` |
| ES > Farm & map | East Scarp music | `set_music` |
| ES > Farm & map | Town map | `sve_map` |
| ES > Crops & farm cave | Giant chocofruit | `giantcrop` |
| ES > Crops & farm cave | Trapdoor / exit pickers | `cavepool` (keeps the farm-cave look) |
| Tractor | Show its reach | `farmranges` |
| Automate | Check every | `timespeed` |
| Junimo huts | Seeds | `seedbag` |
| AGE > General | Guild members at festivals | `festival` |
| AGE > General | Guild music | `set_music` |
| AGE > General | Nyapu portraits | `sve_portrait` |
| AGE > Monster basement | Entrance on the farm | `farmsign` |
| Aquarium | Nyapu portraits | `sve_portrait` |
| Witch Swamp | Swamp water look | `tile_water` |
| SVE > Other | Game's own JojaMart stock | `joja` |
| SVE > Kitchens | Alternative machines | `machines` |
| Heat & mist / Look | Fog colour, strength, speed | `sve_mist` |

## 3. New icons needed, ranked

### Rank 1: Weather Wonders (the biggest win: ~36 rows, every one currently looks alike)

**Sheet A, 16 icons (4×4).** One per feature, 16 x 16 style like the other `ww_*` icons. Sub-rows (debris, slows you, hurts you, growth, luck, etc.) inherit their parent.

| # | File name | Picture | Rows it serves |
|---|---|---|---|
| 1 | `ww_drizzle` | light rain: a small grey cloud with 3 thin drops | Drizzle |
| 2 | `ww_cloudy` | a plain grey cloud, no rain | Cloudy days |
| 3 | `ww_deluge` | a dark cloud pouring heavy rain, a puddle below | Deluge (+ debris) |
| 4 | `ww_mud` | a brown rain cloud over a brown puddle | Muddy rain (+ fertilizes) |
| 5 | `ww_acid` | a green cloud with green drops and a bubble | Acid rain (+ kills crops) |
| 6 | `ww_rainsnow` | a cloud with a blue drop and a white snowflake side by side | Rain-snow mix |
| 7 | `ww_blizzard` | a swirl of white snow with wind lines | Blizzard (+ 2 sub-rows) |
| 8 | `ww_hail` | a cloud with white round hailstones | Hailstorm (+ hurts you) |
| 9 | `ww_drylightning` | a yellow bolt from an orange sky, no rain | Dry lightning |
| 10 | `ww_quake` | a cracked brown ground with a zig-zag | Earthquakes |
| 11 | `ww_heat` | a red-orange sun with wavy heat lines | Heatwave (+ 4 sub-rows) |
| 12 | `ww_bloodmoon` | a red full moon with a bat | Blood moon (+ monsters, weaker) |
| 13 | `ww_bluemoon` | a blue crescent moon with sparkles | Blue moon (+ luck) |
| 14 | `ww_harvestmoon` | a large orange moon over a wheat ear | Harvest moon (+ growth, skills) |
| 15 | `ww_wind` | three curved wind swirls with a leaf | Wind gusts |
| 16 | `ww_snow` | a single white snowflake | Snow style |

Then change the groups: Rain keeps `ww_rain`, Storms `ww_storm`, Blood moon page `ww_bloodmoon`, Blue & harvest moon page keeps `ww_moon`.

### Rank 2: Tractor and Automate (clear misfits and useful distinctions)

**Sheet B, 9 icons (3×3).**

| # | File name | Picture | Rows |
|---|---|---|---|
| 1 | `tr_milkpail` | a metal milk pail with a white splash | Milk pail |
| 2 | `tr_shears` | a pair of open shears | Shears |
| 3 | `tr_slingshot` | a wooden slingshot with a pebble | Slingshot |
| 4 | `tr_fertilizer` | a brown sack with a green sprout | Fertilizer (Tractor + Junimo huts) |
| 5 | `tr_artifact` | a dirt patch with a worm squiggle and an X | Hoe: artifact spots, Hoe: seed spots |
| 6 | `tr_ginger` | a tan ginger root | Hoe: ginger |
| 7 | `au_moss` | a clump of green moss on bark | Collect tree moss, Scythe: tree moss |
| 8 | `au_fairydust` | a small bottle of pink sparkling dust | Fairy dust: min time |
| 9 | `jh_gem` | a cut purple gem | Junimo huts: Gems |

### Rank 3: Other mod pages

**Sheet C, 16 icons (4×4).**

| # | File name | Picture | Rows |
|---|---|---|---|
| 1 | `rsv_tourist` | a hotel bell with a small suitcase | Hotel tourists |
| 2 | `rsv_bus` | a small green bus from the front | Better bus stop |
| 3 | `es_goat` | a white goat head with horns | Goat look |
| 4 | `es_obelisk` | a tall dark-stone obelisk with a glow | Obelisk style |
| 5 | `es_tidepool` | a blue pool among rocks with a starfish | Walk on tide pools |
| 6 | `es_outfit` | a folded shirt with a bow | Festival outfits |
| 7 | `order_board` | a wooden board with two pinned notes | Special orders (ES), Order board background (Aquarium) |
| 8 | `es_trapdoor` | a wooden floor hatch, open | Trapdoor rows (alternative to `cavepool`) |
| 9 | `sve_wine` | a wine bottle and a grape bunch | Empty winery |
| 10 | `sve_kitchen` | a stove with a pot and steam | New farmhouse kitchens |
| 11 | `sve_mature` | a round badge with "18" | Mature events |
| 12 | `sve_light` | a feather | Light Badlands, Light Highlands |
| 13 | `aq_legendary` | a gold-outlined fish with a sparkle | Legendary fish animated |
| 14 | `aq_eel` | a red-orange eel in a flame | Spicy lava eel animated |
| 15 | `dl_palette` | a paint palette with a green swamp tint | Swamp colour, Darker light |
| 16 | `dl_hedge` | a short green hedge archway | Path to the Forbidden Maze, Skip the Forbidden Maze |

### Rank 4 (optional)

**Sheet D, 4 icons (2×2).** Only if the player would otherwise mistake the three difficulty toggles.

| # | File name | Picture | Rows |
|---|---|---|---|
| 1 | `sve_maze_hard` | a hedge archway with a red skull | Harder Forbidden Maze |
| 2 | `sve_cavern_hard` | a cave mouth with red eyes | Harder Highlands cavern |
| 3 | `sve_badlands_hard` | a red-brown cliff with a skull | Harder Crimson Badlands |
| 4 | `es_noperfect` | a gold star with a red slash | Leave out of perfection |

## 4. Rows where the shared icon is fine (no change)

- ES Friends ("Befriend: X", 7 rows), ES Romance (9 rows), Aquarium special-order rows, Monster basement door column/row pickers.
- Tractor Axe and Pickaxe pages (about 28 rows). They are "what does the tool do to X" rows, and the label already says it. If you want one more upgrade, use `bushgrow`/`treeinfo`/`boulder`/`ladder`, but I'd skip it.
- Tractor reach, speed and pick-up range (`tractor`, `speed`, `magnet`), Garage price (`money`).
- SVE fences (3 rows), Galdoran menus (2 rows), SVE bundles (2 rows), Grove warp column/row.

## 5. Order of work

1. Do the **string-only fixes** in section 2 (about 25 rows, no new art). This includes the wrong-icon fixes `sve_mist` for Mist, `farmranges` for Show its reach, and `season` for Seasonal touches.
2. **Sheet A** (weather, 16). It covers about 36 rows and fixes two wrong icons.
3. **Sheet B** (tractor/automate/huts, 9). It fixes three wrong icons.
4. **Sheet C** (16). Do 1–7, 10–12 first. 8, 9, 13–16 are lower value.
5. **Sheet D** (4), optional.
