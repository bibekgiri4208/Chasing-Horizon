# Clustered alpine forests, valley air and 120 FPS target

## Render-quality restoration — original scale/AA, no Alpine override

At the user's request, Alpine no longer auto-adds a runtime render-budget
component. The legacy component is passive and cannot change the pipeline,
render scale or AA. The authored PC asset remains at **1.5x render scale and
4x MSAA**, with the existing camera's **High SMAA** unchanged. At 1920x1080
output, 1.5x corresponds to a nominal 2880x1620 internal render target.

Stop and restart Play Mode so any previous temporary native-resolution clone
is discarded. No road, terrain, tree, water or bridge geometry is changed by
this restoration. It is not proof that every source of temporal shimmer is fixed.

**All native-scale (1.0x) captures and FPS figures below are historical.**
They must not be presented as performance at the restored original quality.
Validation now asserts the actual authored asset, scale, MSAA and camera SMAA,
and checks that enabling a legacy budget component cannot override them.

The restored-quality forest and chase-motion checks passed; reports are
`AuthoredQualityForestResult.txt` and `AuthoredQualityMotionResult.txt`.
The newer turquoise water / evolving white bank foam implementation and
rendered evidence are documented separately in [DynamicWater.md](DynamicWater.md).
This does not constitute a fix for every road-line or tree aliasing case.

## Current direction — original open roadside and one low distant ridge

The latest user request supersedes the dense-forest redesign below:

- Preserve the **current** road layout, bends, width, elevations and bridge
  alignment. Do not restore an old road scene or old spline implementation.
- Keep the lake, river, animated water, bridge and road improvements.
- Restore the original small rolling meadow formula rather than enclosed valley
  walls/spurs. Water-carving/floodplain integration remains in place.
- Generate one original-profile distant ridge, not three overlapping layers.
  Its relief is softly limited to 105 m above the local route-height reference;
  it is not a several-hundred-metre mountain wall.
- Restore the original 42 pine attempts/tile and small pine proportions.
  Road-edge placement returns to one tree per 13 m slot, without companion pairs.
- Additional billboard trees are confined to the actual distant ridge; no added
  forest patches are generated on roadside meadow tiles. Far tree sizes are
  reduced to suit the lower hills. World-aligned baked lighting is retained.
- No raised green canopy/depth shell is generated.
- Far-tree atlas baking omits both branch-ink geometry and outline shells, using
  a temporary foliage-material clone with `_OutlinePixels=0`. Original roadside
  outlines/materials remain intact. Trilinear coverage-preserving mipmaps stay on.
  Small grouped stand impostors are a possible far LOD, not an established
  optimization: existing trees already use <=500-instance draws, and larger cards
  can increase transparent overdraw and produce slope-grounding errors.

Current-source muted checks pass: one ridge layer (sampled maximum relief
97.58 m), 429 tree roots checked against real terrain and again after rebasing,
no raised canopy/depth meshes, original 42-attempt roadside budget, and verified
outline-free atlas import metadata. Camera submissions fall from 12,392 trees at
90-degree FOV to 1,839 at 10 degrees. The chase-camera run records 192 rendered
moving frames and zero LOD-ownership reversals under its separate jitter test;
this is not a universal no-aliasing guarantee.

The retained road/water review passes >6 km, 191 road/collider probes, seven bridge
probes, four dynamic-physics driving episodes, 10,916 closed shoreline edges and
179,547 visibly animated water pixels. Missing-ground verification passes 0/46.
New captures show open rolling foreground and the single low tree-covered ridge;
no solid raised-green shell remains. The outline-free atlas and its import metadata
are copied back into the main project. Restart Play Mode to rebuild the scenery.

Current evidence:

- [Road, open roadside and lake](OpenRidgeCaptures/RoadAndLake.png)
- [Low distant hill line and river](OpenRidgeCaptures/NearbyHills.png)
- [Chase-camera sample](OpenRidgeCaptures/Drive-096.png)
- `OpenRidgeForestResult.txt`, `OpenRidgeMotionResult.txt`,
  `OpenRidgeRoadWaterResult.txt`, `OpenRidgeMissingGroundResult.txt`
- Motion recording (192 real rendered chase-camera frames, 30 fps):
  `C:/Users/Acer/AppData/Local/Temp/opencode/alpine-landscape-20261216/RestoredForestMotion/DriverMotion.avi`

`OpenRidgePlayerPerformance.txt` records the outline-free Windows player at
1920x1080, native scale, 4x MSAA, RTX 3060 Laptop / i7-12700H:

| Test | Median | p99 | Worst |
| --- | ---: | ---: | ---: |
| Drive + full scenery drain, 7,771 frames | 5.287 ms | 8.460 ms | 15.186 ms |
| Same-pose additional forest ON, 600 frames | 6.247 ms | 10.035 ms | 16.462 ms |
| Same-pose additional forest OFF, roadside retained | 4.340 ms | 6.746 ms | 10.205 ms |

The forest-on median is about 160 FPS. 7,686/7,771 drive/drain frames and
583/600 settled forest-on frames were below 8.333 ms. **Strict consistent 120+ FPS
is still not met**; occasional spikes remain. Zero road-coverage waits and zero
cold mesh builders. The last measured instanced cull/submit cost was 1.115 ms.

For comparison, the repeated rejected dense baseline measured forest-on median
6.631 ms / p99 10.559 ms, while the rejected raised-canopy experiment regressed
to 10.131 ms / p99 11.607 ms. The current median improves those measured runs,
but this is not a guarantee of unchanged performance on every frame/hardware.
All runs were muted. No tests/builds/benchmarks remain running.

Historical timing figures below do not measure this changed profile.

## Latest request — remove the rejected canopy/depth-hill layer

The solid-green raised layer shown in the user's `235747` / `235752`
screenshots is removed from both streamed hill patches and mountain bands.
The real terrain, road, water, original roadside trees and individual forest
impostors are retained. This also removes the lower-canopy surface that carried
the experimental baked tree-shadow imprints; it is not a claim that those
imprints remain visible or that dense ground coverage is still 100%.

The previous masked-coverage pass accepted a flat canopy surface and did not
establish acceptable forest appearance. Its result is withdrawn as visual
acceptance. The player benchmark before removal measured 10.131 ms forest-on
median (about 99 FPS), p99 11.607 ms; strict 120 FPS was **not met**, and it
regressed against the earlier build. The removal needs its own validation;
do not reuse those timings for the changed scene.

## Original-art restoration — validation in progress

The dense revision below was rejected by the user. Its automated passes and
performance figures are historical, not visual acceptance of the current scene.

- Original roadside pine meshes, branch ink and materials are restored. The road
  layout/width and vehicle physics are unchanged. Only the off-road hill envelope
  is relaxed farther out (100 m instead of 74 m).
- Added forest starts outside 110 m, with noise-shaped, feathered stand edges.
  Coordinate-hashed minimum-distance rejection replaces the visible jittered
  rows. A smooth local grove field varies stem separation (2.6–4 m) so crowns form
  irregular groups, while stand-scale age drives height. Small understory trees
  are occasional, rather than every tree having an unrelated random size.
- The separately invented 66-triangle pine is removed. Additional hill trees are
  two-triangle, eight-view impostors baked from the original pine/material/ink,
  with four crown variants, coverage-preserving mipmaps and smooth view blending.
  The atlas is a normal, referenced project asset; baking is not a runtime step.
- Distant impostors and canopy meshes do **not** enter real shadow maps.
  Terrain vertices carry softly varied forest-floor occlusion; lower crowns have
  restrained baked-style darkening. Lower canopy vertices additionally carry
  soft, tapered tree-shadow imprints projected along the scene sun direction,
  using actual seeded roots and heights. Neighbour root samples cross patch
  borders, avoiding tile-shaped shadow seams. Binning, scratch-list reuse and
  cooperative bake slices keep this a streamed CPU bake, not an extra per-frame
  shadow pass, per-tree shadow object or shadow-map caster. Very far canopy uses
  softer directional mass shade. This is a stylized approximation, not accurate
  dynamic projected shadows. `BakedTreeShadowsOff.png` provides the same-pose
  comparison with that vertex payload disabled.
- Connected, low-relief lower crowns close gaps beneath distant silhouettes,
  instead of leaving bright grass holes between clusters. This layer grows from
  below terrain over 80–130 m, stays outside the original roadside buffer and
  follows the same stand/edge fields. It is no longer a grid of pointed mounds.
  Added distant foliage gently converges toward a common stand palette and haze;
  nearby original materials are untouched.
  Impostor view selection is world-aligned: applying random stem yaw to a lit
  atlas had also rotated its baked sunlight, creating the rejected random
  yellow-tree/dark-green-tree alternation. Shape/height variants remain, without
  randomizing the baked light direction.
- No screen-space LOD stipple. Whole-tree visibility has a four-metre hysteresis
  on either side of its threshold. The continuous lower canopy is already
  present beneath the last impostors, without an elevated circular clip edge.
- `AlpineForestMotionValidation.Begin` records the actual chase-camera component,
  not a camera placed inside the car, plus an alternating small-jitter LOD test.
  A zero-reversal result checks one cause of flicker; it is **not** proof that all
  texture aliasing, visible pops or temporal defects are eliminated.
- `AlpineForestCoverageValidation.Check` measures actual rendered forest coverage
  over a fixed distant-slope terrain ROI, with fog/post disabled, 4x MSAA and the
  production vertex/alpha/LOD paths. The diagnostic keyword is off during normal
  rendering. The target is at least 99.5% cover in that interior ROI; this does not
  excuse visible grass holes elsewhere or replace inspection of full-colour views.
- Camera submission rejects off-frustum patches and then individual crown bounds
  in intersecting patches. Fully interior patches skip redundant per-tree plane
  work. LOD seeds are cached and distance checks use squared distances.
  Instance matrices are rebuilt lazily only after view/range culling, including
  after origin shifts. Connected canopy uses native, cullable MeshRenderers.
- Background individual-tree storage is limited to +/-1,280 m (its draw range
  ends at 1,100 m); more distant mountains use only the continuous canopy.
  The coarse ground span is reduced from +/-4,608 m to +/-3,840 m, still outside
  the 3,600 m camera reach plus the route's lateral excursion. Mountain uploads
  split opposite sides and lateral blocks into smaller renderer bounds, preserving
  every visible triangle while allowing Unity's frustum culler to reject blocks.

Current C# compilation passes. Final captures, regressions and standalone
performance must be checked for this restoration; do not reuse the rejected
revision's timings as if they measured these changes. All runs use `-noaudio`.

## Rejected dense-reference revision — historical measurements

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
