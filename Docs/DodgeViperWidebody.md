# Dodge Viper reference widebody

Select **Garage → Dodge Viper → Customize → Body Kit → Riveted Widebody**.
Factory remains available. Preview, cancel, apply, option cards, keyboard navigation,
saved selection and all eight paints use the existing garage flow.
The equipped kit follows the car into Track and Alpine Endless.

Based on `Dodge Viper Widebody Component Infographic.png`:

- Four rounded, riveted overfenders with closed, deep inner wheel-well returns.
- Widened Viper split-grille front bumper, graphite splitter and alloy support rods.
- Two recessed four-blade hood vents, retaining the original hood contours.
- Painted aero skirts with graphite lower edges.
- Rear bumper surround, five-fin diffuser and twin hollow centre exhausts.
- Large graphite GT wing and seven curved rear-window louver blades.

The original wheel meshes, rims, lamps, cabin and glazing are retained.
Wheels widen and move out visually to fill the flares; Factory restores the exact
original stance, body mesh, panel ink and exhaust outlet positions/directions.
No source prefab, scene, collider, suspension or handling changes.
Geometry is baked in the editor, not generated at runtime.

## Assets

`Assets/3D Models/Cars/Dodge Viper Widebody/Reference Kit/` contains native
meshes, 15 individual part prefabs, the assembled kit, a visual-only inspection
prefab and six inspection renders. Runtime definition:
`Assets/Resources/Garage/DodgeViperWidebody.asset`.

## Reproduce checks

Use Unity 6000.7.0f1 in a **disposable project copy**:

- `-batchmode -executeMethod DodgeViperWidebodyAuthoring.Build -quit`
  creates a new bake and refuses to overwrite existing assets.
- `-batchmode -executeMethod DodgeViperWidebodyAuthoring.ValidateSavedKit -quit`
  validates saved meshes/materials, 15 parts, four tyre cylinders, ground
  clearance, garage definition and previews.
- `-batchmode -executeMethod DodgeViperWidebodyAuthoring.RefreshReferenceDetails -quit`
  refreshes the graphite wing and curved glass-following louvers, preserving GUIDs.
- `-batchmode -executeMethod DodgeViperBodyKitValidation.Run`
  tests repeated Factory restoration, eight paints, independent saves,
  garage controls and both driving scenes. It exits Unity itself; omit `-quit`.

Results are written to `Library/DodgeViperWidebodyValidation.result` and
`Library/DodgeViperBodyKitValidation.result`. Recorded results and an actual
garage capture are under `Tests/CarLook/`.
