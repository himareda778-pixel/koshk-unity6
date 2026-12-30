# Textures

Board artwork and its derived normal/rough maps are committed here so a frame is reproducible from the commit.

- `sign.png` 512x128, `menu.png` 512x384: painted in Tools/Raster/textures.py logic (Pillow, Noto Sans Arabic Bold, shaped with direction=rtl).
- `*_normal.raw`, `*_rough.raw`: 512-wide float-less 8-bit raw, derived from the colour map.
- Surface textures (WoodFloor051, Wood066, Concrete034, Metal032) are ambientCG 1K-JPG sets, fetched with
  `https://ambientcg.com/get?file=<ID>_1K-JPG.zip` and converted to raw 512x512; they are not committed.
