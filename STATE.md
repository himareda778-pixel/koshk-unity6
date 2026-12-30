# Build state

## Packaging (this is what a first open depends on)

`Tools/Package/generate.py` produces and `Tools/Package/check.py` enforces:

- `Packages/manifest.json`: 36 dependencies, every one pinned to an exact x.y.z.
  URP, core and shadergraph at **17.6.0**, the released version for the 6000.7 line
  (17.7.0 is documented but its changelog is still [Unreleased], so pinning it risks a
  version that is not in the registry). ugui 2.0.0. No file:, git or http references.
- `ProjectSettings/ProjectVersion.txt`: 6000.7.1f1 (d6f3d73be958), equal to the user's editor.
- a `.meta` for every file and folder under Assets/, GUID = md5 of the project-relative path,
  so GUIDs are stable across regeneration.
- `Assets/Editor/KioskProjectSetup.cs`: runs once on first open and, with the URP package's own
  API, creates Assets/Settings/KioskURP.asset + renderer, assigns it in Graphics settings and on
  every quality level, sets Linear colour space and legacy input handling. No hand-written URP
  YAML ships, because a guessed package GUID is exactly what breaks a first open.

`check.py` fails on: a missing or orphaned .meta, a bad or duplicate GUID, a dangling GUID
reference, an unpinned package, graphics packages out of lockstep, an editor version above
target, a missing pipeline/input assignment, or a non-Unity binary under Assets/.
It was verified against four seeded faults (dropped .meta, preview version pin, dangling guid,
.raw under Assets) and caught each one.

## Licence holder

`Tools/Licence/hold.sh <state-dir> -- <command>` runs the licensing command detached in its own
session, copies its output to hold.log, writes the live sign-in URL to url.txt, and restarts it
if it dies before a `done` marker, clearing the stale URL first. `status.sh` reports supervisor,
child, attempt and URL. `save-licence.sh` / `restore-licence.sh` move the activated .ulf between
the sandbox home and persistent state.

Proven: survives the end of the launching command, survives the runtime reaping background jobs
(heartbeat ran 5.5 min across ~20 separate invocations, ppid 1, own session). Restart-after-death
proven with a stand-in command (attempt 2 issued a new URL, stale one replaced).
Not proven: survival across a sandbox restart (a restart at 22:57 killed the previous background
processes), and survival across an agent turn boundary (the process is running now; checking next turn).

## Visual state

Frame 5 (`/downloads/frame-05.png`, commit ea78975): 100 parts, 19,891 verts, 18,866 tris,
windingErrors 0, price board legible with Western digits, hung clear of the shelves.
Rasteriser-only pixels; geometry measurements come from the same Kiosk.Core code Unity compiles.

## Not started

Unity adapter layer (`Assets/Scripts/Unity/*.cs`), resolution/quality control, meshoptimizer LODs,
FastNoise2 variation, Effekseer, Material Maker-style generated maps, a scene, people, steam.
