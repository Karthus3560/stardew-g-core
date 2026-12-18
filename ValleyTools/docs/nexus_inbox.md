# G-Core Nexus inbox

Page: https://www.nexusmods.com/stardewvalley/mods/56699 (Posts and Bugs tabs)
Last checked: 15 Dec 2026. K4rthus's last reply: 14 Dec 2026, 9:31AM (to ziva002, promising NPC search).
Bugs tab: 0 reports.

Each reply needs the user's OK first.

**Posted 15 Dec 2026, 12:22PM:** both replies below, as drafted (user OK'd). New posts after this time are new.

---

## 1. ziva002, 14 Dec 2026, 5:54PM (reply in their own thread) — REPLIED

**Type:** feature requests, plus one bug report (out-of-bounds warps). Friendly, "no pressure".

**What they ask for:**

| # | Idea | Kind | What G-Core has today |
|---|------|------|-----------------------|
| 1 | Fishing "gain and drain": slider for how fast the catch bar fills and empties, for manual fishers | feature | Has Catch bar size, Fish speed, Auto-reel, Instant catch. No fill/drain rate. |
| 2 | Fishing quality scaling: quality odds not 100%, better rods give better odds; maybe auto bait and tackle | feature | Not found |
| 3 | Trellis crops planted in a line with one click (seed burst is only square grids) | feature | No line shape |
| 4 | More hover tooltips: wild trees, fruit trees, tea and other bush crops, farm-grown forage (not wild berry bushes) | feature | Info hover exists for crops, machines, bundles and so on |
| 5 | Reminders for The Queen of Sauce and the Traveling Cart | feature | Not found |
| 6 | Harvest/sell prices in the tooltip, in one box, without overlapping other mods' price lines | feature (they say "maybe") | Check InfoHover |
| 7 | **Some teleport points drop you out of bounds, needing no-clip to escape** | **bug** | Which points isn't stated |
| 8 | Edit an existing waypoint instead of making a new one | feature | Waypoints can be saved, not edited |
| 9 | Instant growth for bushes (tea bushes, bush crops) and Cornucopia planters; Wildflour likely similar | feature | Works on fruit trees and wild trees today |
| 10 | Auto gates and auto animal doors | feature | Not found |
| 11 | Tools don't use energy when hitting nothing or watering an already-watered tile | feature (they say "maybe") | Not found |

Also: "Good to know that NPC teleportation is on the way". The NPC search is built and deployed locally, not released yet.

**Draft reply:**

> Thanks again, these are great! Here's where they stand:
>
> - **Out-of-bounds warps:** that's a bug, I'll fix it. If you remember which places dropped you outside the map, tell me and I'll check those first.
> - **Editable waypoints:** yes, I'll add an edit option so you can move or rename one instead of making a new one.
> - **Trellis line-planting:** good catch, I'll add a line shape to seed burst.
> - **Instant growth for bushes and planters:** I'll add tea bushes, bush crops and garden pots/planters, and check the Cornucopia and Wildflour ones.
> - **Queen of Sauce and Traveling Cart reminders:** easy, I'll add them.
> - **Auto gates and animal doors:** on the list.
> - **No energy for missed swings / watering wet soil:** on the list as an option.
> - **Fishing gain and drain, and rod-based quality:** I like these for people who fish by hand, I'll look at them together.
> - **More tooltips and harvest prices:** I'll look at trees and bushes first, and keep the price line in one box so it doesn't clash with other mods.
>
> The NPC search is already done and will be in the next update. Keep them coming!

*(Trim the list to what you actually want to promise before posting.)*

---

## 2. BansheePanda, 15 Dec 2026, 1:32AM (new top-level post) — REPLIED

**Type:** question / praise. Asks what font the section header images use ("It's really cute").

**Answer:** Pixelify Sans, a free Google Font (Open Font License). Set in `tools/nexus_banners.html`.

**Draft reply:**

> Thank you! It's Pixelify Sans, a free font on Google Fonts: https://fonts.google.com/specimen/Pixelify+Sans . The headers use the bold weight with a small orange drop shadow.

---

## 3. ziva002, 15 Dec 2026, 2:45PM (in their thread) — REPLIED 15 Dec, ~2:55PM

**Type:** bug details, plus 2 new feature requests. Praise.

- **Out-of-bounds warps they found** (SVE and Stardew Aquarium): Andy's House, Aquarium Pufferchick Room, Atlantis, Crimson Badlands, Stardew Aquarium Sewer, Stardew Aquarium Swamp, Stardew Valley Museum & Library. They'd still like editable warp coordinates.
- **Sell prices:** "nice-to-have", not urgent (already built).
- **New:** separate Instant growth toggles by type (crops / trees / tea bushes, bush crops and planters).
- **New:** chance-based quality for fruit trees.

All of this was forwarded to gcore-fixes, with a request for a test checklist for the user.

**Posted reply (user asked for "everything is built, we're testing"):** the earlier list is all built and in testing, their locations will be used to check the warp fix, and the two new ideas are "added to the list".

## Also seen, no reply needed
- Bajaman123, 14 Dec 2026, 11:12AM: "Thank you so much :)" (thanks for the any-season reply).
- K4rthus, 15 Dec 2026, 2:49PM: the user's own Player Handbook announcement.

---

# 16 Dec 2026: 1.6.0 release round (user approved replying to every post)

New since last check:
- **Zileac, 15 Dec 2026, 11:31PM (new post, Spanish):** loves the mod; noticed no version works on Android; asks if an Android version is planned. Type: question. Unanswered.
- **UltraLeonix, 16 Dec 2026, 10:51AM (new post):** hopes summon villager gets a search function; likes the mod. The user already replied at 11:36AM ("Bro you are in for a treat…"). Type: feature request (already built: Find villager).

Drafts below were POSTED on 16 Dec 2026 after 1.6.0 went live (main file 1.6.0, optional file now Player Handbook (PDF) 1.6.0):
- ziva002 thread: comment-181869300
- BansheePanda thread: comment-181869285
- Bajaman123 thread: comment-181869267
- UltraLeonix thread: comment-181869192
- Zileac thread: comment-181869168
- Own handbook sticky (comment-181797462) has no Reply button, so it was EDITED instead: retitled "1.6.0 edition", 80 pages, single PDF, list of 1.6.0 additions, and a "Heads up: brand new tool, feedback welcome" note.

Original drafts:

**ziva002 thread:**
> 1.6.0 is out! Everything from your lists is in, including the two you added last time: separate Grow switches for crops, fruit trees and bushes/planters (Farm > Growth), and fruit tree quality (Farm > Fruit trees & cave). For the warp spots, teleports now check the arrival tile on modded maps, and there's a new Use my spot button (Teleport > Locations) so you can set your own arrival point for any place. There's also a Player Handbook PDF in Optional files that explains every option. It's a brand new tool, so if anything acts up, tell me. Thanks again, a big part of this update is your ideas!

**BansheePanda thread:**
> Also, 1.6.0 is out now, and the section headers got a few new friends. There's a Player Handbook PDF in the Optional files too, if you want to see every option explained.

**Bajaman123 thread:**
> Quick update: 1.6.0 is out, and Plant in any season is still there (Farm tab). There's also a Player Handbook PDF in the Optional files that explains every option. It's a brand new tool, so if anything acts up, let me know!

**UltraLeonix thread:**
> And it's here: 1.6.0 adds Find villager on the Villagers tab. Type part of a name (modded villagers too), then Enter to go to them or Shift+Enter to summon them. Tab jumps to the next match. Everything else is explained in the Player Handbook PDF in the Optional files. It's a brand new tool, so if something acts up, let me know!

**Zileac thread (Spanish, with English below):**
> ¡Gracias, me alegra mucho que te guste! G-Core es un mod de SMAPI para PC (Windows, Mac y Linux). Por ahora no lo he probado en Android y no hay una versión para Android planeada, porque el menú está hecho para ratón y teclado. Si en el futuro SMAPI para Android funciona bien con él, lo avisaré aquí. En la sección Optional files hay un Player Handbook en PDF que explica cada opción.
> (English: Thanks! G-Core is a SMAPI mod for PC. I haven't tested it on Android and there's no Android version planned for now, since the menu is built for mouse and keyboard. If SMAPI for Android ever runs it well, I'll post it here. There's a Player Handbook PDF in the Optional files.)

**Own handbook post (comment-181797462), add a reply:**
> Updated for 1.6.0: the handbook in Optional files is now a single PDF covering every new tab and option.

Tags added 16 Dec: Overhaul, Visual Effects/Particles, Water, Weather, Foliage (Plants), Camera, NPC Behaviours (AI). (Already had: Gameplay, Quality of Life, Cheating, User Interface, Utilities for Players, SMAPI, Version 1.6 Compatible, English, AI Assisted, AI Media.)

# 17 Dec 2026: post-1.6.0 feedback round (user: send to gcore-fixes, then upload the fix update and reply)

- **ziva002, 16 Dec 6:52PM (comment-181871493):** praise for 1.6.0 (expansion configs, QoL). Type: praise. Reply with the fix update.
- **ziva002, 17 Dec 10:24AM (comment-181913559):** map fade set to Fast or Very Fast turns the screen black; game not stuck, no SMAPI errors. Type: bug.
- **ravenlovespasta, 17 Dec 8:33AM (comment-181909887):** drag-and-drop to reorder Favourites (e.g. starred Beach before own farm, has to un-star/re-star). Type: feature.
- **Bajaman123, 16 Dec 10:52PM (comment-181883886):** Auto pet & collect (Animals tab) also harvests some crops; plays SVE Frontier Farm, wants crops/trees on one map and animal produce on the other. Ideas: Silo capacity option; auto pet separate from auto collect; auto feed animals. Minor bug: Calendar and Board side buttons sometimes overlap the vanilla menu, especially with the in-game mod settings open. Type: bug + features.

Status: DONE 17 Dec. 1.6.1 uploaded as the main file (1.6.0 archived, mod version 1.6.1, 8-line changelog). Replies posted: ziva002 comment-181941723 (fade fix + thanks), ravenlovespasta comment-181941747 (favourites drag), Bajaman123 comment-181941765 (all 6 items with menu paths). Not tested in game by gcore-fixes: Auto feed, Silo capacity, animal chest routing (no animals on the test save), GMCM page beside the menu, multiplayer.

- 17 Dec: new description saved on Nexus after push 6adc672 (from docs/nexus/description.bbcode, plus a "New in 1.6.1" line, handbook 80 pages, updated Animals line). All 76 GitHub Pages images load on the live page.
- 17 Dec: the 1.6.1 changelog had not saved during the upload (script-set text). Re-added via Files > 1.6.1 > More actions > Add changelog, typed in. Changelogs tab now shows 1.6.1 and 1.6.0.

## 17 Dec Onionlings teaser
- POSTED with user OK: new comment 181949907 on the Posts tab ("Sneak peek ... meet the Onionlings!"), with the looping GIF.
- GIF added to the mod's image gallery (staticdelivery .../56699-1797540710-2000064161.gif), no title, last in the gallery.
- Name: Gnions renamed to "Onionlings" at the user's request; gcore-fixes has done the rename in the mod (not committed or released yet).

## 18 Dec check (summary sent to gcore-fixes)
- ravenlovespasta, 18 Dec 4:42AM, comment 181963056: thanks; FEATURE: artisan preview in item hover tooltip (Keg/Jar/Dehydrator output + sell price, like UI Info Suite 2 Alternative). Not replied yet; draft on request.
- Bugs tab: 0. No Onionlings comments from players. No separate Onionlings mod page (none of ours, 0 Nexus search results).
- DRAFT reply to 181963056 sent to coordinator for user OK (not posted): thanks; artisan preview coming in next update (opt-in, stays out of the way with UI Info Suite 2); points to the Player Handbook (PDF) in Optional files.

## 18 Dec G-Core 1.7.0 upload
- Uploaded with user OK: release/StardewGCore 1.7.0.zip as update of the main file; 1.6.1 archived; mod version 1.7.0.
- Changelog (14 lines) added via More actions > Add changelog; menu now shows Edit changelog. Public Files tab shows Version 1.7.0.
- Onionlings standalone told: minimum G-Core for its warning is 1.7.0.
