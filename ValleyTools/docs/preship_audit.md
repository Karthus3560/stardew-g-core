# Pre-ship audit (duplicates, conflicts, bugs)

Method: four Sonnet agents read the code (hazards when a setting is lowered/off; duplicates; patch conflicts and multiplayer; likely bugs). I spot-checked the ones marked **verified** against the code myself. Items marked *unverified* rest on the agent's reading or on recollection of game internals (no decompile was available). `dotnet build -c Release` gave 0 errors after the fixes.

Living world files (`SpecialsAmbience.cs`, `SpecialsLeaves.cs`): back in, treated as normal files. Two bug fixes went in; no redesign.

## 1. The user's question: backpack 72 → 48

**Verified.** Nothing in G-Core shrinks the backpack. The "Extra backpack rows" row (`ItemsBackpack.cs:307`) has Off / Sold at Pierre's / Unlocked. Off only stops selling and hides the arrows; `MaxItems` stays at 72 and no item is dropped or deleted. The description already says "Rows you already have stay if you turn this off."

Remaining risk (*unverified*, from how vanilla draws the inventory): **if the mod is removed**, the vanilla screen shows 36 slots, so items in slots 37–72 stay in the save but can't be reached, and new pickups may land there.
- **Decision for the user:** do nothing, or warn in the description, or add an "Empty extra rows into a chest" button. Recommendation: the warning text now, the button if time allows.

## 2. Fixed in this pass

| # | File | Problem | Fix |
|---|---|---|---|
| F1 | `Framework/MenuLayout.cs:82-83` | **Verified.** `qol.world.resetmap` was moved to the page "world" (no page) and all `arcade.*` rows had no move, so neither showed. | Reset map → Tools & Reach > Convenience; arcade → Info & View > Arcade cheats. |
| F2 | `ItemsBackpack.cs:79` | Stale arrow rectangles stayed set after the menu closed; a world click there was suppressed and shuffled rows. | Click handler returns when no menu is open. |
| F3 | `SpecialsQol.cs` Death hooks | Gold set to 0 with no finalizer; an exception left it at 0. | Added `Death_Finalizer`. |
| F4 | `SpecialsQol.cs` MapClick | Map click warp had no event/festival guard. | Skips during events. |
| F5 | `SpecialsQol.cs` FadeAlpha | Fade alpha could leave 0..1. | Clamped. |
| F6 | `SpecialsLeaves.cs:57` | Tile lookup outside the map. | Bounds check. |
| F7 | `SpecialsAmbience.cs:~531` | Dusk fade subtracted HHMM times. | Subtract minutes. |
| F8 | `FarmModule.cs:115` | Plant in any season ran on farmhands, whose seeds died overnight. | Host only. |
| F9 | `ModConfig.cs` | Move speed, magnet, hoe/water area, scythe, reach, auras, crit power were unclamped; a bad config could freeze the game (area/aura loops, radius overflow). | Clamping setters to the slider ranges (speed 4–16, magnet 0–21, areas 0–4, scythe/reach 0–15, auras 0–10, crit power 4–20). |

## 2b. Fixed afterwards by gcore-fixes (16 Dec, build-checked)
- Decision 3 (animal doors): farm only, trees only up to stage 1, plain clumps only (giant crops stay). Description updated.
- Decision 5 (grass): checked in the decompiled game, only `FarmAnimal` calls `Grass.reduceBy`; the scythe is unaffected. No change needed.
- Decision 6 (sprinklers): the prefix now runs vanilla (and other mods) on every tile without `NoSprinklers`.
- Kart jump: written only while the switch is on; the game's value is restored when it goes off.
- State cleared on return to title for Living world (motes, flies, canopies, fruit, litter, roof pixels).
- `UpdateQol` has its own try/catch. Reset-map strings now extracted by i18n. Legendary row relabelled.
- Fireflies toned down at the user's request (12 instead of 22, softer glow).
- Haze in the test save's daytime screenshots: comes from that save's weather, not G-Core (it stays with all Living world effects off).

## 2c. Decisions settled (16 Dec, user asked to apply the recommendations)
- 1 Backpack: warning added to the row description.
- 2 Instant text: kept, with a note on how it differs from the game's Dialogue Typing option.
- 4 Animal hearts: note added (losses given back overnight).
- 7 Mail: if the letter can't be shown, items and gold are handed over directly.
- 8 Buffs: no change needed; `Farmer.buffs` is `[XmlIgnore]`, so buffs are never saved.
- 9 Elevator: "This can't be undone." added.
- 10 Bush regrow: entries kept while set to Never; axe level restored by a finalizer.
- 11 Config: unreadable file → defaults, logged, file never overwritten; nulls repaired. Tested in game with a broken file.
- 12 Freeze time: festival and 2am note added.
- 13 No-clip: off during events, clamped to the map (tested in game).
- Multiplayer: wind shake direction host-only, gcore_weather host-only, host notes on grass spreading and bush regrow.
- Handbook finding: Bomb blast area and Mark dry soil were hidden (MenuLayout matched only the exact id); now shown.

## 3. Needs the user's decision (original list; see 2b/2c for what is now settled) (design calls, with a recommendation)

1. **Backpack without the mod** (section 1). Recommend warning text.
2. **Instant dialogue text (`qol.player.text`) likely duplicates the game's "Dialogue Typing" option** (*unverified*), and one click now dismisses boxes that needed two. Recommend: remove it, or relabel it and point to the game option.
3. **"Keep animal doors clear" (`SpecialsQol.cs:458-463`)** deletes every tree below growth stage 5 (includes saplings the player planted) and every resource clump on the 3×2 tiles in front of a door, in all locations. Giant crops may be in that list (*unverified*). Recommend: only stage-0 trees, skip giant crops, farm only, and say so in the description.
4. **"Hearts never go down" for animals only restores after `dayUpdate`**; mid-day losses aren't covered. Say so in the label or leave.
5. **"Grass grows back from grazing" (`Grass.reduceBy` postfix, `SpecialsQol.cs:224`)** is safe only if animals are the sole caller. If scythe code also calls it, grass can't be cut (*unverified*). Test with a scythe.
6. **"Sprinklers on sand" replaces vanilla `ApplySprinkler` entirely (`SpecialsQol.cs:197`)**: garden pots or other mods' prefixes may be skipped (*unverified*). Test with an Indoor Pot beside a sprinkler.
7. **Clint's finished tool and returned donations travel as mod mail (`MailModule.cs:~170`).** If the mod is removed mid-save, the item is stranded in team inventory data. Also, `Mailbox_Prefix` removes the letter and data before building the menu, and pays money first, so an exception afterwards loses the items. Recommend: keep vanilla's state until the player takes the item, and re-add the parcel on exception.
8. **Hidden endless buffs** for move speed/magnet/horse speed/custom buff (`PlayerFeatures.cs:61`, `PlayerExtrasModule.cs`). If the game saves buffs, removing the mod leaves them (*unverified*). Recommend: remove them on `Saving`, re-add on load.
9. **Elevator unlock** (`MinesCombatExtras.cs:~183`) can't be undone; the label doesn't say so. Add "can't be undone".
10. **Bush regrow** (`FarmBushes.cs:90-123`): turning it Off for one morning forgets all cut bushes. Recommend keeping entries when off. Also the axe upgrade level is restored by a postfix only (use a finalizer).
11. **Malformed config.json** (a float or `null` collection) stops the whole mod loading. Recommend a try/catch with defaults plus null-coalescing the collections after read.
12. **Freeze time on festival days** stops festivals and the 2am pass-out; `SetTime` skips 10-minute schedule steps. Say so in the description.
13. **No-clip** can leave the map; it sets `ignoreCollisions` during events too (*unverified*).

## 4. Other findings (not fixed; low risk or low value)

- **Duplicates / overlaps:** `qol.fish.legendary` and `fishing.anyseason` read as contradictory (relabel: "Legendary fish: no catch limit"). `specials.seasonfx` and `specials.leaflitter` both draw leaves/petals. `tp.unlock.railroad` and `player.special.darktalisman` both lift the statue. Two similar grass labels ("Grass spreading" vs "Grass grows back from grazing"). "Self serve" overlaps the shop catalogue/phone only in outcome. Not duplicates: auto doors vs keep doors clear, No new debris vs Junimo clear debris, Map fades, hearts for animals vs `friends.nodecay`.
- **Patch conflicts:** no two of our patches fight (Crop.harvest, FarmAnimal.dayUpdate, BobberBar, ShowMineCartMenu, damageMonster all checked). Medium: `TryPatch` leaves earlier patches in a group applied when a later one fails (QKeep, arcade group), so a row can be hidden while its prefix still runs. Fix by having prefixes check `IsPatched`.
- **State not cleared on return to title:** `motes`, `flies`, `gust`, `canopies`, `litter`, `roofPixels` (grows with every reloaded texture), `packTextures`, `FriendsModule.lovedCache`. Add one `ReturnedToTitle` handler. Photo mode can leave the camera frozen after returning to title.
- **One throw disables all of Specials** (`ModEntry.Guard` keys on module name). Wrap `UpdateQol`, `UpdatePhotoMode`, `UpdateLuck` in their own try/catch. All `FieldRefAccess` fields live in static initializers; one renamed game field would kill the module.
- **Multiplayer:** HostOnly only greys the row; the saved On value is global, so a patch without its own host check still runs for a farmhand. Sprinklers on sand and legendary fish are half host/half client. Wind sway writes net fields (`shakeLeft`) from every client. `gcore_weather` has no host check. Grass spreading and bush regrow only work on the host without saying so.
- **Events:** ambience and litter keep running during events and festivals; rain dance changes music mid-event.
- **Kart "never crash"** has no finalizer (an exception leaves game mode 3). `KartTick_Prefix` writes `jumpStrength = 300` every tick even when the switch is off (could differ from the game's value).
- **Reflection puddles** use `string.GetHashCode()` (random per launch); use the deterministic hash.
- **i18n:** literal strings missing from `i18n/default.json`: backpack dialogue (4), reset-map dialogue (3 in `SpecialsQol.cs:491-618`), `arcade.note` concatenates the key name. These fall back to English.
- **Dead code:** `BackToMorning` (`SpecialsModule.cs:198`).
- **Leftover test code:** none (`TEMP-TEST` grep clean).
- **Settings for other mods:** a hand-edited value not in a choice list shows as the first choice and is overwritten on the next save.

## 5. What I did not do

No commit, no branch changes, `GSquad/` untouched. I did not run the game; every fix is build-checked only. `python tools/extract_i18n.py` not run (no new player text was added except the changelog).
