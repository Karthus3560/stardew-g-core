"""Draws the Fear and Hunger "Shadow Person" as real pixel art, in Stardew's monster sheet format
(16x32 frames, 4 per row). The figure is built from parts (head, torso, arms, legs) that are posed
per frame, then shaded and outlined like hand-made sprites.

Rows: 0 walk down, 1 walk right, 2 walk up, 3 walk left, 4 attack (facing down), 5 peek (blink frames).

python tools/fh_pixel_shadow.py
"""
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / 'FearAndHunger' / 'assets'
FW, FH = 16, 32

OUTLINE = (6, 3, 11, 255)
BODY = (34, 22, 50, 255)
SHADE = (22, 14, 34, 255)
RIM = (66, 48, 92, 255)
EYE = (246, 238, 255, 255)
EYE_RED = (255, 70, 60, 255)
WISP = (34, 22, 50, 150)


class Frame:
    """A frame drawn in stacked layers (back limbs, body, front limbs). Each layer gets its own
    shading and outline, so overlapping parts stay readable, like hand-made sprites."""
    ORDER = ('back', 'body', 'front')

    def __init__(self):
        self.layers = {k: [[0] * FW for _ in range(FH)] for k in self.ORDER}
        self.m = self.layers['body']
        self.eyes = []                           # (x, y, color)
        self.wisps = []

    def on(self, layer):
        self.m = self.layers[layer]
        return self

    def px(self, x, y):
        if 0 <= x < FW and 0 <= y < FH:
            self.m[y][x] = 1

    def rect(self, x0, y0, x1, y1):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.px(x, y)

    def line(self, x0, y0, x1, y1, w=1):
        steps = max(abs(x1 - x0), abs(y1 - y0), 1)
        for i in range(steps + 1):
            x = round(x0 + (x1 - x0) * i / steps)
            y = round(y0 + (y1 - y0) * i / steps)
            self.rect(x, y, x + w - 1, y)

    def head(self, cx, top, w=6, h=7):
        x0 = cx - w // 2
        self.rect(x0 + 1, top, x0 + w - 2, top)
        self.rect(x0, top + 1, x0 + w - 1, top + h - 2)
        self.rect(x0 + 1, top + h - 1, x0 + w - 2, top + h - 1)

    def claw(self, x, y, dx=0, dy=1):
        """A hand of three long fingers pointing along (dx, dy)."""
        self.px(x, y)
        if dy:
            self.px(x - 1, y + dy); self.px(x, y + dy); self.px(x + 1, y + dy)
            self.px(x - 1, y + 2 * dy); self.px(x + 1, y + 2 * dy)
        else:
            self.px(x + dx, y - 1); self.px(x + dx, y); self.px(x + dx, y + 1)
            self.px(x + 2 * dx, y - 1); self.px(x + 2 * dx, y + 1)

    def render(self, red=False):
        out = Image.new('RGBA', (FW, FH), (0, 0, 0, 0))
        for name in self.ORDER:
            m = self.layers[name]
            dark = name == 'back'
            body, shade, rim = ((22, 14, 34, 255), (14, 9, 22, 255), (40, 29, 58, 255)) if dark else (BODY, SHADE, RIM)
            filled = lambda x, y: 0 <= x < FW and 0 <= y < FH and m[y][x]
            img = Image.new('RGBA', (FW, FH), (0, 0, 0, 0))
            p = img.load()
            for y in range(FH):
                for x in range(FW):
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
        for x, y, c in self.eyes:
            o[x, y] = EYE_RED if red else c
        return out


def torso(f, t, wide=True):
    f.on('body')
    f.rect(7, t + 7, 8, t + 7)                    # neck
    f.rect(5, t + 8, 10, t + 9)                   # narrow, sloped shoulders
    f.rect(5, t + 10, 10, t + 12)
    f.rect(6, t + 13, 9, t + 16)


def front(f, step, back=False, bob=0):
    """Facing the camera (or away). step: 0 stand, 1 left foot up, 2 stand, 3 right foot up."""
    t = 2 + (1 if step in (1, 3) else 0) + bob
    lift_l = 2 if step == 1 else 0
    lift_r = 2 if step == 3 else 0
    f.on('body')
    f.line(6, t + 17, 5, 29 - lift_l, 2)          # legs, apart
    f.line(9, t + 17, 10, 29 - lift_r, 2)
    f.rect(4, 30 - lift_l, 6, 30 - lift_l)
    f.rect(9, 30 - lift_r, 11, 30 - lift_r)
    torso(f, t)
    f.head(8, t)
    if not back:
        f.eyes += [(6, t + 3, EYE), (9, t + 3, EYE)]
    # long thin arms hanging to the knees, swinging against the legs, on top of everything
    sw = {0: 0, 1: 1, 2: 0, 3: -1}[step]
    f.on('front')
    f.line(4, t + 9, 2, t + 20 + sw)
    f.line(11, t + 9, 13, t + 20 - sw)
    f.claw(2, t + 21 + sw)
    f.claw(13, t + 21 - sw)


def side(f, step):
    """Facing right. Hunched, head pushed forward; far arm and leg behind the body."""
    t = 2 + (1 if step in (1, 3) else 0)
    stride = {0: 0, 1: 3, 2: 0, 3: -3}[step]
    f.on('back')                                  # far leg and arm
    f.line(7, t + 17, 7 - stride, 29, 2)
    f.rect(7 - stride, 30, 9 - stride, 30)
    f.line(8, t + 9, 8 + stride, t + 19)
    f.claw(8 + stride, t + 20)
    f.on('body')
    f.line(7, t + 17, 7 + stride, 29, 2)          # near leg
    f.rect(7 + stride, 30, 9 + stride, 30)
    f.rect(5, t + 8, 9, t + 10)                   # hunched back
    f.rect(5, t + 11, 9, t + 14)
    f.rect(6, t + 15, 8, t + 16)
    f.rect(8, t + 7, 9, t + 8)                    # neck reaching forward
    f.head(11, t + 1, 6, 7)
    f.eyes.append((12, t + 4, EYE))
    f.on('front')                                 # near arm swings opposite the near leg
    f.line(7, t + 9, 7 - stride, t + 20)
    f.claw(7 - stride, t + 21)


def attack(f, k):
    """Facing down: 0 crouch, 1 arms up, 2 slash, 3 recover."""
    if k == 0:
        t = 4
        f.on('body')
        f.line(6, t + 17, 4, 29, 2); f.line(9, t + 17, 11, 29, 2)
        f.rect(3, 30, 5, 30); f.rect(10, 30, 12, 30)
        torso(f, t); f.head(8, t)
        f.eyes += [(6, t + 3, EYE), (9, t + 3, EYE)]
        f.on('front')
        f.line(5, t + 9, 2, t + 14); f.line(10, t + 9, 13, t + 14)
        f.claw(1, t + 15, dx=-1, dy=0); f.claw(14, t + 15, dx=1, dy=0)
    elif k == 1:
        t = 2
        f.on('body')
        f.line(6, t + 17, 5, 29, 2); f.line(9, t + 17, 10, 29, 2)
        f.rect(4, 30, 6, 30); f.rect(9, 30, 11, 30)
        torso(f, t); f.head(8, t)
        f.eyes += [(6, t + 3, EYE), (9, t + 3, EYE), (6, t + 4, EYE), (9, t + 4, EYE)]
        f.on('front')
        f.line(5, t + 8, 2, t + 1); f.line(10, t + 8, 13, t + 1)       # arms thrown up
        f.claw(2, t, dy=-1); f.claw(13, t, dy=-1)
    elif k == 2:
        t = 5
        f.on('body')
        f.line(6, t + 15, 3, 29, 2); f.line(9, t + 15, 11, 29, 2)
        f.rect(2, 30, 4, 30); f.rect(11, 30, 13, 30)
        f.rect(7, t + 7, 8, t + 7); f.rect(5, t + 8, 10, t + 11); f.rect(6, t + 12, 9, t + 14)
        f.head(8, t)
        f.eyes += [(6, t + 3, EYE), (9, t + 3, EYE), (6, t + 4, EYE), (9, t + 4, EYE)]
        f.on('front')
        f.line(5, t + 9, 1, t + 19); f.line(10, t + 9, 14, t + 19)    # slashing down and out
        f.claw(1, t + 20); f.claw(14, t + 20)
    else:
        front(f, 0, bob=1)


def peek(f, k):
    """Leaning in from the left edge of the screen: head and fingers only. k 1/3 = eyes shut."""
    f.on('back')
    f.rect(0, 14, 4, 31)                          # shoulder, mostly off-screen
    f.on('body')
    f.head(5, 9, 7, 8)
    f.on('front')
    f.line(0, 18, 4, 19)                          # fingers curled around the edge
    f.claw(4, 19, dx=1, dy=0)
    if k in (0, 2):
        f.eyes += [(4, 12, EYE), (6, 12, EYE)]


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    rows = 6
    sheet = Image.new('RGBA', (FW * 4, FH * rows), (0, 0, 0, 0))
    sheet_red = sheet.copy()
    for row in range(rows):
        for col in range(4):
            f = Frame()
            if row == 0:
                front(f, col)
            elif row == 1 or row == 3:
                side(f, col)
            elif row == 2:
                front(f, col, back=True)
            elif row == 4:
                attack(f, col)
            else:
                peek(f, col)
            for target, red in ((sheet, False), (sheet_red, True)):
                im = f.render(red)
                if row == 3:
                    im = im.transpose(Image.FLIP_LEFT_RIGHT)
                target.paste(im, (col * FW, row * FH))
    sheet.save(OUT / 'shadow_person_sheet.png')
    sheet_red.save(OUT / 'shadow_person_sheet_red.png')
    sheet.resize((sheet.width * 6, sheet.height * 6), Image.NEAREST).save(ROOT / 'FearAndHunger' / 'preview' / '_sheet_x6.png')
    print('wrote', OUT / 'shadow_person_sheet.png')


if __name__ == '__main__':
    main()
