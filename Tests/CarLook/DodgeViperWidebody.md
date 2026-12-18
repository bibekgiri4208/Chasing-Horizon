# Dodge Viper widebody checks

Validated with Unity 6000.7.0f1 in a disposable project copy.

## Recorded results

- `DodgeViperWidebodyArtResult.txt` — PASS.
  Fifteen persistent parts, finite mesh data, UV0/UV1, normals/winding,
  valid materials, continuous deep fender returns, four conservative tyre
  cylinders and road clearance. Measured minimum radial margin: 0.01881;
  minimum road clearance: 0.03100 Unity units.
- `DodgeViperWidebodyRuntimeResult.txt` — PASS.
  Three exact Factory/Widebody round trips, original wheel meshes/lamps,
  unchanged collision/handling, eight paints, fixed graphite aero,
  two aligned centre afterfire outlets, independent car saves,
  garage preview/cancel/apply/cards/keyboard, Factory/Widebody Track spawn
  and saved Widebody on Alpine Endless after terrain startup completes.
- `DodgeViperWidebodyMenu.png` — actual garage capture with the kit selected.

Six native inspection views are in
`Assets/3D Models/Cars/Dodge Viper Widebody/Reference Kit/Previews/`.
The sloped, curved rear-glass louver fit and graphite wing were visually checked
in rear-quarter and top views.

## Reproduce

In a disposable project copy:

```text
Unity.exe -batchmode -projectPath "<copy>" -executeMethod DodgeViperWidebodyAuthoring.ValidateSavedKit -quit
Unity.exe -batchmode -projectPath "<copy>" -executeMethod DodgeViperBodyKitValidation.Run
```

The runtime test changes preferences and loads scenes, then exits Unity itself.
Do not run it in the working editor/project.
