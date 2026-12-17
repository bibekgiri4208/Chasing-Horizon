# Alpine Endless

## Bridge joints and continuous rivers

See [BridgeRiverContinuity.md](BridgeRiverContinuity.md) for the abutment slots,
river hidden by ridges, coarse-bed white foam, and their geometry/shader fixes.

## Roadside posts and timber bridge toon treatment

See [RoadsideProps.md](RoadsideProps.md) for silhouette-only black post ink,
breakaway physics, continuous outlined bridge beams, and isolated visual/physics
validation.

## Startup and loading progress

Normal startup now prepares the road, nine nearby terrain tiles and three
mountain/ground backdrop bands, yielding between generation/upload steps
(8 ms cooperative CPU budget, up to four uploads per loading frame). The car
is held until collision and its recovery pose are ready. Remaining tiles,
mountains and forests use the existing 1.5 ms driving-time streaming budget,
nearest bands first. Detailed-ground/water clipping expands only over complete
tile rings, so deferred tiles do not leave holes in the backdrop.

The loading canvas survives scene activation: 0–80% measures Unity's asset
loading, 80–99% measures completed startup geometry, and 100% is shown only when
the road/spawn are ready. These are weighted phases, not a time estimate; there
is no artificial minimum loading delay. Return-to-menu uses the same persistent
loader. Editor scene opening also starts with the nearby preview and streams
the rest; **Rebuild Alpine Preview** and offline captures explicitly build all.

To validate, prepare a fresh isolated project with `-IncludeAlpineScene`, then
run Unity with `-batchmode -nographics -noaudio -projectPath <folder>
-executeMethod AlpineStartupValidation.Begin -job-worker-count 2 -logFile <log>`.
Read `StartupValidation.txt` there for full/nearby rebuild timings, deterministic
deferred geometry, cancellation, collision, and real scene-transition/progress
checks. The user's open editor is not driven by this test.

## Dense hill forests / valley fog / performance status

See **[ForestsAndFog.md](ForestsAndFog.md)** for the scoped forest LODs,
GPU instancing, scene-local native-resolution rendering and current validation
status and the [new captures](DenseForestCaptures/). The 1080p standalone run
measured 6.419 ms median / 8.250 ms p99 with forests enabled. Visual, grounding
and driving checks pass; occasional dips mean strict consistent 120 FPS is
**not fully achieved**. No validation jobs remain running.

## FPS / road geometry / more lakes

See **[PerformanceFix.md](PerformanceFix.md)** for the measured hitch source and
latest corrections under validation. The older completed review below predates
the latest geometry, asphalt-detail and lake-frequency changes.

## Current original-curve / surface corrections

See **[RestoredCurves.md](RestoredCurves.md)** for current changes, reproduced
failures and validation status. The earlier presentation/captures below were
superseded and are not acceptance of the restored-curve work.

## Previous drift / varied-landscape revision

See **[DriftRevision.md](DriftRevision.md)** for the corrective work on drift
rhythm, forest/hillside/lake/river sections, terrain backdrops and cleaner water.

## Previous touge / overlap / animated-water fixes

See **[Touge.md](Touge.md)** for the previous implementation, the reproduced
render-only road-covering bug, silent Play Mode tests, and updated acceptance
criteria. The landscape presentation and measurements below are historical.

## Landscape / water revision (December 2026)

The saved `Assets/Scenes/Alpine Endless.unity` now includes:

- Seeded rolling uplands and valleys, closer foothills and multiple mountain
  crests. Broad, world-space grove/clearing fields group pines, shrubs, grass
  and rock outcrops; shoreline boulders can be partly submerged.
- Longer curvature easing, smooth shared road normals and gradual elevation
  changes (maximum analytical grade 8.47%). Drift radii, road width, vehicle
  controller, suspension, tires and recovery/streaming systems are retained.
- Irregularly spaced winding rivers and occasional off-road lakes. Both carve
  the terrain using continuous world-space shore fields, not tile-local choices.
  Wooden decks replace asphalt wherever the road ribbon crosses a river.
  The deck and its shoulder strips form a single collidable mesh per road chunk;
  plank seams, rails, beams and supports do not add wheel-contact bumps.
  Rails are decorative, consistent with the course's barrier-free gameplay.
- `Assets/Shaders/AlpineWater.shader`: transparent turquoise/blue depth bands,
  animated white intersection foam, quiet ripples and moving caustic patterns.
  Opaque depth creates foam at real shore/rock intersections. No reflection
  probes, SSR, refraction color copy or simulation objects are needed.
  Water is render-only; the carved bed retains the terrain collider.
  Foam reuses the atmosphere's complete opaque-depth resolve, including stylized
  meshes omitted by URP's SSAO prepass; no second depth copy is added.
- Stronger high-altitude aerial perspective through the existing height-integrated
  atmosphere, with clear foregrounds. Unity's default fog remains disabled.

### Road-surface investigation

The old road generator clipped **asphalt** against every meadow-grid triangle,
then raised each inserted vertex with `Max(roadHeight, terrainHeight)`. Adjacent
banked/curving sections therefore inherited small terrain peaks, tiny triangle
fans and per-face normal changes. The meadow was also still rendered beneath
the asphalt, despite collision-only subtraction. Finally, a dense, deliberately
Voronoi-based asphalt shader painted the polygon-like crack pattern visible in
the supplied close-up; those UV-driven lines were not all mesh edges.

Asphalt now uses just two well-conditioned triangles per span, spline-shared
normals and continuous logical-world UVs. Terrain is subtracted from **both**
rendering and collision under the road/verge; only the outer verge is stitched
to meadow-grid intersections. Lane-paint clipping also uses consistent inside/
intersection planes to avoid extrapolated slivers. Asphalt now has restrained
matte aggregate/weathering rather than a closed cellular crack network.

### Reproducing the new checks

1. `Tests/Alpine/Compile.ps1 -IncludeValidation`
2. `Tests/Alpine/PrepareValidation.ps1 -Destination <fresh-folder> -IncludeAlpineScene`
3. Run Unity with `-batchmode -force-d3d11 -noaudio -projectPath <folder>
   -executeMethod AlpineLandscapeValidation.Run -job-worker-count 2 -logFile <log>`
4. Read `LandscapeResult.txt` and `LandscapeCaptures/` in that folder.
5. Run `AlpineBatchValidation.Begin` in the same isolated project with
   `-batchmode -nographics -noaudio` for the 7.6 km streaming/rebase/recovery check.
   Its collision checks accept wooden decks and distinguish an intentional
   bridge-side drop from a ground-level road/verge seam.

The graphics check uses the saved material references without reauthoring the
scene. It checks water-field determinism/interval variation, grades, real road
and bridge collision, surface heights, shared normals/world UVs, stable topology,
water tile joins, vegetation batches and compiled shaders, and renders bridge,
lake, valley, water-detail and driving views. The historical run used a
synchronous warm-up; current startup is described above.
Full-game GPU performance and subjective driving feel require target-hardware
playtesting, not just isolated editor checks.

### Recorded validation

- Graphics: 1,432 road sections, 51 bridge sections, eight preserved riverbed
  probes, four smooth abutments, 8,227 stable water triangles, matching shared
  water heights/UVs, compiled shaders, and five rendered views. Maximum height
  difference across a 5 cm ground-level join: **0.0109 m**.
- Streaming: **7.6 km**, two origin shifts, 21 live road chunks, 100 scenery
  tiles and 4,593 retained samples. Tire contact, both driving edges and recovery
  passed. Maximum join difference: **0.0096 m**.
- CPU-only accelerated streaming, 1,200 ticks / 3,037 m: median **1.556 ms**,
  p95 **1.800 ms**, p99 **2.167 ms**, maximum **8.329 ms**, six Gen0 collections
  and **zero coverage waits**. The largest indivisible step was 8.268 ms; the
  1.5 ms setting remains cooperative, not a guaranteed hard frame-time cap.
  The allocation-byte counter was unavailable. This is not a GPU benchmark.

Results are in `LandscapeResult.txt`, `LandscapeStreamingResult.txt` and
`LandscapePerformance.txt`; `LandscapeBridge.png`, `LandscapeLake.png`,
`LandscapeValley.png`, `LandscapeWater.png` and `LandscapeDriving.png` are actual
isolated Unity renders. The headless editor also logged an unrelated
`UnityEditor.Search.SearchDatabase` startup-indexing exception; no Alpine/PhysX
failure was found in the successful regression run.

The sections below document the earlier implementation and baseline measurements.

In the Main menu, equip a car in Garage with **Use Car**, then click **Play**
to load `Assets/Scenes/Alpine Endless.unity`. The practice scene remains available
separately. Alpine uses the garage's equipped car and saved paint, existing
controls and pause menu, with no racing HUD copied from the reference.

## Design

### Reference-inspired visual treatment

- Scene-local **Alpine Meadow**, **Alpine Limestone**, **Alpine Pine Toon**,
  **Alpine Branch Ink**, **Alpine Props Toon** and **Alpine Grass Blades**
  materials separate the different scenery treatments.
- Meadow and dirt use actual seamless 1024px painted-style albedo PNGs, with
  wrapped grass strokes, dry patches and gravel grain. Trilinear mipmaps and
  8x anisotropic filtering retain detail on shallow slopes. Two meadow scales
  plus world-anchored macro variation break up repetition.
- Dirt shoulders, graded verges and meadow share the same terrain shader.
  Vertex alpha carries dirt-to-grass coverage through the existing clipped
  grading triangles; texture alpha feathers the middle of the transition while
  preserving exactly matching boundary coverage. Collision positions are unchanged.
- Grass clumps have three folded, bent, double-sided blades with pale green /
  straw variation. The default is 900 clumps and 26 faceted stones per tile.
  Stones cast shadows; stones, direction boards and black-banded white guide
  posts share the stepped-lighting/ink silhouette treatment. These props do not
  introduce additional colliders or zero-area line meshes.
- Mountains have denser, irregular spurs/gullies, asymmetric peaks, matching
  analytical normals at band joins and altitude/slope-based meadow-to-scree
  transitions. They remain bounded, streamed, non-collidable background geometry.
- Five-tier, jagged pines use a forest-green/olive/golden-yellow palette,
  broad cel-shaded planes, dark eaves and a true back-face silhouette outline.
  Shared radial extrusion normals avoid cracks at hard lighting faces.
- Asphalt uses warped alligator cracking with pale worn lips, narrow dark
  fissures, aggregate and broad weathering, rather than uniform dark paving cells.
- Clearer valley air, warm daylight and a slightly stronger color grade preserve
  foreground texture while retaining distant blue aerial perspective.
- All six playable car prefabs include **Toon Panel Lines** children. Their baked
  meshes mark strong structural folds and glass/lamp/trim boundaries, plus
  continuous authored door and bonnet gaps projected onto each actual body mesh.
  Rear hatch/plate/lamp contours follow the real model, rather than generic rear
  rectangles that could land on a bumper. Shallow facets and paint variations are
  excluded instead of tracing every small mesh crease.
  Lines are near-black, antialiased, depth-tested and screen-width controlled,
  fading beyond 35–85 m. Wheels are excluded to avoid dense spoke wireframes.
  They follow existing body/suspension transforms and require no per-frame CPU
  edge extraction. Existing silhouette ink and garage paint selection are kept.
  Line thickness is measured in display pixels, including when URP supersamples
  the scene; it is not weakened by the PC pipeline's internal render scale.
  The ink shader opts out of menu petal contacts with `MenuPetalContact=Ignore`.
  Its shader-expanded ribbons have zero-area CPU triangles and must never be
  cooked as MeshColliders; petals still collide with the real body and scenery.
  A cached CPU-triangle check also rejects collapsed ribbons when a legacy
  showcase has lost the material tag. Particle batches and their isolated
  physics scenes are released when the leaf effect is disabled.
- Re-bake after changing car geometry/materials using
  `Tools > Chasing Horizon > Bake Car Panel Ink`. This updates only the six car
  prefabs and generated assets under `Assets/Effects/Car Panel Ink`.
  The line material exposes ink color and width in screen pixels.

The visual direction follows the supplied rally references, not an exact asset
or renderer reproduction. No copied HUD, road barriers or vehicle physics changes
are included.

The ground PNGs are `Assets/Alpine/Alpine Meadow Albedo.png` and
`Assets/Alpine/Alpine Verge Dirt.png`. They can be edited/replaced normally.
`Tools > Chasing Horizon > Create Missing Alpine Ground Textures` only creates
missing files; refreshing the scene does not overwrite artist-edited textures.

- A **4.8-unit, single-lane asphalt road**, widened modestly from 4 units.
  **No side barriers or barrier colliders.** Edge paint, signs and reflectors remain.
- Connected 0.55-unit gravel shoulders start at the asphalt's exact edge height.
  A graded grass transition meets the actual meadow triangles 1.8 units out from
  each asphalt edge. All three surfaces are collidable and share their boundary.
  Grading is split at terrain-grid intersections rather than hiding cracks with walls.
- Edge markings only: no two-lane highway divider.
- Seeded, linked S-bends and paired 180-degree switchbacks. Hairpin curvature eases
  into and out of each corner; hairpin radius is 12–15 units.
  There is no straight return leg between the two hairpins.
- **No straight primitives anywhere.** Compact modules consist only of circular
  bends and short curvature transfers: 55–65° entry bends, 110–130° opposite-lock
  transfers, paired 180° hairpins, two tight S-links and an opposite-lock exit.
  Module length varies by seed rather than filling a fixed cell with a long exit.
  Left/right transitions pass through zero curvature briefly, not a straight road leg.
- Rolling, smoothly shaded meadow terrain, banked asphalt, clustered pines with
  three-dimensional branch outlines, close roadside grass tufts, faceted
  limestone, more detailed pale mountain folds, and stronger daylight shadows.
- Custom volumetric valley air replaces Unity's uniform exponential fog in this
  scene. Height-integrated blue-grey aerial perspective separates the distant
  ridges; low mist has drifting 3D density, soft height falloff and directional
  sunlight/shadowing. The first 18 m stay clear, with a gradual fade beyond.
  Noise remains anchored to the logical world when the floating origin shifts.
- Generated meshes are transient. Editor previews rebuild on scene load.
- Road chunks retire behind the car; scenery is a bounded tile window. A floating
  origin preserves local precision. R recovers onto the nearby road, not the
  original spawn after its road has retired.
- Runtime generation, mesh uploads, collider creation and mesh retirement are
  spread over frames. The **Streaming Budget Milliseconds** setting defaults to
  1.5 ms; this is a cooperative CPU budget, not a hard limit on an individual
  Unity mesh-upload/collider-cooking call. Initial scene construction still warms
  the complete starting area before driving.
- Runtime collision meshes are pre-cooked in Unity worker jobs with the same
  cleaning/welding/midphase options as before; collision quality is not reduced.
  Pending jobs complete safely before their meshes can be released.
- Geometry is published only after all of a chunk's collision surfaces are
  ready. Rebasing and path-index changes wait for in-progress geometry to finish.
  Streaming follows the physics position rather than an interpolated render pose,
  so a floating-origin shift cannot temporarily retire the road ahead of the car.
  The layout, scenery density, road width and terrain stitching are unchanged
  by streaming.

Select **Alpine Endless - Seeded Drift Course** to adjust seed, width and scenery
density. Use its component's **Rebuild Alpine Preview** context action after
changing generation settings. Do not translate/rotate this root: generation
uses world axes. The revised default half-width is **2.4**.
`Tools > Chasing Horizon > Apply Revised Alpine Course Presentation` explicitly
updates this scene's course width, starting pose, chase framing and daylight grade.
Old prototype widths are migrated on rebuild, and Play places the selected car
on the new first bend rather than leaving it at the obsolete flat-road spawn.

## Automated checks

`AlpineTerrainValidation.Capture` in the isolated graphics-enabled project checks
texture size/import settings, dirt/grass coverage, outlined stone/board/pole
batches, folded grass models, finite/non-collapsed scenery triangles, shader
compilation and scene-construction PhysX logs. `CaptureSavedScene` runs the same
checks without refreshing/repairing the authored scene or materials first.
Prepare that check with `PrepareValidation.ps1 -IncludeAlpineScene` so the
scene's original material/texture GUIDs are included rather than newly generated.
It writes `TerrainResult.txt` and `TerrainCaptures/` (driving, overhead,
meadow close-up, verge blend and individual prop close-ups).
The checked-in `MeadowClose.png`, `VergeBlend.png`, `ToonStone.png`,
`ToonPole.png` and `ToonBoard.png` show the terrain pass at close range.
The post-terrain 7.6 km regression passed with two origin shifts, bounded
retention (21 road chunks / 99 scenery tiles), and a maximum 0.0057 m height
difference across 5 cm at road/terrain joins. No PhysX mesh-cleaning failures
were logged in that isolated run; this does not diagnose a separately reported
failure in another scene.

`AlpineVisualValidation.Capture` in an isolated graphics-enabled project bakes all
six cars, checks surface assignment and mountain position/normal continuity,
checks shader compilation and captures the driving view plus close front/rear
views of every car. Synthetic checks reject coplanar triangulation/UV-split lines
and retain true creases/material borders, including tiny FBX local coordinates.
Prepare with `PrepareValidation.ps1`, then run Unity with `-batchmode
-force-d3d11 -noaudio -executeMethod AlpineVisualValidation.Capture`.
Results are written to `VisualResult.txt` and `VisualCaptures/`.
`CarPanelPreview.png` is the checked rear three-quarter view of the red coupe.
`CarFrontPreview.png` shows the cleaner bonnet, glass, door and lamp contours.
`TreeClose.png` and `AsphaltClose.png` show the revised reference palette,
silhouette treatment and smaller fractured-asphalt pattern at close range.
The pine check also triangulates 24 size/rotation variations and verifies that
silhouette normals remain independent from lighting normals.

`MenuPetalContactValidation.Run` checks all six car prefabs in an isolated
headless editor: renamed ink overlays must be excluded from the petal physics
scene, spherecasts must still hit real car surfaces, and cached collider
reactivation must not log PhysX errors. Legacy copies with an ordinary material
exercise the independent zero-area guard. All baked mesh main-object names must
match their asset filenames. Its result is `MenuPetalContactResult.txt`.

To include the actual menu geometry/showcase transforms, prepare a fresh isolated
project with `PrepareValidation.ps1 -IncludeMainMenu`, then run
`MenuPetalContactValidation.RunMenuScene`. This checks scenery, all six authored
showcases and the real leaf effect's resource cleanup, writing
`FullMenuContactResult.txt`. The original scene is only copied, never driven in
the user's editor.

`Tools > Chasing Horizon > Validate Alpine Road Generator` checks deterministic
output, sample spacing, tangent continuity, full hairpins, non-intersection,
short steering transfers, path trimming and coordinate rebasing over multiple seeds.

`Tests/Alpine/Compile.ps1` compiles runtime and editor code against the installed
Unity references without interacting with a running editor.
Add `-IncludeValidation` to compile the isolated validation scripts as well.

For isolated Unity validation:

Run `Tests/Alpine/RunValidation.ps1 -Destination <fresh-temp-folder>`, or:

1. Run `Tests/Alpine/PrepareValidation.ps1 -Destination <fresh-temp-folder>`.
2. Run the installed Unity executable with:
   `-batchmode -nographics -projectPath <folder> -executeMethod AlpineBatchValidation.Begin -job-worker-count 2 -logFile <log-path>`
3. Wait for the process to exit; read `<folder>/ValidationResult.txt`.

The isolated test authors a scene and programmatically advances the car about
7.6 km, checking asphalt at the center AND both driving edges, car/road scale,
initial tire contact under real physics, absence of barriers, and surface continuity
across asphalt/shoulder/grass/terrain joins on both sides. It also checks bounded
live geometry, garage selection, floating-origin shifts and checkpoint recovery.
It never drives the open editor.

## Streaming timing check

In the isolated project, use `-executeMethod AlpineStreamingPerformance.Begin`
with `-batchmode -nographics -noaudio`. This records 1,200 explicit streaming
updates along the actual road into `StreamingPerformance.txt`, including median,
p95, p99, maximum CPU duration and Gen0 collection count. The test advances the
car faster than normal driving to exercise road, tile and cache boundaries.
It is a streaming CPU comparison, **not** a full-game GPU/frame-rate benchmark.
The managed allocation-byte counter is unavailable on some Unity configurations;
zero from that counter is not evidence of zero allocation.

The Unity Profiler marker **Alpine.Streaming** identifies the same runtime work.
Mesh-builder lists and polygon-clipping scratch buffers are reused rather than
allocating temporary polygons for every terrain intersection.

Measured before/after on the same 1,200-tick, 3,038 m isolated run:

| Streaming CPU | Before | After |
| --- | ---: | ---: |
| Median | 0.155 ms | 1.673 ms |
| p95 | 63.338 ms | 2.396 ms |
| p99 | 137.153 ms | 3.763 ms |
| Maximum | 212.578 ms | 10.807 ms |
| Gen0 collections | 113 | 2 |

The higher median is intentional: work is distributed instead of concentrating
into occasional large stalls. Neither run needed to wait for road coverage.
The 7.6 km collision/seam check also passed with two origin shifts and a maximum
0.0054 m height difference across 5 cm at the terrain joins.

## Atmosphere

The **Alpine Atmosphere** component on the course controls haze density/height,
valley mist, wind, sunlight and cost. This is a custom URP RenderGraph integration,
not the stock fog switch or a stack of transparent fog planes. The renderer
feature is installed on both renderer assets, but only enqueues for a scene with
an enabled atmosphere component; menus and other tracks retain their own look.
Orthographic/preview/reflection and overlay cameras are excluded.

The default uses 24 steps at one-third of the internal render resolution (half
the display resolution with the PC pipeline's 1.5x render scale). Depth-aware
upsampling protects car/branch silhouettes. There is no full-resolution scene
color copy, temporal history, per-frame volume allocation or CPU particle system.
One opaque-depth resolve includes every stylized surface (even materials absent
from URP's normals prepass), with MSAA handled by URP's depth-copy implementation.
The small repeatable density texture is generated once when the feature loads.
Transparent tire effects draw after the fog and are not incorrectly fogged using
the terrain behind them. This is single-scattering mist, not multiple scattering
or a general-purpose local-volume framework.

To check it without using the open editor, copy
`AlpineAtmosphereValidation.cs` into the isolated project's `Assets/Editor` and
run Unity with `-batchmode -force-d3d11 -noaudio -executeMethod
AlpineAtmosphereValidation.Capture`. Do **not** use `-nographics` for this test.
It writes `AtmosphereResult.txt` and three matched before/after views under
`AtmosphereCaptures`, checks shader compilation/renderer registration, and tests
clear foreground, scene isolation and floating-origin density coordinates. GPU performance still needs measurement
on the intended hardware; the earlier streaming CPU table is not a fog benchmark.

For an offscreen PNG in the isolated project, run Unity with `-batchmode
-force-d3d11 -noaudio` (without `-nographics`) and
`-executeMethod AlpineBatchValidation.CaptureBatch`. The result is
`<isolated-project>/AlpinePreview.png`; no window focus or keyboard automation
is used. `Preview.png` is the captured initial view, `DriftTransfer.png` the
linked S-bend, `Hairpin.png` the switchback approach, and `CourseOverhead.png`
the actual 3D layout (not a suggested route overlaid on an unrelated scene).

## Visual / driving acceptance (manual)

- Confirm the sky is blue, clouds soft, mountain faces pale, and meadow/pines
  muted green rather than glossy or oversaturated.
- Run the course with the red coupe and Tofu86; link S-bends and both directions
  of hairpin. Check the intended car speed and steering tune against the radii.
- Inspect paint, road/shoulder/grass joins, terrain tile joins and chunk joins at low camera angles.
- Drive off and back onto the road at shallow angles on both sides, including
  bank transfers and hairpins. There should be no step, hole or invisible wall.
- Check chevrons face the approach and the tires stay on the asphalt collision.
- Drive several kilometres, reverse within retained road, reset with R, pause,
  and leave/re-enter the scene. Look for missing chunks or stale effect trails.
- Profile on the intended hardware. Headless checks cannot establish visual
  similarity, drifting feel, shader appearance or frame rate.
