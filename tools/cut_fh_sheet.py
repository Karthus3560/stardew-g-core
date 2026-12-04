"""Cuts the Fear and Hunger 4x4 ChatGPT sheet (magenta background) into FearAndHunger/assets.
python tools/cut_fh_sheet.py <sheet.png>"""
import sys
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / 'FearAndHunger' / 'assets'
NAMES = ['bottle_empty', 'bottle_clean', 'bottle_dirty', 'hunger',
         'thirst', 'sanity', 'logo', 'test',
         'shadow_person', 'shadow_tall', 'shadow_crawler', 'shadow_peek',
         'shadow_child', 'sleep', 'well', 'wave']


def key(im):
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if r > 150 and b > 150 and g < 110:
                px[x, y] = (0, 0, 0, 0)
    return im


def square(im, size, resample=Image.LANCZOS):
    bbox = im.getbbox()
    im = im.crop(bbox)
    side = max(im.size)
    canvas = Image.new('RGBA', (side, side), (0, 0, 0, 0))
    canvas.paste(im, ((side - im.width) // 2, (side - im.height) // 2))
    return canvas.resize((size, size), resample)


def main(sheet):
    img = Image.open(sheet).convert('RGBA')
    cw, ch = img.width / 4, img.height / 4
    OUT.mkdir(parents=True, exist_ok=True)
    cells = {}
    for i, name in enumerate(NAMES):
        x, y = i % 4, i // 4
        m = 8
        cell = key(img.crop((int(x * cw) + m, int(y * ch) + m, int((x + 1) * cw) - m, int((y + 1) * ch) - m)))
        cells[name] = cell
        if name.startswith('shadow'):
            c = cell.crop(cell.getbbox())
            h = 96
            c.resize((max(1, round(c.width * h / c.height)), h), Image.LANCZOS).save(OUT / f'{name}.png')
        else:
            square(cell, 48).save(OUT / f'{name}.png')

    # 16x16 item sprites: empty, clean 3/3..1/3, dirty 3/3..1/3, laid out in one strip.
    empty = square(cells['bottle_empty'], 16, Image.BOX)
    clean = square(cells['bottle_clean'], 16, Image.BOX)
    dirty = square(cells['bottle_dirty'], 16, Image.BOX)
    def liquid(px, kind):
        r, g, b, a = px
        if a < 128:
            return False
        return (b > r + 40 and b > 120 and r < 120) if kind == 'clean' else (g > b + 15 and g >= r - 10)

    glass = (205, 200, 235, 255)

    def level(full, frac, kind):
        rows = [y for y in range(16) if sum(liquid(full.getpixel((x, y)), kind) for x in range(16)) >= 3]
        top, bottom = min(rows), max(rows)
        cut = bottom + 1 - round((bottom + 1 - top) * frac)
        im = full.copy()
        for y in range(0, cut):
            for x in range(16):
                if liquid(im.getpixel((x, y)), kind):
                    im.putpixel((x, y), glass)
        return im

    strip = [empty] + [level(clean, f, 'clean') for f in (1, 2 / 3, 1 / 3)] + [level(dirty, f, 'dirty') for f in (1, 2 / 3, 1 / 3)]
    sheet16 = Image.new('RGBA', (16 * len(strip), 16), (0, 0, 0, 0))
    for i, im in enumerate(strip):
        sheet16.paste(im, (i * 16, 0))
    sheet16.save(OUT / 'items.png')
    sheet16.resize((sheet16.width * 8, 128), Image.NEAREST).save(OUT.parent / '_items_preview.png')
    print('wrote', len(NAMES), 'icons + items.png to', OUT)


if __name__ == '__main__':
    main(sys.argv[1])
