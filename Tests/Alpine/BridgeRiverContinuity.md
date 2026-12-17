# Bridge joints and river continuity

## Reproduced causes

- The ordinary road cut is wider than the bridge cut. Its 3 mm overlap extended
  into the bridge bank, removing terrain beyond the end of the land verge.
  There was also an unsealed height difference below the verge's end face.
  The first bridge reproduced **32 uncovered probes out of 96** around its ends.
- The coarse backdrop did not reliably sample the narrow riverbed. Across
  401 centreline probes over 3.2 km, **18 had no water geometry**.
- A separate ridge mesh ignored the carved watershed and lay over the river:
  **347 centreline probes were blocked by opaque terrain**. Almost-zero coarse
  water depth and unbounded distant depth derivatives also made large white
  foam patches instead of a blue river.

## Correction

- Wide land cuts stop at the exact bridge boundary. A terrain-textured visual
  seal closes the small exposed verge lip without adding vertical colliders,
  changing bridge-top geometry, or altering the car's handling.
- Water/bank cells in the distant continuation use the canonical 4 m terrain
  grid, with conforming fan stitches to dry coarse neighbors and tile borders.
  Water inside the detailed-window envelope retains matching 2 m subdivisions.
- Ridges open into the same watershed, with a locally refined river valley.
  Neighboring coarse ridge chords remain welded. Forest height queries use the
  actual adaptive triangulation, not the old coarse approximation.
- Foaming depth anti-aliasing is bounded by physical bank reach; subpixel
  shoreline foam fades rather than bleaching the entire distant channel.
- Dry land remains coarse. Driving-time work retains the 1.5 ms cooperative
  streaming budget and one upload per frame. Finer ridge data is partitioned
  into bounded 3,072-vertex uploads to avoid excessive renderer counts.

## Reproduction and checks

Prepare an isolated project with `PrepareValidation.ps1 -IncludeAlpineScene`.
Run `AlpineBridgeRiverValidation.Baseline` against the original code, or
`AlpineBridgeRiverValidation.Validate` against the correction, with Unity:

`-batchmode -force-d3d11 -noaudio -projectPath <folder>
-executeMethod <method> -job-worker-count 2 -logFile <log>`

The check measures actual rendered opaque/water triangles and bridge-end
colliders; checks the adaptive forest-height sampler and detailed/far seams;
and renders both bridge joints and both river directions. Results are
`BridgeRiverBaseline.txt` / `BridgeRiverFixed.txt`, `TerrainSeamResult.txt`,
and `BridgeRiverCaptures/` inside the isolated project. It never drives the
user's open editor. These are geometry/visual checks, not an FPS benchmark.

## Recorded result

Unity 6000.7.0f1 / D3D11:

- **0/96** uncovered bridge-end probes (was 32).
- **0/401** missing, terrain-blocked or shallow/foam-prone river centres over
  3.2 km (was 18 missing / 347 blocked / 329 shallow).
- **1,142** detailed/far terrain boundary checks; zero height gap.
- **320** adaptive forest-height comparisons; maximum error **0.000040 m**.
- Both bridge ends and both river directions were rendered and reviewed;
  water shader compilation and unchanged road/deck collision checks passed.

See [baseline](BridgeRiverBaseline.txt), [corrected checks](BridgeRiverFixed.txt),
[terrain seams](BridgeRiverSeams.txt), and [corrected captures](BridgeRiverCaptures/).

There is an upfront geometry cost: isolated Editor scene opening measured
9.48 s before and 12.71 s corrected (the initial, less selective prototype was
17.65 s). This is not a player transition benchmark. Runtime startup remains
cooperative and driving-time streaming keeps its existing budget; no new FPS
guarantee is claimed.
