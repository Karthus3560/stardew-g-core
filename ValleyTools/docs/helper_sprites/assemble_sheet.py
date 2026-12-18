"""Assemble the cleaned direction sheets into one helper sheet plus a JSON frame map.

    python assemble_sheet.py DOWN_FRAMES SIDE_FRAMES UP_FRAMES OUT_PNG OUT_JSON PREVIEW

Each input is a *_frames.png from clean_ai_sheet.py: 24 frames of 40x40, in the order the
requests asked for (see POSES). Output: 8 columns x 9 rows (down, side, up blocks of 3 rows).
Side frames face right; the game flips them for left.
"""
import json, sys
from PIL import Image, ImageDraw

CELL = 40
POSES = [  # (name, frame count) in request order, 24 frames per direction
    ("idle", 2), ("walk", 4), ("swing", 3), ("sweep", 2), ("pour", 2), ("bend", 2), ("hold", 1),
    ("fish", 4), ("carry", 4),
]
assert sum(n for _, n in POSES) == 24


def frames(path):
    im = Image.open(path).convert("RGBA")
    cols = im.width // CELL
    out = [im.crop((i % cols * CELL, i // cols * CELL, i % cols * CELL + CELL, i // cols * CELL + CELL))
           for i in range(cols * (im.height // CELL))]
    out = [f for f in out if f.getbbox()]
    if len(out) != 24:
        raise SystemExit(f"{path}: expected 24 frames, found {len(out)}")
    return out


def main():
    down, side, up, out_png, out_json, preview = sys.argv[1:7]
    dirs = [("down", frames(down)), ("side", frames(side)), ("up", frames(up))]
    sheet = Image.new("RGBA", (8 * CELL, 9 * CELL))
    meta = {"cell": CELL, "columns": 8, "scale": 1.5, "feet": [20, 38],
            "note": "side frames face right; flip for left", "poses": {}}
    for d, (dname, fr) in enumerate(dirs):
        for i, f in enumerate(fr):
            n = d * 24 + i
            sheet.paste(f, (n % 8 * CELL, n // 8 * CELL))
        k = 0
        for name, count in POSES:
            meta["poses"].setdefault(name, {})[dname] = list(range(d * 24 + k, d * 24 + k + count))
            k += count
    # Gemini drew the side "idle" frames facing the viewer: stand on the calmest side walk frames instead
    walk = meta["poses"]["walk"]["side"]
    meta["poses"]["idle"]["side"] = [walk[0], walk[2]]
    sheet.save(out_png)
    with open(out_json, "w", encoding="utf-8", newline="\n") as fh:
        json.dump(meta, fh, indent=1)

    # labelled preview on grass, 4x
    K = 4
    lab = 70
    pv = Image.new("RGBA", (lab + 8 * CELL * K, 9 * CELL * K), (88, 130, 72, 255))
    big = sheet.resize((sheet.width * K, sheet.height * K), Image.NEAREST)
    pv.alpha_composite(big, (lab, 0))
    dr = ImageDraw.Draw(pv)
    for d, (dname, _) in enumerate(dirs):
        dr.text((6, d * 3 * CELL * K + 8), dname.upper(), fill="white")
        k = 0
        for name, count in POSES:
            n = d * 24 + k
            x, y = lab + n % 8 * CELL * K, n // 8 * CELL * K
            dr.text((x + 4, y + 2), name if k == 0 or POSES[[p for p, _ in POSES].index(name)][0] else name, fill=(255, 255, 210))
            k += count
    pv.save(preview)
    print("sheet", sheet.size, "->", out_png)


if __name__ == "__main__":
    main()
