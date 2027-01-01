#!/usr/bin/env python3
"""Fail loudly if the project would not open clean in Unity.

Checks, in order:
  1. every file and folder under Assets/ has a .meta, and no .meta is orphaned
  2. every GUID is 32 lowercase hex and unique
  3. every GUID referenced from an asset file resolves to a .meta in the tree
  4. Packages/manifest.json pins every dependency to an exact x.y.z version,
     with no file:, git, http or "latest" references
  5. ProjectSettings/ProjectVersion.txt is at or below the target editor
  6. the render pipeline is assigned by Assets/Editor/KioskProjectSetup.cs,
     and the input handling is set explicitly in the same place
  7. nothing Unity would import badly sits under Assets/ (raw binaries, junk)

Run from the project root: python3 Tools/Package/check.py
"""
import json, pathlib, re, sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
ASSETS = ROOT / "Assets"
TARGET_EDITOR = (6000, 7, 1)
GUID_RE = re.compile(r"^[0-9a-f]{32}$")
REF_RE = re.compile(r"guid:\s*([0-9a-f]{32})")

fails, warns, notes = [], [], []
def fail(m): fails.append(m)
def warn(m): warns.append(m)
def note(m): notes.append(m)

# 1 + 2: metas and guids
guids = {}
for path in sorted(ASSETS.rglob("*")):
    if path.name.endswith(".meta"):
        continue
    meta = path.with_name(path.name + ".meta")
    if not meta.exists():
        fail(f"missing .meta: {path.relative_to(ROOT).as_posix()}")
        continue
    text = meta.read_text(errors="replace")
    m = re.search(r"^guid:\s*(\S+)\s*$", text, re.M)
    if not m:
        fail(f"no guid in {meta.relative_to(ROOT).as_posix()}")
        continue
    g = m.group(1)
    if not GUID_RE.match(g):
        fail(f"guid not 32 lowercase hex in {meta.relative_to(ROOT).as_posix()}: {g}")
    if g in guids:
        fail(f"duplicate guid {g}: {guids[g]} and {path.relative_to(ROOT).as_posix()}")
    guids[g] = path.relative_to(ROOT).as_posix()

for meta in sorted(ASSETS.rglob("*.meta")):
    target = meta.with_name(meta.name[:-5])
    if not target.exists():
        fail(f"orphaned .meta: {meta.relative_to(ROOT).as_posix()}")

# 3: reference integrity
# Three kinds of guid are not in Assets and never will be: Unity's own built-in resources (the
# default skybox and spot cookie, both all-zero guids with a marker digit), and the URP package's
# scripts that a camera and a light carry (UniversalAdditionalCameraData and AdditionalLightData).
# Those come from the editor and the package, so a repo that references them is correct; a guid
# that is in neither the repo nor this list is a dangling reference and still fails.
BUILTIN_GUIDS = {
    "0000000000000000f000000000000000",   # Unity default resources: skybox material
    "0000000000000000e000000000000000",   # Unity default resources: spot cookie
    "a79441f348de89743a2939f4d699eac1",   # URP UniversalAdditionalCameraData
    "474bcb49853aa07438625e644c072ee6",   # URP UniversalAdditionalLightData
}
refs = 0
for path in sorted(ASSETS.rglob("*")):
    if path.suffix.lower() not in (".asset", ".unity", ".prefab", ".mat", ".controller", ".mask"):
        continue
    for g in REF_RE.findall(path.read_text(errors="replace")):
        refs += 1
        if g not in guids and g not in BUILTIN_GUIDS:
            fail(f"{path.relative_to(ROOT).as_posix()} references unknown guid {g}")

# 4: manifest
man = ROOT / "Packages/manifest.json"
if not man.exists():
    fail("Packages/manifest.json missing")
else:
    deps = json.loads(man.read_text())["dependencies"]
    for name, ver in deps.items():
        if not re.match(r"^\d+\.\d+\.\d+$", ver):
            fail(f"{name} is not pinned to an exact version: {ver}")
        if any(x in ver for x in ("file:", "git", "http", "latest")):
            fail(f"{name} has a non-registry reference: {ver}")
    for req in ("com.unity.render-pipelines.universal", "com.unity.render-pipelines.core",
                "com.unity.shadergraph", "com.unity.ugui"):
        if req not in deps:
            fail(f"{req} not pinned in manifest.json")
    urp = deps.get("com.unity.render-pipelines.universal", "")
    if urp and not urp.startswith("17."):
        fail(f"URP {urp} does not belong to the Unity 6 line (17.x)")
    # the graphics packages ship in lockstep; a mismatched minor is a resolve error
    for sib in ("com.unity.render-pipelines.core", "com.unity.shadergraph"):
        if deps.get(sib) != urp:
            fail(f"{sib} {deps.get(sib)} does not match URP {urp}")
    note(f"manifest: {len(deps)} dependencies, URP {urp}")

# 5: editor version
pv = ROOT / "ProjectSettings/ProjectVersion.txt"
if not pv.exists():
    fail("ProjectSettings/ProjectVersion.txt missing")
else:
    m = re.search(r"m_EditorVersion:\s*(\d+)\.(\d+)\.(\d+)([abfp])(\d+)", pv.read_text())
    if not m:
        fail("ProjectVersion.txt has no parseable m_EditorVersion")
    else:
        v = tuple(int(m.group(i)) for i in (1, 2, 3))
        if v > TARGET_EDITOR:
            fail(f"project editor {v} is above the target {TARGET_EDITOR}")
        note(f"editor version {'.'.join(map(str, v))}{m.group(4)}{m.group(5)}")

# 6: pipeline assignment + input handling live in the editor bootstrap
boot = ASSETS / "Editor/KioskProjectSetup.cs"
if not boot.exists():
    fail("Assets/Editor/KioskProjectSetup.cs missing: nothing assigns the pipeline on open")
else:
    src = boot.read_text()
    for needle, why in (
        ("UniversalRenderPipelineAsset.Create", "URP asset is not created with the package API"),
        ("GraphicsSettings.defaultRenderPipeline", "pipeline is never assigned in Graphics settings"),
        ("QualitySettings.renderPipeline", "pipeline is never assigned on quality levels"),
        ("activeInputHandler", "input handling is never set explicitly"),
    ):
        if needle not in src:
            fail(f"KioskProjectSetup.cs: {why}")
    note("pipeline + input handling assigned by KioskProjectSetup.cs on first open")

# 7: nothing Unity imports badly
BAD = {".raw", ".bin", ".exe", ".dll", ".so", ".zip", ".blend1", ".pyc"}
for path in sorted(ASSETS.rglob("*")):
    if path.is_dir():
        continue
    if path.suffix.lower() in BAD:
        fail(f"non-Unity binary under Assets/: {path.relative_to(ROOT).as_posix()}")
    if path.name.startswith(".") or path.name.endswith("~"):
        fail(f"Unity ignores this file but it should not ship: {path.relative_to(ROOT).as_posix()}")
    if path.suffix.lower() == ".png":
        head = path.read_bytes()[:8]
        if head != b"\x89PNG\r\n\x1a\n":
            fail(f"not a real PNG: {path.relative_to(ROOT).as_posix()}")

print(f"assets: {len(guids)} objects, {refs} guid references checked")
for n in notes: print("  ok   " + n)
for w in warns: print("  warn " + w)
for f in fails: print("  FAIL " + f)
print(("PASS" if not fails else f"FAILED: {len(fails)} problem(s)"))
sys.exit(0 if not fails else 1)
