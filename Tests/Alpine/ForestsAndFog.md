# Clustered alpine forests, valley air and 120 FPS target

## Dense-reference revision — implemented and validated; strict FPS goal not met

The user's `Sparse vs. Dense Forest Tutorial.png` right-hand panel is the visual
target. Earlier sparse/mixed-model captures and measurements below do not accept
this revision.

- Replaced the separate roadside/tile tree populations with one seeded forest
  placement field. Legacy pine RNG is consumed without rendering a second tree
  population. Eight-metre candidates create overlapping, varied-size crowns.
- Near trees use the original five-tier jagged pine with shared baked branch
  ink; middle-distance trees preserve the same five tiers, palette, roots and
  dimensions in a simplified 66-triangle mesh. Detail changes by camera distance,
  not by separately scattering visibly different tree types in the same area.
- Detailed geometry ends at 240 m. Simplified instancing ends at 1,100 m;
  continuous canopy surfaces take over between 1,050 and 1,100 m. At most 500
  instances are submitted per draw, and distant canopies never cast shadows.
- Removed the isolated hexagonal mound generator. Mountain regions now have
  contiguous, adjoining crown surfaces with one owner per region, following the
  highest actual natural/massif triangle surface. Organic height variation breaks
  regular rows; small support skirts join exposed canopy edges to terrain.
- Stronger, visibly low-lying mist: base height 32 m, falloff 42 m, density
  .0014, extent 1,000 m; first 28 m clear, then an 85 m fade. Matching forest
  palette/haze parameters soften distant contrast toward the fog/sky colour.
- New QA includes a fog-off comparison image, checks that no legacy scattered
  tree meshes remain, and tests placement against both ground and mountain
  triangles. No claims of unchanged load or consistent 120 FPS until the
  dense revision's own visual and standalone performance checks complete.

### Final dense-revision evidence

- [Road-height forest, lake and haze](DenseForestCaptures/RoadAndLake.png)
- [Covered hills](DenseForestCaptures/DistantMountains.png)
- [Far canopy blending toward the sky](DenseForestCaptures/FarCanopy.png)
- [Valley fog](DenseForestCaptures/ValleyFog.png) /
  [same view with fog disabled](DenseForestCaptures/ValleyFogOff.png)
- `DenseForestGroundingResult.txt`: 951 independent root checks against actual
  hill/mountain triangles, repeated successfully after a floating-origin shift;
  legacy scattered-tree meshes absent; bounded patches and compiled shaders.
- `DenseForestVisualResult.txt`: >6 km, 191 surface probes, four actual dynamic
  driving episodes and an origin shift. Bridge/surface/terrain-join checks pass;
  `DenseForestMissingGroundResult.txt` reports 0/46 missing-ground failures.

`DenseForestPlayerPerformance.txt` records the release Windows player at
1920x1080, native render scale, 4x MSAA, RTX 3060 Laptop GPU / i7-12700H:

| Test | Median | p99 | Worst |
| --- | ---: | ---: | ---: |
| Accelerated drive + full scenery drain, 8,683 frames | 5.623 ms | 8.066 ms | 54.283 ms |
| Same stationary view, forest enabled, 600 frames | 6.419 ms | 8.250 ms | 14.558 ms |
| Same stationary view, forest disabled, 600 frames | 3.939 ms | 5.045 ms | 7.556 ms |

8,623/8,683 drive/drain frames and 594/600 forest-on settled frames were below
8.333 ms. Zero road-coverage waits and zero cold mesh-builder allocations.
Measured forest-on median is about 156 FPS, but **strict consistent 120+ FPS
is not achieved**: occasional frame-time spikes remain. The forest contributes
about 2.48 ms to the median in this on/off comparison; it is not cost-free.
For context, the previous sparse shader-optimized forest run had forest-on
median 6.565 ms and p99 8.862 ms, but separate-run differences are not a
controlled guarantee of unchanged load.

All tests were muted. No further performance runs are pending for this revision.
Stop/restart Play Mode to rebuild generated scenery and load the saved fog
settings. Sections below are historical notes for the earlier sparse revision.

## Scope / status

Only Alpine scenery, its materials, fog and scene-local render budget change.
Road layout/geometry, vehicle physics, water styling, audio, menus and shared
render-pipeline assets are retained. Root placement passed **883 actual-terrain
triangle checks and 883 more after an origin shift**. Image review also caught
and corrected terrain visibility loss from an attempted pass optimization.
A corrected-terrain release-player run measured 7.754 ms median / 11.662 ms p99,
so the strict 120 FPS target was **not met**. A repeat is now testing exact-
contribution shader shortcuts (skip fully filtered noise, zero-weight dirt
sampling and fully faded distant shadows). No terrain/tree geometry or shadow
range changes accompany these shortcuts. Earlier pre-correction performance
numbers are not final acceptance. An attempted
post-render opaque-depth readback was invalid: URP RenderGraph had already
replaced the global texture with `UnityBlack` (4x4, all zero), not scene depth.
That diagnostic is not counted as a terrain test. Grounding uses independent
triangle checks plus inspection of the actual captured images.
120 FPS means a whole-frame budget of **8.333 ms**, not a CPU-only
streaming budget or a guaranteed outcome on arbitrary hardware.

## Forest rendering

- Deterministic warped low-frequency grove fields with smaller openings,
  height/slope limits and an irregular tree line. Candidate positions, rotations
  and sizes are jittered with coordinate hashes, independently of road RNG.
- Nearby hills: shared 48-triangle, three-tier pines submitted using
  `Graphics.RenderMeshInstanced`. Original detailed roadside pines stay intact.
- Distant hills: a shared 22-triangle pine including a grounded trunk, with a spatially dithered 500–600 m
  transition. No alpha textures or transparent billboard sorting.
- Far hills: faceted, overlapping canopy masses replace individual trees over
  1,400–1,600 m. Far mountain canopy follows the existing massif triangles and
  fades in at 800–1,000 m. No forest colliders or shadows are added; existing
  roadside-tree shadows are retained.
- At most 484 instance transforms per 256 m patch; one central camera callback,
  reusable frustum planes and no per-tree objects/updates. Empty/invisible LODs
  are not submitted. Instance matrices rebuild only when the streamed root moves.
- Forests share the existing bounded tile/ridge lifecycle. Background/detail
  shader windows prevent duplicate forest layers. Terrain-anchored roots, bounds
  and grove coordinates remain stable across floating-origin shifts.
- `hillForestDensity` on `AlpineEndlessRoad` adjusts additional hill coverage;
  `forestMaterial` is a build-referenced, instancing-enabled material asset.

## Fog / rendering budget

The existing URP render-graph fog feature is reused, not stacked with a second
effect. The lightweight mode integrates the exact exponential-height density
over six softly moving, noise-modulated intervals at one-third resolution.
Depth-aware reconstruction protects foreground road/tree silhouettes. The near
18 m stays clear, followed by a 55 m fade; subtle lowland mist and analytic
distance/height haze separate the hills. Rays above the mist skip noise work.
There is no temporal history, 3D simulation, full-resolution color copy or
volumetric shadow marching in lightweight mode.

The PC pipeline previously used render scale **1.5**, i.e. 2.25× native pixel
count, plus 4× MSAA. A temporary pipeline clone selects **native render scale**
only while Alpine is playing, retaining MSAA, shadows and the authored renderer
features. The prior quality override is restored on disable/unload. Shared
PC/mobile pipeline assets are not edited. The mobile pipeline is not upscaled.

An attempted outline-pass suppression was rejected during image review because
terrain visibility regressed. The original material pass configuration is
retained; terrain coverage takes priority over that speculative optimization.
Corrected hill and road views are in `ForestCaptures/`.

## Validation

All Unity invocations must include `-noaudio`; tests run in the isolated project.

- `AlpineForestValidation.Begin`: seeded clustering, batch/patch bounds, no
  colliders, independent root-height comparisons against the actual rendered
  terrain triangles, native-resolution override/restoration, compiled shaders and
  1920x1080 hill/mountain/road/fog captures.
- `AlpineStreamingPerformance.BeginGraphics1080`: accelerated drive, full
  scenery drain, 240 settled frames, measured percentage below 8.333 ms,
  hardware/render-scale/MSAA and forest draw counts. No readbacks/captures inside
  the timed phase. Editor timings are not a standalone-player guarantee.
- `AlpineForestPlayerBuild.Build` followed by the built player with `-noaudio
  -screen-width 1920 -screen-height 1080 -fullscreen 0 --alpine-benchmark
  --alpine-report <path>`: release Windows-player drive/drain timings and a
  600-frame forest-off/on comparison at the same stationary camera pose.
  Reports strict 120 FPS acceptance separately from functional streaming.
- `AlpineTougeValidation.BeginReview` and
  `AlpineMissingGroundReproduction.Check`: retained road, water, bridge,
  collision, rebase, lake-visibility and terrain-coverage regression checks.

Stop and restart Play Mode after import to regenerate streamed scenery and
apply the scene-local rendering budget.
