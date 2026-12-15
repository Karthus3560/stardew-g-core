# Stardew G-Core: duplicate options and missing custom icons (audit)

Read-only audit of `ValleyTools/` (2026-12-15). Nothing was changed. Every `Toggle/Slider/RowToggle/new …Option(...)` call in `Features/*.cs` and `ModEntry.cs` was parsed (312 call sites, including rows generated per villager, animal, pet, recipe, shop, machine, waypoint and add-on), then the final page of each row was worked out from `Framework/MenuLayout.cs` (Moves and Dropped) and each icon was checked against `assets/*.png`.

## Counts

| | |
|---|---|
| Option call sites scanned | 312 |
| Real duplicate groups (same behaviour, different rows) | **3** (D1, D2, D3) |
| Overlap groups worth merging or relabelling | **7** (D4 to D10) |
| Already hidden duplicates whose dead code is still there | 3 (D11) |
| Looked at and judged NOT duplicates | 14 (section 1.4) |
| Rows with a custom PNG that exists | 266 of 312 |
| Rows with NO icon at all (blank slot) | **2** (`world.npc`, `settings.boardbuttons`) |
| Rows showing a game item sprite (`item:(...)`) where a custom icon is wanted | **19** rows (about 35 sprites) |
| Rows with an icon name that has no PNG, or a `IconOr(...)` whose first choice has no PNG | **0** (every first choice exists; fallbacks never trigger today) |
| Rows that reuse one PNG for clearly different options | **113** (listed in the table; 56 PNG names are shared) |
| Rows whose option icon is a vanilla `mouseCursors` sprite | 0 (vanilla portraits and sprites only appear as listed in 2.2 and 2.3) |
| New icon names suggested in the table | 149 |
| Unused PNGs already in `assets/` (free to reuse) | 30 (see 2.4) |

Notes on how icons work, so the report is read correctly:
- A row's icon is `Icon =` / `icon:` on the option, else `RowIcons.For(id)` (`Framework/RowIcons.cs`, used for the Player, Time, Tools, Combat, Movement and Settings rows).
- `Ui.IconAt` draws a PNG named `<name>.png` (or `<name>_s.png` at 32px or less). If no PNG exists nothing is drawn: the slot stays blank. `item:(O)...` and `portrait:Name` draw a game sprite instead (`Framework/GameIcons.cs`; its `Items` map is empty today).
- All 235 icons have both a 48px and an `_s` file, and every name in `RowIcons.cs` has a PNG.

---

# 1. Duplicates

Pages below are the final pages after `MenuLayout`, not the file the row is written in.

## 1.1 Real duplicates (same behaviour, different rows): remove one

### D1. Story items given twice: Special items vs Unlocks (Progress page > Unlocks)
Both rows are moved into Progress > Unlocks by `MenuLayout` (`player.special.` and `tp.unlock.`), so the player sees two rows that do the same thing back to back.

| Same effect | Row A | Row B |
|---|---|---|
| Skull Key (`hasSkullKey = true` and quest 19) | `Features/PlayerFeatures.cs:143` `player.special.skullkey` "Skull Key" | `Features/TeleportFeatures.cs:537` `tp.unlock.skull` "Skull Cavern" |
| Rusty Key (`hasRustyKey = true`) | `Features/PlayerFeatures.cs:131` `player.special.rustykey` "Rusty Key" | `Features/TeleportFeatures.cs:545` `tp.unlock.sewers` "Sewers" |
| Dark Talisman effect (railroad statue gone) | `Features/PlayerFeatures.cs:159` `player.special.darktalisman` "Dark Talisman" (sets `hasDarkTalisman` only) | `Features/TeleportFeatures.cs:581` `tp.unlock.witch` "Witch's Hut" (its own text says "as the Dark Talisman does", plus the goblin guard) |

Recommendation: keep the `player.special.*` rows (they are named after the item, and it is where players look for keys) and delete `tp.unlock.skull` and `tp.unlock.sewers` from `Places()` (`TeleportFeatures.cs:537-548`). Keep `tp.unlock.desert, island, railroad, woods, quarry`. Keep `tp.unlock.witch` (it does more than the talisman) but say in its description that it includes the talisman. Add `tp.unlock.skull -> player.special.skullkey` and `tp.unlock.sewers -> player.special.rustykey` to `MenuLayout.FavouriteAliases`. This also frees the `skull` and `key` icons from being used twice in the same list.

### D2. Two ways to pick the villager that Summon and Go to act on (Villagers page > Find & control)
- `Features/WorldModule.cs:193` `world.find` "Find villager": type a name; Enter goes to them, Shift+Enter summons, Tab next match. Calls `WorldVillagers.Find/Submit`.
- `Features/WorldModule.cs:201` `world.pick` "Villager": a dropdown of the same villagers, bound to `WorldVillagers.SelectedIndex/Select`.
- `Features/WorldModule.cs:207` `world.npc` "Selected villager": the Summon / Go to buttons for whoever either of the two selected.

Both rows write the same `SelectedIndex`, so they are two controls for one value, and `world.npc` already repeats the name in its label. Recommendation: keep `world.find` (it is the faster one and has the keyboard shortcuts) and make `world.pick` part of it (arrow keys or a small dropdown arrow at the end of the text box), leaving two rows: the finder and the Summon/Go to buttons. If that is too much work, at least drop `world.pick` and let `world.npc` show the match.

### D3. Birthday message and Birthday faces say the same thing (Info & View)
- `Features/InfoModule.cs:130` `info.birthdays` "Birthday reminder": each morning a HUD message names today's birthdays and the loved gifts you carry (`InfoDaily.cs:127-160`).
- `Features/InfoModule.cs:133` `info.birthdaystomorrow` "Also tomorrow's birthdays": adds tomorrow to that message.
- `Features/InfoHud.cs:317` `info.icon.birthday` "Birthday faces": a face in the HUD icon row for every birthday villager until you gift them, tooltip lists loved gifts you carry (`InfoHud.cs:278-296`).

Today's birthday plus loved gifts is told twice (once as a message, once as a face). Recommendation: keep the faces (persistent, disappears when gifted) and merge the message pair into one `ChoiceOption` "Birthday message: Off / Today / Today and tomorrow", replacing two rows with one. Related surfaces that show a birthday cake and are fine to keep because they sit in other places: `friends.mapmarks` (cake on the map head, `VillagerMap.cs:48-57`), `info.social.gifts` (cake on the Social tab, `InfoSocial.cs:62`), the Missing page birthday rows (`MissingModule.cs:290`).

## 1.2 Overlaps worth merging, relabelling or ordering

### D4. Animal care buttons repeat each other (Animals page)
- `Features/AnimalsModule.cs:101` `animals.herd` "Every farm animal": Pet all / Collect all (into your bag) / Max all.
- `Features/AnimalsModule.cs:121` `farm.animals.care` "Pet & feed animals": pets and feeds every animal.
- `Features/AnimalsModule.cs:140` `farm.animals.collect` "Collect into harvest chest": pets and moves produce into the chest.
- `Features/AnimalsModule.cs:136` `farm.animals.autocollect` + `.hourly` `Features/AnimalsModule.cs:138`: the same collect, automatic each morning or hour.
- `Features/AnimalsModule.cs:132` `farm.animals.happy` "Animals always happy": toggle that keeps full friendship, happiness and fullness, the same end state as Max all.
- `Features/AnimalsModule.cs:175` `animals.pets.max` "Pet friendship > Max" plus the `Max` button on every per-pet row (`AnimalsModule.cs:226`), and `animals.pets.pet` `Features/AnimalsModule.cs:173` (pet your pets each morning).

Recommendation: fold `farm.animals.care` and `farm.animals.collect` into the single `animals.herd` row as extra buttons (Pet, Feed, Collect to bag, Collect to chest, Max). Keep the two toggles (automatic) and the pet rows. Mention in the `farm.animals.happy` description that Max all is its one-shot version.

### D5. Fishing minigame helpers that cancel each other (Fishing page)
`fishing.autoreel` `Features/FishingModule.cs:200` ("green bar follows the fish, every catch perfect"), `fishing.instantcatch` `Features/FishingModule.cs:201` ("caught as soon as the minigame opens") and `fishing.auto` `Features/FishingModule.cs:169` (which "reels perfectly" itself) all remove the minigame. With Instant catch on, Auto-reel, bar size, fish speed and the two meter sliders are most likely moot (I did not trace the patch order). Recommendation: one `ChoiceOption` "Minigame: Normal / Auto-reel / Instant catch" (Auto fishing stays its own toggle), and grey out the bar/meter sliders when it is not Normal. Junimos fishing (`junimos.fish`, `JunimosFishing.cs:590`) is a separate feature (crew fishes, catches don't count) and is not a duplicate.

### D6. Infinite health vs Untouchable (Player / Combat)
`player.health` "Infinite health" (`PlayerFeatures.cs:192`, "works like god mode against monsters") and `combat.untouchable` `Features/PowerFeatures.cs:548` ("stronger than infinite health"). One is a strict superset in combat. Recommendation: keep both but put them next to each other, or make a `ChoiceOption` "Damage: Normal / Health stays full / Untouchable" (energy stays separate).

### D7. "Sell price" is used for three different things (labels collide, behaviour does not)
- `Features/InfoItemCard.cs:202` `info.mark.price` "Sell price": note over an inventory, toolbar or chest item.
- `Features/InfoModule.cs:111` `info.prices` "Sell prices on hover": price line inside the crop, tree, bush and machine world tooltips (`InfoHover.cs:103-298`).
- `Features/ItemsModule.cs:173` `items.sellmult` "Sell price" (a x multiplier, now on the Shops page).

I checked the hover code: the world tooltip and the item card never draw on the same hover (`DrawItemCard` only runs for menu/toolbar items; `InfoHover` only for placed things), so no price line repeats. But the player sees "Sell price" twice. Recommendation: rename `items.sellmult` to "Sell price multiplier" and `info.prices` to "Value in world tooltips"; keep all three. `info.mark.seed` ("Harvest price on seeds") and the crop tooltip price are the same figure at different moments (holding the seed vs looking at the plant): fine.

### D8. Bundle hint sits outside its own section (Info & View)
`Features/InfoModule.cs:117` `info.bundles` "Bundle hints on items" is a line of the item notes card (`InfoItemCard.cs:86-104`, `AnyMarkOn` includes it) but its row is in the main Info list while the other four card lines (`info.mark.price/seed/museum/ship`) are in "Item notes" (`ItemCardRows`, `InfoItemCard.cs:198`). Recommendation: move it into `ItemCardRows` so all five notes are together.

### D9. Three ways to get crops watered (Farm / Tools & Reach / Junimos)
`farm.autowater` `Features/FarmExtrasModule.cs:564` (every morning, everywhere), `reach.wateraura` `Features/PowerFeatures.cs:525` (around you while walking), `junimos.water` `Features/JunimosModule.cs:304` (crew waters in the work area), plus `tools.water` (bigger can swing) and `farm.sprinkler` (bigger sprinklers). Different triggers, so not removable, but a first-time player cannot tell them apart. Recommendation: keep, and add one line to each description naming the others ("Other ways: ..."); no code merge.

### D10. Build-instantly options (Farm / Shops)
`farm.build` `Features/FarmModule.cs:314` "Finish construction" (button, finishes what is under way), `farm.instantbuild` `Features/FarmModule.cs:321` "Instant construction" (toggle that does it for every future order), `world.freebuild` `Features/WorldModule.cs:237` "Free buildings" (cost only). The toggle makes the button unnecessary for new orders, but the button still finishes existing ones. Keep all, but put the button directly under the toggle. Same pattern: `items.instantmachines` + `machines.finishnow`.

## 1.3 Already hidden duplicates (D11): delete the dead rows

`MenuLayout.Dropped` already hides these, so players do not see them, but the row builders and icon entries are still compiled:
- `player.speed` (`PlayerFeatures.cs:202`, same `SpeedQuarters` as `move.speed`, `PowerFeatures.cs:572`) and `RowIcons` entry `player.speed`.
- `player.magnet` (`PlayerFeatures.cs:204`, same `MagnetTiles` as `reach.magnet`, `PowerFeatures.cs:518`) and `RowIcons` entry `player.magnet`.
- `specials.morning` (`SpecialsModule.cs:365`, same as Time > Set time 6 AM) and its use of `rewind`.
Recommendation: delete the three builders, the three `RowIcons` entries and the `Dropped` lines; keep `FavouriteAliases` so saved favourites still map. Also `MenuLayout.cs` lists `world.find` twice in `Moves` (harmless, remove one).

## 1.4 Checked and NOT duplicates (so you do not spend time on them)

1. **Villagers on the map.** There is one map overlay only: `friends.mapvillagers` (`Features/VillagerMap.cs:60` via `VillagerMapRow`, `VillagerMap.cs:59`). `friends.mapmarks` is a sub-option of it (greyed unless it is on). No other code patches `MapPage` (grep: only `VillagerMap.cs`). The text finder (D2) goes to a villager; it does not draw them on the map.
2. **Two friendship controls.** `friends.max` `Features/FriendsModule.cs:102` (everyone) and the per-villager `friends.npc.*` steppers (`Features/FriendsModule.cs:135`) are all-vs-one. `friends.nodecay` and `friends.giftsanyday` change rules, not hearts. Only the animals/pets part overlaps (D4).
3. **Two item spawners.** There is exactly one: `items.spawner` `Features/ItemsModule.cs:162`. `monsters.*` spawns monsters, `animals.shop.any` `Features/AnimalsShop.cs:276` unlocks all Marnie stock, `player.special.*` hands out wallet items. `items.freeshop` + the Shops page act as a "free spawner" for shop goods but are a different job.
4. **Two weather controls.** `time.weather` `Features/TimeFeatures.cs:288` (tomorrow), `time.weather.plan{N}` (days 2 and later: `PlanRow` loop starts at 2, `TimeFeatures.cs:298`) and `specials.raindance` `Features/SpecialsModule.cs:355` (change now) do not overlap. `info.badge` and `info.icon.island` only display weather.
5. **Time controls.** `time.set` (6 AM / noon / 6 PM / hour steps) covers the old `specials.morning` (D11). `time.freeze` and `world.freeze` both say "Freeze" but one stops the clock, the other the villagers (relabel only).
6. **Sprinkler range.** `farm.sprinkler` `Features/FarmModule.cs:301` changes the radius; `farm.ranges` `Features/FarmExtrasModule.cs:566` (+ `.bombs`, `.dry`) only draws it. `InfoHover` has no range code. Not duplicates.
7. **Moving to a place.** `tp.loc.*`, `tp.wp.*`, `mines.go`, `move.cursor`, `move.minecart`, `world.npc` all warp, but to different targets; none repeats another.
8. **Magnet.** `reach.magnet` is the only visible Pickup radius (the other is hidden, D11).
9. **Quality.** `farm.quality` (crops and forage), `farm.fruitquality` (fruit trees), `fishing.quality`, and `cooking` Dish quality (`CookingModule.cs:89`) each target a different thing (each has its own key: `farm.quality`, `farm.fruitquality`, `fishing.quality`, `cooking.quality`).
10. **Harvest chest.** `farm.chest` (mark), `farm.autoharvest`, `junimos.chest`, `farm.animals.collect` all use one chest on purpose.
11. **Skills.** `player.skill.N`, `player.prof.*`, `player.mastery.*`, `player.skills.max`, `player.xp` and the XP bar rows (`info.xp.*`) are different levels of the same system, not copies.
12. **Machines.** `items.instantmachines` (all), per-type `machines.<id>` rows, `machines.aura`, `machines.finishnow` overlap in effect but are all-vs-some, aura vs once; keep.
13. **Calendar and board buttons.** `settings.boardbuttons` `Features/ModEntry.cs:278` opens boards; `progress.quest.*` / `progress.order.*` complete quests. Different.
14. **Hover tooltips.** `info.crops`, `info.trees`, `info.machines` each describe a different object; `friends.tastes` is a villager tooltip.

---

# 2. Icons

Legend for the table: *reuse* = a PNG exists but the same PNG shows on an unrelated row; *game sprite* = `item:(...)` draws the base game's item, not a custom icon; *no icon* = nothing is drawn. A custom icon name in the "new icon name" column does not exist yet (draw `<name>.png` 48px and `<name>_s.png` 32px). `(use existing X)` means the PNG is already in `assets/`.

## 2.1 Rows that need a new or different icon (grouped by page)

### Player

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/RestJumpModule.cs:266` | `player.rest` | Rest while sitting | `"energy"` | reuses `energy` (Infinite energy) | `sitrest` | a tiny park bench with a green swirl and little 'zzz' above it |
| `Features/RestJumpModule.cs:269` | `player.restsanity` | Resting restores sanity | `"health"` | reuses `health` (red-heart icon used by 5 other rows) | `sanity` | a calm round head with a glowing halo and a small heart |
| `Features/PlayerExtrasModule.cs:584` | `player.autoeat` | Auto-eat when tired | `"item:(O)20"` | `item:(O)20` game sprite | `autoeat` | a fork and spoon crossed over a small energy bar, one bite taken |
| `Features/PlayerLifeSkills.cs:219` | `player.mastery.{skill}` | <Skill> mastery (5 rows) | `MasteryIcons` | 5 game item sprites (`item:(W)66`, `(T)AdvancedIridiumRod`, `(O)MysticTreeSeed`, `(BC)HeavyFurnace`, `(BC)MiniForge`) | `mastery_farming, mastery_fishing, mastery_foraging, mastery_mining, mastery_combat` | a little stone pedestal with a glowing star hovering above it, tinted green/blue/brown/grey/red per skill (skill_mastery.png has the star) |
| `Features/PlayerLife.cs:70` | `player.rename.farm` | Farm name | `IconOr("nametag", "scroll")` | reuses `nametag` (Your name) | `farmsign` | a wooden farm signpost with a tiny cottage painted on it |
| `Features/PlayerFeatures.cs:249` | `player.special." + it.Key` | Special items (12 rows) | `it.Icon` | icons are generic reuse: Rusty Key=`key`, Skull Key=`skull`, Dark Talisman=`eye`, Magnifying Glass=`search`, Club Card=`pricetag`, Special Charm=`clover`, Bear's Knowledge and Spring Onion Mastery both `wallet`, Key to the Town=`key` (PlayerFeatures.cs:123-179) | `key_rusty, key_skull, key_town, talisman, magnifier, clubcard, charm, bearbook, onionbadge, forestmagic, dwarfbook, magicink` | one tiny pixel item each: rusty brown key, skull-headed key, brass town key, purple talisman with an eye, round magnifying glass, black-and-gold card, four-leaf clover charm, bear paw book, onion badge, glowing leaf, dwarf rune book, ink bottle |

### Time & Weather

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/TimeFeatures.cs:224` | `time.weather.plan{days}` |  | `"calendar"` | reuses `calendar` (also time.day, time.year, info.birthdays, progress orders) | `weatherplan` | a calendar page with a small cloud and sun stuck on it |
| `Features/TimeFeatures.cs:311` | `time.year` | Year | `"calendar"` | reuses `calendar` | `yearpick` | a little almanac book with a ribbon and a tiny 'Y1' tag |

### Tools & Reach

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/PlayerExtrasModule.cs:604` | `tools.stash` | Stash to nearby chests | `"chest"` | reuses `chest` (11 rows share it) | `stash` | a chest with a small arrow dropping items into it from a backpack |
| `Features/PlayerExtrasModule.cs:611` | `tools.stashradius` | Stash radius | `"chest"` | reuses `chest` | `stashrange` | a chest inside a dotted circle |
| `Features/PlayerExtrasModule.cs:614` | `tools.chests` | Chests | `"search"` | reuses generic `search` | `chestfind` | a chest with a magnifying glass over its lid |
| `Features/PowerFeatures.cs:505` | `tools.tier` | Ignore tool level | `"iridium"` | `iridium` is shared with Better quality and Ore and geodes | `toollevel` | a pickaxe head with an iridium-purple sparkle and a small up-arrow |

### Combat

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/PowerFeatures.cs:538` | `combat.onehit` | One-hit kill | `"skull"` | reuses `skull` (5 rows) | `onehitkill` | a slime with a single sparkle slash through it |
| `Features/MinesCombatExtras.cs:410` | `combat.hpbars` | Monster health bars | `"health"` | reuses `health` heart | `hpbar` | a slime with a small red bar floating above its head |
| `Features/CombatWorkshop.cs:108` | `combat.enchstack` | When adding | `"swordplus"` | reuses `swordplus` (also Stronger spawns, Damage multiplier) | `enchantstack` | a sword with two stacked sparkles on its blade |
| `Features/CombatWorkshop.cs:76` | `combat.ws.has{i}` | Enchantments on the held item | `"item:(O)74"` | `item:(O)74` game sprite (Prismatic Shard) | `enchant` | a sword with a rainbow sparkle swirl |
| `Features/CombatWorkshop.cs:102` | `combat.ws.pick` | Enchantment | `"item:(O)74"` | `item:(O)74` game sprite | `enchantpick` | a small scroll with a rainbow sparkle on it |
| `Features/CombatWorkshop.cs:177` | `combat.ws.galaxysoul` | Galaxy Soul forges | `"item:(O)896"` | `item:(O)896` game sprite | `galaxysoul` | a swirling purple galaxy orb with three tiny stars |
| `Features/CombatWorkshop.cs:227` | `combat.ws.ringa` | First ring | `"item:(O)880"` | `item:(O)880` game sprite | `ring` | a gold ring with a small gem (second ring: same ring tinted blue) |
| `Features/CombatWorkshop.cs:233` | `combat.ws.ringb` | Second ring | `"item:(O)880"` | `item:(O)880` game sprite | `ringb` | same ring, tinted blue |
| `Features/CombatWorkshop.cs:239` | `combat.ws.fuse` | Fuse rings | `"item:(O)880"` | `item:(O)880` game sprite | `ringfuse` | two rings overlapping with a spark in the middle |
| `Features/MinesCombatExtras.cs:404` | `combat.lifesteal` | Life steal | `"item:(O)522"` | `item:(O)522` game sprite | `lifesteal` | a heart with a vampire fang and a drop of blood flowing into it |
| `Features/PowerFeatures.cs:558` | `combat.blast` | Blast now | `"bomb"` | `bomb` is also used by Infinite bombs | `blastnow` | a shockwave ring spreading from a round button |

### Movement

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/RestJumpModule.cs:280` | `move.jumpheight` | Jump height | `"jump"` | same `jump` icon for 4 different jump rows | `jumpheight` | a boot with a tiny ruler and an up-arrow beside it |
| `Features/RestJumpModule.cs:283` | `move.doublejump` | Double jump | `"jump"` | same `jump` icon | `doublejump` | a boot with two stacked puffs of cloud below it |
| `Features/RestJumpModule.cs:286` | `move.glide` | Glide | `"jump"` | same `jump` icon | `glide` | a little leaf umbrella / paraglider floating down with a boot hanging from it |
| `Features/PlayerExtrasModule.cs:589` | `move.horsespeed` | Horse speed | `"horseshoe"` | reuses `horseshoe` (Horse whistle) | `horsespeed` | a horse head with speed lines behind it |
| `Features/PlayerExtrasModule.cs:599` | `move.minecartany` | Minecarts before repair | `"unlock"` | reuses `unlock` (padlock) | `minecartfix` | a minecart with a small wrench resting on it |
| `Features/FishingModule.cs:201` | `fishing.instantcatch` | Instant catch | `"speed"` | reuses generic `speed` | `instantcatch` | a fish with a lightning bolt through it |

### Teleport

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/TeleportFeatures.cs:360` | `tp.save` | Save this spot | `"waypoint"` | `waypoint` is shared with every saved waypoint row | `savespot` | a small flag with a green '+' on the pole |

### Farm

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/FarmModule.cs:289` | `farm.chest` | Harvest chest | `"pin"` | `pin` is also used by Remember last page | `harvestchest` | a chest with a basket of crops and a pin on its lid |
| `Features/FarmModule.cs:287` | `farm.autoharvest` | Auto-harvest each morning | `"chest"` | reuses `chest` | `autoharvest` | a basket of crops with a sun and an arrow into a chest |
| `Features/FarmModule.cs:266` | `farm.grow.everywhere` | Grow: every location | `"teleport"` | reuses `teleport` (Jump to floor) | `growworld` | a small globe with a sprout growing out of it |
| `Features/FarmModule.cs:279` | `farm.grow.radius` | Grow radius | `"reach"` | reuses `reach` (3 rows) | `growradius` | a sprout in the middle of a dotted circle |
| `Features/FarmModule.cs:259` | `farm.grow.trees` | Grow: wild trees too | `"falltree"` | reuses `falltree` (Chain chop, Chop trees) | `growtree` | a sapling with a big up-arrow beside a full tree outline |
| `Features/FarmModule.cs:281` | `farm.seasonproof` | Crops survive seasons | `"season"` | reuses `season` (Plan for, Season) | `seasonproof` | a crop under a little snowflake-shield bubble |
| `Features/FarmModule.cs:304` | `farm.quality` | Better quality | `"iridium"` | reuses `iridium` | `cropquality` | a turnip with an iridium star badge |
| `Features/FarmExtrasModule.cs:561` | `farm.giantchance` | Giant crop chance | `"item:(O)276"` | `item:(O)276` game sprite (pumpkin) | `giantcrop` | a giant pumpkin with three small sparkles and a dice pip |
| `Features/FarmExtrasModule.cs:564` | `farm.autowater` | Auto-water every morning | `"item:(T)WateringCan"` | `item:(T)WateringCan` game sprite | `morningwater` | a watering can with a rising sun behind it |
| `Features/FarmExtrasModule.cs:582` | `farm.fences` | Fences never decay | `"item:(O)298"` | `item:(O)298` game sprite (hardwood fence) | `fence` | a short wooden fence with a heart-shaped green 'never breaks' sparkle |
| `Features/FarmModule.cs:314` | `farm.build` | Finish construction | `"hammer"` | reuses `hammer` (3 rows) | `finishbuild` | a cottage frame with a green check flag on the roof |
| `Features/FarmModule.cs:321` | `farm.instantbuild` | Instant construction | `"logo_cottage"` | `logo_cottage` is also used by Farmhouse upgrade | `instantbuild` | a cottage with a lightning bolt above the roof |
| `Features/WorldModule.cs:235` | `world.buildanywhere` | Build anywhere | `"hammer"` | reuses `hammer` | `buildanywhere` | a building blueprint with a pin dropped on a plain grass tile |
| `Features/WorldModule.cs:237` | `world.freebuild` | Free buildings | `"money"` | reuses `money` | `freebuild` | a hammer with a gift bow and a crossed-out coin |
| `Features/CookingModule.cs:97` | `cooking.freecraft` | Free crafting | `"hammer"` | reuses `hammer` | `freecraft` | a crafting bench with a gift bow on it |

### Animals

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/AnimalsModule.cs:132` | `farm.animals.happy` | Animals always happy | `"health"` | reuses `health` (5 other rows) | `happyanimal` | a smiling cow face with two small hearts |
| `Features/AnimalsModule.cs:121` | `farm.animals.care` | Pet & feed animals | `"wheat"` | reuses `wheat` (Harvest crops, Scythe harvests everything) | `animalcare` | a hay bundle and a hand with a heart |
| `Features/AnimalsModule.cs:140` | `farm.animals.collect` | Collect into harvest chest | `"chest"` | reuses `chest` | `collectchest` | an egg and a milk bottle dropping into a chest |
| `Features/AnimalsModule.cs:138` | `farm.animals.autocollect.hourly` | Collect every hour | `"sundial"` | reuses `sundial` | `hourly` | a clock face with a loop arrow around it |
| `Features/AnimalsModule.cs:173` | `animals.pets.pet` | Pet your pet every morning | `"hand"` | reuses `hand` (Long reach) | `petpet` | a hand patting a dog head, with a heart |
| `Features/AnimalsModule.cs:175` | `animals.pets.max` | Pet friendship | `"health"` | reuses `health` | `petmax` | a dog face with a full row of hearts |
| `Features/AnimalsShop.cs:280` | `animals.shop.price` | Animal price | `"money"` | reuses `money` (4 rows) | `animalprice` | a cow head with a price tag on a string |
| `Features/MonstersModule.cs:53` | `monsters.loot` | Spawned monsters drop loot | `"chest"` | reuses `chest` | `monsterloot` | a small loot bag with a monster tooth sticking out |
| `Features/MonstersModule.cs:51` | `monsters.strength` | Stronger spawns | `"swordplus"` | reuses `swordplus` | `strongspawn` | an angry slime with a red up-arrow |
| `Features/MonstersModule.cs:49` | `monsters.amount` | Amount per spawn | `"spawner"` | reuses `spawner` (Item spawner) | `spawnamount` | three little slimes in a row with a 'x3' tag |
| `Features/MonstersModule.cs:61` | `monsters.clear` | Clear monsters here | `"broom"` | reuses `broom` (Clear debris) | `clearmonsters` | a broom sweeping a slime off the page |

### Cooking & Crafting

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/CookingModule.cs:118` | `cooking.forgetlearned` | Undo learned here | `IconOr("recipebook", "scroll")` | same `recipebook` as Learn all recipes (and Menu style) | `forgetrecipe` | a recipe book with a pencil eraser on the cover |
| `Features/CookingModule.cs:125` | `cooking.list` | Show | `"search"` | reuses generic `search` | `recipefilter` | a recipe card with a funnel/filter shape |
| `Features/CookingModule.cs:131` | `cooking.known` | Which recipes | `"eye"` | reuses `eye` | `knownfilter` | a recipe card with a check mark on one half |

### Fishing

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/FishingModule.cs:169` | `fishing.auto` | Auto fishing | `"fish"` | `fish` is also used by Junimos fish for you | `autofish` | a fishing rod with a circular loop arrow |
| `Features/FishingModule.cs:170` | `fishing.autotreasure` | Take treasure for me | `"chest"` | reuses `chest` | `autoloot` | a treasure chest with a small hand grabbing a gem |
| `Features/FishingModule.cs:208` | `fishing.treasuremode` | Treasure chests | `"chest"` | reuses `chest` | `treasurechest` | a closed pirate chest hanging on a fishing hook |
| `Features/FishingModule.cs:177` | `fishing.stopfull` | Stop when backpack is full | `"item:(O)128"` | `item:(O)128` game sprite | `backpackfull` | a backpack bulging full with a red stop sign |
| `Features/FishingExtras.cs:132` | `fishing.gain` | Catch meter fill speed | `"catchmeter"` | same `catchmeter` as the drain slider | `meterfill` | the catch meter with a green up-arrow |
| `Features/FishingExtras.cs:135` | `fishing.drain` | Catch meter drain speed | `"catchmeter"` | same `catchmeter` | `meterdrain` | the catch meter with a red down-arrow |
| `Features/FishingOverlay.cs:59` | `fishing.findersize` | Fish finder size | `"zoomout"` | reuses `zoomout` (Zoom out) | `findersize` | a small fish icon with plus/minus arrows beside it |
| `Features/FishingOverlay.cs:61` | `fishing.finderrod` | Only with a fishing rod | `"reel"` | reuses `reel` (Auto-reel) | `rodhold` | a hand holding a fishing rod |

### Villagers

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/FriendsModule.cs:102` | `friends.max` | Every villager | `"health"` | reuses `health` (red heart, 5 other rows) | `maxhearts` | a row of five full hearts with a tiny crown |
| `Features/FriendsModule.cs:117` | `friends.giftsanyday` | Gift any day | `"gift"` | `gift` is also used by Also tomorrow's birthdays | `giftanyday` | a gift box with an infinity sign on the bow |
| `Features/FriendsModule.cs:121` | `friends.tastes` | Gift tastes on hover | `"eye"` | reuses `eye` | `gifttaste` | a gift box with a happy face peeking out |
| `Features/FriendsModule.cs:119` | `friends.nodecay` | Hearts never go down | `"shield"` | `shield` is also used by Untouchable | `heartshield` | a heart with a small shield in front |
| `Features/PlayerExtrasModule.cs:628` | `friends.romancepick` | Sweetheart | `"item:(O)458"` | `item:(O)458` game sprite (bouquet) | `bouquet` | a small pink bouquet tied with a ribbon |
| `Features/PlayerExtrasModule.cs:634` | `friends.romance` | Romance | `"item:(O)460"` | `item:(O)460` game sprite (pendant) | `pendant` | a heart-shaped pendant on a chain |
| `Features/WorldModule.cs:221` | `world.freeze` | Freeze villagers | `"freeze"` | reuses `freeze` (Freeze time) | `freezevillagers` | a villager head inside an ice cube |
| `Features/WorldModule.cs:201` | `world.pick` | Villager | `"search"` | reuses generic `search` | `villagerpick` | a scroll list with three little villager faces |
| `Features/WorldModule.cs:207` | `world.npc` | Selected villager | `-` | NO ICON (blank slot) | `summongo` | a villager head with a dotted arrow to a spot and a sparkle |

### Info & View

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/InfoModule.cs:99` | `info.crops` | Crop info on hover | `"sprout"` | reuses `sprout` (4 rows) | `cropinfo` | a sprout with a small speech bubble containing an 'i' |
| `Features/InfoModule.cs:102` | `info.machines` | Machine info on hover | `"keg"` | `keg` is also used by Every machine finishes instantly | `machineinfo` | a keg with a speech bubble clock |
| `Features/InfoModule.cs:127` | `info.badge` | Luck and weather badge | `"clover"` | `clover` is also used by Crit chance bonus | `dailybadge` | a round badge with a clover and a small cloud |
| `Features/InfoModule.cs:130` | `info.birthdays` | Birthday reminder | `"calendar"` | reuses `calendar` | `birthdaymsg` | an envelope with a lit birthday candle |
| `Features/InfoModule.cs:133` | `info.birthdaystomorrow` | Also tomorrow's birthdays | `"gift"` | reuses `gift` | `birthdaynext` | a cake with a small '+1' tag |
| `Features/InfoModule.cs:111` | `info.prices` | Sell prices on hover | `"sellprice"` | `sellprice` is also used by Sell price (item note) | `valuetip` | a tooltip bubble with a gold coin inside |
| `Features/InfoXp.cs:386` | `info.xp.always` | Keep the bar on screen | `IconOr("xpbar", "xp")` | same `xpbar` as the Experience bar row | `xpkeep` | an XP bar with a pin on its end |
| `Features/InfoAnimals.cs:132` | `info.animals.pet.maxed` | Skip best friends | `IconOr("heartfill", "heart")` | `heartfill` is also used by Fill the next heart | `bestfriend` | an animal head wearing a little gold heart crown |
| `Features/InfoAnimals.cs:141` | `info.animals.bowl` | Empty pet bowl | `IconOr("petbowl", "tile_water")` | `petbowl` is also used by Fill pet bowl every morning | `bowlempty` | an empty bowl with a '?' drop above it |
| `Features/ModEntry.cs:278` | `settings.boardbuttons` | Calendar and board buttons | `-` | NO ICON (blank slot) | `boardbuttons` | three tiny board signs in a row (calendar, help wanted, orders); sb_calendar/sb_helpwanted/sb_orders can be combined |

### Items

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/ItemsModule.cs:170` | `items.freeshop` | Free shopping | `"pricetag"` | `pricetag` is also used by Club Card | `freeshop` | a shop bag with a '0g' price tag |
| `Features/ItemsModule.cs:173` | `items.sellmult` | Sell price | `"money"` | reuses `money`; label also says Sell price like the item note | `sellmult` | a gold coin with a 'x' multiplier tag |
| `Features/MachinesModule.cs:236` | `items.instantmachines` | Every machine finishes instantly | `"keg"` | `keg` is also used by Machine info on hover | `instantmachines` | a keg with a lightning bolt |
| `Features/ItemsGeodes.cs:168` | `items.geodespeed` | Geode animation speed | `"speed"` | reuses generic `speed` | `geodespeed` | a geode being cracked by a hammer with speed lines |

### Junimos

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/JunimosFishing.cs:590` | `junimos.fish` | Junimos fish for you | `IconOr("fish", "junimo")` | `fish` is also used by Auto fishing | `junimofish` | a Junimo holding a tiny fishing rod |
| `Features/JunimosFishing.cs:595` | `junimos.fishers` | Fishers | `IconOr("junimocrew", "junimo")` | `junimocrew` is also used by Crew size | `junimofishers` | three Junimos in a row with fishing lines |
| `Features/JunimosModule.cs:270` | `junimos.speed` | Work speed | `"speed"` | reuses generic `speed` | `junimospeed` | a running Junimo with speed lines |
| `Features/JunimosModule.cs:273` | `junimos.matchtools` | Match my tools | `IconOr("axe", "falltree")` | `axe` is also used by Chop stumps & logs | `matchtools` | an axe and a pickaxe crossed, with an equals sign |
| `Features/JunimosModule.cs:295` | `junimos.saplings` | Clear saplings too | `"sprout"` | reuses `sprout` | `sapling` | a young sapling with a tiny Junimo leaf |
| `Features/JunimosModule.cs:304` | `junimos.water` | Water crops | `"wateringcan"` | `wateringcan` is also used by Watering can area | `junimowater` | a Junimo carrying a small watering can |
| `Features/JunimosModule.cs:316` | `junimos.area` | Work area | `"reach"` | `reach` is shared with Radius and Grow radius | `crewarea` | a Junimo standing in a dotted square area |
| `Features/JunimosModule.cs:322` | `junimos.radius` | Radius | `"reach"` | reuses `reach` | `crewradius` | a Junimo in the middle of a dotted circle |
| `Features/JunimosModule.cs:334` | `junimos.chest` | Deliver to harvest chest | `"chest"` | reuses `chest` | `crewchest` | a Junimo hugging a chest |
| `Features/JunimosFishing.cs:597` | `junimos.fishchest` | Catch goes to | `"chest"` | reuses `chest` | `fishchest` | a fish dropping into a chest |
| `Features/JunimosPlanner.cs:702` | `junimos.plan.materials` | Materials | `"chest"` | reuses `chest` | `materials` | a stack of planks and stones |
| `Features/JunimosPlanner.cs:694` | `junimos.plan.size` | Farm area | `IconOr("markarea", "pin")` | `markarea` is shared with Mark area and Place on map | `plansize` | a grid with a small ruler along the edge |
| `Features/JunimosPlanner.cs:680` | `junimos.plan.map` | Place on map | `IconOr("markarea", "pin")` | reuses `markarea` | `placemap` | a folded map with a pin |
| `Features/JunimosPlanner.cs:726` | `junimos.plan.run` | Starter farm | `IconOr("starterfarm", "hoe")` | `starterfarm` is also used by Layout | `startplan` | a play-flag stuck in a farm plot |
| `Features/JunimosPlanner.cs:723` | `junimos.plan.preview` | Show plan | `"eye"` | reuses `eye` | `planpreview` | a farm plot outline with a small eye above it |

### Machines

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/MachinesModule.cs:258` | `machines.showall` | Show every machine type | `"search"` | reuses generic `search` | `allmachines` | three different machines (keg, furnace, jar) side by side |

### Mines

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/MinesModule.cs:161` | `mines.area` | Area | `"skull"` | `skull` shared with 4 rows | `dungeonpick` | a cave entrance with a signpost |
| `Features/MinesModule.cs:177` | `mines.infested` | Infested floor | `"skull"` | `skull` | `infested` | a ladder floor with little bugs crawling |
| `Features/MinesModule.cs:189` | `mines.hardmines` | Dangerous Mines | `"skull"` | `skull` | `dangermines` | a pickaxe with a red glow and a tiny skull |
| `Features/MinesModule.cs:197` | `mines.hardskull` | Dangerous Skull Cavern | `"skull"` | `skull` | `dangerskull` | a desert skull with a red glow |
| `Features/MinesModule.cs:168` | `mines.volcanofloor` | Volcano floor | `"minefloor"` | `minefloor` is shared with Floor and Unlock elevator | `volcano` | a tiny volcano with a lava plume |
| `Features/MinesCombatExtras.cs:390` | `mines.elevator` | Unlock every elevator floor | `"minefloor"` | `minefloor` | `elevator` | an elevator cage with an up-and-down arrow |
| `Features/MinesModule.cs:170` | `mines.go` | Jump to floor | `"teleport"` | reuses `teleport` (Grow: every location) | `floorjump` | a ladder with a down arrow and sparkle (ladder.png already exists, unused) |
| `Features/MinesModule.cs:213` | `mines.oremult` | Ore and geodes | `"iridium"` | `iridium` shared with 2 rows | `oremult` | an ore chunk with a 'x' tag |
| `Features/MinesModule.cs:211` | `mines.showladders` | Show ladders and shafts | `"eye"` | reuses `eye` | `showladders` | a ladder with a small eye (or use the unused ladder.png) |
| `Features/MinesModule.cs:216` | `mines.monsters` | Monster pull | `"magnet"` | reuses `magnet` | `monsterpull` | a magnet pulling three small monsters |
| `Features/MinesCombatExtras.cs:400` | `mines.automine` | Auto-mine | `"pickaxe"` | `pickaxe` is also used by Junimos Mining | `automine` | a pickaxe with two orbit arrows |
| `Features/MinesModule.cs:208` | `mines.infbombs` | Infinite bombs | `"bomb"` | `bomb` | `infbomb` | a bomb with an infinity sign |

### What Am I Missing?

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/MissingModule.cs:46` | `missing.season` | Plan for | `"season"` | reuses `season` | `seasonplan` | a calendar with a leaf and a snowflake |
| `Features/MissingModule.cs:55` | `missing.showdone` | Show done items | `"eye"` | reuses `eye` | `showdone` | a to-do list with a green check |

### Progress

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/ProgressIsland.cs:50` | `progress.island.qiroom` | Parrot upgrades (rows per upgrade) | `"lock"` | `item:(O)73` game sprite (Golden Walnut) | `walnut` | a golden walnut with a small sparkle |
| `Features/ProgressModule.cs:176` | `progress.walnuts` | Golden walnuts | `"item:(O)73"` | `item:(O)73` | `walnutcount` | walnut with a +1 tag |
| `Features/ProgressModule.cs:165` | `progress.qigems` | Qi Gems | `"item:(O)858"` | `item:(O)858` game sprite | `qigem` | a purple-blue Qi gem |
| `Features/ProgressStardrops.cs:44` | `progress.stardrop." + mail` | Stardrop rows | `"item:(O)434"` | `item:(O)434` game sprite | `stardrop` | a glowing star-shaped stardrop fruit |
| `Features/ProgressMuseum.cs:24` | `progress.museum.donate` | Donate everything you carry | `"trophy"` | `trophy` is also used by All skills | `donate` | an artifact in a museum display case |
| `Features/ProgressModule.cs:93` | `progress.order.{order.questKey.Value}.{i}` | Special order rows | `"calendar"` | reuses `calendar` | `specialorder` | a clipboard with a green check |
| `Features/BundlesModule.cs:189` | `bundles.room.{area}` | Complete room rows | `"star"` | reuses `star` | `roomdone` | a bundle ribbon with a check |

### Shops

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/ShopsModule.cs:79` | `shops.festivals` | Show festival and event shops | `"calendar"` | reuses `calendar` (festival.png already exists) | `festival` | use the existing festival.png |
| `Features/ShopsModule.cs:163` | `shops.menu.geodes` | Clint's geode cracking | `"item:(O)535"` | `item:(O)535` game sprite (geode.png already exists) | `geode` | use the existing geode.png |

### Specials

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/SpecialsModule.cs:388` | `specials.bulletstrength` | Bullet time strength | `"bullettime"` | same `bullettime` as the toggle | `slowpower` | a snail-slow monster with a percent sign |

### Settings

| file:line | key | label | current icon | problem | new icon name | picture |
|---|---|---|---|---|---|---|
| `Features/ModEntry.cs:282` | `settings.theme` | Menu style | `"recipebook"` | reuses `recipebook` (Cooking page) | `menustyle` | a paintbrush over an open book page |
| `Features/ModEntry.cs:288` | `settings.animations` | Page-turn animation | `"scroll"` | reuses `scroll` | `pageturn` | a book page with a curled corner |
| `Features/ModEntry.cs:280` | `settings.lastpage` | Remember last page | `"pin"` | reuses `pin` (Tp locations) | `bookmark` | a book with a ribbon bookmark |
| `Features/ModEntry.cs:321` | `settings.preset.new` | New preset | `"chest"` | reuses `chest` | `newpreset` | a scroll with a green '+' badge |

## 2.2 Item sprites that are fine to keep (the row IS the item)
These draw `item:` sprites because the row is a recipe, machine, ingredient or fish; a generic custom icon would hide what it is:
- Cooking & Crafting recipes (`cooking.recipe.*`, `CookingModule.cs:203`).
- Machines per type (`machines.<id>`, `MachinesModule.cs:289`).
- What Am I Missing? rows (`missing.fish/crop/forage/...`, `MissingModule.cs:178-435`), bundle ingredients.
- Gem forges (`combat.ws.forge.*`, `CombatWorkshop.cs:154`): each row is one gem.
- Villager rows draw the villager portrait (`friends.npc.*`, `FriendsModule.cs:135`); animal and pet rows draw the animal sprite. They are the vanilla textures but each row is that person or animal.
- Add-on rows (`AddonsModule.cs:45-80`) show the add-on's own icon, or none if it gives no icon.

## 2.3 Vanilla sprites used as an icon (not an item sprite)
- `shops.menu.animals/robin/wizard` (`ShopsModule.cs:145-157`) and every `shops.open.*` row with an owner draw the NPC **portrait** (`PortraitIcon(owner)`); the custom fallbacks (`cow`, `hammer`, `potion`) only show if a portrait is missing. If you want custom art here too, draw `shop_marnie`, `shop_robin`, `shop_wizard`.
- `ShopsCatalog.cs` icons: JojaMart `item:(O)167`, Ice Cream Stand `item:(O)233`, Box Office `item:(O)809`, Qi's Walnut Room `item:(O)858`, Hat Mouse `item:(H)0`, and 7 catalogues `item:(F)...` (lines 31, 38, 43, 64, 68, 72-78). Suggested names: `joja`, `icecream`, `cinema`, `qiwalnut`, `hatmouse`, `catalogue_wall`, `catalogue_furniture`, `catalogue_joja`, `catalogue_wizard`, `catalogue_junimo`, `catalogue_retro`, `catalogue_trash`.
- The same catalogue repeats generic PNGs for many shops: `money` for Saloon, Movie Concessions, Sandy, Resort Bar; `shopbag` for Traveling Cart, Desert Trader, Island Trader and every modded shop; `chest` for Lost and Found, Guild Item Recovery, Raccoon; `potion` for the three Night Market Magic Boat rows; `hammer` for Clint and Robin; `pickaxe` for both dwarves.
- `info.icon.island` ("Ginger Island weather", `InfoHud.cs:259-272`) still builds vanilla rain/storm/green-rain rectangles from `mouseCursors` (`src`), but the icon it draws is the custom `islandweather` (`Cozy`), so the vanilla rectangles look unused; no icon change needed.
- `info.xp.bar` (`InfoXp.cs:93`) hands the bar `IconTex = Game1.mouseCursors` with `SkillIconRects`, i.e. the vanilla skill sprites; custom `skill_farming/fishing/foraging/mining/combat/mastery/custom` PNGs exist (`InfoXp.cs:35`) and are used as the name. Please check that the bar draws the PNG when it exists (not verified here: the draw path was not traced).
- `info.social.hearts` (`InfoSocial.cs:57`) draws the vanilla heart sprite clipped (the row's own icon `heartfill` is custom). That is the effect on the Social tab, not the row icon, so fine.
- `info.mark.*` card lines use custom icons with fallbacks `goldtouch`, `seedbag`, `museum`, `chest`; the first choice exists for all, so the fallbacks never show.

## 2.4 Spare PNGs already in `assets/` that nothing references
Free to reuse before drawing new ones (a string search in code; G Squad and dynamically built names may use some of them): `beerange, bobberbar, helpers, hire, hire_hours, hire_trees, hire_who, hook, job_farmhand, job_fighter, job_fisher, job_forager, job_lumberjack, job_medic, job_miner, ladder, logo_badge, logo_sign, logo_vine, medic, modmonster, potgrow, safewarp, satchel, set_log, set_mods, set_saves, skill_luck, tile_moss, waypointmove`.
Best fits: `ladder` for Jump to floor and Show ladders; `waypointmove` is probably the right icon for the waypoint "Move here" button (the waypoint row uses `waypoint`); `potgrow` for Grow: crops in pots; `satchel` for Stash; `hook` for the Fish finder or Auto-bait; `skill_luck` for Lucky day or Special Charm; `safewarp` for Arrival spot here (currently `waypointedit`).

## 2.5 Smaller inconsistencies
- Page tabs: the Villagers tab uses `gift`, which is also on Gift any day and Also tomorrow's birthdays; use `findvillager` or a villager face. The Mines tab (`pickaxe`) shares its icon with Auto-mine and Junimos > Mining.
- Skill rows: Player skill steppers use `parsnip, fish, leaf, pickaxe, combat` (`RowIcons.cs:15-19`) while professions and buff rows use `hoe, fish, leaf, pickaxe, combat` (`PlayerLifeSkills.cs:15`, `PlayerExtrasModule.cs:46-50`) and the XP bar uses `skill_*`. Pick one set (the `skill_*` PNGs are the matching cute set).
- `settings.key.*` rows and `player.special.rustykey` / `key_town` both use `key`.
- Buff maker sliders (`PlayerExtrasModule.cs:566`) reuse `speed, hoe, fish, pickaxe, leaf, combat, clover, swordplus, shield`: the Attack row shares `swordplus` with Damage multiplier, Defense shares `shield`. Suggested `buff_attack`, `buff_defense` if distinct art is wanted.
- Waypoint rows: all `tp.wp.*` use `waypoint`, same as Save this spot (`tp.save`); all `tp.loc.*` use `pin`.

## 2.6 Most-shared icons (so you know what to redraw first)
`chest` (11 rows), `health` (6), `eye` (6), `calendar` (6), `speed` (5), `skull` (5), `money` (4), `search` (4), `sprout` (4), `jump` (4), then `wheat, swordplus, hammer, recipebook, falltree, reach, season, iridium, markarea, minefloor, magnet, scroll` (3 each) and about 40 icons shared by two rows. The table in 2.1 already gives one new name for every row except the first holder of each icon (that one keeps the current icon).
