#!/usr/bin/env python3
"""Draw the HUD and the quality panel exactly as the runtime composes them, without Unity.

The build's text is sprites from Assets/Resources/arabic_atlas.png placed by KioskArabic.Row, and
the panel geometry is the same design-unit layout KioskHud and KioskQualityControl build in code.
This script repeats that layout from the same table, so a frame of it is evidence about the
composition: the words, the order of them, the baseline and the fit. It is not evidence about
Unity's canvas, which cannot run here.

usage: python3 Tools/Raster/mock_hud.py /tmp/mock_hud.png
"""
import re, sys
from PIL import Image

ATLAS = "Assets/Resources/arabic_atlas.png"
TABLE = "Assets/Scripts/Core/ArabicAtlas.cs"
BAKE = 64
CELL = 96

rects = {}
src = open(TABLE).read()
for m in re.finditer(r'Key = "((?:[^"\\]|\\.)*)", X = (\d+), Y = (\d+), W = (\d+), H = (\d+)', src):
    rects[m.group(1)] = tuple(int(m.group(i)) for i in range(2, 6))

atlas = Image.open(ATLAS).convert("RGBA")
W, H = 1280, 720
frame = Image.new("RGBA", (W, H), (26, 30, 34, 255))

def width(key, size):
    r = rects.get(key)
    return 0 if r is None else r[2] * size / BAKE

def row(canvas, keys, edge, y, size, colour, rtl, ox, oy, left=False):
    """Same rule as KioskArabic.Row: right-aligned on `edge`, Arabic right to left, numbers
    left to right ending at the edge."""
    total = sum(width(k, size) for k in keys)
    if left:
        edge = edge + total          # left-aligned: the run starts at `edge`, same as ArabicLine
    cursor = edge if rtl else edge - total
    for k in keys:
        r = rects.get(k)
        if r is None:
            print("missing glyph:", k)
            continue
        w = width(k, size)
        h = CELL * size / BAKE
        x, y0, gw, gh = r
        cell = atlas.crop((x, y0, x + gw, y0 + gh)).resize((max(1, int(round(w))), max(1, int(round(h)))), Image.LANCZOS)
        if rtl:
            cursor -= w
            px = cursor
        else:
            px = cursor
            cursor += w
        canvas.alpha_composite(cell, (int(round(ox + px)), int(round(oy + y))))

def panel(canvas, x, y, w, h, fill):
    from PIL import ImageDraw
    d = ImageDraw.Draw(canvas)
    d.rounded_rectangle([x, y, x + w - 1, y + h - 1], radius=10, fill=fill, outline=(198, 166, 104, 255), width=2)

CREAM = (238, 232, 218, 255); GOLD = (198, 166, 104, 255); DIM = (160, 160, 156, 255)

# ---- the HUD, on the loop state the frame shows: customer at the counter, one order, no money yet
panel(frame, W - 24 - 456, 20, 456, 200, (20, 22, 26, 225))
hx, hy = W - 24 - 456, 20
row(frame, ["label:الساعة"], 436, 8, 19, DIM, True, hx, hy)
row(frame, ["d0", "d8", "sym::", "d0", "d0"], 364, 4, 34, CREAM, False, hx, hy)
row(frame, ["label:الفلوس"], 436, 48, 19, DIM, True, hx, hy)
row(frame, ["d0", "cur"], 364, 44, 28, CREAM, True, hx, hy)
row(frame, ["step:خد الطلب"], 214, 8, 30, GOLD, True, hx, hy)
row(frame, ["d0", "sym:.", "d0", "sym:s"], 214, 54, 26, CREAM, False, hx, hy)
row(frame, ["label:الطلب"], 436, 100, 19, DIM, True, hx, hy)
row(frame, ["order:طعمية:1"], 360, 96, 32, GOLD, True, hx, hy)
row(frame, ["label:الزبون"], 436, 152, 19, DIM, True, hx, hy)
row(frame, ["say:طعمية:1"], 360, 150, 24, CREAM, True, hx, hy)

# ---- the quality panel, on its default tier
px, py = 80, 100
panel(frame, px, py, 440, 296, (16, 17, 20, 246))
row(frame, ["q:title"], 440 - 20, 4, 28, CREAM, True, px, py)
row(frame, ["q:cur:متوسط"], 20, 8, 22, GOLD, True, px, py, left=True)
tiers = [("منخفض", "low"), ("متوسط", "med"), ("عالي", "high")]
y = 64
for name, en in tiers:
    on = en == "med"
    if on:
        from PIL import ImageDraw
        d = ImageDraw.Draw(frame)
        d.rectangle([px + 430, py + y - 6, px + 435, py + y + 54], fill=GOLD)
        d.line([(px + 8, py + y + 53), (px + 418, py + y + 53)], fill=GOLD, width=2)
    row(frame, ["q:tier:" + name], 440 - 20, y - 5, 24, GOLD if on else DIM, True, px, py)
    row(frame, ["q:res:" + en], 22, y - 3, 22, GOLD if on else CREAM, False, px, py, left=True)
    row(frame, ["q:nums:" + en], 22, y + 26, 14, GOLD if on else DIM, False, px, py, left=True)
    y += 58
from PIL import ImageDraw
d = ImageDraw.Draw(frame)
d.rounded_rectangle([px + 20, py + 244, px + 20 + 399 - 1, py + 288], radius=8, fill=(198, 166, 104, 255))
row(frame, ["q:button"], 440 - 41, 5, 22, (20, 22, 26, 255), True, px + 20, py + 244)

out = sys.argv[1] if len(sys.argv) > 1 else "/tmp/mock_hud.png"
frame.convert("RGB").save(out)
print("wrote", out)
