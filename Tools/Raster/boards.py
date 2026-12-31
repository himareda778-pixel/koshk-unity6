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
# The in-game control as the runtime lays it out: title, the tier the player is on, the three
# tiers with the numbers each one sets, and the pressable button. Drawn from the scene's own
# tier table, so the frame cannot show a tier the build does not have.
def panel(ui):
    x, y, w, h = ui["rect"]
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, w - 1, h - 1], radius=10, fill=(16, 17, 20, 246), outline=(198, 166, 104, 255), width=2)

    cream = (238, 232, 218)
    gold = (198, 166, 104)
    dim = (160, 160, 156)

    rtl(d, (w - 20, 26), ui["title"], font(28), cream, anchor="rm")
    rtl(d, (20, 26), "الحالي: " + ui["current"], font(22), gold, anchor="lm")
    d.line([(20, 56), (w - 20, 56)], fill=gold, width=1)

    yy = 64
    for t in ui["tiers"]:
        on = t["on"]
        # the row the player is on: a gold bar at its edge and a gold rule under it, with the text
        # kept gold on the dark panel. No gold fill, because a filled row and the filled button
        # would then look like the same kind of thing, and the row a player most needs to read was
        # the one that disappeared.
        if on:
            d.rectangle([w - 10, yy - 8, w - 5, yy + 52], fill=gold)
            d.line([(8, yy + 53), (w - 14, yy + 53)], fill=gold, width=2)
        rtl(d, (w - 20, yy + 13), t["name"], font(24), gold if on else dim, anchor="rm")
        d.text((22, yy + 13), t["res"], font=font(22, latin=True), fill=gold if on else cream, anchor="lm")
        d.text((22, yy + 37), t["nums"], font=font(14, latin=True), fill=gold if on else dim, anchor="lm")
        yy += 58

    # the button: gold field, dark type, the full width of the panel where a thumb lands
    d.rounded_rectangle([20, 244, w - 21, 288], radius=8, fill=(198, 166, 104, 255), outline=(232, 204, 150, 255), width=2)
    rtl(d, (w // 2, 266), ui["button"], font(22), (20, 22, 26), anchor="mm")

    img.save("/tmp/tex/panel.png")
    np.asarray(img.convert("RGB"), np.uint8).tofile("/tmp/tex/panel.raw")
    print("panel: %dx%d written, %d tiers" % (w, h, len(ui["tiers"])))


def d_textlen(txt, f):
    tmp = Image.new("RGBA", (8, 8))
    dd = ImageDraw.Draw(tmp)
    return dd.textlength(txt, font=f, direction="rtl", language="ar")


# ---------------------------------------------------------------- HUD and order ticket
def hud(h):
    x, y, w, hh = h["rect"]
    img = Image.new("RGBA", (w, hh), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, w - 1, hh - 1], radius=10, fill=(20, 22, 26, 225), outline=(198, 166, 104, 255), width=2)
    cream = (238, 232, 218); gold = (198, 166, 104); dim = (160, 160, 156)
    # clock, right; money, left; the step, on its own line with the fry timer
    rtl(d, (w - 20, 12), "الساعة", font(19), dim)
    d.text((w - 92, 8), h["clock"], font=font(34, latin=True), fill=cream, anchor="ra")
    rtl(d, (w - 20, 52), "الفلوس", font(19), dim)
    rtl(d, (w - 92, 48), h["money"], font(28), cream)
    # left column: the step, right-aligned against a fixed edge so it sits under the clock column
    rtl(d, (214, 12), h["step"], font(30), gold)
    d.text((214, 58), h["fry"], font=font(26, latin=True), fill=cream, anchor="ra")
    # the order, on its own row at reading size: a counter slip is a prop, this is what the
    # player actually reads to know what to fry
    if h.get("order"):
        d.line([(16, 96), (w - 16, 96)], fill=(70, 72, 78), width=1)
        rtl(d, (w - 20, 104), "الطلب", font(19), dim)
        rtl(d, (w - 96, 100), h["order"], font(32), gold)
    # what the customer says, in his own words from the loop, under the order
    if h.get("speech"):
        d.line([(16, 148), (w - 16, 148)], fill=(70, 72, 78), width=1)
        rtl(d, (w - 20, 156), "الزبون", font(18), dim)
        rtl(d, (w - 96, 154), h["speech"], font(24), cream)
    img.save("/tmp/tex/hud.png")
    # a stamp, so a render can prove the HUD art it composites was drawn from this exact scene
    import hashlib, json as _json
    open("/tmp/tex/hud.stamp", "w").write(
        hashlib.sha1(_json.dumps(h, sort_keys=True, ensure_ascii=False).encode()).hexdigest())
    print("hud: %dx%d written" % (w, hh))

def speech(sp):
    """The customer's line, in a bubble over his head. Drawn from the scene's text, so the words on
    screen are the words the loop produced, not a caption written by hand."""
    txt = sp["text"]
    f = font(26)
    tw = d_textlen(txt, f)
    w = int(min(560, max(200, tw + 56)))
    hh = 96
    img = Image.new("RGBA", (w, hh), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, w - 1, hh - 26], radius=16, fill=(248, 245, 236, 240), outline=(198, 166, 104, 255), width=2)
    d.polygon([(w // 2 - 16, hh - 27), (w // 2 + 16, hh - 27), (w // 2 + 4, hh - 2)], fill=(248, 245, 236, 240))
    rtl(d, (w - 26, 20), txt, f, (38, 34, 28))
    img.save("/tmp/tex/speech.png")
    import hashlib, json as _json
    open("/tmp/tex/speech.stamp", "w").write(
        hashlib.sha1(_json.dumps(sp, sort_keys=True, ensure_ascii=False).encode()).hexdigest())
    print("speech: %dx%d written" % (w, hh))


def ticket(tk):
    x, y, w, hh = tk["rect"]
    img = Image.new("RGBA", (w, hh), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # a paper slip, not a screen: cream stock, dark type, a torn bottom edge.
    # Every y is a fraction of the slip height, so the same artwork works at any size.
    d.polygon([(0, 0), (w - 1, 0), (w - 1, hh - 12), (w - 18, hh - 4), (w - 40, hh - 13),
               (w - 64, hh - 4), (w - 88, hh - 12), (w - 114, hh - 5), (w - 138, hh - 13),
               (w - 164, hh - 5), (0, hh - 12)], fill=(238, 231, 210, 245))
    dark = (54, 40, 28)
    ft = max(14, int(hh * 0.17))
    fi = max(18, int(hh * 0.30))
    fp = max(15, int(hh * 0.22))
    rtl(d, (w - 14, int(hh * 0.06)), tk["title"], font(ft), (140, 90, 50))
    rtl(d, (w - 14, int(hh * 0.30)), tk["item"], font(fi), dark)
    # the price is a number and a currency letter: the number in the Latin face, the letter in the
    # Arabic one, because neither face carries both
    num = tk["price"].split(" ")[0]
    fy = int(hh * 0.36)
    d.text((14, fy), num, font=font(fp, latin=True), fill=(150, 74, 30), anchor="la")
    d.text((14 + d.textlength(num, font=font(fp, latin=True)) + 5, fy), "ج", font=font(fp), fill=(150, 74, 30), anchor="la")
    d.line([(14, int(hh * 0.86)), (w - 14, int(hh * 0.86))], fill=(150, 104, 66), width=2)
    img.save("/tmp/tex/ticket.png")
    print("ticket: %dx%d written" % (w, hh))


def ticket_world():
    """The order slip as a world texture: same artwork as the overlay, fixed 256x144 so the raw the
    rasteriser samples and the PNG the build ships are the same bytes."""
    tk = {"rect": [0, 0, 512, 512], "title": "طلب جديد", "item": "طعمية", "price": "6 ج"}
    w, hh = 512, 512
    img = Image.new("RGBA", (w, hh), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.polygon([(0, 0), (w - 1, 0), (w - 1, hh - 58), (w - 92, hh - 22), (w - 206, hh - 64),
               (w - 328, hh - 22), (w - 450, hh - 60), (w - 560, hh - 25), (0, hh - 58)],
              fill=(238, 231, 210, 255))
    dark = (54, 40, 28)
    rtl(d, (w - 36, 34), tk["title"], font(76), (140, 90, 50))
    rtl(d, (w - 36, 150), tk["item"], font(132), dark)
    num = tk["price"].split(" ")[0]
    d.text((36, 190), num, font=font(104, latin=True), fill=(150, 74, 30), anchor="la")
    d.text((36 + d.textlength(num, font=font(104, latin=True)) + 18, 190), "ج", font=font(92), fill=(150, 74, 30), anchor="la")
    d.line([(36, 420), (w - 36, 420)], fill=(150, 104, 66), width=6)
    img.convert("RGB").save("/tmp/tex/ticket_world.png")
    np.asarray(img.convert("RGB"), np.uint8).tofile("/tmp/tex/ticket_world.raw")
    img.convert("RGB").save("/workspace/koshk/Assets/Textures/ticket.png")
    print("ticket_world: 512x512 written")

if __name__ == "__main__":
    scene = json.load(open(sys.argv[1] if len(sys.argv) > 1 else "/tmp/scene.json"))
    if "--menu" in sys.argv or len(sys.argv) == 1:
        price_board()
    if "ui" in scene: panel(scene["ui"])
    if "hud" in scene: hud(scene["hud"])
    if "ticket" in scene: ticket(scene["ticket"])
    if "speech" in scene: speech(scene["speech"])
    ticket_world()
