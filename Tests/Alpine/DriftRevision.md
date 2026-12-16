# Alpine drift / landscape revision

This supersedes the presentation described in `Touge.md`. Its previous technical
pass did **not** establish good drift flow or acceptable art direction: connectors
were too straight, the valley too open, and distant river strips exposed their
rectangular edges.

## Route and landscape

- Four corner rhythms: quick transitions, held/tightening double apexes, tight
  entries with opening exits, and linked unequal bends. Consecutive groups cannot
  choose the same rhythm. Lengths, radii and direction vary deterministically.
- Two- or four-hairpin hillside sequences with unequal entry radii; straight
  corridors are limited to the actual river crossing and its short abutments.
- Lakes can occur before **or** after the main hillside sequence. Not every
  region has a lake. A continuous shared setting field blends forest cuttings,
  rocky enclosures, wooded hillsides and shorter openings.
- Nearby spurs and clustered roadside pines obstruct long valley sightlines.
  Water basins ease those hills back into broader floodplains and lake views.
  The existing world-coordinate elevation changes remain.
- Grading uses a broader, soft slope envelope rather than carving tall vertical
  mesa walls beside each road strip. Exposed sections can fall away downhill.
  Lake-facing shores keep a tree-free reveal strip; small rocks/grass remain.
- The narrow, artificially height-capped river backdrop is gone. A full
  continuation of the same landscape field is partitioned against the completed
  detailed window in both colour and depth, rather than covering the road.
- Lower, greener overlapping ranges replace the large grey walls. Exposed rock
  is restricted to steeper/higher faces; detail contrast is reduced at distance.
- Water has cleaner blue/turquoise depth colours, restrained surface variation,
  sparse foam flecks and broken shoreline swash instead of a dense lattice and
  white sine streaks. Lakes remain slower and calmer than rivers.
  Shore clipping solves the actual terrain/water intersection at river slope
  limits, rather than leaving small floating edges from linear interpolation.

Vehicle physics and the 4.8 m road width are unchanged.

## Checks

`AlpineEndlessBuilder.Validate` checks 12 deterministic seeds, geometry separation,
grades, tangent continuity, hairpins and actual straight/level bridge samples. It
also rejects non-bridge near-straights longer than 45 m, insufficient sustained
curvature, missing radius/switchback-count variety and missing landscape settings.

Use `AlpineTougeValidation.BeginReview` for a shorter, graphics-enabled Play Mode
review through 4.2 km of seed 61423, with real driving-view captures of forest,
hillside, switchback, lake and river sections. Use `AlpineTougeValidation.Begin`
for the full three-seed / 30 km streaming regression. Extended distance uses
deterministic small teleports; physics episodes are separate short controller
drives, not a continuous autonomous drift run.

`DriftLayoutResult.txt`: **30,909 samples across 12 seeds**, longest non-bridge
near-straight **35.0 m**, **73.0%** sustained curvature, **16** radius bands and
**three** observed switchback-count variants. All layout checks passed.

Always run isolated tests with **`-noaudio`**. The test also explicitly pauses and
mutes listeners/sources; production game audio is unchanged.

Current captures and results are recorded separately from historical `Touge*`
and `Landscape*` evidence. Automated passes are not a claim of final artistic
approval or a substitute for hands-on drift testing.

## Recorded regression

`DriftPlayModeResult.txt` records the successful three-seed regression:

- More than **30 km** streamed; four origin shifts per seed.
- **954** road/visual/collider probes, **20** straight/level bridge probes and
  **18** short real controller/physics episodes.
- **62,355** shoreline-edge checks; **33,317** visibly animated water pixels.
- Road elevations **−50.1 to +55.4 m**; maximum height difference across a 5 cm
  join probe **0.0381 m**.
- Bounded retention: 20–21 road chunks, 96–100 tiles and 4,926–5,271 samples.

The final lake-facing tree clearing and smaller shoreline stones are visual-only
changes after that regression; road, terrain, water and physics are identical.
`DriftReviewResult.txt` covers the final source through another 4.2 km in Play Mode.
It passed **134** road probes, **two** bridge probes, **three** physics episodes,
**8,850** shoreline-edge checks and **33,038** animated water pixels, with two
origin shifts and a maximum 5 cm join-probe difference of **0.0098 m**.

`DriftCaptures/` contains actual renders, including driver-height forest,
hillside, switchback, lake and river views. Environment framing uses a kinematic
probe; `PhysicsDriving.png` captures the real controller/physics episode.
`LowValley.png` is from the longer regression; the other frames are from the
final-source review.

`DriftPerformance.txt` is the separate final-source 1,200-tick headless CPU
streaming check: 3,023 m, median **1.577 ms**, p95 **1.963 ms**, p99 **2.790 ms**,
maximum **18.677 ms**, seven Gen0 collections and zero coverage waits. The largest
indivisible step was **17.356 ms**: the cooperative budget is not a hard cap, and
that outlier still needs profiling on target hardware. This is not a GPU or
full-game frame-rate measurement.
