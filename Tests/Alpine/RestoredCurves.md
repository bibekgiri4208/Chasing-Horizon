# Original curves / surface corrections

## Status

The latest muted graphics review and missing-ground regression passed; CPU
streaming profiling is complete. The older `Landscape*`, `Touge*` and `Drift*` captures
are superseded. The water base is the user's approved first-shader screenshot
(`Screenshot 2026-12-16 155437.png`), retaining its palette, transparency and
submerged caustic web while adding motion/interaction.

### Current visual evidence

- [Close road edge](RestoredCaptures/RoadEdgeLeft.png) /
  [opposite side](RestoredCaptures/RoadEdgeRight.png)
- [Lake clearly visible from a forward road-height camera](RestoredCaptures/LakeFromRoad.png)
- [Water frame A](RestoredCaptures/AnimatedWaterA.png) /
  [frame B](RestoredCaptures/AnimatedWaterB.png)
- [Wider bridge boards](RestoredCaptures/BridgePlanks.png)

The completed review checked 191 surface/visual/collider probes, four actual
dynamic-physics driving episodes and one origin shift over >6 km. It measured:

- 99,984 rendered edge joins, maximum turn **1.076°**.
- 2,247 bridge-apron faces without the reproduced steep curtains.
- 960,305 fine/far boundary comparisons, maximum height gap **0.00044 m**.
- 52,816 visible lake-colour pixels in a forward road-height view.
- 177,733 animated water pixels and downstream feature correlation **0.502**.
- **0/45** missing-ground probes after retired-road coverage synchronization.
- CPU streaming over 1,200 ticks / 3,124 m: median **1.579 ms**, p95
  **1.976 ms**, p99 **6.898 ms**, maximum **23.087 ms**, zero accelerated-drive
  coverage waits and six Gen0 collections. The largest indivisible step was
  **22.476 ms**: occasional streaming spikes remain. This is a CPU-only
  measurement, not a GPU benchmark or a hard 1.5 ms guarantee.

These checks and captures establish the current implementation, not a claim
that numerical tests alone settle visual quality.

## Changes under test

- Original `b9ff8cf` horizontal generator and RNG order restored. No bridge or
  lake connector planning is inserted into the linked bends and hairpins.
- C2 cubic B-spline smoothing with eight subspans per 1.25 m control interval.
  The earlier interpolating Hermite surface still retained visible curvature
  ripples and was rejected in `Screenshot 2026-12-16 190250.png`.
  Asphalt, paint,
  shoulders, deck, verge and terrain cuts use the same interpolated samples;
  nearest-road grading queries refine against those surface spans.
  Shared spline knots use identical arithmetic on both adjoining spans to avoid
  float-rounding cracks in render/collision geometry.
- Smooth vertical river approaches retained. Lakes now fit beside the actual
  seeded bends, with their level 1.7 m below a nearby road anchor; the distant
  +/-78 m envelope clamp is removed. No road rerouting is inserted. Fitting uses
  the shared horizontal layout builder and bounded caches, not elevation
  recursion or an ever-growing layout history.
- Road retention/generation covers the entire retained terrain-cut window.
  Background terrain waits for in-progress road collision cooking.
- Terrain grading blends nearby bends instead of snapping distant hillsides
  between different road-height planes. Fine/far terrain uses matching height
  fields and actual 4 m vertices at 128 m window boundaries.
- Grass verges are planar ruled strips, split where their outer edge crosses
  terrain-grid edges/diagonals. They no longer double-blend projected heights
  inside clipped polygons.
- Timber board pitch increased from 0.31 m to 0.62 m. Seams, grain, nails and
  board variation filter/fade as their projected size becomes sub-pixel.
- Boulders reject steep slopes, exposed crests and insufficient footprint
  support; large rocks stay clear of the full road/verge ribbon.
- River animation uses centreline-relative cross-stream coordinates and a
  longitudinal coordinate. The approved first shader's colours, transparency
  and caustic web are retained while adding downstream advection, deformed
  caustics, moving ripple normals, 7 cm waves, gentle slow swell and depth-reactive
  animated bank/obstacle foam.

## Concrete reproduced failures

1. Retired road inside retained terrain left actual open road-ribbon cuts:
   36/39 original probes missing. Coverage synchronization previously reduced
   this to 0/45 missing probes; rerun after the surface changes.
2. Actual bridge-end grass-apron triangle at `(25.89, 60.94, 1517.87)` had normal
   `(0.28, 0.63, -0.73)`. The coarse terrain starts descending toward the carved
   riverbed before the dry verge ends. Decks now continue onto supported land,
   past the terrain-grid influence, rather than connecting a steep collidable
   grass strip to that drop. This is not an asphalt-height offset, two-sided
   rendering or a change to vehicle/contact physics.
   Extending the deck alone did **not** eliminate every failure: a second
   0.002888 m² triangle at `(-2.085644, 7.922464, 125.913500)` had normal
   `(-0.623590, 0.323902, 0.711494)`. Detailed vertices exposed the additional
   double-height-blending problem in clipped verges. Planar ruled strips now
   meet each actual terrain-grid crossing without that quadratic projection;
   the subsequent pre-C2 run passed >6 km, 1,208 apron faces and horizontal
   under-bridge sphere sweeps. It was not acceptance of the road silhouette.
3. Flow correlation from the first corrected-UV run was downstream 0.071,
   stationary 0.021, upstream 0.028, below the 0.08 acceptance threshold.
   The measurement now projects each surface feature along the river through
   the perspective camera instead of applying one constant screen-space shift.
   Its threshold and downstream/static/upstream comparisons are unchanged.
   The subsequent run passed motion tracking: downstream 0.411, stationary
   0.024, upstream 0.074, 455 surface tracks, speed scale 1.05. That run later
   failed another bridge-apron face check and is **not** a completed traversal.
4. C2 surface refinement exposed a missing wheel-ray hit at
   `(-3.436635, 22.280650, 429.938600)` between adjacent span edges.
   Canonical shared knots eliminate differing endpoint arithmetic; regression
   checks require bit-identical spline knots and no measurable mesh-span crack.
   Height probes now reference the actual smoothed surface, not the old
   polygon-control height, retaining the same 1.5 cm bump tolerance.

## Validation

All isolated Unity commands must include `-noaudio`; graphics runs additionally
disable test listeners, sources and engine audio. Vehicle physics and system
volume are unchanged.

```powershell
Tests/Alpine/Compile.ps1 -IncludeValidation
Tests/Alpine/PrepareValidation.ps1 -Destination <fresh-folder> -IncludeAlpineScene
```

Run Unity with `-batchmode -force-d3d11 -noaudio -job-worker-count 2`,
`-projectPath <fresh-folder>` and
`-executeMethod AlpineTougeValidation.BeginReview`.

This writes:

- `OriginalCurvesResult.txt`: frozen original-layout comparisons, grades and
  interpolated-span deviation.
- `RestoredReviewResult.txt` **only when the review completes**: at least 6 km,
  extended far enough to actually pass the first lake.
  A failure is written to `RestoredPlayModeResult.txt`; screenshots from an
  aborted run do not establish a completed traversal.
- `RenderedSurfaceResult.txt`: actual edge angles, collider/renderer equality,
  bridge-end apron faces and horizontal under-bridge sphere sweeps.
- `TerrainSeamResult.txt`: actual fine/far boundary-vertex height comparisons.
- `MeasuredRiverFlow.txt`: perspective-correct feature tracking and stationary/
  upstream comparisons.
- `LakeVisibilityResult.txt` and `RestoredCaptures/LakeFromRoad.png`: visible
  water from a forward-facing road-height camera, not an overhead showcase.
- `RestoredCaptures/RoadEdgeLeft.png` / `RoadEdgeRight.png`: close, low-height
  road-edge silhouette review.
- `RestoredCaptures/`: graphics evidence, not automatic art acceptance.

The extended entry point is `AlpineTougeValidation.Begin` (three seeds,
>30 km). The original-layout/missing-ground check is
`AlpineOriginalCurveValidation.Begin` (`-nographics -noaudio`).
Streaming profiling uses `AlpineStreamingPerformance.Begin` in a separate
muted headless run. Previous timing measurements do not apply to the added
surface tessellation.
