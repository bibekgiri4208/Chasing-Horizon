# Alpine touge fixes

**Historical technical pass:** the user rejected this revision's drift flow and
presentation. See [DriftRevision.md](DriftRevision.md) for the corrective work.
Measurements below apply to this older implementation, not the new revision.

## Root causes

The pre-fix isolated reproduction (`AlpineRoofReproduction.Run`) measured a road
sample at distance **1851.36 m**, position **(-2.10, -12.23, 938.76)** underneath
the fixed **Y=-12** `Distant Valley Meadow` sheet. That sheet was render-only:
road collider probes passed even though the visible road/car were buried.
It has been removed, not hidden by raising the asphalt.

Other issues were structural:

- Bridges were selected after bend generation and inherited its curves/banking.
- Route heights only undulated by about 14 m on a compact repeating valley course.
- Water only changed fragment colour: no vertex waves or river/lake flow data.
  A broad depth threshold filled the banks with a mostly static white border.
- Mountains used repeated alternating high/low cross-sections and pale rock
  almost everywhere, producing spiky, washed-out silhouettes.
- Lakes were independent of road planning, with narrow banks and no scenic coast.

## Current implementation

- `AlpineLandscape.Plan` reserves straight crossings and occasional irregular
  lakes before the route is generated. World-coordinate fields are shared by
  paths, basins, vegetation, detailed tiles and distant river continuation.
  Closed shore rims also handle downhill ground below the water level, avoiding
  floating blue edges on the lower side of a basin.
- `AlpineRoadPath` links sweeping climbs, paired eased hairpins and hillsides,
  then follows a curved lakeside shelf when a lake is present. Long, quintic
  vertical approaches anticipate neighbouring regions, including at cell joins.
  Bridge samples are straight, level and unbanked.
- The asphalt offset is still **0.13 m**. Detailed terrain is graded to the route;
  the same ribbon subtraction and the same mesh are used for terrain rendering
  and collision. The outer verge meets actual terrain-grid intersections.
- Wooden decks have continuous colliders, flat shoulders, underslung beams and
  simple support piles. There are **no bridge railings or above-deck posts**.
- Water carries flow direction and river/lake type in vertex colours. Rivers
  advect highlights, caustics, ripples and broken foam downstream. Lakes animate
  at 16% of that speed and 35% of the wave amplitude. The default river wave
  height is 0.065 m; displacement fades to zero at actual shore intersections.
  Only wet triangles receive extra subdivision.
- Thin, moving swash replaces the filled white border. Depth intersections with
  real rocks and support piles produce animated foam. The existing complete
  opaque-depth resolve is reused; no reflection/refraction colour copy is added.
- Distant river banks/water continue behind the loaded tile window. Transparent
  water is partitioned at the complete window bounds, so detailed and distant
  surfaces never double-blend. River-only background geometry stays below the
  planned crossing/approaches and is included in visual-roof regression probes.
- Three overlapping mountain ranges on each side use broad coherent crests,
  saddles and spurs, slate/limestone faces and slope-dependent summit snow.
  Range bands extend beyond the 3,600 m camera distance. Distance-based blue
  desaturation supplements the lighter height-integrated atmosphere; Unity fog
  remains disabled.
- Vehicle controller, tires, suspension, powertrain and car prefabs are unchanged.
  Scene-only starting poses and the editor camera follow the new route; individual
  authored vehicle ride-height offsets are retained.

## Silent isolated Play Mode acceptance

Tests never drive the user's editor or change the laptop's system volume.
Run Unity with **`-noaudio`**. The isolated test additionally mutes/pauses its
audio listener before scene load and mutes/stops its audio sources.

1. `Tests/Alpine/Compile.ps1 -IncludeValidation`
2. `Tests/Alpine/PrepareValidation.ps1 -Destination <fresh-folder> -IncludeAlpineScene`
3. Run the installed Unity editor with:
   `-batchmode -force-d3d11 -noaudio -projectPath <folder>
   -executeMethod AlpineTougeValidation.Begin -job-worker-count 2 -logFile <log>`
4. Read `TougePlayModeResult.txt` and `TougeCaptures/` in that isolated project.

`AlpineLandscapeValidation.Run` forwards to this new Play Mode test.
`AlpineEndlessBuilder.Validate` also checks 12 deterministic route seeds,
sample/grade/tangent limits, intersections, true hairpins and level bridge spans.

The Play Mode test traverses more than 10 km for each of seeds **61423, 7 and
1021**, exercising streaming and rebases. Five lateral probes cover each sampled
road section. Renderer triangles are tested independently of physics to catch
render-only roofs, and terrain visual/collider meshes must be identical.
Actual bridge vertices must lie on a straight, level deck; all structure must
stay underneath it. Live geometry is bounded.

Extended traversal uses small deterministic teleports, with 18 short sections
driven by the real controller/physics using a virtual gamepad. Contact and
road retention are checked. This is not a claim of 30 km of continuous AI driving.
Two fixed-camera live frames verify visible water animation rather than merely
checking that a shader compiles. All test audio is suppressed.

Use `AlpineStreamingPerformance.Begin` with `-batchmode -nographics -noaudio`
for the separate 1,200-tick CPU streaming benchmark. The budget is cooperative;
individual Unity uploads/cooking/index updates can exceed it. GPU performance
and subjective handling still need target-hardware playtesting.

Earlier `Landscape*.txt/png` files are historical results from the preceding
implementation and do not establish acceptance of this revision.

## Recorded results

`TougePlayModeResult.txt` records a successful final run:

- **Three seeds / more than 30 km**, with five origin shifts per seed.
- **954** full-width road/renderer/collider probes; **57** level, straight
  bridge probes; **18** controller-driven physics episodes.
- **62,547** shoreline-edge checks and **144,360** visibly changed water pixels
  between the fixed-camera animation frames.
- Actual route elevations **−49.5 to +61.3 m**; maximum join height difference
  over 5 cm was **0.0200 m**.
- Bounded retention: 21 road chunks, 97–99 scenery tiles and 4,614–4,672 samples.

`TougePerformance.txt` records 1,200 ticks / 3,024 m: median **1.565 ms**,
p95 **1.821 ms**, p99 **2.465 ms**, maximum **4.914 ms**, four Gen0 collections
and zero coverage waits. This was a silent headless CPU check, not a GPU benchmark.

`TougeCaptures/` contains actual Play Mode renders. `PhysicsDriving.png` shows
the dynamic controller/physics episode; environment overviews use the kinematic
streaming probe for deterministic framing. `AnimatedWaterA.png` and
`AnimatedWaterB.png` show the live animation 1.4 game-seconds apart.
