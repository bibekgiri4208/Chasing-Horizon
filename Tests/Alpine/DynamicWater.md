# Turquoise water and moving bank foam

## Implementation

- `Assets/Shaders/AlpineWater.shader` retains the current water meshes,
  actual opaque-depth intersections, stream coordinates and flow direction.
- Broad turquoise shading replaces the fine Voronoi caustic web. The water
  remains transparent enough to show its bed.
- Bright shoreline foam follows the actual banks, rocks and bridge supports.
  Its noise domain travels downstream **and deforms over time**. Rounded
  lobes surge outward; gaps open, travel and close.
- Loose surface foam drifts, stretches and dissolves. Tiny distant rafts
  fade rather than becoming a field of subpixel white sparkles.
- Bank reach is slope-limited so gentle lake beaches do not turn into
  enormous white aprons. Noise thresholds and highlights use pixel derivatives
  to soften undersampled details; this is not temporal antialiasing.
- Lake foam drifts at 28% of river speed. Water displacement remains gentle.
  All motion is multiplied by the existing animation control.

`Assets/Alpine/Alpine Toon Water.mat` exposes:

| Property | Default | Meaning |
| --- | ---: | --- |
| Shore foam reach | 1.6 m | Approximate bank reach, capped by intersection depth |
| Shore foam movement | 1 | Both downstream foam drift and shape evolution |
| Shore foam gaps | 0.55 | Breakup toward the outer edge |
| Downstream metres per second | 1.8 | Existing stream advection speed |
| Animation multiplier | 1 | Existing master animation control |

No road, bridge, shoreline or terrain geometry is changed by this shader pass.
The authored **1.5x render scale, 4x MSAA and High SMAA** remain unchanged.

## Validation

Run `AlpineWaterFoamValidation.Begin` in the isolated project with `-noaudio`.
It checks shader compilation and the authored render settings, then captures
both a real lake bank and a real river bank from stationary cameras.

Foam masks are measured by subtracting black-foam and white-foam renders at
the exact same shader time. This excludes terrain, vegetation and ordinary
water-colour animation from the coverage count. It checks repeated-time
stability, changed-time coverage, and shape evolution with `_FlowSpeed=0`
and `_WaveHeight=0` (no vertex movement to confound the foam-only check).
The latter rules out foam that only translates without changing its shape.
It also records two silent, three-second Motion-JPEG clips and six PNGs.
Diagnostic capture disables post dithering only in the isolated test.
Controlled captures use a hidden material clock because URP overwrites global
shader-time values during camera setup. Production uses game time
(`_WaterTimeOverride=-1`); the diagnostic never saves an overridden material.

`AlpineTemporalStabilityValidation.BeginFiltered` repeats the earlier
fixed-time subpixel-camera diagnostic after the water change. Its residuals
are an aliasing proxy, not proof of universally flicker-free motion.

Runtime/FPS evidence at the restored quality must be measured separately.
Earlier 1.0x benchmark numbers do not apply to this 1.5x setup.
The subsequent standalone build and launch exited 0, but produced no
`DynamicWaterPlayerPerformance.txt`. Exit status alone is not timing evidence;
that first attempt supplied no valid timing result. The completed rerun below
supersedes that missing-report attempt.

## Rendered results

`DynamicWaterCaptures/Result.txt` records the successful rerun using the
material clock (the first, global-clock attempt correctly failed motion checks).

| Actual bank | Bright foam pixels | Same-time changed pixels | After 1.2 s | Shape-only change, no drift/displacement |
| --- | ---: | ---: | ---: | ---: |
| Lake | 17,724 | 0 | 13,446 | 7,987 |
| River | 23,065 | 0 | 18,823 | 10,971 |

These are exclusive-or counts of the bright foam masks, not whole-image
colour differences. Shape-only checks disable both flow advection and vertex
displacement. They establish that the white mask evolves, not subjective
acceptance of the reference match.

Reviewed the lake and river PNGs at 20 and 22 seconds: turquoise water,
white changing scalloped edges, sparse loose patches, existing banks and
bridge retained. Previews:

- [Lake](DynamicWaterCaptures/Lake-000.png) / [two seconds later](DynamicWaterCaptures/Lake-040.png)
- [River](DynamicWaterCaptures/River-000.png) / [two seconds later](DynamicWaterCaptures/River-040.png)
- [Road and lake at restored quality](DynamicWaterCaptures/RoadAndLake.png)

The two silent three-second AVI files remain outside the source repository:
`C:/Users/Acer/AppData/Local/Temp/opencode/alpine-landscape-20261216/DynamicWaterCaptures/LakeFoam.avi`
and `RiverFoam.avi` in the same directory.

`DynamicWaterCaptures/TemporalAfter.txt` records zero meaningful same-pose
differences and nonzero subpixel-camera residuals. The lake region's residual
RMS is about 1.24/255 at the two tested offsets. The older `TemporalBefore.txt`
did not successfully lock the water phase; it is **not a phase-matched
quantitative comparison**, despite its original header. Road and tree
diagnostics remain essentially unchanged. Universal shimmer elimination is
not proven.

## Final verification — completed, no further builds

The already-completed standalone rerun produced
`DynamicWaterCaptures/VerifiedPlayerPerformance.txt` at 1920x1080 output,
1.5x render scale, 4x MSAA and High SMAA on the RTX 3060 Laptop / i7-12700H:

- Drive/drain: 7,841 frames; median 6.107 ms, p99 8.517 ms, max 49.564 ms.
  7,752 frames were below 8.333 ms.
- Settled forest on: 600 frames; median 6.016 ms (about 166 FPS),
  p99 7.999 ms, max 14.766 ms. 595 frames were below 8.333 ms.
- Zero road coverage waits and zero cold mesh builders.
- **Consistent 120+ FPS: NOT MET**, because measured spikes exceed 8.333 ms.

The missing-report launch's cause was not conclusively established. The rerun
used an explicit player working directory and added bootstrap/interruption
logging plus a 240-second benchmark watchdog. No additional EXE builds or
launches are authorized following the user's instruction.

The final **editor-only** motion check completed successfully:
`DynamicWaterCaptures/VerifiedMotion.txt`. It rendered 48 subpixel-motion
frames in three repeated 16-phase cycles with water time frozen. Returned-pose
repeat RMS was 0.008642/255 (maximum 4.995/255). Worst aligned per-region RMS:

| Region | RMS / 255 | Largest residual / 255 |
| --- | ---: | ---: |
| Road edge | 1.1442 | 27.53 |
| White paint | 3.0004 | 27.53 |
| Lake | 1.5383 | 26.28 |
| Far trees | 1.9616 | 76.12 |

This verifies repeat stability and measures remaining motion-sensitive edge
reconstruction error; it does **not** establish a flicker-free pass. The error
includes nonlinear spatial-AA reconstruction, so it is not a direct percentage
of visually flickering pixels. The dynamic foam's separate time-evolution
check passed as recorded above.

All verification jobs have finished. No further redesign, optimization, build
or player launch was started after these results.
