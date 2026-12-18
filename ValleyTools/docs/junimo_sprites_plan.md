# Junimo crew: sprite plan

The crew (`Features/JunimosCrew.cs` and its sibling files) draws everything from the game's own `Characters/Junimo` sheet. That sheet only has walking, standing and cheering, so every job (chopping, mining, watering, fishing) is shown as a small hop. This plan lists the new frames we need.

## What the crew does today

| Job (code `JobKind`) | Tool | Needs |
|---|---|---|
| Tree, Twig, wood stump or log (Clump) | Axe | Overhead swing |
| Stone, boulder (Clump) | Pickaxe | Overhead swing |
| Till (planner) | Hoe | Overhead swing |
| Weeds, Grass | Scythe | Side sweep |
| Water | Watering can | Pour |
| Harvest, Forage, Onion, Debris, CrabPot | Hands | Bend and pick up |
| Sprinkle, Pave, Hut (planner) | Hands | Bend and set down |
| Fishing (`FishStep`) | Rod | Cast, wait, reel |
| Carrying a catch or item | Hands | Walk with arms up |
| Fighting | Sword | Not in the crew yet; only if we add it |

## What the game's sheet already gives us (8 columns, 16×16 frames)

| Frames | Pose |
|---|---|
| 0–7 | Walk, facing down |
| 8–11 | Stand, facing down |
| 12–15 | Arms up, eyes closed (cheer), facing down |
| 16–23 | Walk, facing sideways (flipped for left) |
| 24–27 | Squash, sideways |
| 28–31 | One arm raised, sideways |
| 32–39 | Walk, facing up |
| 40–43 | Squash, facing up |
| 44–47 | Arms up, facing down |

## How the new frames work

- **The body is drawn in grey and tinted in code.** That's how the crew gets its colours (Leaf, Sky, Rainbow and so on). New body frames must use the same greys as the game's sheet, or the tint will look wrong:
  - outline `#373751`
  - shade `#868699`
  - body `#C4CECE`
  - highlight `#FFFFFF`
  - cheeks `#D8A4A5`
- **Tools are not painted into the body.** The code draws the game's own tool icon (axe, pickaxe, hoe, scythe, can, rod) in the Junimo's hands, rotated to match the pose. This gives us three things for free:
  - The tool shows the player's tier (copper, steel, gold, iridium).
  - The tool keeps its real colour instead of being tinted.
  - We only need body poses, not one sheet per tool.
- **Directions:** each pose is drawn facing down, sideways and up. Left is the sideways frame flipped.
- **Size:** 16×16 per frame, with the feet on the bottom row. The pivot is (8, 15), the same as the walk frames.

## New frames to draw (one new sheet, `assets/junimo_work.png`, 8 columns)

Each pose is drawn three times: facing down, sideways and up.

| Pose | Frames per direction | All directions | Used by |
|---|---|---|---|
| Overhead swing: wind-up, strike, follow-through | 3 | 9 | Axe, pickaxe, hoe |
| Side sweep: left, right | 2 | 6 | Scythe |
| Pour: hold, tilt | 2 | 6 | Watering can |
| Bend: crouch, lift | 2 | 6 | Pick up, set down, crab pot |
| Fishing: rod back, rod forward, wait, reel ×2 | 5 | 15 | Fishing |
| Carry-walk: arms up, 4-step bounce | 4 | 12 | Carrying a catch or item |

**Total: 54 frames**, on an 8-column grid (128×112 pixels, 7 rows).

**If we add fighting later**, there are 12 more frames:
- Sword slash, 3 frames for each direction.
- Hurt, 1 frame for each direction.

## Status: drawn (first pass)

- **Sheet:** `assets/junimo_work.png`, 54 frames, 128×112, grey only.
- **Frame map:** `assets/junimo_work.json`. For each pose and direction it gives:
  - the frame numbers;
  - the hand pixel where the code puts the tool;
  - whether the tool goes behind the body.
- **How they were made:** `docs/junimo_sprites/build_junimo_work.py` builds the frames from the game's own Junimo frames. It takes the body, removes the arms, draws new arms, and adds a squash or lean where the pose needs one. Run it again to rebuild after a change.
- **Previews:**
  - `docs/junimo_sprites/junimo_work_preview.png`: every pose, tinted green, with the hand point marked (red = tool in front, blue = tool behind).
  - `docs/junimo_sprites/mock_swing.png`: the swing poses holding the game's axe, pickaxe and hoe at 60% size.
- **Not done yet:**
  - The mod doesn't use the sheet yet.
  - Tool angles for the sweep, pour and fishing poses still need setting in code.
  - Fighting frames are not drawn.

## Fixes that come after the sprites

**Too strong**
- Several things make the crew too strong today:
  - It needs no energy.
  - Up to 10 Junimos can work at once.
  - It can work the whole location.
  - With "Crew uses my tool cheats" on, it borrows the player's cheats.
  - A Junimo hits about every 0.65 s at the default speed.
- We'll pick the balance changes after the sprites are in.

**No pathfinding**
- Junimos walk in a straight line over fences, buildings and crops.
- They also hop over water, and teleport when a job is more than 16 tiles away.
- They need a tile path (A*) around anything a player can't walk through, with the teleport kept only as a fallback when no path exists.
