# Koshk — build state (updated 2026-12-30 20:26 EET)

## Decision: no Unity licence, so the loop is
1. Geometry, materials and systems are written as **pure C#** in `Assets/Scripts/Core/` with no UnityEngine
   dependency. The Unity build consumes the same code through a thin adapter.
2. `Tools/SelfTest` compiles and runs that core under .NET 8 and prints measured numbers.
3. The same core dumps the scene to JSON; `Tools/Raster/` (numpy) rasterises it to PNG frames.
   A frame therefore proves the mesh the Unity build will produce, not a separate model.
4. The Unity side is compile-checked against the real Unity 6000.7.1f1 assemblies
   (`Tools/compile-check.sh`) but cannot be run: Unity Personal needs an interactive Hub sign-in.

## Toolchain on this box
- Unity 6000.7.1f1 Linux editor archive downloaded (4.17 GB); `Editor/Data/Managed` extracted to
  `/tmp/unity/` (ephemeral). 88 UnityEngine module dlls + UnityEditor modules available.
- .NET 8 SDK at `/tmp/dotnet` (ephemeral). Roslyn at `/tmp/dotnet/sdk/8.0.428/Roslyn/bincore/csc.dll`.
- `/workspace` has a 1 GB budget, so the editor and tarball live in `/tmp` (lost on rebuild; re-fetch is ~30 s).
- Box: 1992 MB RAM, 1 core, no swap, no GPU. No background jobs survive a bash call, so any long job
  must fit inside one call (xz unpacks at 45-56 MB/s).

## Measured so far (from the code that will run in Unity)
| item | result |
| --- | --- |
| lathe bottle (8 profile pts x 24 seg) | 200 verts / 336 tris — matches the notes' prediction |
| rounded box 0.5 m, 10 mm edge, 3 seg | 248 verts / 228 tris |
| loaf sweep (7 rings x 16 seg) | 119 verts / 192 tris |
| pixel budget, 1280 px, 60 deg, 4 m | 3.61 mm/px; 7 mm edge = 1.9 px; 10 mm chamfer = 2.8 px |
| 30 cm loaf on screen at 4 m | 83 px |

## Broken right now (first thing next run)
- `MeshBuilder.RoundedBox` winding: `MaxNormalJumpDegrees` reports 172.7 deg on the crate, i.e. corner
  patches and some faces are wound inward. The crate would render inside-out.
- `MeshBuilder.SmoothNormals` needs a clean rewrite (group per position, then split by angle); the current
  version sums all groups and picks the best by a heuristic.
- Loaf reports 66.1 deg because the sweep's seam column is duplicated at the caps.

## Not decided yet / next
- Rasteriser (numpy) not written yet. No frame sent.
- GDD systems, kiosk layout, materials with real 1K CC0 maps, resolution/quality control: not started.

## 20:31 — diagnosis of the normal failures (do this first next run)
Measured now, after `Normals.FixWinding` + `Normals.Smooth(40 deg)`:
- crate: flipped=160 of 228 tris, windingErrors=14, seamJump=168.7 deg, normalError=169.3 deg
- loaf: windingErrors=0, seamJump=49.3 deg

Two separate faults, both in the pipeline rather than in the maths:
1. `MeshBuilder.RoundedBox` emits inconsistent winding at the source (160 of 228 triangles had to be
   flipped). FixWinding hides it, which is exactly the wrong way round: fix the generator's quad order
   per octant/axis, and keep FixWinding only as a check that returns 0.
2. `Normals.Smooth` cannot produce continuity as written: a vertex shared by faces in two different
   smoothing groups has only one normal, so it must be SPLIT into one vertex per (position, group) pair.
   The current code assigns the group of the vertex's first face to the vertex, which is why the seam jump
   is 168 deg instead of 0. Rewrite `Smooth` to rebuild the mesh with vertices keyed by (position, group),
   carrying uv/colour through, then re-measure.

Acceptance for the next run (all three printed by Tools/SelfTest on every mesh):
- windingErrors = 0 with FixWinding returning 0
- seamJump = 0.00 deg on surfaces meant to read smooth
- chamfer/pixel ratio: edge mm x 0.277 px/mm at 4 m must be >= 2 px (>= 7 mm)

## 22:07 — kiosk geometry exists, frame not presentable yet
Built: `Assets/Scripts/Core/Kiosk.cs` (pavement slabs with joints, kerb, counter, worktop, 5 front boards,
2 side walls, back wall, roof, awning, sign board, fryer + vat, 2 trays, 3 jars, gas cylinder, 2 crates).
25 parts, 10,680 verts, 8,260 tris. Rasteriser now has a real shadow map (1024^2, 5x5 PCF), metre-based UV
tiling driven by a per-material tile size, grout lines on the pavement, and distance haze.

Frame /downloads/frame-02.png shows it and is NOT to be sent. Three faults, in order:
1. Shadow acne: the whole scene sits in its own shadow (bias too small). Fix the bias in `shadow_at`:
   scale it with the light-space texel and the surface slope, and test the crate alone first.
2. Winding: 64 triangles still report winding errors (the pavement fix took it from 3264 to 64). Find
   which part, it is a quad order in Kiosk.cs, and the number must be 0 before any frame is sent.
3. Composition: camera at 4.2 m with a 2.3 m kiosk fills the frame; the roof, awning and sign read as
   separate floating plates from below. Pull back to about 5.5 m, drop the camera to 1.55 m, and check the
   roof/awning/sign as one silhouette from the street.
4. No sign text yet: the board is blank. Arabic comes next (RTLTMPro in Unity, shaped text in the
   rasteriser), and the board must be built at positive scale.

## 22:24 — kiosk frame sent (sha 1885ef9)
29 parts, 10,980 verts, 8,518 tris, windingErrors 0. Arabic sign shaped with raqm into a 512x128 texture;
the mirrored-text fault was the quad's u axis (camera looks along +Z so world +X is on the frame's left),
fixed by flipping u, never by a negative scale. Rasteriser has: 1024 shadow map with 5x5 PCF, point lights,
per-material tile size in metres, per-texture sizes, grout joints, distance haze.

Known faults in the sent frame (fix in this order):
1. Counter overhang shadow lands as a hard band that reads as a painted stripe: soften the PCF radius with
   distance from the contact, and check the bias again.
2. Steel worktop reads too dark: it is metallic 0.8 with a dark tint and no environment reflection, which
   the rasteriser does not have. Either add a cheap sky probe or raise the tint.
3. No ambient occlusion: corners do not darken. Add a screen-space-free AO term from the vertex colour.
4. Walls behind are flat: they are unlit and carry only the normal map. Give the concrete a warmer tint.

## Next: the dependency list from main (in this order, each behind a compile switch)
- meshoptimizer: pure-C# simplifier + LOD chain in the core, report triangles before/after per object.
- FastNoise2: C# noise port for structured variation between copies of a prop.
- Effekseer: C# integration behind a switch, but the native plugin cannot be verified here; say so.
- Material Maker: technique only, generated maps in code, name the equivalent graph per texture.

## 22:27 — frame 3 sent (sha ce08000)
79 parts, 17,833 verts, 16,958 tris, windingErrors 0. Interior stocked (shelves, tins, jars, tea corner,
fryer with vat/basket/handle, three food trays, bread rack, fridge, till, cups, Arabic price board).
Vertex-colour AO baked at generation (Ao.cs, 10 rays, strength 0.58, reach 0.45). Off-axis street camera.

Open faults:
1. Counter front dark bands top and bottom: suspected rounded-edge normal group swallowing part of the flat
   face on a thin panel. Fix by excluding the edge ring from the face's smoothing group (or by building the
   panel as a Face quad with a separate edge strip), then re-measure maxNormalError on that part.
2. Pavement joints read as pale dots: replace the gap with a dark grout strip under the slabs.
3. Still no people, no steam/smoke, no time-of-day system, no resolution/quality control UI, no Unity
   adapter layer written yet (the project is still core + offline renderer only).

## Next in order
1. Unity adapter: Assets/Scripts/Unity/*.cs building GameObjects/Meshes from Koshk.Core, URP materials,
   compile-checked against the real assemblies.
2. Resolution/quality control (his explicit ask) + the cost table per setting.
3. meshoptimizer-style simplifier + LOD chain in the core with before/after triangle counts.
4. FastNoise2-style noise for structured variation between copies.
5. Time-of-day and weather system from the GDD.

## 22:30 — frame 4 sent (sha 06093e8), stopped for the night on main's instruction
Fixes in this pass: counter front is a single quad (one material, one colour, steel trims, kick plate);
kiosk body dark green vs cream interior vs three concrete building tones; price board 0.95x0.70 with three
large lines; fridge with recessed door, frame, handle and glass window; plinths, downpipe and cable on the
street walls; tray rims on all four sides. 98 parts, 19,771 verts, 18,770 tris, 24 materials, windingErrors 0.

Root cause worth remembering: the "chessboard" counter was five boxes whose rounded edges pulled part of
each flat face into the edge's normal group, so every board shaded as a dark band top and bottom. A flat
panel that must read as one surface should be a quad, not a rounded box.

Known rough, in order: counter panel texture too coarse for its size; food portions are bare mounds with no
spoon; pavement joints read as pale dots; no people, no steam, no time-of-day system; no Unity adapter layer
and no resolution/quality control yet.
