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

## Licence holder (closed: the user declined, do not reopen)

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

Frame 8 (commit c9c4e66): 120 parts, 30,555 verts, 38,010 tris, windingErrors 0.
Four posed figures with lofted heads, faces (brow, sockets, nose, mouth, under-lip shadow),
hair as a crown loft plus a nape shell, tapered sleeves with a cuff fold, hands with a thumb.

Open defect: on the back-viewed customer the top of the skull shows a thin light rim where the
hair shell's last rings meet. Front figure is clean. Suspect the shell's top cap disc catching the
sun, or a ring still inside the head. One render to test.

## In the tree but not in a frame yet

- `Assets/Scripts/Core/Steam.cs`: deterministic particle simulation, fryer + grill sources
  (rise, drift, turbulence, tint), sampled at t=3 s into 48 billboards. Effekseer path not wired.
- `/tmp/tex/puff.raw` + `Assets/Textures/puff.png`: the billboard.
- SceneDump emits a `sprites` array; render.py does not composite it yet.


## Overlay placement is a rule now (commit c7c35e9)

`Tools/Raster/render.py` rasterises an object-id buffer beside the depth buffer, masks the
protected objects (`sign`, `signFace`, `priceBoard`, `boardHang*`, `vendor_*`, `custB_*`,
`walkA_*`, `walkB_*`) and places the ticket by scanning for a rect with zero protected pixels,
nearest the pavement in front of the counter. The HUD keeps its authored rect but is checked.
A rect that lands on anything protected makes the render exit non-zero and print the pixel count.
Placed today: hud (800,20,456,120), ticket (552,552,276,150), both 0 protected px.
Do not hand-place an overlay again: extend the protected list or move the target, and let the
scan find the rect. `--nohud` on the scene dump drops both overlays for a detail shot.

## The food (commit 6bd66b5)

Six `fryerItem` spheres sit in the basket and travel with it when it lifts. Their material is
chosen from the loop's judgement in the scene dump, so a frame cannot claim a doneness the
machine did not reach: under 4 s pale (`foodRaw`), 4-7.2 s golden (`foodFried`), Burnt `foodDark`.
Scene dump states: `<out> raw|fry|out` and `--cam=px,py,pz,tx,ty,tz,fov`.
Frame 16 is the raw/golden/burnt strip, cropped from the user's camera at 4x.

## Resolved: the fryer is visible (commit 72a7d29)

`priceBoard` moved from x -0.55 to +0.62 with its hangers (-0.95 -> +0.22, -0.15 -> +1.02).
Counter eye-line camera that now shows the fryer: `--cam=-0.58,1.62,-1.75,-0.58,1.36,0.02,40`.
Frame 17 is the doneness strip at that camera, same framing in all three panels.

Measure doneness by masking to the piece pixels (a fixed box at the basket intersected with the
pixels that change between renders). Unmasked box means are mostly wall and lamp and hide the
difference: that is how a mid-brown `foodDark` passed as "black". Current piece-pixel luma out of
255: raw 225.4, golden 158.9, burnt 89.9 (tint [0.055,0.042,0.036]).

## Old defect (fixed): the fryer could not be seen

The hanging price board blocks the fryer from every front angle, and the kiosk is too shallow to
put a camera behind it. Four camera positions tried: two inside the board, one inside the back
wall, one showing the board instead of the fryer. A player at the counter has the same problem.
Options: move the board to the right-hand side, raise the fryer above the counter line, or give
the kiosk a step-back in depth. Recommended: move the board. Waiting on the parent's word, and
the parent may prefer to go straight to input and leave it.


## Input and the first runtime scripts (commit 7a8c79f, this commit)

`Assets/Scripts/Core/Input.cs`: `PointerCamera` (screen ray, projection), `Picker.Cast` (ray against
each part's real mesh bounds, nearest wins), `Picker.IsFryer`, `Press.At` (only StartFry/StopFry,
only when the ray reached a fryer part and the phase allows; returns a log line either way).
Scene dump: `--input=aim|fry|done`, `--cam=`, cursor goes into the scene JSON.
`render.py` draws the cursor and refuses to draw it on a protected object.

Proven from the counter eye-line camera (-0.58,1.62,-1.75 -> -0.58,1.36,0.02, fov 40):
pointer (640,368) -> fryerVat at 1.66 m -> StartFry ItemPicked->Frying -> StopFry Frying->Fried.
Aiming at the fryer body at 1.16 m instead hits `kick` at 2.09 m and the press is refused: the
counter front is in the way at that height. Aim at the vat rim (1.345 m), not the body.

`Assets/Scripts/Runtime/KioskRuntime.cs` and `KioskPointer.cs` are the first MonoBehaviours:
they build one GameObject per part, own the Loop, tick it, swap the fryer pieces' material from the
loop's judgement, move the basket, and feed real mouse/touch pixels into `Press.At` (y flipped once,
because Unity's screen origin is bottom-left). Both compile against the real 6000.7.1f1 assemblies
(`TARGET=library bash Tools/compile-check.sh /tmp/runtime.dll Assets/Scripts/Core/*.cs
Assets/Scripts/Runtime/*.cs`). NOT run in the editor: no licence, so "compiles" is the proof.


## HUD in the build (this commit)

`Assets/Scripts/Core/Hud.cs` owns the HUD strings (step, clock, money, fry timer) so the offline
dump and the Unity canvas cannot disagree; the dump now delegates to it and produces a
byte-identical scene (`StepLabel` -> `Koshk.Core.Hud.Step`).
`Assets/Scripts/Runtime/KioskHud.cs` builds the same 456x120 panel at runtime, right-aligned at
-24,-20 in a 1280x720 reference resolution, with CanvasScaler scaling. Text component is looked up
by name: `RTLTMPro.RTLTextMeshPro` when the package resolves (correct Arabic shaping and order),
else TMP with a warning. Nothing in it needs the package to compile.
`Assets/Scripts/Runtime/KioskPointerSurface.cs` is the EventSystem adapter: `IPointerDownHandler`
plus a bootstrap that creates the EventSystem, a screen-space canvas (sortingOrder -100, under the
HUD) and a full-screen transparent raycast surface.

Compile check for the runtime scripts (UnityEngine.UI is in the template libcache):
  UI=/tmp/unity/Editor/Data/Resources/PackageManager/ProjectTemplates/libcache/com.unity.template.urp-blank-17.3.2/ScriptAssemblies/UnityEngine.UI.dll
  EXTRA_REFS="$UI" TARGET=library bash Tools/compile-check.sh /tmp/runtime.dll Assets/Scripts/Core/*.cs Assets/Scripts/Runtime/*.cs

Not verified: anything that needs the editor to run. No licence (the user declined), so no live
click has ever driven `Press.At`; the adapter compiles and is the same call path as the frames.

## Next
1. The ticket onto the counter as real geometry on the counter surface, not a screen overlay.
2. The ticket as real geometry on the counter instead of a screen overlay.
3. Re-inspect and send the play pair (frame 15a/15b) re-rendered with the moved board; the files
   in /tmp are regenerated but were not inspected before the run ended.

## Next (older)

1. Composite the sprites in render.py (depth-tested alpha blend, sorted far to near) and put the
   steam in a frame.
2. Resolution/quality control: runtime render-scale and quality-level switch, honest about cost,
   shown on screen in a frame.
3. meshoptimizer LOD chain with before/after triangle counts per object.
4. FastNoise2 structured variation between prop copies.
5. Fix the crown rim.

### frame 9 (commit f4d2835, sha d7d8fcbe8659)

- 120 parts, 30,971 verts, 39,162 tris, windingErrors 0.
- Steam: 72 puffs from 3 sources (fryer 30, grill 26, third 16), plume spans y 1.04-1.82 m,
  sizes 0.11-0.58 m, alpha 0.00-0.38. 61/72 drawn: the rest are behind the counter or the
  vendor, which is the depth test doing its job. Each puff is rotated by its own Spin now, so
  the stack reads as separate wisps instead of one soft glow.
- Hair: the crown is an ellipsoid cap (24x12) instead of a short tapering loft. The loft's top
  cap was a near-flat disc facing the sky, and the sky ambient term lit it to pale cream. The
  ellipsoid shades like the head does. Centre y0+0.84hh, radii 1.02/0.56/1.02 hr, pulled back
  0.06 hr so the front stops at the hairline and the brow stays clear.

### frame 12-13 (commits 951f497, 93b456c)

- Price board moved OUTSIDE the opening: hung from the header under the name sign at z=-0.845,
  face 0.95x0.70 with its top at 1.85 because the sign's underside is at 1.86. Repainted in
  `Tools/Raster/boards.py` as a painted board (paper field, dark type), not a dark screen.
  Rule learned: a textured quad and a backing box within a few cm of each other clip at this
  camera's oblique angle and render as slices of glyphs. Do not put a backing plate behind a
  face quad.
- Decluttered to four figures: vendor inside, one customer at the counter, two in the street.
- Quality control: `Assets/Scripts/Core/Quality.cs` (3 tiers, 3 resolutions, cost in pixels and
  shadow-map area, `ApplyToUnity()`), panel painted in `Tools/Raster/boards.py`, blitted in
  display space after tone mapping in `render.py`. The panel text comes from `Quality.cs`
  through the scene dump's `ui` block, so it cannot drift from the settings.
- Font rule: Noto Sans Arabic has no Latin glyphs and Noto Sans has no Arabic. The panel draws
  Arabic with the Arabic face (direction="rtl") and numbers with the Latin face. The cost line
  is Latin for that reason; TMP in Unity can mix them.
- Numbers at frame 13: 120 parts, 31,115 verts, 39,450 tris, windingErrors 0, 52/72 puffs.

## Next

1. meshoptimizer LODs with before/after counts per object.
2. FastNoise2 variation.
3. The vendor's face at 6.4 m is still the weakest thing; eye marks are softer but he is lit flat.

### LOD (commit 5a31a9f, selector 1be62fa)

`Assets/Scripts/Core/Lod.cs`: vertex-clustering chains, 3 levels per part, UV/colour averaged
inside each cell so the baked occlusion survives. Chosen over quadric edge collapse because the
meshes are lofts/capsules/boxes at 6-8 mm edges, the cost at 5 m is vertex count, and clustering
keeps the topology closed so the winding check stays meaningful.

Measured (Tools/SceneDump --lod):
- 39,450 tris -> LOD1 18,590 (47.1%) -> LOD2 10,618 (26.9%).
- People are 20,584 of 39,450 (52%) and fall to 2,832 at LOD2. Their cell is 45 mm, the stall's 30 mm.
- The pavement does NOT reduce: 6,400v/3,200t -> 640v/3,200t. Flat grid, spacing wider than the
  cell. Needs a coarser grid with the joints in a normal map. Not an LOD problem. Left as is.

`LodSelector`: Unity's rule, screen height = size / (2 d tan(fov/2)), level thresholds divided by
the tier's LOD bias. A 1.72 m figure: Low 0.7 -> L1 at 12 m; Medium 1.0 -> L1 at 12 m;
High 1.3 -> L0 at 12 m. So the tier changes which level is drawn.

Not done: nothing in the runtime binds a renderer's LODGroup to these chains yet.

## Next (in order, per parent)

1. FastNoise2-style variation between copies (no FastNoise2 library available here: implement the
   same noise types in C# and say so).
2. The playable loop, smallest version: one customer, one order, pick the item, fry it
   (raw / perfect / burnt), assemble in bread, hand it over, take the money, day ends with a bill.
   No upgrades, no popularity curve, no second location.

### Loop and noise (commits 8b11142, daa87c9)

`Loop.cs`: the smallest playable day, pure logic, headless. Phases Idle -> CustomerAtCounter ->
OrderTaken -> ItemPicked -> Frying -> Fried -> Assembled -> Served -> Paid -> DayOver. Doneness by
time: ideal 6.0 s, perfect window +-1.6 s, burnt past 7.6 s. Burnt sells at half price and still
pays the ingredient cost. Prices from the board (8/6/12 EGP); ASSUMED and to be corrected by the
user: 2.60 EGP cost per item, 45 s patience. Measured day (seed 7, 240 s, bot): 25 served,
13 burnt, 0 walked, net 10,300 piastres.
`Tools/SceneDump --loop` runs it.

`Noise.cs`: gradient noise, fbm, cellular, and a stable `For(name, seed)` hash for per-copy
variation. This is NOT FastNoise2 (the library is C++ and unavailable here); it is the same family
of noise written in C#, and it must be described that way.

## Next (parent's order, 11:01)

1. HUD on screen: day clock, money, current step. Then the frame shows a transaction happening.
2. The fryer press: walk up, press, item fries, press again, comes out raw/perfect/burnt. Show two
   states side by side in the frame if needed.
3. The customer's order as a ticket.
4. Noise variation, then the rest of the design document.

## The ticket as world geometry (commit 5eaa5f2)

`Kiosk.cs`: `Add("ticketSlip","ticketPaper",FlatFace(0.32f,0.18f,...), new Vec3(-0.18f,0.952f,-0.14f), 10f)`.
The overlay ticket is gone from the dump. `boards.py ticket_world()` writes `/tmp/tex/ticket_world.raw`
plus `Assets/Textures/ticket.png`. `ticketPaper` tint is 0.22,0.21,0.19: at 0.52 the worktop lamp blew it
to near-white and the print disappeared.
Measured at the counter camera: 4,735 px, box (302,585)-(501,634) = 200x50 px, luma mean 219.1, p5 154.6,
p95 229.8. The mask is the diff between a black-tint and a paper-tint render of the same camera, so it sees
only what the slip changes; it cannot judge whether print is legible.
Trick worth keeping: to prove a material is live, set its tint to black and re-render. If the thing
disappears it was that material; if not, you are looking at something else (or a stale texture).
Next: the customer walking up and ordering, then money leaving his hand.

## The HUD reads the loop (commit a4984dd)

The HUD panel is a PNG: `boards.py` paints `/tmp/tex/hud.png` from the scene JSON and `render.py`
composites it. Rendering three scenes and painting the art once gave three panels wearing the same
state's HUD. The JSON was right; the picture was stale.
Guard: `boards.py` writes a sha1 of the exact hud JSON into `/tmp/tex/hud.stamp`, and `render.py`
recomputes it from the scene it is rendering and refuses on mismatch. Negative control: aim scene
against done art stops with "stale hud art ... (stamp aa762d73, want 8884dd7e)".
Rule: any per-state art that a render composites (hud, panel, ticket) must be repainted from the same
scene immediately before that render, and the render must be able to prove it was.

`Hud.OrderLine` + `Order.Qty`: the order and its count sit in the HUD at 32 px gold, panel 456x160
(protected count 0). Seed 7 asks for طعمية x1; 10 of the day's 25 customers ask for two.
No multiplication sign: the Arabic face has no glyph for it, so the word عدد carries the count.
Ingredients are charged per item now, so a two-item order no longer pays double for one item's cost:
full day 25 served, 13 burnt, 139 EGP net. The dump no longer sets the money figure by hand; it reads
the loop's running total, which is 0 at 08:00.

## The customer (commits 28a661d, f84ca8b)

`People.AddCustomer(parts, variant, pos, yaw, holdNote)` builds the person at the counter from the same
body system as the vendor: variants differ in height, build, shirt and skin, so the next customer is not
the same silhouette. The old static `custB` is gone: whoever is at the counter is whoever the loop says.
`Kiosk.Build(variant, holdNote)` (variant < 0 = nobody) and `KioskRuntime.RefreshCustomer()` rebuild him
when the loop changes his pose, so the build cannot show an empty stall while the frame shows a customer.
`Hud.Speech(loop)` is his line per phase; it sits in the HUD, not in a bubble: the bubble never found a
free place above his head without covering the vendor.
`Pose.HoldNote` puts a banknote (`Boxes.RoundedBox`, material `money`) in his right hand for Served/Paid.
Honest limit: from the counter camera it reads as a small pale slip, not as a banknote.

Camera: the old counter eye-line stood where the customer stands, which is why no customer could be in
frame. The story frames use a third-person view (-2.20,1.72,-3.30 -> -0.35,1.10,0.05, fov 42). The press
pixel (640,368) belongs to the old camera and does not apply to this one.

HUD placement rule: the authored corner (800,20) is kept when free; otherwise `render.py` slides the panel
to the nearest free rect and prints where and why. With the first camera attempt the corner covered 2,620
protected px (price board) and 5,259 with another. Never hand-place, never let it sit on a person.

Story dump: `--story=order|wait|pay` runs the real Loop calls (Arrive, TakeOrder, PickItem, StartFry,
tick, StopFry, Assemble, Serve, TakeMoney) and emits the HUD, the speech and the note state.
Money in the HUD is the loop's day net: 0 until he pays, then 3 ج (6 EGP paid minus 2.60 ingredients).

## The loft normal bug, and the player's camera (commits 0c71007, eaccc15)

`People.Loft` computed its vertex normal as `du x dv`, with du counter-clockwise around the ring and
dv up the body. That cross product points at the body axis, so every torso and every head was shaded
from the inside while the capsules (arms, legs) were correct. Measured on one frame, same albedo:
trunk 25.1 luma, sleeve 216.5, face 121.5. After flipping to `dv x du` and reversing the trunk's quad
winding: trunk 164.8, sleeve 148.2, face 168.4. One bug explained the dark trunk, the pale limbs and
the sunken face. Symptom to remember: a limb that looks like a different material from the torso is
often a normal direction, not a binding.

Winding matters twice: `Weld.WindingErrors` compares each face normal with its vertex normals, and
Unity culls back faces. After the normal flip the trunk's triangles disagreed with their normals
(396/2776 cloth, 96/624 hair) until the quad order was reversed too. The first attempt flipped the
hair's nape loop instead of the trunk's, and the count did not move, which is how the mistake was
found. Winding must read 0 before any frame is called done.

The worktop lamps had to come down from intensity 20 to 7 once the normals were right, or the figure
blew out.

Player camera: (-0.35, 1.80, 0.30) -> (-0.55, 0.70, -2.20), fov 56. Counter edge across the middle,
fryer and grill in the near foreground, customer full height across the counter with feet on the
pavement, street behind him, no part of the vendor in shot. The customer stands at z -1.95 so his feet
are not cropped. The old counter eye-line camera stood where the customer stands, which is why no
customer could ever be in frame from it.

HUD rule: top and bottom bands only, right to left, authored corner first; never across the play area.
In the player's view the authored corner covered 45,300 protected px, so the panel sat in the
bottom-right band at (816, 512).
