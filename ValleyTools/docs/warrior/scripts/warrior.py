"""Sir Shallot, the warrior Onionling who guards the Skull Cavern (for G-Core). Drawn by code on the Onionlings' own body
(sprout2.py), so it is on model; no AI images. Colours are baked in: nothing is recoloured at run time.

    python warrior.py OUT_DIR        -> warrior.png, warrior.json, portraits.png, preview.gif, review.png
"""
import json, math, os, sys
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sprout2 as S
import personas as P
from sprout2 import D, between

W, H, COLS, HUE = S.W, S.H, 20, 240          # hue turn of the six greens: shallot rose

# ---------------- gear ----------------

def sword(c, hx, hy, deg, length=14.5):
    """Gripped at (hx, hy), pointing along deg (0 = right, 90 = up). An old blade with two notches."""
    a = math.radians(deg)
    ux, uy = math.cos(a), -math.sin(a)
    nx, ny = -uy, ux
    grip, gold, blade = {}, {}, {}
    for y in range(-S.OY, H - S.OY):
        for x in range(-S.OX, W - S.OX):
            dx, dy = x + 0.5 - hx, y + 0.5 - hy
            t, n = dx * ux + dy * uy, dx * nx + dy * ny
            if -1.6 <= t <= 1.3 and abs(n) <= 0.85:
                grip[(x, y)] = "w3" if n < 0 else "w2"
            elif -2.8 <= t < -1.6 and abs(n) <= 1.2:
                gold[(x, y)] = "y1"
            elif 1.3 < t <= 2.5 and abs(n) <= 3.1:
                gold[(x, y)] = "y2" if n < 0 else "y1"
            elif 2.5 < t <= length:
                half = 1.55 if t < length - 3 else 1.55 * (length - t) / 3
                if abs(n) <= half and not (abs(t - 6.6) < 0.6 and n > 0.6) and not (abs(t - 9.8) < 0.6 and n < -0.6):
                    blade[(x, y)] = "t4" if n < -0.1 else "t3"
    c.part(grip, "w1"); c.part(gold, "w1"); c.part(blade, "t1")

_make_tool = S.make_tool
def make_tool(c, t):
    if t["kind"] == "sword":
        return sword(c, t["x"], t["y"], t["deg"])
    if t["kind"] == "multi":
        for part in t["parts"]:
            make_tool(c, part)
        return
    return _make_tool(c, t)
S.make_tool = make_tool

def armour(c, b):
    """A dented steel cap over the top of the hood, and a leather belt with a buckle."""
    cells = [(x, y) for (x, y), k in b.kind.items() if k != "face"]
    def edge(x):
        return b.cy + (-0.36 + 0.16 * ((x + 0.5 - b.axis(b.cy - b.ry)) / b.rx) ** 2) * b.ry
    for (x, y) in cells:
        if y + 0.5 < edge(x):
            rel = (x + 0.5 - b.axis(y + 0.5)) / b.rx
            rim = y + 1.5 >= edge(x)
            c.put(x, y, "t1" if rim else "t4" if rel < -0.25 and y + 0.5 < b.cy - 0.62 * b.ry else "t2" if rel > 0.45 else "t3")
    top = int(round(b.cy - b.ry))
    ax = int(round(b.axis(top + 2)))
    for dx, dy, col in ((4, 1, "t1"), (5, 2, "t1"), (4, 2, "t2"), (-6, 3, "t4")):       # the dent, and a rivet
        c.put(ax + dx, top + dy, col)
    belt = int(round(b.cy + 0.86 * b.ry)) - 1
    for (x, y) in cells:
        if y in (belt, belt + 1):
            c.put(x, y, "w3" if y == belt else "w2")
    bx = int(round(b.axis(belt))) - 1
    for dx in (0, 1):
        for dy in (0, 1):
            c.put(bx + dx, belt + dy, "y2" if dy == 0 else "y1")

def sprout(c, b, sway=0.0):
    """Through the top of the helmet; one leaf was torn short long ago."""
    armour(c, b)
    x, top = int(round(b.axis(b.cy - b.ry))), int(round(b.cy - b.ry)) - 3
    tipx = x + (0 if abs(sway) < 9 else (1 if sway < 0 else -1))
    c.part({(x - 1, top + 1): "g5", (x, top + 1): "g3", (x - 1, top + 2): "g4", (x, top + 2): "g2"}, "g1")
    S.leaf(c, tipx - 0.8, top + 0.6, 160 + sway, 7.4, 2.7)
    S.leaf(c, tipx + 0.8, top + 0.6, 24 + sway, 5.0, 2.4)
    c.put(tipx - 1, top, "g3"); c.put(tipx, top, "g2")
S.sprout = sprout

class Body(P.Body):
    def eyes(self, c, mood):
        super().eyes(c, mood)
        if self.view != "down":
            return
        y = int(round(self.point(-0.47, 0.06)[1]))
        x = int(round(2 * self.axis(y))) - 1 - int(math.floor(self.point(-0.47, 0.06)[0]))
        for dy in (-3, -2, 3):                                   # an old scar through one eye
            c.put(x + 1, y + dy, "p1")
S.Body = Body

# ---------------- poses (all face the viewer) ----------------

def blade(x=27.0, y=21.5, deg=82):
    return dict(kind="sword", x=x, y=y, deg=deg)

HIP = (6.5, 23.0)
def Wr(l=HIP, r=(27.0, 21.5), deg=82, **k):
    """A pose with the sword in the hand on the right of the picture."""
    return D(l, r, tool=blade(r[0], r[1], deg), **k)

REST = Wr()
PLANTED = dict(kind="multi", parts=[P.FOLDED, blade(30.5, 15.0, -90)])

def idle():
    out = []
    for i in range(16):                                           # two breaths; the blade drifts once over both; one blink
        b = (1 - math.cos(2 * math.pi * i / 8)) / 2
        k = Wr((HIP[0], HIP[1] + 0.7 * b), (27.0, 21.5 + 0.7 * b), 82 + 2.5 * math.sin(2 * math.pi * i / 16),
               squash=b, sway=3 * math.sin(2 * math.pi * i / 8), mouth="cat")
        if i in (11, 12):
            k["eyes"] = "shut"
        out.append((k, 120))
    return out

def polish():
    low = lambda lx, **k: D((lx, 24.5), (23.5, 26.0), tool=blade(23.5, 26.0, 178), eyes="half", mouth="cat", **k)
    a, b = low(10.0, squash=1), low(16.5, squash=1, sway=4)
    shine = D((6.0, 21.0), (23.5, 26.0), tool=blade(23.5, 26.0, 178), mouth="cat", sway=-4, extra=[("glint", 7, 22)])
    return [(between(REST, a, 0.5), 70), (a, 110), (between(a, b, 0.5), 60), (b, 110), (between(b, a, 0.5), 60), (a, 110),
            (between(a, b, 0.5), 60), (b, 110), (between(b, a, 0.5), 60), (a, 140), (shine, 420), (between(a, REST, 0.5), 70)]

def inspect():
    look = Wr(r=(25.5, 21.0), deg=97, eyes="right", mouth="line", lean=0.5)
    glint = dict(look, extra=[("glint", 23, 6)])
    nod = Wr(r=(27.0, 22.5), deg=84, eyes="shut", mouth="cat", squash=2, sway=10)
    return [(between(REST, look, 0.5), 70), (look, 520), (glint, 200), (look, 160), (glint, 200), (between(look, nod, 0.5), 60),
            (nod, 260), (between(nod, REST, 0.5), 70), (REST, 160)]

def talk():
    a = Wr((4.5, 19.5), mouth="open", sway=3)
    b = Wr((3.5, 17.5), mouth="big", dy=-1, sway=-3)
    r = Wr(mouth="smile")
    return [(a, 140), (r, 110), (b, 140), (r, 110)]

def laugh():
    a = Wr((11.0, 25.5), (27.0, 22.5), 74, mouth="big", eyes="shut", squash=1.5, sway=5)
    b = Wr((11.0, 24.5), (27.5, 20.5), 88, mouth="big", dy=-1, sway=-5)
    return [(a, 90), (between(a, b, 0.5), 50), (b, 90), (between(b, a, 0.5), 50)] * 3

def salute():
    crouch = Wr((8.0, 24.0), (26.5, 23.5), 68, eyes="effort", mouth="line", squash=1.5)
    up = D((12.5, 25.0), (27.5, 11.5), tool=blade(27.5, 11.5, 90), feet=[(12.5, 1.6), (19.5, 1.6)], dy=-2, sway=8, mouth="big",
           extra=[("glint", 26, -6)])
    hold = D((12.5, 25.0), (27.5, 12.5), tool=blade(27.5, 12.5, 90), dy=-1, sway=-6, mouth="big", extra=[("star", 30, -3)])
    return [(between(REST, crouch, 0.5), 50), (crouch, 110), (between(crouch, up, 0.5), 45), (up, 130), (hold, 130), (up, 130),
            (hold, 130), (up, 130), (hold, 200), (between(hold, REST, 0.5), 60), (REST, 120)]

def unimpressed():
    base = D(P.CROSS_L, P.CROSS_R, eyes="half", mouth="line", tool=PLANTED)
    tap = dict(base, feet=[(11.5, 0), (20.5, 1.4)])
    away = dict(base, eyes="left", sway=-4)
    sigh = dict(base, mouth="oh", squash=1, eyes="shut", extra=[("puff", 21, 23)])
    return [(base, 260), (tap, 130), (base, 130), (tap, 130), (base, 130), (tap, 130), (base, 300), (away, 520), (sigh, 380)]

def notice():
    crouch = Wr(squash=1.5, eyes="dot", mouth="line")
    hop = Wr((5.0, 20.0), (27.5, 19.5), 86, feet=[(12.5, 1.8), (19.5, 1.8)], dy=-2, sway=8, eyes="wide", mouth="oh", extra=[("!", 2, 2)])
    land = Wr(squash=1, eyes="wide", mouth="oh", sway=-5, extra=[("!", 2, 4)])
    grin = Wr((5.0, 21.0), mouth="big", sway=3)
    return [(crouch, 70), (between(crouch, hop, 0.5), 40), (hop, 130), (land, 110), (grin, 240), (Wr(mouth="cat"), 140)]

S.SYMBOLS.update({"bigglint": ("t4", ["..x..", "..x..", "xxxxx", "..x..", "..x.."]), "ray": ("y3", ["x"])})
UP = (27.5, 11.5)                       # the sword hand when the blade points straight up; its tip is then at (27.5, -3)

def raised(extra, **k):
    k.setdefault("mouth", "line"); k.setdefault("eyes", "shut")
    return D((12.5, 25.0), UP, tool=blade(UP[0], UP[1], 90), extra=extra, **k)

HOLD = [raised([("bigglint", 25, -5), ("ray", 21, -6), ("ray", 33, 0), ("spark", 23, 2)], mouth="open", sway=4),
        raised([("glint", 26, -4), ("ray", 22, -1), ("ray", 32, -6), ("spark", 31, 3)], mouth="big", dy=-1, sway=-4),
        raised([("bigglint", 25, -5), ("ray", 21, 1), ("ray", 33, -4), ("spark", 24, -7)], mouth="open", sway=4),
        raised([("glint", 26, -4), ("ray", 23, -6), ("ray", 32, 2), ("spark", 20, -2)], mouth="big", dy=-1, sway=-4)]

def cast():
    """Winds up, raises the blade, gathers light at its tip, then the spell goes off (CAST_HIT) and it ends in castHold."""
    crouch = Wr((8.0, 24.0), (26.5, 23.5), 68, eyes="effort", mouth="line", squash=1.5)
    g1 = raised([("spark", 20, -3), ("spark", 34, 0), ("spark", 25, 4)], sway=3)
    g2 = raised([("spark", 22, -4), ("spark", 32, -1), ("spark", 26, 2), ("spark", 30, -7)], dy=-1, sway=-3)
    g3 = raised([("spark", 24, -4), ("spark", 30, -2), ("glint", 26, -4)], sway=3)
    g4 = raised([("glint", 26, -4), ("ray", 24, -6), ("ray", 30, -1)], dy=-1, sway=-3)
    dip = D((12.5, 25.5), (27.5, 12.5), tool=blade(27.5, 12.5, 90), squash=1.5, eyes="effort", mouth="line", extra=[("glint", 26, -3)])
    burst = raised([("bigglint", 25, -5), ("star", 19, -6), ("star", 33, -5), ("ray", 22, 1), ("ray", 32, 2), ("ray", 30, -7)],
                   eyes="effort", mouth="big", dy=-2, feet=[(12.5, 1.8), (19.5, 1.8)], sway=8)
    after = raised([("bigglint", 25, -5), ("star", 17, -4), ("star", 35, -2), ("ray", 20, 3), ("ray", 34, 4)], eyes="effort", mouth="big", dy=-1, sway=-6)
    return [(between(REST, crouch, 0.5), 50), (crouch, 140), (between(crouch, g1, 0.5), 45), (g1, 110), (g2, 110), (g3, 110), (g4, 110),
            (dip, 90), (burst, 150), (after, 120), (HOLD[0], 120), (HOLD[1], 120)]
CAST_HIT = 8

def cast_hold():
    return [(f, 130) for f in HOLD]

POSES = [("idle", idle), ("fidget1", polish), ("fidget2", inspect), ("talk", talk), ("laugh", laugh), ("salute", salute),
         ("unimpressed", unimpressed), ("notice", notice), ("cast", cast), ("castHold", cast_hold)]

def draw(spec):
    im, clipped = P.render(spec)
    return P.turn(im, HUE), clipped

# ---------------- portraits: the head, enlarged three times with the Scale3x rule ----------------

def scale3x(im):
    w, h = im.size
    src = im.load()
    out = Image.new("RGBA", (w * 3, h * 3))
    px = out.load()
    g = lambda x, y: src[min(max(x, 0), w - 1), min(max(y, 0), h - 1)]
    for y in range(h):
        for x in range(w):
            A, B, C, D_, E, F, G, Hh, I = (g(x - 1, y - 1), g(x, y - 1), g(x + 1, y - 1), g(x - 1, y), g(x, y), g(x + 1, y),
                                           g(x - 1, y + 1), g(x, y + 1), g(x + 1, y + 1))
            o = [E] * 9
            if B != Hh and D_ != F:
                o[0] = D_ if D_ == B else E
                o[1] = B if (D_ == B and E != C) or (B == F and E != A) else E
                o[2] = F if B == F else E
                o[3] = D_ if (D_ == B and E != G) or (D_ == Hh and E != A) else E
                o[5] = F if (B == F and E != I) or (Hh == F and E != C) else E
                o[6] = D_ if D_ == Hh else E
                o[7] = Hh if (D_ == Hh and E != I) or (Hh == F and E != G) else E
                o[8] = F if Hh == F else E
            for k, col in enumerate(o):
                px[x * 3 + k % 3, y * 3 + k // 3] = col
    return out

FACES = [("neutral", D(HIP, (25.5, 23.0), mouth="cat")),
         ("laughing", D((11.0, 25.5), (25.5, 23.0), mouth="big", eyes="shut", sway=5)),
         ("unimpressed", D(P.CROSS_L, P.CROSS_R, eyes="half", mouth="line", tool=P.FOLDED)),
         ("proud", D(HIP, (25.5, 23.0), eyes="wink", mouth="big", sway=-4, extra=[("glint", 22, 9)]))]

def portrait(spec):
    im, _ = draw(spec)
    crop = im.crop((S.OX + 5, S.OY + 6, S.OX + 26, S.OY + 27))          # 21 x 21: helmet, face and belt
    out = Image.new("RGBA", (64, 64))
    out.alpha_composite(scale3x(crop), (0, 1))
    return out

# ---------------- the rune circle on the ground ----------------

def magic_strip():
    """Nine 64x32 frames: three growing, four turning (a loop), two fading. Soft rose light with white runes."""
    ROSE, PALE, WHITE = (226, 120, 214), (244, 196, 250), (255, 250, 240)
    def ring(px, rx, ry, col, alpha, phase=None, dots=0):
        for i in range(720):
            a = 2 * math.pi * i / 720
            x, y = int(round(31.5 + rx * math.cos(a))), int(round(15.5 + ry * math.sin(a)))
            if 0 <= x < 64 and 0 <= y < 32:
                px[x, y] = col + (alpha,)
        for k in range(dots):                                   # runes: small marks that travel round the ring
            a = phase + 2 * math.pi * k / dots
            x, y = int(round(31.5 + rx * math.cos(a))), int(round(15.5 + ry * math.sin(a)))
            for dx, dy in ((0, 0), (1, 0), (0, -1), (-1, 0), (0, 1)):
                if 0 <= x + dx < 64 and 0 <= y + dy < 32:
                    px[x + dx, y + dy] = WHITE + (min(255, alpha + 40),)
    def one(rx, alpha, phase, glow=True):
        im = Image.new("RGBA", (64, 32))
        px = im.load()
        ry = rx * 0.42
        if glow:
            for y in range(32):
                for x in range(64):
                    d = ((x + 0.5 - 32) / rx) ** 2 + ((y + 0.5 - 16) / ry) ** 2
                    if d < 1:
                        px[x, y] = ROSE + (int(alpha * 0.22 * (0.4 + 0.6 * d)),)
        ring(px, rx, ry, ROSE, alpha)
        ring(px, rx - 1, ry - 0.6, PALE, alpha, phase, 6 if rx > 20 else 0)
        if rx > 20:
            ring(px, rx * 0.58, ry * 0.58, PALE, int(alpha * 0.7), -phase * 1.5, 3)
        return im
    frames = [one(9, 150, 0), one(18, 200, 0), one(25, 235, 0)]
    frames += [one(29, 235 if k % 2 == 0 else 205, 2 * math.pi / 6 * k / 4) for k in range(4)]
    frames += [one(30, 130, 0.3, glow=False), one(31, 60, 0.5, glow=False)]
    strip = Image.new("RGBA", (64 * len(frames), 32))
    for i, f in enumerate(frames):
        strip.paste(f, (i * 64, 0))
    return strip

if __name__ == "__main__":
    out_dir = sys.argv[1]
    seen, cells, poses, shots = {}, [], {}, []
    for name, fn in POSES:
        frames = []
        for spec, ms in fn():
            im, clipped = draw(spec)
            if clipped:
                print(f"clipped: {name} #{len(frames)} ({clipped} px)")
            key = im.tobytes()
            if key not in seen:
                seen[key] = len(cells)
                cells.append(im)
            frames.append({"frame": seen[key], "ms": ms})
            shots.append((name, im, ms))
        poses[name] = {"down": frames}
        print(name, len(frames), "steps,", len({f["frame"] for f in frames}), "different frames")
    rows = (len(cells) + COLS - 1) // COLS
    sheet = Image.new("RGBA", (COLS * W, rows * H))
    for i, im in enumerate(cells):
        sheet.paste(im, (i % COLS * W, i // COLS * H))
    sheet.save(os.path.join(out_dir, "warrior.png"))
    meta = {"cell": [W, H], "columns": COLS, "scale": 2, "feet": [24, 38], "name": "Sir Shallot", "castHit": CAST_HIT,
            "magic": {"file": "magic.png", "cell": [64, 32], "scale": 2, "centre": [32, 16], "ms": 90,
                      "appear": [0, 1, 2], "loop": [3, 4, 5, 6], "fade": [7, 8],
                      "note": "A rune circle for the ground: draw it under the warrior with its centre at the feet point, behind the sprite. appear once, loop while it holds, fade once."},
            "note": "Same layout as onionlings.json. Every pose faces the viewer ('down'). Colours are final: do not recolour. idle loops; fidget1 (polishes the blade; play 'shing' on the frame with ms 420) and fidget2 (checks the edge and nods) play once now and then; talk loops while it speaks; laugh, salute, unimpressed and notice play once (unimpressed may loop). cast plays once: the spell goes off on step castHit of the pose (start the warp there), and its last two steps are the first two of castHold, which then loops while the player spins.",
            "poses": poses}
    json.dump(meta, open(os.path.join(out_dir, "warrior.json"), "w", encoding="utf-8", newline="\n"), separators=(",", ":"))

    magic_strip().save(os.path.join(out_dir, "magic.png"))

    faces = Image.new("RGBA", (64 * len(FACES), 64))
    for i, (_, spec) in enumerate(FACES):
        faces.alpha_composite(portrait(spec), (i * 64, 0))
    faces.save(os.path.join(out_dir, "portraits.png"))

    K, BG = 4, (58, 40, 30, 255)                                   # the cavern room: dark brown, amber lamp
    def stage(im, label):
        fr = Image.new("RGBA", (W * K + 40, H * K + 44), BG)
        d = ImageDraw.Draw(fr)
        d.ellipse((30, 20, W * K + 10, H * K + 20), fill=(92, 62, 36, 255))
        d.ellipse((W * K // 2 - 40, H * K - 14, W * K // 2 + 80, H * K + 6), fill=(40, 28, 22, 255))
        fr.alpha_composite(im.resize((W * K, H * K), 0), (20, 10))
        d.text((10, H * K + 22), label, fill=(240, 214, 150, 255))
        return fr.convert("P", palette=Image.ADAPTIVE, colors=64)
    gif, times = [], []
    for name, fn in POSES:
        seq = [s for s in shots if s[0] == name]
        for _ in range(4 if name == "castHold" else 2 if name in ("idle", "talk", "unimpressed") else 1):
            for _, im, ms in seq:
                gif.append(stage(im, name)); times.append(ms)
        gif.append(stage(cells[0], name)); times.append(400)
    gif[0].save(os.path.join(out_dir, "preview.gif"), save_all=True, append_images=gif[1:], duration=times, loop=0, disposal=2)

    rv = Image.new("RGBA", (COLS * W * 3, rows * H * 3 + 64 * 3 + 10), BG)
    rv.alpha_composite(sheet.resize((COLS * W * 3, rows * H * 3), 0), (0, 0))
    rv.alpha_composite(faces.resize((faces.width * 3, 64 * 3), 0), (0, rows * H * 3 + 10))
    rv.save(os.path.join(out_dir, "review.png"))
    print(len(cells), "frames", sheet.size)
