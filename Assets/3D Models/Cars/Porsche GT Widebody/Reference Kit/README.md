# Porsche 911 - Purple GT reference kit

## Current repair: 21 parts

The original 20-part bake below has been updated in place:

- Front bumper indicator, paint and intake regions no longer overlap; duplicate
  panel returns and the lower-rail overlap were removed.
- The splitter's painted and black layers no longer intersect.
- All original glass stays in the body glass submesh. The hood no longer
  includes the small windshield fragment that rendered white.
- A dual hollow polished exhaust assembly has been added, one outlet per side,
  with diffuser clearance and matching afterfire positions. Factory restores
  the stock outlets and directions.

Existing asset GUIDs, stock car prefab, handling, wheels and brake lights are
unchanged. Verification is recorded in `Tests/Porsche/RepairResult.txt` and
`Tests/Porsche/RuntimeResult.txt`.

The hood vents additionally use single-owner rim returns and recessed liners,
with closed-thickness, separated louvers. Hood overlap regression results are
recorded in `Tests/Porsche/HoodVentsResult.txt`; the hood mesh GUID is unchanged.

- Removed 5 disconnected stock wing/mount islands from the derived shell; no doubled spoilers.
- Lower welded stock ducktail is reprofiled onto the descending engine deck; original cabin and rear lamps remain intact.
- Porsche GT - fitted base shell: 8,234 vertices, 4,422 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Retained original panel ink 0: preserved shader-expanded line streams; removed stock outlines in replaced panels.
- Retained original panel ink 1: preserved shader-expanded line streams; removed stock outlines in replaced panels.
- Porsche Front Left Riveted Fender: 4,504 vertices, 2,080 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche Rear Left Riveted Fender: 4,493 vertices, 2,080 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche Left Striped Side Skirt: 136 vertices, 60 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche Left Stacked Canards: 56 vertices, 24 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche Left Quarter Cooling Louvers: 268 vertices, 108 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche Front Right Riveted Fender: 4,488 vertices, 2,080 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche Rear Right Riveted Fender: 4,482 vertices, 2,080 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche Right Striped Side Skirt: 136 vertices, 60 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche Right Stacked Canards: 56 vertices, 24 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche Right Quarter Cooling Louvers: 268 vertices, 108 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche GT Front Bumper: 1,666 vertices, 734 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche GT Braced Front Splitter: 844 vertices, 384 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche GT Vented Hood: 3,213 vertices, 1,296 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche GT Rear Bumper and Red Rain Light: 984 vertices, 440 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche GT Five Fin Diffuser: 168 vertices, 72 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche GT Cambered Wing: 72 vertices, 32 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche GT Open Truss Wing Stands: 576 vertices, 240 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche GT Striped Wing Endplates: 168 vertices, 72 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche GT Red Tow Hook: 408 vertices, 204 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Porsche GT Optional Roof Vent: 96 vertices, 48 triangles; normals, winding, UV0/UV1 and finite-data checks passed.

- Fit checks: 20 parts; all part triangles clear four conservative tyre cylinders (2 mm tolerance); minimum measured radial margin 0.01964.
- Minimum kit-to-road clearance: 0.03000 units; tyre contact patches remain the lowest geometry.

20 native modular parts (optional roof vent supplied but not fitted). Deep purple paint, riveted wide arches, amber indicators, three front ducts, braced splitter, two canards per side, central hood louvers and four pins, quarter cooling louvers, twin lavender skirt/wing stripes, red tow hook/rain light, five-fin diffuser, high cambered GT wing with open truss stands.

Garage > Porsche 911 > Customize > Body Kit > GT Widebody. Factory restores stock. Existing paints remain available. Original wheels, glass and working rear lamps retained; collision, handling and source prefab are unchanged.
