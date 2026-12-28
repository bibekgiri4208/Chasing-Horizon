# Touge Downhill

**Play → Touge Downhill** is a finite summit-to-valley drift course. Alpine
Endless remains endless.

## Course

- Twenty-four sustained corners of at least 150°, including sixteen
  **166–174° opposite-lock bends through the middle sections**. These use
  12.5–15 m radii, tighter than the eight outside switchbacks.
- The road runs **1.64 km** with **159 m of descent**, including the last
  34 m of level runoff. The start trigger and finish line are 1.59 km apart.
- The main descent runs at **8.9–11.1% grades**. Both lanes level out at the
  parking entrance (738–747 m). The transitions on either side peak at 14.3%
  and rejoin the original grade. The last 48 m eases smoothly
  into the level finish/parking area. The summit is at 201 m and the finish
  terrace sits 6.6 m above the lake.
- Alpine's narrow **4.8 m** road with the Main menu's asphalt aggregate and
  normal map, faded rubber through the bends and dusty edges.
- Plain edge lines and slim folded steel safety rails through the descent.
  No intermediate race gates, chevrons, red/white kerbs, delineator poles or
  roadside stone blocks. The summit is unmarked; the rally paddock is at the finish.
- Rails use separate continuous, low-friction collision curtains, not individual
  post/beam collision. A collidable gravel verge supports wheels up to the rail,
  closing the trap beneath the visible beam without widening the asphalt.
  The finite course uses one rail collider: artificial collision-batch joins
  produced false transverse normals that could stop a glancing car.
- No timer, percentage, race-status or result HUD. Driving past 18 m starts the run;
  ordered invisible checkpoints prevent
  skipping directly to the finish. The valley finish completes the run and
  leaves the car controllable in the runoff; **Enter / gamepad A** restarts at the summit.
- **R / the existing recovery control** still recovers to the nearby road.
  **Esc / Start** opens the existing pause/options/exit flow.
- An open, collidable finish apron leading into the paddock, instead of the old
  cross-road end barrier.

## Rainy weather

Open **Pause → Options → Rainy Weather** to switch rain on or off. The
transition starts on resume. Each visit starts clear; restarting the descent
keeps the current weather. The sky and light change over 5 seconds. Water
builds up on the road, car and vegetation and takes up to 24 seconds to dry.

Tune **Weather Manager** on `Touge Downhill - Finite Alpine Drift Course`
for timing, lighting, fog, surface effects, wind, emission and spray. It
uses the existing Alpine volume and broadcasts wetness to shared shaders,
including newly streamed surfaces. Puddles follow the course origin and
beads follow the body panels. The rain volume follows the chase camera
without rotating with it. **Rain Parallax** controls how strongly camera
motion tilts the falling streaks. Tire spray stays in world space. Only the
rear tires kick up individual droplets. Mist requires the controller's
active drift state, so normal turns don't trigger it. During a drift the
front tires leave thin, low wisps along their path on wet asphalt.
Tune it with **Mist Per Front Wheel** and **Front Mist Opacity**.
On wet asphalt, sliding rear tires throw a narrow spray that opens into
a wider, wind-blown mist. The mist fades against the road and bodywork
using the valley fog pass's depth texture. Adjust **Drift Mist Per Rear
Wheel** and **Drift Mist Opacity** to tune it. Normal drift smoke returns
once the road dries.

## Night Mode

In Touge Downhill, use **Pause → Options → Night Mode** below **Rainy
Weather**. Resume to fade between day and night over five seconds. The
two toggles are independent: you can drive a dry night, add rain or let
the road dry under the headlights. Restarting the run keeps both settings.
Entering the map starts in clear daylight.

The course's **Weather Manager** controls moon direction and brightness,
stars, visibility, moving fog, beam scattering, bloom and emission. **Light
Distance** and **Max Scenery Lights** limit nearby spots (78 m and six by
default). Distant windows, signs and lamps use the same shared materials
as the daylight scenery. The atmosphere pass clips light beams against
the scene depth.

The driver's headlights and the nearest other running car's pair have a
separate light budget. Adjust their range, angle, dip, colour and intensity
under **Vehicle lamps**. **Tail Emission** controls the running lights;
**Night Brake Boost** scales the existing brake fade.

## Finish paddock

The road and apron meet at one shared cross-section. The shoulders widen
with the asphalt, and the slope and banking ease to zero 2.5 m before the
finish. The checker sits 1 mm above the surface and has no collider.

The red and navy finish gantry carries two FINISH signs, a braced steel crown,
signal panels and tilted floodlight arrays. Four rows of flat checks cross
the asphalt, with exposed aggregate and two worn tyre paths. Six flags use
the Main menu's `Horizon flag.mat` so the white Chasing Horizon wordmark
follows the moving cloth on both faces.

Covered spectator decks flank the gate behind reflector barriers. Beyond
the stripe, arrows lead into numbered pit shelters, two tents and a timber
race-control office. Each spectator tread has one visible top at shoe height,
with separate risers and rails. The perimeter combines the Main menu's actual
`North wall`, `Concrete pier`, `Downpipe` and `Wall light` meshes into five
batches. The lower panels sit below the lake-facing apron to keep the view open.

The walls and finish architecture share `Sakura Parking Lot.mat`. The finish
opts into distance-faded panel outlines and cel lighting via `_PaddockInk`.
Signed UVs trace each face perimeter, excluding triangulation diagonals and
the spokes of the gantry's chamfered plates.
The lot is a graded terrace with real asphalt collision and a clear central
driving aisle. The finish does not freeze the car or create a results/timer HUD.
The last switchback exits east beside a broad inlet. The waterline lies about
51 m from the checker stripe and within 30 m of the lake-facing paddock wall.
Completion accepts the full 12 m checker stripe, while the summit/checkpoint
crossings keep the narrow-road bounds and ordered-checkpoint shortcut protection.

Six parked displays reuse this project's Red Coupe, Tofu86, Porsche 911, Skyline,
Roadster and BMW M3 meshes with their actual widebody kits, wheel fitments and
existing car shaders. Display prefabs share the native mesh assets and have
static parking collision, but no driving controllers, rigidbodies, audio/effect
stacks or changes to the player's garage preferences. Course teardown explicitly
preserves their shared meshes.

The 34 spectators cheer, clap and pump their fists. Static bodies are batched.
When the driver is within 160 m, one controller updates the combined arm mesh
at up to 24 Hz. There are no per-person Animators, scripts or
physics actors. Floodlights are painted luminous fixtures, not additional
real-time lights.

## Alpine presentation and optimization

The course uses the Main menu's `Blossom Bend Afternoon` grade, warm sunlight,
three-colour ambient lighting, soft shadows and camera-scoped reflections.
`Pass Sky.mat` layers illuminated clouds over the ridges. Sun direction stays
aligned with the forest atlas. Nearby driving and parked cars cast a soft
underbody shadow on asphalt, paint and gravel. The tight tire shadows follow
the rendered wheel positions and steering, including during a slide. A wheel
that leaves the ground loses its contact shadow.
The scene reuses Alpine's atmosphere renderer, pause flow, eleven garage cars,
asphalt, meadow, rock, shrub and prop materials. The
lake has its own depth-writing material, `Assets/Touge/Valley Lake.mat`.
The chase camera uses Touge's close framing: 3.4 m distance, 1.4 m height and
60–68° FOV. It must not be pulled back to conceal scenery-design problems.
The latest reference replaces the island/snow-peak composition: one continuous
grassy mountainside rises behind/right of the road, a broad irregular lake lies
below the left-hand drop, and layered fog-softened ridges rise across the far shore.
The near downhill face keeps meadow clearings toward the water. Full tree meshes
are restricted to 32 m from the road. A thin, road-visible forest edge uses
billboards 42–175 m from the route. Its edge varies by grove, leaving pockets
of meadow between taller stands and smaller trees.
Across the water only the low bank is terrain. Three fixed arcs of painted
hill billboards sit behind it, reusing the project's Woodland spurs, Terraced
forest and Cedar heights artwork. Their separate radii give the ridges parallax
as the car descends. Their bases slope forward into the bank and their ends
curl down behind the 3D shoulders outside the coves. Both surfaces use the
same world-space canopy shading where they meet. The cards write depth for
valley lighting and have no colliders, shadow casters or individual tree instances.
The far bank has broad uneven coves and projecting headlands rather than one
nearly straight shoreline.
Dense grass is concentrated in irregular clumps along the nearby verge, using
the existing folded-blade mesh and grass material instead of transparent cards.
Small white and gold wildflowers grow on the blade tips in patches, sharing
the grass batches.
It replaces the old sparse roadside tufts and tile-wide random grass/shrubs on
Touge, rather than adding foliage across distant slopes.
The existing three-lobed Alpine bushes appear only on gentle, supported ground:
placement checks the actual collision surface at the centre and eight footprint
points (at most ~10° slope, with a tight height-spread limit), excludes road/gravel
surfaces and seats their bases slightly into the ground. Cut banks and ledges are
rejected. Grass/shrubs are prepared once in short batches, without plant colliders,
shadow casters, per-plant objects or runtime placement/raycast work.
The snow-cone background and miniature villages are no longer generated.
The primitive lookout, hillside course banners and decorative clouds
are no longer generated. The mainland follows the route's overall slope rather
than the lake's wavy shoreline, avoiding separate earth mounds around every bend.
`TougeLake.shader` draws before the volumetric pass. The lake mesh supplies
depth below the surface for the narrow band of shallows. `TougeLake.hlsl`
uses the three ridge textures and approximate arc intersections for muted
reflections, with cloud shadows, wind distortion and broken sun glints.

### Hillside areas

The [driving and aerial views](../Tests/Touge/Captures/Touge-hillside.jpg)
show the following areas, with open hillside between them:

- **High Meadow** (140 m) — drifts of red, cream and golden wildflowers.
- **Cedar Hollow** (330 m) — three cottages, a balcony lodge and a tea house
  on terraces around a maple green. Paths lead to each porch.
- **Pine Camp** (545 m) — two domes, a ridge tent and a dining fly around a fire circle.
- **Pass Parking** (735 m) — a six-bay turnout cut into the uphill bank,
  with four garage cars, two open spaces and an approach on the rail-free side.
- **[POKHARA](../Tests/Touge/Captures/Touge-pokhara.jpg)** — seven freestanding
  white letters on the open slope opposite the turnout, facing the lake.
  The 43.5 m word follows the crest. Each 7.5 m capital has beveled metal
  edges and steel braces seated on individual concrete footings. Thin ink lines
  trace the letter edges and cutouts on both the 3,282-triangle close mesh
  and the 1,072-triangle distant mesh. Only the close mesh casts shadows.
- **Sun Farm** (935 m) — paired banks of inclined photovoltaic panels
  with a central service lane and inverter cabinet.
- **Lake Lookout** (1,140 m) — a roofed timber observation tower with two
  flights of stairs and a path to a lower deck overlooking the water.
- **Lower Meadow** (1,350 m) — curved rows of purple and golden flowers.

Five smaller [wildflower fields](../Tests/Touge/Captures/Touge-meadows.jpg)
appear between these landmarks around 282, 446, 686, 1,084 and 1,248 m.
All seven meadows follow the terrain triangles. Near the car, a single batch
per field draws every flower with five petals. Beyond roughly 40 m, half the
stems remain with folded two-triangle blooms; at 62 m only a quarter remain.
The fields leave the draw list at about 100 m. These distances are measured
from each field's centre at 60° FOV and PC LOD bias 2. Unity selects the
batches per camera. There are no per-plant objects, colliders or shadow casters.
Verge grass and small garden flowers also cull by batch at about 130 m.
Player builds release the CPU mesh copies of the fields and roadside grass
and shrubs after upload. The editor keeps them for geometry and grounding checks.

The three roadside billboards show **Car Race Festival**, **Drift Queen**
and **World Tour** in downhill order. Each frame fits the full artwork from
`Assets/Images/Billboard 1.png` through `Billboard 3.png` at its native
aspect ratio (currently 8.42 × 4.21 m).

`AlpineTougeCabins.cs` grades the meadow before collision and tree placement.
`AlpineTougePaths.cs` clips footpaths against the 4 m terrain triangles.
The turnout shares the road's asphalt height and follows its exact edge
vertices. Validation checks 552 points across the road and driveway against
the parking surface with a 2 mm tolerance. Each timber footing reaches 14 cm below its lowest perimeter
sample. Editor validation checks the foundations and individual supports
against meadow collision, parked cars against asphalt, and the visibility of
each area from the chase camera.

The timberwork and canvas use cel lighting, panel ink, soft sun shadows,
ambient occlusion and moving cloud shade. The exterior ink hull uses welded
extrusion directions while the lit faces retain their flat normals. The meadow
carries baked contact shadows. `TougeHearth.shader` animates the campfire flame.
The fire pit and four chimneys emit small puffs with gentle lift and crosswind.
They share the three `ToonSmokeMesh` shapes, tire smoke material and outer ink
pass with the drift effect.

### Alpine art parity, visible ink and atmospheric depth

- The track hillside uses Alpine's painted meadow texture with cooler greens
  beneath the maples and drifting cloud shade. On steep cuts, moss gives way
  to fractured slate painted directly onto the bank in world space.
- `TougeMapleBaker` copies the menu's `Maple` and `Garden maple` positions,
  triangles and paint exactly. It blends normals and fades ink only where
  foliage sections overlap, using a baked UV mask to preserve the angular outline.
- Touge maples use the roadside shrubs' shadow, olive and sunlit colours and
  the same cel bands from `AlpineFoliage.hlsl`. Baked canopy cover in UV.y
  deepens shadows under overlapping foliage. `Scenery ink.mat` uses the
  menu's outline width up close and fades by 55 m. The trees receive
  valley fog instead of the parking lot's short-range haze.
- **Tools → Chasing Horizon → Bake Touge Maple Impostors** refreshes both
  mesh assets and `Assets/Touge/Maple Views.png` using the course sun. Eight angles
  of four maple variants include the shrub palette, inner shadows and a thinner ink line.
- Touge billboards add continuous camera-depth colouring (warmer/darker nearby,
  cooler and softly hazed farther away) and subtle crown-side shading. The original
  atlas detail is retained; Alpine's shared material keeps its default appearance.
- `TougePavement.hlsl` projects the menu's aggregate and relief in world space
  across asphalt and lane paint. Renderer property blocks keep
  the textures local to Touge. UV0 carries lateral position and route distance,
  and vertex alpha carries the smoothed turn direction. Trees and rails cast
  soft shadows directly onto the pavement.
  The finish apron shares the surface but skips the narrow road's wear pattern.
  Cloud shadows cross the road, gravel and grass together.
- Every generated tree registers a contact/cast-shadow footprint, projected in
  the sun's direction and baked into terrain vertices. This remains visible
  beyond the real shadow cascades without per-tree projectors or shadow maps.
- Valley air uses the existing 3D-noise ray marcher with 32 samples at one-third
  resolution, height-dependent density, sun-shadow sampling and depth-aware
  upsampling. Its base is 68 m with a 78 m falloff. A second broken layer
  drifts along the upper slopes. Sun shafts follow openings projected along
  the directional light. The same march reaches up to 2,650 m across the bay
  and stops at the nearest visible terrain, hill artwork or water surface.
- Rail beams and posts cast shadows. Separate dark edge-prism meshes draw the
  ink without casting a second shadow.
- Render tests disable road lighting, tree ink, hillside shading, rail ink and mist separately, saving the
  ablations and requiring visible pixel differences from the driving camera.
  Shaft tests check both sides of the waterline. `Touge-bank-left.png` and
  `Touge-bank-right.png` show where the painted hills meet the terrain.
  `Alpine-original-close.png` captures the unmodified Alpine scene for comparison.

The fixed route is generated once, never extended, trimmed or origin-shifted.
All switchbacks and the entire panorama are ready before the driver is released.
The 28-tile detailed terrain corridor is generated once; it no longer hides lower
road sections behind the endless map's moving LOD window. Distant scenery uses
coarse non-collidable terrain. Billboard placement is baked from close driving
views every 8 m: terrain-blocked trees and forest interiors behind the visible
front layer are discarded. The retained union stays resident: road-section masks
are diagnostic bake data only, never runtime switches. The old 8 m mask changes
could remove still-visible trees while drifting or crossing a hairpin.
Small 64 m batches retain conservative frustum culling, with the distance cutoff
beyond the finite course's viewing distances (1,200 m) and no billboard shadow casters.
This deliberately submits more of the small retained forest than the previous
per-section masks, rather than buying lower counts with visible popping.
No terrain is built or retired during this finite descent. Rails and verge plants
are batched; roadside maples share their mesh assets and require no update scripts.
CPU terrain visibility queries run only during preparation. Temporary
tree-shadow bake data is released afterwards.

### Rendering cost

- `AlpineForestPatch` draws visible forest billboards with GPU instancing in
  groups of up to 500. Roadside maple meshes, both dome tents and the eight
  solar racks share geometry by type. The toon and outline shaders support
  instanced transforms and per-instance paint, palette and ink settings.
  Rails, vegetation and unique props still use combined meshes. The PC renderer
  enables the SRP Batcher for compatible draws and disables dynamic batching.
- A course-local GPU test supplements the generation-time visibility pass.
  During terrain construction, each intact 4 m cell records its lowest corner.
  The minimum over a 3×3 neighbourhood bounds the ground under the full width
  of a tree card. The forest vertex shader tests five points along the ray to
  the crown and rejects the entire card in colour and depth only when hidden
  by solid ground. Road cuts and borders cannot occlude. This uses a 128×224
  RFloat texture (112 KiB), with no readback; unsupported devices skip the test.
  Unity's global GPU Resident Drawer stays off: these custom shaders and
  property blocks use regular instancing rather than DOTS instancing.
- Maple and hillside outline hulls use the `Touge Tree Ink` layer. The chase camera
  culls their bounds at the same 55 m limit used by the shader fade. The painted
  trees and their shadow casters remain on the normal scenery layer.
- Screen-size LOD groups switch distant roadside trees to the maple atlas,
  retaining their baked ground shadows. Five Cedar Hollow buildings, the
  watchtower and the viewing deck use simpler distant meshes without shadow
  casting or extruded ink. Close meshes retain full detail and soft shadows;
  collision and chimney smoke are independent of the switches.
  Parked cars use the original painted body, lights and wheels beyond the
  close-up range of the widebody kit. Farther away, the entire display is
  culled together. Its parking collision stays active.
- The lake samples the painted hills directly, so Touge opts out of URP's
  opaque colour copy. The depth resolve still covers the car, water and scenery.
- Mist keeps its original 32 sample locations. The shader skips clear intervals,
  samples ridge noise only inside the ridge layer, and stops reading shadow
  maps once visibility has faded to full light.
- The coarse backdrop omits cells fully hidden inside the fixed 28-tile corridor.
  A border of stitched cells keeps the land and water seams intact.

## Files and authoring

- Scene: `Assets/Scenes/Touge Downhill.unity`.
- Shared generator: `Assets/Scripts/Alpine/AlpineRoadPath.cs` (opt-in finite path)
  and `AlpineTougeCourse.cs` (hillside, lake and rails).
- `AlpineTougePanorama.cs`: forest coverage, hill cards and lake reflection data.
- `AlpineTougeForestVisibility.cs`: roadside population, terrain/front-layer bake
  and diagnostic view coverage.
- `AlpineTougeGuardrailPhysics.cs`: continuous rail collision and supported verge.
- `AlpineTougeVergeVegetation.cs`: grounded verge plants and wildflowers.
- `AlpineTougeFinishPaddock.cs`: finish terrace, rally architecture and displays.
- `AlpineTougeFinishPortal.cs`: stripe, gantry, floodlights and flag cloth.
- `AlpineTougeFinishStands.cs`: covered stands, walls, parking paint and pit shelter.
- `TougeFinishCrowd.cs`: bounded, batched cheering spectators.
- `TougeParkedCar.cs`: native display mesh ownership and paint.
- `Assets/Editor/TougeFinishPaddockAuthoring.cs`: render-only widebody prefab bake.
- `AlpineTougeArt.cs`: tree-footprint shadow baking and terrain/rail treatment.
- `AlpineTougeCabins.cs`, `AlpineTougePaths.cs`: site layout, grading and trails.
- `AlpineTougeLandmarks.cs`: flower fields, solar farm and signs.
- `AlpineTougePokhara.cs`: letter contours, inset faces, steelwork and footings.
- Run state/restart: `Assets/Scripts/Alpine/TougeDownhillRun.cs`.
- Scene/menu authoring: `Assets/Editor/TougeDownhillBuilder.cs`.
- Rebuild transient geometry using **Rebuild Alpine Preview** on the course.
  Rebuilding does not overwrite the scene's shared Alpine assets.
- **Rebuild Reference Touge and Lake Panorama** updates this scene's spawn,
  finite course, warm sun, valley atmosphere and close Touge chase-camera framing.

## Validation

Run `TougeWeatherValidation.Run` with graphics enabled in the isolated
project from `Tests/Touge/PrepareValidation.ps1`. It exercises the pause
toggles, compares lit and unlit road captures, swaps vehicles, checks
rain and drying, and verifies restoration of daylight. It also compares
parked cars with and without contact shadows. Look in
`Captures/Weather-*.png` for the driving and landmark views.

`Tests/Touge/Benchmark.ps1` builds an isolated Windows player and records frame
times, GPU timings and visible outline counts at 21 fixed chase-camera
positions. Each view warms up for 60 frames and measures 180 before capturing
a screenshot. Results go to `TougePlayer/TougeBenchmark.txt` and
`TougePlayer/Touge_Data/View-*.png` in the disposable project. This measures
rendering, not a timed driving run.
Pass `-CompareMeadows` to measure just the seven field views with the flower
groups off, on, on and off in the same player. This isolates the cost of
rendering the flowers while keeping the terrain and surrounding vegetation fixed.

The [meadow benchmark](../Tests/Touge/TougeMeadowBenchmark.txt) compares
the two-field and seven-field builds across four launches each in both orders.
Mean run medians were 7.170 and 7.195 ms; mean p95 times were 8.999 and
8.893 ms. The median difference changed sign with launch order. Individual
views varied more: 282 m went from 6.733 to 7.220 ms, while 24 m went from
8.333 to 7.972 ms. In the same-player comparison, the median GPU time was
7.049 ms with all seven fields hidden and 7.052 ms with them enabled.

Across the 9,040 grounded flowers, the three levels total 72,320, 17,572 and
8,936 triangles respectively, before camera culling. A 200-view frustum and
LOD estimate for the whole course dropped from 1,151,169 to 1,047,089 peak
visible mesh triangles and from 595 to 553 peak renderer submissions.

The [scenery benchmark](../Tests/Touge/TougeSceneryBenchmark.txt) compares
two launches per version on the unmarked course at the same quality settings.
The mean of the run medians moved from 6.855 to 6.815 ms, and the mean of the
95th percentiles from 8.796 to 8.533 ms. The latter varied from 7.759 to
9.307 ms on the optimized build. The largest median improvement was at 24 m
(8.285 to 7.849 ms). These results do not establish a reduction in driving hitches.

The seven landmark meshes use 17,609 triangles up close and 3,504 at distance,
excluding ink. A separate 200-view estimate at 8 m intervals reduced peak
visible mesh triangles from 1,409,512 to 1,151,338. This estimate applies frustum,
layer and LOD tests to mesh renderers before batching, excluding forest patches,
shadow passes and GPU occlusion. Validation also compares captures with forest
occlusion on and off at 24, 160, 500 and 1,142 m.

The earlier [hillside benchmark](../Tests/Touge/TougeHillsideBenchmark.txt) compares
the summit-camp build with the expanded course before removal of its start
arch and painted checks, at the same quality settings.
Across 16 views, median frame time went from 6.90 to 6.75 ms and the 95th
percentile from 15.98 to 8.02 ms. The largest changes were on the exposed
bends at 24 and 160 m. The finish approach went from 9.78 to 6.92 ms median.
The earlier [eight-view timings](../Tests/Touge/TougePlayerPerformance.txt)
and [paired views](../Tests/Touge/Captures/Touge-performance-comparison.png)
cover the previous outline and atmosphere optimizations.

`Tests/Touge/RunValidation.ps1` prepares a disposable dependency-only Unity
project with project-level audio disabled. It checks finite generation,
downhill grades, returning hairpins, straight-transfer length, route clearance,
road collision across the full course, shared shaders/assets, removal of rejected
race props, lake area/winding/UV data and basin depth, rendered water motion
and hill visibility, original foliage treatment,
visible rail ink and volumetric-mist ablations, bounded mesh/billboard populations,
bounded stable-union submissions, road-cell continuity captures, depth-colour
ablation, rail-verge support, bidirectional rail sliding across former collision batch
joins with all eleven garage chassis sizes, no far-shore trees, irregular shoreline, warm sun
and actual tree-shadow data, all garage cars,
grass/shrub placement and geometry budgets, full shrub-footprint grounding,
driving-view grass/shrub ablations,
menu navigation, real close-camera lake visibility, loading, grounded spawn, no timer UI, finish and
restart. It also saves rendered driving and overview views under
`Tests/Touge/Captures`. It never launches a second editor on the working project.
`-ArtOnly` runs layout/collision/sightline checks and the real scene captures
without presenting stale runtime results as a new run.
`-LayoutOnly` checks the actual sampled road without generating scenery. It
requires at least sixteen sustained major bends within the central 60% of the
course width, so edge hairpins alone cannot make a broad racing layout pass.
`Touge-central-corners.png` and `Touge-road-layout.png` are geometry-only plans,
not claims about environment-art quality.

`TougeForestBaseline.txt` records the previous 246,254 billboard population and
69,866 peak submitted instances in four sampled driving views.
`TougeForestOptimization.txt` records the retained population, near-road mesh
count, baked per-view maximum and measured submissions. These are instance-count
checks, not claims about measured FPS.
The earlier mask-based bake retained 786 billboards and 160 near-road mesh trees,
with 78 maximum sampled submissions. It is superseded by the denser stable-union
bake. That earlier elevation revision retained 1,029 billboards (405 within 80 m
of the road), 160 mesh trees, and 571 maximum sampled submissions; the current
report is regenerated against the steeper hillside.
`TougeVergeVegetation.txt` records grounded grass/shrub counts, triangle/batch
budgets, maximum shrub-footprint height spread and rendered ablation differences.
The current validated road verges contain 8,326 grass clumps and 47 grounded bushes,
using 122,532 triangles in 62 renderer batches, with no plant shadow casters or
colliders. All 1,017 descent collision rays, 1,911 rail-verge support probes and
88 bidirectional garage-chassis rail-slide checks pass on the shorter course.
These checks are not GPU timing or FPS measurements.
See `TougeFinishPaddock.txt` and the [finish comparison](../Tests/Touge/Captures/Touge-finish-comparison.png)
for the gate and paddock from the chase camera and above.
The finish tests check paint support, compare the flag print at two wind
phases, and render the chase view with and without architectural ink. They
check for a single visible deck face and a supporting collider at all 34
spectator positions, six native displays, 42 clear aisle probes, automatic
cheering, and a finish crossing at a 4.5 m lateral offset. No additional
driving controllers or real-time floodlights are added.

For playtesting, drift through the forest-facing turns around 50 m and 500 m,
including looking back/reversing: a road-section boundary must not toggle trees.
Brush the guardrail with either side of the car and try steering back onto the
road from the verge. Glancing contact should slide; a direct head-on impact still
stops the car normally. Automated rail-slide probes use each garage chassis box
against the actual generated collision meshes; they are not a full steering or
player-input driving test.
