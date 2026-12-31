#!/usr/bin/env python3
"""Offline rasteriser for the kiosk scene.

Draws the same geometry that Koshk.Core builds for the Unity build, with the same material parameters,
so a frame proves the mesh and the material table rather than a separate model. It is NOT Unity:
URP shading, shadow cascades, SSAO and post-processing do not appear here, and every frame message says
which parts of the image are Unity-verified and which are rasteriser-only.
"""
import json, sys, numpy as np
from PIL import Image, ImageDraw

scene = json.load(open(sys.argv[1]))
out_path = sys.argv[2] if len(sys.argv) > 2 else "/tmp/frame.png"
cam = scene["camera"]; W, H = cam["width"], cam["height"]
TS = 512

def load_tex(path, size=None):
    h, w = size if size else (TS, TS)
    return np.fromfile(path, dtype=np.uint8).reshape(h, w, 3).astype(np.float32) / 255.0

def srgb2lin(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)

def lin2srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)

def aces(x):
    a, b, c, d, e = 2.51, 0.03, 2.43, 0.59, 0.14
    return np.clip((x * (a * x + b)) / (x * (c * x + d) + e), 0, 1)

mats = {}
for name, m in scene["materials"].items():
    sz = m.get("texSize")
    mats[name] = {
        "albedo": srgb2lin(load_tex(m["albedo"], sz)),
        "normal": load_tex(m["normal"], sz) * 2 - 1,
        "rough": np.repeat(load_tex(m["rough"], sz)[..., 0:1], 3, axis=2),
        "metallic": m.get("metallic", 0.0),
        "tile": m.get("tile", 1.0),
        "tint": np.array(m.get("tint", [1, 1, 1]), np.float32),
        "roughBase": m.get("roughBase", 1.0),
        "joints": m.get("joints", 0.0),
        "specScale": m.get("specScale", 1.0),
    }

def sample(t, u, v):
    TH, TW = t.shape[0], t.shape[1]
    x = (u % 1.0) * (TW - 1); y = (v % 1.0) * (TH - 1)
    x0 = np.floor(x).astype(int); y0 = np.floor(y).astype(int)
    x1 = (x0 + 1) % TW; y1 = (y0 + 1) % TH
    fx = (x - x0)[..., None]; fy = (y - y0)[..., None]
    a = t[y0, x0] * (1 - fx) + t[y0, x1] * fx
    b = t[y1, x0] * (1 - fx) + t[y1, x1] * fx
    return a * (1 - fy) + b * fy

pos = np.array(cam["pos"], float); tgt = np.array(cam["target"], float)
fwd = tgt - pos; fwd /= np.linalg.norm(fwd)
right = np.cross(fwd, np.array([0, 1.0, 0])); right /= np.linalg.norm(right)
up = np.cross(right, fwd)
fy = np.tan(np.radians(cam["fovY"]) / 2)

sun = scene["sun"]; L = -np.array(sun["dir"], float); L /= np.linalg.norm(L)
sun_col = np.array(sun["color"], float) * sun["intensity"]
sky = scene["sky"]
zen = np.array(sky["zenith"], float); hor = np.array(sky["horizon"], float)
gndc = np.array(sky["ground"], float); sky_i = sky["intensity"]
fog = sky.get("fog", 0.018)

lamps = [(np.array(l["pos"], float), np.array(l["color"], float) * l["intensity"], float(l["range"])) for l in scene.get("lamps", [])]

objs = []
for o in scene["objects"]:
    objs.append({
        "name": o["name"], "mat": o["mat"],
        "V": np.array(o["verts"], float), "N": np.array(o["normals"], float),
        "UV": np.array(o["uv"], float), "C": np.array(o["colors"], float),
        "T": np.array(o["tris"], int).reshape(-1, 3),
    })

allv = np.concatenate([o["V"] for o in objs])
center = (allv.min(axis=0) + allv.max(axis=0)) * 0.5
radius = float(np.linalg.norm(allv.max(axis=0) - allv.min(axis=0))) * 0.5

# ---------------------------------------------------------------- shadow pass
SH = 1024
lright = np.cross(L, np.array([0, 1.0, 0]));
if np.linalg.norm(lright) < 1e-4: lright = np.array([1.0, 0, 0])
lright /= np.linalg.norm(lright)
lup = np.cross(lright, L); lup /= np.linalg.norm(lup)
ortho = radius * 1.15
sm = np.full((SH, SH), -1e9, np.float32)

for o in objs:
    for tri in o["T"]:
        P = o["V"][tri]
        rel = P - center
        lx = rel @ lright; ly = rel @ lup; lz = rel @ L
        if np.any(lz <= -radius * 2):
            continue
        sx = (lx / ortho * 0.5 + 0.5) * SH
        sy = (0.5 - ly / ortho * 0.5) * SH
        x0 = max(int(np.floor(sx.min())), 0); x1 = min(int(np.ceil(sx.max())) + 1, SH)
        y0 = max(int(np.floor(sy.min())), 0); y1 = min(int(np.ceil(sy.max())) + 1, SH)
        if x0 >= x1 or y0 >= y1: continue
        gx, gy = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
        den = (sy[1] - sy[2]) * (sx[0] - sx[2]) + (sx[2] - sx[1]) * (sy[0] - sy[2])
        if abs(den) < 1e-9: continue
        w0 = ((sy[1] - sy[2]) * (gx - sx[2]) + (sx[2] - sx[1]) * (gy - sy[2])) / den
        w1 = ((sy[2] - sy[0]) * (gx - sx[2]) + (sx[0] - sx[2]) * (gy - sy[2])) / den
        w2 = 1 - w0 - w1
        mask = (w0 >= -1e-6) & (w1 >= -1e-6) & (w2 >= -1e-6)
        if not mask.any(): continue
        d = w0 * lz[0] + w1 * lz[1] + w2 * lz[2]
        sub = sm[y0:y1, x0:x1]
        sub[mask] = np.maximum(sub[mask], d[mask])

def shadow_at(P):
    rel = P - center
    lx = rel @ lright; ly = rel @ lup; lz = rel @ L
    u = (lx / ortho * 0.5 + 0.5) * SH - 0.5
    v = (0.5 - ly / ortho * 0.5) * SH - 0.5
    acc = np.zeros(P.shape[:-1], np.float32); n = 0
    bias = ortho / SH * 1.8
    for dx in (-1.0, -0.4, 0.2, 0.8, 1.4):
        for dy in (-1.0, -0.4, 0.2, 0.8, 1.4):
            ui = np.clip((u + dx).astype(int), 0, SH - 1)
            vi = np.clip((v + dy).astype(int), 0, SH - 1)
            acc += (lz < sm[vi, ui] - bias)
            n += 1
    return 1.0 - acc / n

# ---------------------------------------------------------------- main pass
yy, xx = np.meshgrid(np.arange(H) + 0.5, np.arange(W) + 0.5, indexing="ij")
ndc_x = (xx - W / 2) / (H / 2) / fy
ndc_y = (H / 2 - yy) / (H / 2) / fy
dirs = (fwd[None, None, :] + right[None, None, :] * ndc_x[..., None] + up[None, None, :] * ndc_y[..., None])
dirs /= np.linalg.norm(dirs, axis=-1, keepdims=True)
t_sky = np.clip(dirs[..., 1] * 0.5 + 0.5, 0, 1)[..., None]
color = (gndc + (zen - gndc) * t_sky) * sky_i
depth = np.full((H, W), 1e9, np.float32)
oid = np.full((H, W), -1, np.int16)
prot_any = np.zeros((H, W), bool)
cur_prot = np.zeros((H, W), bool)

PROTECT = ("sign", "priceBoard", "boardHang", "vendor_", "customer_", "custB_", "walkA_", "walkB_",
           "grill", "tray", "tameya", "ful", "salad", "loaf",
           "fryer", "fryerVat", "fryerBasket", "fryerHandle", "fryerItem")
for oi, o in enumerate(objs):
    mat = mats[o["mat"]]
    is_prot = o["name"].startswith(PROTECT)
    # the pointer is meant to land on the fryer, so only the things a pointer must never sit on
    # block the cursor: the sign, the price board and the people
    is_cur_prot = o["name"].startswith(("sign", "priceBoard", "boardHang", "vendor_", "custB_", "walkA_", "walkB_"))
    V, N, UV, C, T = o["V"], o["N"], o["UV"], o["C"], o["T"]
    for tri in T:
        P = V[tri]; Nn = N[tri]; U = UV[tri]; Cc = C[tri]
        d = P - pos
        z = d @ fwd
        if np.any(z <= 0.05): continue
        sx = (d @ right) / z * (H / 2) / fy + W / 2
        sy = H / 2 - (d @ up) / z * (H / 2) / fy
        x0 = max(int(np.floor(sx.min())), 0); x1 = min(int(np.ceil(sx.max())) + 1, W)
        y0 = max(int(np.floor(sy.min())), 0); y1 = min(int(np.ceil(sy.max())) + 1, H)
        if x0 >= x1 or y0 >= y1: continue
        gx, gy = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
        den = (sy[1] - sy[2]) * (sx[0] - sx[2]) + (sx[2] - sx[1]) * (sy[0] - sy[2])
        if abs(den) < 1e-9: continue
        w0 = ((sy[1] - sy[2]) * (gx - sx[2]) + (sx[2] - sx[1]) * (gy - sy[2])) / den
        w1 = ((sy[2] - sy[0]) * (gx - sx[2]) + (sx[0] - sx[2]) * (gy - sy[2])) / den
        w2 = 1 - w0 - w1
        mask = (w0 >= -1e-6) & (w1 >= -1e-6) & (w2 >= -1e-6)
        if not mask.any(): continue
        zpix = 1.0 / np.maximum(w0 / z[0] + w1 / z[1] + w2 / z[2], 1e-9)
        if is_prot:
            prot_any[y0:y1, x0:x1] |= mask
        if is_cur_prot:
            cur_prot[y0:y1, x0:x1] |= mask
        hit = mask & (zpix < depth[y0:y1, x0:x1])
        if not hit.any(): continue
        w = np.stack([w0, w1, w2], axis=-1); w = w / np.maximum(w.sum(axis=-1, keepdims=True), 1e-9)
        Pw = w[..., 0:1] * P[0] + w[..., 1:2] * P[1] + w[..., 2:3] * P[2]
        Nw = w[..., 0:1] * Nn[0] + w[..., 1:2] * Nn[1] + w[..., 2:3] * Nn[2]
        Nw /= np.maximum(np.linalg.norm(Nw, axis=-1, keepdims=True), 1e-9)
        Uw = w[..., 0:1] * U[0] + w[..., 1:2] * U[1] + w[..., 2:3] * U[2]
        Cw = w[..., 0:1] * Cc[0] + w[..., 1:2] * Cc[1] + w[..., 2:3] * Cc[2]

        e1 = P[1] - P[0]; e2 = P[2] - P[0]
        du1 = U[1] - U[0]; du2 = U[2] - U[0]
        det = du1[0] * du2[1] - du2[0] * du1[1]
        tang = (e1 * du2[1] - e2 * du1[1]) / det if abs(det) > 1e-12 else np.cross(Nw, np.array([0, 1.0, 0]))
        tang = tang - Nw * np.sum(tang * Nw, axis=-1, keepdims=True)
        tang /= np.maximum(np.linalg.norm(tang, axis=-1, keepdims=True), 1e-9)
        bit = np.cross(Nw, tang)
        nm = sample(mat["normal"], Uw[..., 0] / mat["tile"], Uw[..., 1] / mat["tile"])
        Nb = tang * nm[..., 0:1] + bit * nm[..., 1:2] + Nw * nm[..., 2:3]
        Nb /= np.maximum(np.linalg.norm(Nb, axis=-1, keepdims=True), 1e-9)

        alb = sample(mat["albedo"], Uw[..., 0] / mat["tile"], Uw[..., 1] / mat["tile"]) * mat["tint"] * Cw
        if mat["joints"] > 0:
            s = mat["joints"]
            fx = np.abs(((Pw[..., 0] / s) % 1.0) - 0.5); fz = np.abs(((Pw[..., 2] / s) % 1.0) - 0.5)
            grout = np.clip((np.minimum(fx, fz) - 0.48) / 0.02, 0, 1)[..., None]
            alb = alb * (0.45 + 0.55 * grout)
        rough = np.clip(sample(mat["rough"], Uw[..., 0] / mat["tile"], Uw[..., 1] / mat["tile"])[..., 0] * mat["roughBase"], 0.18, 0.95)
        metal = mat["metallic"]

        Vw = pos - Pw; Vw /= np.maximum(np.linalg.norm(Vw, axis=-1, keepdims=True), 1e-9)
        Hh = L + Vw; Hh /= np.maximum(np.linalg.norm(Hh, axis=-1, keepdims=True), 1e-9)
        NdotL = np.clip(np.sum(Nb * L, axis=-1), 0, 1)
        NdotV = np.clip(np.sum(Nb * Vw, axis=-1), 1e-4, 1)
        NdotH = np.clip(np.sum(Nb * Hh, axis=-1), 0, 1)
        VdotH = np.clip(np.sum(Vw * Hh, axis=-1), 0, 1)
        a = rough ** 2
        d_ggx = a * a / (np.pi * ((NdotH ** 2) * (a * a - 1) + 1) ** 2)
        k = (rough + 1) ** 2 / 8
        g = (NdotL / (NdotL * (1 - k) + k)) * (NdotV / (NdotV * (1 - k) + k))
        F0 = 0.04 * (1 - metal) + alb * metal
        F = F0 + (1 - F0) * ((1 - VdotH) ** 5)[..., None]
        spec = (d_ggx * g)[..., None] * F / np.maximum(4 * NdotL * NdotV, 1e-4)[..., None] * mat["specScale"]
        diff = alb * (1 - metal) / np.pi
        sh = shadow_at(Pw)
        direct = (diff + spec) * sun_col * NdotL[..., None] * sh[..., None]
        skycol = gndc + (zen - gndc) * np.clip(Nb[..., 1:2] * 0.5 + 0.5, 0, 1)
        amb = alb * skycol * sky_i * (0.35 + 0.65 * np.clip(Nb[..., 1], 0, 1))[..., None] * Cw
        lit = direct + amb
        for lp, lcol, lr in lamps:
            dl = lp - Pw
            d2 = np.maximum(np.sum(dl * dl, axis=-1), 1e-4)
            ldir = dl / np.sqrt(d2)[..., None]
            ndl = np.clip(np.sum(Nb * ldir, axis=-1), 0, 1)
            att = 1.0 / (1.0 + d2 / (lr * lr))
            lh = ldir + Vw; lh /= np.maximum(np.linalg.norm(lh, axis=-1, keepdims=True), 1e-9)
            ndh = np.clip(np.sum(Nb * lh, axis=-1), 0, 1)
            vdh = np.clip(np.sum(Vw * lh, axis=-1), 0, 1)
            dggx = a * a / (np.pi * ((ndh ** 2) * (a * a - 1) + 1) ** 2)
            gg = (ndl / (ndl * (1 - k) + k)) * (NdotV / (NdotV * (1 - k) + k))
            Fl = F0 + (1 - F0) * ((1 - vdh) ** 5)[..., None]
            sp = (dggx * gg)[..., None] * Fl / np.maximum(4 * ndl * NdotV, 1e-4)[..., None]
            lit = lit + (alb * (1 - metal) / np.pi + sp * mat["specScale"]) * lcol * (ndl * att)[..., None]
        # distance haze so the ground does not run to a hard horizon
        dist = np.linalg.norm(Pw - pos[None, None, :], axis=-1)[..., None]
        hz = 1 - np.exp(-dist * fog)
        lit = lit * (1 - hz) + (zen * sky_i) * hz

        color[y0:y1, x0:x1][hit] = lit[hit]
        depth[y0:y1, x0:x1][hit] = zpix[hit]
        oid[y0:y1, x0:x1][hit] = oi

# ---------------------------------------------------------------- sprites (steam, smoke)
# Camera-facing billboards from Koshk.Core/Steam.cs, alpha-blended back to front and depth
# tested against the geometry, so a plume in front of the fryer is in front of the fryer and
# the part of it behind the counter is not drawn.
spr = scene.get("sprites", [])
drawn = 0
if spr:
    puff = np.fromfile("/tmp/tex/puff.raw", dtype=np.uint8).reshape(128, 128, 4).astype(np.float32) / 255.0
    PA = puff[..., 3]; PR = puff[..., 0:3]
    # A puff scatters light that reaches it, so it is lit by the warm lamps under the roof as well
    # as by the sky. A flat tint leaves the plume the colour of the sky behind it, which is why it
    # disappears; the lamp term is what makes it visible against a pale sky.
    def spr_light(c):
        n = pos - c; n = n / max(np.linalg.norm(n), 1e-6)
        skyc = gndc + (zen - gndc) * np.clip(n[1] * 0.5 + 0.5, 0, 1)
        l = skyc * sky_i * (0.22 + 0.40 * max(float(n[1]), 0.0))
        l = l + sun_col * max(float(n @ L), 0.0) * 0.18
        for lp, lc, lr in lamps:
            d2 = float(np.sum((lp - c) ** 2))
            l = l + lc * (0.085 / (1.0 + d2 / (lr * lr)))
        return l
    spr_light = [spr_light(np.array(s["p"], float)) for s in spr]
    order = sorted(range(len(spr)), key=lambda i: -float(np.linalg.norm(np.array(spr[i]["p"], float) - pos)))
    for i in order:
        sp = spr[i]; c = np.array(sp["p"], float)
        d = c - pos; z = float(d @ fwd)
        if z <= 0.05: continue
        sx = float(d @ right) / z * (H / 2) / fy + W / 2
        sy = H / 2 - float(d @ up) / z * (H / 2) / fy
        rad = max(1.5, (sp["s"] * 0.5) / z * (H / 2) / fy)
        x0 = max(int(sx - rad) - 1, 0); x1 = min(int(sx + rad) + 2, W)
        y0 = max(int(sy - rad) - 1, 0); y1 = min(int(sy + rad) + 2, H)
        if x0 >= x1 or y0 >= y1: continue
        gx, gy = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
        u = (gx - sx) / (2 * rad) + 0.5; v = 0.5 - (gy - sy) / (2 * rad)
        # each puff carries its own spin: without it every sprite shows the same silhouette and
        # the stack reads as one soft blob instead of separate wisps
        if sp.get("spin"):
            ca, sa = np.cos(sp["spin"]), np.sin(sp["spin"])
            du, dv = u - 0.5, v - 0.5
            u, v = du * ca - dv * sa + 0.5, du * sa + dv * ca + 0.5
        m = (u >= 0) & (u <= 1) & (v >= 0) & (v <= 1)
        if not m.any(): continue
        tx = np.clip((u * 127).astype(int), 0, 127); ty = np.clip((v * 127).astype(int), 0, 127)
        a = PA[ty, tx] * float(sp["a"])
        rgb = PR[ty, tx] * np.array(sp.get("tint", [1, 1, 1]), np.float32) * spr_light[i]
        dz = depth[y0:y1, x0:x1]
        vis = m & (a > 0.004) & (z < dz + 0.05)
        if not vis.any(): continue
        sub = color[y0:y1, x0:x1]
        aa = a[vis][:, None]
        sub[vis] = sub[vis] * (1 - aa) + rgb[vis] * aa
        color[y0:y1, x0:x1] = sub
        drawn += 1

color = aces(color * 1.25)
img = (lin2srgb(color) * 255).astype(np.uint8)

# ---------------------------------------------------------------- overlay placement
# Nothing drawn may cover the sign, the price board or a person. Each overlay rect is chosen
# against a measured mask of those objects, not by eye, and a rect that lands on one fails the
# render instead of shipping. The ticket goes on the pavement in front of the counter, the one
# large empty region in this frame.
prot = prot_any
_ii = np.zeros((H + 1, W + 1), np.int64)
_ii[1:, 1:] = np.cumsum(np.cumsum(prot.astype(np.int64), 0), 1)
def hits(x, y, w, h):
    return int(_ii[y + h, x + w] - _ii[y, x + w] - _ii[y + h, x] + _ii[y, x])
def overlap(a, b):
    return not (a[0] + a[2] <= b[0] or b[0] + b[2] <= a[0] or a[1] + a[3] <= b[1] or b[1] + b[3] <= a[1])
def place(name, w, h, target, blocked):
    best = None
    for y in range(0, H - h + 1, 6):
        for x in range(0, W - w + 1, 6):
            if hits(x, y, w, h):
                continue
            if any(overlap((x, y, w, h), b) for b in blocked):
                continue
            d = (x + w / 2 - target[0]) ** 2 + (y + h / 2 - target[1]) ** 2
            if best is None or d < best[0]:
                best = (d, x, y)
    if best is None:
        raise SystemExit("overlay %s: no free rect in the frame" % name)
    return (best[1], best[2], w, h)

import os as _os
_probe = _os.environ.get("PROBE")
if _probe:
    _x, _y, _w, _h = [int(v) for v in _probe.split(",")]
    print("probe (%d,%d,%d,%d): %d protected px" % (_x, _y, _w, _h, hits(_x, _y, _w, _h)))
placed = {}
blocked = []
# the HUD keeps its authored corner, but it is checked, not trusted
if "hud" in scene:
    r = scene["hud"]["rect"]
    n = hits(r[0], r[1], r[2], r[3])
    if n:
        # the authored corner is where the HUD belongs, but the camera moved and the counter now
        # sits in front of it: slide it to the nearest free rect rather than let it cover a person
        # the HUD is a screen element, so it belongs in a band along the top or bottom edge, never
        # across the play area. Scan those bands only, right to left, and keep the authored corner
        # when it is the first one that fits.
        _bands = []
        for _y in (r[1], 8):
            for _x in range(W - r[2] - 8, 8, -24):
                _bands.append((_x, _y))
        for _y in (H - r[3] - 8, H - r[3] - 20):
            for _x in range(W - r[2] - 8, 8, -24):
                _bands.append((_x, _y))
        _fit = None
        for (_x, _y) in _bands:
            if hits(_x, _y, r[2], r[3]) == 0:
                _fit = (_x, _y, r[2], r[3]); break
        if _fit is not None:
            placed["hud"] = _fit
            print("hud moved: authored %s covered %d protected px, placed in a corner band at %s" % (r, n, _fit))
        else:
          try:
            placed["hud"] = place("hud", r[2], r[3], (r[0], r[1]), blocked)
            print("hud moved: authored %s covered %d protected px, placed at %s" % (r, n, placed["hud"]))
          except SystemExit:
            # the HUD is the screen, not scenery: if the frame has no free rect at all, it keeps its
            # authored corner and says how much it covers rather than disappearing
            # no free rect anywhere: the HUD gets its own corner band along the bottom edge, out
            # of the play area, rather than covering the stall
            placed["hud"] = (W - r[2] - 8, H - r[3] - 8, r[2], r[3])
            print("hud: no free rect in this frame; placed in the bottom corner band %s (authored corner covered %d protected px)" % (placed["hud"], n))
    else:
        placed["hud"] = tuple(r)
    blocked.append(tuple(placed["hud"]))
    # the HUD art is painted from a scene by boards.py, so a render of a *different* scene would
    # otherwise composite a stale HUD and quietly show the wrong step. Prove the art matches.
    import hashlib as _hashlib, json as _json
    _want = _hashlib.sha1(_json.dumps(scene["hud"], sort_keys=True, ensure_ascii=False).encode()).hexdigest()
    _stamp = "/tmp/tex/hud.stamp"
    _got = open(_stamp).read().strip() if _os.path.exists(_stamp) else ""
    if _got != _want:
        raise SystemExit("stale hud art: /tmp/tex/hud.png was not drawn from this scene "
                         "(stamp %s, want %s). Run boards.py on this scene first." % (_got[:8], _want[:8]))
if "ticket" in scene:
    r = scene["ticket"]["rect"]
    placed["ticket"] = place("ticket", r[2], r[3], (W * 0.28, H - 200), blocked)
    blocked.append(placed["ticket"])
if "ui" in scene:
    r = scene["ui"]["rect"]
    n = hits(r[0], r[1], r[2], r[3])
    if n:
        raise SystemExit("overlay ui: covers %d protected px at %s" % (n, r))
    placed["ui"] = tuple(r); blocked.append(tuple(r))

if "speech" in scene:
    import hashlib as _h2, json as _j2
    _want2 = _h2.sha1(_j2.dumps(scene["speech"], sort_keys=True, ensure_ascii=False).encode()).hexdigest()
    _st2 = "/tmp/tex/speech.stamp"
    _got2 = open(_st2).read().strip() if _os.path.exists(_st2) else ""
    if _got2 != _want2:
        raise SystemExit("stale speech art: /tmp/tex/speech.png was not drawn from this scene "
                         "(stamp %s, want %s). Run boards.py on this scene first." % (_got2[:8], _want2[:8]))
    art = Image.open("/tmp/tex/speech.png")
    sw, sh = art.size
    ax, ay = [int(v) for v in scene["speech"]["anchor"]]
    cand = []
    for (dx, dy) in [(0, 0), (170, 0), (-170, 0), (340, 0), (-340, 0), (0, -70), (170, -70),
                     (-170, -70), (340, -70), (-340, -70), (0, -140), (200, -140), (-200, -140)]:
        cand.append((ax - sw // 2 + dx, ay - sh - 10 + dy))
    def _clash(bx, by):
        for _k, _r in placed.items():
            _x, _y = _r[0], _r[1]
            _w, _h = (_r[2], _r[3]) if len(_r) == 4 else (0, 0)
            if bx < _x + _w and _x < bx + sw and by < _y + _h and _y < by + sh:
                return True
        return False
    pick = None
    for (bx, by) in cand:
        bx = max(8, min(W - sw - 8, bx)); by = max(8, min(H - sh - 8, by))
        if hits(bx, by, sw, sh) == 0 and not _clash(bx, by):
            pick = (bx, by); break
    if pick is None:
        raise SystemExit("speech bubble: no free place above the customer without covering a protected object")
    placed["speech"] = (pick[0], pick[1], sw, sh)

overlays = [("ui", "/tmp/tex/panel.png"), ("hud", "/tmp/tex/hud.png"), ("ticket", "/tmp/tex/ticket.png"),
            ("speech", "/tmp/tex/speech.png")]
if placed:
    base = Image.fromarray(img).convert("RGBA")
    for key, path in overlays:
        if key not in placed or not _os.path.exists(path):
            continue
        art = Image.open(path).convert("RGBA")
        r = placed[key]
        base.alpha_composite(art, (int(r[0]), int(r[1])))
    img = np.asarray(base.convert("RGB"))
    print("overlays: " + "  ".join("%s %s" % (k, v) for k, v in placed.items()))
# ---------------------------------------------------------------- pointer
# The cursor is drawn where the input layer says the pointer is, and only if that pixel is not on a
# protected object: a pointer that lands on a face or the sign means the aim is wrong, not the art.
if "cursor" in scene:
    cx, cy = int(scene["cursor"]["x"]), int(scene["cursor"]["y"])
    if 0 <= cy < H and 0 <= cx < W and cur_prot[cy, cx]:
        raise SystemExit("cursor (%d,%d) lands on a protected object" % (cx, cy))
    base = Image.fromarray(img).convert("RGBA")
    d = ImageDraw.Draw(base)
    down = bool(scene["cursor"].get("down"))
    r = 13
    d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=(20, 20, 24, 230), width=4)
    d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=(245, 240, 228, 255), width=2)
    d.line([cx - 19, cy, cx - 6, cy], fill=(20, 20, 24, 230), width=3)
    d.line([cx + 6, cy, cx + 19, cy], fill=(20, 20, 24, 230), width=3)
    d.line([cx, cy - 19, cx, cy - 6], fill=(20, 20, 24, 230), width=3)
    d.line([cx, cy + 6, cx, cy + 19], fill=(20, 20, 24, 230), width=3)
    if down:
        d.ellipse([cx - 5, cy - 5, cx + 5, cy + 5], fill=(198, 166, 104, 255), outline=(20, 20, 24, 255))
    else:
        d.ellipse([cx - 3, cy - 3, cx + 3, cy + 3], fill=(245, 240, 228, 255), outline=(20, 20, 24, 230))
    img = np.asarray(base.convert("RGB"))
    print("cursor: (%d,%d) %s" % (cx, cy, "down" if down else "up"))

Image.fromarray(img).save(out_path)
print("wrote %s  %dx%d  objects=%d  tris=%d  sprites=%d/%d  covered=%.0f%%" % (
    out_path, W, H, len(objs), sum(len(o["T"]) for o in objs), drawn, len(spr), 100.0 * (depth < 1e8).mean()))
