# Wrangler widebody checks

Unity 6000.7.0f1, using a disposable project copy.

## Coverage

- Fifteen reusable native parts with finite data, normals/winding, UV0/UV1
  and valid persistent materials.
- Four flat-topped angular fenders with continuous deep inner returns;
  graphite remains fixed across all eight paints.
- Four conservative tyre cylinders, road clearance and conservative
  triangle-to-spare-wheel bounds clearance.
- Original headlights, brake lamps, grille, glass, spare, wheel meshes and rims.
- Three exact Factory/Widebody round trips, original transforms, collision,
  serialized handling and exhaust outlet directions.
- Two afterfire mouths aligned with the left exhaust tips.
- Independent car saves; garage preview/cancel/apply, option cards and keyboard.
- Factory/Widebody Track spawns and saved Widebody on Alpine Endless after
  procedural startup completes.
- Existing Dodge Viper widebody garage/driving regression.

## Recorded artifacts

- `WranglerWidebodyArtResult.txt`
- `WranglerWidebodyRuntimeResult.txt`
- `DodgeViperWranglerRegressionResult.txt`
- `WranglerWidebodyMenu.png` — actual garage capture.

Six native inspection renders are under
`Assets/3D Models/Cars/Wrangler Widebody/Reference Kit/Previews/`.
Reference details and reproduction commands are in `Docs/WranglerWidebody.md`.
