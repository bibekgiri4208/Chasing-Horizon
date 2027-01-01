# Free Roam — Sakura Island

Choose **Play → Free Roam** to start in the left lane by the fishing harbour.
The 3.98 km coastal highway connects the village, mountain switchbacks,
two hill climbs and the 1.31 km lakeside circuit. Take the lake bridge to
the islets or follow the quay to the three piers. **Pause → Map** shows
the roads, harbour, lighthouse and car heading. North is up.

## Exploring the harbour

[Town overview and street-level screenshots](../Tests/FreeRoam/HarbourTown.jpg)

Drive north from the start for the fish market and ramen shop opposite the
middle pier. At the next cross street, turn inland and take the first left
for the timber residence, Mugi Bakery and Minato Hotel. The clock tower marks
Harbour Hall, one block farther east. To find Sakura Park, take the street
east from the starting junction and turn left at the fountain block. Follow
the southern streets past garden cottages and A-frames to the farm stand,
dairy and barley fields. The garages beside the mountain road mark the turnoff
to the west pass.

Blue **P** signs mark four public car parks: by the start, north of Harbour
Hall, in the southern neighbourhood and near the mountain road. Each has a
central driving aisle, a covered row and ten empty spaces. To place vehicles,
use the carport's local coordinates: the two rows are at X = ±5.89 m, with
Z = −6.28, −3.14, 0, 3.14 and 6.28 m. The asphalt is at local Y = 0.
The seven-metre aisle runs along Z. Buildings and ticket machines are exterior scenery.

**R / gamepad Select** recovers to a recent supported road position. You can
drive across fields, beaches and the submerged shelf. The world resets the car
only below −25 m or beyond ±768 m on either horizontal axis. **Restart** returns to the
harbour. **Esc / Start** opens the pause menu. **Camera** switches between
cockpit and chase view. **V / gamepad Y** toggles free look.

## Driving

Free Roam uses arcade racing controls and an automatic gearbox. **W / RT** accelerates, **S / LT**
brakes, and holding the brake for a moment after stopping selects reverse.
Press the accelerator to brake out of reverse and pull away. Steer with
**A/D** or the **left stick**. The arrow keys also work.

You can keep the accelerator down while steering. Small stick movements
give finer corrections at speed. Tight turns and tyre slip scrub speed.
The brake trigger controls pressure; a full key press builds pressure over
about 0.11 s. Heavy braking leaves less grip for cornering. Holding both
pedals gives priority to braking.

**To drift**, steer above 16 km/h and tap **Space / B / Circle**. Let go of
the handbrake and keep steering under power to hold the slide. Steer the
other way to link turns. Straighten up or lift off the accelerator to regain
grip. Use less throttle to reduce the slide angle. The same steering and
drive forces apply throughout a slide, with the garage car's automatic
countersteer and direction transfer. On pavement, the smoke has a thicker black outline for visibility
in motion. Grass and gravel keep their own off-road effects.

The Free Roam chase camera uses **Fast Field Of View** (68°) at all speeds.
The camera and aim point share a pivot so accelerating and braking keep
the same framing. The scene places the camera 2.9 m behind the car and
1.1 m above its origin. The view follows road grade and turns smoothly
with the car, blending towards the direction of travel in a slide.
It follows jumps and drops with up to 4 cm of suspension smoothing on
the ground. Obstacle avoidance can still shorten the camera arm.
The cockpit keeps its own fixed field of view. Its dashboard and eye
follow the chassis together, so the exterior body spring and simulated
head movement do not shake the view.

Free Roam has no speed-dependent motion blur or camera shake. Gear changes
move the car body independently of the chase camera.

In `Free Roam.unity`, **Garage Car Selection → Free Roam Car Controller**
sets forward and reverse acceleration, hill assist,
braking, steering response and high-speed turn rate. Reverse engages after
0.18 s near rest and tops out at 34 km/h. Steering responds faster at low
speeds. Hill assist offsets 82% of uphill gravity at full throttle, with
extra support when starting on a slope in either direction. Grass and
gravel reduce acceleration and grip, with rolling resistance increasing
as the car picks up speed. All ten cars share these settings and use the
garage chassis's suspension, wheel contacts, body motion, input and recovery.

`FreeRoamPowertrain.cs` uses `DragRace.FactoryDrive` for the same
[engine profiles and gear sets](../Tests/DragRace/README.md) as Drag Race.
Each car keeps its own idle, redline, final drive and saved engine upgrade.
Forward speed depends on top-gear ratio, final drive, tyre size and redline.
At full throttle the Skyline shifts into second at about 69 km/h, third
at 112 km/h and fourth at 156 km/h. RPM rises as the clutch takes up.
Torque, boost, gearing, mass and tyre radius shape acceleration within
an arcade driving range. Each upshift briefly reduces pull and eases it
back in. The rear rises during the cut and squats on engagement, within
the existing wheel-arch limits. Lifting off holds the gear while the
engine brakes the car. The gearbox can downshift as speed falls or
upshift to protect the engine at redline.

The Free Roam mix emphasizes exhaust pulses, varies successive firings
and reduces mechanical noise and sustained compressor whine. The mixer
follows the car's RPM, throttle, load, shaft speed and boost. Intake sound
decays on lift without adding drive force. The Red Coupe and Skyline retain
the RB26DETT shift timings and downshift blip. At full throttle they shift
at 7,600 RPM, closing the throttle for the first 72% of a 270 ms upshift.
Under boost this produces a short release. A sudden lift gives longer
compressor flutter.

After a hard pull, a high-RPM upshift or a quick lift can produce a brief
exhaust flame. A shift has a [short crack](../Assets/Audio/Afterfire%20Shift.wav);
a lift has a [lower pop](../Assets/Audio/Afterfire%20Lift.wav). The handbrake
cancels pending ignition, including when the driver lifts to enter a drift.

## Driving through water

[Whitecaps, waterline and underwater view](../Tests/FreeRoam/Tide.jpg) ·
[Deep seabed before and after](../Tests/FreeRoam/Seabed.png) ·
[Harbour water and trees](../Tests/FreeRoam/Harbour.jpg) ·
[Wake and spray captures](../Tests/FreeRoam/Water.jpg) ·
[Water test results](../Tests/FreeRoam/Water.txt)

In `Free Roam.unity`, select **Free Roam - Sakura Island** and expand
**Free Roam World → Vehicle Water**.
These settings cover the island's sea and lake for the selected garage car.
The other maps keep their existing water and handling.

- **Full Depth** sets the depth in metres where tyre resistance reaches
  its maximum. **Acceleration**, **Traction** and **Steering** are the
  remaining fractions at full immersion (80%, 80% and 87% respectively,
  before surface penalties). **Enter Time** and **Exit Time**
  smooth the response in seconds. Forward, sideways and vertical drag
  act as accelerations with a shared deceleration limit.
- **Full Spray Speed** and **Full Impact Speed** are in m/s. The first
  controls moving spray and the second controls splashes on landing.
  **Turn Boost** raises spray on the outside of a turn. Spray tapers off
  as the roof submerges. **Splash Size** sets the scale of the translucent
  sheets near the wheels. **Drop Size** controls the smaller airborne
  droplets. Both use a single particle pool.
- **Patch Metres** and **Resolution** default to a 36 m square and 512²
  texels. A larger area keeps more of a fast wake visible; a higher
  resolution keeps narrow crests sharp. Set resolution and particle
  budget before entering water. **Wake Life**, **Ripple Life** and
  **Ripple Interval** are seconds. **Wake Spread** controls the V angle.
- **Amphibious** defaults to off. Enabling it applies lift and damping
  at the four suspension corners and adds pedal-driven thrust and speed-
  dependent rudder steering. **Draft** measures immersion below the hull
  at full lift; set **Buoyancy** above 1 to float. The ordinary cars
  continue to drive on the submerged terrain. Use **R** to recover.

`IslandWater.cs` samples the original tide and wave equations at tyre
and chassis positions, independently of the car's own waves. `WaterTrail.cs`
stores expanding rings and wake crests in world space and draws them into
one local render texture. `IslandTide.shader` displaces the mesh with the
broad bow wave and wake. Fine ripples occupy a separate channel and bend
the surface normals and highlights per pixel. Cubic filtering smooths the
crests. Wheel ripples fade into the wake as the car picks up speed.
The texture stops updating when the last crest expires.

## Image clarity

For a pixel-for-pixel comparison with the validation captures, use a
1920×1080 player at **High** or set the Unity Game view to **1×**. Smaller
Game view zoom levels resample the preview. **Ultra** renders at 110% and
resizes the image to the display. With TAA enabled, Free Roam applies
contrast-adaptive sharpening before this resize because URP disables its
final sharpening when downsampling.

[Paving and road paint comparison](../Tests/FreeRoam/HarbourPaving.png) ·
[High-speed Skyline capture](../Tests/FreeRoam/HarbourSpeed.jpg)

`Tests/FreeRoam/Run.ps1 -Markings` captures the quay car park, quay
and shopping street pavements, a side view across the highway and the
view down the shopping street at 1080p High and Ultra.
`-PlayMode -Markings` runs the Ultra views in the editor
after the driving benchmark. Each camera settles for 24 frames before the
test measures frame-to-frame brightness changes in a strip through the
surface, first stationary and then moving 5 mm sideways and 3 mm up per frame.
The moving values include real image motion. Compare the same view and
preset between runs. Frames and `Results.txt` are written in `IslandPlayer`
for the Windows player and in the validation project root for Play Mode.
Red pixels in `*Fixed.png` and `*Moving.png` changed by more than 16
brightness levels at least once over 24 comparisons.

| Ultra moving view | RMS brightness change before → after | Changes over 16 before → after |
| --- | ---: | ---: |
| Quay paving, Play Mode | 10.32 → 1.51 | 5,304 → 1 |
| Parking, Windows player | 5.12 → 3.38 | 13,687 → 3,829 |
| Across highway, Windows player | 2.02 → 1.63 | 21 → 12 |
| Down shopping street, Windows player | 2.11 → 2.01 | 30 → 66 |

The editor baseline already included the road paint changes. The player
baseline used the original markings. In the last view, large changes
remained concentrated around the distant right kerb and background.
Stationary quay paving went from 9.69 to 0.84 RMS in Play Mode.

## Scene view

Open `Assets/Scenes/Free Roam.unity`. Under **Tools → Chasing Horizon →
Free Roam**, choose **Frame Harbour** or **Frame Island**. A temporary
preview builds automatically. **Clear Preview** and **Rebuild Preview**
manage it manually. Preview meshes are hidden from the Hierarchy and excluded
from scene saves. Trees and grass are drawn for the Scene view camera. The preview
clears before Play mode, when the game generates the driveable version.

### Harbour architecture

Choose **Tools → Chasing Horizon → Free Roam → Review Harbour Architecture**
in the Free Roam scene to centre the Scene view on Mugi Bakery. The preview
and the game use the same harbour layout.

[Waterfront decks, before and after](../Tests/FreeRoam/HarbourDecks.jpg) ·
[Building scale beside the Syclone, before and after](../Tests/FreeRoam/HarbourScale.jpg) ·
[Mugi Bakery before and after, including the driving view](../Tests/FreeRoam/MugiBakery.jpg) ·
[Apartment walk, pass junction and parking](../Tests/FreeRoam/HarbourStreets.jpg) ·
[Building and street views](../Tests/FreeRoam/HarbourBenchmarks.jpg) ·
[Junction and field views](../Tests/FreeRoam/HarbourDetails.jpg)

`Tests/FreeRoam/Run.ps1 -Architecture` builds an isolated player and saves
views in `IslandPlayer/Island_Data`. `ScaleHome`, `ScaleBakery`, `ScaleFlats`
and `ScaleWorkshop` use fixed camera positions with the player car in the lane.
The test compares entrance heights and the workshop's collision width with
the vehicle's rendered dimensions. It checks all three LODs of each shared
design for overlapping visible faces from seven directions. It also compares
16 consecutive frames from sixteen viewpoints during a slow sideways camera move at
1080p High. The two pier views and veranda use shorter camera steps for the
close foreground and pause wave motion. The `*Pan.png` files in `IslandPlayer` mark large
brightness changes in red for inspection. The checks sample camera views;
they cannot rule out shimmer at every distance or quality setting.

## Editing the island

- `Assets/Scripts/FreeRoam/IslandLayout.cs`: traced spline knots in pixels
  from the 1653 × 952 island illustration. The assumed scale is 1.25 m per
  pixel. Elevations are authored in metres. Grade ramps follow cumulative
  distance through connectors and flatten at junctions and summits.
- `Island.cs`: coastline, lake, grading and terrain shape. On steep ground,
  a main rock spur branches into smaller tapered ribs. The same heights
  drive the rendered surface, collision and plant placement. Eight directions
  of horizon samples estimate sky occlusion on the terrain worker. The same
  search gathers diffuse reflectance from the nearby ground and the slopes
  that block the sky. `IslandLight.hlsl` uses this 2 m grid, contact shade
  and the sun's colour and elevation to approximate one bounce of light on
  roads, terrain and plants. Moving objects do not contribute to this field.
- `IslandRoads.cs`: pavement, shoulders, centre paint, barriers and bridge.
  Four strips across each climb limit twisting in pitched hairpins.
  Town junctions replace the inner half of each approaching lane with a
  shared corner surface. Asphalt, edge paint and gravel follow the same
  curve, and touching centre dashes are omitted. `IslandRoad.shader` draws
  the lane markings on the road itself. It integrates both edges with a
  quadratic B-spline filter using the projected width across the stroke.
  Dashes blend towards their average coverage as their spacing approaches
  two pixels. High TAA uses pixel-centred paint coordinates; Ultra's Very
  High TAA already reconstructs the pixel centre.
  `RoadFringe`
  in `IslandMeadow.hlsl` blends worn asphalt into gravel with the same
  world-space pattern on both meshes.
  `SetStone` checks road clearance, spacing and slope for each roadside
  and tidal rock, then sinks its base into the terrain.
- `IslandTown.cs`: positions, orientations and block batches for the harbour.
  Each lot uses island illustration coordinates for its centre, with positive
  local Z facing the street. Buildings use 76% scale for homes, apartments
  and the hotel, 72% for shops and workshops, and 80% for the hall and farms.
  The Syclone measures 2.79 m long and 0.95 m high in game. The residence and
  bakery entrances, including transoms, are about twice its height. Signs,
  colliders, contact shade and planting follow the model scale. Keep the
  road edge, public parking bays and plot reservations in island metres.
  `ShoppingWalks` joins adjacent frontages into continuous paved rows
  between the thresholds and the sampled road edge.
  `IslandBuildings.cs` builds the homes, `IslandShops.cs` the shopfronts and
  promenade, `HarbourSquare.cs` the civic buildings, apartments and park,
  and `HarbourYards.cs` the carports and farms. `IslandYards.cs` lays out the
  parking bays and fields. Each 18 m square parking surface carries local
  metre coordinates and a green flag with zero alpha. The road shader
  draws two rows of six dividers at 3.14 m intervals. Keep them aligned
  with the wheel stops in `HarbourYards.cs`. The entry apron stays clear.
  Reserve the forecourt as well as the building to
  keep lamps and vegetation clear.
- `HarbourKit.cs` and `HarbourRoofs.cs` build recessed openings, stairs,
  beams and roof systems. `HarbourReview.cs` places each design with three
  shared meshes and transforms the garden planting and shade into world space.
  The quay walk has one visible mesh shared with its collider. The joints and
  drain slots are filtered in the shader. `HarbourKit.Slab` records a solid
  matching a model box. `Support` fits continuous collision under grouped
  elements such as stepping stones. `Place` transforms these once per plot
  into a single collision mesh independent of visual LOD. The architecture
  test probes the heights of steps, drives and paths, then settles the car
  on the quay and promenade and measures all four rendered tyre contacts.
  `HarbourShade.cs` stamps nearby walls, overhangs and columns into one
  half-metre R8 volume at load time. `HarbourJoinery.shader` samples it along
  the surface normal and combines it with screen-space occlusion, stepped
  sunlight and cool sky fill. The volume is independent of camera angle and
  LOD. The shader keeps the regular lighting on devices without the volume.
  World-space grain, plaster washes and staggered stone courses continue
  across panels. The two closest LODs use `HarbourInk` and welded extrusion
  normals for silhouettes, while retaining flat normals for the lighting.
  Rail and screen spacing stays fixed across these levels. During play,
  `UpdateHarbourLevels` uses the chase camera's final position, vertical field
  of view and quality bias. A 10% margin on either side of each transition
  prevents repeated mesh changes when the camera moves around a threshold.
  `AlpineMesh.FinishPanels` shares matching corners after computing the ink
  normals. The vertex count across the shared designs is 1,721,919 for
  2,384,709 indices. Beyond the reach of both ink and screen-space occlusion,
  a shared material skips the normals pass and keeps the colour and shadow passes.
- `HarbourBakery.cs` opts into a second set of finishes on the same material.
  Only Mugi uses the Touge paddock's
  three light bands, brickwork, painted siding and layered window reflections.
  The serving window is open: the lamps, shelves and bread are part of the
  generated mesh. `BakeryLane.png` and `Bakehouse.png` show the view from
  the street and the counter in the architecture run.
- `IslandLandmarks.cs`: boats, lighthouse,
  rocks and water. Streetlamps follow the local road normal in plan view
  and sit on the sampled terrain. `Floorboard` shapes the bevels on both
  pier and veranda boards. The joinery shader filters the grain and fixings
  as the boards recede. A separate, continuous road collider runs under all
  three piers. Each pier combines the visible boards, stringers, braced
  pilings, rope rails and cargo into one mesh.
- `Assets/Shaders/IslandTide.shader`: overlapping swells, a slower water-level
  cycle and two incoming breakers follow the coastline. Five directions of
  open water are sampled during generation to shelter the bays. The mesh
  uses 1 m spacing in the breaking zone and 0.5 m by the harbour piers.
  Swell displacement fades between 105 and 174 m offshore. Distant water
  retains the tide and ripples. Vehicle interaction stays within the local
  patch described above. Whitecaps form on raised swells relative to the
  current tide. The ground and water shaders share `IslandWaves.hlsl` so
  caustics fade as the water retreats. Keep the wave phases in `IslandWater.cs`
  in sync with this include so tyres meet the visible surface.
- The tide blends over the seabed at the end of the opaque queue, writing
  surface depth for the atmosphere. **Medium** and above add animated
  caustics on sunlit sand and submerged rocks. **High** and **Ultra** add
  live planar reflections near shore during play, capped at 896 and 1,280
  pixels wide respectively. The camera checks 8 m patches of the water mesh
  inside the reflection shader's 120 m range. When only part of the mirror
  can contribute, it narrows the horizontal culling bounds with a margin for
  waves and filtering. The projection and pixel density stay the same.
  The reflected camera excludes the Water and UI
  layers and draws nearby trees at their lowest detail level. Lower settings
  and the editor preview use a sky tint that varies with viewing angle.
- When the game camera crosses below the surface, `AlpineAtmosphereFeature`
  reuses scene depth after transparent effects to blend toward the local
  sea or lake colour. Visibility falls with distance and depth. The camera
  position controls immersion independently of the car.
- `IslandHorizon.cs` builds two curved mountain backdrops, 16 offshore
  island groups and eight groups of closer rocky islets in three meshes.
  The islands have submerged bases, irregular cliff shelves and continuous
  ridges. Small crowns break up the nearest skylines. `IslandHorizon.shader`
  projects a shared mipmapped canopy texture onto the slopes and uses the
  mainland rock relief on exposed limestone. Both respond to the sun. These
  islands are scenery beyond the playable area and have no colliders.
- The original `Pass Sky` and ocean share the depth-aware `AlpineAtmosphere`
  pass with the distant hills. Marine haze starts at 26 m. Low banks drift
  in the direction of the cloud shadows. On High, `IslandAir.hlsl` combines
  the 24-step distant volume with up to 12 samples of nearby air from 3 to
  54 m. The main light's shadow map determines where sunbeams pass through
  trees. Both layers use one half-resolution buffer and one depth-aware
  composite. `Assets/Settings/Island Afternoon.asset`
  controls contrast, saturation, bloom and screen-space contact occlusion
  (0.50 m radius on High and Ultra) separately from the menu and Touge. The island
  computes SSAO at half resolution on High and Ultra, using depth normals
  and a bilateral filter. The toon shaders apply most of the occlusion to
  the ambient light, keeping direct highlights readable.
- `IslandTerrain.cs`: 144 tiles cover a 1,536 m square with a 2 m grid on land. Streaming
  reuses the visible meshes for collision with up to 190 m of lookahead.
  Deep seabed tiles render only near a low or submerged camera and retain
  streamed collision.
  The camera checks the full bounds of distant scenery against the minimum
  terrain height along the view direction. These checks allow for up to
  2 m of camera travel and only affect rendering.
  `IslandVisibility.cs` runs after the chase camera. Distant ground, roads
  and plants skip the normals pass outside the 63 m ambient occlusion range.
  The cutoff accounts for camera field of view, aspect ratio and movement.
  Opaque depth still drives atmosphere and camera motion. Keep this range
  in sync with `Island Afternoon.asset` when editing the volume.
  Tree, building and rock contact shading shares the terrain occlusion mask.
  Terrain and shoulders sample a common 769 × 769 texture containing surface
  normals, occlusion and signed road clearance to keep the grass blend continuous.
- `IslandGrass.cs`: a shape grammar expands each patch into fans of bent
  blades and optional flowers. Four shared meshes cover 228,994 tufts.
  Each 32 m cell is culled by distance and camera frustum. Nearby instances
  are batched by form and taper towards the draw limit (34–88 m by Effects).
- `MenuSettings.Graphics.cs`: Free Roam uses four directional shadow
  cascades with 1536 px tiles on High and 2048 px tiles on Ultra. The
  closest cascade covers 7.5 m on both settings. The runtime pipeline
  restores the original splits and fade when leaving the island.
- `Assets/Shaders/IslandGround.shader`: `IslandMeadow.hlsl` uses Touge's
  painted grass, three offset samples per cell, texture scale, gravel edges
  and moving sunlight. Fine grass contrast tapers over 40–180 m. Steep
  faces use a separate triplanar relief map with tilted strata and a
  grass boundary that follows the cracks. The same relief shades boulders.
  Terrain and foliage support URP screen-space ambient occlusion and
  directional soft shadows. `IslandFoliage.shader` approximates subsurface
  scattering with wrapped transmission and forward scattering, attenuated
  by crown density, blade height and cast shadows. Blades follow the slope,
  colour patches and cloud shadows of the ground. Nearby grass casts shadows
  within 16 m on High Effects and 24 m on Ultra Effects with soft shadows
  enabled. Both batches use the same four meshes.
- `IslandTrees.cs`: space colonization grows twelve reusable trees and four
  shrubs with different trunk lengths, crown profiles and lean. Each bud
  attracts its nearest branch until a shoot reaches it. The number of tips
  supported by a branch sets its thickness. The near meshes include folded
  leaves on green plants and five-petal blossoms on the cherry trees.
  Sakura use blossom colours throughout the canopy. All three detail levels
  use the same branch tips, scale and fixed, alpha-tested leaf sprays.
  Each tree tip has five outer sprays and a shaded inner spray at its fork.
- `IslandForest.cs`: GPU instances are grouped by variant and detail level.
  Young trees follow established groves, with small groups of shrubs under
  the canopy. Additional planting avoids the harbour, road verges and
  exposed shore. The renderer stores each plant's transform and the combined
  bounds of its three meshes, and reuses ridge visibility for up to 1.5 m
  of camera motion. A distant grove entirely inside the camera frustum
  skips individual frustum tests. `IslandGrass.cs` keeps a list of meadow
  cells within the draw range plus 16 m. It refreshes the list after 16 m
  of camera travel or a range change and checks exact distances every frame.
  Grass and shrubs shrink around their roots as the car approaches, keeping
  leaves and blades outside the body and cockpit. The original placement
  returns as the car passes. Trunk colliders and full-size trees are unaffected.
  The closest meshes extend to 2.8–4.51 times the tree height depending on
  Effects. The intermediate meshes simplify the wood and omit the extra
  individual leaves and flowers. Beyond 130 m, only the larger forks retain
  wood, bushes use three sprays per tip and trees stop casting shadows.
  The renderer skips distant plants hidden by ridges or harbour buildings.
  `IndexWalls` groups the solid walls into 64 directions from the camera.
  The renderer tests each tree against the walls in its direction, using
  the same projected crown and trunk clearance as the full scan.
  Flowers and crops share instance batches across visible beds.
  `IslandTree.shader` uses the URP
  directional light, shadow map and the same leaf cutouts in every pass.
  Tree contact occlusion is confined to the base of the trunk.
  Trunk colliders come from a pool. **Graphics → Effects** adjusts scenery
  range, collider streaming, shadows, mist and water detail.
- `IslandNoise.hlsl`: ground, road edges and water use a shared 512 × 512
  single-channel noise texture. Smooth interpolation across the repeating
  grid uses a single bilinear lookup per octave.
- `Island.SteepestGrade` checks both triangles in each terrain cell under
  the placement footprint. Maximum grades are 0.50 for trees, 0.60 for
  scrub and 0.40 for rocks, measured as rise divided by horizontal run.
- `IslandChart.cs`: pause map drawn from the road and terrain samples.

## Windows validation

### Harbour in Unity Play Mode

Run `Tests/FreeRoam/Run.ps1 -PlayMode` on a Windows desktop. This launches
an interactive copy of Unity in the disposable project. It verifies that
the edit-mode preview draws all three piers without colliders, clears the
preview and maximizes the Game view. The test checks for a Skyline, 1920×1080, Ultra,
110% render scale, TAA, VSync off and an unlimited frame rate. It uses
separate validation preferences. The default standalone test below uses
the Syclone on High at 100% scale.

After a four-second warm-up the editor records 480 frames at the harbour,
360 each at the market, village and cape, another 480 on the return to town
and a 2.4-second drive along the quay. `Results.txt` in the validation
project contains the timings. The Game view and editor UI contribute to
these frame times. Editor layout, other open windows and GPU power limits
can change the results.

#### Chase framing and clarity

`-Markings` checks camera orientation, distance and field of view through
speed changes on the straight. It compares roadside and central edge detail
at 90 km/h with the next paused frame at the same physics step. A separate
gamepad drive checks that the body moves through upshifts and a braking
downshift while the camera pitch stays steady. The cockpit check measures
the eye and viewing angle relative to the chassis during deceleration.

With the revised controller and camera, both straight-line checks measured
0.00° rotation and FOV change. Distance varied by 2 mm in Play Mode and
3 mm in the player. No camera pitch change was measured during shifts.

| 1080p, TAA | Harbour FPS | Quay drive FPS | Quay p95 frame time |
| --- | ---: | ---: | ---: |
| Play Mode, D3D12, Ultra 110%, Skyline | 133.0 | 123.2 | 9.59 ms |
| Standalone, D3D11, High 100%, Syclone | 230.2 | 219.6 | 5.36 ms |

These are separate runs on the RTX 3060 Laptop GPU and i7-12700H. The
standalone timing run disabled audio and captures. On the editor quay
drive 87 of 296 frames exceeded the 8.33 ms budget for 120 Hz.

In the separate `-Garage -Audio -Captures` run, all ten cars passed
launch, shifts, lift-off, braking, turns and linked drifts. The Skyline's
acceleration before, during and after its first upshift was 3.79, 1.13 and
3.65 m/s². The braking test starts at 100 km/h, applies half pressure for
0.45 s and then full pressure. The cars stopped within 41.0–41.9 m with
all four wheels supported. Audio checks measure RPM tracking, peaks,
levels and turbo release. Judging the tone requires listening.

#### Earlier speed effects, paving and contact shade

Unity 6000.7.0f1, Direct3D 12, RTX 3060 Laptop GPU and i7-12700H.
The baseline includes the road paint fix. The last two runs include the
new camera effects, paving, colliders, lighting and vegetation changes.

| Play Mode view | Baseline FPS | Final FPS, two runs |
| --- | ---: | ---: |
| Harbour | 143.8 | 142.5 / 138.8 |
| Market | 137.6 | 140.3 / 134.0 |
| Village | 157.0 | 154.7 / 154.5 |
| Cape | 168.5 | 166.5 / 170.9 |
| Harbour return | 140.9 | 141.2 / 141.6 |
| Quay drive | 136.2 | 132.7 / 132.2 |

Quay drive GPU time was 5.91 ms before and 5.81 / 5.90 ms after.
The final runs had 95th-percentile frame times of 8.72 / 8.77 ms;
71 of 637 frames exceeded the 8.33 ms budget for 120 Hz. Harbour
vegetation CPU time fell from 0.81 to 0.68 ms with the same 405 plants.
The separate Direct3D 11 High player averaged 218.3 FPS at the harbour
and 214.7 FPS on the quay drive.

All 3,286 surface probes passed. The maximum tyre height error after
settling on the quay and promenade was 0.2 mm for both the Skyline in
Play Mode and the Syclone in the player. These are two static placements.
The driving test separately checks wheel support at speed.

#### Earlier timber and rendering changes

Two pairs of runs on Unity 6000.7.0f1, Direct3D 12, RTX 3060 Laptop GPU
and i7-12700H gave the following averages in FPS. Each cell lists the two
runs in order. The baseline uses the same scaled harbour before the timber
and rendering changes.

| Play Mode view | Before (FPS) | Updated (FPS) |
| --- | ---: | ---: |
| Harbour | 115.5 / 118.3 | 137.6 / 144.1 |
| Market | 116.4 / 120.5 | 142.2 / 141.2 |
| Village | 119.2 / 125.0 | 159.5 / 157.5 |
| Cape | 153.4 / 158.8 | 178.0 / 173.7 |
| Harbour return | 113.9 / 114.6 | 143.7 / 143.4 |
| Quay drive | 108.8 / 106.5 | 130.3 / 134.9 |

On the quay drive, 95th-percentile frame times fell from 10.95 / 11.53 ms
to 8.92 / 8.41 ms. Across both drives, 63 of 637 frames exceeded the
8.33 ms budget for 120 Hz, down from 424 of 518. In the second harbour
sample pair, vegetation CPU time fell from 2.53 to 0.80 ms, with 405 plants
submitted in both runs. Draw
calls fell from 1,484 to 1,368 and triangles from 3.86 to 3.79 million.
GPU frame time rose from 5.70 to 6.01 ms in that view. The largest gain
there came from reducing CPU work.

An additional run after the veranda trim fix and the edit-mode preview
check averaged 138.9 FPS at the harbour, 133.2 at the market, 143.4 in the
village and 128.8 on the quay drive. The standalone checks found no
differences from the full wall scan across 25,002 tree sightlines, no
missed reflection coverage across 4,133 visible water samples, and no
wheel-lane defects on any pier.

### Lighting and shadows

[Gameplay captures](../Tests/FreeRoam/Lighting.jpg)

Run `Tests/FreeRoam/Run.ps1 -Lighting` to time the market, shore, mountain
and lake views on all four presets. Each view settles for 0.6 seconds
before recording 300 frames. The second pass reverses preset order.
The benchmark disables captures and reports frame times and GPU timings
in the validation player's `Results.txt`. Both builds used the same
benchmark, a four-second warm-up, 1920×1080 output, the original render
scale for each preset, Direct3D 11, an RTX 3060 Laptop GPU and an i7-12700H.

| Mean frame time, 2,400 frames per preset | Before lighting changes | Updated |
| --- | ---: | ---: |
| Low | 1.61 ms | 1.48 ms |
| Medium | 2.09 ms | 1.91 ms |
| High | 4.26 ms | 3.92 ms |
| Ultra | 5.68 ms | 4.85 ms |

In a separate 336 m coastal drive on High without captures, average FPS
went from 233.0 to 252.1. Median / p95 / p99 frame times went from
4.19 / 4.96 / 5.72 ms to 3.88 / 4.53 / 5.09 ms. Each run had one frame
over 8.33 ms. Results vary by hardware and run.

### Earlier vegetation and full-lap tests

[Gameplay screenshots](../Tests/FreeRoam/Headland.jpg) ·
[Side views and offshore islands](../Tests/FreeRoam/Islands.jpg) ·
[Road edges and town junction](../Tests/FreeRoam/RoadEdges.jpg) ·
[Pier and surf sequence](../Tests/FreeRoam/Coast.jpg) ·
[Trees and shrubs](../Tests/FreeRoam/Trees.png) ·
[Sun direction comparison](../Tests/FreeRoam/SunDirection.jpg) ·
[Quay approach at 10 m intervals and straight test](../Tests/FreeRoam/Approach.jpg) ·
[Editor preview](../Tests/FreeRoam/EditorPreview.png) ·
[Release measurements](../Tests/FreeRoam/Release.txt) ·
[Before denser groves](../Tests/FreeRoam/BeforeGroves.txt)

Windows release player on an RTX 3060 Laptop GPU and i7-12700H at
1920×1080 High, native scale, TAA enabled, screenshots and audio disabled.
Each column is one run of the same 3,975 m coastal lap at a peak of 87.4 km/h.
The garage checks run after the timed lap.

| Measurement | Before | Updated |
| --- | ---: | ---: |
| Full lap average | 245.0 FPS | 262.6 FPS |
| Median / p95 / p99 frame time | 4.00 / 5.02 / 5.83 ms | 3.70 / 4.68 / 5.40 ms |
| Frames over 8.33 ms | 19 / 41,606 | 17 / 44,596 |
| Slowest lap frame | 25.21 ms | 15.77 ms |
| Mountain / summit view | 229.8 / 236.2 FPS | 283.1 / 267.4 FPS |
| Beach / harbour view | 233.2 / 248.2 FPS | 257.4 / 267.7 FPS |
| South view | 203.3 FPS | 242.8 FPS |
| Menu to ready | 4.37 s | 4.58 s |

The updated run averaged 7.2% more frames per second. In the south view
the renderer submitted 838 plants, up from 404, while draw calls fell from
602 to 450 and triangles from 3.05 to 2.40 million. Times vary between runs.
Placement checks passed for 1,966 trees, 3,067 shrubs, 352 roadside rocks,
320 tidal rocks and all grass roots. The twelve tree variants range from
4,734–9,993 triangles near the camera to 738–1,202 in the far LOD.
The four shrubs use 1,554–2,030 nearby and 166–222 far away. Tests cover
all three meshes' culling bounds, road clearance, terrain support,
70 grounded lamps and the centre of each pier. An earlier Direct3D shader
rebuild warned about potentially uninitialized values in `WetPavement`
and `DistantBlur`. The island uses dry pavement and disables distant blur.

All 31 road sections connect to the highway (10.92 km total). All 33,003
lane probes passed. The maximum adjacent pitch change at ±1.6 m on climbs
and links was 0.31°. The Syclone stayed grounded over the 126 m hill test
and 3,975 m highway lap. Its maximum lap offset was 0.86 m. All ten cars
passed widebody spawn, steering, drift and vegetation clearance tests.
The editor preview created 484 mesh filters, zero colliders and left the
scene clean after removal.
The separate [capture run](../Tests/FreeRoam/ReleaseWithCaptures.txt)
covered the first 336 m. It also captured the same shoreline before and
after rotating the sun 180° around the vertical axis, then restored the
original direction. Physical controller and audio behaviour remain unverified.

```powershell
powershell -ExecutionPolicy Bypass -File Tests/FreeRoam/Run.ps1 -Garage -Lap
powershell -ExecutionPolicy Bypass -File Tests/FreeRoam/Run.ps1 -Garage -Audio
powershell -ExecutionPolicy Bypass -File Tests/FreeRoam/Run.ps1 -Captures
powershell -ExecutionPolicy Bypass -File Tests/FreeRoam/Run.ps1 -Water -Captures
& Tests/FreeRoam/CompareLayout.ps1 -Reference "$HOME/Downloads/Chasing Horizon Island Drift Map.png"
```

`CompareLayout.ps1` overlays the generated `Roads.csv` centrelines on
the source illustration. The original colour at each centreline sample
matched for 3,220/3,220 highway, 2,509/2,521 mountain, 921/921 and
1,047/1,047 hill, and 1,058/1,058 lake samples. This measures colour
overlap. Neutral village streets, links and the bridge were reviewed
visually on `Overlay.png`.

`-Water` selects a separate test run. An invisible deck under the sea
sets wheel depth for repeatable runs with the live tide. The Syclone starts
from rest in both directions on submerged ground and on a 20° slope with
dry and submerged starts. The test also checks lake steering, the wake
texture, a vertical drop, exit, recovery and optional amphibious forces.
It checks tree placement and bounds, then switches Effects levels to verify
the reflection target changes resolution and is released on Medium.
It samples consecutive frames of a paused swell for flicker, dives under
the pier to check the rendered colour and verifies that the tint clears.
It also puts the truck on the 12 m deep seabed and moves the camera for
16 frames on High and Ultra, checking the sand beside the truck for
horizontal stripes and abrupt changes between frames.
`-Captures` adds whitecaps, the waterline, an underwater view, harbour
surf, shallows, moorings, trees, idle ripples,
a splash, the lake turn, two views of the wake and the interaction texture.

The script copies project inputs into an isolated Unity project, builds a
Windows Mono player and runs with separate preferences, D3D11, 1920×1080
and muted audio. The default output is
`%LOCALAPPDATA%\Temp\opencode\HorizonRoamQA\IslandPlayer`. `Results.txt`
contains measurements, `Drive.log` the player log and `Island_Data` the
optional screenshots.

Lane probes temporarily enable all road colliders. At village junctions,
additional probes sample the asphalt across each approach, and the apartment
footway is checked in both directions. The straight test seeds velocity.
Town checks sample the parking aisles and clearance in all 40 bays, drive the
Syclone from the highway into the nearest lot, check road clearance and
verify that planting avoids the plots. `-Captures` includes the market, car park, clock
square, shops, gardens and farms. Scenic views reposition the car. Hill climbs, descents and a 15 m
drop check camera height and the car's position in the frame. `-Captures`
includes `Skerries.png` for close views of the offshore cliffs,
`HarbourDrift.png` for checking the smoke outline, plus
`BushCockpit.png`, `BushChase.png` and `BushUltra.png` for checking plant
clearance and image clarity. The moving coastal drive steers
from rest with virtual gamepad input and normal streaming. `-Lap` extends
that drive from the first 335 m to the full loop. `-Garage` checks the
widebody spawn, suspension, chase target, engine selection and full-throttle
launch for each garage car. It also checks the change in travel direction
under full throttle on a flat test surface at 100 km/h (keyboard) and
135 km/h (gamepad), the first two upshift speeds, acceleration past
165 km/h, the reduction in acceleration on the first upshift, braking from
100 km/h, sustained drifts, direction changes and grip recovery. `-Audio`
checks mixer output and RPM at idle and, with `-Garage`, during acceleration
and lift-off. A test filter silences the engine after measuring its output.
Add `-Captures` to `-Garage -Audio` to save each car's launch, shifts and
lift-off as a mono `<car>Drive.wav` in `IslandPlayer`. Use
`-Development` to enable additional Unity profiler counters.
