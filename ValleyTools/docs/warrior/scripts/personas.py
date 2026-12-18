"""The ten Onionlings' own frames: a dance each, idle fidgets and a small work flourish.

Design: ../design_personalities.md. Everything is drawn by code on the same body as the shared sheet
(ValleyTools/docs/helper_sprites/sprout2.py), so every frame stays on model. No AI images are used.

    python personas.py OUT_PNG OUT_JSON PREVIEW_PNG

The sheet has one row of 20 cells per Onionling (48x40 cells, feet at (24, 38), drawn at 2x), all facing you,
then the poses they all share (talking, weather poses, and walking and standing in the weather in every direction).
It is drawn in the shared green; the mod turns only the six greens to each Onionling's colour, so the
props (lantern, acorn cup, crystal...) keep their own colours.
"""
import colorsys, json, math, os, sys
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "ValleyTools", "docs", "helper_sprites"))
import sprout2 as S
from sprout2 import D, between

W, H, COLS = S.W, S.H, S.COLS

# ---------------- extra colours (none of them is one of the six greens) ----------------

S.PAL.update({
    "y3": (255, 246, 178), "o2": (248, 150, 60), "o1": (200, 96, 40),            # lantern light
    "c3": (232, 204, 255), "c2": (176, 118, 232), "c1": (112, 64, 178), "c0": (62, 32, 110),   # crystal
    "h3": (255, 238, 228), "h2": (250, 184, 172), "h1": (190, 100, 108),          # shell
    "b0": (30, 50, 110), "k": (44, 30, 40),                                        # fish outline, bee stripes
    "f3": (150, 206, 96), "f2": (104, 170, 70), "f1": (66, 124, 58), "f0": (36, 70, 44),       # the big leaf (stays green)
})

S.SYMBOLS.update({
    "breath": ("t4", ["xx", "xx"]), "breath2": ("t4", ["x"]),
    "sR": ("m2", ["x"]), "sB": ("b3", ["x"]), "sP": ("c2", ["x"]), "sO": ("o2", ["x"]), "sW": ("t4", ["x"]),
    "starP": ("c3", [".x.", "xxx", ".x."]), "starB": ("b3", [".x.", "xxx", ".x."]), "starR": ("p2", [".x.", "xxx", ".x."]),
    "glint": ("t4", [".x.", "xxx", ".x."]),
})

# ---------------- props ----------------

def sprite(c, x, y, rows, cmap, line):
    cells = {(int(x) + i, int(y) + j): cmap[ch] for j, row in enumerate(rows) for i, ch in enumerate(row) if ch != "."}
    c.part(cells, line)

def p_lantern(c, x, y, glow=False):
    """Hangs under the hand at (x, y)."""
    x, y = int(x) - 2, int(y) + 1
    sprite(c, x + 1, y, ["tt"], {"t": "t2"}, "t1")
    lit = {"w": "w2", "o": "o2", "y": "y2", "Y": "y3"}
    sprite(c, x, y + 1, ["wwww", "oYYo", "oYYo", "oyyo"] if glow else ["wwww", "oyyo", "oYyo", "ooyo"], lit, "w1")
    sprite(c, x, y + 5, ["wwww"], lit, "w1")

def p_cup(c, x, y, tip=0):
    """Acorn cup of water; (x, y) is its left top."""
    sprite(c, x, y, ["bBBb", "aAAa", ".aa."], {"b": "b2", "B": "b3", "a": "a2", "A": "a3"}, "w1")

def p_crystal(c, x, y):
    sprite(c, x, y, [".L.", "LcC", "LcC", "LcC", ".C."], {"L": "c3", "c": "c2", "C": "c1"}, "c0")

def p_shell(c, x, y):
    sprite(c, x, y, [".hHh.", "hHhHh", "HhHhH", ".hHh."], {"h": "h2", "H": "h3"}, "h1")

def p_bee(c, x, y):
    sprite(c, x, y, [".ww.", "ykyk"], {"w": "t4", "y": "y2", "k": "k"}, "e")

def p_fish(c, x, y):
    """Held by the tail, head up; (x, y) is its left top."""
    sprite(c, x, y, [".BB.", "BBkB", "BWWB", "BWWB", ".BB.", ".bb.", "b..b"], {"B": "b2", "b": "b1", "W": "t4", "k": "k"}, "b0")

def p_crab(c, x, y):
    sprite(c, x, y, ["m...m", ".mMm.", "m.m.m"], {"m": "m2", "M": "p2"}, "m1")

def p_cone(c, x, y):
    sprite(c, x, y, [".W.", "WwW", "wWw", ".w."], {"W": "w3", "w": "w2"}, "w1")

def p_button(c, x, y):
    sprite(c, x, y, ["Bb", "bB"], {"B": "b3", "b": "b2"}, "b1")

def p_mound(c, x, y):
    sprite(c, x, y, [".ww.", "wWWw"], {"W": "w3", "w": "w2"}, "w1")

def p_arms(c, x, y):
    """Folded arms: a sleeve across the chest; the hands go on its ends."""
    c.part({(x + i, y + j): ("g4" if j == 0 else "g2") for i in range(11) for j in range(2)}, "g1")

def p_bigleaf(c, x, y):
    """A big leaf held like an umbrella by the hand at (x, y): a stalk up from the hand, the leaf over the head."""
    x, y = int(x), int(y)
    mid = x - 11
    top = y - 16
    cells = {}
    for i in range(-13, 14):
        drop = int(round((i / 13) ** 2 * 5))
        thick = 3 if abs(i) < 10 else 2
        for j in range(thick):
            cells[(mid + i, top + drop + j)] = "f3" if j == 0 else "f2" if (j == 1 and i % 4) else "f1"
    c.part(cells, "f0")
    c.part({(x - 2 + (1 if j > y - 7 else 0), j): "f1" for j in range(top + 3, y)}, "f0")

def p_canopy(c, x, y, mid, top, left=False):
    """The big leaf as an umbrella: the hand at (x, y) holds the stalk, the leaf's middle is at column `mid`, its top row at
    `top`. left: held on the left of the picture."""
    x, y, mid, top = int(x), int(y), int(mid), int(top)
    cells = {}
    for i in range(-13, 14):
        drop = int(round((i / 13) ** 2 * 5))
        thick = 3 if abs(i) < 10 else 2
        for j in range(thick):
            cells[(mid + i, top + drop + j)] = "f3" if j == 0 else "f2" if (j == 1 and i % 4) else "f1"
    c.part(cells, "f0")
    sx, bend = (x + 1, -1) if left else (x - 2, 1)
    c.part({(sx + (bend if j > y - 7 else 0), j): "f1" for j in range(top + 3, y)}, "f0")

def p_leafbit(c, x, y):
    sprite(c, x, y, ["x"], {"x": "g5"}, "g1")

PROPS = {"lantern": p_lantern, "glow": lambda c, x, y: p_lantern(c, x, y, True), "cup": p_cup, "crystal": p_crystal,
         "shell": p_shell, "bee": p_bee, "fish": p_fish, "crab": p_crab, "cone": p_cone, "button": p_button,
         "mound": p_mound, "leafbit": p_leafbit, "arms": p_arms, "bigleaf": p_bigleaf, "canopy": p_canopy}

_make_tool = S.make_tool
def make_tool(c, t):
    if t["kind"] == "multi":
        for part in t["parts"]:
            make_tool(c, part)
        return
    if t["kind"] != "props":
        return _make_tool(c, t)
    for name, *at in t["items"]:
        PROPS[name](c, *at)
S.make_tool = make_tool

def props(*items):
    return dict(kind="props", items=list(items))

def multi(*parts):
    return dict(kind="multi", parts=list(parts))

# the hand that keeps the tool while the other one does the flourish, as in the first frame of the shared work poses
TOOL_HAND = (26.0, 19.5)
def held(kind, dy=0.0):
    x, y = TOOL_HAND
    if kind == "rod":
        return dict(kind="rod", x=x + 0.5, y=y + 2 + dy, deg=62, n=9.0, bend=0)
    return dict(kind=kind, x=x, y=y + dy, deg=40 if kind == "sickle" else -40, k=1.0 if kind == "sickle" else 0.88)

# ---------------- two more eye moods ----------------

class Body(S.Body):
    def eyes(self, c, mood):
        if mood not in ("half", "grump") or self.view != "down":
            return super().eyes(c, mood)
        left = int(math.floor(self.point(-0.47, 0.06)[0]))
        y = int(round(self.point(-0.47, 0.06)[1]))
        for s in (-1, 1):
            x = left if s < 0 else int(round(2 * self.axis(y))) - 1 - left
            pts = [(-1, 0), (0, 0), (1, 0), (0, 1)] if mood == "half" else [(s, -1), (0, 0), (-s, 1)]
            for ox, oy in pts:
                c.put(x + ox, y + oy, "e")
            for ox, oy, col in ((0, 3, "p2"), (s, 3, "p1"), (0, 4, "p2")):
                c.put(x + s + ox, y + oy, col)
S.Body = Body

# ---------------- a wilted sprout ----------------

DROOP = [False]
BLOW = [None]        # (which way the leaves stream: -1 left, 1 right; flutter in degrees)
_sprout = S.sprout
def sprout(c, b, sway=0.0):
    if BLOW[0]:
        way, flutter = BLOW[0]
        x, top = int(round(b.axis(b.cy - b.ry) - (0.5 if b.view == "side" else 0))), int(round(b.cy - b.ry)) - 3
        c.part({(x - 1, top + 1): "g5", (x, top + 1): "g3", (x - 1, top + 2): "g4", (x, top + 2): "g2"}, "g1")
        for deg, length, width, up in ((197 - flutter * 0.6, 13.0, 1.6, 0.8), (163 + flutter, 11.0, 1.6, -0.6)):
            S.leaf(c, x - 0.5 * way, top + up, deg if way < 0 else 180 - deg, length, width)
        return
    if not DROOP[0]:
        return _sprout(c, b, sway)
    x, top = int(round(b.axis(b.cy - b.ry))), int(round(b.cy - b.ry)) - 3
    c.part({(x - 1, top + 1): "g5", (x, top + 1): "g3", (x - 1, top + 2): "g4", (x, top + 2): "g2"}, "g1")
    for deg, off in ((200 + sway, -0.8), (-20 + sway, 0.8)):
        S.leaf(c, x + off, top + 1.2, deg, 7.0, 2.5)
S.sprout = sprout

# ---------------- helpers ----------------

UP_L, UP_R = (5.0, 12.5), (27.0, 12.5)
OUT_L, OUT_R = (2.5, 17.5), (29.5, 17.5)
BELLY_L, BELLY_R = (12.5, 25.0), (19.5, 25.0)
CROSS_L, CROSS_R = (10.5, 24.5), (21.5, 25.0)
FOLDED = dict(kind="props", items=[("arms", 11, 24)])
HOP = [(12.5, 1.8), (19.5, 1.8)]

def back(l=(5.5, 22.2), r=(26.5, 22.2), **k):
    return dict(view="up", hands=[(*l, False), (*r, False)], **k)

def side(far=(21.0, 21.8), near=(12.5, 23.2), flip=False, **k):
    return dict(view="side", hands=[(*far, False), (*near, True)], flip=flip, **k)

def play(*steps):
    """steps: (spec, ms) -> the list a pose is made of."""
    return list(steps)

# ---------------- the ten ----------------

def pumpkin():
    def lan(x, y, glow=False):
        return props(("glow" if glow else "lantern", x, y))
    d = [
        D(lean=-1.5, eyes="shut", mouth="oh", sway=-5, extra=[("note", -1, 7)]),
        D(lean=-2.5, dx=-1, eyes="shut", mouth="oh", sway=-9, extra=[("note", -3, 4)]),
        D(rr=(29.0, 18.0), mouth="open", tool=lan(29, 18)),
        D(rr=(30.0, 10.5), dy=-1, mouth="big", sway=3, tool=lan(30, 10, True), extra=[("spark", 25, 9), ("spark", 35, 13), ("spark", 34, 6)]),
        D(rr=(31.0, 11.0), lean=1.5, eyes="shut", mouth="oh", sway=5, tool=lan(31, 11, True), extra=[("spark", 26, 8), ("spark", 36, 15)]),
        D(rr=(32.0, 11.5), lean=2.5, dx=1, eyes="shut", mouth="oh", sway=9, tool=lan(32, 11, True), extra=[("spark", 28, 8), ("spark", 37, 11)]),
        D(rr=(29.0, 20.0), squash=2, eyes="shut", tool=lan(29, 20)),
        D(rr=(29.0, 17.0), dy=-2, feet=HOP, mouth="open", sway=-4, tool=lan(29, 16)),
    ]
    pat_a = D(BELLY_L, BELLY_R, eyes="right", squash=0.5)
    pat_b = D((10.5, 24.5), (21.5, 24.5), eyes="right", squash=1.5, mouth="open")
    look = D(rr=(28.5, 17.5), eyes="right", mouth="oh", tool=lan(28, 17))
    warm = D(rr=(28.5, 17.0), eyes="shut", sway=3, tool=lan(28, 17, True), extra=[("spark", 24, 16), ("spark", 34, 20), ("spark", 33, 13)])
    def brush(kind):
        a = D((7.0, 27.0), (26.0, 20.5), squash=2, eyes="dot", sway=-8, tool=held(kind, 1), extra=[("puff", 2, 26)])
        b = D((13.0, 27.0), (26.0, 20.5), squash=2, eyes="shut", sway=8, tool=held(kind, 1), extra=[("puff", 17, 27), ("puff", 5, 24)])
        return play((a, 110), (b, 110), (a, 110), (b, 160))
    return {
        "dance": [(f, 140) for f in d],
        "fidget1": play((pat_a, 260), (pat_b, 160), (pat_a, 160), (pat_b, 160), (pat_a, 700)),
        "fidget2": play((look, 600), (warm, 240), (look, 160), (warm, 700)),
        "flourish": brush("sickle"),          # after weeds (the shared "cut" pose)
        "flourish_chop": brush("axe"),        # after twigs
        "flourish_mine": brush("pick"),       # after stones
        "w_windy": play((look, 400), (d[2], 400)),
        "w_strange": play((d[3], 500), (warm, 500)),
    }

CHIVE_POINT = D(rr=(24.5, 24.0), lean=-0.5, eyes="wink", mouth="big", sway=5)

def chive():
    d = [
        D((7.5, 24.5), (24.5, 24.5), squash=2, eyes="dot", mouth="line", sway=-5),
        D((3.0, 15.0), (29.0, 15.0), dy=-3, feet=HOP, mouth="big", sway=8),
        back((3.0, 15.0), (29.0, 15.0), dy=-3, feet=HOP, sway=-6),
        D((5.0, 20.5), (28.5, 16.5), squash=1.5, lean=2.0, mouth="open", sway=10),
        D((14.0, 25.5), (18.0, 25.5), mouth="big", dy=-1, extra=[("spark", 9, 24), ("spark", 23, 24)]),
        CHIVE_POINT,
    ]
    sniff = D((10.0, 27.0), (22.0, 27.0), squash=2, eyes="dot", mouth="line", sway=-10)
    found = D((13.0, 27.0), (19.0, 27.0), squash=1.5, eyes="wide", mouth="oh", sway=6, extra=[("!", 26, 3)])
    show = D(rr=(28.0, 12.0), dy=-1, mouth="big", sway=5, tool=props(("button", 27, 7)), extra=[("spark", 31, 5), ("spark", 24, 5)])
    tada_a = D((6.5, 10.0), (25.5, 10.0), dy=-2, feet=HOP, mouth="big", sway=6, extra=[("spark", 1, 6), ("spark", 31, 6)])
    tada_b = D((6.5, 10.0), (25.5, 10.0), dy=-1, mouth="big", sway=-4, extra=[("star", -1, 2), ("star", 30, 2)])
    return {
        "dance": [(f, 100) for f in d],
        "fidget1": play((sniff, 300), (found, 240), (show, 500), (dict(show, sway=-3), 300)) ,
        "flourish": play((tada_a, 120), (tada_b, 260)),
        "catch": play((D((4.0, 17.5), (28.0, 17.5), mouth="yawn", lean=-0.5, sway=-4, extra=[("drop", 15, 9)]), 360),
                      (D((4.0, 17.5), (28.0, 17.5), mouth="yawn", lean=-0.5, sway=-4, extra=[("drop", 15, 13)]), 160),
                      (D((5.0, 13.0), (27.0, 13.0), dy=-2, feet=HOP, mouth="cat", sway=6, extra=[("spark", 30, 8)]), 420)),
    }

def bluebell():
    front = dict(tool=props(("cup", 14, 24)))
    held = lambda **k: D((12.5, 26.0), (19.5, 26.0), **front, **k)
    d = [
        held(),
        side((26.5, 21.5), (23.5, 22.5), tool=props(("cup", 25, 18)), sway=5),
        D(rr=(28.0, 13.0), mouth="open", dy=-1, sway=4, tool=props(("cup", 26, 9)), extra=[("drop", 23, 3)]),
        back(sway=-4, extra=[("drop", 16, -6)]),
        side((26.5, 21.5), (23.5, 22.5), flip=True, tool=props(("cup", 25, 18)), sway=5, extra=[("drop", 30, 1)]),
        D((4.0, 13.0), mouth="big", dy=-1, sway=-4, tool=props(("cup", 2, 9)), extra=[("drop", 3, 4)]),
        held(squash=2, eyes="shut"),
        held(dy=-1, sway=12, mouth="open"),
    ]
    stand = held(squash=1, sway=3)
    peek = D(rr=(28.0, 20.0), eyes="right", mouth="oh", lean=0.5, tool=props(("cup", 26, 16)))
    hop_up = D(rr=(28.0, 20.0), eyes="wide", mouth="oh", sway=4, tool=props(("cup", 26, 16)), extra=[("drop", 27, 9)])
    hop_in = D(rr=(28.0, 20.0), mouth="open", sway=-3, tool=props(("cup", 26, 16)), extra=[("drop", 27, 12)])
    pour = D(rr=(26.0, 18.0), mouth="open", lean=0.5, sway=5, tool=dict(kind="can", x=26.0, y=18.0, deg=10, drops=[(2, -4)]), extra=[("spark", 37, 25)])
    return {
        "dance": [(f, 130) for f in d],
        "stand": play((d[0], 420), (stand, 420)),
        "fidget1": play((peek, 500), (hop_up, 150), (hop_in, 150), (peek, 300)),
        "flourish": play((pour, 180)),
        "w_wet": play((d[2], 320), (d[5], 320)),
        "w_rough": play((held(eyes="sad", mouth="sad", squash=1), 500), (held(eyes="sad", mouth="sad", squash=1, dx=1, sway=3), 120)),
        "w_hot": play((peek, 500), (hop_in, 300)),
    }

HONEY_PETALS = D(OUT_L, OUT_R, mouth="open")

def honey():
    d = [
        HONEY_PETALS,
        side((27.0, 15.5), (5.5, 16.5), sway=5, mouth="open"),
        back(OUT_L, OUT_R, sway=-3),
        side((27.0, 15.5), (5.5, 16.5), flip=True, sway=5, mouth="open"),
        D(UP_L, UP_R, dy=-1, mouth="big", sway=4, extra=[("spark", 1, 6), ("spark", 31, 6)]),
        D((4.5, 11.5), (27.5, 11.5), dy=-3, feet=HOP, mouth="big", sway=-6, extra=[("star", -1, 3), ("star", 30, 3)]),
        D((8.5, 22.0), (23.5, 22.0), squash=1, eyes="shut", sway=3),
        D(OUT_L, OUT_R, mouth="open", sway=7, dy=-1),
    ]
    near = D(eyes="right", mouth="oh", tool=props(("bee", 28, 5)))
    still = D(eyes="shut", squash=0.5, tool=props(("bee", 22, 1)))
    off = D(rr=(28.0, 14.0), mouth="open", sway=4, tool=props(("bee", 30, -2)))
    sniff = D((11.5, 27.0), (20.5, 27.0), squash=2, eyes="shut", mouth="oh", sway=8)
    cheek = D((20.5, 23.5), (24.0, 21.0), lean=1.5, eyes="shut", sway=6, extra=[("heart", 29, 12)])
    return {
        "dance": [(f, 120) for f in d],
        "fidget1": play((near, 400), (still, 900), (dict(still, sway=3), 500), (off, 400)),
        "flourish": play((sniff, 220), (cheek, 320)),
        "w_hot": play((d[0], 320), (d[7], 320)),
    }

RADISH_CROSS = D(CROSS_L, CROSS_R, eyes="grump", mouth="line", tool=FOLDED)

def radish():
    d = [
        RADISH_CROSS,
        D(CROSS_L, CROSS_R, eyes="grump", mouth="line", lean=-1.5, feet=[(11.0, 2.6), (20.5, 0)], sway=-8, tool=FOLDED),
        D(CROSS_L, CROSS_R, eyes="grump", mouth="line", lean=1.5, feet=[(11.5, 0), (21.0, 2.6)], sway=8, tool=FOLDED),
        dict(view="up", hands=[], sway=-5, dy=-1),
        D((3.0, 17.0), (29.0, 17.0), dy=-1, sway=4),
        D(CROSS_L, CROSS_R, eyes="left", mouth="wobble", sway=-6, tool=FOLDED),
    ]
    tap = D(CROSS_L, CROSS_R, eyes="grump", mouth="line", feet=[(11.5, 0), (20.5, 1.4)], tool=FOLDED)
    flex_a = D((4.0, 14.5), (28.0, 14.5), eyes="effort", mouth="line", squash=1)
    flex_b = D((5.5, 11.0), (26.5, 11.0), eyes="effort", mouth="cat", dy=-1, sway=6, extra=[("spark", 1, 8), ("spark", 31, 8)])
    shy = D(CROSS_L, CROSS_R, eyes="right", mouth="line", sway=-4, tool=FOLDED, extra=[("drop", 26, 9)])
    spit = D((14.0, 26.0), (18.0, 26.0), eyes="grump", mouth="oh", sway=6, tool=dict(kind="axe", x=30.5, y=19.0, deg=-90, k=0.88), extra=[("puff", 8, 24), ("puff", 22, 24)])
    nod = D(rr=(26.0, 20.5), eyes="shut", mouth="line", squash=2, sway=10, tool=held("axe", 1))
    return {
        "dance": [(f, 150) for f in d],
        "stand": play((d[0], 260), (tap, 130), (d[0], 130), (tap, 130)),
        "fidget1": play((flex_a, 200), (flex_b, 500), (flex_a, 160), (shy, 800)),
        "flourish": play((spit, 220), (nod, 240)),
        "w_wet": play((shy, 700), (d[0], 300)),
        "w_rough": play((flex_a, 200), (flex_b, 320), (flex_a, 200), (flex_b, 320)),
    }

def juniper():
    d = [
        D(eyes="shut"),
        D((3.0, 18.5), (29.0, 18.5), eyes="shut"),
        D((4.0, 11.5), (26.0, 11.5), eyes="shut", lean=-1.5, sway=-8),
        D((6.0, 11.5), (28.0, 11.5), eyes="shut", lean=1.5, sway=8),
        D(UP_L, UP_R, dy=-1, mouth="open", sway=12, tool=props(("leafbit", 0, 4), ("leafbit", 30, 8), ("leafbit", 26, 0), ("leafbit", 4, 10))),
        side((24.5, 9.5), (7.5, 10.0), sway=-6, tool=props(("leafbit", 30, 14), ("leafbit", 2, 16))),
        D((3.5, 17.0), (28.5, 17.0), eyes="shut", sway=4),
        D((8.0, 24.5), (24.0, 24.5), squash=2.5, eyes="shut", sway=10),
    ]
    breath = D(eyes="shut", squash=1, sway=3)
    hold = D(rr=(28.0, 18.0), eyes="right", tool=props(("cone", 27, 12)))
    crouch = D((7.0, 24.5), (26.5, 26.0), squash=2, eyes="dot", sway=6, tool=props(("cone", 29, 25)))
    pat = D((7.0, 24.5), (28.5, 25.5), squash=2, eyes="shut", sway=-4, tool=props(("mound", 28, 27)), extra=[("spark", 33, 23)])
    bow = D((13.5, 25.5), (26.0, 20.5), squash=2.5, eyes="shut", mouth="line", sway=12, tool=held("axe", 1))
    seed = D((4.5, 26.0), (26.0, 20.5), squash=1.5, eyes="happy", sway=-5, tool=multi(held("axe", 1), dict(kind="seeds", pts=[(0, 28)])))
    return {
        "dance": [(f, 160) for f in d],
        "stand": play((d[0], 520), (breath, 520)),
        "fidget1": play((hold, 600), (crouch, 260), (pat, 180), (crouch, 140), (pat, 500)),
        "flourish": play((bow, 380), (seed, 260)),
        "w_rough": play((d[1], 450), (d[6], 450)),
        "w_windy": play((d[2], 380), (d[3], 380)),
        "w_strange": play((d[0], 300), (d[7], 800)),
    }

def amethyst():
    hug = props(("crystal", 15, 23))
    d = [
        D(lean=-1.5, eyes="shut", sway=-6),
        D((13.0, 26.5), (19.0, 26.5), eyes="half", mouth="oh", tool=hug, extra=[("sP", 3, 19), ("sP", 28, 17)]),
        D((5.0, 19.0), (27.0, 19.0), eyes="right", mouth="oh", tool=props(("crystal", 29, 9)), extra=[("sP", 27, 15), ("sP", 33, 8)]),
        back((6.0, 17.0), (26.0, 17.0), sway=4, tool=props(("crystal", 28, 2)), extra=[("starP", 32, 7), ("sP", 25, 0)]),
        D(rr=(28.5, 12.0), dy=-1, mouth="open", sway=-3, tool=props(("crystal", 27, 5)), extra=[("starP", 32, 3)]),
        D((13.0, 26.5), (19.0, 26.5), eyes="shut", mouth="cat", squash=1, tool=hug, extra=[("heart", 26, 10)]),
        D(rr=(21.0, 23.5), eyes="shut", mouth="yawn", sway=-6),
        D(lean=1.5, eyes="shut", sway=6),
    ]
    drowsy_a = D(eyes="half", mouth="line")
    drowsy_b = D(eyes="half", mouth="line", squash=1, sway=3)
    droop = D((6.5, 23.5), (25.5, 23.5), eyes="shut", mouth="line", squash=2, lean=1.5, sway=-12, extra=[("z", 26, 7)])
    jerk = D((4.5, 18.0), (27.5, 18.0), dy=-2, feet=HOP, eyes="wide", mouth="oh", sway=9, extra=[("!", 27, 1)])
    admire = D(rr=(28.0, 18.0), eyes="right", mouth="oh", tool=props(("crystal", 27, 11)))
    shine = D(rr=(28.0, 17.5), eyes="shut", tool=props(("crystal", 27, 11)), extra=[("starP", 32, 9), ("sP", 24, 12), ("sP", 33, 16)])
    hum = D(rr=TOOL_HAND, eyes="shut", mouth="oh", sway=4, tool=held("pick"), extra=[("note", 0, 8), ("glint", 1, 25)])
    return {
        "dance": [(f, 150) for f in d],
        "stand": play((drowsy_a, 520), (drowsy_b, 520)),
        "fidget1": play((drowsy_b, 400), (droop, 1100), (jerk, 160), (drowsy_a, 500)),
        "fidget2": play((admire, 600), (shine, 220), (admire, 160), (shine, 600)),
        "flourish": play((hum, 260)),
        "w_rough": play((drowsy_b, 400), (droop, 1300)),
    }

CORAL_PINCERS = D((4.0, 12.0), (28.0, 12.0), mouth="open")

def coral():
    d = [
        CORAL_PINCERS,
        D((7.5, 10.5), (24.5, 10.5), dy=-1, mouth="big", sway=4),
        D((3.0, 12.0), (27.0, 12.0), dx=-2, lean=-1.0, feet=[(9.0, 0), (18.5, 1.6)], mouth="open", sway=-6),
        D((5.0, 12.0), (29.0, 12.0), dx=2, lean=1.0, feet=[(13.5, 1.6), (23.0, 0)], mouth="open", sway=6),
        D((4.0, 17.0), (28.5, 10.0), lean=2.0, squash=1, mouth="cat", sway=10),
        back((4.0, 12.0), (28.0, 12.0), sway=-6, dy=-1),
        D(rr=(28.5, 11.0), dy=-1, mouth="big", sway=4, tool=props(("shell", 26, 5)), extra=[("spark", 32, 3), ("spark", 24, 3)]),
        D((7.5, 24.0), (30.0, 9.0), lean=-2.0, eyes="shut", mouth="cat", sway=-8, extra=[("starR", 33, 4)]),
    ]
    shuf_a = D((4.0, 19.0), (27.0, 19.0), dx=-1, lean=-0.5, feet=[(10.0, 0), (19.5, 1.2)], sway=-4)
    shuf_b = D((5.0, 19.0), (28.0, 19.0), dx=1, lean=0.5, feet=[(12.5, 1.2), (22.0, 0)], sway=4)
    ear = D(rr=(27.0, 18.5), eyes="dot", lean=1.0, tool=props(("shell", 25, 13)))
    listen = D(rr=(27.0, 18.5), eyes="shut", lean=1.5, mouth="line", sway=5, tool=props(("shell", 25, 13)), extra=[("note", 33, 8)])
    gasp = D(rr=(27.0, 18.0), eyes="wide", mouth="big", dy=-1, sway=-5, tool=props(("shell", 25, 13)), extra=[("!", 2, 3)])
    bye = D(rr=(28.5, 13.5), mouth="open", sway=-4, tool=props(("crab", 31, 27)))
    bye_b = D(rr=(30.5, 14.5), mouth="open", sway=4, lean=-0.5, tool=props(("crab", 33, 27)))
    return {
        "dance": [(f, 110) for f in d],
        "stand": play((shuf_a, 260), (shuf_b, 260)),
        "fidget1": play((ear, 400), (listen, 900), (gasp, 500)),
        "flourish": play((bye, 150), (bye_b, 150), (bye, 150), (bye_b, 150)),
        "w_rough": play((ear, 300), (gasp, 700)),
        "w_hot": play((ear, 220), (listen, 220)),
        "w_windy": play((d[0], 320), (d[1], 320)),
        "w_strange": play((ear, 900)),
    }

def tide():
    d = [
        D(eyes="dot", mouth="line"),
        D((3.5, 18.5), (28.5, 18.5), eyes="dot", mouth="line", dy=-1),
        D((5.0, 11.0), (27.0, 11.0), eyes="shut", mouth="line", dy=-1, sway=3),
        D((3.0, 21.0), (29.0, 21.0), eyes="shut", mouth="line", squash=2.5, sway=10),
        D((3.5, 13.5), (28.5, 13.5), eyes="shut", mouth="line", squash=-1, dy=-1, sway=-8),
        D((4.0, 19.5), (28.0, 19.5), eyes="dot", mouth="line", extra=[("drop", 0, 10), ("drop", 30, 13), ("sB", 3, 6), ("sB", 34, 8)]),
        D(eyes="shut", mouth="line"),
        D(eyes="dot", mouth="smile", squash=1.5, sway=-3),
    ]
    twitch = D(eyes="dot", mouth="line", sway=14)
    hold = D((3.5, 14.0), (26.5, 21.5), eyes="left", mouth="line", tool=multi(held("rod"), props(("fish", 2, 5))), extra=[("glint", -3, 4)])
    nod = D((3.5, 16.0), (26.5, 22.5), eyes="shut", mouth="smile", squash=1.5, sway=-6, tool=multi(held("rod", 1), props(("fish", 2, 7))))
    return {
        "dance": [(f, 170) for f in d],
        "fidget1": play((d[0], 500), (d[6], 420), (d[0], 600), (twitch, 110), (d[0], 110), (twitch, 110), (d[0], 600)),
        "flourish": play((hold, 600), (nod, 320)),
    }

def prism():
    trail = [("sR", 3, 8), ("sO", 0, 13), ("sB", 4, 18), ("sP", 1, 23), ("spark", 6, 4)]
    burst = [("sR", -3, 8), ("spark", 0, 2), ("sB", 8, -2), ("sP", 24, -2), ("sO", 32, 2), ("sR", 35, 8), ("sB", -4, 20), ("sP", 36, 20), ("spark", 34, 26), ("sO", -2, 26)]
    d = [
        D(UP_L, UP_R, mouth="open", sway=3),
        side((24.5, 9.5), (7.5, 10.0), sway=-8, extra=trail),
        CHIVE_POINT,
        CORAL_PINCERS,
        RADISH_CROSS,
        HONEY_PETALS,
        back(OUT_L, OUT_R, dy=-1, sway=8, extra=[("sR", 31, 9), ("sO", 34, 15), ("sB", -2, 11), ("sP", -4, 22), ("spark", 29, 3)]),
        D((2.0, 14.5), (30.0, 14.5), dy=-2, feet=HOP, mouth="big", sway=-4, extra=burst),
        D((8.0, 24.5), (24.0, 24.5), squash=2.5, eyes="shut", sway=10),
        D(rr=(28.0, 14.0), eyes="wink", mouth="cat", sway=-3, extra=[("star", 31, 7)]),
    ]
    return {"dance": [(f, 110) for f in d], "w_wet": play((d[0], 160), (d[1], 160), (d[6], 160), (dict(d[1], flip=True), 160))}

def everyone():
    """Poses all ten share. Talking: the mouth moves and a hand lifts while a speech bubble shows."""
    rest = [(21.0, 21.8), (12.5, 23.2)]
    return {
        "talk": play((D(rr=(27.5, 19.5), mouth="open", sway=3), 140), (D(), 110), (D((4.5, 19.5), mouth="big", dy=-1, sway=-3), 140), (D(), 110)),
        "talk_side": play((side((24.0, 19.5), rest[1], mouth="open", sway=3), 140), (side(*rest), 110),
                          (side(rest[0], (10.5, 21.0), mouth="big", dy=-1, sway=-3), 140), (side(*rest), 110)),
        # weather (docs/design_weather.md)
        "leaf": play((D(rr=(28.0, 13.0), eyes="dot", tool=props(("bigleaf", 28, 13))), 500),
                     (D(rr=(28.0, 13.0), eyes="shut", squash=1, sway=3, tool=props(("bigleaf", 28, 14))), 500)),
        "leaf_sit": play((D((8.5, 25.0), (28.0, 15.0), feet=[(11.0, 0), (21.0, 1.2)], sit=True, dy=2, tool=props(("bigleaf", 28, 15))), 420),
                         (D((8.5, 25.0), (28.0, 15.0), feet=[(11.0, 1.2), (21.0, 0)], sit=True, dy=2, squash=0.5, sway=3, tool=props(("bigleaf", 28, 15))), 420)),
        "wilt": play((D((5.5, 24.0), (26.5, 24.0), droop=True, squash=1.5, eyes="half", mouth="wobble", extra=[("drop", 26, 9)]), 700),
                     (D((5.5, 24.0), (28.0, 16.0), droop=True, squash=1, eyes="shut", mouth="oh", sway=4, extra=[("drop", 27, 12)]), 200),
                     (D((5.5, 24.0), (26.0, 17.5), droop=True, squash=1, eyes="shut", mouth="oh", sway=-4), 200)),
        "lean": play((D((7.0, 22.5), (24.0, 20.5), lean=3.0, feet=[(10.5, 0), (21.5, 0)], eyes="effort", mouth="line", sway=-28), 260),
                     (D((7.5, 23.0), (24.5, 21.0), lean=2.5, dx=-1, feet=[(10.0, 0), (21.5, 0)], eyes="effort", mouth="wobble", sway=-40), 260)),
    }

# ---------------- walking and standing in the weather (shared by all ten) ----------------
# Same 12 frames at 50 ms as the normal walk, so the step rhythm matches. Side frames face right.

def _step(i, n=12):
    p = 2 * math.pi * i / n
    return p, (-1 if abs(math.sin(p)) > 0.6 else 0)

def _feet(view, p, reach=4.0, lift=None):
    if view == "side":
        lift = 1.7 if lift is None else lift
        return [(17.0 + reach * math.cos(p + math.pi), lift * max(0, math.sin(p))), (14.6 + reach * math.cos(p), lift * max(0, -math.sin(p)))]
    lift = 2.4 if lift is None else lift
    return [(11.5, lift * max(0, math.sin(p))), (20.5, lift * max(0, -math.sin(p)))]

def _leaf_hold(view, bob, late, free):
    """Hands and the leaf for one frame: the leaf is held like an umbrella in the same hand in every direction."""
    if view == "side":
        return [(25.5, 14.0 + bob, False), free], props(("canopy", 25.5, 14 + bob, 17, -3 + late))
    if view == "up":
        return [(4.0, 13.0 + bob, False), free], props(("canopy", 4, 13 + bob, 14, -3 + late, True))
    return [free, (28.0, 13.0 + bob, True)], props(("canopy", 28, 13 + bob, 17, -3 + late))

def rain_walk(view):
    out = []
    for i in range(12):
        p, bob = _step(i)
        late = -1 if abs(math.sin(p - 0.55)) > 0.6 else 0                  # the leaf bobs a moment after the body
        free = {"side": (13.0 - 3.0 * math.cos(p), 23.2 + bob - abs(math.cos(p)), True), "up": (26.5, 22.0 + bob - 1.3 * math.sin(p), False),
                "down": (5.5, 22.0 + bob + 1.3 * math.sin(p), True)}[view]
        hands, leaf = _leaf_hold(view, bob, late, free)
        out.append((dict(view=view, hands=hands, feet=_feet(view, p), dy=bob, sway=4 * math.sin(p + 0.8),
                         lean=1.0 if view == "side" else 0.5 * math.sin(p), tool=leaf), 50))
    return out

def rain_idle(view):
    out = []
    for b in (0, 0.5, 1, 0.5):
        free = {"side": (12.5, 23.2 + b, True), "up": (26.5, 22.2 + b, False), "down": (5.5, 22.2 + b, True)}[view]
        hands, leaf = _leaf_hold(view, 1 if b >= 1 else 0, 1 if b >= 1 else 0, free)
        out.append((dict(view=view, hands=hands, squash=b, sway=3 if b >= 1 else 0, tool=leaf), 240))
    return out

def _huddle(view, j):
    """Arms wrapped round the body, shaking: j is 0 or 1."""
    z = view == "down"
    hands = [(22.0, 24.5, False), (16.5, 25.0, True)] if view == "side" else ([(12.0, 25.0, True), (20.0, 25.0, True)] if z else [(7.5, 25.5, False), (24.5, 25.5, False)])
    return dict(view=view, hands=hands, squash=1, dx=j, sway=4 if j else -4, lean=1.0 if view == "side" else 0.0,
                eyes="effort", mouth="wobble" if j else "line")

BREATH = {"down": [(27, 18), (28, 16), (29, 14)], "side": [(28, 20), (29, 18), (30, 16)]}

def _breath(view, n):
    if view not in BREATH or not 0 <= n < 3:
        return []
    return [("breath" if n < 2 else "breath2", *BREATH[view][n])]

def snow_walk(view):
    out = []
    for i in range(12):
        p = 4 * math.pi * i / 12                                           # two short quick steps in one normal stride
        k = _huddle(view, i % 2)
        k["feet"] = _feet(view, p, reach=2.2, lift=1.3)
        if view != "side":
            k["feet"] = [(12.0, k["feet"][0][1]), (20.0, k["feet"][1][1])]
        out.append((dict(k, extra=_breath(view, i - 1)), 50))
    return out

def snow_idle(view):
    return [(dict(_huddle(view, i % 2), extra=_breath(view, i - 2)), 55) for i in range(12)]

def wind_walk(view, tail=False):
    """The wind blows from the right of the picture, as the game's leaves and petals do. `tail`: drawn facing right with the
    wind behind; the game flips it for walking left."""
    out = []
    for i in range(12):
        p, bob = _step(i)
        flutter = 7 * math.sin(2 * p)
        if view == "side" and tail:
            hands = [(26.5 + 1.5 * math.cos(p), 19.5 + bob, False), (13.0 - 3.5 * math.cos(p), 23.0 + bob, True)]
            k = dict(hands=hands, feet=_feet(view, p, reach=4.6), dy=bob, lean=2.0, blow=(1, flutter), eyes="dot", mouth="oh")
        elif view == "side":
            hands = [(28.5, 16.0 + bob, False), (12.0 - 2.5 * math.cos(p), 23.5 + bob, True)]
            k = dict(hands=hands, feet=_feet(view, p), dy=bob, lean=3.0, dx=-1, blow=(-1, flutter), eyes="effort", mouth="line")
        elif view == "up":
            hands = [(5.5, 22.0 + bob + 1.3 * math.sin(p), False), (26.5, 22.0 + bob - 1.3 * math.sin(p), False)]
            k = dict(hands=hands, feet=_feet(view, p), dy=bob, lean=2.0 + 0.5 * math.sin(p), blow=(-1, flutter))
        else:
            hands = [(5.5, 22.0 + bob + 1.3 * math.sin(p), True), (27.5, 15.5 + bob, True)]
            k = dict(hands=hands, feet=_feet(view, p), dy=bob, lean=2.0 + 0.5 * math.sin(p), blow=(-1, flutter), eyes="effort", mouth="line")
        out.append((dict(view=view, **k), 50))
    return out

def wind_idle(view, tail=False):
    out = []
    for flutter in (-7, 0, 7, 0):
        if view == "side" and tail:
            k = dict(hands=[(27.0, 19.5, False), (12.0, 23.0, True)], lean=2.0, blow=(1, flutter), eyes="dot", mouth="oh")
        elif view == "side":
            k = dict(hands=[(28.5, 16.0, False), (12.0, 23.5, True)], lean=3.0, dx=-1, blow=(-1, flutter), eyes="effort", mouth="line",
                     feet=[(11.0, 0), (20.0, 0)])
        elif view == "up":
            k = dict(hands=[(5.5, 22.2, False), (26.5, 22.2, False)], lean=2.5, blow=(-1, flutter), feet=[(10.5, 0), (21.5, 0)])
        else:
            k = dict(hands=[(5.5, 22.2, True), (27.5, 15.5, True)], lean=2.5, blow=(-1, flutter), eyes="effort", mouth="line",
                     feet=[(10.5, 0), (21.5, 0)])
        out.append((dict(view=view, **k), 130))
    return out

SWEAT = {"down": [(26, 9), (26, 11), (27, 13)], "up": [(26, 9), (26, 11), (27, 13)], "side": [(6, 9), (5, 11), (5, 13)]}

def _wilted(view, sink, swing, pant, drop):
    z = view == "down"
    if view == "side":
        hands = [(22.5 + swing, 24.5 + sink * 0.5, False), (13.5 - 1.5 * swing, 25.0 + sink * 0.5, True)]
    else:
        hands = [(6.0, 24.5 + 0.6 * swing + sink * 0.5, z), (26.0, 24.5 - 0.6 * swing + sink * 0.5, z)]
    return dict(view=view, hands=hands, droop=True, squash=1 + 0.5 * sink, lean=1.5 if view == "side" else 0.0, sway=3 * swing,
                eyes="half" if z else "shut", mouth="oh" if pant else "wobble",
                extra=[("drop", *SWEAT[view][drop])] if 0 <= drop < 3 else [])

def hot_walk(view):
    out = []
    for i in range(12):
        p, bob = _step(i)
        k = _wilted(view, -bob, math.sin(p) if view != "side" else math.cos(p), i % 6 in (2, 3, 4), i - 1)   # it sinks on each step
        k["feet"] = _feet(view, p, reach=3.0, lift=1.0 if view == "side" else 1.2)
        out.append((k, 50))
    return out

def hot_idle(view):
    return [(_wilted(view, 0, 0, False, -1), 420), (_wilted(view, 1, 0, True, 0), 420), (_wilted(view, 0, 0, False, 1), 420),
            (_wilted(view, 1, 0, True, 2), 420)]

def outdoors():
    """The shared weather walks and standing poses, for every direction."""
    out = {}
    for name, walk, idle in (("rain", rain_walk, rain_idle), ("snow", snow_walk, snow_idle), ("wind", wind_walk, wind_idle), ("hot", hot_walk, hot_idle)):
        for kind, fn in (("walk", walk), ("idle", idle)):
            for view in ("down", "side", "up"):
                out[f"{kind}_{name}_{view}"] = fn(view)
            if name == "wind":
                out[f"{kind}_wind_side_tail"] = fn("side", tail=True)
    return out

# Which weather feel uses which set. Rough weather uses the set of what falls (snow, else rain); "strange" has none.
OUTDOORS = {"wet": "rain", "cold": "snow", "windy": "wind", "hot": "hot"}
# The ones who don't mind a weather walk and stand normally in it (approved by the user, 2026-12-18).
PLAIN = {"coral": ["rain"], "tide": ["rain", "snow"], "juniper": ["rain"], "radish": ["snow"], "honey": ["hot"]}

# Weather: the pose for each feel. A name is looked up in the Onionling's own poses, then in "everyone", then on the
# shared sheet (facing the viewer). A list plays one after the other.
WEATHER = {
    "pumpkin": dict(wet="leaf", cold="fidget2", rough="look", hot="wilt", windy="w_windy", strange="w_strange"),
    "chive": dict(wet="catch", cold=["shiver", "cheer"], rough="surprise", hot="wilt", windy="fidget1", strange="puzzled"),
    "bluebell": dict(wet="w_wet", cold="stand", rough="w_rough", hot="w_hot", windy="stand", strange="look"),
    "honey": dict(wet="leaf_sit", cold="yawn", rough="leaf", hot="w_hot", windy="lean", strange="look"),
    "radish": dict(wet="w_wet", cold="stand", rough="w_rough", hot="phew", windy="lean", strange="stand"),
    "juniper": dict(wet="stand", cold="stand", rough="w_rough", hot="phew", windy="w_windy", strange="w_strange"),
    "amethyst": dict(wet="stand", cold="fidget1", rough="w_rough", hot="wilt", windy="lean", strange="surprise"),
    "coral": dict(wet="dance", cold="shiver", rough="w_rough", hot="w_hot", windy="w_windy", strange="w_strange"),
    "tide": dict(wet="proud", cold="idle", rough="look", hot="sit", windy="fidget1", strange="idle"),
    "prism": dict(wet="w_wet", cold="sneeze", rough="cheer", hot="proud", windy="dance", strange="love"),
}
JUMPY = {"chive", "bluebell", "honey", "coral", "prism"}      # these jump when lightning flashes

def shared():
    return {**everyone(), **outdoors()}

ALL = [("pumpkin", pumpkin), ("chive", chive), ("bluebell", bluebell), ("honey", honey), ("radish", radish),
       ("juniper", juniper), ("amethyst", amethyst), ("coral", coral), ("tide", tide), ("prism", prism), ("everyone", shared)]
# hue turn for each, from Shrine/Progress.cs (prism cycles)
HUES = {"pumpkin": 315, "chive": 30, "bluebell": 135, "honey": 330, "radish": 285, "juniper": 90, "amethyst": 195,
        "coral": 270, "tide": 150, "prism": 240, "everyone": 0}

def render(spec):
    spec = dict(spec)
    view, flip = spec.pop("view", "down"), spec.pop("flip", False)
    DROOP[0], BLOW[0] = spec.pop("droop", False), spec.pop("blow", None)
    S.CLIPPED.clear()
    im, _ = S.frame(view, **spec)
    DROOP[0], BLOW[0] = False, None
    if flip:
        im = im.transpose(Image.FLIP_LEFT_RIGHT)
    return im, len(S.CLIPPED)

def turn(im, degrees):
    """The mod's colour change: only the six greens turn, by 15-degree steps."""
    greens = {S.PAL[g] for g in S.G}
    step = round(degrees % 360 / 15) % 24 * 15
    out, px = im.copy(), None
    px = out.load()
    for y in range(out.height):
        for x in range(out.width):
            r, g, b, a = px[x, y]
            if a and (r, g, b) in greens:
                h, l, s = colorsys.rgb_to_hls(r / 255, g / 255, b / 255)
                r2, g2, b2 = colorsys.hls_to_rgb((h + step / 360) % 1, l, s)
                px[x, y] = (int(r2 * 255), int(g2 * 255), int(b2 * 255), a)
    return out

if __name__ == "__main__":
    out_png, out_json, preview = sys.argv[1:4]
    seen, cells, used = {}, {}, {}
    meta = {"cell": [W, H], "columns": COLS, "scale": 2, "feet": [24, 38],
            "note": "One row per Onionling, then the poses they all share ('everyone', which runs on over the rows below: talk faces the viewer, talk_side faces right; flip it for left). walk_<set>_<down|side|up> and idle_<set>_<down|side|up> are the weather walks (sets: rain, snow, wind, hot; 'outdoors' maps a weather feel to its set); side frames face right, and for wind use *_side_tail, flipped, when facing left. The other frames face the viewer. Frame numbers count across the whole sheet, so a pose may borrow a frame from another row (Prism's dance does). Prism has no fidget or flourish of its own: it plays another Onionling's.",
            "palette": {"green": [S.PAL[g] for g in S.G]}, "onionlings": {}}
    for row, (who, fn) in enumerate(ALL):
        poses, n = {}, 0
        for pose, steps in fn().items():
            out = []
            for spec, ms in steps:
                im, clipped = render(spec)
                if clipped:
                    print(f"clipped: {who} {pose} #{len(out)} ({clipped} px)")
                key = im.tobytes()
                if key not in seen:
                    if n >= COLS and row != len(ALL) - 1:               # only the last group may run on to more rows
                        raise SystemExit(f"{who} has more than {COLS} frames")
                    seen[key] = row * COLS + n
                    cells[seen[key]] = im
                    n += 1
                out.append({"frame": seen[key], "ms": ms})
            poses[pose] = out
        used[who] = n
        meta["onionlings"][who] = {"row": row, "frames": n, "poses": poses}
        if who in WEATHER:
            meta["onionlings"][who]["weather"] = WEATHER[who]
            meta["onionlings"][who]["jumpsAtLightning"] = who in JUMPY
            meta["onionlings"][who]["walksNormallyIn"] = PLAIN.get(who, [])
    meta["outdoors"] = OUTDOORS
    rows = max(cells) // COLS + 1
    sheet = Image.new("RGBA", (COLS * W, rows * H))
    for i, im in cells.items():
        sheet.paste(im, (i % COLS * W, i // COLS * H))
    sheet.save(out_png)
    json.dump(meta, open(out_json, "w", encoding="utf-8", newline="\n"), separators=(",", ":"))

    K = 3
    pv = Image.new("RGBA", (COLS * W * K, rows * (H * K + 14)), (88, 130, 72, 255))
    dr = ImageDraw.Draw(pv)
    for row in range(rows):
        who = ALL[min(row, len(ALL) - 1)][0]
        y = row * (H * K + 14)
        strip = turn(sheet.crop((0, row * H, COLS * W, row * H + H)), HUES[who])
        pv.alpha_composite(strip.resize((COLS * W * K, H * K), 0), (0, y + 14))
        dr.text((4, y + 2), f"{who}: {used[who]} frames", fill="white")
    pv.save(preview)
    print(sum(used.values()), "frames", used, sheet.size)
