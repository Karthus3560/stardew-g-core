"""Turns the downloaded monster packs into Fear and Hunger sheets.
  Gore Crawler: 640x640 frames drawn at 10x -> one 64x64 strip:
      idle, speak1, speak2, atk1, atk2, atk3, damage1, damage2 (faces left)
  Rat: 32x32 strips -> a shadow-tinted sheet, rows idle/run/attack/death (6 frames, faces right)

python tools/fh_packs.py <gore folder> <rat folder>
"""
import sys
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / 'FearAndHunger' / 'assets'


def gore(folder):
    names = ['Idile1', 'Speak1', 'Speak2', 'ATK1', 'ATK2', 'ATK3', 'Damage1', 'Damage2']
    strip = Image.new('RGBA', (64 * len(names), 64), (0, 0, 0, 0))
    for i, n in enumerate(names):
        big = Image.open(Path(folder) / f'{n}.png').convert('RGBA')
        # it's 64x64 art blown up 10x: sample the middle of each 10x10 block
        small = Image.new('RGBA', (64, 64))
        bp, sp = big.load(), small.load()
        for y in range(64):
            for x in range(64):
                sp[x, y] = bp[x * 10 + 5, y * 10 + 5]
        strip.paste(small, (i * 64, 0))
    strip.save(OUT / 'gore_crawler.png')


def shadow_tint(im):
    """Recolour to the shadows' purple-black, keep the light and dark, make the eyes glow red."""
    im = im.convert('RGBA')
    p = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = p[x, y]
            if a == 0:
                continue
            if r > 170 and g < 140 and b < 170:          # the pink eye
                p[x, y] = (255, 64, 56, a)
                continue
            lum = (r * 0.3 + g * 0.59 + b * 0.11) / 255
            if lum > 0.8:                                # white muzzle / tail tip -> pale grey-violet
                p[x, y] = (120, 104, 140, a)
                continue
            k = 0.25 + lum * 0.9
            p[x, y] = (int(34 * k * 1.6), int(22 * k * 1.6), int(50 * k * 1.6), a)
    return im


def rat(folder):
    rows = ['rat-idle-outline', 'rat-run-outline', 'rat-attack-outline', 'rat-death-outline']
    sheet = Image.new('RGBA', (192, 32 * len(rows)), (0, 0, 0, 0))
    for i, n in enumerate(rows):
        sheet.paste(shadow_tint(Image.open(Path(folder) / f'{n}.png')), (0, i * 32))
    sheet.save(OUT / 'shadow_rat.png')


if __name__ == '__main__':
    gore(sys.argv[1])
    rat(sys.argv[2])
    print('wrote gore_crawler.png and shadow_rat.png')
