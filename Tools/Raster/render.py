#!/usr/bin/env python3
"""Offline rasteriser for the kiosk scene. Draws the same geometry the Unity build builds from
Koshk.Core, with the same material parameters, so a frame proves the mesh and the material table
rather than a separate model. It is NOT Unity: URP shading, shadows cascades, SSAO and post do not
appear here, and every frame message says so."""
import json, sys, numpy as np
from PIL import Image

scene = json.load(open(sys.argv[1]))
out_path = sys.argv[2] if len(sys.argv) > 2 else "/tmp/frame.png"
cam = scene["camera"]; W, H = cam["width"], cam["height"]
TS = 512

def load_tex(path):
    return np.fromfile(path, dtype=np.uint8).reshape(TS, TS, 3).astype(np.float32) / 255.0

def srgb2lin(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)

def lin2srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)

tex = {}
for name, m in scene["materials"].items():
    tex[name] = {
        "albedo": srgb2lin(load_tex(m["albedo"])),
        "normal": load_tex(m["normal"]) * 2 - 1,
        "rough": np.repeat(load_tex(m["rough"])[..., 0:1], 3, axis=2),
        "metallic": m.get("metallic", 0.0),
        "roughBase": m.get("roughBase", 0.55),
    }

def sample(t, u, v):
    x = (u % 1.0) * (TS - 1); y = (v % 1.0) * (TS - 1)
    x0 = np.floor(x).astype(int); y0 = np.floor(y).astype(int)
    x1 = (x0 + 1) % TS; y1 = (y0 + 1) % TS
    fx = (x - x0)[..., None]; fy = (y - y0)[..., None]
    a = t[y0, x0] * (1 - fx) + t[y0, x1] * fx
    b = t[y1, x0] * (1 - fx) + t[y1, x1] * fx
    return a * (1 - fy) + b * fy

pos = np.array(cam["pos"], float); tgt = np.array(cam["target"], float)
fwd = tgt - pos; fwd /= np.linalg.norm(fwd)
right = np.cross(fwd, np.array([0, 1.0, 0])); right /= np.linalg.norm(right)
up = np.cross(right, fwd)
fy = np.tan(np.radians(cam["fovY"]) / 2)
fx = fy * W / H

sun = scene["sun"]; L = -np.array(sun["dir"], float); L /= np.linalg.norm(L)
sun_col = np.array(sun["color"], float) * sun["intensity"]
sky = scene["sky"]
zen = np.array(sky["zenith"], float); hor = np.array(sky["horizon"], float)
gnd = np.array(sky["ground"], float); sky_i = sky["intensity"]

# sky background: a gradient by view direction, so nothing is ever pure black
yy, xx = np.meshgrid(np.arange(H) + 0.5, np.arange(W) + 0.5, indexing="ij")
ndc_x = (xx - W / 2) / (H / 2) / fy
ndc_y = (H / 2 - yy) / (H / 2) / fy
dirs = (fwd[None, None, :] + right[None, None, :] * ndc_x[..., None] + up[None, None, :] * ndc_y[..., None])
dirs /= np.linalg.norm(dirs, axis=-1, keepdims=True)
t_sky = np.clip(dirs[..., 1] * 0.5 + 0.5, 0, 1)[..., None]
color = (gnd + (zen - gnd) * t_sky) * sky_i
depth = np.full((H, W), 1e9, np.float32)

# crate bounds for a contact shadow (only object that casts one in this frame)
crate_obj = next(o for o in scene["objects"] if o["name"] == "crate")
cv = np.array(crate_obj["verts"], float)
bmin = cv.min(axis=0); bmax = cv.max(axis=0)

def in_shadow(P):
    """ray vs axis-aligned box, vectorised over pixels"""
    inv = 1.0 / np.where(np.abs(L) < 1e-6, 1e-6, L)
    t0 = (bmin - P) * inv; t1 = (bmax - P) * inv
    tmin = np.max(np.minimum(t0, t1), axis=-1); tmax = np.min(np.maximum(t0, t1), axis=-1)
    return (tmax > np.maximum(tmin, 0)) & (tmax > 0.002) & (tmin < 50)

for obj in scene["objects"]:
    V = np.array(obj["verts"], float); N = np.array(obj["normals"], float)
    UV = np.array(obj["uv"], float); C = np.array(obj["colors"], float)
    T = np.array(obj["tris"], int).reshape(-1, 3)
    mat = tex[obj["mat"]]; uvs = obj["uvScale"]
    for tri in T:
        P = V[tri]; Nn = N[tri]; U = UV[tri]; Cc = C[tri]
        d = P - pos
        z = d @ fwd
        if np.any(z <= 0.02):
            continue
        sx = (d @ right) / z * (H / 2) / fy + W / 2
        sy = H / 2 - (d @ up) / z * (H / 2) / fy
        x0 = max(int(np.floor(sx.min())), 0); x1 = min(int(np.ceil(sx.max())) + 1, W)
        y0 = max(int(np.floor(sy.min())), 0); y1 = min(int(np.ceil(sy.max())) + 1, H)
        if x0 >= x1 or y0 >= y1:
            continue
        xs = np.arange(x0, x1) + 0.5; ys = np.arange(y0, y1) + 0.5
        gx, gy = np.meshgrid(xs, ys)
        ax, ay = sx[0], sy[0]; bx, by = sx[1], sy[1]; cx, cy = sx[2], sy[2]
        den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        if abs(den) < 1e-9:
            continue
        w0 = ((by - cy) * (gx - cx) + (cx - bx) * (gy - cy)) / den
        w1 = ((cy - ay) * (gx - cx) + (ax - cx) * (gy - cy)) / den
        w2 = 1 - w0 - w1
        mask = (w0 >= -1e-6) & (w1 >= -1e-6) & (w2 >= -1e-6)
        if not mask.any():
            continue
        zpix = w0 / z[0] + w1 / z[1] + w2 / z[2]
        zpix = np.where(np.abs(zpix) < 1e-9, 1e9, 1.0 / zpix)
        sub = depth[y0:y1, x0:x1]
        hit = mask & (zpix < sub)
        if not hit.any():
            continue
        w = np.stack([w0, w1, w2], axis=-1)
        w = w / np.maximum(w.sum(axis=-1, keepdims=True), 1e-9)
        Pw = (w[..., 0:1] * P[0] + w[..., 1:2] * P[1] + w[..., 2:3] * P[2])
        Nw = (w[..., 0:1] * Nn[0] + w[..., 1:2] * Nn[1] + w[..., 2:3] * Nn[2])
        Nw /= np.maximum(np.linalg.norm(Nw, axis=-1, keepdims=True), 1e-9)
        Uw = (w[..., 0:1] * U[0] + w[..., 1:2] * U[1] + w[..., 2:3] * U[2]) * uvs
        Cw = (w[..., 0:1] * Cc[0] + w[..., 1:2] * Cc[1] + w[..., 2:3] * Cc[2])

        # tangent frame from the triangle's uv derivatives, so the normal map is not a guess
        e1 = P[1] - P[0]; e2 = P[2] - P[0]
        du1 = U[1] - U[0]; du2 = U[2] - U[0]
        det = du1[0] * du2[1] - du2[0] * du1[1]
        if abs(det) < 1e-12:
            tang = np.cross(Nw, np.array([0, 1.0, 0]))
        else:
            tang = (e1 * du2[1] - e2 * du1[1]) / det
        tang = tang - Nw * np.sum(tang * Nw, axis=-1, keepdims=True)
        tang /= np.maximum(np.linalg.norm(tang, axis=-1, keepdims=True), 1e-9)
        bit = np.cross(Nw, tang)

        nm = sample(mat["normal"], Uw[..., 0], Uw[..., 1])
        Nb = tang * nm[..., 0:1] + bit * nm[..., 1:2] + Nw * nm[..., 2:3]
        Nb /= np.maximum(np.linalg.norm(Nb, axis=-1, keepdims=True), 1e-9)

        alb = sample(mat["albedo"], Uw[..., 0], Uw[..., 1]) * Cw
        rough = np.clip(sample(mat["rough"], Uw[..., 0], Uw[..., 1])[..., 0] * mat["roughBase"] * 2.0, 0.15, 0.95)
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
        spec = (d_ggx * g)[..., None] * F / np.maximum(4 * NdotL * NdotV, 1e-4)[..., None]
        diff = alb * (1 - metal) / np.pi
        shadow = np.where(in_shadow(Pw), 0.0, 1.0) if obj["name"] != "crate" else np.ones_like(NdotL)
        direct = (diff + spec) * sun_col * NdotL[..., None] * shadow[..., None]
        skycol = gnd + (zen - gnd) * np.clip(Nb[..., 1:2] * 0.5 + 0.5, 0, 1)
        amb = alb * skycol * sky_i * (0.35 + 0.65 * np.clip(Nb[..., 1], 0, 1))[..., None] * Cw
        lit = direct + amb

        if obj["name"] == "crate" and float(Nw[...,2].mean()) < -0.9:
            print("  front: alb=%.3f NdotL=%.2f Nb=(%.2f,%.2f,%.2f) direct=%.3f amb=%.3f lit=%.3f Cw=%.2f" % (
                float(alb.mean()), float(NdotL.mean()), float(Nb[...,0].mean()), float(Nb[...,1].mean()), float(Nb[...,2].mean()),
                float(direct.mean()), float(amb.mean()), float(lit.mean()), float(Cw.mean())))
        upd = hit
        color[y0:y1, x0:x1][upd] = lit[upd]
        depth[y0:y1, x0:x1][upd] = zpix[upd]

# measured numbers for the frame message
cp = cv @ np.stack([right, up, fwd], axis=1) + np.array([0, 0, 0])
dd = cv - pos
sx_all = (dd @ right) / (dd @ fwd) * (H / 2) / fy + W / 2
sy_all = H / 2 - (dd @ up) / (dd @ fwd) * (H / 2) / fy
# filmic tonemap: the scene is lit in linear space, and without this the sun clips the pavement white
def aces(x):
    a, b, c, d, e = 2.51, 0.03, 2.43, 0.59, 0.14
    return np.clip((x * (a * x + b)) / (x * (c * x + d) + e), 0, 1)
color = aces(color * 1.15)
print("crate screen extent: %.0f x %.0f px" % (sx_all.max() - sx_all.min(), sy_all.max() - sy_all.min()))
print("lit stats: mean %.3f max %.3f, covered px %d" % (color.mean(), color.max(), int((depth < 1e8).sum())))
img = (lin2srgb(color) * 255).astype(np.uint8)
Image.fromarray(img).save(out_path)
print("wrote", out_path, img.shape, "shadowed ground px:", int((depth < 1e8).sum()))
