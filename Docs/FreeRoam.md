# Free Roam — Sakura Island

Choose **Play → Free Roam** to start in the left lane by the fishing harbour.
The 3.98 km coastal highway connects the village, mountain switchbacks,
two hill climbs and the 1.31 km lakeside circuit. Take the lake bridge to
the islets or follow the quay to the three piers. **Pause → Map** shows
the roads, harbour, lighthouse and car heading. North is up.

**R / gamepad Select** recovers to a recent supported road position. You can
drive across fields, beaches and the submerged shelf. The world resets the car
only below −25 m or beyond ±768 m on either horizontal axis. **Restart** returns to the
harbour. **Esc / Start** opens the pause menu. **Camera** switches between
cockpit and chase view. **V / gamepad Y** toggles free look.

## Scene view

Open `Assets/Scenes/Free Roam.unity`. Under **Tools → Chasing Horizon →
Free Roam**, choose **Frame Harbour** or **Frame Island**. A temporary
preview builds automatically. **Clear Preview** and **Rebuild Preview**
manage it manually. Preview meshes are hidden from the Hierarchy and excluded
from scene saves. Trees and grass are drawn for the Scene view camera. The preview
clears before Play mode, when the game generates the driveable version.

## Editing the island

- `Assets/Scripts/FreeRoam/IslandLayout.cs`: traced spline knots in pixels
  from the 1653 × 952 island illustration. The assumed scale is 1.25 m per
  pixel. Elevations are authored in metres. Grade ramps follow cumulative
  distance through connectors and flatten at junctions and summits.
- `Island.cs`: coastline, lake, grading and terrain shape. On steep ground,
  a main rock spur branches into smaller tapered ribs. The same heights
  drive the rendered surface, collision and plant placement. Eight directions
  of horizon samples estimate sky occlusion on the terrain worker.
- `IslandRoads.cs`: pavement, shoulders, centre paint, barriers and bridge.
  Four strips across each climb limit twisting in pitched hairpins.
  `SetStone` checks road clearance, spacing and slope for each roadside
  and tidal rock, then sinks its base into the terrain.
- `IslandLandmarks.cs`: individual harbour buildings, boats, lighthouse,
  rocks and water. `Assets/Shaders/IslandTide.shader` uses seabed depth
  to shade the shallows and animate the surf.
- `IslandTerrain.cs`: 144 tiles cover a 1,536 m square with a 2 m grid on land. Streaming
  reuses the visible meshes for collision with up to 190 m of lookahead.
  Deep seabed tiles skip rendering and retain streamed collision.
  Tree, building and rock contact shading shares the terrain occlusion mask.
- `IslandGrass.cs`: a shape grammar expands each patch into fans of bent
  blades and optional flowers. Four shared meshes cover 189,766 tufts.
  Each 32 m cell is culled by distance and camera frustum. Nearby instances
  are batched by form and taper towards the draw limit (34–88 m by Effects).
- `Assets/Shaders/IslandGround.shader`: `IslandMeadow.hlsl` uses Touge's
  painted grass, three offset samples per cell, texture scale, gravel edges
  and moving sunlight. Fine grass contrast tapers over 40–180 m. Steep
  faces use a separate triplanar relief map with tilted strata and a
  grass boundary that follows the cracks. The same relief shades boulders.
  Terrain and foliage support URP screen-space ambient occlusion and
  directional soft shadows. `IslandFoliage.shader` approximates subsurface
  scattering with wrapped transmission and forward scattering, attenuated
  by crown density, blade height and cast shadows. Grass receives shadows;
  individual blades skip shadow casting.
- `IslandTrees.cs`: space colonization grows six reusable trees. Each bud
  attracts its nearest branch until a shoot reaches it. The number of tips
  supported by a branch sets its thickness. The near meshes include folded
  leaves and five-petal blossoms on the cherry trees. All three detail levels
  use the same branch tips, scale and fixed, alpha-tested leaf sprays.
- `IslandForest.cs`: GPU instances are grouped by variant and detail level.
  The closest meshes extend to 2.8–4.51 times the tree height depending on
  Effects. The intermediate meshes simplify the wood and omit the extra
  individual leaves and flowers. Beyond 130 m, thin twigs use two-sided
  strips and trees stop casting shadows. The renderer skips distant plants
  hidden by ridges or harbour buildings. `IslandTree.shader` uses the URP
  directional light, shadow map and the same leaf cutouts in every pass.
  Tree contact occlusion is confined to the base of the trunk.
  Trunk colliders come from a pool. **Graphics → Effects** adjusts scenery
  range, collider streaming, shadows, mist and water detail.
- `Island.SteepestGrade` checks both triangles in each terrain cell under
  the placement footprint. Maximum grades are 0.50 for trees, 0.60 for
  scrub and 0.40 for rocks, measured as rise divided by horizontal run.
- `IslandChart.cs`: pause map drawn from the road and terrain samples.

## Windows validation

[Gameplay screenshots](../Tests/FreeRoam/Headland.jpg) ·
[Sun direction comparison](../Tests/FreeRoam/SunDirection.jpg) ·
[Quay approach at 10 m intervals and straight test](../Tests/FreeRoam/Approach.jpg) ·
[Editor preview](../Tests/FreeRoam/EditorPreview.png) ·
[Release measurements](../Tests/FreeRoam/Release.txt)

One Windows release run on an RTX 3060 Laptop GPU and i7-12700H at
1920×1080 High, TAA enabled, screenshots disabled:

| Measurement | Result |
| --- | ---: |
| Full lap average | 258.4 FPS |
| Median / p95 / p99 frame time | 3.79 / 4.86 / 5.65 ms |
| Frames over 8.33 ms | 24 / 69,448 |
| Slowest lap frame | 28.99 ms |
| Mountain / summit view | 121.6 / 124.1 FPS |
| Beach / harbour view | 128.5 / 131.2 FPS |
| Menu to ready | 3.97 s |

The cause of the worst hitch is undetermined. Some stationary views also
exceeded the 8.33 ms budget, including 49 of 200 frames on the mountain.
Placement checks passed for 1,403 trees, 667 shrubs, 352 roadside rocks,
320 tidal rocks and all grass roots. The six tree variants range from
6,260–12,680 triangles near the camera to 1,292–1,442 in the far LOD.
The test checks decreasing triangle counts and comparable heights.

All 31 road sections connect to the highway (10.92 km total). All 33,003
lane probes passed. The maximum adjacent pitch change at ±1.6 m on climbs
and links was 0.31°. The Syclone stayed grounded over the 126 m hill test
and 3,975 m highway lap. Its maximum lap offset was 0.50 m at a peak
speed of 54 km/h. All ten widebody spawn checks passed. The editor preview
created 502 mesh filters, zero colliders and left the scene clean after removal.
The separate [capture run](../Tests/FreeRoam/ReleaseWithCaptures.txt)
covered the first 336 m. It also captured the same shoreline before and
after rotating the sun 180° around the vertical axis, then restored the
original direction. Physical controller and audio behaviour remain unverified.

```powershell
powershell -ExecutionPolicy Bypass -File Tests/FreeRoam/Run.ps1 -Garage -Lap
powershell -ExecutionPolicy Bypass -File Tests/FreeRoam/Run.ps1 -Captures
& Tests/FreeRoam/CompareLayout.ps1 -Reference "$HOME/Downloads/Chasing Horizon Island Drift Map.png"
```

`CompareLayout.ps1` overlays the generated `Roads.csv` centrelines on
the source illustration. The original colour at each centreline sample
matched for 3,220/3,220 highway, 2,509/2,521 mountain, 921/921 and
1,047/1,047 hill, and 1,058/1,058 lake samples. This measures colour
overlap. Neutral village streets, links and the bridge were reviewed
visually on `Overlay.png`.

The script copies project inputs into an isolated Unity project, builds a
Windows Mono player and runs with separate preferences, D3D11, 1920×1080
and muted audio. The default output is
`%LOCALAPPDATA%\Temp\opencode\HorizonRoamQA\IslandPlayer`. `Results.txt`
contains measurements, `Drive.log` the player log and `Island_Data` the
optional screenshots.

Lane probes temporarily enable all road colliders. The straight test seeds
velocity. Scenic views reposition the car. The moving coastal drive steers
from rest with virtual gamepad input and normal streaming. `-Lap` extends
that drive from the first 335 m to the full loop. `-Garage` checks the
widebody spawn, suspension and chase target for each garage car. Use
`-Development` to enable additional Unity profiler counters.
