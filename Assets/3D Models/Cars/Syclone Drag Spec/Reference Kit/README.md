# Syclone — Drag Spec

Reference: Syclone Drag Spec Kit.png.
- Syclone Drag Spec Fitted Shell: 9,038 vertices, 4,392 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Retained original panel ink 0: preserved shader-expanded line streams; removed stock outlines in replaced panels.
- Left Smooth Front Drag Fender: 1,158 vertices, 576 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Left Smooth Rear Drag Fender: 1,162 vertices, 576 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Left Drag Side Skirt: 76 vertices, 36 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Left Triple Side Exit Exhaust: 3,036 vertices, 1,440 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Right Smooth Front Drag Fender: 1,152 vertices, 576 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Right Smooth Rear Drag Fender: 1,156 vertices, 576 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Right Drag Side Skirt: 76 vertices, 36 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Right Triple Side Exit Exhaust: 3,036 vertices, 1,440 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Drag Square Lamp Front Bumper: 1,088 vertices, 574 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Drag Front Splitter and Alloy Rods: 522 vertices, 216 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- High Rise Hood Scoop and Hood Pins: 1,088 vertices, 472 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Low Drag Rear Bumper: 709 vertices, 336 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Paintable Cab Hatch Spoiler: 108 vertices, 48 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Exact original Syclone wheels, child rims, materials, size and stance retained. No replacement wheel meshes are fitted.

- Fit checks: 13 parts; all part triangles clear four conservative tyre cylinders (2 mm tolerance); minimum measured radial margin 0.01847.
- Minimum kit-to-road clearance: 0.04696 units; tyre contact patches remain the lowest geometry.

13 persistent body-kit parts. The four wheel-arch fenders now have closed 6 mm inner/outer shells, rolled lips and end caps, visible from behind and below with normal backface culling. The hollow hood scoop has an inner chamber, sealed rear and floor; its flange follows the actual hood, embedded 2 mm at each edge sample to avoid visible gaps. The cab spoiler is narrower (0.91 units) with a shorter front-to-back depth (0.115 units). Original wheels and stance are retained.

The wheel fenders are close-fitting stock-width arch trim, not widebody
extensions: maximum half-width is 0.588 units on both axles (previously 0.646
front / 0.668 rear). Their side-view arch band is also slimmer. Width checks
limit them to the original tire envelope plus a small lip; the wheels are not
widened, moved or scaled to fill oversized arches.

Garage > Syclone > Customize > Body Kit > Drag Spec. Eight paints, preview/cancel/apply, independent saved selection, Track and Alpine Endless. Factory restores exact meshes, wheel materials, child rims, stance and afterfire directions. No source-prefab, scene, collision or handling edits; no runtime mesh generation.

Validation passed: eight paints; six outward-facing afterfire ignition flashes;
Factory/Widebody/Drag Spec round trips; independent saves; Garage preview,
cancel, cards, keyboard and Apply; saved Drag Spec on Track and Alpine Endless.
Closed topology and consistent winding checked for all wheel-arch fenders, the
intake and spoiler. Both fender faces are verified by ray tests; hood contact is
checked along both flange sides, including between stations. Exact original
wheel meshes/materials/rim visibility/size/stance survive every Drag Spec switch.
Previews include two low rear views, a fender inner-face view and scoop underside.
Existing Syclone widebody and Peugeot kit regression tests also passed.
See `Docs/SycloneDragSpec.md` for authoring and validation instructions.
