"""Renders tools/nexus_banners.html with headless Edge and cuts it into docs/nexus/*.png
(magenta background becomes transparent).

python tools/nexus_banners.py
"""
import subprocess
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
EDGE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
HEADERS = ['about', 'features', 'junimos', 'hire', 'title', 'install', 'compat', 'translate', 'roadmap', 'faq', 'credits', 'new', 'howto', 'catalogue', 'gsquad']
TITLE_H, HDR_H, PAD = 340, 104, 6


def main():
    out = ROOT / 'docs' / 'nexus'
    out.mkdir(parents=True, exist_ok=True)
    shot = out / '_all.png'
    height = TITLE_H + HDR_H * len(HEADERS)
    subprocess.run([EDGE, '--headless=new', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1',
                    f'--window-size=1000,{height}', '--virtual-time-budget=8000', f'--screenshot={shot}',
                    (ROOT / 'tools' / 'nexus_banners.html').as_uri()], check=True, capture_output=True)
    img = Image.open(shot).convert('RGBA')

    def key(im):
        px = im.load()
        for y in range(im.height):
            for x in range(im.width):
                r, g, b, a = px[x, y]
                if r > 200 and b > 200 and g < 90:
                    px[x, y] = (0, 0, 0, 0)
                elif r > 150 and b > 150 and g < 150 and abs(r - b) < 60:   # anti-aliased pink fringe
                    px[x, y] = (91, 43, 10, 255)
        return im

    key(img.crop((0, 0, 1000, TITLE_H))).save(out / 'banner.png', optimize=True)
    for i, name in enumerate(HEADERS):
        y = TITLE_H + i * HDR_H
        key(img.crop((0, y + PAD, 1000, y + HDR_H - PAD))).save(out / f'h_{name}.png', optimize=True)
    shot.unlink()

    # Nexus page header: the title banner at 1300x372
    src = (ROOT / 'tools' / 'nexus_banners.html').read_text(encoding='utf-8')
    hdr = (src.replace('width: 1000px', 'width: 1300px').replace('#title { height: 340px', '#title { height: 372px')
              .replace('#title .card { position: absolute; left: 70px; right: 70px; top: 46px; height: 220px',
                       '#title .card { position: absolute; left: 150px; right: 150px; top: 56px; height: 230px'))
    tmp = ROOT / 'tools' / '_header.html'
    tmp.write_text(hdr, encoding='utf-8')
    hshot = out / '_hdr.png'
    subprocess.run([EDGE, '--headless=new', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1',
                    '--window-size=1300,372', '--virtual-time-budget=8000', f'--screenshot={hshot}', tmp.as_uri()],
                   check=True, capture_output=True)
    Image.open(hshot).convert('RGB').crop((0, 0, 1300, 372)).save(out / 'header_1300x372.png', optimize=True)
    hshot.unlink(); tmp.unlink()
    print('wrote', 1 + len(HEADERS), 'images to', out)


if __name__ == '__main__':
    main()
