# Touge Downhill

**Play → Touge Downhill** is a finite summit-to-valley drift course. Alpine
Endless and Desert Dune remain endless.

## Course

- Twenty-seven sustained corners of at least 150°, including eighteen
  **166–174° opposite-lock bends through the middle sections**. These use
  12.5–15 m radii, tighter than the nine outside switchbacks; the centre is no
  longer a shallow S-wiggle linking the ends of a traverse.
- Approximately 1.83 km of downhill road, with a gentler ~101 m descent.
- Continuously descending elevation, including around returning hairpins.
- Alpine's exact narrow **4.8 m** road, shared asphalt material/texture and vertex
  tint, inside-corner red/white kerbs (no prepainted parallel tyre stripes),
  valley-edge guardrails, short stone walls, chevrons and checkered timing gates.
- No timer, percentage, race-status or result HUD. Cross the summit line to begin;
  ordered invisible checkpoints prevent
  skipping directly to the finish. The valley finish completes the run and
  leaves the car controllable in the runoff; **Enter / gamepad A** restarts at the summit.
- **R / the existing recovery control** still recovers to the nearby road.
  **Esc / Start** opens the existing pause/options/exit flow.
- A short curved braking apron and closed end barrier beyond the finish.

## Alpine presentation and optimization

The scene reuses Alpine's authored lighting, sky, atmosphere, grade,
pause flow and all eleven garage car instances. It references the **same**
asphalt, meadow, pine, rock, prop, water and forest assets; it does not duplicate
or change those materials or the car physics.
The chase camera uses Alpine's close framing: 3.6 m distance, 1.1 m height and
60–68° FOV. It must not be pulled back to conceal scenery-design problems.
The latest reference replaces the island/snow-peak composition: one continuous
grassy mountainside rises behind/right of the road, a broad irregular lake lies
below the left-hand drop, and layered wooded ridges rise across the far shore.
The near downhill face keeps meadow clearings toward the water; billboard trees
start at least 80 m from the road, with overlapping forest stands farther away.
The snow-cone background and miniature villages are no longer generated.
The lookout, retaining walls, red course banners, boulders and wildflowers remain.
Water uses the **unchanged Alpine water shader and material**, including Alpine's
flow direction and spatial stream UVs; there is no Touge-specific water palette.

The fixed route is generated once, never extended, trimmed or origin-shifted.
All switchbacks and the entire panorama are ready before the driver is released.
The 28-tile detailed terrain corridor is generated once; it no longer hides lower
road sections behind the endless map's moving LOD window. Distant scenery uses
coarse non-collidable terrain and GPU-instanced pine billboards, with patch/instance
frustum culling, a Touge-only 3.3 km range and no distant tree shadow casters.
No terrain is built or retired during this finite descent. Rails, lookout props,
wildflowers and clouds are batched meshes, not individually updating objects.

## Files and authoring

- Scene: `Assets/Scenes/Touge Downhill.unity`.
- Shared generator: `Assets/Scripts/Alpine/AlpineRoadPath.cs` (opt-in finite path)
  and `AlpineTougeCourse.cs` (hillside, lake, gates and rails).
- `AlpineTougePanorama.cs`: billboard groves, lookout and clouds.
- Run state/restart: `Assets/Scripts/Alpine/TougeDownhillRun.cs`.
- Scene/menu authoring: `Assets/Editor/TougeDownhillBuilder.cs`.
- Rebuild transient geometry using **Rebuild Alpine Preview** on the course.
  Rebuilding does not overwrite the scene's shared Alpine assets.
- **Rebuild Reference Touge and Lake Panorama** updates this scene's spawn,
  finite course, clear atmosphere and close Alpine chase-camera framing.

## Validation

`Tests/Touge/RunValidation.ps1` prepares a disposable dependency-only Unity
project with project-level audio disabled. It checks finite generation,
downhill grades, returning hairpins, straight-transfer length, route clearance,
road collision across the full course, shared shaders/assets, all garage cars,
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
