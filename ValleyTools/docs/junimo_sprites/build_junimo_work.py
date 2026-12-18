"""Build assets/junimo_work.png (+ .json frame map) from the game's Junimo sheet.

Each frame = a game body frame, its arms removed, then new arms drawn, with an
optional squash (body drops 1-2 px) or lean (head shifts 1 px). Grey only: the
mod tints it at draw time. Tools are NOT drawn here; the JSON gives each frame's
hand pixel so the code can put the game's tool icon there.
"""
import json, sys
from PIL import Image, ImageDraw

SRC, OUT_PNG, OUT_JSON, PREVIEW = sys.argv[1:5]
src = Image.open(SRC).convert("RGBA")
OUTLINE = (55, 55, 81, 255)

def frame(i):
    return src.crop((i % 8 * 16, i // 8 * 16, i % 8 * 16 + 16, i // 8 * 16 + 16))

def strip_arms(im, side):
    im = im.copy()
    px = im.load()
    for y in range(16):
        for x in (0, 1, 14, 15):
            px[x, y] = (0, 0, 0, 0)
    if side:  # the arm hanging on the body in the side view: col 7, 3 rows, shade at col 6
        hr = head_row(im)
        for y in range(hr + 6, min(16, hr + 9)):
            if px[7, y] == OUTLINE:
                px[7, y] = px[8, y]
            if px[6, y][:3] == (134, 134, 153) and px[5, y][:3] != (134, 134, 153):
                px[6, y] = px[8, y]
    return im

def head_row(im):
    px = im.load()
    for y in range(16):
        if all(px[x, y] == OUTLINE for x in range(6, 10)):
            return y
    return 3

def squash(im, n):
    """Body drops n px: rows above the belly slide down, belly rows are dropped."""
    out = Image.new("RGBA", (16, 16))
    out.paste(im.crop((0, 9, 16, 16)), (0, 9))
    out.paste(im.crop((0, 0, 16, 9 - n)), (0, n))
    return out

def lean(im, dx):
    out = im.copy()
    top = im.crop((0, 0, 16, 8))
    clear = Image.new("RGBA", (16, 8))
    out.paste(clear, (0, 0))
    out.paste(top, (dx, 0))
    return out

def arms(im, pts, dy=0):
    im = im.copy()
    px = im.load()
    for (x, y) in pts:
        y += dy
        if 0 <= x < 16 and 0 <= y < 16:
            px[x, y] = OUTLINE
    return im

def mirror(pts):
    return [(15 - x, y) for (x, y) in pts]

# ---- arm shapes (left arm for front/back views; mirrored for the right) ----
F = {
    "idle":    [(1, 10), (0, 10)],
    "up":      [(1, 6), (1, 5), (1, 4), (1, 3), (2, 2)],
    "down":    [(1, 10), (1, 11), (0, 12)],
    "outdown": [(1, 11), (0, 12)],
    "fwdup":   [(1, 9), (0, 8)],
    "low":     [(1, 12), (1, 13)],
    "lower":   [(1, 11), (0, 11)],
}
def both(name):
    return F[name] + mirror(F[name])

# side view (facing right): arms drawn outside the silhouette
S = {
    "windup": [(2, 5), (2, 4), (2, 3), (3, 2)],
    "strike": [(14, 9), (15, 10)],
    "follow": [(14, 11), (14, 12)],
    "back":   [(1, 11), (0, 11)],
    "front":  [(14, 11), (15, 11)],
    "fwd":    [(14, 10), (15, 10)],
    "tilt":   [(14, 11), (15, 12)],
    "crouch": [(14, 12), (15, 13)],
    "lift":   [(14, 6), (14, 5), (13, 4), (13, 3)],
    "fwdup":  [(14, 8), (15, 7)],
    "wait":   [(14, 10), (15, 9)],
    "reelb":  [(14, 9), (15, 9)],
}

BODY = {"down": 8, "side": 16, "up": 32}
WALK = {"down": [0, 2, 4, 6], "side": [16, 18, 20, 22], "up": [32, 34, 36, 38]}

def make(direction, arm_pts, sq=0, ln=0, base=None, behind=False, hand=None):
    side = direction == "side"
    im = strip_arms(frame(base if base is not None else BODY[direction]), side)
    hr = head_row(im)
    dy = hr - 3  # walk frames bob; keep arms on the body
    if ln:
        im = lean(im, ln)
    im = arms(im, arm_pts, dy)
    if sq:
        im = squash(im, sq)
    # hand = the arm's end pixel, after squash
    hx, hy = hand if hand else arm_pts[-1]
    hy += dy
    if sq and hy < 9:
        hy += sq
    return im, {"hand": [hx, hy], "behind": behind}

def front_back(direction):
    """Front (down) and back (up) views share arm shapes. Tool goes behind the body
    when it is raised in the front view, or lowered in the back view."""
    up_behind = direction == "down"
    return {
        "swing": [make(direction, both("up"), behind=up_behind, hand=(8, 4)),
                  make(direction, both("down"), sq=1, behind=not up_behind, hand=(8, 12)),
                  make(direction, both("outdown") + [(0, 13)], behind=not up_behind, hand=(7, 13))],
        "sweep": [make(direction, F["lower"] + [(1, 10), (0, 10)], ln=-1, hand=(0, 11)),
                  make(direction, mirror(F["lower"] + [(1, 10), (0, 10)]), ln=1, hand=(15, 11))],
        "pour":  [make(direction, both("idle"), hand=(15, 10)),
                  make(direction, both("idle") + [(15, 9)], ln=1, hand=(15, 9))],
        "bend":  [make(direction, both("low"), sq=2, hand=(1, 13)),
                  make(direction, both("up"), hand=(2, 2))],
        "fish":  [make(direction, both("up"), behind=up_behind, hand=(2, 2)),
                  make(direction, both("fwdup"), hand=(0, 8)),
                  make(direction, both("idle"), hand=(0, 10)),
                  make(direction, both("idle") + [(1, 9)], hand=(1, 9)),
                  make(direction, both("lower"), hand=(0, 11))],
        "carry": [make(direction, both("up"), base=b, hand=(2, 2)) for b in WALK[direction]],
    }

def side_view():
    d = "side"
    return {
        "swing": [make(d, S["windup"], behind=True), make(d, S["strike"], sq=1), make(d, S["follow"])],
        "sweep": [make(d, S["back"], ln=-1, behind=True), make(d, S["front"], ln=1)],
        "pour":  [make(d, S["fwd"]), make(d, S["tilt"], ln=1)],
        "bend":  [make(d, S["crouch"], sq=2), make(d, S["lift"])],
        "fish":  [make(d, S["windup"], behind=True), make(d, S["fwdup"]), make(d, S["wait"]),
                  make(d, S["fwd"]), make(d, S["reelb"])],
        "carry": [make(d, S["lift"], base=b) for b in WALK[d]],
    }

views = {"down": front_back("down"), "side": side_view(), "up": front_back("up")}
POSES = ["swing", "sweep", "pour", "bend", "fish", "carry"]

frames, meta = [], {"columns": 8, "size": 16, "pivot": [8, 15], "poses": {}}
for pose in POSES:
    meta["poses"][pose] = {}
    for d in ("down", "side", "up"):
        idx = []
        for im, info in views[d][pose]:
            idx.append({"frame": len(frames), **info})
            frames.append(im)
        meta["poses"][pose][d] = idx

rows = (len(frames) + 7) // 8
sheet = Image.new("RGBA", (128, rows * 16))
for i, im in enumerate(frames):
    sheet.paste(im, (i % 8 * 16, i // 8 * 16))
sheet.save(OUT_PNG)
with open(OUT_JSON, "w", encoding="utf-8", newline="\n") as f:
    json.dump(meta, f, indent=1)
print(len(frames), "frames,", sheet.size)

# ---- preview: each pose row by direction, tinted leaf green, 6x, on grass ----
S6 = 6
tint = (150, 230, 120)
def tinted(im):
    r, g, b, a = im.split()
    t = Image.merge("RGBA", (r.point(lambda v: v * tint[0] // 255), g.point(lambda v: v * tint[1] // 255),
                             b.point(lambda v: v * tint[2] // 255), a))
    return t
cell = 16 * S6 + 8
W = 120 + 5 * cell
H = len(POSES) * 3 * cell + 10
pv = Image.new("RGBA", (W, H), (88, 130, 72, 255))
dr = ImageDraw.Draw(pv)
y = 5
for pose in POSES:
    for d in ("down", "side", "up"):
        dr.text((6, y + cell // 2 - 6), f"{pose} / {d}", fill=(255, 255, 255, 255))
        for k, e in enumerate(meta["poses"][pose][d]):
            im = tinted(frames[e["frame"]]).resize((16 * S6, 16 * S6), Image.NEAREST)
            x0 = 120 + k * cell
            pv.alpha_composite(im, (x0, y))
            hx, hy = e["hand"]
            dr.rectangle([x0 + hx * S6, y + hy * S6, x0 + hx * S6 + S6 - 1, y + hy * S6 + S6 - 1],
                         outline=(255, 60, 60, 255) if not e["behind"] else (60, 160, 255, 255))
        y += cell
pv.save(PREVIEW)
