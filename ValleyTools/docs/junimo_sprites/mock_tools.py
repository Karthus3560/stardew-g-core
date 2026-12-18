"""Mock-up: the work frames with a game tool icon in the hand, as the mod would draw it."""
import json, sys
from PIL import Image, ImageDraw

SHEET, META, TOOLS, OUT = sys.argv[1:5]
sheet = Image.open(SHEET).convert("RGBA")
meta = json.load(open(META, encoding="utf-8"))
tools = Image.open(TOOLS).convert("RGBA")
ICON = {"axe": (80, 160), "pickaxe": (80, 96), "hoe": (80, 32)}
GRIP = (1, 14)  # handle end inside the 16x16 icon (head points up-right, 45 degrees)
S = 6
TOOL_SCALE = 0.6
tint = (150, 230, 120)

# head direction in degrees (0 = right, 90 = up), per pose/direction/frame
ANGLES = {
    ("swing", "down"): [90, -90, -115],
    ("swing", "side"): [150, -20, -70],
    ("swing", "up"):   [90, -90, -65],
}

def tinted(im):
    r, g, b, a = im.split()
    return Image.merge("RGBA", (r.point(lambda v: v * tint[0] // 255), g.point(lambda v: v * tint[1] // 255),
                                b.point(lambda v: v * tint[2] // 255), a))

def icon(name):
    x, y = ICON[name]
    k = TOOL_SCALE
    im = tools.crop((x, y, x + 16, y + 16)).resize((round(16 * S * k), round(16 * S * k)), Image.NEAREST)
    # canvas centred on the grip so rotation pivots there
    c = Image.new("RGBA", (64 * S, 64 * S))
    gx, gy = round((GRIP[0] + 0.5) * S * k), round((GRIP[1] + 0.5) * S * k)
    c.paste(im, (32 * S - gx, 32 * S - gy))
    return c

def frame_img(i):
    return tinted(sheet.crop((i % 8 * 16, i // 8 * 16, i % 8 * 16 + 16, i // 8 * 16 + 16))).resize((16 * S, 16 * S), Image.NEAREST)

cell = 16 * S + 70
rows = [(t, d) for t in ("axe", "pickaxe", "hoe") for d in ("down", "side", "up")]
out = Image.new("RGBA", (150 + 3 * cell, len(rows) * cell + 10), (88, 130, 72, 255))
dr = ImageDraw.Draw(out)
for r, (tool, d) in enumerate(rows):
    y0 = 5 + r * cell + 35
    dr.text((6, y0 + 40), f"{tool} / {d}", fill=(255, 255, 255, 255))
    for k, e in enumerate(meta["poses"]["swing"][d]):
        x0 = 150 + k * cell + 35
        body = frame_img(e["frame"])
        ang = ANGLES[("swing", d)][k] - 45  # icon head starts at 45 degrees
        t = icon(tool).rotate(ang, resample=Image.NEAREST)
        hx, hy = e["hand"]
        tx = x0 + hx * S + S // 2 - 32 * S
        ty = y0 + hy * S + S // 2 - 32 * S
        if e["behind"]:
            out.paste(t, (tx, ty), t)
            out.alpha_composite(body, (x0, y0))
        else:
            out.alpha_composite(body, (x0, y0))
            out.paste(t, (tx, ty), t)
out.save(OUT)
