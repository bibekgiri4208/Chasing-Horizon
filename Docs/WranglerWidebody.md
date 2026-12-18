# Wrangler reference widebody

Select **Garage → Wrangler → Customize → Body Kit → Riveted Widebody**.
Factory remains available. The existing garage handles saved selection,
preview/cancel/apply, cards, keyboard navigation and eight paint choices.
The equipped kit follows the Wrangler into Track and Alpine Endless.

## Reference details

Based on `Blue Wrangler Widebody Kit Sheet.png`:

- Four angular, flat-topped graphite overfenders with rivets, deep closed
  wheel-well returns and front amber markers.
- Deep chamfered front bumper, two round fog lamps, low aero tray, upright
  supports, corner spats and a red tow shackle.
- Painted hood with a single recessed, graphite-framed scoop.
- Stepped graphite side skirts with tread bars and upper rails.
- Rear bumper, red trapezoid reflector, four-fin diffuser and twin hollow
  left-side exhaust tips.
- High graphite GT wing, tubular roof basket and fixed red/white door stripes.

The original seven-slot grille, headlights, brake lamps, cabin, glass, rear spare,
wheel meshes and rims remain. Wheels widen and move outward visually to fill
the flares. Factory restores the exact stock shell, panel ink, wheel transforms,
exhaust positions and exhaust directions.

Paint affects coachwork and the hood. Graphite fenders/aero/rack/wing, lamp lenses,
stripes, hardware and the tow shackle retain their reference colors.
No source prefab, scene, collider, suspension or handling edits.
Meshes are baked in the editor, not generated at runtime.

## Assets and checks

`Assets/3D Models/Cars/Wrangler Widebody/Reference Kit/` contains native meshes,
15 individual part prefabs, an assembled kit, a visual-only inspection prefab,
materials and six inspection views.
Runtime definition: `Assets/Resources/Garage/WranglerWidebody.asset`.

Use Unity 6000.7.0f1 in a **disposable project copy**:

```text
Unity.exe -batchmode -projectPath "<copy>" -executeMethod WranglerWidebodyAuthoring.ValidateSavedKit -quit
Unity.exe -batchmode -projectPath "<copy>" -executeMethod WranglerBodyKitValidation.Run
```

The runtime test changes preferences, loads scenes and exits Unity itself.
Do not run it in the working editor/project.
Results are written to `Library/WranglerWidebodyValidation.result` and
`Library/WranglerBodyKitValidation.result`.

Authoring menu: **Tools → Chasing Horizon → Wrangler Widebody**.
`Build` generates a new kit and refuses to overwrite existing art.
`RefreshReferenceFit` updates the shell/mounting aprons/fenders in place while
preserving GUIDs. `RefreshInspectionViews` redraws all six inspection views.
