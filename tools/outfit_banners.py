"""Outfit Perks Nexus images: section headers (tools/outfit_banners.html) and the cover/header (tools/outfit_cover.html),
rendered with headless Edge into docs/outfit-perks/nexus/.

python tools/outfit_banners.py
"""
import subprocess
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
EDGE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
OUT = ROOT / 'docs' / 'outfit-perks' / 'nexus'
HEADERS = ['about', 'how', 'sets', 'catalog', 'gcore', 'fear', 'install', 'compat', 'faq', 'credits']
HDR_H, PAD = 104, 6


def shot(url, w, h, path):
    subprocess.run([EDGE, '--headless=new', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1',
                    f'--window-size={w},{h}', '--virtual-time-budget=8000', f'--screenshot={path}', url], check=True, capture_output=True)
    return Image.open(path)


def key(im):
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if r > 200 and b > 200 and g < 90:
                px[x, y] = (0, 0, 0, 0)
            elif r > 150 and b > 150 and g < 150 and abs(r - b) < 60:
                px[x, y] = (91, 43, 10, 255)
    return im


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    tmp = OUT / '_tmp.png'
    img = shot((ROOT / 'tools' / 'outfit_banners.html').as_uri(), 1000, HDR_H * len(HEADERS), tmp).convert('RGBA')
    for i, name in enumerate(HEADERS):
        y = i * HDR_H
        key(img.crop((0, y + PAD, 1000, y + HDR_H - PAD))).save(OUT / f'h_{name}.png', optimize=True)
    cover = (ROOT / 'tools' / 'outfit_cover.html').as_uri()
    # the main picture (16:9) and the page header (1300x372)
    shot(cover + '?w=1600&h=900&k=1.25&top=70', 1600, 900, tmp).convert('RGB').crop((0, 0, 1600, 900)).save(OUT / 'cover_1600x900.png', optimize=True)
    shot(cover + '?w=1300&h=372&k=0.78&top=36&notags=1', 1300, 372, tmp).convert('RGB').crop((0, 0, 1300, 372)).save(OUT / 'header_1300x372.png', optimize=True)
    tmp.unlink()
    print('wrote', len(HEADERS) + 2, 'images to', OUT)


if __name__ == '__main__':
    main()
