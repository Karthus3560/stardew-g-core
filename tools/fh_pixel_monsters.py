"""Draws the other Fear and Hunger shadows as layered pixel art (see fh_pixel_shadow.py for the Shadow Person).

  Many-Eyes   16x32  row 0 glide x4, row 1 dash x4
  Long-Limb   32x24  row 0 walk x4 (facing right), row 1 dash x4
  Pale-Maw    16x32  rows 0-3 walk down/right/up/left, row 4 dash down x2 + dash right x2

python tools/fh_pixel_monsters.py
"""
import math
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / 'FearAndHunger' / 'assets'

OUTLINE = (6, 3, 11, 255)
PALETTES = {
    'back': ((22, 14, 34, 255), (14, 9, 22, 255), (40, 29, 58, 255)),
    'body': ((34, 22, 50, 255), (22, 14, 34, 255), (66, 48, 92, 255)),
    'pale': ((196, 186, 204, 255), (148, 136, 160, 255), (232, 226, 238, 255)),
    'front': ((34, 22, 50, 255), (22, 14, 34, 255), (66, 48, 92, 255)),
}
EYE = (246, 238, 255, 255)
EYE_RED = (255, 70, 60, 255)
BONE = (150, 138, 150, 255)
MUSCLE = (80, 22, 34, 255)
BLACK = (12, 6, 14, 255)
MAW = (96, 18, 30, 255)
TOOTH = (226, 208, 140, 255)


class Frame:
    ORDER = ('back', 'body', 'pale', 'front')

    def __init__(self, w, h):
        self.w, self.h = w, h
        self.layers = {k: [[0] * w for _ in range(h)] for k in self.ORDER}
        self.m = self.layers['body']
        self.dots = []          # (x, y, color) painted last
        self.eyes = []          # (x, y) turned red when sanity is very low

    def on(self, layer):
        self.m = self.layers[layer]
        return self

    def px(self, x, y):
        if 0 <= x < self.w and 0 <= y < self.h:
            self.m[y][x] = 1

    def rect(self, x0, y0, x1, y1):
        for y in range(min(y0, y1), max(y0, y1) + 1):
            for x in range(min(x0, x1), max(x0, x1) + 1):
                self.px(x, y)

    def line(self, x0, y0, x1, y1, w=1):
        steps = max(abs(x1 - x0), abs(y1 - y0), 1)
        for i in range(steps + 1):
            x = round(x0 + (x1 - x0) * i / steps)
            y = round(y0 + (y1 - y0) * i / steps)
            self.rect(x, y, x + w - 1, y)

    def path(self, pts, w=1):
        for a, b in zip(pts, pts[1:]):
            self.line(*a, *b, w)

    def oval(self, cx, cy, rx, ry):
        for y in range(cy - ry, cy + ry + 1):
            for x in range(cx - rx, cx + rx + 1):
                if ((x - cx) / (rx + 0.5)) ** 2 + ((y - cy) / (ry + 0.5)) ** 2 <= 1:
                    self.px(x, y)

    def claw(self, x, y, dy=1):
        self.px(x, y)
        self.px(x - 1, y + dy); self.px(x, y + dy); self.px(x + 1, y + dy)
        self.px(x - 1, y + 2 * dy); self.px(x + 1, y + 2 * dy)

    def render(self, red=False):
        out = Image.new('RGBA', (self.w, self.h), (0, 0, 0, 0))
        for name in self.ORDER:
            m = self.layers[name]
            body, shade, rim = PALETTES[name]
            filled = lambda x, y: 0 <= x < self.w and 0 <= y < self.h and m[y][x]
            img = Image.new('RGBA', (self.w, self.h), (0, 0, 0, 0))
            p = img.load()
            for y in range(self.h):
                for x in range(self.w):
                    if not m[y][x]:
                        if any(filled(x + dx, y + dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                            p[x, y] = OUTLINE
                        continue
                    if not filled(x - 1, y) or not filled(x, y - 1):
                        p[x, y] = rim
                    elif not filled(x + 1, y) or not filled(x, y + 1):
                        p[x, y] = shade
                    else:
                        p[x, y] = body
            out.alpha_composite(img)
        o = out.load()
        for x, y, c in self.dots:
            if 0 <= x < self.w and 0 <= y < self.h:
                o[x, y] = c
        for x, y in self.eyes:
            if 0 <= x < self.w and 0 <= y < self.h:
                o[x, y] = EYE_RED if red else EYE
        return out


# ---------------------------------------------------------------- Many-Eyes

EYE_SPOTS = [(6, 3), (9, 2), (10, 5), (5, 6), (8, 7), (7, 10), (10, 11), (5, 13), (9, 15)]


def many_eyes(f, k, dash=False):
    """A hooded column with no legs, crowned with tendrils, covered in eyes."""
    bob = (0, 1, 1, 0)[k]
    top = (9 if dash else 7) + bob
    widen = 1 if dash else 0
    sway = (0, 1, 0, -1)[k]
    f.on('back')                                          # tendrils rising from the crown
    f.path([(5, top + 2), (4 + sway, top - 2), (5 - sway, top - 6)])
    f.path([(8, top + 1), (8 - sway, top - 3), (9 + sway, top - 7)])
    f.path([(11, top + 2), (12 + sway, top - 1), (11 - sway, top - 4)])
    f.on('body')
    f.oval(8, top + 5, 4, 5)                              # hood
    for y in range(top + 9, 30):                          # robe flaring to the ground
        half = 4 + widen + (y - top - 9) // 4
        f.rect(8 - half, y, 7 + half, y)
    for i, x in enumerate(range(2, 15, 3)):               # ragged, drifting hem
        if (i + k) % 2 == 0:
            f.rect(x, 30, x, 31)
        else:
            f.px(x + 1, 30)
    if dash:                                              # streaming back while it charges
        f.rect(2, 26, 2, 28); f.rect(13, 26, 13, 28)
    shut = (k * 3) % len(EYE_SPOTS)
    for i, (x, y) in enumerate(EYE_SPOTS):
        if i != shut or dash:
            f.eyes.append((x, y + top - 7 + (2 if dash and y > 8 else 0)))


# ---------------------------------------------------------------- Long-Limb

def long_limb(f, k, dash=False):
    """Facing right: a hunched spine on four long jointed legs, head hanging low, tendrils dripping."""
    bob = (0, 1, 0, 1)[k]
    low = 2 if dash else 0
    sh = (21, 8 + bob + low)      # shoulder
    hp = (9, 9 + bob + low)       # hip
    reach = 5 if dash else 3
    ph = (-1, 0, 1, 0)[k] * reach
    def arm(x_foot):              # shoulder -> elbow -> foot
        return [sh, (sh[0] + 3, sh[1] + 6), (x_foot, 23)]
    def leg(x_foot):              # hip -> high knee -> foot
        return [hp, (hp[0] - 3, hp[1] + 4), (x_foot, 23)]
    f.on('back')                                          # far legs
    f.path(arm(25 - ph))
    f.path(leg(6 + ph))
    f.on('body')
    tops = {}
    for x in range(hp[0] - 2, sh[0] + 2):                 # hunched back
        t = (x - hp[0]) / (sh[0] - hp[0])
        top = round(hp[1] - 2 - 4 * math.sin(math.pi * min(1, max(0, t))))
        tops[x] = top
        f.rect(x, top, x, top + (3 if 0.2 < t < 0.9 else 2))
    f.line(sh[0] + 1, sh[1], sh[0] + 4, sh[1] + 4, 2)     # neck, drooping forward
    f.oval(sh[0] + 6, sh[1] + 5, 2, 2)                    # head
    f.on('front')                                         # near legs, opposite phase
    f.path(arm(25 + ph))
    f.path(leg(6 - ph))
    sw = (0, 1, 0, -1)[k]
    for i, dx in enumerate((4, 6, 8)):                    # tendrils hanging from the head
        x0 = sh[0] + dx
        f.path([(x0, sh[1] + 7), (x0 + sw * (1 if i % 2 else -1), sh[1] + 10), (x0 + (1 if dash else 0) * 2, sh[1] + 12 + i)])
    for x, top in tops.items():                           # bone ridge along the spine
        if x % 2 == 0 and hp[0] <= x <= sh[0]:
            f.dots.append((x, top - 1, BONE))
    for x in range(hp[0] + 3, sh[0] - 2, 3):              # raw muscle showing through
        f.dots.append((x, tops[x] + 2, MUSCLE))
    f.eyes.append((sh[0] + 7, sh[1] + 4))


# ---------------------------------------------------------------- Pale-Maw

def pale_maw_front(f, k, back=False, open_mouth=False):
    t = 1 + (1 if k in (1, 3) else 0)
    lift_l = 2 if k == 1 else 0
    lift_r = 2 if k == 3 else 0
    f.on('body')
    f.line(6, t + 19, 5, 29 - lift_l, 2); f.line(9, t + 19, 10, 29 - lift_r, 2)
    f.rect(4, 30 - lift_l, 6, 30 - lift_l); f.rect(9, 30 - lift_r, 11, 30 - lift_r)
    f.rect(7, t + 8, 8, t + 11)                          # long neck
    f.rect(5, t + 12, 10, t + 14); f.rect(6, t + 15, 9, t + 18)
    sw = (0, 1, 0, -1)[k]
    f.on('front')
    f.line(4, t + 12, 2, t + 21 + sw); f.line(11, t + 12, 13, t + 21 - sw)
    f.claw(2, t + 22 + sw); f.claw(13, t + 22 - sw)
    f.on('pale')
    f.oval(8, t + 3, 3, 3)                               # bald head
    f.rect(6, t + 6, 9, t + 7)                           # jaw
    if back:
        return
    f.dots += [(6, t + 2, BLACK), (6, t + 3, BLACK), (9, t + 2, BLACK), (9, t + 3, BLACK)]   # big black eyes
    if open_mouth:
        f.on('pale'); f.rect(6, t + 8, 9, t + 9)
        f.dots += [(x, y, MAW) for x in (6, 7, 8, 9) for y in (t + 6, t + 7, t + 8)]
        f.dots += [(6, t + 5, TOOTH), (8, t + 5, TOOTH), (7, t + 9, TOOTH), (9, t + 9, TOOTH)]
    else:
        f.dots += [(7, t + 6, MAW), (8, t + 6, MAW)]


def pale_maw_side(f, k, open_mouth=False):
    t = 2 + (1 if k in (1, 3) else 0)
    stride = (0, 3, 0, -3)[k] * (2 if open_mouth else 1) // (2 if open_mouth else 1)
    if open_mouth:
        stride = (4, -4)[k % 2]
    f.on('back')
    f.line(7, t + 17, 7 - stride, 29, 2); f.rect(7 - stride, 30, 9 - stride, 30)
    f.line(7, t + 10, 7 + stride, t + 19); f.claw(7 + stride, t + 20)
    f.on('body')
    f.line(7, t + 17, 7 + stride, 29, 2); f.rect(7 + stride, 30, 9 + stride, 30)
    f.rect(5, t + 9, 9, t + 15); f.rect(6, t + 16, 8, t + 17)
    f.line(8, t + 9, 10, t + 5, 2)                       # neck jutting forward
    f.on('front')
    f.line(7, t + 10, 7 - stride, t + 20); f.claw(7 - stride, t + 21)
    f.on('pale')
    f.oval(12, t + 3, 3, 3)                              # head pushed out ahead of the body
    f.rect(13, t + 5, 15, t + 6)                         # beak-like jaw
    f.dots.append((12, t + 2, BLACK)); f.dots.append((13, t + 2, BLACK))
    if open_mouth:
        f.rect(13, t + 7, 15, t + 9)
        f.dots += [(x, y, MAW) for x in (13, 14, 15) for y in (t + 6, t + 7, t + 8)]
        f.dots += [(13, t + 5, TOOTH), (15, t + 5, TOOTH), (14, t + 9, TOOTH)]


# ---------------------------------------------------------------- sheets

def sheet(fw, fh, rows, draw, name):
    im = Image.new('RGBA', (fw * 4, fh * len(rows)), (0, 0, 0, 0))
    red = im.copy()
    for r, row in enumerate(rows):
        for c, spec in enumerate(row):
            if spec is None:
                continue
            f = Frame(fw, fh)
            flip = draw(f, *spec)
            for target, is_red in ((im, False), (red, True)):
                fr = f.render(is_red)
                if flip:
                    fr = fr.transpose(Image.FLIP_LEFT_RIGHT)
                target.paste(fr, (c * fw, r * fh))
    im.save(OUT / f'{name}.png')
    red.save(OUT / f'{name}_red.png')
    return im


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    out = []

    def d_many(f, k, dash):
        many_eyes(f, k, dash)
    out.append(sheet(16, 32, [[(k, False) for k in range(4)], [(k, True) for k in range(4)]], d_many, 'shadow_manyeyes'))

    def d_long(f, k, dash):
        long_limb(f, k, dash)
    out.append(sheet(32, 24, [[(k, False) for k in range(4)], [(k, True) for k in range(4)]], d_long, 'shadow_longlimb'))

    def d_pale(f, kind, k):
        if kind == 'front':
            pale_maw_front(f, k)
        elif kind == 'back':
            pale_maw_front(f, k, back=True)
        elif kind == 'side':
            pale_maw_side(f, k)
        elif kind == 'left':
            pale_maw_side(f, k); return True
        elif kind == 'dash_front':
            pale_maw_front(f, k, open_mouth=True)
        elif kind == 'dash_side':
            pale_maw_side(f, k, open_mouth=True)
    rows = [[('front', k) for k in range(4)], [('side', k) for k in range(4)], [('back', k) for k in range(4)],
            [('left', k) for k in range(4)], [('dash_front', 1), ('dash_front', 3), ('dash_side', 0), ('dash_side', 1)]]
    out.append(sheet(16, 32, rows, d_pale, 'shadow_palemaw'))

    # contact sheet for checking
    pad = 8
    W = max(i.width for i in out) * 6 + pad * 2
    Ht = sum(i.height * 6 + pad for i in out) + pad
    cs = Image.new('RGBA', (W, Ht), (185, 138, 79, 255))
    y = pad
    for i in out:
        big = i.resize((i.width * 6, i.height * 6), Image.NEAREST)
        cs.alpha_composite(big, (pad, y))
        y += big.height + pad
    cs.save(ROOT / 'FearAndHunger' / 'preview' / '_variants.png')
    print('wrote 3 sheets')


if __name__ == '__main__':
    main()
