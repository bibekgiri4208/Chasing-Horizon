# Lancer Evo widebody

In game: **Garage > Lancer Evo > Customize > Body Kit > Riveted Widebody**.
Factory restores the original body, panel ink, wheel stance and exhaust outlets.
The kit is visual-only and supports all eight garage paints.

Reference: `Lancer Evo Widebody Reference Sheet.png`.
Riveted flares, twin hood louvers, stacked front canards, yellow-edged splitter,
extended skirts, quad hollow exhausts, five-fin diffuser and a tall black GT wing.
Native part prefabs, meshes and six views:
`Assets/3D Models/Cars/Lancer Evo Widebody/Reference Kit/`.

## Checks

Use a **disposable project copy**, not the open working project:

- `-batchmode -quit -executeMethod LancerEvoWidebodyAuthoring.Inspect`
- `-batchmode -quit -executeMethod LancerEvoWidebodyAuthoring.Build`
- `-batchmode -quit -executeMethod LancerEvoWidebodyAuthoring.ValidateSavedKit`
- `-batchmode -executeMethod LancerEvoBodyKitValidation.Run`
  (No `-quit`: the validator exits after Play Mode checks.)

The baker refuses to overwrite existing output. Preserve/move only the copied
Evo output directory and copied `Resources/Garage/LancerEvoWidebody.asset`,
including their `.meta` files, before rebaking in the disposable copy.

Results: `Library/LancerEvoWidebodyValidation.result` and
`Library/LancerEvoBodyKitValidation.result`.

Geometry checks cover persistent assets, finite mesh data, normals/winding,
UV0/UV1, all four tyre clearances and road clearance. Runtime checks cover exact
Factory restoration, original brake lights and imported body transform, quad
afterfire alignment, eight paints with fixed trim, independent saves, garage
preview/cancel/apply/cards/keyboard, and Track/Alpine Endless saved selection.
Run the existing car body-kit validators as regressions.

## Verified bake

The 2026-12-14 bake passed persistent geometry/fit checks and the full Evo
garage/Track/Alpine Endless validator in an isolated Unity 6000.7.0f1 copy.
All 13 native part prefabs and six inspection views are included. All 446 GUID
references resolve across the 33 native assets. Tyre clearance and road
clearance checks passed; the original prefab, scenes and handling were unchanged.
The Red Coupe, Skyline, BMW M3, Roadster and Tofu86 body-kit regression validators
also passed.
