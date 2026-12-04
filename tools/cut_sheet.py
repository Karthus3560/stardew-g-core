"""Cuts a 4x4 magenta-background icon sheet (made with ChatGPT) into 32x32 game icons.

python tools/cut_sheet.py tools/sheets/sheet1.png name1,name2,...   (4 or 16 names for a 2x2 or 4x4 sheet, '-' skips a cell)
"""
import sys
from pathlib import Path
from PIL import Image

OUT = Path(__file__).resolve().parent.parent / "ValleyTools" / "assets"
SIZE = 48
SMALL = 32


def is_bg(p):
    r, g, b = p[:3]
    return r > 150 and b > 150 and g < 110 and abs(r - b) < 90


def cut(sheet: Path, names, grid=4):
    img = Image.open(sheet).convert("RGBA")
    W, H = img.size
    cw, ch = W / grid, H / grid
    px = img.load()
    for y in range(H):
        for x in range(W):
            if is_bg(px[x, y]):
                px[x, y] = (0, 0, 0, 0)
    for i, name in enumerate(names):
        if name == "-":
            continue
        cx, cy = i % grid, i // grid
        cell = img.crop((int(cx * cw), int(cy * ch), int((cx + 1) * cw), int((cy + 1) * ch)))
        box = cell.getbbox()
        if not box:
            print("empty cell", i, name)
            continue
        cell = cell.crop(box)
        w, h = cell.size
        s = max(w, h)
        sq = Image.new("RGBA", (s, s))
        sq.paste(cell, ((s - w) // 2, (s - h) // 2))
        for size, suffix in ((SIZE, ""), (SMALL, "_s")):
            icon = sq.resize((size, size), Image.BOX)
            # harden alpha so edges stay crisp like game sprites
            a = icon.getchannel("A").point(lambda v: 255 if v >= 110 else 0)
            icon.putalpha(a)
            icon.save(OUT / f"{name}{suffix}.png")
    print("cut", sheet.name)


def preview(names, out):
    files = [OUT / f"{n}.png" for n in names if n != "-"]
    sheet = Image.new("RGBA", (len(files) * 72, 72), (222, 180, 120, 255))
    for i, f in enumerate(files):
        sheet.alpha_composite(Image.open(f).resize((64, 64), Image.NEAREST), (i * 72 + 4, 4))
    sheet.save(out)


if __name__ == "__main__":
    names = sys.argv[2].split(",")
    grid = int(len(names) ** 0.5)
    assert grid * grid == len(names), "give 4 or 16 names"
    cut(Path(sys.argv[1]), names, grid)
    preview(names, Path(sys.argv[1]).with_suffix(".preview.png"))
