"""Turn an AI-made pixel-art sheet (blurry, upscaled, JPEG) into clean game frames.

    python clean_ai_sheet.py SHEET OUT_DIR NAME [--palette palette.png] [--make-palette]

1. Finds the art's pixel size and grid phase, then samples one value per art pixel (median of 3x3).
2. Snaps every pixel to one shared palette, so sheets from different requests match.
3. Drops the white background and the pale fringe the upscaler left around the outline.
4. Cuts each figure out (connected blobs, row by row, left to right) and centres it in a
   40x40 cell with its feet on the bottom rows, so frames line up for animation.
Writes NAME_frames.png (8 columns of 40x40) and NAME_frames_x6.png (preview on grass).
"""
import collections, sys
from PIL import Image

FRAME = 40
FEET_ROW = 38  # last body row inside the cell
TARGET_H = 33  # median figure height every sheet is scaled to


def pixel_step(img):
    """Most common spacing between colour edges, folded onto its base step."""
    w, h = img.size
    px = img.load()
    cnt = collections.Counter()
    for y in range(h // 8, h * 7 // 8, 5):
        last = None
        for x in range(1, w):
            a, b = px[x, y], px[x - 1, y]
            if sum(abs(i - j) for i, j in zip(a, b)) > 90:
                if last is not None and 2 <= x - last <= 40:
                    cnt[x - last] += 1
                last = x
    # candidate steps between 3 and 12; score = how many gaps are near a multiple of it
    best, score = 4.0, -1
    for s10 in range(30, 121):
        s = s10 / 10
        sc = sum(n for gap, n in cnt.items() if abs(gap / s - round(gap / s)) < 0.12 and round(gap / s) >= 1)
        sc -= sum(n for gap, n in cnt.items() if gap < s * 0.8)
        if sc > score:
            best, score = s, sc
    return best


def sample(img, step):
    w, h = img.size
    px = img.load()
    gw, gh = int(w / step), int(h / step)

    def at(x, y):
        return px[min(w - 1, max(0, int(x))), min(h - 1, max(0, int(y)))]

    best = None
    for ox in [i * step / 8 for i in range(8)]:
        for oy in [i * step / 8 for i in range(8)]:
            tot = 0
            for cy in range(0, gh, 4):
                for cx in range(0, gw, 4):
                    x0, y0 = ox + cx * step + step / 2, oy + cy * step + step / 2
                    ps = [at(x0 + dx, y0 + dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1)]
                    m = [sum(p[i] for p in ps) / 9 for i in range(3)]
                    tot += sum((p[i] - m[i]) ** 2 for p in ps for i in range(3))
            if best is None or tot < best[0]:
                best = (tot, ox, oy)
    _, ox, oy = best
    out = Image.new("RGB", (gw, gh))
    for y in range(gh):
        for x in range(gw):
            cx, cy = ox + (x + 0.5) * step, oy + (y + 0.5) * step
            ps = sorted((at(cx + dx, cy + dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1)), key=sum)
            out.putpixel((x, y), ps[4])
    return out


def is_bg(p):
    return p[0] > 228 and p[1] > 228 and p[2] > 220


def snap(img, palette):
    def near(p):
        return min(palette, key=lambda c: (c[0] - p[0]) ** 2 * 0.3 + (c[1] - p[1]) ** 2 * 0.59 + (c[2] - p[2]) ** 2 * 0.11)
    cache = {}
    out = Image.new("RGBA", img.size)
    for y in range(img.height):
        for x in range(img.width):
            p = img.getpixel((x, y))
            if is_bg(p):
                continue
            if p not in cache:
                cache[p] = near(p)
            out.putpixel((x, y), cache[p] + (255,))
    # pale fringe: a very light pixel touching the background is upscaler halo, not art
    px = out.load()
    for _ in range(3):
        kill = []
        for y in range(out.height):
            for x in range(out.width):
                p = px[x, y]
                grey = max(p[:3]) - min(p[:3]) < 34 and sum(p[:3]) > 330  # JPEG halo: pale grey/lavender
                if p[3] and (sum(p[:3]) > 640 or grey):
                    if any(not (0 <= x + dx < out.width and 0 <= y + dy < out.height) or px[x + dx, y + dy][3] == 0
                           for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                        kill.append((x, y))
        for x, y in kill:
            px[x, y] = (0, 0, 0, 0)
    # lone specks
    for y in range(out.height):
        for x in range(out.width):
            if px[x, y][3] and not any(0 <= x + dx < out.width and 0 <= y + dy < out.height and px[x + dx, y + dy][3]
                                       for dx in (-1, 0, 1) for dy in (-1, 0, 1) if dx or dy):
                px[x, y] = (0, 0, 0, 0)
    return out


def blobs(img, gap=2, min_px=60):
    """Figures = connected pixels, joined across gaps of up to `gap` (so a detached hand stays with its body)."""
    w, h = img.size
    px = img.load()
    solid = {(x, y) for y in range(h) for x in range(w) if px[x, y][3]}
    seen, out = set(), []
    for start in sorted(solid, key=lambda p: (p[1], p[0])):
        if start in seen:
            continue
        stack, comp = [start], []
        seen.add(start)
        while stack:
            x, y = stack.pop()
            comp.append((x, y))
            for dx in range(-gap, gap + 1):
                for dy in range(-gap, gap + 1):
                    q = (x + dx, y + dy)
                    if q in solid and q not in seen:
                        seen.add(q)
                        stack.append(q)
        if len(comp) >= min_px:
            xs, ys = [p[0] for p in comp], [p[1] for p in comp]
            out.append((min(xs), min(ys), max(xs) + 1, max(ys) + 1, comp))
    # rows: group by vertical overlap, then left to right
    out.sort(key=lambda b: b[1])
    rows = []
    for b in out:
        for r in rows:
            if b[1] < r["y1"] - 4 and b[3] > r["y0"] + 4:
                r["items"].append(b)
                r["y0"], r["y1"] = min(r["y0"], b[1]), max(r["y1"], b[3])
                break
        else:
            rows.append({"y0": b[1], "y1": b[3], "items": [b]})
    rows.sort(key=lambda r: r["y0"])
    return [sorted(r["items"], key=lambda b: b[0]) for r in rows]


def main():
    args = sys.argv[1:]
    src, out_dir, name = args[0], args[1], args[2]
    pal_path = args[args.index("--palette") + 1] if "--palette" in args else None
    img = Image.open(src).convert("RGB")
    step = pixel_step(img)
    small = sample(img, step)
    # scale so the median figure is TARGET_H tall (sheets from different requests come out at different sizes)
    probe = [b for r in blobs(Image.merge("RGBA", (*small.split(), small.convert("L").point(lambda v: 0 if v > 228 else 255))))
             for b in r]
    if probe:
        hs = sorted(b[3] - b[1] for b in probe)
        med = hs[len(hs) // 2]
        if med < TARGET_H - 1:
            print(f"WARNING: figures are {med}px tall, under {TARGET_H}; ask for a bigger sheet (not upscaling)")
        elif med > TARGET_H + 1:
            step *= med / TARGET_H
            small = sample(img, step)
            print(f"scaled: median height {med} -> {TARGET_H}")
    if "--make-palette" in args or not pal_path:
        q = small.quantize(colors=28, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
        flat = q.getpalette()[: 28 * 3]
        palette = [tuple(flat[i:i + 3]) for i in range(0, len(flat), 3)]
        palette += [(236, 128, 132), (214, 80, 80), (150, 150, 160), (110, 110, 120)]
        palette = [c for c in palette if not is_bg(c)]
        if pal_path:
            p = Image.new("RGB", (len(palette), 1))
            for i, c in enumerate(palette):
                p.putpixel((i, 0), c)
            p.save(pal_path)
    else:
        p = Image.open(pal_path).convert("RGB")
        palette = [p.getpixel((i, 0)) for i in range(p.width)]
    clean = snap(small, palette)
    rows = blobs(clean)
    frames = []
    for r in rows:
        for (x0, y0, x1, y1, comp) in r:
            fw, fh = x1 - x0, y1 - y0
            cell = Image.new("RGBA", (FRAME, FRAME))
            crop = clean.crop((x0, y0, x1, y1))
            # keep only this blob's pixels
            mask = Image.new("L", crop.size)
            for (x, y) in comp:
                mask.putpixel((x - x0, y - y0), 255)
            fig = Image.new("RGBA", crop.size)
            fig.paste(crop, (0, 0), mask)
            if fw > FRAME or fh > FRAME:
                fig = fig.crop((max(0, (fw - FRAME) // 2), max(0, fh - FRAME), max(0, (fw - FRAME) // 2) + min(fw, FRAME), fh))
                fw, fh = fig.size
            cell.paste(fig, ((FRAME - fw) // 2, FEET_ROW + 1 - fh))
            frames.append(cell)
    cols = 8
    nrows = (len(frames) + cols - 1) // cols
    sheet = Image.new("RGBA", (cols * FRAME, nrows * FRAME))
    for i, f in enumerate(frames):
        sheet.paste(f, (i % cols * FRAME, i // cols * FRAME))
    sheet.save(f"{out_dir}/{name}_frames.png")
    pv = Image.new("RGBA", sheet.size, (88, 130, 72, 255))
    pv.alpha_composite(sheet)
    pv.resize((sheet.width * 6, sheet.height * 6), Image.NEAREST).save(f"{out_dir}/{name}_frames_x6.png")
    print(f"step {step:.2f}px, grid {small.size}, {len(frames)} frames in rows {[len(r) for r in rows]}")


if __name__ == "__main__":
    main()
