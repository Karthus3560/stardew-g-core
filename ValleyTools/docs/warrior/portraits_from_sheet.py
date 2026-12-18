"""Cuts the ChatGPT portrait sheet (2x2, green background) into Stardew's 64x64 portraits.
   python -I -B portraits_from_sheet.py sheet.png ../../assets/warrior/portraits.png [pixel size] [x shift] [y shift]"""
import sys
import numpy as np
from PIL import Image

im = np.asarray(Image.open(sys.argv[1]).convert('RGB')).astype(int)
half = im.shape[0] // 2
PITCH = float(sys.argv[3]) if len(sys.argv) > 3 else 9
SX, SY = (float(v) for v in (sys.argv[4:6] if len(sys.argv) > 5 else (3, 0)))


def common(px):
    """The most common colour of a block, so edges stay hard."""
    keys, n = np.unique(px // 24, axis=0, return_counts=True)
    near = (np.abs(px // 24 - keys[n.argmax()]).max(1) <= 1)
    return np.median(px[near], axis=0).astype(int)


def portrait(cell):
    bg = (cell[..., 1] > 130) & (cell[..., 1] - cell[..., 0] > 60) & (cell[..., 1] - cell[..., 2] > 60)
    ys, xs = np.where((~bg).sum(1) > 6)[0], np.where((~bg).sum(0) > 6)[0]
    h, w = round((ys[-1] + 1 - ys[0]) / PITCH), round((xs[-1] + 1 - xs[0]) / PITCH)
    out = np.zeros((h, w, 4), np.uint8)
    for j in range(h):
        for i in range(w):
            y, x = max(0, ys[0] + SY + j * PITCH), max(0, xs[0] + SX + i * PITCH)
            box = (slice(round(y), round(y + PITCH)), slice(round(x), round(x + PITCH)))
            if bg[box].mean() < .5:
                out[j, i] = [*common(cell[box][~bg[box]]), 255]
    return out


faces = [portrait(im[y * half:(y + 1) * half, x * half:(x + 1) * half]) for y in (0, 1) for x in (0, 1)]
print([f.shape for f in faces])
sheet = Image.new('RGBA', (256, 64))
for k, f in enumerate(faces):
    h, w = f.shape[:2]
    sheet.paste(Image.fromarray(f), (k * 64 + (min(6, 64 - w) if w > 52 else (64 - w) // 2), 64 - h))
sheet.save(sys.argv[2])
