# Free Roam — Sakura Coast

Choose **Play → Free Roam** to start in the left lane by the fishing harbour.
Follow the quay north, climb to the lighthouse and pull into the marked
overlook on the left. The road descends to the beach, climbs the eastern
cliffs and bends back around the southern shore. The single paved loop is
2.08 km long and 7.1 m wide, with no inland routes. **Pause → Map** shows the harbour,
lighthouse and car heading. North is up.

**R / gamepad Select** recovers to a recent supported road position. Entering
the sea or leaving the map triggers recovery. **Restart** returns to the
harbour. **Esc / Start** opens the pause menu. **Camera** switches between
cockpit and chase view. **V / gamepad Y** toggles free look.

## Scene view

Open `Assets/Scenes/Free Roam.unity`. Under **Tools → Chasing Horizon →
Free Roam**, choose **Frame Harbour** or **Frame Island**. A temporary
preview builds automatically. **Clear Preview** and **Rebuild Preview**
manage it manually. Preview meshes are hidden from the Hierarchy and excluded
from scene saves. Trees are drawn for the Scene view camera. The preview
clears before Play mode, when the game generates the driveable version.

## Editing the coast

- `Assets/Scripts/FreeRoam/Island.cs`: clockwise spline knots (x, z, height
  in metres), banking, lookout widening and grading. The 1,024 m square
  terrain includes the submerged shelf around the coast.
- `IslandRoads.cs`: pavement, shoulders, centre paint, barriers and cuttings.
  `SetStone` checks road clearance, spacing and slope for each roadside
  and tidal rock, then sinks its base into the terrain.
- `IslandLandmarks.cs`: individual harbour buildings, boats, lighthouse,
  rocks and water. `Assets/Shaders/IslandTide.shader` uses seabed depth
  to shade the shallows and animate the surf.
- `IslandTerrain.cs`: 64 tiles retain the 2 m grid on land. Streaming
  reuses the visible meshes for collision with up to 190 m of lookahead.
  Deep seabed tiles hidden by the water skip rendering and physics.
- `IslandForest.cs`: each plant keeps one instanced 3D mesh at all distances.
  Local copies of the maples share vertices, and the renderer skips distant
  plants hidden by ridges or harbour buildings. Outlines fade with distance.
  Trunk colliders come from a pool. **Graphics → Effects** adjusts scenery
  range, collider streaming, shadows, mist and water detail.
- `Island.SteepestGrade` checks both triangles in each terrain cell under
  the placement footprint. Maximum grades are 0.50 for trees, 0.60 for
  scrub and 0.40 for rocks, measured as rise divided by horizontal run.
- `IslandChart.cs`: pause map drawn from the road and terrain samples.

## Windows validation

[Gameplay screenshots](../Tests/FreeRoam/Headland.jpg) ·
[Lighthouse approach at 10 m intervals](../Tests/FreeRoam/Approach.jpg) ·
[Editor preview](../Tests/FreeRoam/EditorPreview.png) ·
[Previous measurements](../Tests/FreeRoam/BeforeVegetation.txt) ·
[Release measurements](../Tests/FreeRoam/Release.txt)

Each column is one run on an RTX 3060 Laptop GPU and i7-12700H at
1920×1080 High with TAA and screenshots disabled. The comparison includes
the changes to planting density, terrain and water as well as tree rendering.

| Measurement | Previous coast | Revised coast |
| --- | ---: | ---: |
| Full lap average | 224.4 FPS | 307.8 FPS |
| Lap 99th percentile frame time | 6.25 ms | 5.05 ms |
| Frames over 8.33 ms | 8 / 32,024 | 6 / 43,928 |
| Slowest lap frame | 15.58 ms | 16.22 ms |
| Beach view | 174.8 FPS | 245.7 FPS |
| Harbour view | 286.0 FPS | 287.2 FPS |
| Quay straight | 285.1 FPS | 282.7 FPS |
| Menu to ready | 1.53 s | 1.68 s |

The placement check found zero violations across 870 trees, 315 shrubs,
98 roadside rocks and 144 tidal rocks. The steepest footprints measured
26.5° for trees, 30.9° for shrubs and 21.8° for rocks. The test also checks
that all rendering passes for each species use the same mesh.

The Syclone reached 54 km/h on the virtual gamepad lap, stayed within
0.76 m of the centre line and recorded no airborne frames. All 4,812 road
probes and all ten vehicle spawn checks passed. The editor preview created
227 meshes, no colliders, and left the scene clean after removal.
The separate [capture run](../Tests/FreeRoam/ReleaseWithCaptures.txt)
covered the first 336 m. Physical controller and audio behaviour remain
unverified.

```powershell
powershell -ExecutionPolicy Bypass -File Tests/FreeRoam/Run.ps1 -Garage -Lap
powershell -ExecutionPolicy Bypass -File Tests/FreeRoam/Run.ps1 -Captures
```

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
