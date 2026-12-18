"""Animated GIF of the helper sheet: each pose/direction loops side by side on grass.

    python anim_preview.py SHEET JSON OUT_GIF [scale]
"""
import json, sys
from PIL import Image, ImageDraw

sheet_path, meta_path, out = sys.argv[1:4]
K = int(sys.argv[4]) if len(sys.argv) > 4 else 3
sheet = Image.open(sheet_path).convert("RGBA")
meta = json.load(open(meta_path, encoding="utf-8"))
C = meta["cell"]

def frame(i):
    return sheet.crop((i % 8 * C, i // 8 * C, i % 8 * C + C, i // 8 * C + C))

SHOW = [("walk", "down"), ("walk", "side"), ("walk", "up"), ("swing", "side"), ("swing", "down"),
        ("carry", "down"), ("carry", "side"), ("fish", "side"), ("sweep", "side"), ("bend", "down"), ("idle", "down")]
cell = C * K + 10
W, H = len(SHOW) * cell + 10, C * K + 30
TICKS = 24
gif = []
for t in range(TICKS):
    im = Image.new("RGBA", (W, H), (88, 130, 72, 255))
    d = ImageDraw.Draw(im)
    for n, (pose, dname) in enumerate(SHOW):
        idx = meta["poses"][pose][dname]
        speed = 2 if pose in ("walk", "carry") else 3
        f = frame(idx[(t // speed) % len(idx)]).resize((C * K, C * K), Image.NEAREST)
        im.alpha_composite(f, (10 + n * cell, 4))
        d.text((10 + n * cell, C * K + 10), f"{pose} {dname}", fill="white")
    gif.append(im.convert("P", palette=Image.Palette.ADAPTIVE))
gif[0].save(out, save_all=True, append_images=gif[1:], duration=110, loop=0, disposal=2)
print("gif", W, H, TICKS, "frames")
