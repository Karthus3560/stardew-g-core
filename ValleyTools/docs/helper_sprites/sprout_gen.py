"""Build the G-Core helper ("sprout") frames from simple shapes, so every pose stays on model.

Each part is a filled mask with its own outline; parts are composited back to front.
Frames are 24x24; drawn in game at 2x (48 px, the crew's current on-screen size).
"""
import math, sys
from PIL import Image, ImageDraw

C = {
    "#": (74, 22, 36), "G": (112, 142, 36), "g": (168, 194, 56), "l": (212, 226, 96),
    "F": (252, 232, 196), "f": (234, 204, 164), "p": (244, 150, 150), "m": (226, 82, 82),
    "k": (92, 36, 40), "H": (250, 218, 168), "h": (222, 172, 112), "r": (150, 90, 50), "R": (110, 60, 35),
    "s": (240, 236, 220),
}
N = 24

class Canvas:
    def __init__(self):
        self.px = [[None] * N for _ in range(N)]

    def put(self, x, y, c):
        if 0 <= x < N and 0 <= y < N and c:
            self.px[y][x] = c

    def part(self, mask, shade):
        """mask: set of (x,y). shade(x,y) -> colour key for an inner pixel. Outline = edge pixels."""
        for (x, y) in mask:
            edge = any((x + dx, y + dy) not in mask for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
            self.put(x, y, "#" if edge else shade(x, y))

    def image(self):
        im = Image.new("RGBA", (N, N))
        for y in range(N):
            for x in range(N):
                if self.px[y][x]:
                    im.putpixel((x, y), C[self.px[y][x]] + (255,))
        return im

def ellipse(cx, cy, rx, ry, rot=0.0, bumps=0, amp=0.0):
    m = set()
    cr, sr = math.cos(rot), math.sin(rot)
    for y in range(N):
        for x in range(N):
            dx, dy = x + 0.5 - cx, y + 0.5 - cy
            u, v = dx * cr + dy * sr, -dx * sr + dy * cr
            k = 1.0 + (amp * math.sin(bumps * math.atan2(v, u)) if bumps else 0.0)
            if (u / rx) ** 2 + (v / ry) ** 2 <= k * k:
                m.add((x, y))
    return m

def leaf(c, bx, by, angle, length=4.2, width=2.1, flip=False):
    """A leaf growing from (bx,by) in direction angle (radians, 0 = right, positive = up)."""
    cx = bx + math.cos(angle) * length * 0.95
    cy = by - math.sin(angle) * length * 0.95
    m = ellipse(cx, cy, length, width, rot=-angle)
    def shade(x, y):
        # lighter on the upper side of the leaf
        along = (x + 0.5 - bx) * math.cos(angle) - (y + 0.5 - by) * math.sin(angle)
        across = (x + 0.5 - cx) * math.sin(angle) + (y + 0.5 - cy) * math.cos(angle)
        if across < -0.6:
            return "l"
        return "G" if across > 0.9 else "g"
    c.part(m, shade)

def hand(c, x, y):
    m = ellipse(x, y, 1.9, 1.9)
    c.part(m, lambda px, py: "h" if py >= y + 0.3 and px >= x else "H")

def foot(c, x, y, w=2.6):
    m = ellipse(x, y, w, 1.6)
    c.part(m, lambda px, py: "h" if py >= y + 0.2 else "H")

def body(c, view, dy=0, lean=0):
    """Hood egg + face. view: front / side (facing right) / back."""
    cx, cy = 12 + lean, 14.2 + dy
    hood = ellipse(cx, cy, 8.6, 8.0, bumps=9, amp=0.045)
    def hshade(x, y):
        rx, ry = x + 0.5 - cx, y + 0.5 - cy
        if (rx + 3.2) ** 2 + (ry + 4.0) ** 2 < 7.5:
            return "l"
        if ry > 3.5 or (view != "back" and rx < -5.5) or (view == "side" and rx < -3.5 and ry > 0):
            return "G"
        return "g"
    c.part(hood, hshade)
    if view == "back":
        return cx, cy
    fx = cx + (0 if view == "front" else 3.2)
    face = ellipse(fx, cy + 1.8, 5.8 if view == "front" else 5.0, 5.2)
    face = {p for p in face if p in hood}
    for (x, y) in face:
        edge = any((x + ddx, y + ddy) not in hood for ddx, ddy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
        if not edge:
            c.put(x, y, "f" if y + 0.5 > cy + 5.4 else "F")
    return cx, cy

def eye(c, x, y):
    c.put(x, y, "k"); c.put(x - 1, y + 1, "k"); c.put(x + 1, y + 1, "k")

def face_features(c, view, cx, cy, mouth="open"):
    ey = int(cy + 0.5)
    if view == "front":
        lx, rx = int(cx - 3.5), int(cx + 2.5)
        eye(c, lx, ey); eye(c, rx + 1, ey)
        c.put(lx - 1, ey + 3, "p"); c.put(lx, ey + 3, "p")
        c.put(rx + 1, ey + 3, "p"); c.put(rx + 2, ey + 3, "p")
        mx = int(cx) - 1
        if mouth == "open":
            c.put(mx, ey + 2, "k"); c.put(mx + 1, ey + 2, "k")
            c.put(mx, ey + 3, "m"); c.put(mx + 1, ey + 3, "m")
        else:
            c.put(mx, ey + 3, "k"); c.put(mx + 1, ey + 3, "k")
    else:  # side, facing right: both eyes, shifted toward the front
        lx, rx = int(cx + 0.5), int(cx + 5.5)
        eye(c, lx, ey); eye(c, rx, ey)
        c.put(lx - 1, ey + 3, "p"); c.put(lx, ey + 3, "p")
        c.put(rx + 2, ey + 3, "p")
        mx = int(cx + 3)
        if mouth == "open":
            c.put(mx, ey + 2, "k"); c.put(mx + 1, ey + 2, "k")
            c.put(mx, ey + 3, "m"); c.put(mx + 1, ey + 3, "m")
        else:
            c.put(mx, ey + 3, "k"); c.put(mx + 1, ey + 3, "k")

def sprout(c, cx, top, view, sway=0.0):
    sx = cx + (0 if view != "side" else -0.5)
    c.put(int(sx), int(top) + 1, "G"); c.put(int(sx), int(top), "G")
    if view == "side":
        leaf(c, sx + 0.3, top + 1.0, math.radians(30 + sway), 3.8, 2.6)
        leaf(c, sx - 0.3, top + 1.0, math.radians(155 + sway), 3.3, 2.3)
    else:
        leaf(c, sx + 0.6, top + 1.0, math.radians(24 + sway), 3.9, 2.6)
        leaf(c, sx - 0.6, top + 1.0, math.radians(156 + sway), 3.9, 2.6)

# ---------------- poses ----------------

def front(bob=0, arms="down", mouth="open"):
    c = Canvas()
    foot(c, 8.5, 21.6); foot(c, 15.5, 21.6)
    cx, cy = body(c, "front", dy=bob)
    sprout(c, cx, cy - 9.2, "front")
    face_features(c, "front", cx, cy, mouth)
    if arms == "down":
        hand(c, 4.3, cy + 3.6); hand(c, 19.7, cy + 3.6)
    else:
        hand(c, 3.8, cy - 3.4); hand(c, 20.2, cy - 3.4)
    return c.image()

def back(bob=0):
    c = Canvas()
    foot(c, 8.5, 21.6); foot(c, 15.5, 21.6)
    hand(c, 3.6, 17.6 + bob); hand(c, 20.4, 17.6 + bob)
    cx, cy = body(c, "back", dy=bob)
    sprout(c, cx, cy - 9.2, "back")
    return c.image()

RUN = [  # (bob, back foot x, front foot x, front hand (x,y), back hand (x,y), sway)
    (0, 7.5, 16.5, (20.6, 18.4), (4.0, 15.0), 0),
    (-1, 9.5, 14.0, (19.0, 19.6), (5.0, 13.6), -8),
    (0, 16.0, 8.0, (21.4, 16.0), (3.8, 17.2), 0),
    (-1, 14.0, 10.0, (20.6, 17.4), (4.6, 15.2), 8),
]

def side(bob=0, back_foot=9.0, front_foot=15.0, fhand=(20.6, 18.0), bhand=(4.2, 16.5), sway=0.0, mouth="open",
         lift=(0, 0)):
    c = Canvas()
    hand(c, bhand[0], bhand[1] + bob)
    foot(c, back_foot, 21.6 - lift[0], 2.4)
    cx, cy = body(c, "side", dy=bob)
    sprout(c, cx, cy - 9.2, "side", sway)
    face_features(c, "side", cx, cy, mouth)
    foot(c, front_foot, 21.6 - lift[1], 2.4)
    hand(c, fhand[0], fhand[1] + bob)
    return c.image()

def fishing(step):
    """step: cast_back, cast_fwd, wait, reel. Rod drawn here for the preview; in game the code draws it."""
    if step == "cast_back":
        im = side(fhand=(20.6, 12.6), bhand=(4.2, 16.5), mouth="open", sway=10)
        rod = [(20, 12), (19, 11), (18, 10), (17, 9), (16, 8), (15, 7)]
    elif step == "cast_fwd":
        im = side(bob=1, fhand=(21.0, 16.0), bhand=(4.2, 16.5), mouth="open", sway=-8)
        rod = [(21, 15), (22, 14), (23, 13)]
    elif step == "wait":
        im = side(fhand=(20.6, 18.0), bhand=(4.2, 16.5), mouth="closed")
        rod = [(21, 17), (22, 16), (23, 15)]
    else:
        im = side(bob=-1, fhand=(21.0, 17.0), bhand=(4.2, 16.0), mouth="open", sway=-10)
        rod = [(21, 16), (22, 15), (23, 14)]
    # rod under the front hand: draw then redraw hand pixels on top
    px = im.load()
    for i, (x, y) in enumerate(rod):
        if 0 <= x < N and 0 <= y < N and (px[x, y][3] == 0 or i > 1):
            px[x, y] = C["r" if i % 2 else "R"] + (255,)
    return im

FRAMES = [
    ("front", front()), ("front bob", front(bob=1)), ("cheer", front(arms="up")), ("back", back()),
    *[(f"run {i+1}", side(r[0], r[1], r[2], r[3], r[4], r[5])) for i, r in enumerate(RUN)],
    *[(f"fish {s}", fishing(s)) for s in ("cast_back", "cast_fwd", "wait", "reel")],
]

if __name__ == "__main__":
    out = sys.argv[1]
    icons = [Image.open(p).convert("RGBA") for p in sys.argv[2:]]
    K = 7
    cols = 4
    cell_w, cell_h = 24 * K + 16, 24 * K + 26
    rows = (len(FRAMES) + cols - 1) // cols
    W = cols * cell_w + 20 + (48 * 4 + 20 if icons else 0)
    H = max(rows * cell_h + 20, len(icons) * (48 * 4 + 30) + 20)
    pv = Image.new("RGBA", (W, H), (88, 130, 72, 255))
    d = ImageDraw.Draw(pv)
    sheet = Image.new("RGBA", (24 * 8, 24 * ((len(FRAMES) + 7) // 8)))
    for i, (name, im) in enumerate(FRAMES):
        x, y = 10 + i % cols * cell_w, 10 + i // cols * cell_h
        pv.alpha_composite(im.resize((24 * K, 24 * K), Image.NEAREST), (x, y))
        d.text((x, y + 24 * K + 4), name, fill="white")
        sheet.paste(im, (i % 8 * 24, i // 8 * 24))
    x = 10 + cols * cell_w + 10
    for j, ic in enumerate(icons):
        pv.alpha_composite(ic.resize((48 * 4, 48 * 4), Image.NEAREST), (x, 10 + j * (48 * 4 + 30)))
    pv.save(out + "/sprout_gen_preview.png")
    sheet.save(out + "/sprout_sheet.png")

    # in-game size check: our frames at 2x, the game's Junimo at the crew's 3x, on grass
    jun = Image.open(r"E:/PC/06-Games/Modding/Stardew Valley/Reference/game-sprites/Characters/Junimo.png").convert("RGBA").crop((0, 16, 16, 32))
    r, gch, b_, al = jun.split()
    jun = Image.merge("RGBA", (r.point(lambda v: v * 150 // 255), gch.point(lambda v: v * 230 // 255), b_.point(lambda v: v * 120 // 255), al))
    g = Image.new("RGBA", (470, 70), (88, 130, 72, 255))
    g.alpha_composite(jun.resize((48, 48), Image.NEAREST), (10, 12))
    for i, (name, im) in enumerate(FRAMES[:8]):
        g.alpha_composite(im.resize((48, 48), Image.NEAREST), (80 + i * 48, 12))
    g.resize((g.width * 2, g.height * 2), Image.NEAREST).save(out + "/sprout_ingame.png")
    print(len(FRAMES), "frames")
