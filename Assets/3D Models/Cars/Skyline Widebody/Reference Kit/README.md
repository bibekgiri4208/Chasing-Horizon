# Skyline — reference widebody bake

Reference: Blue Widebody Skyline Kit Reference Sheet.png. A Skyline-specific baked visual assembly; stock prefab, source art and physics are unchanged.

## Mesh checks

- Removed 8 stock wing/stand/exhaust/low-reflector islands (634 triangles) by connectivity; no trunk cuts or stand stumps.
- Skyline - fitted widebody base shell: 10,468 vertices, 5,325 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Retained original panel ink 0: preserved shader-expanded line streams; removed stock outlines in replaced panels.
- Retained original panel ink 1: preserved shader-expanded line streams; removed stock outlines in replaced panels.
- Skyline - retained round tail lamps: 928 vertices, 388 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Front Left Riveted Fender: 2,468 vertices, 1,072 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Rear Left Riveted Fender: 2,460 vertices, 1,072 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Left Skyline Side Skirt: 78 vertices, 36 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Front Right Riveted Fender: 2,466 vertices, 1,072 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Rear Right Riveted Fender: 2,456 vertices, 1,072 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Right Skyline Side Skirt: 78 vertices, 36 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Front bumper: source-contoured fascia, tapered widening, retained atlas detail and an undisturbed upper seam.
- Skyline Front Bumper - Deep Intakes and Amber Markers: 3,230 vertices, 1,399 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Skyline Front Splitter: 154 vertices, 64 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Skyline Twin Louver Vented Hood: 4,170 vertices, 1,700 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Rear bumper: source-contoured fascia, tapered widening, retained atlas detail and an undisturbed upper seam.
- Skyline Rear Bumper - Quad Exhaust Cutouts: 1,283 vertices, 696 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Skyline Five Fin Rear Diffuser: 224 vertices, 96 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Skyline GT Wing - Cobalt Endplates: 552 vertices, 236 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Skyline Quad Hollow Exhaust: 2,064 vertices, 984 triangles; normals, winding, UV0/UV1 and finite-data checks passed.

- Fit checks: 13 parts; all part triangles clear four conservative tyre cylinders (2 mm tolerance); minimum measured radial margin 0.00838.
- Minimum kit-to-road clearance: 0.02896 units; tyre contact patches remain the lowest geometry.

## Inspection

Open `Skyline Widebody - Inspection.prefab` in Prefab Mode. `Skyline Widebody Kit.prefab` contains 13 separately reusable part prefabs. Six native Unity renders are in `Previews/`.
Front/rear axle: (0.46400, 0.19268, 0.79800) / (0.47700, 0.19268, -0.80200); tyre radius 0.19863. Front flares +0.096; rear flares +0.112. Widened visual stance only; unchanged wheel meshes.
Cobalt coachwork, faceted bolt-on arches with dark gaskets and metal fasteners, rectangular amber markers and deep intakes, splitter stays, twin recessed louver vents, extended skirts, five-fin diffuser, four bored exhaust tips and a cambered GT wing with blue endplates.
Original cabin, glazing, door creases, upper grille, headlights and round rear lamps retained. Original wing and single pipe removed only from the derived shell. UV0 uses existing palettes; UV1 is an unwrapped secondary atlas. No runtime mesh generation.

## Garage

Available under **Garage → Skyline → Customize → Body Kit → Riveted Widebody**.
Factory/Widebody preview, apply, cancel and saved choices use the same controls as the Red Coupe.
Paint follows the kit's blue panels; dark trim, metal, lights and exhaust retain their original materials.
The saved kit is fitted on Track and Alpine Endless, including the widened visual stance and four afterfire outlets.
Factory restores the exact stock shell, panel ink, brake lenses, wheels and single exhaust outlet.

`Assets/Resources/Garage/SkylineWidebody.asset` references the baked kit. Its garage body mesh is converted once to the imported Body's local scale; live transforms and vehicle prefabs are never rewritten.
After baking a replacement kit, refresh its connection with **Tools → Chasing Horizon → Connect Skyline Body Kit**.

Integration validation: `SkylineBodyKitValidation.Run` in an isolated batch-mode project covers all eight paint options, preview/apply/cancel, mouse cards and keyboard/gamepad navigation, independent car saves, exact Factory restoration, controller/brake-light retention, four aligned exhaust emitters, and scene loads on Track and Alpine Endless. The runtime shell bounds are checked against this inspection assembly to verify the imported-body scale conversion.
