# G-Core helper character (replacing the Junimo crew look)

The G-Core menu icons for the crew (`assets/junimospeed.png`, `junimofish.png`, `junimowater.png`, `crewarea.png` and others) already show our own character, not the game's Junimo:
- a leafy green hood with a scalloped edge and a two-leaf sprout on top;
- a cream face with happy closed eyes, an open smile and pink cheeks;
- round cream hands and feet;
- a dark red-brown outline.

These files recreate that character as an in-game sprite.

## Claude's version (this folder)

- **Frame size:** 24×24, drawn in game at 2×. That makes it 48 px on screen, the same size as the crew today, with more detail than the 16×16 Junimo.
- **How it's made:** `sprout_gen.py` builds every frame from shapes, so all poses stay on model:
  - an egg-shaped hood with a scalloped edge;
  - a face patch;
  - two leaves;
  - hands and feet.
- **Frames so far (12):**
  - front ×2 (bob)
  - cheer
  - back
  - run ×4 (side)
  - fishing: cast back, cast forward, wait, reel
- **Files:**
  - `sprout_gen_preview.png`: the frames at 7× next to the three icons.
  - `sprout_ingame.png`: the frames at real game size, next to the game's Junimo.
  - `sprout_sheet.png`: the raw sheet.
- **Colours are fixed, not tinted.** The crew's colour setting would have to change: either a hue shift, or "Leaf" only.
- **Not done yet:**
  - the work poses (swing, sweep, pour, bend, carry);
  - an up-facing walk;
  - wiring it into the mod.

## Prompt for ChatGPT and Google (Gemini), for the comparison

Attach `assets/junimospeed.png` and `assets/junimofish.png` as references, then send:

> Use the attached two images as the character reference: a small round forest spirit wearing a leafy green hood with a scalloped edge and a two-leaf sprout on top, a cream face with happy closed eyes (^ ^), a small open smile and pink cheeks, round cream hands and feet, and a dark red-brown outline.
>
> Make a pixel-art sprite sheet of this exact character for a Stardew Valley-style farming game. Rules: each frame is exactly 24×24 pixels on a grid of 8 columns, transparent background, no anti-aliasing, no blur, no drop shadow, limited palette (about 12 colours) matching the reference. Same size and proportions in every frame, feet on the bottom pixel row.
>
> Rows: (1) standing facing the viewer, 2 frames of a small bob; (2) facing away from the viewer; (3) running to the right, 4 frames; (4) fishing facing right, holding a short rod with both hands: rod back, rod forward, waiting, reeling; (5) cheering with both arms up.
>
> Output the sheet at 8× scale (192×192 pixels per frame) so the pixels are crisp.

Image models usually break the grid or blur the pixels. Their sheets need a clean-up pass before they can go in the game: shrink by 8×, snap to the palette, then line the frames up on the grid. Compare them on the character's look, not on the grid.

## Chosen: Claude's version, drawn only by code (2026-12-17)

The user picked the code-drawn look over ChatGPT, Gemini and Google Flow because it feels most natural to the game, and asked for more detail and for the helpers to have their own tools. `sprout2.py` is that version. No AI images are used in it.

```
python sprout2.py ../../assets/sprites/onionlings.png ../../assets/sprites/onionlings.json sprout2_preview.png
```

- **Sheet:** `assets/sprites/onionlings.png`, 427 different frames in 20 columns of 48x40 cells, feet at (24, 38), drawn at 2x. Side frames face right; flip them for left.
- **Frame map:** `assets/sprites/onionlings.json` lists the frame number and time (ms) for each pose and direction. Fishing frames also give the rod tip, where the mod draws the line and bobber.
- **Work poses (three directions):** key poses with drawn in-between frames: idle 16, walk 12, carry 12, chop, mine and till 10 each, cut 5, water 8, pick up 6, sow 5, and five fishing clips (back, cast, wait, bite, reel).
- **Expressions (facing you):** cheer, wave, laugh, love, surprise, puzzled, sleep, yawn, dance, sneeze, sad, proud, shiver, look, phew, sit. `Features/JunimosMoods.cs` decides when they play.
- **Hit frames:** `hits` in the frame map names the frame where a tool lands. The mod times the swing so that frame shows when the hit really happens.
- **Tools, painted into the frames:** stone axe, pickaxe and hoe tied with a vine, sickle, acorn watering can, twig rod. The script also writes a sheet with empty hands (kept here as `clean/claude_empty_hands.png`).
- **Colour setting:** only the six greens in the JSON's `palette.green` should change.
- **Compare page:** `python build_compare_page.py compare.html clean/flow_frames.png` (the published page shows the first, shorter version of this sheet; the script expects that older frame map)

**Still to do:** wire the sheet into the crew code, rename the helpers, then balance and pathfinding (see `../junimo_sprites_plan.md`).

## Earlier pick, not used: Gemini

`compare_three.png` shows the three tries side by side:
- **Claude** (drawn from shapes in code): clean, but the plainest.
- **ChatGPT:** a true 24×24 grid, but jagged and messy.
- **Gemini:** the cutest and closest to the icons. Its output is a blurry JPEG, so it goes through `clean_ai_sheet.py`.

**Final sheet:** `clean/gemini_sheet.png` (320×360), with the frame map in `clean/gemini_sheet.json`.
- **Layout:** 8 columns of 40×40 cells. There are three blocks of 3 rows each: facing you (`down`), facing right (`side`, flip it for left), and facing away (`up`).
- **Poses:** each direction has the same 24 frames:

  | Pose | Frames |
  |---|---|
  | idle | 2 |
  | walk | 4 |
  | swing (wind-up, strike, follow-through) | 3 |
  | sweep | 2 |
  | pour | 2 |
  | bend (crouch, lift) | 2 |
  | hold | 1 |
  | fish (cast back, cast forward, wait, reel) | 4 |
  | carry | 4 |
- **Character size:** about 33 px tall with the feet on row 38. At 1.5× it's about 50 px on screen, the crew's size today.
- **Hands are empty:** the code draws the game's own tools and rod in them.
- **Side idle:** Gemini drew those frames facing you, so the frame map uses two side walk frames for idle.

**How it was made:**
1. In one Gemini chat (to keep the character consistent), the three icons were attached as references. Gemini was then asked for one sheet per direction with the same 24 poses in the same order.
2. Each sheet was cleaned:
   ```
   python clean_ai_sheet.py ai/gemini_front.jpeg clean front --palette palette.png
   ```
   The cleaner:
   - finds the 4.5 px art grid;
   - snaps every colour to the shared `palette.png`;
   - removes the background and the JPEG halo;
   - cuts out each figure and lines it up on a 40×40 cell.

   It refuses to upscale. When a sheet comes out too small, it warns, and that sheet gets re-asked. The first side sheet was redone for this reason.
3. The cleaned sheets are combined with:
   ```
   python assemble_sheet.py clean/front_frames.png clean/side_frames.png clean/back_frames.png <png> <json> <preview>
   ```
4. To check the animation, run `python anim_preview.py <png> <json> helper_anim.gif 3`.

**Raw downloads:** `ai/` holds ChatGPT's 8× sheet and Gemini's JPEGs. `gemini_side.jpeg` is the smaller first side sheet; it was replaced by `gemini_side2.jpeg`.
