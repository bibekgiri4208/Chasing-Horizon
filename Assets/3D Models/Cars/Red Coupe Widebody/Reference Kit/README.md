# Red Coupe — reference widebody bake

Source: `Assets/Prefab/Cars/Red Coupe.prefab`. Original assets and gameplay/customization/UI systems are unchanged.
Visual-only inspection assembly; no runtime generator, vehicle scripts, colliders or physics.

## Source measurements (vehicle-local Unity units)

- Body bounds: (-0.68577, -0.13692, -1.33603) to (0.68577, 0.66295, 1.30099)
- Front axle: (0.53186, -0.00900, 0.79800); rear axle: (0.53186, -0.00900, -0.75049); tyre radius: 0.19863
- Measured fender half-width: 0.60220; bumper half-width: 0.69020
- Measured front/rear faces: 1.20020 / -1.30163
- Hood: x ±0.46971, z 0.56800…1.08520; sampled directly from the source surface.

## Mesh checks

- Removed 39 separate stock spoiler/old-aero/rivet islands (1034 faces) from the derived shell by mesh connectivity, avoiding spoiler stumps or cut-out trunk holes.
- Red Coupe - fitted widebody base shell: 7,156 vertices, 4,403 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Retained original panel ink 0: preserved shader-expanded line streams; removed stock outlines in replaced panels.
- Retained original panel ink 1: preserved shader-expanded line streams; removed stock outlines in replaced panels.
- Retained original headlight lenses: 108 vertices, 48 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Front Left Riveted Fender: 2,460 vertices, 1,072 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Rear Left Riveted Fender: 2,464 vertices, 1,072 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Left Extended Side Skirt: 78 vertices, 36 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Front Right Riveted Fender: 2,458 vertices, 1,072 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Rear Right Riveted Fender: 2,460 vertices, 1,072 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Right Extended Side Skirt: 78 vertices, 36 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Front Bumper - Recessed Grille and Fog Lamps: 2,252 vertices, 996 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Front Splitter: 154 vertices, 64 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Twin Vent Racing Hood: 3,260 vertices, 1,364 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Rear Bumper - Exhaust Cutouts: 448 vertices, 192 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Rear Five Fin Diffuser: 224 vertices, 96 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- GT Racing Spoiler: 552 vertices, 236 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Quad Hollow Exhaust: 2,064 vertices, 984 triangles; normals, winding, UV0/UV1 and finite-data checks passed.

- Fit checks: 13 parts; all part triangles clear four conservative tyre cylinders (2 mm tolerance); minimum measured radial margin 0.00163.
- Minimum kit-to-road clearance: 0.02362 units; tyre contact patches remain the lowest geometry.
- Grille repair: one continuous intake liner replaces overlapping painted returns; slat caps mount inside the jambs, and the recessed backing clears the slats by more than 20 mm.

## Inspection

Open `Red Coupe Widebody - Inspection.prefab` in Prefab Mode. Individual mesh assets are in `Meshes/`; 13 independently reusable part prefabs are in `Parts/`. Six native Unity inspection renders are in `Previews/`.
UV0 intentionally uses the existing material palettes; UV1 is a non-overlapping secondary atlas. No new materials or shaders are introduced.
Front flares extend 0.096 units; rear flares 0.112 units. Mounting curves are ray-fitted to the original shell and wheel openings. The inspection copy uses a widened visual stance; stock wheel assets are unchanged.
Derived shell openings are cut only in the new mesh. Original cabin, doors, glass, headlights and rear lamps retain source geometry/materials. Hidden attachment returns have small deliberate overlaps, not floating butt joints.
