# Streaming, road geometry and lake-frequency correction

## Status

The revised road/material/lake graphics review passed over >6 km, including an
origin shift. A rendered drive/background-drain run passed, but its repeat
caught an 11.275 ms grass upload and failed the unchanged 8 ms step guard.
The latest smaller-upload/cached-backdrop visual, bridge, driving and missing-
ground checks passed. Rendered acceptance still failed on a 12.335 ms pine
upload, despite p99 streaming time of 2.334 ms. See
`FpsRenderedBeforeUploadPacing.txt` and `FpsFramesBeforeUploadPacing.txt`.
One-upload-per-frame pacing is now undergoing the same muted regression suite;
the 8 ms step guard remains unchanged. Functional checks run even when
performance acceptance fails.
Earlier captures/results in `RestoredCurves.md` describe the previous
cubic-road/sparse-lake revision.

Current evidence:

- [Textured, smoothed road edge](FPSCaptures/RoadEdgeLeft.png)
- [Starter lake from the road](FPSCaptures/LakeFromRoad.png), viewed at road
  distance **56.28 m**, rather than kilometres into the route
- [Driving/elevation view with another lake](FPSCaptures/Pass.png)
- [Unchanged water treatment](FPSCaptures/AnimatedWaterA.png)

The current graphics run checked 100,448 three-dimensional road-edge joins
(maximum 1.167°), 2,247 bridge-apron faces, 960,059 terrain LOD joins (maximum
height gap 0.00002 m), four dynamic-physics driving episodes, and downstream
water feature correlation 0.536. These are supporting checks, not a substitute
for visual review of the actual geometry.

## Measured cause

The instrumented baseline reproduced a **22.369 ms** single step in terrain
triangle generation; maximum complete streaming tick was **23.036 ms**.
`Mesh.UploadMeshData` peaked at 0.027 ms and collider attachment at 0.221 ms
in that **headless** run, so they did not explain its largest hitch.
Contact-normal registration/activation also produced 4–5 ms steps.
The later rendered/background-drain test exposed a separate GPU-upload stall:
`Mesh.UploadMeshData` reached **10.235 ms**. Whole editor frames in that run had
median 5.591 ms, p99 8.854 ms and maximum 20.443 ms; GPU timestamp counters were
unavailable. That run hit its hold-duration guard before all distant ridges
finished, and is not the final accepted performance result.

## Changes

- Index road cuts into the terrain's 4 m cells, retaining their original order.
  A terrain triangle no longer walks every road strip in its entire 128 m tile.
- Yield within expensive clipping work against a 0.5 ms cooperative deadline,
  rather than only after four complete terrain/water quads.
- Reject cuts disjoint from an already-clipped fragment before splitting it:
  this avoids manufacturing extra sliver polygons and mesh vertices.
- Generate road-cut candidates in small batches from a stable snapshot, avoiding
  live spatial-index enumeration across asynchronous yields.
- Batch immutable contact-normal construction and reuse vertex/index readback
  buffers. Collision faces and the contact-normal correction rules are unchanged.
- Remove the per-subspan iterator closure used for road surfaces, avoiding
  hundreds of managed display-object allocations per road chunk.
- Prewarm a bounded 20-builder pool, including outline/flow streams and 65,536
  vertices per common builder. The old 16-builder pool was smaller than the
  overlapping road (11) + tile (7) demand; cold builders and buffer growth could
  allocate in gameplay. Startup memory is traded for fewer runtime allocations,
  not lower road/vegetation quality. Performance acceptance requires zero cold
  builder allocations during streaming.
- Yield between large pines/stones instead of batching eight together.
- Slice distant terrain field/geometry generation too, and retain canonical
  grid heights for the entire retained backdrop strip to prevent LOD seams after
  origin shifts without repeatedly recalculating that field.
  This removed a reproduced 0.00218 m boundary mismatch without increasing the
  join tolerance.
- Yield per stitched backdrop triangle, including water/shore intersections,
  rather than completing every edge of a stitched cell as one indivisible step.
- Partition large non-collidable scenery/water meshes into upload batches
  of at most 6,144 vertices. Original triangle positions, colours, normals and
  flow UVs are retained exactly; renderer bounds become smaller for real frustum
  culling. No terrain resolution/view distance reduction is used. LOD flags
  propagate to every batch, and water bounds still allow shader displacement.
- Grant at most one explicit mesh upload per streaming frame. Workers waiting
  for the next upload slot yield without publishing incomplete roots; unrelated
  geometry/retirement can continue. Synchronous starting-area generation remains
  unrestricted. This prevents bursts of uploads within the same cooperative
  time budget; it does not guarantee a hard bound on a graphics-driver call.
- Reuse height/colour/normal samples within each distant-background band.
  Cache keys are the original 4 m lattice coordinates, and caches are cleared
  between bands: no field approximation or growing endless-map cache is added.
- Keep the original tight-bend layout; use C4 quintic centreline interpolation
  so offset edges have continuous curvature/rate, not merely continuous tangents.
- Reduce premature banking saturation at opposite-lock transitions. River
  elevation approaches now match height, grade and curvature at both ends,
  rather than introducing an extra grade term by blending changing height fields.
  The first geometry check measured maximum grade **13.20%**, down from 22.39%,
  and maximum grade change **0.98 percentage points/metre**, down from 1.62.
  Original horizontal controls still match exactly over 445,408 comparisons.
- Restore asphalt grit, weathering and cracks independently of mesh smoothness.
  Bake the detail once into a repeatable, mipmapped, 8x-anisotropic R8 texture:
  no two Voronoi searches per road pixel and no runtime texture generation.
- Starter lake near landscape Z=58 m (adjusted away from unusually early rivers),
  then regularly spaced lakes every 640 m
  (+/-36 m between centres), fitted beside the actual original road bends.
  Water-field bounds and layout/region caches remain bounded.

## Acceptance

All Unity validation remains `-noaudio`. Vehicle-controller physics, road width,
original horizontal control points, water palette and animation are retained.

`AlpineStreamingPerformance.Begin` now fails if the maximum streaming step is
8 ms or more, p99 is 5 ms or more, maximum tick is 12 ms or more, or accelerated
driving waits for coverage. The 1.5 ms setting is still cooperative; these
thresholds do not claim a guaranteed whole-game GPU frame rate.

### Warmed-pool CPU result

`FpsHeadlessPerformance.txt`: 1,200 ticks / 3,120 m; median **1.584 ms**, p95
**1.938 ms**, p99 **2.392 ms**, maximum tick **4.198 ms** (baseline 23.036 ms).
Largest individual step **3.067 ms**, one GC collection, **zero cold mesh-builder
allocations** and **zero accelerated-drive coverage waits**. This is the
headless CPU result, not a claim about whole-game rendered FPS.

### Rendered drive/background-drain result

`FpsRenderedDriveDrain.txt`: 6,491 rendered streaming ticks, all queued road,
terrain and distant ridges finished; median streaming 1.612 ms, p99 3.724 ms,
maximum tick 8.220 ms, zero cold builders/coverage waits.
At 1200x800 using D3D11, whole-editor Play Mode frames measured median
**5.605 ms**, p99 **8.504 ms**, maximum **14.642 ms**. GPU timestamps were
unavailable. These are observed editor timings, not a standalone-build minimum
FPS promise.

The first post-fix CPU run (before the final sliver/closure optimizations) recorded
median 1.581 ms, p95 1.960 ms, p99 2.377 ms and maximum 7.622 ms, versus the
baseline maximum 23.036 ms. Terrain clipping fell from 22.369 ms to 2.186 ms
maximum; contact readback/normals each stayed below 0.4 ms.

`AlpineStreamingPerformance.BeginGraphics` additionally renders a real 1200x800
Play Mode target, warms 60 frames, drives for 1,200 measured frames, then holds
until all terrain/ridge work drains and samples 240 ready frames (at least
2,400 frames total). The hold guard is 9,000 frames: the earlier 6,000-frame
guard expired during finite background work, which subsequently drained at
frame 6,491. The timing acceptance thresholds are unchanged. It records
whole-editor frame timing and GPU timing when the editor/driver exposes it.
This ensures road priority cannot hide expensive background-ridge work in a
fast-traversal-only CPU test. Vsync/framerate settings change only in the isolated
test project. It is not a standalone-build benchmark.

The graphics review must additionally inspect textured close road edges,
elevation silhouettes, starter-lake visibility, bridge approaches, downstream
motion and terrain joins. Numerical passes alone are not visual acceptance.

### Reproduce in an isolated project

Prepare a fresh validation project using `PrepareValidation.ps1
-Destination <folder> -IncludeAlpineScene`. Use Unity `-batchmode -noaudio
-job-worker-count 2 -projectPath <folder>` for each command below:

- `-force-d3d11 -executeMethod AlpineStreamingPerformance.BeginGraphics`
  writes `StreamingPerformance.txt` and `GraphicsPerformance.txt`.
- `-force-d3d11 -executeMethod AlpineTougeValidation.BeginReview`
  writes the visual/curve/surface/terrain/lake/flow reports and `RestoredCaptures/`.
- `-nographics -executeMethod AlpineMissingGroundReproduction.Check`
  writes `MissingFacesFixed.txt`.
- `-nographics -executeMethod AlpineStreamingPerformance.Begin`
  writes the separate CPU-only `StreamingPerformance.txt`; preserve the rendered
  report before running it.

Stop and restart Play Mode in the main project after script import so all
startup-generated meshes use the new generator. No production audio, graphics
quality, vehicle settings or system volume is changed by these checks.
