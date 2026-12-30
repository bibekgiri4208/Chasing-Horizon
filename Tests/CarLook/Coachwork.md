# Car finishes and outlines

[Garage before](GarageBefore.png) · [Garage after](GarageAfter.png) ·
[Garage, Track and Touge comparisons](CoachworkComparison.png) ·
[All 26 factory and kit variants](CoachworkFleet.png)

## What changed

`CarInk.shader` previously used triangle face normals for silhouette-only wheels
and trim. Cars now use their authored normals, two softened light transitions
and view-dependent highlights. The scenery branch retains its faceted lighting.

- **Automatic** keeps body paint and glass on their existing material and
  atlas masks. Dark trim shading (`_TrimShade`, default 0.54) excludes paint
  swatches. `_CarHighlight` (default 1) scales the surface accents.
- **Graphite, Rubber, Alloy and Satin** give unpainted parts distinct responses.
  Set `_CarFinish` on a car material to opt into boundary lines without inking
  every internal facet. `_BodyDetailMask` still takes precedence. Kit builders
  reset the finish when cloning a tire material for a different part.
- The combined exterior stroke now tests and writes the camera depth buffer
  in the existing composite. This removes a full-screen depth copy and keeps
  background markings from painting over the silhouette. The interior filter
  uses neighboring ink on opposing sides to support narrow seams.
- Only normals changed in 16 native meshes: Syclone Widebody fenders, bumpers
  and exhaust; Lancer Evo Drag Spec fenders and slick; Red Coupe Drift King
  fenders. Corner-angle weighting was restricted to shallow shared edges in
  selected material slots. A vertex-buffer comparison against `44312f1`
  confirmed 10,312 changed normals and identical positions, indices, UVs,
  tangents, bounds and excluded submeshes. Custom rim walls get radial normals
  on the existing fitment cache miss, preserving flat spokes and bevels.

## Captures and checks

Unity 6000.7.0f1, Windows D3D11, RTX 3060 Laptop GPU. Both full Garage images
use the actual menu in Play Mode, Syclone factory green (0), riveted kit (1),
Triangle 5-Spoke (13), 1672×941, 55° FOV, Ultra at 150%, 4× MSAA and SMAA.
Camera position `(25.8465, 0.6660, 7.6711)`, car `(23.1369, 0.0137, 4.2865)`.
The capture copy paused drifting leaves and waited for the panel fade. The
driver and flag animate independently. Comparison panels are native-size crops.

| Garage surface, 9×9 mean sRGB | Before | After | Reference |
| --- | --- | --- | --- |
| Windshield | `#556979` | `#284c67` | `#274b66` |
| Front arch | `#5f565b` | `#4f4a52` | `#524b56` |
| Bumper | `#3c3937` | `#252628` | `#252628` |
| Door | `#2b6834` | `#2a6835` | `#276a38` |
| Tire | `#181d21` | `#11161c` | `#11141b` |

The glass and graphite are closer to the reference. The grille and fine panel
lines still look softer in the game; shallow bevels can vary at subpixel sizes.

- **Customization:** 10 cars, 26 factory/kit combinations, 208 paint applications
  and 442 wheel applications including factory restoration. The wheel suite
  also checked fitment, saves, menu previews and both driving modes. Fitted rim
  normals were checked for unit length and orientation.
- **Rendering:** front, rear and chase views; closed and raised hoods; no added
  ink on flat paint, excluded hardware or foreground walls. `ValidateExteriorOnly`
  found zero changed interior fill pixels. `CarBodyFormsValidation` now checks
  late background and foreground draws. The Mobile renderer was checked with a
  factory BMW M3 in the Windows editor.
- **Quality:** Low 70% AA off, Medium 85% FXAA, High 100% TAA and Ultra 150%
  MSAA + SMAA. `ResolutionInkValidation` measured 3.93–3.95 equivalent 1080p
  pixels at 4.5 m across 720p, 1080p, 1440p, 2160p and 2560×1080.
  See [distance and field-of-view measurements](README.md#validation).
- **Play Mode:** Track at 43.9 and 41.0 km/h, brake activation and release,
  Touge daylight and rainy night, including front headlights. The updated
  car, outline and lens shaders passed compilation. Both baseline and updated
  runs logged a Unity Editor Search indexing exception at startup.

## Timing

In the same isolated project, the median Garage camera time was **13.93 ms
before** and **13.15 ms after** (−0.78 ms, −5.6%). Each run discarded four
warm-up batches, then timed 31 batches of four `Camera.Render()` calls plus
one 1×1 readback, divided by four. The world camera rendered to a 1672×941
target at Ultra without the UI overlay. The ranges overlapped (12.80–16.24 ms
and 10.98–17.44 ms). These are editor batch timings, not gameplay FPS or a
mobile-device measurement.
