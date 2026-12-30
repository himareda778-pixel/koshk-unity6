#!/usr/bin/env python3
"""Generate the Unity project scaffolding that makes a first open clean.

Produces, deterministically from the tree:
  Packages/manifest.json      every dependency pinned to an exact version
  ProjectSettings/ProjectVersion.txt
  a .meta for every file and folder under Assets/ (stable GUID = md5 of the path)
and verifies that Assets/Editor/KioskProjectSetup.cs exists, which is what
assigns the render pipeline and the input handling inside the real editor.

Run from the project root: python3 Tools/Package/generate.py
"""
import hashlib, json, os, pathlib, sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
ASSETS = ROOT / "Assets"

def guid_for(rel: str) -> str:
    return hashlib.md5(("koshk:" + rel).encode()).hexdigest()

FOLDER_META = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:\x20
  assetBundleName:\x20
  assetBundleVariant:\x20
"""

SCRIPT_META = """fileFormatVersion: 2
guid: {guid}
MonoImporter:
  externalObjects: {{}}
  serializedVersion: 2
  defaultReferences: []
  executionOrder: 0
  icon: {{instanceID: 0}}
  userData:\x20
  assetBundleName:\x20
  assetBundleVariant:\x20
"""

TEXT_META = """fileFormatVersion: 2
guid: {guid}
TextScriptImporter:
  externalObjects: {{}}
  userData:\x20
  assetBundleName:\x20
  assetBundleVariant:\x20
"""

TEXTURE_META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 1
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
  isReadable: 0
  streamingMipmaps: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 0
    wrapV: 0
    wrapW: 0
  nPOTScale: 1
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 0
  spriteTessellationDetail: -1
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  applyGammaDecoding: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
  spritePackingTag:\x20
  pSDRemoveMatte: 0
  userData:\x20
  assetBundleName:\x20
  assetBundleVariant:\x20
"""

def meta_text(rel: str, path: pathlib.Path) -> str:
    guid = guid_for(rel)
    if path.is_dir():
        return FOLDER_META.format(guid=guid)
    if path.suffix == ".cs":
        return SCRIPT_META.format(guid=guid)
    if path.suffix.lower() in (".png", ".jpg", ".tga", ".psd", ".exr"):
        return TEXTURE_META.format(guid=guid)
    return TEXT_META.format(guid=guid)

def write_meta_tree() -> int:
    n = 0
    for path in sorted(ASSETS.rglob("*")):
        rel = path.relative_to(ROOT).as_posix()
        if path.name.endswith(".meta"):
            continue
        meta = path.with_name(path.name + ".meta")
        text = meta_text(rel, path)
        if not meta.exists() or meta.read_text() != text:
            meta.write_text(text)
            n += 1
    return n

def write_manifest() -> None:
    pinned = {}
    for line in (ROOT / "Tools/Package/pinned.txt").read_text().split("\n"):
        line = line.strip()
        if line:
            name, ver = line.split()
            pinned[name] = ver
    for line in (ROOT / "Tools/Package/modules.txt").read_text().split("\n"):
        line = line.strip()
        if line:
            pinned[line] = "1.0.0"
    deps = {k: pinned[k] for k in sorted(pinned)}
    out = {"dependencies": deps}
    pkg = ROOT / "Packages"
    pkg.mkdir(exist_ok=True)
    (pkg / "manifest.json").write_text(json.dumps(out, indent=2) + "\n")

def write_version() -> None:
    ps = ROOT / "ProjectSettings"
    ps.mkdir(exist_ok=True)
    (ps / "ProjectVersion.txt").write_text(
        "m_EditorVersion: 6000.7.1f1\nm_EditorVersionWithRevision: 6000.7.1f1 (d6f3d73be958)\n"
    )

def main() -> int:
    if not (ASSETS / "Editor" / "KioskProjectSetup.cs").exists():
        print("FAIL: Assets/Editor/KioskProjectSetup.cs is missing; nothing would assign URP on open")
        return 1
    write_manifest()
    write_version()
    n = write_meta_tree()
    print(f"manifest: {len(json.loads((ROOT/'Packages/manifest.json').read_text())['dependencies'])} pinned dependencies")
    print(f"project version: 6000.7.1f1")
    print(f"metas: {n} written or refreshed")
    return 0

if __name__ == "__main__":
    sys.exit(main())
