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
