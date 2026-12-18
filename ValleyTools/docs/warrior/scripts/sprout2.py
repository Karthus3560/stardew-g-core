"""The G-Core helper, version 2: the same chunky hand-drawn look as sprout_gen.py, with more detail.

Everything is drawn by this script; no AI images are used. The body is one round shape with
"longitude", so the face, the leaf layers and the arms turn correctly between the three directions.

    python sprout2.py OUT_PNG OUT_JSON PREVIEW_PNG

Cells are 48x40 with the feet at (24, 38), drawn at 2x in game. The helpers have their own small
tools (stone and twig, acorn watering can), painted into the frames. OUT_PNG has them; a second
file, OUT_PNG with "_empty" added, is the same sheet with empty hands.
"""
import json, math, sys
from PIL import Image, ImageDraw

N = 32          # drawing area; the cell adds room around it for the tools
W, H, OX, OY = 48, 40, 8, 8
PAL = {
    "O": (62, 22, 38),                                   # outer outline
    "g6": (232, 238, 138), "g5": (204, 218, 86), "g4": (168, 194, 56),
    "g3": (130, 160, 44), "g2": (96, 124, 40), "g1": (62, 82, 34),   # hood and leaves, light to dark
    "s4": (255, 238, 206), "s3": (248, 218, 174), "s2": (226, 178, 130), "s1": (146, 84, 62),  # skin
    "p2": (250, 164, 156), "p1": (238, 130, 130),        # cheeks
    "w3": (176, 118, 66), "w2": (132, 80, 44), "w1": (78, 42, 34),   # twig
    "t4": (236, 240, 236), "t3": (186, 196, 200), "t2": (134, 146, 158), "t1": (72, 78, 98),  # stone
    "a3": (214, 148, 78), "a2": (176, 106, 56), "b3": (188, 232, 248), "b2": (98, 178, 232), "b1": (52, 110, 190),  # acorn, water
    "y2": (244, 206, 92), "y1": (206, 150, 52),          # seeds
    "m2": (222, 72, 80), "m1": (120, 30, 46), "e": (84, 34, 42),     # mouth, eyes
}
G = ["g1", "g2", "g3", "g4", "g5", "g6"]
LOBES = 4.0   # leaf points around half the hood
YAW = {"down": 0.0, "side": 0.62, "up": math.pi}

CLIPPED = []     # pixels that fell outside the cell; the build reports them

class Canvas:
    def __init__(self):
        self.px, self.ring = {}, {}

    def part(self, cells, line, keep=()):
        """cells: {(x,y): colour}. Adds a 1px ring; `line` is its colour where it ends up inside the figure."""
        ring = {(x + dx, y + dy) for (x, y) in cells for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))} - set(cells) - set(keep)
        for p in ring:
            self.px[p] = line
            self.ring[p] = line
        for p, c in cells.items():
            self.px[p] = c
            self.ring.pop(p, None)

    def put(self, x, y, c):
        if (x, y) in self.px and (x, y) not in self.ring:
            self.px[(x, y)] = c

    def image(self):
        im = Image.new("RGBA", (W, H))
        for (x, y), c in self.px.items():
            if not (0 <= x + OX < W and 0 <= y + OY < H):
                CLIPPED.append((x, y))
                continue
            if (x, y) in self.ring and any((x + dx, y + dy) not in self.px for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                c = "O"
            im.putpixel((x + OX, y + OY), PAL[c] + (255,))
        return im

def tone(i):
    return G[max(0, min(5, int(i)))]

# ---------------- body ----------------

class Body:
    def __init__(self, view, dy=0.0, squash=0.0, lean=0.0, dx=0.0):
        self.view, self.yaw = view, YAW[view]
        self.rx, self.ry = 9.4 + squash * 0.45, 8.7 - squash * 0.5
        self.cx, self.cy = 16.0 + dx, 18.7 + dy + squash * 0.5
        self.lean, self.kind = lean, {}

    def axis(self, y):
        return self.cx - self.lean * (y - (self.cy + self.ry)) / (2 * self.ry)

    def cap_edge(self, th):
        """Lower edge of the hood cap, as v (-1 top .. 1 bottom), at longitude th (0 = face centre)."""
        a = abs((th + math.pi) % (2 * math.pi) - math.pi)
        base = -0.62 + 0.56 * min(1.0, (a / 1.25) ** 2)
        return base + 0.27 * abs(math.cos(th * LOBES)) ** 0.8

    def cape_edge(self, th):
        return 0.40 + 0.27 * abs(math.sin(th * LOBES)) ** 0.8

    def face(self, th, v):
        a = (th + math.pi) % (2 * math.pi) - math.pi
        if self.view == "side" and a > 0:
            a *= 0.80                                 # seen from the side the face runs to the outline
        return (a / 0.84) ** 2 + ((v - 0.12) / 0.60) ** 2 <= 1.0

    def width(self, y):
        v = (y - self.cy) / self.ry
        if abs(v) > 1:
            return 0
        return self.rx * (1 - abs(v) ** 2.35) ** (1 / 2.35) * (1 + 0.05 * v)

    def point(self, th, v):
        """Screen position of a spot on the body."""
        y = self.cy + v * self.ry
        return self.axis(y) + self.width(y) * math.sin(th + self.yaw), y

    def draw(self, c):
        kind, info = {}, {}
        for y in range(N):
            yc = y + 0.5
            v = (yc - self.cy) / self.ry
            w, ax = self.width(yc), self.axis(yc)
            if w <= 0:
                continue
            for x in range(N):
                d = x + 0.5 - ax
                side = 1 if d > 0 else -1
                # leaf layers flare out a little just above their lower edge
                rim = side * math.pi / 2 - self.yaw
                flare = 0.0
                if self.view == "side" and d > 0 and self.face(rim, v):
                    rim = 9e9
                for e in (() if rim > 99 else (self.cap_edge(rim), self.cape_edge(rim))):
                    if 0 <= e - v < 0.30:
                        flare = max(flare, 0.8 * (1 - (e - v) / 0.42))
                if abs(d) > w + flare:
                    continue
                u = max(-0.999, min(0.999, d / (w + flare)))
                th = math.asin(u) - self.yaw
                if v < self.cap_edge(th):
                    k = "cap"
                elif self.view != "up" and self.face(th, v):
                    k = "face"
                elif v < self.cape_edge(th):
                    k = "cape"
                else:
                    k = "hem"
                kind[(x, y)] = k
                nz = math.sqrt(max(0.0, 1 - u * u * 0.9 - v * v * 0.5))
                info[(x, y)] = (u, v, th, -0.42 * u - 0.62 * v + 0.50 * nz)
        self.kind = kind
        cells = {}
        for (x, y), k in kind.items():
            u, v, th, light = info[(x, y)]
            below, above = kind.get((x, y + 1)), kind.get((x, y - 1))
            left, right = kind.get((x - 1, y)), kind.get((x + 1, y))
            if k == "face":
                col = "s4"
                if v > 0.52 or (u > 0.80 and v > -0.1):
                    col = "s3"
                if above in ("cap", "cape"):
                    col = "s2"
                elif left in ("cap", "cape") or above is None:
                    col = "s3"
                cells[(x, y)] = col
                continue
            t = {"cap": 3.0, "cape": 2.35, "hem": 1.7}[k] + light * 2.1
            t = int(t + 0.5)
            if k == "cap":
                t = max(2, min(4, t))
            elif k == "cape":
                t = max(1, min(3, t))
            else:
                t = max(1, min(2, t))
            order = {"cap": 0, "cape": 1, "hem": 2}
            if below == "face" or (below in order and order[below] > order[k]):
                t = 1 if k == "cap" else 0          # dark edge of the layer
            elif kind.get((x, y + 2)) in order and order[kind[(x, y + 2)]] > order[k] and k == "cap":
                t = min(5, t + 1)                   # lit lip above the edge
            elif above in order and order[above] < order[k]:
                t = max(0, t - 1)                   # shadow under the layer above
            elif "face" in (left, right):
                t = max(1, t - 1)
            else:
                # a short vein up the middle of each leaf point
                lobe = math.cos(th * LOBES) if k == "cap" else math.sin(th * LOBES)
                e = self.cap_edge(th) if k == "cap" else self.cape_edge(th)
                if k != "hem" and abs(lobe) > 0.965 and 0.12 < e - v < (0.48 if k == "cap" else 0.36) and abs(u) < 0.9:
                    t = max(1, t - 1)
            cells[(x, y)] = tone(t)
        c.part(cells, "g1")
        if self.view != "up":
            hx, hy = self.point(-0.55 if self.view == "down" else -0.95, -0.70)
        else:
            hx, hy = self.point(math.pi - 0.5, -0.70)
        for ox, oy in ((0, 0), (1, 0), (-1, 1), (0, 1)):      # soft shine
            c.put(int(hx) + ox, int(hy) + oy, "g6")

    # -------- face --------
    def eyes(self, c, mood):
        if self.view == "up":
            return
        for s in (-1, 1):
            x, y = self.point(0.34 if s > 0 and self.view == "side" else s * 0.47, 0.06)
            x, y = int(math.floor(x)), int(round(y))
            if self.view == "down" and s == 1:
                x = int(round(2 * self.axis(y))) - 1 - int(math.floor(self.point(-0.47, 0.06)[0]))
            if mood == "happy":
                pts = [(0, 0), (-1, 1), (1, 1)]
            elif mood in ("dot", "left", "right"):
                o = {"dot": 0, "left": -1, "right": 1}[mood]
                pts = [(o, 0), (o, 1)]
            elif mood == "wink" and s < 0:
                pts = [(0, 0), (-1, 1), (1, 1)]
            elif mood == "wink":
                pts = [(1, 0), (0, 1), (1, 2)]
            elif mood == "wide":
                pts = [(0, -1), (1, -1), (0, 0), (1, 0), (0, 1), (1, 1)] if s < 0 else [(-1, -1), (0, -1), (-1, 0), (0, 0), (-1, 1), (0, 1)]
            elif mood == "sad":
                pts = [(0, 1), (0, 2), (-s, -1), (0, -1 + 1)]
            elif mood == "heart":
                pts = []
                for ox, oy in ((-1, 0), (1, 0), (-1, 1), (0, 1), (1, 1), (0, 2)):
                    c.put(x + ox, y + oy, "m2")
            elif mood == "shut":
                pts = [(-1, 1), (0, 1), (1, 1)]
            else:  # effort: > <
                pts = [(s, 0), (0, 1), (s, 2)]
            for ox, oy in pts:
                c.put(x + ox, y + oy, "e")
            if mood == "wide":
                c.put(x + pts[0][0], y - 1, "s4")
            # cheeks
            kx = x + (s if self.view == "down" else (-1 if s < 0 else 1))
            for ox, oy, col in ((0, 3, "p2"), (s, 3, "p1"), (0, 4, "p2")):
                c.put(kx + ox, y + oy, col)

    def mouth(self, c, mood):
        if self.view == "up":
            return
        x, y = self.point(-0.08 if self.view == "side" else 0.0, 0.30)
        x, y = int(round(x)), int(round(y))
        if mood == "open":
            pts = [(-2, 0, "e"), (1, 0, "e"), (-1, 0, "m1"), (0, 0, "m1"), (-1, 1, "m2"), (0, 1, "m2")]
        elif mood == "big":
            pts = [(-2, 0, "m1"), (-1, 0, "m1"), (0, 0, "m1"), (1, 0, "m1"), (-2, 1, "m1"), (-1, 1, "m2"), (0, 1, "m2"), (1, 1, "m1"), (-1, 2, "m2"), (0, 2, "m2")]
        elif mood == "yawn":
            pts = [(-1, -1, "m1"), (0, -1, "m1"), (-2, 0, "m1"), (-1, 0, "m1"), (0, 0, "m1"), (1, 0, "m1"), (-2, 1, "m1"), (-1, 1, "m2"), (0, 1, "m2"), (1, 1, "m1"), (-1, 2, "m2"), (0, 2, "m2")]
        elif mood == "sad":
            pts = [(-2, 1, "e"), (-1, 0, "e"), (0, 0, "e"), (1, 1, "e")]
        elif mood == "wobble":
            pts = [(-2, 1, "e"), (-1, 0, "e"), (0, 1, "e"), (1, 0, "e")]
        elif mood == "cat":
            pts = [(-2, 0, "e"), (-1, 1, "e"), (0, 0, "e"), (1, 1, "e"), (2, 0, "e")]
        elif mood == "smile":
            pts = [(-2, 0, "e"), (-1, 1, "e"), (0, 1, "e"), (1, 0, "e")]
        elif mood == "oh":
            pts = [(-1, 0, "m1"), (0, 0, "m1"), (-1, 1, "m1"), (0, 1, "m2")]
        else:
            pts = [(-1, 1, "e"), (0, 1, "e")]
        for ox, oy, col in pts:
            c.put(x + ox, y + oy, col)

# ---------------- leaves, hands, feet ----------------

def leaf(c, bx, by, deg, length, width, vein=True):
    a = math.radians(deg)
    ca, sa = math.cos(a), -math.sin(a)
    cells = {}
    up = 1 if ca >= 0 else -1
    for y in range(-4, N):
        for x in range(N):
            dx, dy = x + 0.5 - bx, y + 0.5 - by
            t = (dx * ca + dy * sa) / length
            n = (-dx * sa + dy * ca) * up            # + = underside
            if not 0 <= t <= 1:
                continue
            half = width * math.sin(math.pi * t ** 0.85) ** 0.75
            bend = width * 0.35 * math.sin(math.pi * t) * -1
            n -= bend
            if abs(n) > half:
                continue
            if vein and abs(n) <= 0.5 and 0.06 < t < 0.80:
                col = "g3"
            elif n < 0:
                col = "g6" if n < -half * 0.5 and 0.35 < t < 0.7 else "g5"
            else:
                col = "g4" if t > 0.3 else "g3"
            cells[(x, y)] = col
    for p in [p for p in cells if sum((p[0] + i, p[1] + j) in cells for i, j in ((1, 0), (-1, 0), (0, 1), (0, -1))) < 2]:
        del cells[p]                                   # no single-pixel spikes
    c.part(cells, "g1")

def sprout(c, b, sway=0.0):
    x, y = b.axis(b.cy - b.ry), b.cy - b.ry
    if b.view == "side":
        x -= 0.5
    x, top = int(round(x)), int(round(y)) - 3
    tipx = x + (0 if abs(sway) < 9 else (1 if sway < 0 else -1))
    L = [(160, 7.4, 2.7, -0.8), (20, 7.4, 2.7, 0.8)]
    if b.view == "side":
        L = [(24, 6.2, 2.3, 0.8), (163, 8.0, 2.9, -0.8)]
    if b.view == "up":
        L.reverse()
    c.part({(x - 1, top + 1): "g5", (x, top + 1): "g3", (x - 1, top + 2): "g4", (x, top + 2): "g2"}, "g1")
    for deg, length, width, off in L:
        leaf(c, tipx + off, top + 0.6, deg + sway, length, width)
    c.put(tipx - 1, top, "g3"); c.put(tipx, top, "g2")

def disc(x, y, rx, ry):
    return {(i, j) for j in range(-2, N + 2) for i in range(-2, N + 2)
            if ((i + 0.5 - x) / rx) ** 2 + ((j + 0.5 - y) / ry) ** 2 <= 1}

def arm(c, b, shoulder, hand, front=True):
    """A leafy sleeve from the shoulder with a round hand at the end."""
    (sx, sy), (hx, hy) = shoulder, hand
    dist = math.hypot(hx - sx, hy - sy)
    if dist > 3.2:
        cells = {}
        steps = int(dist * 3)
        for i in range(steps + 1):
            t = i / steps * (1 - 1.2 / dist)
            px, py = sx + (hx - sx) * t, sy + (hy - sy) * t
            for (x, y) in disc(px, py, 1.35, 1.35):
                k = b.kind.get((x, y)) if front else None
                if k == "face" or (k and (b.view == "down" or hy < b.cy - 5)):
                    continue                           # never cover the face
                cells[(x, y)] = "g4" if y + 0.5 < py + 0.2 else "g3"
        c.part(cells, "g1", [p for p, k in b.kind.items() if front and (k == "face" or b.view == "down" or hy < b.cy - 5)])
    m = disc(hx, hy, 1.75, 1.75)
    c.part({(x, y): ("s2" if y + 0.5 > hy + 0.9 and x + 0.5 > hx - 0.5 else "s3" if x + 0.5 > hx + 0.9 or y + 0.5 > hy + 0.9 else "s4") for (x, y) in m}, "s1")

def foot(c, x, lift=0.0, w=2.4):
    y = 28.7 - lift
    m = disc(x, y, w, 1.6)
    c.part({(i, j): ("s2" if j + 0.5 > y + 0.5 else "s4") for (i, j) in m}, "s1")

# ---------------- their own tools ----------------

def tool(c, name, hx, hy, deg, k=1.0):
    """A tool gripped at (hx, hy), pointing along deg (0 = right, 90 = up). Blades lead a clockwise swing."""
    a = math.radians(deg)
    ux, uy = math.cos(a), -math.sin(a)
    nx, ny = -uy, ux                                   # clockwise side on screen
    handle, head = {}, {}
    for y in range(-OY, H - OY):
        for x in range(-OX, W - OX):
            dx, dy = x + 0.5 - hx, y + 0.5 - hy
            t, n = (dx * ux + dy * uy) / k, dx * nx + dy * ny
            if name in ("axe", "pick", "hoe") and -2.6 <= t <= 9.4 and abs(n) <= 0.95:
                handle[(x, y)] = "w3" if n < 0 else "w2"
            if name == "sickle" and -2.0 <= t <= 3.4 and abs(n) <= 0.95:
                handle[(x, y)] = "w3" if n < 0 else "w2"
            if name == "axe":
                if 0.2 <= n <= 4.4 and abs(t - 7.0) <= 1.3 + 0.34 * n or (-1.6 <= n < 0.2 and abs(t - 7.0) <= 1.2):
                    head[(x, y)] = "t4" if n > 3.3 else "t3" if t > 6.6 else "t2"
            elif name == "pick":
                m = 8.9 - 0.11 * n * n
                if abs(n) <= 5.4 and abs(t - m) <= 1.35 - 0.12 * abs(n):
                    head[(x, y)] = "t4" if abs(n) > 4.1 else "t3" if t > m else "t2"
            elif name == "hoe":
                if 0.2 <= n <= 4.6 and abs(t - 8.4 + 0.22 * n) <= 1.05 or (-1.2 <= n < 0.2 and abs(t - 8.4) <= 1.1):
                    head[(x, y)] = "t4" if n > 3.4 else "t3" if t > 8.2 - 0.22 * n else "t2"
            elif name == "sickle":
                r1 = math.hypot(t - 6.4, n - 2.2)
                r2 = math.hypot(t - 5.6, n - 3.2)
                if r1 <= 4.3 and r2 > 3.5 and not (t < 3.4 and n > 1):
                    head[(x, y)] = "t4" if r2 < 4.2 else "t3"
    c.part(handle, "w1")
    if head:
        c.part(head, "t1")
    if name in ("axe", "pick", "hoe"):                 # a leafy vine ties the stone on
        at = {"axe": 5.0, "pick": 6.6, "hoe": 6.4}[name]
        for (x, y) in handle:
            if (x, y) not in head and abs(((x + 0.5 - hx) * ux + (y + 0.5 - hy) * uy) / k - at) <= 0.62:
                c.put(x, y, "g4")

def can(c, hx, hy, deg, face=1, drops=None):
    """Acorn watering can hanging from the hand. deg tips the spout down."""
    a = math.radians(deg) * face
    ca, sa = math.cos(a), math.sin(a)
    bx, by = hx + 1.2 * face, hy + 3.4
    spout, nut, cap = {}, {}, {}
    for y in range(-OY, H - OY):
        for x in range(-OX, W - OX):
            dx, dy = x + 0.5 - bx, y + 0.5 - by
            u, v = (dx * ca + dy * sa) * face, -dx * sa + dy * ca
            if 2.0 <= u <= 6.4 and abs(v + (u - 2.0) * 0.62 - 1.2) <= 0.85 or (5.6 <= u <= 7.0 and abs(v + 1.9) <= 1.5):
                spout[(x, y)] = "a3" if v < -0.6 else "a2"
            if (u / 3.3) ** 2 + ((v - 0.2) / 3.2) ** 2 <= 1:
                if v < -0.9:
                    cap[(x, y)] = "w3" if (x + y) % 2 else "w2"
                else:
                    nut[(x, y)] = "a3" if u * face < 0.3 else "a2"
    c.part(spout, "w1")
    c.part({**nut, **cap}, "w1")
    tipx, tipy = bx + (6.6 * ca * face + 1.9 * sa), by + (6.6 * sa * face - 1.9 * ca)
    for i, (ox, oy) in enumerate(drops or ()):
        x, y = int(tipx + ox * face), int(tipy + oy)
        c.part({(x, y): "b3", (x, y + 1): "b2"}, "b1")
    return tipx, tipy

def rod(c, hx, hy, deg, length=13.0, bend=0.0):
    """A twig rod. Returns the tip; the mod draws the line and the bobber."""
    a = math.radians(deg)
    cells, tip = {}, (hx, hy)
    for i in range(int(length * 4) + 8):
        t = (i - 8) / 4
        b = bend * max(0, t / length) ** 2
        x, y = hx + math.cos(a) * t + b * 0.2, hy - math.sin(a) * t + b
        cells[(int(math.floor(x)), int(math.floor(y)))] = "w3" if int(t) % 4 else "w2"
        if t < 2.5:
            cells[(int(math.floor(x)), int(math.floor(y)) + 1)] = "w2"
        tip = (x, y)
    c.part(cells, "w1")
    return tip

def seeds(c, pts):
    for (x, y) in pts:
        c.part({(x, y): "y2"}, "y1")

# ---------------- little symbols ----------------

SYMBOLS = {
    "heart": ("m2", ["x.x", "xxx", ".x."]), "bigheart": ("m2", ["xx.xx", "xxxxx", ".xxx.", "..x.."]),
    "z": ("s4", ["xxx", ".x.", "xxx"]), "Z": ("s4", ["xxxx", "..x.", ".x..", "xxxx"]),
    "!": ("y2", ["xx", "xx", "xx", "..", "xx"]), "?": ("y2", ["xxx", "..x", ".x.", "...", ".x."]),
    "note": ("b3", [".xx", ".x.", ".x.", "xx.", "xx."]), "star": ("y2", [".x.", "xxx", ".x."]),
    "spark": ("y2", ["x"]), "drop": ("b3", [".x", "xx", "xx"]), "tear": ("b2", ["x", "x"]), "puff": ("s4", ["xx", "xx"]),
}

def symbol(c, name, x, y):
    col, rows = SYMBOLS[name]
    cells = {(int(x) + i, int(y) + j): col for j, row in enumerate(rows) for i, ch in enumerate(row) if ch == "x"}
    if name == "tear":
        for (i, j) in cells:
            c.put(i, j, col)
        return
    c.part(cells, "e")

# ---------------- one frame ----------------

def make_tool(c, t):
    k = t["kind"]
    if k in ("axe", "pick", "hoe", "sickle"):
        return tool(c, k, t["x"], t["y"], t["deg"], t.get("k", 1.0))
    if k == "can":
        return can(c, t["x"], t["y"], t["deg"], 1, t.get("drops"))
    if k == "rod":
        return rod(c, t["x"], t["y"], t["deg"], t["n"], t["bend"])
    if k == "seeds":
        return seeds(c, t["pts"])

def frame(view, hands, feet=None, dy=0, squash=0, lean=0.0, dx=0.0, sway=0.0, eyes="happy", mouth="smile",
          tool=None, front=True, extra=(), sit=False, empty=False):
    """hands: [(x, y, front?)]; feet: [(x, lift)]; tool: a dict for make_tool; extra: [(symbol, x, y)]."""
    c = Canvas()
    # whole and half pixels only, so outlines stay calm between frames
    dy, squash, lean, sway = round(dy), round(squash * 2) / 2, round(lean * 2) / 2, round(sway)
    hands = [(round(x * 2) / 2, round(y * 2) / 2, z) for x, y, z in hands]
    b = Body(view, dy, squash, lean, round(dx))
    if feet is None:
        feet = [(11.5, 0), (20.5, 0)] if view != "side" else [(12.0, 0), (19.5, 0)]
    def sh(h):
        low = 3.6 if h[1] > b.cy + 1 else 1.2
        if view == "side":
            return b.axis(b.cy) + (4.5 if not h[2] else -1.5 if h[0] < b.cx else 1.0), b.cy + low
        return b.axis(b.cy) + (1 if h[0] > b.cx else -1) * (b.rx - 1.8), b.cy + low
    tip = None
    if tool and not empty and not front:
        tip = make_tool(c, tool)
    for h in hands:
        if not h[2]:
            arm(c, b, sh(h), h[:2], False)
    if not sit:
        for f in feet:
            foot(c, *f)
    b.draw(c)
    sprout(c, b, sway)
    b.eyes(c, eyes)
    b.mouth(c, mouth)
    if sit:
        for f in feet:
            foot(c, *f)
    if tool and not empty and front:
        tip = make_tool(c, tool)
    for h in hands:
        if h[2]:
            arm(c, b, sh(h), h[:2])
    for e in extra:
        symbol(c, *e)
    return c.image(), tip

# ---------------- timing: key poses and the frames between them ----------------

def lerp(a, b, t):
    return a + (b - a) * t

def between(a, b, t):
    """A frame between two key poses; faces and symbols switch halfway."""
    near = a if t < 0.5 else b
    out = dict(near)
    for k, d in (("dy", 0), ("squash", 0), ("lean", 0.0), ("dx", 0.0), ("sway", 0.0)):
        out[k] = lerp(a.get(k, d), b.get(k, d), t)
    if len(a["hands"]) == len(b["hands"]):
        out["hands"] = [(lerp(p[0], q[0], t), lerp(p[1], q[1], t), n[2]) for p, q, n in zip(a["hands"], b["hands"], near["hands"])]
    if a.get("feet") and b.get("feet"):
        out["feet"] = [(lerp(p[0], q[0], t), lerp(p[1], q[1], t)) for p, q in zip(a["feet"], b["feet"])]
    ta, tb = a.get("tool"), b.get("tool")
    if ta and tb and ta["kind"] == tb["kind"] and "x" in ta:
        out["tool"] = {k: (lerp(ta[k], tb[k], t) if isinstance(ta[k], (int, float)) and k in tb else v) for k, v in near["tool"].items()}
    return out

EASE = {"io": lambda t: t * t * (3 - 2 * t), "in": lambda t: t * t, "out": lambda t: 1 - (1 - t) * (1 - t), "": lambda t: t}

def seq(*keys):
    """keys: (pose, ms, frames to add before the next key, ease). Returns [(pose, ms)]."""
    out = []
    for i, (spec, ms, n, ease) in enumerate(keys):
        out.append((spec, ms))
        nxt = keys[(i + 1) % len(keys)][0]
        for k in range(1, n + 1):
            out.append((between(spec, nxt, EASE[ease](k / (n + 1))), 45))
    return out

def rest(view, **k):
    z = view == "down"
    h = [(21.0, 21.8, False), (12.5, 23.2, True)] if view == "side" else [(5.5, 22.2, z), (26.5, 22.2, z)]
    return dict(hands=h, **k)

# ---------------- everyday poses (three directions) ----------------

def idle(view):
    out = []
    for i in range(16):                                # two breaths; a blink in the second
        b = (1 - math.cos(2 * math.pi * i / 8)) / 2
        k = rest(view, squash=b, sway=3 * math.sin(2 * math.pi * i / 8))
        k["hands"] = [(x, y + 0.7 * b, z) for x, y, z in k["hands"]]
        if i in (11, 12):
            k["eyes"] = "shut"
        out.append((k, 120))
    return out

def stride(view, n=12, carry=False):
    out = []
    for i in range(n):
        p = 2 * math.pi * i / n
        bob = -1 if abs(math.sin(p)) > 0.6 else 0
        sway = 7 * math.sin(p + 0.8)
        if view == "side":
            feet = [(17.0 + 4.0 * math.cos(p + math.pi), 1.7 * max(0, math.sin(p))),
                    (14.6 + 4.0 * math.cos(p), 1.7 * max(0, -math.sin(p)))]
            hands = [(24.2 + 2.2 * math.cos(p), 21.8 + bob, False), (13.0 - 3.0 * math.cos(p), 23.2 + bob - abs(math.cos(p)), True)]
            if carry:
                hands = [(24.5, 9.5 + bob, False), (7.5, 10.0 + bob, True)]
            k = dict(hands=hands, feet=feet, dy=bob, lean=0.0 if carry else 1.2, sway=sway)
        else:
            feet = [(11.5, 2.4 * max(0, math.sin(p))), (20.5, 2.4 * max(0, -math.sin(p)))]
            z = view == "down"
            hands = [(5.5, 22.0 + bob + 1.3 * math.sin(p), z), (26.5, 22.0 + bob - 1.3 * math.sin(p), z)]
            if carry:
                hands = [(6.5, 10.0 + bob, z), (25.5, 10.0 + bob, z)]
            k = dict(hands=hands, feet=feet, dy=bob, sway=sway, lean=0.8 * math.sin(p))
        out.append((dict(mouth="smile" if carry else "open", **k), 50))
    return out

def swing(view, name):
    """Wind up, over the top, hit (the HIT frame), settle."""
    low = {"axe": 0, "pick": -8, "hoe": -14}[name]
    hit = {"axe": 23.0, "pick": 21.8, "hoe": 22.5}[name]
    if view == "side":
        keys = [((24.5, hit - 1), 22, dict(lean=0.5, eyes="dot")),
                ((10.5, 12.5), 128, dict(lean=-1.6, eyes="shut", mouth="line", sway=-8)),
                ((19.5, 9.5), 78, dict(dy=-1, eyes="shut", mouth="line", sway=-4)),
                ((28.0, hit), -10 + low, dict(lean=2.2, squash=1.5, eyes="effort", mouth="oh", sway=14)),
                ((27.0, hit - 1.5), low + 2, dict(lean=1.4, squash=0.5, mouth="open", sway=-6))]
        f = True
    else:
        up = view == "up"
        keys = [((26.0, 19.0), 20 if up else -40, dict(eyes="dot")),
                ((26.5, 14.0), 62, dict(lean=1.0, eyes="shut", mouth="line", sway=-6)),
                ((24.0, 8.5), 84, dict(dy=-1, eyes="shut", mouth="line", sway=-3)),
                ((25.5, 19.5), 28, dict(squash=1.5, lean=0.6, sway=8)) if up else ((26.0, 20.0), -84, dict(squash=1.5, lean=-0.6, eyes="effort", mouth="oh", sway=8)),
                ((25.5, 18.5), 34, dict(squash=0.5, sway=-5)) if up else ((26.0, 19.0), -72, dict(squash=0.5, mouth="open", sway=-5))]
        f = view == "down"
    specs = []
    for (x, y), deg, k in keys:
        a = math.radians(deg)
        kk = 1.0 if view == "side" else 0.85 if deg < -20 else 0.9
        hands = [(x, y, False), (x - 3.4 * math.cos(a), y + 3.4 * math.sin(a), True)] if view == "side" else [(x, y, f), (5.5, 22.2 - (y < 15), f)]
        specs.append(dict(hands=hands, front=f, tool=dict(kind=name, x=x, y=y, deg=deg, k=kk), **k))
    return seq((specs[0], 70, 2, "io"), (specs[1], 90, 1, "io"), (specs[2], 45, 1, "in"), (specs[3], 100, 0, ""), (specs[4], 70, 1, "io"))

def cut(view):
    if view == "side":
        keys = [((9.5, 21.5), 150, dict(lean=-1.0, eyes="shut", mouth="line", sway=-8)),
                ((26.0, 22.5), -18, dict(lean=1.6, squash=1, eyes="effort", mouth="oh", sway=12)),
                ((26.0, 18.0), 28, dict(lean=1.0, mouth="open", sway=5))]
    elif view == "down":
        keys = [((26.5, 20.5), 40, dict(lean=1.0, eyes="shut", mouth="line", sway=-8)),
                ((20.5, 24.5), -146, dict(squash=1, eyes="effort", mouth="oh", sway=10)),
                ((6.0, 21.5), -195, dict(lean=-1.0, mouth="open", sway=8))]
    else:
        keys = [((26.5, 20.5), 20, dict(lean=1.0, sway=-8)), ((25.5, 17.5), 62, dict(squash=1, sway=10)), ((25.0, 14.0), 96, dict(lean=-0.5, sway=8))]
    f = view != "up"
    out = []
    for (x, y), deg, k in keys:
        hands = [(25.0, 20.5, False), (x, y, True)] if view == "side" else [(x, y, f), ((5.5, 22.2, f) if x > 12 else (26.5, 22.2, f))]
        out.append(dict(hands=hands, front=f, tool=dict(kind="sickle", x=x, y=y, deg=deg), **k))
    return [(out[0], 90), (between(out[0], out[1], 0.3), 40) if view != "side" else (dict(out[0], lean=0.0, sway=-2), 40),
            (out[1], 80), (between(out[1], out[2], 0.5), 45) if view != "down" else (dict(out[1], squash=0.5), 45), (out[2], 130)]

def water(view):
    x, y, f = {"side": (27.0, 17.5, True), "down": (26.0, 18.0, True), "up": (26.0, 16.5, False)}[view]
    other = {"side": (12.0, 23.2, True), "down": (5.5, 22.2, True), "up": (5.5, 22.2, False)}[view]
    def k(t, drops=None, **o):
        return dict(hands=[(x, y + (t > 12), f), other], front=f, tool=dict(kind="can", x=x, y=y + (t > 12), deg=t, drops=drops),
                    lean=1.2 * t / 26, sway=5 * t / 26, **o)
    return [(k(0), 80), (k(13), 60), (k(26, [(0, 1)], mouth="open"), 80), (k(26, [(0, 1), (1, 4)], mouth="open"), 90),
            (k(26, [(1, 3), (-1, 5)], mouth="open"), 90), (k(26, [(0, 2), (1, 5)], mouth="open"), 90), (k(13), 60), (k(0), 80)]

def pick_up(view):
    z = view != "up"
    if view == "side":
        a = dict(hands=[(25.0, 26.5, False), (21.5, 27.0, True)], squash=2, lean=2.4, sway=-12, eyes="dot", mouth="oh")
        b = dict(hands=[(27.0, 22.5, False), (23.0, 25.0, True)], sway=8, mouth="open")
        s0 = dict(hands=[(24.0, 22.5, False), (16.0, 24.5, True)], eyes="dot")
    else:
        a = dict(hands=[(12.0, 27.0, z), (20.0, 27.0, z)], squash=2, sway=-8, eyes="dot", mouth="oh")
        b = dict(hands=[(12.5, 25.6, z), (19.5, 25.6, z)], sway=8, mouth="open")
        s0 = dict(hands=[(8.0, 24.5, z), (24.0, 24.5, z)], eyes="dot")
    return [(s0, 50), (between(s0, a, 0.5), 50), (a, 110), (between(a, b, 0.5), 50), (dict(b, dy=-1), 60), (b, 110)]

def sow(view):
    """Scatter seeds, fertiliser or paving."""
    z = view != "up"
    p = [(30, 22), (32, 25), (28, 26)] if view == "side" else [(30, 22), (27, 25), (32, 26)]
    if view == "side":
        a = dict(hands=[(25.0, 22.0, False), (19.0, 25.0, True)])
        b = dict(hands=[(25.0, 22.0, False), (26.5, 19.0, True)], lean=1.2, sway=8, mouth="open")
    else:
        a = dict(hands=[(5.5, 22.2, z), (22.5, 25.0, z)])
        b = dict(hands=[(5.5, 22.2, z), (27.0, 18.5, z)], lean=0.8, sway=8, mouth="open")
    q = [(x + (1 if i else 0), y + 1 + i) for i, (x, y) in enumerate(p)][:2]
    return [(a, 90), (between(a, b, 0.5), 50), (dict(b, tool=dict(kind="seeds", pts=p)), 90), (dict(b, tool=dict(kind="seeds", pts=q)), 80), (between(b, a, 0.5), 60)]

def fishing():
    """Five short clips: cast back, cast forward, wait, bite, reel."""
    def keys(view):
        if view == "side":
            return [((26.0, 21.5), 50, 0, {}), ((13.0, 12.5), 140, 0, dict(lean=-1.4, eyes="shut", mouth="line", sway=-8)),
                    ((28.0, 19.5), 18, 0, dict(lean=1.8, mouth="open", sway=10)), ((27.5, 22.0), 42, 0, dict(eyes="dot")),
                    ((27.5, 21.0), 36, 5, dict(lean=1.0, eyes="wide", mouth="oh", dy=-1, sway=10)),
                    ((26.0, 21.5), 62, 4, dict(lean=-1.6, eyes="effort", mouth="open", squash=1, sway=-8))]
        if view == "down":
            return [((26.0, 20.0), 30, 0, {}), ((25.5, 13.0), 50, 0, dict(lean=0.8, eyes="shut", mouth="line", sway=-8)),
                    ((26.0, 21.0), -28, 0, dict(lean=-0.4, mouth="open", sway=8)), ((26.0, 22.0), 14, 0, dict(eyes="dot")),
                    ((26.0, 21.0), 8, 5, dict(eyes="wide", mouth="oh", dy=-1, sway=8)),
                    ((26.0, 19.5), 48, 4, dict(eyes="effort", mouth="open", squash=1, sway=-6))]
        return [((25.5, 18.0), 60, 0, {}), ((26.0, 14.0), 40, 0, dict(lean=0.8, sway=-8)), ((25.5, 17.0), 70, 0, dict(sway=8)),
                ((25.5, 19.0), 58, 0, {}), ((25.5, 18.5), 52, 4, dict(dy=-1, sway=8)), ((25.5, 18.0), 74, 4, dict(squash=1, sway=-6))]
    def spec(view, key):
        (x, y), deg, bend, k = key
        f, a = view != "up", math.radians(deg)
        hands = [(x, y, False), (x - 3.2 * math.cos(a), y + 3.2 * math.sin(a), True)] if view == "side" else [(x, y, f), (5.5, 22.2, f)]
        n = 13.0 if view == "side" else 10.0
        if math.cos(a) > 0:
            n = min(n, (37.5 - x) / math.cos(a))
        if math.sin(a) > 0:
            n = min(n, (y + 6.0) / math.sin(a))
        return dict(hands=hands, front=f, tool=dict(kind="rod", x=x, y=y, deg=deg, n=n, bend=bend), **k)
    def clip(i):
        def make(view):
            s = [spec(view, k) for k in keys(view)]
            if i == 0:
                return [(between(s[0], s[1], 0.4), 70), (between(s[0], s[1], 0.8), 70), (s[1], 130)]
            if i == 1:
                return [(between(s[1], s[2], 0.5), 45), (s[2], 160), (between(s[2], s[3], 0.5), 70), (s[3], 130)]
            if i == 2:
                out = []
                for j in range(12):
                    b = (1 - math.cos(2 * math.pi * j / 6)) / 2
                    o = dict(s[3], squash=b, sway=3 * math.sin(2 * math.pi * j / 6))
                    o["eyes"] = "shut" if j == 8 else o.get("eyes", "dot")
                    out.append((o, 170))
                return out
            if i == 3:
                return [(s[4], 70), (dict(s[4], dy=0, sway=4, tool=dict(s[4]["tool"], bend=3)), 70)]
            return [(s[5], 80), (dict(s[5], lean=s[5].get("lean", 0) - 0.5, squash=0.5), 80), (between(s[5], s[3], 0.3), 80)]
        return make
    return [("fish_back", clip(0)), ("fish_cast", clip(1)), ("fish_wait", clip(2)), ("fish_bite", clip(3)), ("fish_reel", clip(4))]

# ---------------- expressions (always facing the viewer) ----------------

L0, R0 = (5.5, 22.2, True), (26.5, 22.2, True)
def D(l=L0, rr=R0, **k):
    return dict(hands=[(*l[:2], True), (*rr[:2], True)], **k)

def e_cheer(_):
    c, u = D(squash=1.5, mouth="open"), D((5.0, 12.5), (27.0, 12.5), feet=[(12.5, 1.6), (19.5, 1.6)], dy=-2, sway=8, mouth="big")
    return [(c, 90), (between(c, u, 0.6), 45), (u, 110), (dict(u, sway=-6), 110), (between(u, c, 0.6), 45), (c, 80)] * 2

def e_wave(_):
    a, b = D(rr=(27.5, 13.5), mouth="open", sway=3), D(rr=(30.0, 15.0), mouth="open", sway=-3, lean=-0.5)
    return [(between(D(), a, 0.5), 60)] + [(a, 90), (between(a, b, 0.5), 60), (b, 90), (between(b, a, 0.5), 60)] * 3 + [(between(a, D(), 0.5), 60)]

def e_laugh(_):
    a, b = D((11.0, 25.5), (21.0, 25.5), mouth="big", squash=1.5, sway=5), D((11.0, 24.5), (21.0, 24.5), mouth="big", dy=-1, sway=-5)
    return [(a, 90), (between(a, b, 0.5), 50), (b, 90), (between(b, a, 0.5), 50)] * 3

def e_love(_):
    out = []
    for i in range(12):
        b = math.sin(2 * math.pi * i / 6)
        ex = [("bigheart", 25, 4 - i % 6)] if i % 6 < 4 else [("heart", 27, 1)]
        if 3 <= i % 12 <= 8:
            ex.append(("heart", 3, 7 - (i - 3) // 2))
        out.append((D((12.5, 25.0), (19.5, 25.0), eyes="heart", mouth="open", lean=0.8 * b, sway=5 * b, extra=ex), 90))
    return out

def e_surprise(_):
    u = D((4.5, 17.0), (27.5, 17.0), feet=[(11.5, 2), (20.5, 2)], dy=-2, eyes="wide", mouth="oh", sway=9, extra=[("!", 26, 1)])
    d = D((5.0, 19.5), (27.0, 19.5), eyes="wide", mouth="oh", sway=-4, extra=[("!", 26, 2)])
    return [(D(squash=1.5, eyes="wide", mouth="oh"), 60), (u, 90), (u, 70), (d, 130), (dict(d, sway=2), 300)]

def e_puzzled(_):
    out = []
    for i in range(10):
        t = math.sin(2 * math.pi * i / 10)
        out.append((D(rr=(21.5, 24.5), lean=1.6 * t, sway=8 * t, eyes="left" if t < 0 else "right", mouth="wobble", extra=[("?", 26, 2 + (i % 5 < 2))]), 120))
    return out

def e_sleep(_):
    out = []
    for i in range(16):
        b = (1 - math.cos(2 * math.pi * i / 16)) / 2
        ex = [("z", 25, 9 - i // 3)] if i < 8 else [("z", 25, 9 - (i - 8) // 3), ("Z", 28, 4 - (i - 8) // 3)]
        out.append((D((9.0, 25.0 + b), (23.0, 25.0 + b), feet=[(11.0, 0), (21.0, 0)], sit=True, dy=2, squash=0.5 + 1.2 * b, sway=-10 + 3 * b,
                      eyes="shut", mouth="line" if b < 0.5 else "oh", extra=ex), 150))
    return out

def e_yawn(_):
    a = D(eyes="dot", mouth="line")
    b = D((5.0, 13.0), (21.0, 23.5), eyes="shut", mouth="yawn", dy=-1, sway=-6)
    e = D(eyes="shut", squash=1, mouth="smile", sway=4)
    return [(a, 120), (between(a, b, 0.5), 90), (b, 160), (dict(b, sway=-9), 420), (between(b, e, 0.5), 90), (e, 220), (D(eyes="dot"), 160)]

def e_dance(_):
    out = []
    for i in range(16):
        t = math.sin(2 * math.pi * i / 8)
        bob = -1 if abs(t) > 0.8 else 0
        out.append((D((5.0, 16.0 - 4 * t), (27.0, 16.0 + 4 * t), feet=[(11.5, 1.8 * max(0, t)), (20.5, 1.8 * max(0, -t))], dy=bob, lean=1.8 * t, sway=9 * t,
                      squash=1 - abs(t), mouth="open" if i < 8 else "cat", extra=[("note", 29 if i < 8 else 0, 5 - i % 8 // 2)] if i % 8 < 6 else ()), 75))
    return out

def e_sneeze(_):
    w = D((9.0, 22.5), (23.0, 22.5), eyes="shut", mouth="wobble", dy=-1, lean=-1.0, sway=-8)
    a = D((12.5, 25.0), (19.5, 25.0), eyes="effort", mouth="big", squash=2, sway=14, extra=[("puff", 3, 24), ("puff", 27, 24)])
    b = D((12.5, 25.0), (19.5, 25.0), eyes="effort", mouth="oh", squash=1, sway=-8, extra=[("puff", 0, 23), ("puff", 30, 23)])
    return [(D(eyes="shut", mouth="wobble"), 160), (w, 200), (dict(w, sway=-11), 160), (a, 80), (b, 120), (D(eyes="dot", squash=0.5), 150), (D(), 150)]

def e_sad(_):
    out = []
    for i in range(12):
        b = math.sin(2 * math.pi * i / 12)
        tear = [("tear", 10, 19 + i % 6)] if i % 6 < 5 else []
        if (i + 3) % 6 < 5:
            tear.append(("tear", 21, 19 + (i + 3) % 6))
        out.append((D((6.5, 24.0), (25.5, 24.0), eyes="sad", mouth="sad", squash=1 + 0.4 * b, sway=-12 if i % 12 < 6 else -10, extra=tear), 110))
    return out

def e_proud(_):
    out = []
    for i in range(10):
        ex = [("star", 26, 5)] if i % 5 in (1, 2) else [("spark", 27, 6)] if i % 5 in (0, 3) else []
        out.append((D((8.0, 23.0), (24.0, 23.0), eyes="wink" if 2 <= i < 8 else "happy", mouth="cat", dy=-1 if i in (2, 3) else 0, squash=0, sway=4 * math.sin(i), extra=ex), 100))
    return out

def e_shiver(_):
    return [(D((7.5, 26.0), (24.5, 26.0), eyes="effort", mouth="wobble" if i % 2 else "line", squash=1, dx=i % 2, sway=4 if i % 2 else -4), 55) for i in range(16)]

def e_look(_):
    l, rr = D(eyes="left", lean=-0.5, sway=3), D(eyes="right", lean=0.5, sway=-3)
    return [(D(eyes="dot"), 180), (l, 420), (D(eyes="shut"), 90), (rr, 420), (D(eyes="dot"), 160), (D(), 160)]

def e_phew(_):
    a, b = D(rr=(22.5, 12.5), eyes="shut", mouth="open", extra=[("drop", 26, 8)]), D(rr=(12.0, 12.5), eyes="shut", mouth="open", sway=3, extra=[("drop", 28, 12)])
    return [(between(D(), a, 0.5), 60), (a, 120), (between(a, b, 0.5), 80), (b, 120), (between(b, a, 0.5), 80), (a, 120), (D(squash=1.5, mouth="oh", eyes="shut"), 220), (D(mouth="smile"), 150)]

def e_sit(_):
    out = []
    for i in range(16):
        b = (1 - math.cos(2 * math.pi * i / 8)) / 2
        kick = [(11.0, 1.2 * max(0, math.sin(2 * math.pi * i / 8))), (21.0, 1.2 * max(0, -math.sin(2 * math.pi * i / 8)))]
        out.append((D((8.5, 25.0), (23.5, 25.0), feet=kick, sit=True, dy=2, squash=0.5 + 0.5 * b, sway=4 * math.sin(2 * math.pi * i / 8), eyes="shut" if i == 12 else "happy"), 130))
    return out

POSES = [("idle", idle), ("walk", stride), ("carry", lambda v: stride(v, carry=True)),
         ("chop", lambda v: swing(v, "axe")), ("mine", lambda v: swing(v, "pick")), ("till", lambda v: swing(v, "hoe")),
         ("cut", cut), ("water", water), ("pickup", pick_up), ("sow", sow), *fishing()]
FACES = [("cheer", e_cheer), ("wave", e_wave), ("laugh", e_laugh), ("love", e_love), ("surprise", e_surprise), ("puzzled", e_puzzled),
         ("sleep", e_sleep), ("yawn", e_yawn), ("dance", e_dance), ("sneeze", e_sneeze), ("sad", e_sad), ("proud", e_proud),
         ("shiver", e_shiver), ("look", e_look), ("phew", e_phew), ("sit", e_sit)]
# the frame where the work lands; the mod lines it up with the real hit
HITS = {"chop": 7, "mine": 7, "till": 7, "cut": 2, "water": 2, "pickup": 2, "sow": 2}
COLS = 20

if __name__ == "__main__":
    out_png, out_json, preview = sys.argv[1:4]
    made, seen = [], {}
    meta = {"cell": [W, H], "columns": COLS, "scale": 2, "feet": [24, 38],
            "note": "side frames face right; flip for left. tip = rod tip inside the cell. Expressions only have 'down'.",
            "palette": {"green": [PAL[g] for g in G]}, "hits": HITS, "poses": {}}
    total = 0
    for name, fn, views in [(n, f, ("down", "side", "up")) for n, f in POSES] + [(n, f, ("down",)) for n, f in FACES]:
        for view in views:
            rows = []
            for spec, ms in fn(view):
                CLIPPED.clear()
                im, tip = frame(view, **spec)
                if CLIPPED:
                    print(f"clipped: {name} {view} #{len(rows)}", len(CLIPPED), CLIPPED[:3])
                key = im.tobytes()
                if key not in seen:                    # repeated frames are stored once
                    seen[key] = len(made)
                    made.append((im, frame(view, empty=True, **spec)[0]))
                e = {"frame": seen[key], "ms": ms}
                if tip and name.startswith("fish"):
                    e["tip"] = [round(tip[0] + OX), round(tip[1] + OY)]
                rows.append(e)
                total += 1
            meta["poses"].setdefault(name, {})[view] = rows
    n = len(made)
    for k, path in ((0, out_png), (1, out_png.replace(".png", "_empty.png"))):
        sheet = Image.new("RGBA", (COLS * W, (n + COLS - 1) // COLS * H))
        for i, m in enumerate(made):
            sheet.paste(m[k], (i % COLS * W, i // COLS * H))
        sheet.save(path)
    json.dump(meta, open(out_json, "w", encoding="utf-8", newline="\n"), separators=(",", ":"))

    K = 2
    rows = [(p, v) for p, _ in POSES for v in ("down", "side", "up")] + [(p, "down") for p, _ in FACES]
    pv = Image.new("RGBA", (16 * W * K, len(rows) * (H * K + 4)), (88, 130, 72, 255))
    d = ImageDraw.Draw(pv)
    for r_, (p, v) in enumerate(rows):
        y = r_ * (H * K + 4)
        for i, e in enumerate(meta["poses"][p][v][:16]):
            pv.alpha_composite(made[e["frame"]][0].resize((W * K, H * K), 0), (i * W * K, y + 4))
        d.text((4, y + 2), f"{p} / {v}", fill="white")
    pv.save(preview)
    print(total, "frames,", n, "different,", sheet.size)
