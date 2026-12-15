# Peugeot Drag Spec

Select **Garage → Peugeot → Customize → Body Kit → Drag Spec**.
Factory and Riveted Widebody remain separate options. Preview/cancel/apply,
keyboard navigation, saved selection and all eight paints use the existing garage
flow. The selected kit follows the car into Track and Alpine Endless.

## Reference and assets

Based on `Puegeot Drag Spec Kit.png`:

- Smooth wheel arches sharing the front bumper's matte-graphite material.
  Closed 18 mm mounting shells deepen into 180 mm inboard wheel-well returns
  to hide the original blue bodywork from low and oblique driving views.
  They retain the bumper finish with every body paint.
- Close-fitting, swept front bumper following the original nose, recessed
  trapezoid intake, rectangular fog lamps and curved graphite splitter.
- Two recessed louvered hood vents; original roof scoop retained.
- Painted skirts with graphite lower edges and three hollow alloy exhausts on
  each side.
- Stepped rear diffuser, four fins and a central red triangle.
- Compact paintable hatch spoiler with dropped side returns and red brake strip.

The original wheels, rims, materials, size and stance are retained. No changes to
the source prefab, scenes, collisions, suspension or handling.

Native meshes, 14 reusable part prefabs, the assembled kit, visual-only inspection
prefab and ten inspection renders (including inside-wheel-well and low views) are under
`Assets/3D Models/Cars/Peugeot Drag Spec/Reference Kit/`.
The runtime definition is `Assets/Resources/Garage/PeugeotDragSpec.asset`.
Only painted surfaces recolor; graphite, alloy, ducts, lenses and reflectors stay
fixed. Six afterfire outlets aim out of the side pipes; switching to Factory
restores the exact original shell, panel ink, wheel stance and exhaust directions.

## Validation

Run in a **disposable project copy**, using Unity 6000.7.0f1:

- `-batchmode -executeMethod PeugeotDragSpecAuthoring.Build -quit` generates a
  new bake. It refuses to overwrite existing kit assets.
- `-batchmode -executeMethod PeugeotDragSpecValidation.ValidateSavedKit -quit`
  checks persistent parts, mesh channels, normals/winding, closed fenders,
  materials, original wheels, tyre/road clearances, outlets and six previews.
- `-batchmode -executeMethod PeugeotDragSpecAuthoring.RefineSavedReferenceFit -quit`
  updates the swept bumper/splitter and graphite fenders in place,
  preserving asset GUIDs.
- `-batchmode -executeMethod PeugeotDragSpecAuthoring.RefitFenderLiners -quit`
  updates only the four fenders and their bumper-matching material, leaving
  the existing bumper, splitter, spoiler and wheel stance untouched.
- `-batchmode -executeMethod PeugeotDragSpecValidation.Run` (without `-quit`)
  tests three-way switching, exact Factory restoration, all paints, independent
  saves, garage cards/keyboard/preview/cancel/apply and both driving scenes.

Results are written to `Library/PeugeotDragSpecArtValidation.result` and
`Library/PeugeotDragSpecValidation.result`. The garage capture is written to
`%TEMP%/opencode/peugeot-drag-spec-menu.png`.

Recorded art, garage/driving and regression results, plus the garage capture,
are in `Tests/CarLook/PeugeotDragSpec.md`. The existing Peugeot widebody and
Syclone Drag Spec integration checks also passed.
