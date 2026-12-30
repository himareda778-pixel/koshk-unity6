# Opening this project

1. Open the folder in Unity **6000.7.1f1** (Unity Hub, "Add project from disk").
2. Let the package manager finish; URP 17.7.0 and its dependencies download once.
3. On the first open an editor script (`Assets/Editor/KioskProjectSetup.cs`) runs once and:
   - creates `Assets/Settings/KioskURP.asset` and `KioskURP-Renderer.asset` with the URP package's own API,
   - assigns that asset in Graphics settings and on every quality level,
   - sets colour space to Linear and input handling to the Input Manager (legacy).
   It logs `[koshk] project set up` when it has done its work.

There is no hand-written URP `.asset` in the repo on purpose. Those files are YAML full of
package script GUIDs, and a GUID guessed wrong is exactly what makes a project fail to open.
The asset is built by the real editor, so it cannot be wrong.

## Checks

```
python3 Tools/Package/generate.py   # regenerate manifest, ProjectVersion.txt and every .meta
python3 Tools/Package/check.py      # fail if any asset or folder lacks a .meta, a GUID dangles,
                                    # a package is unpinned, the editor version is above target,
                                    # or the pipeline/input handling is not assigned on open
```

`check.py` exits non-zero on any problem, so it can gate a commit.

## Layout

- `Assets/Scripts/Core/` the stall itself: geometry, welding, normals, AO. Engine-agnostic C#,
  also compiled and drawn by `Tools/Raster/render.py` for the reference frames.
- `Assets/Textures/` board artwork and derived maps, committed so a frame is reproducible.
- `Tools/SelfTest/` measurement harness (winding, seams, normal error, edge length).
- `Tools/Package/` the packaging generator and checker above.
