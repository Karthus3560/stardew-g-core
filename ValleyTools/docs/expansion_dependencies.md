# Why SVE needs few framework mods and the other expansions need many

Research only. Nothing in the Mods folder was changed. Sources: every expansion's `manifest.json`, its content files and maps, and, for SVE, Ridgeside, Aquarium and East Scarp, their DLLs, decompiled read-only to a scratch folder with `ilspycmd`. Game 1.6.15, SMAPI 4.5.2, mod versions as installed on 2026-12-15. For each expansion's locations, NPCs and shops, see [expansion_compat.md](expansion_compat.md).

## Short answer

1. **The starting list was slightly off.** SVE 1.15.11 does **not** depend on SpaceCore. Its manifests list only Content Patcher, its own FTM pack (so Farm Type Manager) and its own code DLL, and none of its files mention SpaceCore. SVE needs **two** frameworks, not three.
2. **Every expansion here ships a code DLL**, so "SVE has its own DLL" is not the whole story. What makes SVE different is **how much its DLL does**: 7,242 lines of C# in 44 files, against 14–60 KB DLLs elsewhere. SVE codes features in-house (fireflies, parallax backgrounds, conditional lights, touch actions, locks, shrines, untimed special orders, buffs by location, custom grange judging). It even compiles in spacechase0's `SpaceShared` helper code instead of depending on SpaceCore. The other teams hand the same kinds of features to shared frameworks (EMP, MEEP, Custom Companions, Cloudy Skies, SpaceCore).
3. **SVE ships all of its own art.** It has 1,163 PNGs and 560 maps that reference only SVE or vanilla tilesheets, with zero HxW or Lumisteria sheets. East Scarp uses Lumisteria sheets in 53 maps and HxW in 18; Aquarium uses HxW in 6 rooms.
4. **Most of the other dependencies are used thinly.** Several are a handful of features, or one: one EMP order board, one MEEP close-up picture, three SpaceCore recipes, one Custom Companions firefly, one More Nightly Events earthquake. Several "dependencies" are optional and only switch on compat content.
5. **Could they need fewer? Yes, realistically by 1–3 frameworks each**, but mostly by adding C# to the DLL each mod already ships, which is what SVE did. Vanilla 1.6 data alone replaces only a few (Custom NPC Exclusions, partly FTM forage). Tilesheet packs and Cloudy Skies are the hardest to remove.
6. **These are other people's mods.** A trimmed version can't be published without permission. The two real options are a private local trim for the user, or a polite request to the authors (see the last section).

## Confirmed dependency table (from the manifests)

"Required" means SMAPI refuses to load the component without it. "Pack" means a separate content-pack folder (for example `[FTM] …`) that needs that framework: delete or skip the folder and the rest of the expansion still loads, minus that content.

| Expansion | Required | Separate pack needs | Optional (compat only) |
|---|---|---|---|
| **SVE 1.15.11** | Content Patcher | FTM (`[FTM]`, but the CP manifest marks it **required**) | — (no SpaceCore) |
| **Stardew Aquarium 2.3.0** | CP, Central Station, Custom Companions, EMP, HxW Tilesheets | CC (`[CC]` pack) | Custom NPC Exclusions (used, not declared) |
| **Ridgeside Village 2.5.17** | CP, SpaceCore (CP and DLL), Custom Companions (CP manifest) | FTM (`[FTM]`, optional), CC (`[CC]`) | Custom NPC Exclusions, CustomNPCFixes, EPU, Event Limiter… |
| **East Scarp Remastered 3.0.9** | CP, SpaceCore, HxW, both Lumisteria sheets, MEEP (NPCs pack) | FTM (`East Scarp FTM`) | Central Station, Custom Companions, DaisyNiko sheets (all `HasMod`-gated) |
| **Weather Wonders 1.4.10** | CP, Cloudy Skies, **FTM**, More Nightly Events | CC (`[CC]`), FTM (`[FTM]`) | — |
| **Downhill Project 1.0.17** | CP, SpaceCore | FTM (`[FTM] Extras`) | GMCM, SVE/RSV/ES compat |
| **Distant Lands 2.3.0** | CP, SpaceCore | FTM (`[FTM]`) | many recolours |

Corrections to the starting list: SVE does not need SpaceCore. Weather Wonders' main pack also **requires FTM** directly. Aquarium does not need SpaceCore as a dependency, though it edits one SpaceCore asset (see below). RSV's manifest has FTM, Mail Framework, Quest Framework and SAAT inside `/* */` comments, so they are **not** dependencies any more. Custom NPC Exclusions is optional for RSV.

## Why SVE needs fewer: checked against its files

**Its own code.** `StardewValleyExpanded.dll` is 184 KB, 44 source files and about 7,200 lines. It does in-house what other mods import:

| SVE DLL file | Same job as | Notes |
|---|---|---|
| `FireflySpawner.cs` (256 lines) | Custom Companions fireflies (Weather Wonders) | Spawns fireflies in 6 named maps, including `WitchSwamp` |
| `CustomBackgrounds.cs` (286 lines) | MEEP/EMP-style map extras | Parallax backgrounds (Highlands) |
| `ConditionalLightSources.cs`, `TouchActionProperties.cs`, `ActionProperties.cs` | MEEP/EMP tile properties | Custom touch actions, `SVE_Lock`, lights |
| `HarmonyPatch_UntimedSpecialOrders.cs`, `AddSpecialOrdersAfterEvents.cs`, `SpecialOrderNPCIcons.cs` | EMP custom order boards (Aquarium) | Special-order tweaks |
| `CustomBuffs.cs` | — | Buffs by location (hot spring, Grandpa's Grove) |
| `Event.RegisterCommand("SVE_BadlandsDeath")`, `RegisterTileAction("DarkShrine…")` | SpaceCore event commands and actions | Uses vanilla 1.6 registration APIs directly |
| `SpaceShared/SpaceUtility.cs` | SpaceCore | spacechase0's shared helper code compiled in, not referenced |
| `ItemMigrator.cs`, `InstallationChecker.cs` | — | Save migration and a dependency checker |

The SVE content pack also leans hard on **vanilla 1.6 data**: 42 patches to `Data/Characters`, 30 to `Data/Locations`, 49 to `Data/Shops`, 11 to `Data/TriggerActions` and 16 to `Data/SpecialOrders`. Since 1.6 those built-in data assets cover most of what NPC and location frameworks used to do.

**Its own art.** 1,163 PNGs; 131 `.tmx` + 429 `.tbin` maps. Its 99 distinct tilesheets are SVE's own (`spring_SVE_Tilesheet2`, `z_SVEbuildingShadow`, `spring_z_extras`, `ForbiddenMaze_*`…) or vanilla. No HxW, Lumisteria or DaisyNiko sheet appears.

**Why it can:** SVE has a large team (FlashShifter, Esca and kittycatcasey in its code manifest). Esca also wrote FTM and EMP, so SVE's coders could build these features directly into SVE. Smaller teams reuse frameworks, so they don't have to write and maintain C# themselves.

**The one framework SVE keeps:** FTM, used heavily. It has 115 forage areas over 33 maps, 9 ore areas and 246 monster areas over 17 maps (Shadow Brutes and Shamans, Royal Serpents, Pepper Rex, Mummies…).

## Per-expansion findings

Effort scale: **S** = under 2 hours, **M** = an afternoon to a day, **L** = several days, **XL** = a week or more or not realistic.

### Stardew Aquarium 2.3.0 (5 required frameworks)

| Dependency | What it is used for (counts, examples) | Vanilla 1.6 replacement? | Effort |
|---|---|---|---|
| **Custom Companions** | `[CC]` pack: 61 walk-around "NPCs" (58 walking, 2 jumping, 1 flying), all `IdleBehavior: Wander`. Tourists 1–30+, Cameraman, Pelican, Sheriff and others, placed by **142 `CustomCompanions` map tile properties in 13 maps**, e.g. `SPAWN 1 Gervig91.StardewAquariumCC.Cameraman`. | **Partly.** Vanilla can't spawn wandering decorative sprites from data. Static tourists could become real but non-social NPCs (`Data/Characters` with `CanSocialize: false`, a schedule and `"Calendar": "HiddenAlways"`). That is 61 NPC entries, too heavy. The Aquarium DLL already exists, so a small critter-style spawner (as SVE and Distant Lands do for fireflies) could read the same 142 tile properties. | M (C# spawner) / L (NPC route) |
| **EMP** | One feature: a **custom special-order board**. 127 special orders use `"OrderType": "Esca.EMP/StardewAquarium/AquariumOrders"` (e.g. `assets/SpecialOrder/Anchovy.json`, `Angler.json`, `Goldie.json`), opened by 3 map tiles `Action: CustomBoard StardewAquarium/AquariumOrders`. | **Not by data alone, as far as I can tell.** Vanilla tile actions open only the town and Qi boards. But the Aquarium DLL already registers its own tile actions (`TileActions.cs`), so opening a `SpecialOrdersBoard` with its own order type is a small addition. | S–M |
| **Central Station** | One stop (`Mods/Pathoschild.CentralStation/Stops`, `patches/locations.json`) and the ticket machine map property in 4 seasonal exterior maps. The DLL still carries an old `ITrainStationApi`. | **Yes, mostly.** It's only a way to get there. A vanilla `Data/Locations` warp, a boat/bus `Action` tile, or a trigger-action warp could replace it, though the shared station menu would be lost. | S |
| **HxW Tilesheets** | 5 sheets (`hime_fountains`, `hime_outdoorfurniture(_front)`, `hime_plantlovers`, `hime_romanticfurniture`) in **6 maps**: `AquariumESRoom`, `KayaRoom`, `MNFKoiRoom`, `MNFRoom`, `RSVRoom`, `SVE`. Mostly the crossover rooms. | Vanilla has no such art. Repaint those tiles with vanilla or Aquarium-owned tiles, or ship a copy of the sheets (needs HxW's permission). | M (6 maps in Tiled) |
| Custom NPC Exclusions (undeclared) | Excludes Curator and Goldie from everything (`patches/characters.json`). | **Yes.** 1.6 `Data/Characters` fields: `CanSocialize`, `ItemDeliveryQuests`, `WinterStarParticipant`, `IntroductionsQuest`, `PerfectionScore`, `Calendar`, `SocialTab`. | S |
| SpaceCore (not declared) | 2 edits to `spacechase0.SpaceCore/TextureOverrides` (`patches/items.json`). These do nothing without SpaceCore. | N/A | — |

**Could need:** CP + its own DLL + HxW (or none if 6 rooms are repainted). That is 4 required frameworks down to 1–2.

### Ridgeside Village 2.5.17 (2 required frameworks + 2 packs)

| Dependency | Use | Vanilla? | Effort |
|---|---|---|---|
| **Custom Companions** | `[CC]` pack: 26 companions (19 walking, 7 flying): hotel Guests 1–10, farm chickens, cows and kiwi, spirit foxes, `Howdy`. They are spawned by 87 `"CustomCompanions": "Spawn …"` tile properties added through `EditMap` (`Data/DependencyData/CustomCompanions.json`: 72, `…Tourists.json`: 15), mostly in `LogCabinHotel2ndFloor` (15 patches). **3 rings** summon companions via `PeacefulEnd.CustomCompanions/Companions/0/Id` custom fields on items (`Data/Objects/Objects.json`). | **Partly.** Farm animals could become MEEP-free decorative critters only with code. Hotel guests could be non-social NPCs. Ring pets need code. RSV's DLL already patches rings (`Applying Harmony Patch "Rings…"`). | L (26 companions + rings) |
| **SpaceCore** | Content: **one** warp totem via `ObjectExtensionData` (`Data/Extras/SpaceCorePatches.json`). DLL: `SpaceEvents.OnEventFinished` in **4 places** (`ModEntry`, `Dateables`, `SpecialOrders`, `QuestController`). | Totem: no data field in vanilla, needs a few lines of C# in RSV's own DLL. Event-finished hook: a Harmony postfix on `Event.exitEvent`/`endBehaviors`, or event `action` commands at each event's end. | M |
| FTM (pack) | 17 forage areas (7 maps), 2 ore areas, 13 monster areas (spirit realm and Ridge Forest). | **Forage: yes**, `Data/Locations` `Forage` lists. **Monsters/ore: no**, vanilla has no data for those outside mines. | S for forage; monsters would be dropped |
| Custom NPC Exclusions (opt.) | 14 `Data/CustomNPCExclusions` patches (`Undreya/Helen/Belinda: ALL`, `ItemDelivery`, `WinterStar`, `Calendar`, `IslandVisit`…). | **Mostly yes** with 1.6 `Data/Characters` fields. `Greet`/`BeGreeted`/`TownEvent` have no direct vanilla field. | S–M |

**Could need:** CP + its own DLL (+ FTM pack if monsters are kept). Custom Companions is the big one.

### East Scarp Remastered 3.0.9 (5 required frameworks + FTM pack)

| Dependency | Use | Vanilla? | Effort |
|---|---|---|---|
| **Lumisteria Tilesheets (Indoor + Outdoor)** | 3 sheets: `lumi_towninterior`, `spring_mod_lumisteria_tilesheetsoutdoor_buildings`, `…_decorations`. Used in **53 maps** (village, inn, most house interiors, weddings, pirate ship, spouse rooms and patios). | No. Art. | XL (53 maps to repaint) |
| **HxW Tilesheets** | 4 sheets (`hime_farmersmarket`, `hime_kitchenclutter`, `hime_outdoorfurniture`, `hime_outdoorplants`) in **18 maps** (Community Greenhouse, Deep Mountains, Fairy Pool, Meadow Path, Scarp Crossing, Cemetery…). | No. Art. | L |
| **MEEP** | (a) **58 farm-animal spawn entries** in 8 `MEEP/FarmAnimals/SpawnData` patches (`East Scarp NPCs/assets/Data/MEEP_Animals.json`): alpacas, chicks, ducklings, fairy penguins, Valkyrie dog, void goats and more. (b) **One** `MEEP_CloseupInteraction_Image` picture on one furniture painting (6 tiles, via SpaceCore `FurnitureExtensionData`). No MEEP tile properties in any map. | No vanilla data for decorative animals. **But East Scarp's own DLL already has a critter system** (`Critters.cs`, `CritterSpawn.cs`, `CritterType.cs`, `SeaMonsterSpawner.cs`), so the animals could move there. The close-up picture could become a vanilla `Message`/letter-style popup or just be dropped. | M–L |
| **SpaceCore** | 7 features in content: warp totem (`ObjectExtensionData`), furniture tile actions (`FurnitureExtensionData`), surfboard schedule animation (`ScheduleAnimationExtensionData`, `Keanu.json`), `BooksellerInTown` custom field (`ToriLK.json`), `OnItemEaten` trigger + `PlaySound` action, `PlayEvent` action (`LumaJunimo.json`), and event commands `setDating` and `setRaining`. | Partly. Vanilla has trigger actions and `PlayEvent`-like actions, but no on-eaten trigger, totem field, schedule-animation size or furniture tile actions. Each is small C# for the existing DLL. | M–L (7 small features) |
| FTM (pack) | 19 forage areas (9 maps), 2 ore, 12 monster areas (Deep Dark, Smuggler Den, Tori's slime basement…). | Forage yes (`Data/Locations`); monsters/ore no. | S / drop |
| Central Station, Custom Companions (optional) | 2 Central Station patches (stops + tourists) and a warp tile, `HasMod`-gated. CC: 4 `HasMod` blocks in `Menagerie.json` + 1 in `Kataryna.json`. | Already optional. | — |

**Could need:** CP + its DLL + tilesheets. The tilesheet packs are the realistic floor; MEEP and SpaceCore could go with C# work.

### Weather Wonders 1.4.10 (4 required frameworks incl. CC pack)

| Dependency | Use | Vanilla? | Effort |
|---|---|---|---|
| **Cloudy Skies** | The core of the mod: **34 weather types** in `Mods/leclair.cloudyskies/WeatherData` (`Data/WeatherTypes/…`), with overlays (fog, clouds, acid rain, hailstorm layers), plus 7 Cloudy Skies trigger actions (`KillCrops`, `GrowCrops`, `UnWaterDirt`, `FertilizeDirt`…). | **Only the IDs.** 1.6 lets `Data/LocationContexts` add weather IDs, but they show and behave like sun: no visuals, music or effects. | XL (rewriting Cloudy Skies) |
| **More Nightly Events** | **One** event: `Data/NightlyEvents/Earthquake/Earthquake-Standard.json`. | No data hook for nightly farm events in vanilla. WW's own DLL could add one via a Harmony patch on `Utility.pickFarmEvent` (RSV does this: `PickFarmEvent_Postfix`). | S–M, or drop the earthquake |
| **Custom Companions** | **One** companion, `Firefly`, spawned from `Data/Critters.json` by `"CustomCompanions": "Spawn {{Random…}} Kana.WeatherWonders.CC.Firefly"`. | Vanilla 1.6 has a firefly critter class but no data to spawn it. **SVE (`FireflySpawner.cs`) and Distant Lands (a 14 KB DLL whose whole job is "Adds fireflies into witch swamp") both do this in their own code.** WW already ships a DLL. | S |
| FTM | 6 forage, 2 ore, 8 monster areas in vanilla maps (weather-gated). | Forage partly; monsters no. | S / drop |

**Could need:** CP + Cloudy Skies + its DLL. CC and MNE are easy to remove; Cloudy Skies is not.

### Downhill Project 1.0.17 (1 required framework + FTM pack)

| Dependency | Use | Vanilla? | Effort |
|---|---|---|---|
| **SpaceCore** | **Nothing found.** No `spacechase0` reference, SpaceCore asset, event command or token outside the manifest, and the DLL doesn't reference it. Possibly a leftover, or used in a way grep can't see. | Likely not needed at all. | S to test (load without it on a test save) |
| FTM (pack) | 1 forage area (`Downhill`), 1 ore area (`DH.Mine`). | Forage yes; mine ore no. | S |

**Could need:** CP only (+ its DLL), if the SpaceCore test passes.

### Distant Lands 2.3.0 (1 required framework + FTM pack)

| Dependency | Use | Vanilla? | Effort |
|---|---|---|---|
| **SpaceCore** | 3 `CookingRecipeOverrides` (e.g. Pemmican), used so a recipe can take **"any fish"** via context tags (`fish_ocean, fish_river…`) with a custom icon. | **Mostly.** Vanilla recipes accept category IDs, and `-4` = any fish. That covers this case without SpaceCore, minus the custom icon text. | S |
| FTM (pack) | 4 forage areas (Witch Swamp), 1 ore and 2 monster areas on the **Farm**. | Forage yes; farm monsters no. | S |

**Could need:** CP only (+ its existing firefly DLL).

## Summary table

| Expansion | Frameworks now (required + packs) | Realistic minimum | Hardest to drop |
|---|---:|---:|---|
| SVE | 2 (CP, FTM) | 2 | FTM (246 monster areas) |
| Aquarium | 6 (CP, CS, CC, EMP, HxW, +CC pack) | 2 (CP, HxW) | HxW art in 6 rooms |
| Ridgeside | 4 (CP, SpaceCore, CC, FTM) | 2 (CP, FTM) | Custom Companions (26 + rings) |
| East Scarp | 7 (CP, SpaceCore, MEEP, HxW, Lumi×2, FTM) | 4 (CP, HxW, Lumi×2) | Tilesheets (53 + 18 maps) |
| Weather Wonders | 5 (CP, Cloudy Skies, MNE, CC, FTM) | 2–3 (CP, Cloudy Skies, ±FTM) | Cloudy Skies |
| Downhill | 3 (CP, SpaceCore, FTM) | 1–2 | — |
| Distant Lands | 3 (CP, SpaceCore, FTM) | 1–2 | — |

Pattern: what vanilla data **can** replace is mostly small: Custom NPC Exclusions, Central Station travel, FTM forage, one recipe. What it **can't** replace (wandering decorative sprites, custom order boards, totems, weather visuals, nightly events, monster spawns) needs C#. Every one of these mods already ships a DLL, so the honest answer is "SVE-style": move the feature into the mod's own code, or keep the framework.

Also worth knowing: shared frameworks aren't only a cost. One copy of SpaceCore, FTM and CC serves several expansions here (FTM serves 6 of the 7). If one expansion drops a framework that another still needs, the user's Mods folder doesn't get smaller.

## The practical side

These are other authors' mods. Nexus permissions and the authors' own terms decide what can be shared. Editing them and **publishing** the changed version (or a "lite" fork, or a patch that ships their files) is not allowed without permission. That leaves two realistic options:

1. **A local trim, for the user only.** The safest version changes nothing inside the mods:
   - Leave out an optional `[FTM]` or `[CC]` pack folder where losing that content is fine. For example, without Weather Wonders' `[CC]` folder (and Custom Companions) you lose only the fireflies, because WW's main `[CS]` pack doesn't list CC. Its `Critters.json` spawn lines then simply do nothing. Without Distant Lands' `[FTM]` folder you lose the Witch Swamp forage and farm monsters.
   - Try Downhill without SpaceCore on a **test save** (`SaveBackup` is installed). The manifest would still demand it, so this needs a local manifest edit; keep the original.
   - Deeper trims (repainting maps, moving features into C#) mean maintaining a private fork against every update. That isn't worth it for one player, since the frameworks cost little at runtime.
   - Note: since every one of these frameworks is already installed and SMAPI loaded everything cleanly (see [expansion_compat.md](expansion_compat.md)), a trim gains a smaller Mods folder and fewer update checks, not stability.
2. **Ask the authors.** Specific, low-cost requests with the evidence above are the most likely to land:
   - Stardew Aquarium (Gervig91 / Cherry): open the order board from the existing DLL instead of EMP (127 orders, 3 board tiles); swap Central Station for a plain warp, or make it optional.
   - Weather Wonders (Kanadeyoru): spawn the one firefly from the existing DLL (as SVE and Distant Lands do) and make the earthquake/MNE optional.
   - Downhill (Kiyugamods): check whether SpaceCore is still needed; no use was found.
   - Distant Lands (Aimon111): use category `-4` (any fish) in place of the 3 SpaceCore recipe overrides.
   - Ridgeside and East Scarp: their framework use is deep (companions, rings, animals, 71 tilesheet maps). Asking them to drop frameworks is unlikely to succeed and isn't worth the authors' time.

## Method notes and limits

- Counts come from grepping `.json`/`.tmx` content and binary-searching `.tbin` maps for tilesheet names. HxW/Lumisteria matches are by the asset names those packs load (`Maps/hime_*`, `Maps/lumi_*`, `maps/*_mod_lumisteria_*`).
- DLL findings come from `ilspycmd` decompiles in a scratch folder (SVE, RSV, Aquarium, East Scarp) and string scans (the rest). Nothing was run, patched or installed.
- "Vanilla can't do X" claims are about 1.6.15 data assets without C#. They're the main judgement calls here: the special-order board and nightly events are the ones to recheck if this ever turns into real work.
