# Alpine Endless

Open `Assets/Scenes/Alpine Endless.unity`, then press Play when convenient.
The existing main-menu destination and practice scene are intentionally unchanged.
The scene uses the garage's selected car, existing controls and pause menu, with
no racing HUD copied from the reference.

## Design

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
- Generated meshes are transient. Editor previews rebuild on scene load.
- Road chunks retire behind the car; scenery is a bounded tile window. A floating
  origin preserves local precision. R recovers onto the nearby road, not the
  original spawn after its road has retired.

Select **Alpine Endless - Seeded Drift Course** to adjust seed, width and scenery
density. Use its component's **Rebuild Alpine Preview** context action after
changing generation settings. Do not translate/rotate this root: generation
uses world axes. The revised default half-width is **2.4**.
`Tools > Chasing Horizon > Apply Revised Alpine Course Presentation` explicitly
updates this scene's course width, starting pose, chase framing and daylight grade.
Old prototype widths are migrated on rebuild, and Play places the selected car
on the new first bend rather than leaving it at the obsolete flat-road spawn.

## Automated checks

`Tools > Chasing Horizon > Validate Alpine Road Generator` checks deterministic
output, sample spacing, tangent continuity, full hairpins, non-intersection,
short steering transfers, path trimming and coordinate rebasing over multiple seeds.

`Tests/Alpine/Compile.ps1` compiles runtime and editor code against the installed
Unity references without interacting with a running editor.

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
