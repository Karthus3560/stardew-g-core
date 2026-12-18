"""The warrior's floor book: the Onionling codex's open book in dark red leather, with a skull that sprouts.
python floorbook.py ../../assets/warrior      (uses the art kit in Onionlings/docs/art)"""
import sys, math, os
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "Onionlings", "docs", "art"))
from PIL import Image
import book, ledger
from book import hx, Layer, GOLD, GREEN, CREAM, PAPER, INK, pick, noise

RED = [hx(c) for c in ("1e0d12", "3a141a", "5c1f24", "7e2e2c", "a0463a", "c06a50")]
BONE = [hx(c) for c in ("5a3a36", "8e6c58", "c2a380", "e6d2a8", "fbf0d0")]
STEEL = [hx(c) for c in ("2c2a3c", "56586e", "8c93a6", "c8d0d8", "f2f6f4")]
book.LEATHER = RED

SKULL = ["......LL...LL......",
         ".....LllL.LllL.....",
         ".....LlllLlllL.....",
         "......LllgllL......",
         "........ggg........",
         "......4444433......",
         "....44444443332....",
         "...4444444433322...",
         "..444444444333322..",
         "..444444443333322..",
         "..44eee4433eee322..",
         "..4eeeee43eeeee22..",
         "..4eeeee33eeeee22..",
         "..44eee33.3eee222..",
         "...44333e.e33222...",
         "....4333eee3222....",
         ".....33333332......",
         ".....3e3e3e32......",
         ".....3e3e3e22......",
         "......3222 2.......".replace(" ", "2")]
KEY = {"L": GREEN[3], "l": GREEN[4], "g": GREEN[2], "4": BONE[4], "3": BONE[3], "2": BONE[2], "e": RED[0]}

def skull(im, x, y, ink=None):
    L = Layer(im.width, im.height)
    key = KEY if ink is None else {k: (ink[0] if k == "e" else ink[1] if k in "Llg" else ink[2]) for k in KEY}
    L.art(x, y, SKULL, key); L.ring(RED[0] if ink is None else ink[0]); L.blit(im)

def sword(im, x0, y0, d, n):
    """A short sword from the hilt (x0,y0), going up and to the side d."""
    L = Layer(im.width, im.height)
    for i in range(n):
        x, y = x0 + d * i, y0 - i
        if i < 5: L.put(x, y, GOLD[1]); L.put(x + d, y, GOLD[2])
        elif i == 5:
            for k in range(-4, 5): L.put(x + d * k, y + k, GOLD[3] if k < 2 else GOLD[2]); L.put(x + d * k + d, y + k, GOLD[1])
        else:
            L.put(x, y, STEEL[4]); L.put(x + d, y, STEEL[3]); L.put(x, y + 1, STEEL[2])
    L.ring(RED[0]); L.blit(im)

def cover():
    w, h = 156, 174; im = Image.new("RGBA", (w * 2, h))
    book.leather(im, 0, 0, w, h, 9)
    for m, c in ((8, GOLD[1]), (10, RED[5])):
        for i in range(m, w - m): im.putpixel((i, m), c); im.putpixel((i, h - 1 - m), c)
        for i in range(m, h - m): im.putpixel((m, i), c); im.putpixel((w - 1 - m, i), c)
    cx, cy = 78, 86
    for a in range(720):                                   # a round shield behind the skull
        t = math.radians(a / 2)
        for r, c in ((44, GOLD[0]), (43, GOLD[2]), (42, GOLD[3] if 180 < a / 2 < 300 else GOLD[2]), (41, GOLD[1])):
            im.putpixel((round(cx + r * math.cos(t)), round(cy + r * math.sin(t))), c)
    for k in range(12):
        t = math.radians(k * 30); x, y = round(cx + 36 * math.cos(t)), round(cy + 36 * math.sin(t))
        for dx, dy in ((0, 0), (1, 0), (0, 1), (1, 1)): im.putpixel((x + dx, y + dy), GOLD[3] if dx + dy == 0 else GOLD[1])
    sword(im, cx - 27, cy + 27, 1, 54); sword(im, cx + 26, cy + 27, -1, 54)
    big = Image.new("RGBA", (23, 24)); skull(big, 2, 2); big = big.resize((46, 48), 0)
    im.alpha_composite(big, (cx - 23, cy - 26))
    for a in ((0, 0, 0, 0), (w - 1, 0, 1, 0), (0, h - 1, 0, 1), (w - 1, h - 1, 1, 1)): book.corner(im, *a)
    book.leather(im, w, 0, w, h, 4); n = noise(3, 400, 300, 12)
    for y in range(6, h - 6):
        for x in range(6, w - 6):
            e = min(x, y, w - 1 - x, h - 1 - y)
            c = RED[1] if e == 6 else pick(RED, 3.1 + (n(x, y) - .5) * 1.2, 2, 4)
            im.putpixel((w + x, y), c)
    tiny = Image.new("RGBA", (23, 24)); skull(tiny, 2, 2, (RED[2], RED[4], RED[5]))
    for j in range(5):
        for i in range(4 + j % 2): im.alpha_composite(tiny, (w + 10 + 14 * (1 - j % 2) + i * 28, 12 + j * 31))
    return im

def seal(im, x0, state):
    """20x20: 0 open (red wax), 1 under the mouse (gold), 2 the deepest one (red wax, gold rim), 3 not earned yet (a faint ink ring)."""
    ramp = {0: RED, 1: [GOLD[0], GOLD[1], GOLD[1], GOLD[2], GOLD[3], GOLD[4]], 2: RED}.get(state)
    for y in range(20):
        for x in range(20):
            dx, dy = x - 9.5, y - 9.5; r = math.hypot(dx, dy); edge = 8.5 + (0 if state == 3 else .35) * math.cos(math.atan2(dy, dx) * 10)
            if r > edge: continue
            if state == 3:
                if r > edge - 1 and int((math.atan2(dy, dx) / math.pi + 1) * 12) % 2 == 0: im.putpixel((x0 + x, y), INK[3])
                continue
            light = -(dx + dy) / 13
            c = ramp[0] if r > edge - 1 else pick(ramp, 3 + light + (.9 if 6 < r < 7.2 and light > 0 else -.9 if 6 < r < 7.2 else 0), 1, 5)
            if state == 2 and edge - 2 < r <= edge - 1: c = GOLD[3] if light > 0 else GOLD[2]
            im.putpixel((x0 + x, y), c)

def bits():
    """128x64: four seals (20x20 at 0,0), page curl (84,0,14,14), divider with a skull (0,24,80,11), faint skull stamp (0,38,23,24)."""
    im = Image.new("RGBA", (128, 64))
    for s in range(4): seal(im, s * 20, s)
    im.paste(book.bits().crop((20, 0, 34, 14)), (84, 0))
    for x in range(80):
        if abs(x - 39.5) > 8: im.putpixel((x, 29), INK[3] if abs(x - 39.5) < 36 else PAPER[1])
        if 10 < abs(x - 39.5) < 22: im.putpixel((x, 31), INK[3])
    L = Layer(128, 64)
    L.art(35, 24, [".44433322.", "4444333322", "4ee433ee22", "4ee433ee22", ".444ee322.", "..3e33e2..", "..3e33e2.."], {"4": BONE[4], "3": BONE[3], "2": BONE[2], "e": RED[0]})
    L.ring(INK[1]); L.blit(im)
    skull(im, 2, 40, (PAPER[0], PAPER[1], PAPER[2]))
    return im

if __name__ == "__main__":
    A = sys.argv[1]
    book.frame = ledger.ruled
    for n, f in (("book", book.book), ("cover", cover), ("bits", bits)): f().save(f"{A}/{n}.png")
