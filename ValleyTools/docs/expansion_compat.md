# Expansion compatibility reference

Generated from a live game on 2026-12-15 with G-Core's `gcore_dumpworld` command, on the test save. The raw data is in [data/world_dump.json](data/world_dump.json). Run `gcore_dumpworld` again after adding or updating expansions, then regenerate this file.

**Load check:** SMAPI 4.5.2 and Stardew Valley 1.6.15. All 27 mods and 23 content packs loaded, and the save loaded with no errors or warnings. The only alert was that Weather Wonders has a 1.5.3 beta available.

## Totals

| Mod | Locations | NPCs | Shops | Events in its own locations |
|---|---:|---:|---:|---:|
| Stardew Valley Expanded | 128 | 34 | 26 | 120 |
| Ridgeside Village | 86 | 60 | 17 | 297 |
| East Scarp | 60 | 38 | 12 | 194 |
| Stardew Aquarium | 10 | 2 | 3 | 3 |
| Downhill Project | 7 | 3 | 0 | 5 |
| Adventurer's Guild Expanded | 5 | 5 | 0 | 12 |
| Distant Lands | 1 | 0 | 0 | 0 |
| Central Station | 1 | 0 | 3 | 0 |
| Vanilla | 88 | 48 | 77 | 688 |
| **All** | 386 | 190 | 138 | 1319 (every location) |

Events that expansions add to vanilla places (Town, Forest, Mountain and so on) are counted under Vanilla, because the dump only sees the place an event happens in.
Weather Wonders, Cloudy Skies and More Nightly Events add no places or NPCs: they add weather types and night events.
Distant Lands adds one NPC, Goblin Zic (`Aimon111.WitchSwampOverhaulCP_GoblinZic`), but only once the Witch Swamp henchman is gone (mail flag `henchmanGone`), so the test save does not have him yet.
NPCs in the tables are credited to a mod by their home location; a few vanilla-looking names (Marlon, Morris, Gunther, Scarlett) are SVE copies with their own ids.

## What this means for G-Core

| G-Core feature | What the expansions change | Status |
|---|---|---|
| Teleport > Locations | 386 places in total; 317 are real places. The rest are behind-the-scenes: rooms where NPCs wait until their story starts (SVE warp rooms, Ridgeside hidden rooms, East Scarp waiting rooms), date and festival stages, and picture maps. | Done: those are left out of the list; `gcore_warpcheck` reports 0 places that need a look. |
| Teleport arrival tile | Expansion maps often have warps into walls or the void. | Done: arrival tiles are checked for solid ground; players can set their own with "Use my spot". |
| Location names | Many modded maps have no display name, Downhill names end in a full stop, and several places share a name (Scarp Inn, Spa, Ridgeside Event Hall). | Done: every name in the list was checked in the live game for codes, underscores, dots and brackets (none left), and places that share a name get the rest of their id in brackets, for example "Scarp Inn (Bath)". |
| Find villager | 190 NPCs, 142 of them from mods. Some wait in hidden rooms until their story starts; some have no name yet ("???"); SVE has its own Marlon, Gunther and Morris. | Done: villagers in hidden rooms and unnamed ones are left out (119 listed), and same-name copies show their full name ("Gunther Silvian", "Marlon Fay"). |
| Friendship tools, gifts, birthdays | Hearts and gifts read the game data, so modded villagers appear once met. 25 days have two or three birthdays. | Done: shared birthdays come as one message ("Birthdays today: Morgan, Rosa and Michael!"), and the Progress page says who shares the day. |
| Events | 1,319 events; heart events for modded NPCs are listed below. | Nothing to change: G-Core has no event list or event skipper today (it only marks two vanilla events seen when unlocking places). Any future event feature should read Data/Events, not a fixed list. |
| Shops | 61 modded shops. | To check: any "open shop" or price feature should use Data/Shops ids. |
| Weather (Weather Wonders, Cloudy Skies) | Adds 14 weathers (Mist, Heatwave, Hailstorm, Blood Moon and more) through Cloudy Skies. | Done: Time > Weather reads them from Cloudy Skies, for tomorrow and the weekly plan; tested overnight with Mist. |
| Night events (More Nightly Events) | Adds random night events. | To check: G-Core sleep/skip-night features. |
| Teleport into Central Station, Ridgeside cable car, Aquarium boat | These are normal locations; travel menus still work. | Nothing needed. |

## Stardew Valley Expanded

### NPCs (34)

| Id | Name | Romance | Social | Home | Birthday | Heart events |
|---|---|---|---|---|---|---:|
| Alesia | Alesia |  | False | Custom_Alesia_WarpRoom |  |  |
| Andy | Andy |  | True | Custom_AndyHouse | Spring 23 | 7 |
| Brianna | Brianna |  | False | Custom_Brianna_WarpRoom |  |  |
| Brock | Brock |  | False | Custom_Brock_WarpRoom |  |  |
| Camilla | Camilla |  | False | Custom_Camilla_WarpRoom |  |  |
| Cassandra | Cassandra |  | False | Custom_Cassandra_WarpRoom |  |  |
| Claire | Claire | yes | True | Custom_Claire_WarpRoom | Fall 8 | 6 |
| Cordelia | Cordelia |  | False | Custom_Cordelia_WarpRoom |  |  |
| Drake | Drake |  | False | Custom_Drake_WarpRoom |  |  |
| Edmund | Edmund |  | False | Custom_Edmund_WarpRoom |  |  |
| Emin | Emin |  | False | Custom_Emin_WarpRoom |  |  |
| Freya | Freya |  | False | Custom_Freya_WarpRoom |  |  |
| Gale | Gale |  | False | Custom_Gale_WarpRoom |  |  |
| Gertrude | Gertrude |  | False | Custom_Gertrude_WarpRoom |  |  |
| GuntherSilvian | Gunther |  | PLAYER_HAS_SEEN_EVENT Any 103042015 | ArchaeologyHouse | Winter 12 | 2 |
| HankSVE | Hank |  | False | Custom_ScarlettHouse |  |  |
| HighlandsDwarf | Dwarf |  | False | Custom_HighlandsDwarf_WarpRoom |  |  |
| Isaac | Isaac |  | False | Custom_Isaac_WarpRoom |  |  |
| Jadu | Jadu |  | False | Custom_Jadu_WarpRoom |  |  |
| Jolyne | Jolyne |  | False | Custom_Jolyne_WarpRoom |  |  |
| Lance | Lance | yes | True | Custom_Lance_WarpRoom | Spring 8 | 4 |
| MarlonFay | Marlon |  | True | AdventureGuild | Winter 19 | 3 |
| Martin | Martin |  | True | Custom_Martin_WarpRoom | Summer 6 | 3 |
| Morgan | Morgan |  | True | Custom_Morgan_WarpRoom | Fall 7 | 6 |
| MorrisTod | Morris |  | !PLAYER_HAS_SEEN_EVENT Any 191393 | Town | Spring 2 | 4 |
| Olivia | Olivia | yes | True | Custom_JenkinsHouse | Spring 15 | 6 |
| Peaches | Peaches |  | False | Custom_Peaches_WarpRoom |  |  |
| Sawyer | Sawyer |  | False | Custom_Sawyer_WarpRoom |  |  |
| Scarlett | Scarlett | yes | PLAYER_HAS_SEEN_EVENT Any 3691371 | Custom_ScarlettHouse | Summer 7 | 5 |
| ScarlettFake | Scarlett |  | False | Custom_Scarlett_WarpRoom |  |  |
| Sophia | Sophia | yes | True | Custom_SophiaHouse | Winter 27 | 7 |
| Susan | Susan |  | PLAYER_HAS_SEEN_EVENT Any 1000077 | Custom_SusanHouse | Fall 28 | 7 |
| Treyvon | Treyvon |  | False | Custom_ScarlettHouse |  |  |
| Victor | Victor | yes | True | Custom_JenkinsHouse | Summer 23 | 6 |

### Locations (128)

| Id | Shown as | Size | Outdoors | Events | Teleport |
|---|---|---|---|---:|---|
| Custom_AdventurerSummit | Adventurer Summit | 65x43 | yes | 6 | listed |
| Custom_Alesia_WarpRoom | Alesia Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_AndyCellar | Andy Cellar | 15x13 |  |  | listed |
| Custom_AndyHouse | Andy House | 25x23 |  | 5 | listed |
| Custom_Apples_WarpRoom | Apples Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_ApplesRoom | Apples Room | 19x15 |  | 1 | listed |
| Custom_Atlantis | Atlantis | 60x80 |  |  | listed |
| Custom_AuroraVineyard | Aurora Vineyard | 27x24 |  | 7 | listed |
| Custom_AuroraVineyardCellarRefurbished | Aurora Vineyard Cellar Refurbished | 19x15 |  |  | listed |
| Custom_AuroraVineyardPictureMap | Aurora Vineyard Picture Map | 25x19 |  |  | left out (behind the scenes) |
| Custom_AuroraVineyardRefurbished | Aurora Vineyard Refurbished | 27x24 |  | 1 | listed |
| Custom_BlueMoonVineyard | Blue Moon Vineyard | 57x80 | yes | 7 | listed |
| Custom_Brianna_WarpRoom | Brianna Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_Brock_WarpRoom | Brock Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_BusStop_NoBus | Bus Stop No Bus | 35x30 | yes |  | listed |
| Custom_Camilla_WarpRoom | Camilla Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_Cassandra_WarpRoom | Cassandra Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_CastleVillage_DayEnd_WarpRoom | Castle Village Day End Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_CastleVillageOutpost | Castle Village Outpost | 65x55 |  | 1 | listed |
| Custom_Charlie_WarpRoom | Charlie Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_Claire_WarpRoom | Claire Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_ClaireHouse | Claire House | 17x19 |  | 1 | listed |
| Custom_Cordelia_WarpRoom | Cordelia Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_Countryside_BusStop_Bus | Countryside Bus Stop Bus | 40x30 | yes |  | listed |
| Custom_Countryside_BusStop_NoBus | Countryside Bus Stop No Bus | 40x30 | yes |  | listed |
| Custom_Countryside_ClaireHouse | Countryside Claire House | 50x40 | yes |  | listed |
| Custom_CrimsonBadlands | Crimson Badlands | 240x156 |  |  | listed |
| Custom_CrimsonBadlandsMap | Crimson Badlands Map | 20x11 |  |  | left out (behind the scenes) |
| Custom_DayEnd_WarpRoom | Day End Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_DesertRailway | Desert Railway | 42x20 |  | 3 | listed |
| Custom_DiamondCavern | Diamond Cavern | 35x44 |  |  | listed |
| Custom_DinoIsland_North | Dino Island North | 80x40 |  |  | left out (cutscene map) |
| Custom_DinoIsland_South | Dino Island South | 70x135 | yes |  | listed |
| Custom_Drake_WarpRoom | Drake Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_Edmund_WarpRoom | Edmund Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_Emin_WarpRoom | Emin Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_EnchantedGrove | Enchanted Grove | 61x51 |  | 1 | listed |
| Custom_FableReef | Fable Reef | 85x72 | yes | 3 | listed |
| Custom_FakeEnchantedGrove | Fake Enchanted Grove | 61x51 | yes |  | listed |
| Custom_FakeEnchantedGrove2 | Fake Enchanted Grove 2 | 61x51 |  |  | listed |
| Custom_FirstSlashGuestRoom | First Slash Guest Room | 11x12 |  | 3 | listed |
| Custom_FirstSlashGuild | First Slash Guild | 30x32 |  | 1 | listed |
| Custom_FirstSlashHallway | First Slash Hallway | 50x13 |  |  | listed |
| Custom_ForbiddenMaze | Forbidden Maze | 156x156 |  |  | listed |
| Custom_ForestWest | Western Cindersap Forest | 156x156 | yes | 8 | listed |
| Custom_ForestWestOld | Forest West Old | 45x25 | yes |  | listed |
| Custom_Freya_WarpRoom | Freya Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_GaldoranVoid | Galdoran Void | 50x35 |  |  | listed |
| Custom_Gale_WarpRoom | Gale Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_Garden | Garden | 45x40 | yes | 1 | listed |
| Custom_Gertrude_WarpRoom | Gertrude Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_GoGoatRanch | Go Goat Ranch | 85x55 | yes |  | listed |
| Custom_GoGoatRanch_Interior | Go Goat Ranch Interior | 20x30 |  |  | listed |
| Custom_GrampletonCoast | Grampleton Coast | 200x35 | yes |  | listed |
| Custom_GrampletonFields_Small | Grampleton Fields Small | 50x60 | yes | 1 | listed |
| Custom_GrampletonSuburbs | Suburbs | 65x38 | yes | 4 | listed |
| Custom_GrampletonSuburbsOutskirts | Grampleton Outskirts | 55x156 | yes |  | listed |
| Custom_GrampletonSuburbsTrainStation | Train Station | 65x30 | yes | 2 | listed |
| Custom_GrampletonTrainStation | Grampleton Train Station | 50x23 |  |  | listed |
| Custom_GrandpasShed | Grandpas Shed | 32x18 |  | 1 | listed |
| Custom_GrandpasShedGreenhouse | Grandpas Shed Greenhouse | 35x22 |  |  | listed |
| Custom_GrandpasShedOutside | Grandpa's Shed Outside | 50x30 | yes | 1 | listed |
| Custom_GrandpasShedRuins | Grandpas Shed Ruins | 32x18 |  | 2 | listed |
| Custom_GrenvilleFalls | Grenville Falls | 55x35 |  |  | listed |
| Custom_GuntherExpedition1 | Gunther Expedition 1 | 29x25 |  |  | left out (behind the scenes) |
| Custom_GuntherExpedition2 | Gunther Expedition 2 | 35x30 |  |  | left out (behind the scenes) |
| Custom_GunthersRoom | Gunthers Room | 22x16 |  |  | listed |
| Custom_HanksGarage | Hanks Garage | 15x13 |  |  | listed |
| Custom_HenchmanBackyard | Forbidden Maze (Henchman Backyard) | 66x40 |  |  | listed |
| Custom_HenchmanHouse | Henchman House | 11x12 |  | 1 | listed |
| Custom_Highlands | Highlands | 156x156 | yes | 4 | listed |
| Custom_HighlandsCavern | Highlands Cavern | 156x156 |  | 2 | listed |
| Custom_HighlandsCavernPrison | Highlands Cavern Prison | 40x35 |  | 4 | listed |
| Custom_HighlandsCavernPrisonEvent | Highlands Cavern Prison Event | 40x35 |  |  | listed |
| Custom_HighlandsDwarf_WarpRoom | Highlands Dwarf Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_HighlandsOutpost | Highlands Outpost | 15x11 |  | 2 | listed |
| Custom_Highway | Highway | 156x32 |  |  | listed |
| Custom_IridiumQuarry | Iridium Quarry | 70x40 |  |  | listed |
| Custom_Isaac_WarpRoom | Isaac Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_Jadu_WarpRoom | Jadu Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_JenkinsHouse | Jenkins House | 40x46 |  | 11 | listed |
| Custom_JojaEmporium | Joja Emporium | 35x29 |  | 2 | listed |
| Custom_JojaPetStore | Joja Pet Store | 18x18 |  |  | listed |
| Custom_Jolyne_WarpRoom | Jolyne Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_JunimoWoods | Junimo Woods | 100x110 | yes | 4 | listed |
| Custom_Krobus_WarpRoom | Krobus Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_Lance_WarpRoom | Lance Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_LanceSecretWarp | Lance Secret Warp | 42x27 | yes |  | listed |
| Custom_MarnieShed | Marnie Shed | 18x10 |  | 2 | listed |
| Custom_Martin_WarpRoom | Martin Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_Morgan_WarpRoom | Morgan Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_MorrisHouse | Morris House | 21x30 |  | 1 | listed |
| Custom_MorrisProperty | Morris Property | 57x40 | yes | 2 | listed |
| Custom_MovieTheaterScreen_ClaireEvent | Movie Theater Screen Claire Event | 14x17 |  |  | listed |
| Custom_OliviaCellar | Olivia Cellar | 18x13 |  | 1 | listed |
| Custom_Peaches_WarpRoom | Peaches Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_SakuraVineyard | Sakura Vineyard | 75x45 |  |  | listed |
| Custom_SakuraVineyardCellar | Sakura Vineyard Cellar | 30x26 |  |  | listed |
| Custom_SakuraVineyardCottage | Sakura Vineyard Cottage | 55x40 |  |  | listed |
| Custom_SakuraVineyardCottageInterior | Sakura Vineyard Cottage Interior | 15x15 |  |  | listed |
| Custom_SakuraVineyardDiningRoom | Sakura Vineyard Dining Room | 25x21 |  |  | listed |
| Custom_Sandy_WarpRoom | Sandy Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_Sawyer_WarpRoom | Sawyer Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_Scarlett_WarpRoom | Scarlett Warp Room | 7x7 |  |  | left out (behind the scenes) |
| Custom_ScarlettHouse | Scarlett House | 26x30 |  | 1 | listed |
| Custom_ShearwaterBridge | Shearwater Bridge | 60x40 | yes | 2 | listed |
| Custom_SophiaCellar | Sophia Cellar | 25x15 |  |  | listed |
| Custom_SophiaHouse | Sophia House | 30x30 |  | 10 | listed |
| Custom_SpriteSpring2 | Sprite Spring | 65x40 | yes | 2 | listed |
| Custom_SpriteSpringCave | Sprite Spring Cave | 19x15 |  |  | listed |
| Custom_StardustFarmPictureMap | Stardust Farm Picture Map | 21x21 |  |  | left out (behind the scenes) |
| Custom_SusanHouse | Susan House | 31x23 |  | 3 | listed |
| Custom_SVESummit | Summit (SVE) | 30x30 | yes |  | listed |
| Custom_TownEast | Town East | 40x30 | yes | 1 | listed |
| Custom_TreasureCave | Treasure Cave | 21x18 |  | 2 | listed |
| Custom_VictorSummit | Victor Summit | 39x40 | yes |  | listed |
| Custom_Void | Void | 5x5 |  | 1 | listed |
| Custom_VoidDen | Void Den | 35x35 |  |  | listed |
| Custom_WillyRoom | Willy Room | 12x10 |  |  | listed |
| Custom_WizardBasement | Wizard Basement | 29x26 |  | 2 | listed |
| Custom_WoodsCompat | Woods Compat | 60x32 | yes |  | listed |
| Custom_ZCCC_Courtyard | ZCCC Courtyard | 61x25 |  |  | listed |
| Custom_ZCCC_Entrance | ZCCC Entrance | 60x37 |  |  | listed |
| Custom_ZCCC_FoodCourt | ZCCC Food Court | 37x21 |  |  | listed |
| Custom_ZCCC_MainHall | ZCCC Main Hall | 42x26 |  |  | listed |
| Custom_ZCCC_Stage | ZCCC Stage | 33x25 |  |  | listed |
| Custom_ZCCC_VendorFloor | ZCCC Vendor Floor | 37x19 |  |  | listed |
| Custom_ZuzuCityStreet | Zuzu City Street | 79x24 |  |  | listed |

### Shops (26)

| Id | Owner | Items |
|---|---|---:|
| FlashShifter.StardewValleyExpandedCP_AuroraLedger | AnyOrNone | 1 |
| FlashShifter.StardewValleyExpandedCP_SophiaLedger | AnyOrNone | 6 |
| FlashShifter.StardewValleyExpandedCP_AlesiaVendor | AnyOrNone | 6 |
| FlashShifter.StardewValleyExpandedCP_IsaacVendor | AnyOrNone | 5 |
| FlashShifter.StardewValleyExpandedCP_CamillaVendor | AnyOrNone | 4 |
| FlashShifter.StardewValleyExpandedCP_HighlandsDwarfShop | AnyOrNone | 57 |
| FlashShifter.StardewValleyExpandedCP_AdventurerLedger | AnyOrNone | 17 |
| FlashShifter.StardewValleyExpandedCP_BearVendor | AnyOrNone | 11 |
| FlashShifter.StardewValleyExpandedCP_BlueJunimoVendor | AnyOrNone | 11 |
| FlashShifter.StardewValleyExpandedCP_GreyJunimoVendor | AnyOrNone | 11 |
| FlashShifter.StardewValleyExpandedCP_RedJunimoVendor | AnyOrNone | 29 |
| FlashShifter.StardewValleyExpandedCP_YellowJunimoVendor | AnyOrNone | 7 |
| FlashShifter.StardewValleyExpandedCP_OrangeJunimoVendor | AnyOrNone | 48 |
| FlashShifter.StardewValleyExpandedCP_PurpleJunimoVendor | AnyOrNone | 5 |
| FlashShifter.StardewValleyExpandedCP_BrooklynVendor | AnyOrNone | 48 |
| FlashShifter.StardewValleyExpandedCP_ZoeyVendor | AnyOrNone | 13 |
| FlashShifter.StardewValleyExpandedCP_ChloeVendor1 | AnyOrNone | 9 |
| FlashShifter.StardewValleyExpandedCP_ChloeVendor2 | AnyOrNone | 5 |
| FlashShifter.StardewValleyExpandedCP_ChloeVendor3 | AnyOrNone | 7 |
| FlashShifter.StardewValleyExpandedCP_ChloeVendor4 | AnyOrNone | 6 |
| FlashShifter.StardewValleyExpandedCP_JaceVendor | AnyOrNone | 47 |
| FlashShifter.StardewValleyExpandedCP_AxelVendor1 | AnyOrNone | 5 |
| FlashShifter.StardewValleyExpandedCP_AxelVendor2 | AnyOrNone | 11 |
| FlashShifter.StardewValleyExpandedCP_LewisLedger | AnyOrNone | 1 |
| FlashShifter.StardewValleyExpandedCP_MorrisLedger | AnyOrNone | 1 |
| FlashShifter.StardewValleyExpandedCP_FurnitureCatalogue2 | AnyOrNone | 1 |

### Heart events

| NPC | Hearts | Location | Event id |
|---|---:|---|---|
| Andy | 0 | Forest | 5000000 |
| Andy | 2 | Town | 5000001 |
| Andy | 4 | SeedShop | 5000009 |
| Andy | 6 | Forest | 5000002 |
| Andy | 7 | Farm | 7472145 |
| Andy | 8 | Forest | 5000003 |
| Andy | 10 | Farm | 1337307 |
| Claire | 0 | JojaMart | 3219870 |
| Claire | 2 | Saloon | 3219871 |
| Claire | 2 | Saloon | 3219871 |
| Claire | 4 | Town | 3219872 |
| Claire | 10 | Town | 3219875 |
| Claire | 10 | Town | 3219875 |
| Gunther | 2 | ArchaeologyHouse | 2468000 |
| Gunther | 6 | AdventureGuild | 2468003 |
| Lance | 6 | Custom_Highlands | 65360190 |
| Lance | 10 | Custom_FableReef | 65360195 |
| Lance | 10 | Custom_FableReef | 65360196 |
| Lance | 14 | IslandWest | SVE.Lance.14heart |
| Marlon | 4 | Railroad | 1004200 |
| Marlon | 4 | Railroad | 1004200 |
| Marlon | 5 | Custom_AdventurerSummit | 1090501 |
| Martin | 2 | JojaMart | 3219970 |
| Martin | 4 | ArchaeologyHouse | 3219971 |
| Martin | 6 | JojaMart | 3219972 |
| Morgan | 2 | WizardHouse | 5978929 |
| Morgan | 4 | Forest | 5978935 |
| Morgan | 5 | Forest | 7143050 |
| Morgan | 5 | Forest | 7143050 |
| Morgan | 6 | WizardHouse | 5978936 |
| Morgan | 10 | Farm | 5978938 |
| Morris | 2 | Town | 6663501 |
| Morris | 4 | JojaMart | 6663411 |
| Morris | 6 | Town | 6663915 |
| Morris | 8 | Town | 6665290 |
| Olivia | 2 | Custom_JenkinsHouse | 4000001 |
| Olivia | 4 | Town | 4000002 |
| Olivia | 6 | Custom_JenkinsHouse | 4000004 |
| Olivia | 8 | Saloon | 4000003 |
| Olivia | 8 | Farm | 7086801 |
| Olivia | 14 | FarmHouse | 8982819 |
| Scarlett | 0 | Custom_BlueMoonVineyard | 3691380 |
| Scarlett | 0 | Forest | 3691382 |
| Scarlett | 0 | Railroad | 3691381 |
| Scarlett | 2 | Custom_GrampletonSuburbs | 3691374 |
| Scarlett | 8 | FarmHouse | SVE.Scarlett.ThemeAdded |
| Sophia | 0 | Custom_BlueMoonVineyard | 8185290 |
| Sophia | 0 | SeedShop | 5000009 |
| Sophia | 2 | Custom_BlueMoonVineyard | 8185291 |
| Sophia | 4 | Town | 8185292 |
| Sophia | 6 | Town | 8185293 |
| Sophia | 8 | Town | 8185295 |
| Sophia | 10 | Custom_SophiaHouse | 8185296 |
| Susan | 0 | SeedShop | 5000009 |
| Susan | 0 | Farm | 7387851 |
| Susan | 2 | Railroad | 1000078 |
| Susan | 4 | Railroad | 1000079 |
| Susan | 6 | Farm | 7374831 |
| Susan | 7 | Railroad | 1000080 |
| Susan | 10 | Custom_SusanHouse | 1000083 |
| Victor | 2 | Custom_JenkinsHouse | 2000000 |
| Victor | 3 | Custom_ShearwaterBridge | 2000050 |
| Victor | 4 | Town | 2000001 |
| Victor | 6 | Town | 2000002 |
| Victor | 8 | Custom_JenkinsHouse | 2000003 |
| Victor | 10 | Town | 2000004 |

## Ridgeside Village

### NPCs (60)

| Id | Name | Romance | Social | Home | Birthday | Heart events |
|---|---|---|---|---|---|---:|
| Acorn | Lil Acorn |  | FALSE | Custom_Ridgeside_RSVHiddenWarp2 |  |  |
| Aguar | Mr. Aguar |  |  | Custom_Ridgeside_AguarBasement | Summer 25 | 4 |
| Alissa | Alissa | yes |  | Custom_Ridgeside_AlissaHouse | Spring 5 | 6 |
| Althea | Althea |  | FALSE | Custom_Ridgeside_RSVHiddenWarp |  |  |
| Anton | Anton |  |  | Custom_Ridgeside_3Bros2ndFloor | Spring 9 | 6 |
| Ariah | Ariah |  |  | Custom_Ridgeside_PurpleMansion2ndFloor | Fall 4 | 3 |
| Belinda | Belinda |  | FALSE | Custom_Ridgeside_RSVHiddenWarp2 |  |  |
| Bert | Bert |  |  | Custom_Ridgeside_BertHouse2ndFloor | Spring 28 | 5 |
| Blair | Blair | yes |  | Custom_Ridgeside_BlairHouse | Winter 5 | 5 |
| Bliss | Bliss |  | FALSE | Custom_Ridgeside_RSVHiddenWarp2 |  |  |
| Bryle | Bryle |  | PLAYER_HAS_SEEN_EVENT Host 75160375 | Custom_Ridgeside_RSVHiddenWarp2 | Summer 1 | 8 |
| Carmen | Carmen |  |  | Custom_Ridgeside_BlairHouse | Fall 21 | 3 |
| Corine | Corine | yes |  | Custom_Ridgeside_EzekielHouse | Fall 26 | 7 |
| Daia | Daia |  | PLAYER_HAS_SEEN_EVENT Host 75160263 | Custom_Ridgeside_RSVHiddenWarp2 |  | 5 |
| Ezekiel | Ezekiel |  |  | Custom_Ridgeside_EzekielHouse | Spring 12 | 4 |
| Faye | Faye |  |  | Custom_Ridgeside_FayeHouse | Summer 12 | 7 |
| Flor | Flor | yes |  | Custom_Ridgeside_LogCabinHotel2ndFloor | Summer 14 | 6 |
| Freddie | Freddie |  |  | Custom_Ridgeside_FreddieHouse | Winter 18 | 4 |
| Helen | Helen |  | FALSE | Custom_Ridgeside_RSVHiddenWarp2 |  |  |
| Ian | Ian | yes |  | Custom_Ridgeside_IanHouse | Fall 14 | 6 |
| Irene | Irene |  |  | Custom_Ridgeside_PurpleMansion | Winter 27 | 6 |
| Jeric | Jeric | yes |  | Custom_Ridgeside_JericHouse | Winter 2 | 5 |
| Jio | Jio |  | PLAYER_HAS_SEEN_EVENT Host 75160263 | Custom_Ridgeside_RSVNinjaHouse |  | 6 |
| June | June | yes | PLAYER_HAS_SEEN_EVENT Host 94620000 | Custom_Ridgeside_RSVHiddenWarp2 | Fall 12 | 7 |
| Keahi | Keahi |  |  | Custom_Ridgeside_PikaHouse | Winter 11 | 4 |
| Kenneth | Kenneth | yes |  | Custom_Ridgeside_KennethHouse | Summer 18 | 6 |
| Kiarra | Kiarra | yes |  | Custom_Ridgeside_3Bros2ndFloor | Summer 13 | 6 |
| Kimpoi | Kimpoi |  | PLAYER_HAS_SEEN_EVENT Host 75160251 | Custom_Ridgeside_RSVHiddenWarp2 | Fall 5 | 2 |
| Kiwi | Kiwi |  | PLAYER_HAS_SEEN_EVENT Current 75160188 | Custom_Ridgeside_RSVHiddenWarp |  | 4 |
| Lenny | Lenny |  |  | Custom_Ridgeside_LennyHouse | Summer 16 | 4 |
| Lola | Lola |  |  | Custom_Ridgeside_FreddieHouse | Summer 2 | 4 |
| Lorenzo | Lorenzo |  |  | Custom_Ridgeside_3Bros2ndFloor | Fall 1 | 4 |
| Lorraine | Lorraine |  | FALSE | Custom_Ridgeside_RSVHiddenWarp |  |  |
| Louie | Louie |  |  | Custom_Ridgeside_PurpleMansion2ndFloor | Winter 16 | 3 |
| Maddie | Maddie | yes |  | Custom_Ridgeside_MaddieHouse | Fall 23 | 6 |
| Maive | Maive |  |  | Custom_Ridgeside_PurpleMansion2ndFloor | Spring 14 | 3 |
| Malaya | Malaya |  | PLAYER_HAS_SEEN_EVENT Host 75160251 | Custom_Ridgeside_RSVHiddenWarp2 | Summer 27 | 4 |
| Nadaline | Nadaline |  | FALSE | Custom_Ridgeside_RSVHiddenWarp |  |  |
| Naomi | Naomi |  | PLAYER_HAS_SEEN_EVENT Host 75160249 | Custom_Ridgeside_RSVHiddenWarp2 | Spring 18 | 4 |
| Olga | Olga |  |  | Custom_Ridgeside_BertHouse2ndFloor | Summer 9 | 4 |
| Paula | Paula |  |  | Custom_Ridgeside_PaulaClinic | Fall 27 | 6 |
| Philip | Philip | yes |  | Custom_Ridgeside_LogCabinHotel2ndFloor | Spring 17 | 7 |
| Pika | Pika |  |  | Custom_Ridgeside_PikaHouse | Winter 21 | 4 |
| Pipo | Pipo |  | FALSE | Custom_Ridgeside_RSVHiddenWarp2 |  |  |
| Raeriyala | Raeriyala |  | FALSE | Custom_Ridgeside_RSVHiddenWarp2 |  |  |
| RelicSpirit | ??? |  | FALSE | Custom_Ridgeside_RSVHiddenWarp |  |  |
| Richard | Richard |  |  | Custom_Ridgeside_LogCabinHotel3rdFloor | Fall 3 | 4 |
| Sari | Sari |  | FALSE | Custom_Ridgeside_RSVHiddenWarp2 |  |  |
| Sean | Sean | yes |  | Custom_Ridgeside_IanHouse | Spring 22 | 5 |
| Shanice | Shanice |  |  | Custom_Ridgeside_3Bros2ndFloor | Winter 26 | 3 |
| Shiro | Shiro | yes |  | Custom_Ridgeside_ShiroHouse | Winter 28 | 7 |
| Sonny | Sonny |  |  | Custom_Ridgeside_PurpleMansion | Spring 28 | 4 |
| Torts | Torts |  |  | Custom_Ridgeside_RidgesideVillage | Spring 1 | 7 |
| TreehouseGirl | ??? |  | FALSE | Custom_Ridgeside_RSVHiddenWarp |  |  |
| Trinnie | Trinnie |  |  | Custom_Ridgeside_BertHouse2ndFloor | Spring 16 | 4 |
| Undreya | Undreya |  | PLAYER_HAS_SEEN_EVENT Host 75160386 | Custom_Ridgeside_RSVAbandonedHouse |  |  |
| Ysabelle | Ysabelle | yes |  | Custom_Ridgeside_LogCabinHotel2ndFloor | Spring 11 | 6 |
| Yuuma | Yuuma |  |  | Custom_Ridgeside_ShiroHouse | Fall 4 | 5 |
| Zachary | Zachary |  | FALSE | Custom_Ridgeside_RSVHiddenWarp |  |  |
| Zayne | Zayne |  | PLAYER_HAS_SEEN_EVENT Host 75160338 | Custom_Ridgeside_RSVHiddenWarp2 | Fall 2 | 6 |

### Locations (86)

| Id | Shown as | Size | Outdoors | Events | Teleport |
|---|---|---|---|---:|---|
| Custom_Ridgeside_3Bros | Heaps Store | 24x20 |  | 7 | listed |
| Custom_Ridgeside_3Bros2ndFloor | Heaps Store 2F | 24x22 |  | 1 | listed |
| Custom_Ridgeside_AguarBasement | Water Research Facility Basement | 11x12 |  | 2 | listed |
| Custom_Ridgeside_AguarCave | Underground Cave | 20x30 |  |  | listed |
| Custom_Ridgeside_AguarCaveFixed | Ridgeside Aguar Cave Fixed | 20x30 |  |  | listed |
| Custom_Ridgeside_AguarCaveFixed_alt | Ridgeside Aguar Cave Fixed alt | 20x30 |  |  | listed |
| Custom_Ridgeside_AguarLab | Water Research Facility | 30x18 |  | 5 | listed |
| Custom_Ridgeside_AlissaHouse | Nightingale Orchard Shop | 25x15 |  | 3 | listed |
| Custom_Ridgeside_AlissaShed | Nightingale Orchard Farm | 16x18 |  | 2 | listed |
| Custom_Ridgeside_AmethyneCorp | Ridgeside Amethyne Corp | 28x27 |  |  | listed |
| Custom_Ridgeside_AmethyneJewelry | Ridgeside Amethyne Jewelry | 32x23 |  |  | listed |
| Custom_Ridgeside_AmethyneMine | Ridgeside Amethyne Mine | 33x20 |  |  | listed |
| Custom_Ridgeside_BertHouse | Liden Residence | 21x16 |  | 9 | listed |
| Custom_Ridgeside_BertHouse2ndFloor | Liden Residence 2F | 21x16 |  |  | listed |
| Custom_Ridgeside_BlairHouse | Rivera Residence | 32x16 |  | 4 | listed |
| Custom_Ridgeside_EmberNight | Ridgeside Village | 80x80 | yes |  | left out (behind the scenes) |
| Custom_Ridgeside_EzekielHouse | Daniels House | 34x23 |  | 4 | listed |
| Custom_Ridgeside_EzekielPic | Ridgeside Ezekiel Pic | 15x13 |  |  | left out (behind the scenes) |
| Custom_Ridgeside_FayeHouse | Faye's Clothingshop | 15x21 |  | 3 | listed |
| Custom_Ridgeside_FreddieHouse | Bladebane Residence | 17x18 |  | 6 | listed |
| Custom_Ridgeside_IanHouse | Odd Jobs Services | 16x20 |  | 2 | listed |
| Custom_Ridgeside_JericHouse | Blooming Hill Farm | 24x18 |  | 2 | listed |
| Custom_Ridgeside_JuneNPC_ResortDate | Ridgeside June NPC Resort Date | 43x60 | yes |  | left out (behind the scenes) |
| Custom_Ridgeside_KennethHouse | Electrician's House | 19x13 |  | 2 | listed |
| Custom_Ridgeside_KiarraPick | Ridgeside Kiarra Pick | 15x13 |  |  | left out (behind the scenes) |
| Custom_Ridgeside_LennyHouse | Ridgeside Village Administration | 29x14 |  | 10 | listed |
| Custom_Ridgeside_LogCabinEventHall | Ridgeside Event Hall (Log Cabin) | 30x32 |  |  | listed |
| Custom_Ridgeside_LogCabinEventHall_Ballroom | Ridgeside Event Hall (Log Cabin Ballroom) | 30x32 |  |  | listed |
| Custom_Ridgeside_LogCabinEventHall_Birthday | Ridgeside Event Hall (Log Cabin Birthday) | 30x32 |  |  | left out (behind the scenes) |
| Custom_Ridgeside_LogCabinEventHall_NightParty | Ridgeside Event Hall (Log Cabin Night Party) | 30x32 |  |  | left out (behind the scenes) |
| Custom_Ridgeside_LogCabinEventHall_WeddingReception | Ridgeside Event Hall (Log Cabin Wedding Reception) | 30x32 |  |  | left out (behind the scenes) |
| Custom_Ridgeside_LogCabinEventHall_WeddingReception_Temp | Ridgeside Event Hall (Log Cabin Wedding Reception) | 30x32 |  |  | left out (behind the scenes) |
| Custom_Ridgeside_LogCabinHotel2ndFloor | Log Cabin Hotel 2F | 75x28 |  | 4 | listed |
| Custom_Ridgeside_LogCabinHotel3rdFloor | Log Cabin Hotel 3F | 26x18 |  | 5 | listed |
| Custom_Ridgeside_LogCabinHotelLobby | Log Cabin Hotel Lobby | 46x18 |  | 20 | listed |
| Custom_Ridgeside_LolaShed | Lola's Shed | 19x18 |  | 1 | listed |
| Custom_Ridgeside_MaddieHouse | Pickens Residence | 23x18 |  | 4 | listed |
| Custom_Ridgeside_MysticFalls1 | The Falls of Companionship | 29x20 |  |  | listed |
| Custom_Ridgeside_MysticFalls2 | The Falls of Love | 29x20 |  |  | listed |
| Custom_Ridgeside_MysticFalls3 | The Falls of Sacrifice | 29x20 |  |  | listed |
| Custom_Ridgeside_OldRSVKids | Ridgeside Old Kids | 15x13 |  |  | left out (behind the scenes) |
| Custom_Ridgeside_PaulaClinic | Ridgeside Clinic | 23x20 |  | 9 | listed |
| Custom_Ridgeside_PikaHouse | Akina Residence | 22x18 |  | 4 | listed |
| Custom_Ridgeside_PrincessVilleDate | Ridgeside Princess Ville Date | 120x60 | yes |  | left out (behind the scenes) |
| Custom_Ridgeside_PurpleMansion | Amethyne Mansion | 60x50 |  | 13 | listed |
| Custom_Ridgeside_PurpleMansion2ndFloor | Amethyne Mansion 2F | 48x29 |  | 1 | listed |
| Custom_Ridgeside_PurpleMansion_Ball | Ridgeside Purple Mansion Ball | 60x50 |  |  | left out (behind the scenes) |
| Custom_Ridgeside_Ridge | The Ridge | 110x50 | yes | 23 | listed |
| Custom_Ridgeside_Ridge_KennethDate_OFF | Ridgeside Ridge Kenneth Date OFF | 32x29 | yes |  | left out (behind the scenes) |
| Custom_Ridgeside_Ridge_KennethDate_ON | Ridgeside Ridge Kenneth Date ON | 32x29 | yes |  | left out (behind the scenes) |
| Custom_Ridgeside_RidgeFalls | Ridge Falls | 80x61 | yes | 32 | listed |
| Custom_Ridgeside_RidgeForest | The Ridge Forest | 170x150 | yes | 3 | listed |
| Custom_Ridgeside_RidgePond | Ridge Pond | 30x22 | yes |  | listed |
| Custom_Ridgeside_RidgesideVillage | Ridgeside Village | 170x150 | yes | 67 | listed |
| Custom_Ridgeside_RidgesideVillage_CookOff | Ridgeside Village Cook Off | 170x150 | yes |  | left out (behind the scenes) |
| Custom_Ridgeside_RidgesideVillage_Event | Ridgeside Village | 50x50 | yes |  | left out (behind the scenes) |
| Custom_Ridgeside_RidgesideVillage_Fashion | Ridgeside Village Fashion | 50x50 | yes |  | left out (behind the scenes) |
| Custom_Ridgeside_RSVAbandonedHouse | Ridgeside's Abandoned House | 12x12 |  | 2 | listed |
| Custom_Ridgeside_RSVCableCar | Cable Car Station | 35x30 | yes | 5 | listed |
| Custom_Ridgeside_RSVCliff | Ridgeside Cliff | 108x40 | yes | 19 | listed |
| Custom_Ridgeside_RSVCliff_AlissaDate | Ridgeside Cliff Alissa Date | 108x40 | yes |  | left out (behind the scenes) |
| Custom_Ridgeside_RSVCliff_FayeDate | Ridgeside Cliff Faye Date | 108x40 | yes |  | left out (behind the scenes) |
| Custom_Ridgeside_RSVCorineDate | Ridgeside Corine Date | 40x25 | yes |  | left out (behind the scenes) |
| Custom_Ridgeside_RSVEvacuationCenter | Ridgeside Evacuation Center | 30x30 | yes |  | listed |
| Custom_Ridgeside_RSVGathering | The Ridge (Gathering) | 170x150 | yes |  | listed |
| Custom_Ridgeside_RSVGreenhouse1 | Ridgeside Community Greenhouse | 50x35 |  | 1 | listed |
| Custom_Ridgeside_RSVGreenhouse2 | Phantom Greenhouse | 20x24 |  | 3 | listed |
| Custom_Ridgeside_RSVHiddenWarp | Ridgeside Hidden Warp | 12x12 |  |  | left out (behind the scenes) |
| Custom_Ridgeside_RSVHiddenWarp2 | Ridgeside Hidden Warp 2 | 12x12 |  |  | left out (behind the scenes) |
| Custom_Ridgeside_RSVNinjaHouse | Ninja House | 17x14 |  | 6 | listed |
| Custom_Ridgeside_RSVRoad | Ridgeside Road | 55x40 | yes |  | listed |
| Custom_Ridgeside_RSVSewers | Ridgeside Sewers | 60x40 |  |  | listed |
| Custom_Ridgeside_RSVSkyGazing | Ridgeside Sky Gazing | 15x13 |  |  | listed |
| Custom_Ridgeside_RSVSpiritRealm | Spirit Realm | 100x100 | yes | 3 | listed |
| Custom_Ridgeside_RSVSummitHouse | Summit Farmhouse | 23x16 |  |  | listed |
| Custom_Ridgeside_RSVSummitHouseNew | Ridgeside Summit House New | 23x16 |  |  | listed |
| Custom_Ridgeside_RSVSummitShed | Ridgeside Summit Shed | 19x17 |  |  | listed |
| Custom_Ridgeside_RSVTheHike | Hike Trail | 80x85 | yes | 3 | listed |
| Custom_Ridgeside_RSVTheRide | Cable Car | 93x40 | yes |  | listed |
| Custom_Ridgeside_RSVTheRide_static | Ridgeside The Ride static | 29x17 | yes |  | left out (behind the scenes) |
| Custom_Ridgeside_RSVWestCliff | West Cliff | 40x25 |  |  | listed |
| Custom_Ridgeside_ShiroHouse | Kobayashi Residence | 27x15 |  | 7 | listed |
| Custom_Ridgeside_SummitFarm | Summit Farm | 93x80 | yes |  | listed |
| Custom_Ridgeside_TortsRealm | Tort's Realm | 31x40 |  |  | listed |
| Custom_Ridgeside_WeddingReceptionPic | Ridgeside Wedding Reception Pic | 15x13 |  |  | left out (behind the scenes) |
| Custom_Ridgeside_ZuzuCableCarView | Ridgeside Zuzu Cable Car View | 15x13 |  |  | left out (behind the scenes) |

### Shops (17)

| Id | Owner | Items |
|---|---|---:|
| RSVJericShop | Any, None | 12 |
| RSVPikaShop | Any, None | 6 |
| RSVPikaRecipes | Any, None | 19 |
| RSVLolaShop | AnyOrNone | 1 |
| RSVMysticFalls1 | None | 24 |
| RSVMysticFalls2 | None | 20 |
| RSVMysticFalls3 | None | 9 |
| RSVFestPika | AnyOrNone | 1 |
| RSVFestGirls | None | 1 |
| RSVFestBoys | None | 1 |
| RSVJioShop | AnyOrNone | 10 |
| RSVMalayaShop | Any, None | 4 |
| RSVMalayaRecipes | AnyOrNone | 10 |
| RSVKimpoiShop | Any, None | 9 |
| RSVHeapsStore | Any, None | 25 |
| RSVFayeShop | AnyOrNone | 23 |
| RSVEggFestKeahiTrinnie | None | 5 |

### Heart events

| NPC | Hearts | Location | Event id |
|---|---:|---|---|
| Mr. Aguar | 2 | Custom_Ridgeside_AguarBasement | 75160061 |
| Mr. Aguar | 4 | Custom_Ridgeside_AguarLab | 75160062 |
| Mr. Aguar | 6 | Custom_Ridgeside_AguarLab | 75160063 |
| Mr. Aguar | 8 | Farm | 75160064 |
| Alissa | 2 | Custom_Ridgeside_RidgesideVillage | 75160114 |
| Alissa | 4 | Town | 75160115 |
| Alissa | 6 | Custom_Ridgeside_AlissaHouse | 75160118 |
| Alissa | 8 | Custom_Ridgeside_RidgesideVillage | 75160120 |
| Alissa | 10 | Custom_Ridgeside_AlissaShed | 75160121 |
| Alissa | 14 | FarmHouse | 75160221 |
| Anton | 2 | Custom_Ridgeside_3Bros | 75160301 |
| Anton | 4 | Custom_Ridgeside_LogCabinHotelLobby | 75160302 |
| Anton | 6 | Custom_Ridgeside_RidgesideVillage | 75160303 |
| Anton | 8 | Custom_Ridgeside_PaulaClinic | 75160304 |
| Anton | 10 | Farm | 75160391 |
| Anton | 14 | FarmHouse | 75160401 |
| Ariah | 2 | Custom_Ridgeside_PurpleMansion | 75160305 |
| Ariah | 6 | Custom_Ridgeside_RidgesideVillage | 75160307 |
| Ariah | 8 | Custom_Ridgeside_PurpleMansion | 75160308 |
| Bert | 2 | Custom_Ridgeside_RidgesideVillage | 75160065 |
| Bert | 4 | Custom_Ridgeside_BertHouse | 75160066 |
| Bert | 6 | Custom_Ridgeside_BertHouse | 75160067 |
| Bert | 8 | Custom_Ridgeside_BertHouse | 75160068 |
| Bert | 8 | Custom_Ridgeside_BertHouse | 75160069 |
| Blair | 4 | Custom_Ridgeside_BertHouse | 75160310 |
| Blair | 6 | Beach | 75160311 |
| Blair | 8 | Custom_Ridgeside_BlairHouse | 75160312 |
| Blair | 10 | Custom_Ridgeside_RSVCliff | 75160388 |
| Blair | 14 | FarmHouse | 75160396 |
| Bryle | 2 | Custom_Ridgeside_JericHouse | 75160450 |
| Bryle | 4 | Custom_Ridgeside_LennyHouse | 75160451 |
| Bryle | 6 | Custom_Ridgeside_Ridge | 75160452 |
| Bryle | 8 | Custom_Ridgeside_Ridge | 75160453 |
| Bryle | 8 | Custom_Ridgeside_Ridge | 75160453 |
| Bryle | 10 | Farm | 75160455 |
| Bryle | 14 | FarmHouse | 75160458 |
| Bryle | 14 | FarmHouse | 75160459 |
| Carmen | 5 | Custom_Ridgeside_Ridge | 75160314 |
| Carmen | 6 | Custom_Ridgeside_BlairHouse | 75160315 |
| Carmen | 8 | BusStop | 75160316 |
| Corine | 2 | Custom_Ridgeside_EzekielHouse | 75160122 |
| Corine | 4 | Custom_Ridgeside_Ridge | 75160123 |
| Corine | 6 | Custom_Ridgeside_Ridge | 75160124 |
| Corine | 8 | Custom_Ridgeside_RidgesideVillage | 75160125 |
| Corine | 10 | Farm | 75160126 |
| Corine | 10 | Custom_Ridgeside_Ridge | 75160127 |
| Corine | 14 | FarmHouse | 75160223 |
| Daia | 2 | Custom_Ridgeside_RidgesideVillage | 75160201 |
| Daia | 4 | Custom_Ridgeside_RSVSpiritRealm | 75160202 |
| Daia | 6 | Custom_Ridgeside_LogCabinHotelLobby | 75160203 |
| Daia | 8 | Custom_Ridgeside_Ridge | 75160205 |
| Daia | 14 | FarmHouse | 75160243 |
| Ezekiel | 2 | Custom_Ridgeside_RidgesideVillage | 75160070 |
| Ezekiel | 4 | Custom_Ridgeside_EzekielHouse | 75160071 |
| Ezekiel | 6 | Custom_Ridgeside_EzekielHouse | 75160072 |
| Ezekiel | 8 | Custom_Ridgeside_EzekielHouse | 75160073 |
| Faye | 2 | Custom_Ridgeside_FayeHouse | 75160317 |
| Faye | 6 | Custom_Ridgeside_RidgesideVillage | 75160416 |
| Faye | 8 | Custom_Ridgeside_RidgesideVillage | 75160319 |
| Faye | 8 | Custom_Ridgeside_RidgesideVillage | 75160319 |
| Faye | 10 | Custom_Ridgeside_FayeHouse | 75160454 |
| Faye | 14 | FarmHouse | 75160456 |
| Faye | 14 | FarmHouse | 75160457 |
| Flor | 2 | Custom_Ridgeside_LogCabinHotel2ndFloor | 75160128 |
| Flor | 4 | Custom_Ridgeside_RSVCliff | 75160129 |
| Flor | 6 | ArchaeologyHouse | 75160130 |
| Flor | 8 | Custom_Ridgeside_LogCabinHotel2ndFloor | 75160132 |
| Flor | 10 | Custom_Ridgeside_LogCabinHotel2ndFloor | 75160133 |
| Flor | 14 | FarmHouse | 75160225 |
| Freddie | 2 | Custom_Ridgeside_FreddieHouse | 75160074 |
| Freddie | 4 | AdventureGuild | 75160075 |
| Freddie | 6 | Custom_Ridgeside_FreddieHouse | 75160076 |
| Freddie | 8 | Custom_Ridgeside_RidgesideVillage | 75160077 |
| Ian | 2 | BusStop | 75160146 |
| Ian | 4 | Custom_Ridgeside_RSVCliff | 75160147 |
| Ian | 6 | Custom_Ridgeside_LennyHouse | 75160148 |
| Ian | 8 | Custom_Ridgeside_RidgesideVillage | 75160149 |
| Ian | 10 | Custom_Ridgeside_RSVCliff | 75160150 |
| Ian | 14 | FarmHouse | 75160227 |
| Irene | 4 | Custom_Ridgeside_PurpleMansion | 75160321 |
| Irene | 6 | Custom_Ridgeside_3Bros | 75160322 |
| Irene | 7 | Custom_Ridgeside_LogCabinHotelLobby | 75160323 |
| Irene | 8 | Custom_Ridgeside_PurpleMansion | 75160324 |
| Irene | 10 | Farm | 75160432 |
| Irene | 14 | FarmHouse | 75160434 |
| Jeric | 2 | Farm | 75160151 |
| Jeric | 4 | Custom_Ridgeside_JericHouse | 75160152 |
| Jeric | 6 | Custom_Ridgeside_RidgesideVillage | 75160153 |
| Jeric | 10 | Custom_Ridgeside_RidgesideVillage | 75160156 |
| Jeric | 14 | FarmHouse | 75160229 |
| Jio | 2 | Custom_Ridgeside_RSVNinjaHouse | 75160078 |
| Jio | 4 | Custom_Ridgeside_Ridge | 75160079 |
| Jio | 6 | Custom_Ridgeside_RSVNinjaHouse | 75160080 |
| Jio | 8 | Custom_Ridgeside_Ridge | 75160081 |
| Jio | 9 | Custom_Ridgeside_RSVSpiritRealm | 75160200 |
| Jio | 14 | FarmHouse | 75160241 |
| June | 4 | Custom_Ridgeside_RidgesideVillage | 94620004 |
| June | 6 | Custom_Ridgeside_RSVCliff | 94620006 |
| June | 8 | Beach | 94620008 |
| June | 8 | Town | 94620007 |
| June | 10 | Custom_Ridgeside_LogCabinHotelLobby | 94620010 |
| June | 14 | Beach | 94620142 |
| June | 14 | FarmHouse | 94620141 |
| Keahi | 2 | Custom_Ridgeside_RidgesideVillage | 75160082 |
| Keahi | 4 | Custom_Ridgeside_PikaHouse | 75160083 |
| Keahi | 6 | Custom_Ridgeside_PikaHouse | 75160084 |
| Keahi | 8 | Custom_Ridgeside_RidgesideVillage | 75160085 |
| Kenneth | 2 | Custom_Ridgeside_RidgesideVillage | 75160157 |
| Kenneth | 4 | Custom_Ridgeside_KennethHouse | 75160158 |
| Kenneth | 6 | Custom_Ridgeside_KennethHouse | 75160159 |
| Kenneth | 8 | Custom_Ridgeside_Ridge | 75160160 |
| Kenneth | 10 | Farm | 75160161 |
| Kenneth | 14 | FarmHouse | 75160231 |
| Kiarra | 2 | Custom_Ridgeside_3Bros2ndFloor | 75160325 |
| Kiarra | 4 | Custom_Ridgeside_RSVCableCar | 75160326 |
| Kiarra | 6 | Custom_Ridgeside_LennyHouse | 75160327 |
| Kiarra | 8 | Custom_Ridgeside_LennyHouse | 75160328 |
| Kiarra | 10 | Custom_Ridgeside_3Bros | 75160365 |
| Kiarra | 14 | FarmHouse | 75160366 |
| Kimpoi | 6 | Custom_Ridgeside_AlissaShed | 75160331 |
| Kimpoi | 8 | Custom_Ridgeside_BertHouse | 75160332 |
| Kiwi | 2 | Custom_Ridgeside_RSVNinjaHouse | 75160177 |
| Kiwi | 4 | BusStop | 75160178 |
| Kiwi | 6 | Town | 75160179 |
| Kiwi | 8 | WizardHouse | 75160180 |
| Lenny | 2 | Custom_Ridgeside_RidgeFalls | 75160261 |
| Lenny | 4 | Custom_Ridgeside_LennyHouse | 75160087 |
| Lenny | 6 | ManorHouse | 75160088 |
| Lenny | 8 | Custom_Ridgeside_LennyHouse | 75160089 |
| Lola | 2 | Custom_Ridgeside_FreddieHouse | 75160090 |
| Lola | 4 | Custom_Ridgeside_RidgesideVillage | 75160091 |
| Lola | 6 | Custom_Ridgeside_FreddieHouse | 75160092 |
| Lola | 8 | Custom_Ridgeside_LolaShed | 75160093 |
| Lorenzo | 1 | Farm | 75160333 |
| Lorenzo | 4 | Custom_Ridgeside_3Bros | 75160334 |
| Lorenzo | 6 | Custom_Ridgeside_RidgesideVillage | 75160335 |
| Lorenzo | 8 | Custom_Ridgeside_Ridge | 75160336 |
| Louie | 2 | Custom_Ridgeside_PurpleMansion | 75160371 |
| Louie | 6 | Custom_Ridgeside_RidgesideVillage | 75160373 |
| Louie | 8 | BusStop | 75160374 |
| Maddie | 2 | Custom_Ridgeside_AguarLab | 75160134 |
| Maddie | 4 | Custom_Ridgeside_MaddieHouse | 75160135 |
| Maddie | 6 | Custom_Ridgeside_RidgesideVillage | 75160136 |
| Maddie | 8 | Custom_Ridgeside_RidgesideVillage | 75160138 |
| Maddie | 10 | Custom_Ridgeside_MaddieHouse | 75160140 |
| Maddie | 14 | FarmHouse | 75160233 |
| Maive | 4 | Custom_Ridgeside_PurpleMansion | 75160338 |
| Maive | 6 | Custom_Ridgeside_RSVCliff | 75160339 |
| Maive | 8 | Custom_Ridgeside_PurpleMansion | 75160340 |
| Malaya | 2 | Custom_Ridgeside_AlissaHouse | 75160341 |
| Malaya | 4 | Custom_Ridgeside_AguarLab | 75160342 |
| Malaya | 6 | Custom_Ridgeside_LogCabinHotelLobby | 75160343 |
| Malaya | 8 | Custom_Ridgeside_Ridge | 75160344 |
| Naomi | 2 | Custom_Ridgeside_LogCabinHotelLobby | 75160345 |
| Naomi | 4 | Custom_Ridgeside_RSVCliff | 75160346 |
| Naomi | 6 | Custom_Ridgeside_ShiroHouse | 75160347 |
| Naomi | 8 | Custom_Ridgeside_RidgesideVillage | 75160348 |
| Olga | 2 | Custom_Ridgeside_BertHouse | 75160094 |
| Olga | 4 | Custom_Ridgeside_RidgesideVillage | 75160095 |
| Olga | 6 | Custom_Ridgeside_BertHouse | 75160096 |
| Olga | 8 | Custom_Ridgeside_RidgesideVillage | 75160097 |
| Paula | 4 | Custom_Ridgeside_PaulaClinic | 75160349 |
| Paula | 5 | Custom_Ridgeside_RSVTheHike | 75160350 |
| Paula | 6 | Custom_Ridgeside_RidgesideVillage | 75160351 |
| Paula | 8 | Custom_Ridgeside_RSVTheHike | 75160352 |
| Paula | 10 | Custom_Ridgeside_PaulaClinic | 75160390 |
| Paula | 14 | FarmHouse | 75160398 |
| Philip | 0 | Custom_Ridgeside_RidgesideVillage | 75160280 |
| Philip | 2 | Town | 75160162 |
| Philip | 4 | Saloon | 75160163 |
| Philip | 6 | Custom_Ridgeside_LogCabinHotelLobby | 75160165 |
| Philip | 8 | Custom_Ridgeside_RidgesideVillage | 75160166 |
| Philip | 10 | BusStop | 75160167 |
| Philip | 14 | FarmHouse | 75160235 |
| Pika | 2 | Custom_Ridgeside_RidgesideVillage | 75160098 |
| Pika | 4 | Custom_Ridgeside_RSVCliff | 75160099 |
| Pika | 6 | Custom_Ridgeside_RidgesideVillage | 75160100 |
| Pika | 8 | Custom_Ridgeside_PikaHouse | 75160101 |
| Richard | 2 | Custom_Ridgeside_LogCabinHotelLobby | 75160102 |
| Richard | 4 | Custom_Ridgeside_LogCabinHotelLobby | 75160103 |
| Richard | 6 | Custom_Ridgeside_LogCabinHotelLobby | 75160104 |
| Richard | 8 | Custom_Ridgeside_LogCabinHotel3rdFloor | 75160105 |
| Sean | 2 | Custom_Ridgeside_RSVCableCar | 75160353 |
| Sean | 4 | Custom_Ridgeside_IanHouse | 75160354 |
| Sean | 6 | Custom_Ridgeside_RSVCliff | 75160355 |
| Sean | 10 | BusStop | 75160368 |
| Sean | 14 | FarmHouse | 75160369 |
| Shanice | 2 | Custom_Ridgeside_Ridge | 75160357 |
| Shanice | 6 | Custom_Ridgeside_3Bros | 75160359 |
| Shanice | 8 | Custom_Ridgeside_RSVCliff | 75160360 |
| Shiro | 0 | Custom_Ridgeside_RidgesideVillage | 75160280 |
| Shiro | 2 | Custom_Ridgeside_ShiroHouse | 75160168 |
| Shiro | 4 | Beach | 75160169 |
| Shiro | 6 | Custom_Ridgeside_ShiroHouse | 75160170 |
| Shiro | 8 | Custom_Ridgeside_ShiroHouse | 75160171 |
| Shiro | 10 | BusStop | 75160172 |
| Shiro | 14 | FarmHouse | 75160237 |
| Sonny | 2 | Custom_Ridgeside_Ridge | 75160361 |
| Sonny | 4 | Custom_Ridgeside_PurpleMansion2ndFloor | 75160362 |
| Sonny | 6 | Custom_Ridgeside_PurpleMansion | 75160363 |
| Sonny | 8 | Custom_Ridgeside_Ridge | 75160364 |
| Torts | 2 | BusStop | 75160281 |
| Torts | 4 | Custom_Ridgeside_RidgesideVillage | 75160282 |
| Torts | 6 | Custom_Ridgeside_RidgeFalls | 75160283 |
| Torts | 7 | Custom_Ridgeside_LennyHouse | 75160284 |
| Torts | 8 | Custom_Ridgeside_Ridge | 75160285 |
| Torts | 10 | Custom_Ridgeside_RidgesideVillage | 75160286 |
| Torts | 10 | Custom_Ridgeside_RidgesideVillage | 75160287 |
| Trinnie | 2 | Custom_Ridgeside_RidgesideVillage | 75160106 |
| Trinnie | 4 | Custom_Ridgeside_RidgesideVillage | 75160107 |
| Trinnie | 6 | BusStop | 75160108 |
| Trinnie | 8 | Custom_Ridgeside_BertHouse | 75160109 |
| Ysabelle | 2 | Custom_Ridgeside_LogCabinHotelLobby | 75160141 |
| Ysabelle | 4 | Custom_Ridgeside_LogCabinHotel3rdFloor | 75160142 |
| Ysabelle | 6 | Custom_Ridgeside_Ridge | 75160143 |
| Ysabelle | 8 | Custom_Ridgeside_LogCabinHotelLobby | 75160144 |
| Ysabelle | 10 | Custom_Ridgeside_LogCabinHotel3rdFloor | 75160145 |
| Ysabelle | 14 | FarmHouse | 75160239 |
| Yuuma | 0 | Custom_Ridgeside_RidgesideVillage | 75160280 |
| Yuuma | 2 | SeedShop | 75160110 |
| Yuuma | 4 | BusStop | 75160111 |
| Yuuma | 6 | Custom_Ridgeside_ShiroHouse | 75160112 |
| Yuuma | 8 | Custom_Ridgeside_ShiroHouse | 75160113 |
| Zayne | 2 | Custom_Ridgeside_RidgesideVillage | 75160436 |
| Zayne | 4 | Custom_Ridgeside_PurpleMansion | 75160437 |
| Zayne | 6 | Custom_Ridgeside_RidgesideVillage | 75160438 |
| Zayne | 10 | Custom_Ridgeside_RSVGreenhouse1 | 75160442 |
| Zayne | 10 | Farm | 75160441 |
| Zayne | 14 | FarmHouse | 75160443 |

## East Scarp

### NPCs (38)

| Id | Name | Romance | Social | Home | Birthday | Heart events |
|---|---|---|---|---|---|---:|
| Abyssrooster | Abyss |  | FALSE | EastScarp_KatarynaBackyard |  |  |
| Aideen | Aideen | yes |  | EastScarp_AideenHouse | Summer 21 | 3 |
| Beatrice | Beatrice |  |  | EastScarp_Lighthouse | Spring 17 | 4 |
| CameronLK | Cameron |  | FALSE | EastScarp_KatarynaBackyard |  |  |
| CaptainRod | Rodrique |  | FALSE | EastScarp_TNPCWaitingWarpRoom |  |  |
| CorwinLK | Corwin | yes |  | EastScarp_Lighthouse | Summer 14 | 6 |
| DaleWaede | Dale | yes | True | EastScarp_DaleHouse | Spring 25 | 4 |
| Duck2NPC | The Empress |  | PLAYER_HAS_SEEN_EVENT Host 57870011 | EastScarp_Village |  |  |
| DuckNPC | The Emperor |  | PLAYER_HAS_SEEN_EVENT Host 57870002 | EastScarp_Village |  | 1 |
| EdithHart | Edith |  |  | EastScarp_VillageInn | Winter 15 | 1 |
| Eloise | Eloise |  |  | EastScarp_VetHouse | Spring 22 | 8 |
| EthanHart | Ethan |  |  | EastScarp_VillageInn | Fall 10 | 4 |
| Eyvinder | Goatherd |  |  | EastScarp_EyvinderCave | Winter 15 | 7 |
| Gremlin | Gremlin |  | FALSE | EastScarp_JessieHouse |  |  |
| HappySlime | Happy |  | PLAYER_HAS_SEEN_EVENT Host 57871105 | EastScarp_ToriSlimeBasement |  |  |
| Jacob | Jacob |  |  | EastScarp_VetHouse | Summer 27 | 7 |
| JadeMalic | Jade | yes | True | EastScarp_JessieHouse | Winter 4 | 3 |
| Jasper | Jasper |  |  | EastScarp_JasperHouse | Fall 22 | 5 |
| Jessie | Jessie |  |  | EastScarp_JessieHouse | Summer 1 | 7 |
| JosephineK | Josephine |  | PLAYER_HAS_SEEN_EVENT Host 57873000 | EastScarp_TNPCWaitingWarpRoom |  | 9 |
| Juliet | Juliet |  |  | EastScarp_JessieHouse | Spring 15 | 9 |
| JunimoJade | (no translation:Name.JunimoJade) |  | FALSE | EastScarp_LumaHut |  |  |
| KatarynaLK | Kataryna |  | PLAYER_HAS_MAIL Any KatarynaBecomesSocial | EastScarp_KatarynaHouse |  | 6 |
| KeanuAvis | Keanu |  | True | EastScarp_KeanuHouse | Fall 3 | 5 |
| KennedyLK | Kennedy |  | false | EastScarp_KenStellaHouse | Fall 6 |  |
| LadySheba | Lady Sheba |  | PLAYER_HAS_SEEN_EVENT Host 57879903 | EastScarp_CatWarpRoom |  |  |
| Leximonster | Lexi |  |  | EastScarp_SeaCave | Summer 12 | 4 |
| LittleGruff | Little Gruff |  | PLAYER_HAS_SEEN_EVENT Host 57877003 | EastScarp_EyvinderCave |  |  |
| LumaJunimo | Luma |  |  | EastScarp_LumaHut | Summer 4 | 1 |
| MichaelHart | Michael |  |  | EastScarp_VillageInn | Fall 7 | 1 |
| OliverK | Oliver |  | PLAYER_HAS_SEEN_EVENT Any 57873000 | EastScarp_VetHouse | Summer 6 | 7 |
| PepperPup | Pepper |  | FALSE | EastScarp_VetHouse |  |  |
| RichieTheMacaw | The Real Macaw |  | FALSE | EastScarp_VetHouse |  |  |
| Rosa | Rosa |  |  | EastScarp_VillageInn | Fall 7 | 8 |
| StellaHart | Stella |  | false | EastScarp_KenStellaHouse | Winter 22 |  |
| ToriLK | Victoria | yes |  | EastScarp_ToriSlimeBasement | Winter 6 | 6 |
| ValkyrieDog | Valkyrie |  | FALSE | EastScarp_ValkyrieWarpRoom |  |  |
| VivienneLK | Vivienne |  | PLAYER_HAS_SEEN_EVENT Host 57875000 | EastScarp_VetHouse | Fall 14 | 11 |

### Locations (60)

| Id | Shown as | Size | Outdoors | Events | Teleport |
|---|---|---|---|---:|---|
| EastScarp_AbyssCoop | Abyss's Coop | 8x9 |  |  | listed |
| EastScarp_AideenHouse | Aideen's House | 30x25 |  | 6 | listed |
| EastScarp_ArkOrchard | Cherry Orchard (Ark) | 55x80 | yes |  | listed |
| EastScarp_BirdHide | Eloise's Birdhide | 7x8 |  | 1 | listed |
| EastScarp_CatWarpRoom | Lady Sheba's box | 5x7 |  |  | left out (behind the scenes) |
| EastScarp_CommunityGreenhouse | East Scarp Community Greenhouse | 26x32 |  |  | listed |
| EastScarp_Crossing | Scarp Crossing | 65x40 | yes | 7 | listed |
| EastScarp_DaleHouse | SNIPS! Salon | 20x12 |  | 1 | listed |
| EastScarp_DeepDark | UnderScarp | 50x70 |  |  | listed |
| EastScarp_DeepMountainCrossroads | East Scarp Deep Mountain Crossroads | 50x40 | yes |  | listed |
| EastScarp_DeepMountains | Deep Mountains | 122x62 | yes | 10 | listed |
| EastScarp_EthansHideaway | East Scarp Ethans Hideaway | 18x9 |  |  | listed |
| EastScarp_EyvinderCave | Goatherd's Cave | 26x15 |  |  | listed |
| EastScarp_FairyPool | Fairy Pool | 50x50 | yes | 1 | listed |
| EastScarp_FireTower | Evermore Cabin | 11x12 |  |  | listed |
| EastScarp_GoldenApplePeak | East Scarp Golden Apple Peak | 70x50 | yes |  | listed |
| EastScarp_InnBath | Scarp Inn (Bath) | 40x22 |  |  | listed |
| EastScarp_JacobBarn | Jacob's Barn | 25x15 |  |  | listed |
| EastScarp_JacobOffice | Jacob's Office | 9x8 |  |  | listed |
| EastScarp_JasperHouse | Jasper's House | 30x21 |  | 7 | listed |
| EastScarp_JessieBasement | Jessie's Basement | 18x12 |  |  | listed |
| EastScarp_JessieHouse | Jessie's Lodging House | 36x26 |  | 5 | listed |
| EastScarp_JojaBreakRoom | Joja Breakroom | 23x12 |  | 2 | listed |
| EastScarp_JojaMetroMart | Joja MetroMart | 22x23 |  |  | listed |
| EastScarp_KatarynaBackyard | Kataryna's Backyard | 63x25 | yes |  | listed |
| EastScarp_KatarynaHouse | Kataryna's House | 30x34 |  |  | listed |
| EastScarp_KeanuHouse | East Scarp Keanu House | 32x36 |  |  | listed |
| EastScarp_KenStellaHouse | East Scarp Ken Stella House | 24x25 |  |  | listed |
| EastScarp_LanternRoom | Lighthouse (Lantern Room) | 11x12 |  |  | listed |
| EastScarp_Lighthouse | Lighthouse | 24x26 |  | 4 | listed |
| EastScarp_LoresCove | Lore's Cove | 65x90 | yes | 3 | listed |
| EastScarp_LumaHut | Luma's Hut | 10x12 |  |  | listed |
| EastScarp_MeadowFarm | Mountain Meadow | 50x41 | yes | 3 | listed |
| EastScarp_MeadowShed | Meadow Cottage (Shed) | 34x36 |  |  | listed |
| EastScarp_MeadowShed_Ruins | Meadow Cottage (Shed Ruins) | 34x36 |  |  | listed |
| EastScarp_MtEvermore | Mount Evermore | 77x35 | yes | 2 | listed |
| EastScarp_NTHouse | Tori's House | 36x30 |  |  | listed |
| EastScarp_Orchard | Cherry Orchard | 55x80 | yes | 3 | listed |
| EastScarp_OrchardHouse | Abandoned Orchard House | 26x42 |  | 12 | listed |
| EastScarp_PirateShip | Somewhere Out to Sea (Pirate Ship) | 45x42 | yes |  | listed |
| EastScarp_PirateShip_SeaDate | Somewhere Out to Sea (Pirate Ship Date) | 45x42 | yes |  | left out (behind the scenes) |
| EastScarp_PirateShipReef | Somewhere Out to Sea (Pirate Ship Reef) | 45x42 | yes |  | listed |
| EastScarp_Playhouse | Scarp Playhouse | 8x9 |  |  | listed |
| EastScarp_SeaCave | East Scarp's Sea Cave | 40x36 |  | 9 | listed |
| EastScarp_SecretCave | Hidden Cave | 30x20 |  |  | listed |
| EastScarp_Shack | Smuggler's Shack | 11x12 |  |  | listed |
| EastScarp_Silo | Silo House | 14x22 |  |  | listed |
| EastScarp_SmugglerDen | Smuggler's Hideaway | 55x25 |  | 1 | listed |
| EastScarp_TheaterBreakroom | Theater Backstage | 23x23 |  |  | listed |
| EastScarp_ThriftShop | Thrifty Nifty | 20x15 |  |  | listed |
| EastScarp_TNPCWaitingWarpRoom | The NPC Waiting Room | 20x15 |  |  | left out (behind the scenes) |
| EastScarp_ToriSlimeBasement | Tori's Slime Hutch | 32x28 |  | 2 | listed |
| EastScarp_UnderwaterLexi | Somewhere Out to Sea (Underwater Lexi) | 45x42 |  |  | left out (cutscene map) |
| EastScarp_ValkyrieWarpRoom | Valkyrie's Warproom | 10x12 |  |  | left out (behind the scenes) |
| EastScarp_VetAwayWarpRoom | Vet is away on work | 12x10 |  |  | left out (behind the scenes) |
| EastScarp_VetHouse | Vet House | 36x28 |  | 13 | listed |
| EastScarp_Village | East Scarp | 100x150 | yes | 66 | listed |
| EastScarp_VillageInn | Scarp Inn (Village) | 100x38 |  | 35 | listed |
| EastScarp_VillageInn_SpiritEve | Spirit's Eve at Scarpe Inn | 70x38 |  | 1 | left out (behind the scenes) |
| EastScarp_ZuzuBurb | Zuzu Suburb | 65x30 | yes |  | listed |

### Shops (12)

| Id | Owner | Items |
|---|---|---:|
| Lemurkat.EastScarp_LexiShop | Leximonster | 6 |
| Lemurkat.EastScarp_InnShop | EdithHart, None, Rosa | 6 |
| Lemurkat.EastScarp_CoffeeShop | Rosa | 4 |
| Lemurkat.EastScarp_InnShop.spiritEve | Rosa | 6 |
| Lemurkat.EastScarp_InnShop.spiritEve2 | MichaelHart | 3 |
| Lemurkat.EastScarp_CommunityGreenhouse | AnyOrNone | 4 |
| Lemurkat.EastScarp_Fundraising | AnyOrNone | 22 |
| Lemurkat.EastScarp_JessieSeedShop | Jessie | 22 |
| Lemurkat.EastScarp_AideenFlowerShop | Aideen, None | 18 |
| Lemurkat.EastScarp_ZuzuThriftStore | AnyOrNone | 14 |
| Lemurkat.EastScarp_IceFest_CoffeeShop | MichaelHart | 7 |
| Lemurkat.EastScarp_JojaMetroMart | AnyOrNone | 38 |

### Heart events

| NPC | Hearts | Location | Event id |
|---|---:|---|---|
| Aideen | 2 | EastScarp_AideenHouse | 57871001 |
| Aideen | 6 | EastScarp_Village | 57871007 |
| Aideen | 8 | EastScarp_AideenHouse | 57871008 |
| Beatrice | 2 | EastScarp_Village | 57871301 |
| Beatrice | 4 | EastScarp_Village | 57871302 |
| Beatrice | 6 | EastScarp_Lighthouse | 57871303 |
| Beatrice | 8 | EastScarp_Village | 57871505 |
| Corwin | 2 | EastScarp_LoresCove | 57871501 |
| Corwin | 4 | EastScarp_Village | 57871503 |
| Corwin | 6 | EastScarp_Village | 57871504 |
| Corwin | 7 | EastScarp_Lighthouse | 57871508 |
| Corwin | 8 | EastScarp_Village | 57871505 |
| Corwin | 8 | EastScarp_Lighthouse | 57871507 |
| Dale | 2 | EastScarp_Village | 57871702 |
| Dale | 3 | EastScarp_DaleHouse | 57871703 |
| Dale | 4 | EastScarp_Village | 57871704 |
| Dale | 6 | EastScarp_Village | 57871706 |
| The Emperor | 5 | EastScarp_Village | 57870011 |
| Edith | 2 | EastScarp_VillageInn | 57871603 |
| Eloise | 2 | EastScarp_Village | 57870002 |
| Eloise | 2 | EastScarp_Village | 57870004 |
| Eloise | 2 | EastScarp_Village | 57871301 |
| Eloise | 2 | EastScarp_VetHouse | 57870010 |
| Eloise | 4 | EastScarp_VetHouse | 57870005 |
| Eloise | 8 | Town | 57870014 |
| Eloise | 8 | EastScarp_VetHouse | 57870016 |
| Eloise | 10 | EastScarp_VetHouse | 57870013 |
| Ethan | 1 | EastScarp_Crossing | 57871600 |
| Ethan | 3 | EastScarp_Village | 57871602 |
| Ethan | 8 | EastScarp_Crossing | 57871699 |
| Ethan | 10 | EastScarp_Crossing | 57871604 |
| Goatherd | 2 | EastScarp_DeepMountains | 57877002 |
| Goatherd | 4 | EastScarp_DeepMountains | 57877003 |
| Goatherd | 6 | EastScarp_DeepMountains | 57877004 |
| Goatherd | 7 | EastScarp_MeadowFarm | 57877005 |
| Goatherd | 8 | EastScarp_DeepMountains | 57877007 |
| Goatherd | 8 | EastScarp_DeepMountains | 57877010 |
| Goatherd | 8 | Town | 57877008 |
| Jacob | 2 | EastScarp_Village | 57870004 |
| Jacob | 4 | EastScarp_Village | 57870003 |
| Jacob | 4 | EastScarp_Village | 57875003 |
| Jacob | 4 | Town | 57870006 |
| Jacob | 6 | EastScarp_VillageInn | 57873021 |
| Jacob | 6 | EastScarp_VetHouse | 57870010 |
| Jacob | 10 | EastScarp_VetHouse | 57870013 |
| Jade | 2 | EastScarp_Crossing | 57871200 |
| Jade | 4 | EastScarp_Village | 57871201 |
| Jade | 6 | EastScarp_Village | 57871203 |
| Jasper | 2 | EastScarp_JasperHouse | 50709900 |
| Jasper | 4 | EastScarp_Village | 50709910 |
| Jasper | 6 | Farm | 50709911 |
| Jasper | 8 | ArchaeologyHouse | 50709921 |
| Jasper | 10 | EastScarp_Village | 50709933 |
| Jessie | 2 | EastScarp_Village | 6398001 |
| Jessie | 4 | Woods | 6398002 |
| Jessie | 6 | Mountain | 6398006 |
| Jessie | 8 | EastScarp_JessieHouse | 6398003 |
| Jessie | 8 | EastScarp_Crossing | 57871699 |
| Jessie | 10 | EastScarp_Village | 6398005 |
| Jessie | 10 | EastScarp_Village | 6398310 |
| Josephine | 1 | EastScarp_Village | 57871706 |
| Josephine | 1 | LeahHouse | 57873016 |
| Josephine | 1 | Town | 57873014 |
| Josephine | 2 | SeedShop | 57873002 |
| Josephine | 3 | ArchaeologyHouse | 57873004 |
| Josephine | 4 | EastScarp_VillageInn | 57873012 |
| Josephine | 6 | EastScarp_VillageInn | 57873013 |
| Josephine | 9 | EastScarp_SeaCave | 57872021 |
| Josephine | 10 | Farm | 57873049 |
| Juliet | 1 | Town | 57876014 |
| Juliet | 2 | EastScarp_JessieHouse | 86571100 |
| Juliet | 2 | JojaMart | 57874005 |
| Juliet | 4 | Town | 86571101 |
| Juliet | 6 | JojaMart | 86571110 |
| Juliet | 8 | Beach | 6398421 |
| Juliet | 8 | Town | 86571120 |
| Juliet | 10 | EastScarp_Village | 6398310 |
| Juliet | 14 | FarmHouse | 6398443 |
| Kataryna | 2 | EastScarp_Village | 57876015 |
| Kataryna | 5 | ArchaeologyHouse | 57876023 |
| Kataryna | 6 | Town | 57876020 |
| Kataryna | 8 | Saloon | 57876024 |
| Kataryna | 8 | Farm | 57876025 |
| Kataryna | 9 | ArchaeologyHouse | 57876034 |
| Keanu | 2 | BusStop | 57871802 |
| Keanu | 4 | Beach | 57871804 |
| Keanu | 6 | EastScarp_Crossing | 57871806 |
| Keanu | 8 | EastScarp_LoresCove | 57871808 |
| Keanu | 400000 | EastScarp_Village | wedding_KeanuAvis |
| Lexi | 2 | EastScarp_SeaCave | 57872005 |
| Lexi | 4 | EastScarp_SeaCave | 57872007 |
| Lexi | 8 | EastScarp_Orchard | 57872023 |
| Lexi | 10 | EastScarp_SeaCave | 57872024 |
| Luma | 4 | EastScarp_OrchardHouse | 57871102 |
| Michael | 2 | EastScarp_VillageInn | 57871603 |
| Oliver | 2 | EastScarp_VillageInn | 57873003 |
| Oliver | 4 | EastScarp_Village | 57872008 |
| Oliver | 6 | EastScarp_VillageInn | 57873012 |
| Oliver | 8 | EastScarp_SeaCave | 57872021 |
| Oliver | 8 | EastScarp_VillageInn | 57873021 |
| Oliver | 8 | Farm | 57873049 |
| Oliver | 10 | EastScarp_Village | 57871400 |
| Rosa | 2 | JojaMart | 57874005 |
| Rosa | 2 | EastScarp_VillageInn | 57874001 |
| Rosa | 3 | EastScarp_Village | 57874002 |
| Rosa | 3 | Town | 57874020 |
| Rosa | 4 | Saloon | 57874007 |
| Rosa | 6 | EastScarp_VillageInn | 57874004 |
| Rosa | 7 | EastScarp_VillageInn | 57874003 |
| Rosa | 8 | ArchaeologyHouse | 57874008 |
| Victoria | 1 | Saloon | 57878001 |
| Victoria | 3 | ArchaeologyHouse | 57878003 |
| Victoria | 4 | EastScarp_Village | 57878004 |
| Victoria | 6 | EastScarp_VetHouse | 57878002 |
| Victoria | 10 | BusStop | 57878008 |
| Victoria | 10 | Farm | 57878007 |
| Vivienne | 0 | Town | 57875001 |
| Vivienne | 2 | Town | 57875002 |
| Vivienne | 3 | EastScarp_Village | 57875003 |
| Vivienne | 4 | Blacksmith | 57875004 |
| Vivienne | 4 | EastScarp_Village | 57874023 |
| Vivienne | 6 | EastScarp_Village | 57875006 |
| Vivienne | 6 | EastScarp_VillageInn | 57874024 |
| Vivienne | 7 | EastScarp_VetHouse | 57875009 |
| Vivienne | 8 | EastScarp_Village | 57875008 |
| Vivienne | 9 | ArchaeologyHouse | 57875007 |
| Vivienne | 10 | EastScarp_Village | 57875016 |

## Stardew Aquarium

### NPCs (2)

| Id | Name | Romance | Social | Home | Birthday | Heart events |
|---|---|---|---|---|---|---:|
| Curator | Curator |  | False | Gervig91.StardewAquariumCP_CuratorBedroom |  |  |
| Goldie | Goldie |  | False | Gervig91.StardewAquariumCP_FishMuseum |  |  |

### Locations (10)

| Id | Shown as | Size | Outdoors | Events | Teleport |
|---|---|---|---|---:|---|
| Gervig91.StardewAquariumCP_BigRoom | Large Aquarium Room | 61x21 |  |  | listed |
| Gervig91.StardewAquariumCP_CuratorBedroom | Aquarium Curator's Bedroom | 20x20 |  |  | listed |
| Gervig91.StardewAquariumCP_ExteriorMuseum | Stardew Aquarium Beach | 85x80 | yes |  | listed |
| Gervig91.StardewAquariumCP_FishBasement | Aquarium Pufferchick Room | 45x35 |  |  | listed |
| Gervig91.StardewAquariumCP_FishMuseum | Stardew Aquarium Lobby | 52x70 |  | 3 | listed |
| Gervig91.StardewAquariumCP_RSVRoom | Ridgeside Aquarium Room | 40x26 |  |  | listed |
| Gervig91.StardewAquariumCP_SA_SVE_Bugland | SVE Aquarium Bugland | 45x50 |  |  | listed |
| Gervig91.StardewAquariumCP_Slimejack | Stardew Aquarium Sewer | 45x35 |  |  | left out (cutscene map) |
| Gervig91.StardewAquariumCP_SVE | SVE Aquarium Room | 61x40 |  |  | listed |
| Gervig91.StardewAquariumCP_VerySwamp | Stardew Aquarium Swamp | 45x35 |  |  | listed |

### Shops (3)

| Id | Owner | Items |
|---|---|---:|
| Gervig91.StardewAquariumCP_BeachShop | AnyOrNone | 8 |
| Gervig91.StardewAquariumCP_IceCreamShop | AnyOrNone | 1 |
| Gervig91.StardewAquariumCP_SubmarineShop | AnyOrNone | 39 |

## Downhill Project

### NPCs (3)

| Id | Name | Romance | Social | Home | Birthday | Heart events |
|---|---|---|---|---|---|---:|
| Anderson | Anderson |  |  | DH.Anderson.House | Spring 25 | 4 |
| Arthur | Arthur |  |  | DH.Arthur.House | Summer 12 | 3 |
| Julia | Julia |  |  | DH.Julia.House | Winter 9 | 3 |

### Locations (7)

| Id | Shown as | Size | Outdoors | Events | Teleport |
|---|---|---|---|---:|---|
| DH.Anderson.House | Anderson House | 24x19 |  | 1 | listed |
| DH.Anderson.House_Underground | Priest's Basement | 13x13 |  |  | listed |
| DH.Arthur.House | Arthur House | 24x15 |  | 2 | listed |
| DH.Church | Church | 24x25 |  |  | listed |
| DH.Event_Anderson | Abandoned Factory | 24x35 |  |  | left out (behind the scenes) |
| DH.Julia.House | Julia House | 24x15 |  | 1 | listed |
| DH.Mine | Downhill Mine | 40x40 |  | 1 | listed |

### Heart events

| NPC | Hearts | Location | Event id |
|---|---:|---|---|
| Anderson | 2 | Downhill | 28645001 |
| Anderson | 4 | DH.Anderson.House | 28645002 |
| Anderson | 6 | BusStop | 28645003 |
| Anderson | 8 | Farm | 28645004 |
| Arthur | 3 | Saloon | 18546001 |
| Arthur | 6 | DH.Mine | 18546002 |
| Arthur | 9 | DH.Arthur.House | 18546003 |
| Julia | 3 | Downhill | 38524001 |
| Julia | 6 | Mountain | 38524002 |
| Julia | 9 | DH.Julia.House | 38524003 |

## Adventurer's Guild Expanded

### NPCs (5)

| Id | Name | Romance | Social | Home | Birthday | Heart events |
|---|---|---|---|---|---|---:|
| Daisy | Daisy |  | False |  |  |  |
| Daniel | Daniel |  | False |  |  |  |
| Gabriel | Gabriel | yes | True | Custom_GE_ZinniaRoom | Winter 22 | 9 |
| Silly | Silly |  | True | Custom_GE_MonsterResearchWing |  | 3 |
| Zinnia | Zinnia | yes | True | Custom_GE_ZinniaRoom | Summer 7 | 9 |

### Locations (5)

| Id | Shown as | Size | Outdoors | Events | Teleport |
|---|---|---|---|---:|---|
| Custom_GE_FlowerParadise | Guild Flower Paradise | 40x50 |  | 1 | listed |
| Custom_GE_MonsterHouse | Guild Monster House | 15x19 |  | 1 | listed |
| Custom_GE_MonsterResearchWing | Guild Monster Research Wing | 37x17 |  | 10 | listed |
| Custom_GE_ZinniaField | Guild Zinnia Field | 30x21 |  |  | listed |
| Custom_GE_ZinniaRoom | Guild Zinnia Room | 25x30 |  |  | listed |

### Heart events

| NPC | Hearts | Location | Event id |
|---|---:|---|---|
| Gabriel | 2 | Town | 8280015 |
| Gabriel | 4 | AdventureGuild | 8280002 |
| Gabriel | 6 | AdventureGuild | 8280012 |
| Gabriel | 8 | Custom_GE_MonsterResearchWing | 8280014 |
| Gabriel | 8 | Farm | 8280013 |
| Gabriel | 10 | BusStop | 8280017 |
| Gabriel | 10 | Farm | 8280016 |
| Gabriel | 14 | Mine | 8280019 |
| Gabriel | 14 | Farm | 8280018 |
| Silly | 8 | Town | 9280017 |
| Silly | 8 | Farm | 9280016 |
| Silly | 10 | Town | 8280020 |
| Zinnia | 2 | Town | 8280006 |
| Zinnia | 4 | AdventureGuild | 8280001 |
| Zinnia | 6 | ArchaeologyHouse | 8280005 |
| Zinnia | 8 | Mine | 8280004 |
| Zinnia | 8 | Farm | 8280003 |
| Zinnia | 10 | Mine | 8280011 |
| Zinnia | 10 | Farm | 8280010 |
| Zinnia | 14 | Custom_GE_FlowerParadise | 8280008 |
| Zinnia | 14 | Farm | 8280007 |

## Distant Lands

### Locations (1)

| Id | Shown as | Size | Outdoors | Events | Teleport |
|---|---|---|---|---:|---|
| Aimon111.WitchSwampOverhaulCP_TempSummit | Summit | 50x38 | yes |  | left out (behind the scenes) |

## Central Station

### Locations (1)

| Id | Shown as | Size | Outdoors | Events | Teleport |
|---|---|---|---|---:|---|
| Pathoschild.CentralStation_CentralStation | Central Station | 75x100 |  |  | listed |

### Shops (3)

| Id | Owner | Items |
|---|---|---:|
| Pathoschild.CentralStation_FoodCourt | AnyOrNone | 23 |
| Pathoschild.CentralStation_GiftShop | AnyOrNone | 58 |
| Pathoschild.CentralStation_Locker | AnyOrNone | 2 |

## Events by location

Every place with at least one event, with the event ids. Ids that are plain numbers are mostly vanilla.

| Location | From | Events | Ids |
|---|---|---:|---|
| Town | Vanilla | 108 | 4, 831125, 2481135, didntHear, 34, 45, 53, 1000016, 101, 233104, 611439, 191393, 502261, 502969, 463391, 611173, choseToBeKnown, itsagift, 611173, choseToBeKnown_pennySpouse, itsagift_pennySpouse, 3917584, 3917585, 3917586, 3917589, 6184643, 6184644, 15389722, 2000001, 2000001_Graveyard, 2000002, 2000002_FindYourPassion, 2000004, 4000002, 4000002_MakesWine, 5000001, 5000001_TalkAndy, 8185292, 8185292_HowAreYou, 8185292_Dusty, 8185293, 8185295, 1579125, 3219872, 3219875, 3219875, 6663410, 6663501, 6663501_WhyHappy, 6663501_WhyHappy2, 6663501_MoneyIsNotEverything, 6663501_MoneyIsNotEverything2, 6663915, 6663915_LongHours, 6665290, 6665290_ThatWasNice, 6665290_JojaWarehouse, 6665292, 5555295, 1011124, 1000016_MoreAboutHim, 528013, 1000014, 1000010, 1000010_GardenAmazing, AlexFourHeart, 1000099, 1000099_TalkInside, 1000092, 1000092_Cider, 1000015, 1000015_InformativeConversation, 5532011, 5532011_PetDusty, 75160179, KiwiLeave, 75160115, 75160162, 94620007, 57870006, 57870014, 57875001, 57875002, Vivienne_FantasticalEnd, Vivienne_eventEnd, 57877011, 57877008, 86571101, Juliet_Gremlin_Disgust, 86571120, 86571141, GremlinJules, 6398311, 57873014, 57873048, CommunityCenterJosephine, 57876020, 57876014, 55990006, 5599025, Jasper_Continue_Day, 57874020, 9280017, 8280006, 8280015, 8280020, 8280020_yes, 8280020_no |
| Farm | Vanilla | 94 | 5, 47, 2146991, 55, 63, 992553, 900553, 992253, 65, 8402752, 690006, 1590166, 897405, 91, 93, 102, 2118991, 2128292, 3917587, giveAlexMoney, 3917600, 3911124, 3912125, 992559, 992559, 980558, 980559, 7472145, 7144868, 7374831, 7387851, 7086801, 7080831, 7080800, 8080801, 1337001, 1337002, 1337003, 1337004, 1337005, 1337306, 1337307, 1337308, 1337310, 1337335, 1337336, 8982809, 1111101, 1000077, 5978924, 5978938, 7776004, 103042015, 1000036, 75160064, 75160126, 75160151, 75160161, 75160164, 75160258, 75160250, 75160333, 75160391, 75160431, 75160431, 75160432, 75160441, 94620000, 75160320, 75160320, 75160455, 28645004, 28645005, 57871104, 57878007, ToriWeddingAccept, 63984302, 63984302, 57873049, 57876025, 50709911, 50709912, 57873000, 9280016, 9280023, 9280024, 9280025, 9280026, 8280003, 8280010, 8280007, 8280013, 8280016, 8280018 |
| Custom_Ridgeside_RidgesideVillage | Ridgeside Village | 67 | 75160190, 75160191, 75160207, 75160065, BertSad, 75160070, EzekielLeave, 75160077, 75160082, 75160085, 75160086, 75160091, 75160095, 75160097, 75160098, 75160100, LeavePika, 75160106, TrinnieMad, 75160107, 75160114, 75160120, 75160125, 75160136, MaddieBye, 75160149, 75160153, 75160156, 75160157, 75160166, 75160174, 75160201, 75160280, TortsZeroLeave, 75160282, TortsFourLeave, 75160286, 75160287, 75160138, LeaveMaddie, 75160303, 75160351, PaulaPlaysAlone, PaulaVsAnton, 75160392, 75160307, LetAriahCry, LeaveAriahToCry, 75160373, 75160335, ScoldKidsToPlaySomewhere, 75160348, 75160399, 75160400, 75160430, StartZirene, DanceWithZayne, 75160436, 75160438, AskZayne, 94620004, 75160319, StartBrayle, 75160319, 75160449, 75160449, 75160416 |
| EastScarp_Village | East Scarp | 66 | 57870002, Eloise_Bossy_Child, 57870004, 57870003, NoHelpJacob, 57870017, 57870020, 57870011, 57871007, FindMunchie, 57872008, 57872009, Oliver_Leave, 57872010, 57872011, 57872020, 57874002, 57874014, 57874015, 57875000, 57875006, 57875008, 57875013, 57875016, 57875003, 57877000, 57877001, OldGruff_Sword, 57877009, 57878004, rejectTori, 57878006, 57871301, 57871302, 6398001, 6398005, 6398310, 57876006, 57876015, 57876018, 50709910, 50709933, 57871602, 57871605, 57871500, 57871504, 57871505, 57871506, 57871510, 57871503, 57871400, 57871702, 57871704, 57871706, 57871710, 57871201, faerieDoubt, 57871203, 57871204, 57871205, 57871206, wedding_KeanuAvis, 57874023, 57879902, 57879903, 57879000 |
| FarmHouse | Vanilla | 66 | 558291, 558292, 3917601, 3918600, 3918601, 3918602, 3918603, 3917666, 3912132, 3917626, 4325434, 4324303, 8675611, 9333220, 2000009, 8982819, 8185302, 55134261, 4269703, SVE.Scarlett.ThemeAdded, 746153085, 746153085, 77759254, 2554999, 2554999, 528052, 1836459, 75160221, 75160222, 75160223, 75160224, 75160225, 75160227, 75160229, 75160230, 75160231, 75160233, 75160235, 75160237, 75160239, 75160241, 75160242, 75160243, 75160244, grandmaMessage, 75160369, 75160366, 75160367, 75160396, 75160398, 75160401, 75160434, 75160435, 75160443, 75160447, 75160447, 75160448, 75160448, 94620141, 75160456, 75160457, 75160458, 75160459, 57871016, 57871103, 6398443 |
| BusStop | Vanilla | 40 | 60367, 4081148, 9581348, 520702, 8185303, 520702, 1000027, 1000027_WhatsBotheringYou, 1000027_DidntKnow, 75160178, 75160108, 75160111, 75160146, IanSolo, 75160167, 75160186, 75160236, 75160281, TortsTwoLeave, 751601610, 75160172, 75160368, 75160316, 75160374, PlayWithLouie, 94621001, JuneGoesAlone, 28645003, Event.Anderson.C1, 57878008, 86571131, 57873005, 57876012, KatarynaDeparts, KatarynaDeparts2, 57876021, 57876033, 57876039, 57871802, 8280017 |
| Forest | Vanilla | 37 | 14, 52, 54, choseInternet, noPunch, 181928, choseFarming, choseAnimals, choseMinerals, fieldTripEnd, eventEnd, 318560, 611944, 3910975, 3910979, 3091462, 5000000, 5000002, 5000003, 5978935, 5978935_LetMorganWin, 5978935_CatchMorgan, 5978935_Them, 1000075, 1724096, 1724098, 77760017, 3691382, 3691382_HelpAndy, 7775926, 7775926, 1637013, 7142999, 7143050, 7143050, 1090503, 75160397 |
| EastScarp_VillageInn | East Scarp | 35 | 57874000, 57874001, 57874003, 57874004, 57874012, Lily-Anne_Dead, 57874012_Finale, 57873003, Oliver_NoHelp, OliverRid1, OliverRid2, OliverRid3, SphinxDie, 57873012, 57873013, 57873015, 57873018, OliverBad, 57873021, 57876022, 57876007, LetsPrankKataryna, 57876008, 57876009, 57876010, KatarynaExplains, 57871601, 57871603, 57871708, 57874021, 57874022, 57874024, 57879906, 57879909, 9666010 |
| Custom_Ridgeside_RidgeFalls | Ridgeside Village | 32 | normalOffering, trashOffering, mealOffering, rsvquestitemOffering1, rsvquestitemOffering2, rsvquestitemOffering3, sweetgemOffering, foxbloomOffering, shortsOffering, haloOffering, candleOffering, frostOffering, musicboxOffering, heroOffering, oldluckyfoxtailOffering, mistbloomOffering, amancayOffering, loverPieOffering, fairyFishOffering, nightblackOffering, prismaticOffering, PlayerKilled, 75160261, 75160260, 75160256, 75160262, 75160265, 75160264, 75160382, 75160283, FlipTorts, WaitForTorts |
| Beach | Vanilla | 31 | 13, 20, arrogantJosh, 288847, 29, 43, NoToElliott, 733330, 739330, 711130, 7771191, 3131209, 1000002, 1000032, 1056733, 75160169, 75160238, 75160311, BlairShut, 94620008, dickResponse, 94620142, 57872000, 6398421, Juliet_Dating, Juliet_Married, 6398004, 57876002, 57876011, 57876037, 57871804 |
| ArchaeologyHouse | Vanilla | 29 | 1848481, mysteryBook, romanceBook, 0, 2468000, HelpGunther_2468000, 593069354, 3219971, 6943962, 75160130, 75160228, 57870008, 57870015, 57874008, 57875007, 57878003, 57873004, ArchaeologyVisitPart2, 57876023, 57876034, 50709921, 5599018, 5599028, 55990051, 8280005, 8280005_positive, 8280005_neutral, 8280005_negative, 8280005_continued |
| Saloon | Vanilla | 29 | 40, 96, 97, 911526, rejectJosh, 195099, 195013, choseToExplain, crying, wewereworried, 3917590, 3206194, 4000003, 3219871, 3219871_HelpPay, 3219871, 1000008, 1000008_Amazing, 1000004, 1140961, 1140961_PlayJPK, 75160163, 18546001, 57874007, 57878001, 57876003, 57876005, 57876024, 57871800 |
| Mountain | Vanilla | 27 | 2, 8, 26, BadAnswer, 384883, 384882, 404798, 371652, linusWell, 5183338, 9333219, 8357109, 8959199, 2000006, 1001234, 1000025, 1000025_HearYourPast, 38524002, Event.Julia.B1, 6398006, 5599024, 8280001_positive, 8280001_negative, 8280001_neutral, 8280001_continued, 8280011_love, 8280011_reject |
| SebastianRoom | Vanilla | 24 | 2794460, didntLeave, sebastianRoom, decor, enterRobin, noFriends, 27, warrior, healer, opening, swungWeapons, ranAway, backEntrance, sewer, podRoom, wizardDoor, Necromancer, healedSam, finalBossWizard, castBeam, chargeAhead, finalBossWarrior, leave, end |
| Custom_Ridgeside_Ridge | Ridgeside Village | 23 | 75160079, 75160081, 75160123, 75160124, 75160127, 75160143, 75160160, 75160255, 75160259, 75160232, 75160205, 75160285, TortsEightLeave, 75160357, 75160361, 75160377, 75160314, 75160364, 75160344, 75160336, 75160452, 75160453, 75160453 |
| Custom_Ridgeside_LogCabinHotelLobby | Ridgeside Village | 20 | 75160102, 75160103, 75160104, 75160141, 75160144, 75160165, PhilipSad, 75160226, 75160240, 75160203, 75160345, 75160302, AntonSleep, 75160343, 75160323, IreneShare, 75160433, 94620002, 94620010, 94621000 |
| Custom_Ridgeside_RSVCliff | Ridgeside Village | 19 | 75160060, 75160404, 75160175, 75160176, 75160099, 75160129, 75160147, 75160150, 75160188, 75160346, 75160355, 75160356, SeanSad, 75160388, 75160339, 75160360, 75160370, 75160406, 94620006 |
| Railroad | Vanilla | 16 | 528052, afraid, 529952, 8982820, 1000078, 1000078_NoBreaks, 1000079, 1000079_WitchCave, 1000080, 1000080_SusanHouse, 1004200, 1004200_Agree, 1004200, 3691381, 1000001, 1000001_Inspiring |
| WizardHouse | Vanilla | 16 | 112, 418172, 1579124, 5978929, 5978929_FooledMe, 5978929_Continue, 5978936, 1032000, 1724095, 1724095, 1724097, 908071, 908071, 75160180, 9280011, 9280012 |
| AdventureGuild | Vanilla | 15 | 1579123, 1337930, 2468003, GuntherEscort_2468003, 7502582, 908073, 908073, 908073, 908073, 65360183, 75160075, 9280001, 8280001, 8280002, 8280012 |
| Custom_Ridgeside_PurpleMansion | Ridgeside Village | 13 | 75160305, 75160321, 75160376, 75160371, LouieAlone, 75160338, 75160363, 75160308, FarmerNotAccompanyAriah, 75160340, 75160324, 75160437, 75160440 |
| EastScarp_VetHouse | East Scarp | 13 | PlayerKilled, 57870005, SoraEnemy, 57870010, JacobWife, 57870013, Eloise_MatchMaker, Jacob_PseudoDate, 57870016, 57875009, 57878002, 86571142, 57879904 |
| EastScarp_OrchardHouse | East Scarp | 12 | 57874010, 57874013, 57871100, 57871101, 57871102, 57871105, 57871107, SlimeEggQuest_50, SlimeEggQuest_25, 57871108.10, 57871108.25, 57871108.50 |
| ScienceHouse | Vanilla | 12 | 6, DadWeird, 9, 25, 33, 10, 1053978, 2554903, 0573751, 1000011, 1000011_NoMath, 1053978 |
| SeedShop | Vanilla | 12 | 1, beatGame, 3, 16, 17, 58, 3102768, 963113, 8982808, 5000009, 75160110, 57873002 |
| Custom_JenkinsHouse | Stardew Valley Expanded | 11 | 100000000000, 2000000, 2000000_JoinGuild, 2000003, 2000003_Eavesdropping, 2000003_VictorTalk, 4000001, 4000004, 8982805, 8982805_Happy, 8982806 |
| HaleyHouse | Vanilla | 11 | 11, haleyWontDoIt, 12, 15, 917409, 471942, 195019, 195012, choseToExplain, lifestyleChoice, 150938 |
| Custom_GE_MonsterResearchWing | Adventurer's Guild Expanded | 10 | 9280005, 9280008, 9280008_gabe, 9280008_zinnia, 9280013, 9280013_truth, 9280013_lied, 9280015, 9280019, 8280014 |
| Custom_Ridgeside_LennyHouse | Ridgeside Village | 10 | 75160087, 75160089, 75160148, 75160284, LeaveLenny, 75160327, 75160328, KiarraDisappointed, 75160451, Bryle4AnswerYes |
| Custom_SophiaHouse | Stardew Valley Expanded | 10 | 100000000000, 8185294, 8185294_KnockOnDoor, 8185294_Wait, 8185294_Wait2, 8185294_HereForYou, 8185294_HereForYou2, 8185294_WatchAnime, 8185294_WatchAnime2, 8185296 |
| EastScarp_DeepMountains | East Scarp | 10 | 57877002, Eyvinder_HelpLitter, Eyvind_drinkMead, 57877003, Eyvinder_GoatStoryTime, 57877004, 57877007, 57877010, 57876036, Kiss_Kataryna |
| JojaMart | Vanilla | 10 | 3219870, 3219970, 3219972, 6663407, 6663411, 6663411_SaySomething, 6663411_BeNiceToEmployees, 746153083, 86571110, 57874005 |
| Custom_Ridgeside_BertHouse | Ridgeside Village | 9 | 75160066, 75160067, 75160068, 75160069, 75160094, 75160096, 75160109, 75160310, 75160332 |
| Custom_Ridgeside_PaulaClinic | Ridgeside Village | 9 | healthCheckup, staminaCheckup, 75160349, 75160304, PaulaStays, AntonPlatonic, PlayerKilled, 75160390, 75160405 |
| EastScarp_SeaCave | East Scarp | 9 | 57872004, 57872005, 57872007, 57872012, 57872019, 57872021, 57876016, 57872024, 57879907 |
| LeahHouse | Vanilla | 9 | 50, internet, creepySexualPass, 51, 584059, angry, internet2, artShowSuggest, 57873016 |
| Mine | Vanilla | 9 | 901756, 100162, PlayerKilled, 1090508, 50709914, 55990003, 8280004, 8280011, 8280019 |
| Custom_ForestWest | Stardew Valley Expanded | 8 | 100000000000, 5978939, 7776001, 7776003, 7776003_PlayWithApples, 7776006, 1091881, 1091882 |
| Custom_AuroraVineyard | Stardew Valley Expanded | 7 | 100000000000, 7776005, 7776007, 7776009, 908075, 77759294, 7775927 |
| Custom_BlueMoonVineyard | Stardew Valley Expanded | 7 | 100000000000, 8185290, 8185291, 8185290_Medicine, 8185300, 3691380, 3691378 |
| Custom_Ridgeside_3Bros | Ridgeside Village | 7 | 75160301, 75160322, IreneAlone, 75160334, 75160365, 75160359, 75160402 |
| Custom_Ridgeside_ShiroHouse | Ridgeside Village | 7 | 75160112, 75160113, 75160168, 75160170, 75160171, 75160347, HelpNaomi |
| EastScarp_Crossing | East Scarp | 7 | 57871600, 57871604, 57871200, 57871210, 57871806, 57871699, 57871698 |
| EastScarp_JasperHouse | East Scarp | 7 | 50709900, NoHelpJasper, 50709919, 50709920, LeaveAlone, 50709927, 5599055 |
| Hospital | Vanilla | 7 | 7, toldTruth, 57, 571102, PlayerKilled, 1000003, 1000003_KeepSecret |
| SamHouse | Vanilla | 7 | 95, 94, 44, 46, 100, stayPut, rejectSam |
| Custom_AdventurerSummit | Stardew Valley Expanded | 6 | 100000000000, 1090501, 65360185, 46361083, 46361083_KentAdventurer, 55990005 |
| Custom_Ridgeside_FreddieHouse | Ridgeside Village | 6 | 75160074, FreddieStay, 75160076, 75160090, LolaSad, 75160092 |
| Custom_Ridgeside_RSVNinjaHouse | Ridgeside Village | 6 | 75160078, JioRetreat, 75160080, 75160177, 75160254, 75160381 |
| EastScarp_AideenHouse | East Scarp | 6 | 57871001, Ai2_Continue, 57871006, 57871008, 57871010, 57879901 |
| IslandSouth | Vanilla | 6 | IslandDepart, 6497428, PlayerKilled, 5599052, 57874025, JulesRosa_Follow |
| JoshHouse | Vanilla | 6 | 18, 19, 21, 2119820, 56, 5837189 |
| Custom_AndyHouse | Stardew Valley Expanded | 5 | 100000000000, 5000005, 5000005, 5000006, 5407915 |
| Custom_Ridgeside_AguarLab | Ridgeside Village | 5 | 75160062, 75160063, 75160134, MaddieLeave, 75160342 |
| Custom_Ridgeside_LogCabinHotel3rdFloor | Ridgeside Village | 5 | 75160105, 75160142, YsabelleAngry, 75160145, 75160204 |
| Custom_Ridgeside_RSVCableCar | Ridgeside Village | 5 | 75160193, 75160403, 75160185, 75160353, 75160326 |
| EastScarp_JessieHouse | East Scarp | 5 | 86571100, 6398310_2, 6398003, 57871209, Jade_Disappointment |
| ElliottHouse | Vanilla | 5 | 39, 423502, howLong, elliottPianoJoin, extraHelp |
| Sewer | Vanilla | 5 | 691039, 1090502, 1090502_MeetYou, 1090504, 9280020 |
| AnimalShop | Vanilla | 4 | 92, 3910674, 3910974, 3900074 |
| Backwoods | Vanilla | 4 | 6963327, 908072, 1000029, 1000029_WonderfulJob |
| Blacksmith | Vanilla | 4 | 8050108, 57875004, 57875015, 55990050 |
| Custom_GrampletonSuburbs | Stardew Valley Expanded | 4 | 100000000000, 3691374, SVE.Scarlett.10heart.p2, SVE.Scarlett.14heart.p2 |
| Custom_Highlands | Stardew Valley Expanded | 4 | 100000000000, 55134261, 65360186, 65360190 |
| Custom_HighlandsCavernPrison | Stardew Valley Expanded | 4 | 100000000000, 55134259, 55134260, 55134259 |
| Custom_JunimoWoods | Stardew Valley Expanded | 4 | 100000000000, 7776008, 1000037, 1000007 |
| Custom_Ridgeside_BlairHouse | Ridgeside Village | 4 | 75160380, 75160312, 75160315, CarmenHappy |
| Custom_Ridgeside_EzekielHouse | Ridgeside Village | 4 | 75160071, 75160072, 75160073, 75160122 |
| Custom_Ridgeside_LogCabinHotel2ndFloor | Ridgeside Village | 4 | 75160128, FlorEmbarrassed, 75160133, 75160132 |
| Custom_Ridgeside_MaddieHouse | Ridgeside Village | 4 | 75160135, MaddieGo, 75160140, 75160234 |
| Custom_Ridgeside_PikaHouse | Ridgeside Village | 4 | 75160083, KeahiSad, 75160084, 75160101 |
| Downhill | Vanilla | 4 | 28645001, 28645006, 38524001, Event.Julia.A1 |
| EastScarp_Lighthouse | East Scarp | 4 | 57871303, 57871507, 57871508, 57879908 |
| IslandSouthEast | Vanilla | 4 | 57874026, 57874026_Juliet, 57874026_Rosa, 57874026_GoFish |
| ManorHouse | Vanilla | 4 | 2123243, prizeTicketIntro, 75160088, 57873050 |
| Woods | Vanilla | 4 | 2123343, 2120303, 7134028, 6398002 |
| CommunityCenter | Vanilla | 3 | Punch, WalkAway, 6398444 |
| Custom_DesertRailway | Stardew Valley Expanded | 3 | 100000000000, 908079, 9514263 |
| Custom_FableReef | Stardew Valley Expanded | 3 | 100000000000, 65360195, 65360196 |
| Custom_FirstSlashGuestRoom | Stardew Valley Expanded | 3 | 100000000000, 65360193, 65360195_CuddleLance |
| Custom_Ridgeside_AlissaHouse | Ridgeside Village | 3 | 75160118, 75160341, MalayaInsulted |
| Custom_Ridgeside_FayeHouse | Ridgeside Village | 3 | 75160317, LeaveFaye, 75160454 |
| Custom_Ridgeside_RSVGreenhouse2 | Ridgeside Village | 3 | 75160267, 75160269, 75160270 |
| Custom_Ridgeside_RSVSpiritRealm | Ridgeside Village | 3 | 75160263, 75160200, 75160202 |
| Custom_Ridgeside_RSVTheHike | Ridgeside Village | 3 | 75160350, 75160352, PaulaGoesToAnton |
| Custom_Ridgeside_RidgeForest | Ridgeside Village | 3 | 75160187, 75160257, 75160208 |
| Custom_SusanHouse | Stardew Valley Expanded | 3 | 100000000000, 1000083, 1000083_CantExplain |
| EastScarp_LoresCove | East Scarp | 3 | 57871501, 57871807, 57871808 |
| EastScarp_MeadowFarm | East Scarp | 3 | 57877005, 57877006, 57879002 |
| EastScarp_Orchard | East Scarp | 3 | 57872023, 57874009, 57875011 |
| Gervig91.StardewAquariumCP_FishMuseum | Stardew Aquarium | 3 | Gervig91.StardewAquariumCP_Intro, Gervig91.StardewAquariumCP_Completed, Gervig91.StardewAquariumCP_RazorTroutDonation |
| Trailer | Vanilla | 3 | 35, 36, 963313 |
| BathHouse_Pool | Vanilla | 2 | 38, pennyHeartbroken |
| Custom_GrampletonSuburbsTrainStation | Stardew Valley Expanded | 2 | 100000000000, 3691373 |
| Custom_GrandpasShedRuins | Stardew Valley Expanded | 2 | 100000000000, 2554901 |
| Custom_HighlandsCavern | Stardew Valley Expanded | 2 | 100000000000, 55134261 |
| Custom_HighlandsOutpost | Stardew Valley Expanded | 2 | PlayerKilled, 67363138 |
| Custom_JojaEmporium | Stardew Valley Expanded | 2 | 100000000000, 5553214 |
| Custom_MarnieShed | Stardew Valley Expanded | 2 | 100000000000, 1000026 |
| Custom_MorrisProperty | Stardew Valley Expanded | 2 | 100000000000, 6663409 |
| Custom_Ridgeside_AguarBasement | Ridgeside Village | 2 | 75160061, AguarAngry1 |
| Custom_Ridgeside_AlissaShed | Ridgeside Village | 2 | 75160121, 75160331 |
| Custom_Ridgeside_IanHouse | Ridgeside Village | 2 | 75160354, SeanAlone |
| Custom_Ridgeside_JericHouse | Ridgeside Village | 2 | 75160152, 75160450 |
| Custom_Ridgeside_KennethHouse | Ridgeside Village | 2 | 75160158, 75160159 |
| Custom_Ridgeside_RSVAbandonedHouse | Ridgeside Village | 2 | 75160182, 75160385 |
| Custom_ShearwaterBridge | Stardew Valley Expanded | 2 | 100000000000, 2000050 |
| Custom_SpriteSpring2 | Stardew Valley Expanded | 2 | 100000000000, 1111200 |
| Custom_TreasureCave | Stardew Valley Expanded | 2 | 100000000000, 1925178 |
| Custom_WizardBasement | Stardew Valley Expanded | 2 | 100000000000, 1000035 |
| DH.Arthur.House | Downhill Project | 2 | 18546003, Event.Arthur.C1 |
| EastScarp_JojaBreakRoom | East Scarp | 2 | WalkAway, 6398445 |
| EastScarp_MtEvermore | East Scarp | 2 | 57871607, 57871607.NoPainting |
| EastScarp_ToriSlimeBasement | East Scarp | 2 | 57871106, 57879910 |
| IslandWest | Vanilla | 2 | 6497423, SVE.Lance.14heart |
| MovieTheater | Vanilla | 2 | 100000000000, 015305930 |
| Trailer_Big | Vanilla | 2 | 503180, positive |
| AbandonedJojaMart | Vanilla | 1 | missingBundleComplete |
| BoatTunnel | Vanilla | 1 | 9348571 |
| Caldera | Vanilla | 1 | 6951319 |
| Custom_ApplesRoom | Stardew Valley Expanded | 1 | 100000000000 |
| Custom_AuroraVineyardRefurbished | Stardew Valley Expanded | 1 | 100000000000 |
| Custom_CastleVillageOutpost | Stardew Valley Expanded | 1 | PlayerKilled |
| Custom_ClaireHouse | Stardew Valley Expanded | 1 | 100000000000 |
| Custom_EnchantedGrove | Stardew Valley Expanded | 1 | 100000000000 |
| Custom_FirstSlashGuild | Stardew Valley Expanded | 1 | 100000000000 |
| Custom_GE_FlowerParadise | Adventurer's Guild Expanded | 1 | 8280008 |
| Custom_GE_MonsterHouse | Adventurer's Guild Expanded | 1 | 8280022 |
| Custom_Garden | Stardew Valley Expanded | 1 | 100000000000 |
| Custom_GrampletonFields_Small | Stardew Valley Expanded | 1 | 100000000000 |
| Custom_GrandpasShed | Stardew Valley Expanded | 1 | 100000000000 |
| Custom_GrandpasShedOutside | Stardew Valley Expanded | 1 | 100000000000 |
| Custom_HenchmanHouse | Stardew Valley Expanded | 1 | 100000000000 |
| Custom_MorrisHouse | Stardew Valley Expanded | 1 | 100000000000 |
| Custom_OliviaCellar | Stardew Valley Expanded | 1 | 100000000000 |
| Custom_Ridgeside_3Bros2ndFloor | Ridgeside Village | 1 | 75160325 |
| Custom_Ridgeside_LolaShed | Ridgeside Village | 1 | 75160093 |
| Custom_Ridgeside_PurpleMansion2ndFloor | Ridgeside Village | 1 | 75160362 |
| Custom_Ridgeside_RSVGreenhouse1 | Ridgeside Village | 1 | 75160442 |
| Custom_ScarlettHouse | Stardew Valley Expanded | 1 | 100000000000 |
| Custom_TownEast | Stardew Valley Expanded | 1 | 100000000000 |
| Custom_Void | Stardew Valley Expanded | 1 | 100000000000 |
| DH.Anderson.House | Downhill Project | 1 | 28645002 |
| DH.Julia.House | Downhill Project | 1 | 38524003 |
| DH.Mine | Downhill Project | 1 | 18546002 |
| Desert | Vanilla | 1 | 100000000000 |
| DesertFestival | Vanilla | 1 | PlayerKilled |
| EastScarp_BirdHide | East Scarp | 1 | ComfortEloise |
| EastScarp_DaleHouse | East Scarp | 1 | 57871703 |
| EastScarp_FairyPool | East Scarp | 1 | 57871207 |
| EastScarp_SmugglerDen | East Scarp | 1 | 57874011 |
| EastScarp_VillageInn_SpiritEve | East Scarp | 1 | 9666010 |
| FishShop | Vanilla | 1 | 16253595 |
| HarveyRoom | Vanilla | 1 | normal |
| IslandHut | Vanilla | 1 | 1039573 |
| IslandNorth | Vanilla | 1 | 6497421 |
| QiNutRoom | Vanilla | 1 | 10040609 |
| SandyHouse | Vanilla | 1 | 67 |
| SkullCave | Vanilla | 1 | 100000000000 |
| Summit | Vanilla | 1 | 100000000000 |
| Sunroom | Vanilla | 1 | 719926 |
| WitchSwamp | Vanilla | 1 | 100000000000 |
| Aimon111.WitchSwampOverhaulCP_TempSummit | Distant Lands | 0 |  |
| BathHouse_Entry | Vanilla | 0 |  |
| BathHouse_MensLocker | Vanilla | 0 |  |
| BathHouse_WomensLocker | Vanilla | 0 |  |
| BeachNightMarket | Vanilla | 0 |  |
| BugLand | Vanilla | 0 |  |
| CaptainRoom | Vanilla | 0 |  |
| Cellar | Vanilla | 0 |  |
| Cellar2 | Vanilla | 0 |  |
| Cellar3 | Vanilla | 0 |  |
| Cellar4 | Vanilla | 0 |  |
| Cellar5 | Vanilla | 0 |  |
| Cellar6 | Vanilla | 0 |  |
| Cellar7 | Vanilla | 0 |  |
| Cellar8 | Vanilla | 0 |  |
| Club | Vanilla | 0 |  |
| Custom_Alesia_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_AndyCellar | Stardew Valley Expanded | 0 |  |
| Custom_Apples_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Atlantis | Stardew Valley Expanded | 0 |  |
| Custom_AuroraVineyardCellarRefurbished | Stardew Valley Expanded | 0 |  |
| Custom_AuroraVineyardPictureMap | Stardew Valley Expanded | 0 |  |
| Custom_Brianna_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Brock_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_BusStop_NoBus | Stardew Valley Expanded | 0 |  |
| Custom_Camilla_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Cassandra_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_CastleVillage_DayEnd_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Charlie_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Claire_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Cordelia_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Countryside_BusStop_Bus | Stardew Valley Expanded | 0 |  |
| Custom_Countryside_BusStop_NoBus | Stardew Valley Expanded | 0 |  |
| Custom_Countryside_ClaireHouse | Stardew Valley Expanded | 0 |  |
| Custom_CrimsonBadlands | Stardew Valley Expanded | 0 |  |
| Custom_CrimsonBadlandsMap | Stardew Valley Expanded | 0 |  |
| Custom_DayEnd_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_DiamondCavern | Stardew Valley Expanded | 0 |  |
| Custom_DinoIsland_North | Stardew Valley Expanded | 0 |  |
| Custom_DinoIsland_South | Stardew Valley Expanded | 0 |  |
| Custom_Drake_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Edmund_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Emin_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_FakeEnchantedGrove | Stardew Valley Expanded | 0 |  |
| Custom_FakeEnchantedGrove2 | Stardew Valley Expanded | 0 |  |
| Custom_FirstSlashHallway | Stardew Valley Expanded | 0 |  |
| Custom_ForbiddenMaze | Stardew Valley Expanded | 0 |  |
| Custom_ForestWestOld | Stardew Valley Expanded | 0 |  |
| Custom_Freya_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_GE_ZinniaField | Adventurer's Guild Expanded | 0 |  |
| Custom_GE_ZinniaRoom | Adventurer's Guild Expanded | 0 |  |
| Custom_GaldoranVoid | Stardew Valley Expanded | 0 |  |
| Custom_Gale_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Gertrude_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_GoGoatRanch | Stardew Valley Expanded | 0 |  |
| Custom_GoGoatRanch_Interior | Stardew Valley Expanded | 0 |  |
| Custom_GrampletonCoast | Stardew Valley Expanded | 0 |  |
| Custom_GrampletonSuburbsOutskirts | Stardew Valley Expanded | 0 |  |
| Custom_GrampletonTrainStation | Stardew Valley Expanded | 0 |  |
| Custom_GrandpasShedGreenhouse | Stardew Valley Expanded | 0 |  |
| Custom_GrenvilleFalls | Stardew Valley Expanded | 0 |  |
| Custom_GuntherExpedition1 | Stardew Valley Expanded | 0 |  |
| Custom_GuntherExpedition2 | Stardew Valley Expanded | 0 |  |
| Custom_GunthersRoom | Stardew Valley Expanded | 0 |  |
| Custom_HanksGarage | Stardew Valley Expanded | 0 |  |
| Custom_HenchmanBackyard | Stardew Valley Expanded | 0 |  |
| Custom_HighlandsCavernPrisonEvent | Stardew Valley Expanded | 0 |  |
| Custom_HighlandsDwarf_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Highway | Stardew Valley Expanded | 0 |  |
| Custom_IridiumQuarry | Stardew Valley Expanded | 0 |  |
| Custom_Isaac_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Jadu_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_JojaPetStore | Stardew Valley Expanded | 0 |  |
| Custom_Jolyne_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Krobus_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_LanceSecretWarp | Stardew Valley Expanded | 0 |  |
| Custom_Lance_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Martin_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Morgan_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_MovieTheaterScreen_ClaireEvent | Stardew Valley Expanded | 0 |  |
| Custom_Peaches_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Ridgeside_AguarCave | Ridgeside Village | 0 |  |
| Custom_Ridgeside_AguarCaveFixed | Ridgeside Village | 0 |  |
| Custom_Ridgeside_AguarCaveFixed_alt | Ridgeside Village | 0 |  |
| Custom_Ridgeside_AmethyneCorp | Ridgeside Village | 0 |  |
| Custom_Ridgeside_AmethyneJewelry | Ridgeside Village | 0 |  |
| Custom_Ridgeside_AmethyneMine | Ridgeside Village | 0 |  |
| Custom_Ridgeside_BertHouse2ndFloor | Ridgeside Village | 0 |  |
| Custom_Ridgeside_EmberNight | Ridgeside Village | 0 |  |
| Custom_Ridgeside_EzekielPic | Ridgeside Village | 0 |  |
| Custom_Ridgeside_JuneNPC_ResortDate | Ridgeside Village | 0 |  |
| Custom_Ridgeside_KiarraPick | Ridgeside Village | 0 |  |
| Custom_Ridgeside_LogCabinEventHall | Ridgeside Village | 0 |  |
| Custom_Ridgeside_LogCabinEventHall_Ballroom | Ridgeside Village | 0 |  |
| Custom_Ridgeside_LogCabinEventHall_Birthday | Ridgeside Village | 0 |  |
| Custom_Ridgeside_LogCabinEventHall_NightParty | Ridgeside Village | 0 |  |
| Custom_Ridgeside_LogCabinEventHall_WeddingReception | Ridgeside Village | 0 |  |
| Custom_Ridgeside_LogCabinEventHall_WeddingReception_Temp | Ridgeside Village | 0 |  |
| Custom_Ridgeside_MysticFalls1 | Ridgeside Village | 0 |  |
| Custom_Ridgeside_MysticFalls2 | Ridgeside Village | 0 |  |
| Custom_Ridgeside_MysticFalls3 | Ridgeside Village | 0 |  |
| Custom_Ridgeside_OldRSVKids | Ridgeside Village | 0 |  |
| Custom_Ridgeside_PrincessVilleDate | Ridgeside Village | 0 |  |
| Custom_Ridgeside_PurpleMansion_Ball | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RSVCliff_AlissaDate | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RSVCliff_FayeDate | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RSVCorineDate | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RSVEvacuationCenter | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RSVGathering | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RSVHiddenWarp | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RSVHiddenWarp2 | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RSVRoad | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RSVSewers | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RSVSkyGazing | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RSVSummitHouse | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RSVSummitHouseNew | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RSVSummitShed | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RSVTheRide | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RSVTheRide_static | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RSVWestCliff | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RidgePond | Ridgeside Village | 0 |  |
| Custom_Ridgeside_Ridge_KennethDate_OFF | Ridgeside Village | 0 |  |
| Custom_Ridgeside_Ridge_KennethDate_ON | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RidgesideVillage_CookOff | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RidgesideVillage_Event | Ridgeside Village | 0 |  |
| Custom_Ridgeside_RidgesideVillage_Fashion | Ridgeside Village | 0 |  |
| Custom_Ridgeside_SummitFarm | Ridgeside Village | 0 |  |
| Custom_Ridgeside_TortsRealm | Ridgeside Village | 0 |  |
| Custom_Ridgeside_WeddingReceptionPic | Ridgeside Village | 0 |  |
| Custom_Ridgeside_ZuzuCableCarView | Ridgeside Village | 0 |  |
| Custom_SVESummit | Stardew Valley Expanded | 0 |  |
| Custom_SakuraVineyard | Stardew Valley Expanded | 0 |  |
| Custom_SakuraVineyardCellar | Stardew Valley Expanded | 0 |  |
| Custom_SakuraVineyardCottage | Stardew Valley Expanded | 0 |  |
| Custom_SakuraVineyardCottageInterior | Stardew Valley Expanded | 0 |  |
| Custom_SakuraVineyardDiningRoom | Stardew Valley Expanded | 0 |  |
| Custom_Sandy_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Sawyer_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_Scarlett_WarpRoom | Stardew Valley Expanded | 0 |  |
| Custom_SophiaCellar | Stardew Valley Expanded | 0 |  |
| Custom_SpriteSpringCave | Stardew Valley Expanded | 0 |  |
| Custom_StardustFarmPictureMap | Stardew Valley Expanded | 0 |  |
| Custom_VictorSummit | Stardew Valley Expanded | 0 |  |
| Custom_VoidDen | Stardew Valley Expanded | 0 |  |
| Custom_WillyRoom | Stardew Valley Expanded | 0 |  |
| Custom_WoodsCompat | Stardew Valley Expanded | 0 |  |
| Custom_ZCCC_Courtyard | Stardew Valley Expanded | 0 |  |
| Custom_ZCCC_Entrance | Stardew Valley Expanded | 0 |  |
| Custom_ZCCC_FoodCourt | Stardew Valley Expanded | 0 |  |
| Custom_ZCCC_MainHall | Stardew Valley Expanded | 0 |  |
| Custom_ZCCC_Stage | Stardew Valley Expanded | 0 |  |
| Custom_ZCCC_VendorFloor | Stardew Valley Expanded | 0 |  |
| Custom_ZuzuCityStreet | Stardew Valley Expanded | 0 |  |
| DH.Anderson.House_Underground | Downhill Project | 0 |  |
| DH.Church | Downhill Project | 0 |  |
| DH.Event_Anderson | Downhill Project | 0 |  |
| EastScarp_AbyssCoop | East Scarp | 0 |  |
| EastScarp_ArkOrchard | East Scarp | 0 |  |
| EastScarp_CatWarpRoom | East Scarp | 0 |  |
| EastScarp_CommunityGreenhouse | East Scarp | 0 |  |
| EastScarp_DeepDark | East Scarp | 0 |  |
| EastScarp_DeepMountainCrossroads | East Scarp | 0 |  |
| EastScarp_EthansHideaway | East Scarp | 0 |  |
| EastScarp_EyvinderCave | East Scarp | 0 |  |
| EastScarp_FireTower | East Scarp | 0 |  |
| EastScarp_GoldenApplePeak | East Scarp | 0 |  |
| EastScarp_InnBath | East Scarp | 0 |  |
| EastScarp_JacobBarn | East Scarp | 0 |  |
| EastScarp_JacobOffice | East Scarp | 0 |  |
| EastScarp_JessieBasement | East Scarp | 0 |  |
| EastScarp_JojaMetroMart | East Scarp | 0 |  |
| EastScarp_KatarynaBackyard | East Scarp | 0 |  |
| EastScarp_KatarynaHouse | East Scarp | 0 |  |
| EastScarp_KeanuHouse | East Scarp | 0 |  |
| EastScarp_KenStellaHouse | East Scarp | 0 |  |
| EastScarp_LanternRoom | East Scarp | 0 |  |
| EastScarp_LumaHut | East Scarp | 0 |  |
| EastScarp_MeadowShed | East Scarp | 0 |  |
| EastScarp_MeadowShed_Ruins | East Scarp | 0 |  |
| EastScarp_NTHouse | East Scarp | 0 |  |
| EastScarp_PirateShip | East Scarp | 0 |  |
| EastScarp_PirateShipReef | East Scarp | 0 |  |
| EastScarp_PirateShip_SeaDate | East Scarp | 0 |  |
| EastScarp_Playhouse | East Scarp | 0 |  |
| EastScarp_SecretCave | East Scarp | 0 |  |
| EastScarp_Shack | East Scarp | 0 |  |
| EastScarp_Silo | East Scarp | 0 |  |
| EastScarp_TNPCWaitingWarpRoom | East Scarp | 0 |  |
| EastScarp_TheaterBreakroom | East Scarp | 0 |  |
| EastScarp_ThriftShop | East Scarp | 0 |  |
| EastScarp_UnderwaterLexi | East Scarp | 0 |  |
| EastScarp_ValkyrieWarpRoom | East Scarp | 0 |  |
| EastScarp_VetAwayWarpRoom | East Scarp | 0 |  |
| EastScarp_ZuzuBurb | East Scarp | 0 |  |
| FarmCave | Vanilla | 0 |  |
| Gervig91.StardewAquariumCP_BigRoom | Stardew Aquarium | 0 |  |
| Gervig91.StardewAquariumCP_CuratorBedroom | Stardew Aquarium | 0 |  |
| Gervig91.StardewAquariumCP_ExteriorMuseum | Stardew Aquarium | 0 |  |
| Gervig91.StardewAquariumCP_FishBasement | Stardew Aquarium | 0 |  |
| Gervig91.StardewAquariumCP_RSVRoom | Stardew Aquarium | 0 |  |
| Gervig91.StardewAquariumCP_SA_SVE_Bugland | Stardew Aquarium | 0 |  |
| Gervig91.StardewAquariumCP_SVE | Stardew Aquarium | 0 |  |
| Gervig91.StardewAquariumCP_Slimejack | Stardew Aquarium | 0 |  |
| Gervig91.StardewAquariumCP_VerySwamp | Stardew Aquarium | 0 |  |
| Greenhouse | Vanilla | 0 |  |
| IslandEast | Vanilla | 0 |  |
| IslandFarmCave | Vanilla | 0 |  |
| IslandFarmHouse | Vanilla | 0 |  |
| IslandFieldOffice | Vanilla | 0 |  |
| IslandNorthCave1 | Vanilla | 0 |  |
| IslandShrine | Vanilla | 0 |  |
| IslandSouthEastCave | Vanilla | 0 |  |
| IslandWestCave1 | Vanilla | 0 |  |
| LeoTreeHouse | Vanilla | 0 |  |
| LewisBasement | Vanilla | 0 |  |
| MasteryCave | Vanilla | 0 |  |
| MermaidHouse | Vanilla | 0 |  |
| Pathoschild.CentralStation_CentralStation | Central Station | 0 |  |
| Submarine | Vanilla | 0 |  |
| Tent | Vanilla | 0 |  |
| Tunnel | Vanilla | 0 |  |
| WitchHut | Vanilla | 0 |  |
| WitchWarpCave | Vanilla | 0 |  |
| WizardHouseBasement | Vanilla | 0 |  |

## Vanilla NPCs and shops

Vanilla NPCs: ???, Abigail, Alex, Bear, Birdie, Bouncer, Caroline, Clint, Demetrius, Dwarf, Elliott, Emily, Evelyn, George, Gil, Governor, Grandpa, Gunther, Gus, Haley, Harvey, Henchman, Jas, Jodi, Kent, Krobus, Leah, Leo, Lewis, Linus, Marlon, Marnie, Maru, Mister Qi, Morris, Old Mariner, Pam, Penny, Pierre, Robin, Sam, Sandy, Sebastian, Shane, Vincent, Welwick, Willy, Wizard.

Vanilla shops: AdventureGuildRecovery, AdventureShop, AnimalShop, Blacksmith, Bookseller, BooksellerTrade, BoxOffice, Carpenter, Casino, Catalogue, ClintUpgrade, Concessions, DesertFestival_Abigail, DesertFestival_Alex, DesertFestival_Caroline, DesertFestival_Clint, DesertFestival_Demetrius, DesertFestival_EggShop, DesertFestival_Elliott, DesertFestival_Emily, DesertFestival_Evelyn, DesertFestival_George, DesertFestival_Gus, DesertFestival_Haley, DesertFestival_Harvey, DesertFestival_Jas, DesertFestival_Jodi, DesertFestival_Kent, DesertFestival_Leah, DesertFestival_Leo, DesertFestival_Marnie, DesertFestival_Maru, DesertFestival_Pam, DesertFestival_Penny, DesertFestival_Pierre, DesertFestival_Robin, DesertFestival_Sam, DesertFestival_Sebastian, DesertFestival_Shane, DesertFestival_Vincent, DesertTrade, Dwarf, Festival_DanceOfTheMoonlightJellies_Pierre, Festival_EggFestival_Pierre, Festival_FeastOfTheWinterStar_Pierre, Festival_FestivalOfIce_TravelingMerchant, Festival_FlowerDance_Pierre, Festival_Luau_Pierre, Festival_NightMarket_DecorationBoat, Festival_NightMarket_MagicBoat_Day1, Festival_NightMarket_MagicBoat_Day2, Festival_NightMarket_MagicBoat_Day3, Festival_SpiritsEve_Pierre, Festival_StardewValleyFair_StarTokens, FishShop, Furniture Catalogue, HatMouse, Hospital, IceCreamStand, IslandTrade, Joja, JojaFurnitureCatalogue, JunimoFurnitureCatalogue, LostItems, PetAdoption, QiGemShop, Raccoon, ResortBar, RetroFurnitureCatalogue, Saloon, Sandy, SeedShop, ShadowShop, TrashFurnitureCatalogue, Traveler, VolcanoShop, WizardFurnitureCatalogue.
