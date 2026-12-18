# Sir Shallot, the warrior Onionling

For G-Core's Skull Cavern travel feature. Made 2026-12-19 by the Onionlings personality and sprite session. Everything except the portraits is drawn or synthesised by code. The portraits were redrawn with ChatGPT at the user's request (`portraits_sheet.png`, cut to size by `portraits_from_sheet.py`) and stands alone: it needs nothing from the Onionlings mod.

**Approved by the user on 2026-12-19**, after they were sent `preview.html` (animation, portraits, sounds, lines, spell cast and rune circle on one page). The sounds were made and checked by numbers only (length, loudness, pitch); the session that made them cannot hear.

## Who it is

- **Name:** Sir Shallot. A shallot is a small onion, and it sounds like a knight.
- **Look:** shallot-rose hood, a dented steel cap with the sprout poking through (one leaf torn short), an old scar over one eye, a leather belt, and a short sword with two notches in the blade.
- **Character:** a tiny veteran who has been down the cavern more times than it can count and thinks very highly of itself. Gruff, loud, quick to laugh at you, and secretly proud of anyone who fights their way down. It calls the player "big one". It teases, but never means it.

## Files

| File | What |
|---|---|
| `warrior.png`, `warrior.json` | 61 frames, 48x40 cells, 20 columns, scale 2, feet at (24,38). Same layout as `onionlings.json`; every pose is under `down`. Colours are final: do not recolour. |
| `portraits.png` | Four 64x64 portraits in a row: neutral, laughing, unimpressed, proud. Cut from `portraits_sheet.png`. |
| `magic.png` | The rune circle for the ground: nine 64x32 frames (appear 0-2, loop 3-6, fade 7-8), described under `magic` in `warrior.json`. Draw it behind the sprite with its centre at the feet point. |
| `sounds/*.ogg`, `sounds/sounds.json` | voice, blip, laugh, shing, cast, horn, drum, with what each is for and how often to play it. |
| `lines.json` | locked 9, weak 9, ready 9, depart 9, deep100 3, deep300 3. Plain text, no tokens. |
| `preview.gif`, `preview.html`, `review.png` | Every pose in turn on a dark brown backdrop; the listening page; the whole sheet at 3x. |
| `scripts/` | `warrior.py` (sheet, portraits, GIF), `warrior_sounds.py`, `preview_page.py`, and copies of the Onionlings generators they build on (`sprout2.py`, `personas.py`, `sounds.py`). |

## Poses

| Pose | Length | Use |
|---|---|---|
| `idle` | 1.9 s loop, 15 different frames | Standing guard: two breaths, the blade drifts, one blink. |
| `fidget1` | 1.4 s, once | Lowers the sword and polishes it. Play `shing` on the frame that lasts 420 ms (the glint). |
| `fidget2` | 1.7 s, once | Checks the edge, sees it glint, nods. |
| `notice` | 0.7 s, once | Perks up with a "!" when the player comes near. Play `voice`. |
| `talk` | 0.5 s loop | While its text shows, with `blip` syllables. |
| `laugh` | 0.8 s, once or twice | The friendly insults (`weak`). Play `laugh`. |
| `unimpressed` | 2.1 s, may loop | Arms crossed, sword planted beside it, foot tapping, a sigh (`locked`). |
| `salute` | 1.2 s, once | Sword raised, a small hop. A plain send-off without the spell. |
| `cast` | 1.3 s, once | The spell that sends the player down (`depart`): winds up, raises the blade, light gathers at its tip, then it bursts. `castHit` in the JSON (step 8, 765 ms in) is where the spell goes off: start the warp-totem animation there. Play `cast`. |
| `castHold` | 0.5 s loop | Holds the glowing blade up while the player spins. `cast` ends on its first two frames, so it joins without a jump. |

Suggested pairing: `locked` with `unimpressed` and the unimpressed portrait; `weak` with `laugh` and the laughing portrait; `ready` with `talk` and the neutral portrait; `deep100` and `deep300` with the proud portrait; `depart` with `cast`, then `castHold`, and the proud portrait.

Fidgets: one every 8 to 15 seconds while idle and nobody is talking to it.

## Sounds: the Junimo way

- No footsteps (it never walks) and nothing on a loop.
- `voice` and `laugh` share one timer: at most one every 400 ticks (about 7 s).
- `shing` at most once every 720 ticks (12 s), and only if the player is on screen.
- `blip`: 4 to 7 syllables per line, about 95 ms apart, each within 2 semitones of the file's pitch.
- `cast` only with the spell: a tiny, serious war cry ("hup... HYAAAH!") with a small ring. Its loudest moment is about 0.25 s in and the spell goes off 0.77 s into the pose, so start the sound about 0.5 s after the pose starts to land the cry on the burst.
- `horn` and `drum` are older, optional departure sounds.

## To build again

```
python scripts/warrior.py .
python scripts/warrior_sounds.py sounds
python scripts/preview_page.py .
```
