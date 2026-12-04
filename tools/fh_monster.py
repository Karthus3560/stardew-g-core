"""Builds the Fear and Hunger monster sheets from the 'Monster1dollar' pack (128x128 frames, facing left).

One sheet per colour variant, 15 columns x 9 rows of 128x128:
  0 sit (lying flat, 12)   1 stand up (8)   2 idle (12)   3 walk (15)   4 walk back (15)
  5 attack (8)             6 jump (11)      7 hurt (6)    8 die (10)

python -I tools/fh_monster.py <Monster1dollar folder>
"""
import colorsys
import sys
from pathlib import Path
from PIL import Image

OUT = Path(__file__).resolve().parent.parent / 'FearAndHunger' / 'assets'
ROWS = [
    'IdleFloor/Outline/mowonstersit-Sheet.png',
    'Standing/Outline/MonsterStanding-Sheet.png',
    'IdleStanding/Outline/mowonster-Sheet.png',
    'Walk/Outline/F/mowonsterwalkF-Sheet.png',
    'Walk/Outline/B/mowonsterwalkB-Sheet.png',
    'Attack/Outline/mowonsterAttack-Sheet.png',
    'Jump/Outline/mowonsterjump-Sheet.png',
    'Hurt/v1/Outline/mowonsterHurt-Sheet.png',
    'Dead/Outline/mowonsterdead-Sheet.png',
]
F = 128


def is_bone(r, g, b):
    return r > 150 and g > 120 and abs(r - g) < 60


def is_flesh(r, g, b):
    return r > 30 and r > g * 2


def recolor(im, flesh, bone, outline=None):
    """flesh(l) -> rgb for the body ramp by lightness; bone(rgb) -> rgb for teeth."""
    im = im.copy()
    p = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = p[x, y]
            if a == 0:
                continue
            if is_bone(r, g, b):
                p[x, y] = (*bone(r, g, b), a)
            elif is_flesh(r, g, b):
                p[x, y] = (*flesh(r / 155.0), a)
            elif outline and r < 20 and g < 20 and b < 20:
                p[x, y] = (*outline, a)
    return im


def ramp(stops):
    def f(t):
        t = max(0.0, min(1.0, t))
        for (t0, c0), (t1, c1) in zip(stops, stops[1:]):
            if t <= t1:
                k = (t - t0) / (t1 - t0) if t1 > t0 else 0
                return tuple(int(c0[i] + (c1[i] - c0[i]) * k) for i in range(3))
        return stops[-1][1]
    return f


VARIANTS = {
    # the original, a little darker so it doesn't look cheerful in daylight
    'crimson': lambda im: recolor(im, ramp([(0, (30, 2, 10)), (0.55, (78, 12, 28)), (0.75, (104, 18, 38)), (1, (150, 26, 52))]),
                                  lambda r, g, b: (r, g, b)),
    # a shadow: violet-black body, the darkest parts (mouth, eye) burn red
    'shade': lambda im: recolor(im, ramp([(0, (210, 30, 30)), (0.3, (120, 10, 20)), (0.45, (16, 10, 26)), (0.75, (34, 24, 52)), (1, (58, 42, 84))]),
                                lambda r, g, b: (int(r * 0.75), int(g * 0.7), int(b * 0.8))),
    # pale brute: grey-green dead skin, black-red mouth, yellowed teeth
    'pale': lambda im: recolor(im, ramp([(0, (40, 6, 10)), (0.3, (70, 16, 18)), (0.5, (128, 132, 116)), (0.75, (170, 172, 152)), (1, (212, 210, 190))]),
                               lambda r, g, b: (min(255, r + 10), g, int(b * 0.6)), outline=(20, 16, 14)),
}


def main(root):
    root = Path(root)
    strips = [Image.open(root / r).convert('RGBA') for r in ROWS]
    sheet = Image.new('RGBA', (15 * F, len(ROWS) * F), (0, 0, 0, 0))
    for i, s in enumerate(strips):
        sheet.paste(s, (0, i * F))
    for name, fn in VARIANTS.items():
        fn(sheet).save(OUT / f'monster_{name}.png')
        print('wrote', f'monster_{name}.png')


if __name__ == '__main__':
    main(sys.argv[1])
