# G-Core QoL backlog (note only, not scheduled)

Written 16 Dec 2026 at the user's request: "not now, just note". Built 16 Dec 2026 (gcore-fixes session) except extra ring slots; see each row.
Status key: **HAVE** = already in G-Core (checked in code), **NEW** = not in G-Core, **CHECK** = may partly exist, look before building.

## The user's own list

| Idea | Status | Notes |
|---|---|---|
| Fences never decay | **HAVE** (checked 16 Dec) | Farm page, `FarmExtrasModule.cs` ("Fences never decay"). Mention it on Nexus, people ask for it. |
| Re-catch legendary fish | **DONE** 16 Dec: Fishing > Legendary fish (CatchLimit lifted in Data/Locations). | Base game only lets you catch each legendary once (plus Qi's "Extended Family" quest). Toggle: legendaries can bite again after being caught. Patch the "already caught" check in fish selection. |
| Lightning doesn't harm the farm | **DONE** 16 Dec: Farm > Farm care, "Lightning spares the farm". | Storms can hit crops, fruit trees and machines. Toggle: strikes on the farm do no damage (lightning rods still charge). `ExtraWeather` has a "Dry lightning" weather, no protection. |
| No overgrowth on the farm | **DONE** 16 Dec: "No new debris on the farm" and "Wild trees don't spread". | Weeds, stones and twigs spawning overnight, and wild trees seeding onto paths and fields. Toggles: no new debris on the farm, wild trees don't spread seeds (or only onto grass). |

## Other common QoL requests (from mod lists and the most-downloaded QoL mods)

| Idea | Status | Notes |
|---|---|---|
| Crops survive the change of season | **HAVE** (checked 16 Dec: "Plant in any season" keeps crops growing through season changes) | "Plant in any season" may already cover it; if not, a separate toggle. |
| Keep items/money when you faint or pass out at 2am | **DONE** 16 Dec: Player > Comfort, "Keep items and gold". | Very common request. Toggle: no item loss in the mines, no gold lost at 2am. |
| Animal doors never blocked by debris | **DONE** 16 Dec: "Keep animal doors clear". | Players complain stones/logs lock animals in. Keep a 3x3 area in front of barn/coop doors clear overnight. |
| Faster animations | **DONE** 16 Dec: eating, drinking, fishing casts (geodes already had Geode speed). | Eating, drinking, fishing casts, opening chests/geodes (like Fast Animations). |
| Faster or no screen transitions | **DONE** 16 Dec: was missing; Player > Comfort, "Map fades". | Shorter fade when changing maps (like No Transitions). Grep found fade code, may be unrelated. |
| Mute annoying sounds | **DONE** 16 Dec: Info > Sounds (seagulls, crows, dogs, cats, chickens). | Seagulls, crows, the dog/cat, rooster; one row per sound. |
| Faster tool charging | **DONE** 16 Dec: "Tool charging" (2x, 3x, instant). | Charge-up time for hoe/watering can (nothing found in code). |
| Quick stack to nearby chests | **HAVE** (checked 16 Dec: "Stash to nearby chests", key and inventory button) | Like Convenient Inventory; G-Core has chest finder and "Craft from farm chests" but maybe not quick stack. |
| Bigger backpack / more ring slots | **PART** (checked 16 Dec): backpack size exists (ItemsBackpack). Extra ring slots not built: needs a new equipment UI; "Fuse rings" covers most of the need. | Backpack and "Fuse rings" exist; check whether extra slots exist. |
| Leave a festival early | **DONE** 16 Dec: was missing; Events > Festivals, "Leave now". | Many festival hooks exist; verify a "leave now" button. |
| Dialogue/text instantly | **DONE** 16 Dec: "Instant dialogue text". | Text appears at once instead of typing out. |
| Grass not eaten to nothing / grass spreads more | **DONE** 16 Dec: "Grass grows back from grazing" and "Grass spreading". | Ties in with the overgrowth toggles above. |

## Already in G-Core (worth listing on Nexus because people search for them)
Fences never decay, crows never eat crops, auto gates, auto animal doors, horse whistle and horse speed, gift tastes on hover, gifted-today mark, friendship never drops, craft from farm chests, chest finder, fuse rings, bait/tackle refill, energy-free wasted swings.

## Mods the user downloaded to compare (16 Dec 2026)
Zips in `Downloads`; only their manifests/configs were read, no code copied (none of these grant a license to reuse code, so any version would be our own).

| Mod | What it does | G-Core status | Notes |
|---|---|---|---|
| Wind Effects 1.0.2 | Wind gusts sway grass, crops and trees | **HAVE** (checked) | Built 16 Dec as Living world → Wind (six strengths), plus season effects and fallen leaves. Ours goes further. |
| No Soil Decay Redux 1.5.7 | Tilled soil never turns back to grass/dirt overnight | **DONE** 16 Dec: "Tilled soil never decays" | Small toggle: hoed soil stays, even empty and unwatered (also across seasons). Fits next to Fences never decay. |
| No Friendship Decay - Reborn 1.1.0 | Friendship never drops | **HAVE**, improved 16 Dec: now also pets and farm animals (spouse was already covered) | "Friendship never drops" (Villagers). Check it also covers spouse and animals; the mod may cover pets/animals too. |
| Walk Of Life - Rebirth 1.5.0-Beta5 | Full overhaul of professions and skill progression (prestige, new perks, SVE/Cornucopia data) | **SKIP** (own mod, separate session) | Too big and a different design goal. G-Core already has profession respec. Just make sure we don't clash (G-Core's XP bar / skill options should read modded professions, not overwrite them). |
| Sprinklerable Beach Farm 1.0.2 | Sand on the Beach farm can be watered by sprinklers | **DONE** 16 Dec: "Sprinklers water sand too" (any farm) | Content patch on one farm map. Generic version: "Sprinklers water any tillable tile, sand included" (all farm maps, modded too). |
| Self Serve 0.2.0 | Buy from a shop even when the shopkeeper isn't at the counter | **DONE** 16 Dec: Shops > "Self serve" | G-Core has a shop catalogue that opens shops from the menu; a "self serve at the counter" toggle (open hours only, no keeper needed) would be the in-world version. |
| Map Teleport 0.5.1 | Click a place on the game's own world map to warp there | **DONE** 16 Dec: Movement > "Click the map to travel" | G-Core teleports from its own Teleport page (Book map preview). Missing: clicking the vanilla map tab (M) to warp. Should include modded map areas (SVE, Ridgeside, East Scarp). |
| Reset Terrain Features 1.0.2 | Key (L) to regenerate trees, bushes, grass, debris from the map file, for when a map changed mid-save | **DONE** 16 Dec: World > This map, with confirm | Useful after installing/updating expansions. A careful "Reset this map's natural features" button, with a confirm step and a warning that it removes player-placed paths on that map. |

## Sources looked at
- stardewmodding.wiki.gg Quality of Life category: https://stardewmodding.wiki.gg/wiki/Quality_of_Life
- Fandomspot top 20 QoL mods: https://www.fandomspot.com/stardew-valley-qol-mods/
- MustHaveMods QoL list: https://musthavemods.com/stardew-valley-quality-of-life-mods/
- PC Gamer best mods: https://www.pcgamer.com/stardew-valley-mods
