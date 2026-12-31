#!/usr/bin/env python3
"""Board and panel artwork: the price board and the on-screen quality control.

Both are painted here rather than in Unity so a frame is reproducible from the commit, and both
are written as PNG into Assets/Textures for the build and as raw RGB(A) into /tmp/tex for the
rasteriser, which samples the same bytes the build ships.

Arabic is shaped by Pillow's own harfbuzz path (direction="rtl"), the same way the sign and the
first price board were painted. Do not pre-reverse the string: the shaper does it.
"""
import json, sys, pathlib
import numpy as np
from PIL import Image, ImageDraw, ImageFont

# Noto Sans (not Noto Sans Arabic) because the panel mixes Arabic labels with Latin digits and
# the "%" and "x" symbols: Noto Sans Arabic has no Latin glyphs and they came out as tofu boxes.
# Two faces, because neither covers the other: Noto Sans Arabic has the Arabic and no Latin,
# Noto Sans has the Latin and no Arabic. Arabic runs go through the Arabic face with
# direction="rtl" so harfbuzz shapes them; numbers and units go through the Latin face.
AR_FONT = "/usr/share/fonts/truetype/noto/NotoSansArabic-Bold.ttf"
LAT_FONT = "/usr/share/fonts/truetype/noto/NotoSans-Bold.ttf"

def font(size, latin=False):
    return ImageFont.truetype(LAT_FONT if latin else AR_FONT, size)

def rtl(d, xy, text, f, fill, anchor="ra"):
    d.text(xy, text, font=f, fill=fill, anchor=anchor, direction="rtl", language="ar")

# ---------------------------------------------------------------- price board
# A painted board, not a screen: a warm paper field with dark type. Bright type on a dark field
# reads as a display, which is not what hangs over a street kiosk.
def price_board():
    W, H = 512, 384
    img = Image.new("RGB", (W, H), (232, 221, 196))
    d = ImageDraw.Draw(img)
    # paper tone with a little unevenness so it is not a flat fill
    rng = np.random.default_rng(11)
    a = np.asarray(img).astype(np.float32)
    n = rng.normal(0, 3.0, (H, W, 1)).repeat(3, axis=2)
    a = np.clip(a + n, 0, 255)
    # painted border
    d.rectangle([6, 6, W - 7, H - 7], outline=(120, 74, 44), width=4)
    d.rectangle([14, 14, W - 15, H - 15], outline=(150, 104, 66), width=2)

    dark = (58, 40, 26)
    f_title = font(44)
    f_item = font(52)
    f_price = font(56)

    rtl(d, (W - 40, 34), "قائمة الأسعار", f_title, dark)
    d.line([(40, 96), (W - 40, 96)], fill=(150, 104, 66), width=3)

    rows = [("فول", "8"), ("طعمية", "6"), ("ساندوتش", "12")]
    y = 120
    for name, price in rows:
        # the price sits at the left end of its own line, close enough to read as part of it
        wname = d.textlength(name, font=f_item, direction="rtl", language="ar")
        px = W - 46 - wname - 28
        rtl(d, (W - 46, y), name, f_item, dark)
        d.text((px, y + 4), price, font=f_price, fill=(150, 74, 30), anchor="ra")
        y += 84

    img.save("Assets/Textures/menu.png")
    np.asarray(img, np.uint8).tofile("/tmp/tex/menu.raw")
    print("menu: painted board written")

# ---------------------------------------------------------------- quality panel
def panel(ui):
    x, y, w, h = ui["rect"]
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, w - 1, h - 1], radius=10, fill=(26, 28, 32, 238), outline=(198, 166, 104, 255), width=2)

    cream = (238, 232, 218)
    gold = (198, 166, 104)
    dim = (168, 168, 164)

    rtl(d, (w - 22, 16), ui["title"], font(30), cream)
    d.line([(20, 60), (w - 20, 60)], fill=gold, width=1)

    rows = ui["rows"]
    yy = 74
    for r in rows:
        # RTL row: label at the right, its value immediately to its left so the pair reads as one
        # thing, and the two arrows at the outer edge of the row where the thumb goes
        lw = d.textlength(r["label"], font=font(24), direction="rtl", language="ar")
        rtl(d, (w - 22, yy), r["label"], font(24), dim)
        d.text((w - 22 - lw - 18, yy - 2), r["value"], font=font(24, latin=True), fill=cream, anchor="ra")
        cy = yy + 13
        d.polygon([(46, cy), (34, cy - 8), (34, cy + 8)], fill=gold)
        d.polygon([(66, cy), (78, cy - 8), (78, cy + 8)], fill=gold)
        yy += 46

    # the cost line: drawn pixels and shadow-map area, the two numbers the tiers are built on
    d.line([(20, yy - 4), (w - 20, yy - 4)], fill=(70, 72, 78), width=1)
    d.text((22, yy + 6), ui["cost"], font=font(19, latin=True), fill=gold, anchor="la")
    rtl(d, (w - 22, yy + 34), ui["hint"], font(17), dim)

    img.save("/tmp/tex/panel.png")
    np.asarray(img.convert("RGB"), np.uint8).tofile("/tmp/tex/panel.raw")
    print("panel: %dx%d written" % (w, h))

if __name__ == "__main__":
    scene = json.load(open(sys.argv[1] if len(sys.argv) > 1 else "/tmp/scene.json"))
    if "--menu" in sys.argv or len(sys.argv) == 1:
        price_board()
    panel(scene["ui"])
