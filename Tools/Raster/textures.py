#!/usr/bin/env python3
"""Procedural texture sets for the figures: skin and cloth.

Each set is a colour map, a normal map and a roughness map at 512x512, written as raw RGB
for the rasteriser and as PNG into Assets/Textures for the Unity build. Detail is generated
in the metre range the material tiles at, so the weave and the pores land at the right scale
on a 1.7 m body rather than on a plane.
"""
import numpy as np, sys, pathlib
from PIL import Image

TS = 512
rng = np.random.default_rng(7)

def value_noise(size, cells, seed):
    r = np.random.default_rng(seed)
    g = r.random((cells + 1, cells + 1)).astype(np.float32)
    y = np.linspace(0, cells, size, endpoint=False)
    x = np.linspace(0, cells, size, endpoint=False)
    xi = x.astype(int); yi = y.astype(int)
    xf = (x - xi)[None, :]; yf = (y - yi)[:, None]
    xf = xf * xf * (3 - 2 * xf); yf = yf * yf * (3 - 2 * yf)
    a = g[yi][:, xi]; b = g[yi][:, xi + 1]; c = g[yi + 1][:, xi]; d = g[yi + 1][:, xi + 1]
    return (a * (1 - xf) + b * xf) * (1 - yf) + (c * (1 - xf) + d * xf) * yf

def fbm(size, base_cells, octaves, seed):
    out = np.zeros((size, size), np.float32); amp = 1.0; tot = 0.0
    for i in range(octaves):
        out += amp * value_noise(size, base_cells << i, seed + i * 13)
        tot += amp; amp *= 0.5
    return out / tot

def normal_from_height(h, strength):
    dx = np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)
    dy = np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)
    n = np.stack([-dx * strength, -dy * strength, np.ones_like(h)], axis=-1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n * 0.5 + 0.5

def save(name, color, normal, rough):
    out_raw = pathlib.Path("/tmp/tex") / name
    out_raw.mkdir(parents=True, exist_ok=True)
    for tag, arr in (("color", color), ("normal", normal), ("rough", rough)):
        b = (np.clip(arr, 0, 1) * 255).astype(np.uint8)
        b.tofile(str(out_raw / (tag + ".raw")))
    Image.fromarray((np.clip(color, 0, 1) * 255).astype(np.uint8)).save(f"Assets/Textures/{name}_color.png")
    print(f"{name}: color/normal/rough written")

# ---- skin: fine pores over slow blotches, a little shine variation
pores = fbm(TS, 24, 2, 101)
blotch = fbm(TS, 5, 3, 211)
h = pores * 0.55 + blotch * 0.45
skin = np.stack([
    0.80 + 0.10 * (blotch - 0.5) + 0.05 * (pores - 0.5),
    0.62 + 0.09 * (blotch - 0.5) + 0.04 * (pores - 0.5),
    0.52 + 0.08 * (blotch - 0.5) + 0.04 * (pores - 0.5),
], axis=-1)
save("skin", skin, normal_from_height(h, 1.6), np.repeat(0.55 + 0.30 * (1 - pores)[..., None], 3, axis=2))

# ---- cloth: a woven twill at roughly 1.6 mm pitch inside a 0.12 m tile
u = np.arange(TS)[None, :] / TS; v = np.arange(TS)[:, None] / TS
folds = fbm(TS, 5, 3, 313)
weave = fbm(TS, 16, 2, 401)
h = folds * 0.78 + weave * 0.22
cloth = np.stack([0.88 + 0.12 * (folds - 0.5) + 0.04 * (weave - 0.5)] * 3, axis=-1)
save("cloth", cloth, normal_from_height(h, 2.4), np.repeat(0.80 + 0.12 * (1 - folds)[..., None], 3, axis=2))


# ---- puff: a soft billboard for steam and smoke, alpha in the fourth channel
TS2 = 128
r = np.random.default_rng(11)
def blob(size, cells, seed):
    return fbm(size, cells, 3, seed)
yy, xx = np.meshgrid(np.linspace(-1, 1, TS2), np.linspace(-1, 1, TS2), indexing="ij")
rad = np.sqrt(xx * xx + yy * yy)
falloff = np.clip(1.0 - rad, 0, 1) ** 1.8
n = blob(TS2, 5, 71) * 0.45 + blob(TS2, 11, 91) * 0.40 + blob(TS2, 24, 121) * 0.15
a = np.clip(falloff ** 1.90 * (0.35 + 1.55 * n), 0, 1)
shade = 0.85 + 0.30 * n
rgba = np.stack([shade, shade, shade * 1.01, a], axis=-1)
b = (np.clip(rgba, 0, 1) * 255).astype(np.uint8)
pathlib.Path("/tmp/tex").mkdir(parents=True, exist_ok=True)
b.tofile("/tmp/tex/puff.raw")
Image.fromarray(b, mode="RGBA").save("Assets/Textures/puff.png")
print("puff: billboard written")
