# Peugeot Drag Spec checks

Use a disposable Unity 6000.7.0f1 project copy. Do not run the preference/scene
tests in the working project.

## Commands

- Art: `-batchmode -executeMethod PeugeotDragSpecValidation.ValidateSavedKit -quit`
- Garage/driving: `-batchmode -executeMethod PeugeotDragSpecValidation.Run`
- Peugeot widebody regression: `-batchmode -executeMethod PeugeotBodyKitValidation.Run`
- Syclone drag regression: `-batchmode -executeMethod SycloneDragSpecValidation.Run`

The runtime checks exit Unity themselves; omit `-quit`.

## Coverage

- Fourteen persistent, individually reusable parts and valid materials.
- Finite mesh data, normals/winding, UV0/UV1, closed graphite fender shells.
- Exact shared bumper/fender material; 18 mm mounting thickness and 180 mm
  inboard wheel-well returns. Coverage rays at three depths and seven angles
  check the liner is continuous while clearing the tyre.
- Swept bumper corners and curved splitter stay close to the original nose;
  no flat, forward-projecting full-width bumper block.
- Original wheel meshes, rims, materials, visibility, size and stance.
- All four conservative tyre cylinders and minimum road clearance.
- Six hollow side-exit pipes and outward-facing afterfire outlets.
- Exact Factory shell/ink/stance/exhaust restoration after repeated switching
  between Factory, Riveted Widebody and Drag Spec.
- Original brake-light meshes, transforms, collision count and handling.
- All eight paint choices; bumper-matching fenders and other non-paint surfaces stay fixed.
- Independent car saves.
- Three garage cards, keyboard wrapping, preview/cancel/apply.
- Saved Drag Spec in both Track and Alpine Endless; Factory course spawn.

Native inspection images are in
`Assets/3D Models/Cars/Peugeot Drag Spec/Reference Kit/Previews/`.
Unity writes art/runtime results under the disposable project's `Library/`.

Recorded results:

- `PeugeotDragSpecArtResult.txt`
- `PeugeotDragSpecResult.txt`
- `PeugeotWidebodyDragRegressionResult.txt`
- `SycloneDragPeugeotRegressionResult.txt`
- `PeugeotDragSpecMenu.png` (actual garage capture)
- `PeugeotDragSpecFrontQuarter.png` (corrected bumper and matching graphite fenders)
- `PeugeotDragSpecFenderInside.png` (closed, deep inner wheel-well return)
