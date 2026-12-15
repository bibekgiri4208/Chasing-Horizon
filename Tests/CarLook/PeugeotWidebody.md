# Peugeot reference widebody

Equip via **Garage > Peugeot > Customize > Body Kit > Riveted Widebody**.
Factory restores the original body, panel ink, wheel stance and exhaust outlets.

The kit follows `Peugeot Bodykit Reference Sheet.png`: rounded body-colour riveted
front/rear overfenders, extended sills, deep smiling front intake, splitter with
alloy stays and corner canards, twin recessed hood louvers, rear diffuser with
single hollow left exhaust, and a body-colour rally-style hatch wing.
Original lights, cabin, glass, roof scoop and wheel design are retained.

## Assets

- `Assets/3D Models/Cars/Peugeot Widebody/Reference Kit`: full kit, visual-only
  inspection assembly, 14 reusable native part prefabs and persistent meshes.
- `Previews`: front/rear quarter, side, front, rear and top views.
- `Assets/Resources/Garage/PeugeotWidebody.asset`: runtime art/stance definition.
- All eight garage paints work; rubber, ducts and alloy hardware remain fixed.
- No runtime mesh generation or stock model, prefab, scene, collider,
  suspension or handling edits.

## Reproduce

Use a disposable project copy, with current Assets, Packages and ProjectSettings.
Run Unity with `-batchmode -force-d3d11 -noaudio -projectPath <copy>`:

- `-quit -executeMethod PeugeotWidebodyAuthoring.Inspect`: source measurements.
- `-quit -executeMethod PeugeotWidebodyAuthoring.Build`: bake and connect new art.
- `-quit -executeMethod PeugeotWidebodyAuthoring.ValidateSavedKit`: saved-art checks.
- `-executeMethod PeugeotBodyKitValidation.Run` (without `-quit`): runtime,
  eight paints, independent saves, garage preview/cancel/apply/cards/keyboard,
  Factory/Widebody Track spawns, saved kit on Alpine Endless, and exhaust alignment.

Build refuses to overwrite an existing kit. Preserve the old output folder,
resource asset and their `.meta` files before attempting a new bake in the copy.
Transfer script `.meta` files with the baked art to preserve references.

Saved-art validation checks finite mesh data, normals and face winding, UV0/UV1,
continuous paint UVs and welded rounded-flare normals, valid materials, all four
conservative tyre-clearance cylinders, road clearance, the garage resource and
six inspection images.

## Verified results

- `PeugeotWidebodyResult.txt`: all 14 native parts, finite mesh data,
  normals/winding, UV channels, continuous rounded-fender surfaces, materials,
  tyre clearance and ground clearance, garage definition and six views.
- `PeugeotBodyKitResult.txt`: exact Factory restoration, original lights and
  physics, all eight paints, independent saves, garage preview/cancel/apply/cards/
  keyboard, Track and Alpine Endless, and single-exhaust afterfire alignment.
- `PeugeotBodyKitMenu.png`: the actual Peugeot customization menu with the kit.

Tests ran in a disposable Unity project with isolated preferences; no test scene
transitions or saved paint/kit selections are transferred to the working project.
