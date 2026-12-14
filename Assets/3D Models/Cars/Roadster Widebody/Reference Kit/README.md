# Roadster — reference widebody

Reference: Roadster Widebody Reference Sheet.png. Roadster-specific baked art; stock prefab, source meshes, scenes and physics are not edited.

## Headlight and fender update

The four overfenders now use rounded 48-segment arches, continuous paint UVs
and shared surface normals instead of repeated square patches. The rally
lamps use hollow housings and separated convex lenses to prevent flickering.
Mesh GUIDs and the garage setup are unchanged. See `Surface repair.md` and
the `Previews/Surface-*.png` close-ups for the updated checks and views.

## Original bake report

- Removed 5 disconnected stock exhaust/wing/central auxiliary-lamp islands from derived shell only; no doubled wing or lamp cluster.
- Roadster - fitted widebody base shell: 6,159 vertices, 3,023 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Original body panel-ink expansion streams retained outside replaced panels; original brake-lamp ink is untouched.
- Front Left Riveted Fender: 2,460 vertices, 1,072 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Rear Left Riveted Fender: 2,466 vertices, 1,072 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Left Yellow Edge Side Skirt: 858 vertices, 348 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Front Right Riveted Fender: 2,456 vertices, 1,072 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Rear Right Riveted Fender: 2,464 vertices, 1,072 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Right Yellow Edge Side Skirt: 858 vertices, 348 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Roadster Front Bumper: 974 vertices, 396 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Roadster Yellow Edge Front Splitter: 458 vertices, 184 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Roadster Rear Bumper and Yellow Surround: 769 vertices, 347 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Roadster Five Fin Rear Diffuser: 224 vertices, 96 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Roadster Adjustable GT Wing: 552 vertices, 236 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Roadster Quad Hollow Exhaust: 2,710 vertices, 1,280 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Roadster Rear Window Louvers: 546 vertices, 182 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Roadster Optional Hood Louvers: 1,288 vertices, 596 triangles; normals, winding, UV0/UV1 and finite-data checks passed.
- Roadster Four Lamp Rally Pod: 3,240 vertices, 1,420 triangles; normals, winding, UV0/UV1 and finite-data checks passed.

- Fit checks: 15 parts; all part triangles clear four conservative tyre cylinders (2 mm tolerance); minimum measured radial margin 0.00385.
- Minimum kit-to-road clearance: 0.06743 units; tyre contact patches remain the lowest geometry.

15 separately reusable native part prefabs. Blue coachwork, riveted overfenders, fixed yellow aero edges, four auxiliary lamps, rear-window louvers, optional hood-louver part, five-fin diffuser, hollow quad tips and adjustable-style GT wing. Original pop-up lamps, cabin/glass, plates, rear louvers and functioning rear lamps retained; louvers are isolated as a reusable kit part. Visual stance only; no physics changes. UV0 palette mapping and unwrapped UV1. Garage > Roadster > Customize > Body Kit > Riveted Widebody; Factory restores stock.
