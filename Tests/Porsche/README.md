# Porsche GT widebody

Reference: `Purple Porsche 911 GT Parts Sheet.png`. Baked model-specific native
meshes and modular prefabs live in `Assets/3D Models/Cars/Porsche GT Widebody/Reference Kit`.

In game: **Garage → Porsche 911 → Customize → Body Kit → GT Widebody**.
The kit's default coat is deep purple; Garage paint overrides remain supported.
The optional roof vent is supplied as a separate part and left off the assembled
car, matching the sheet's smooth roof. Stock rolling wheels are retained.

## Reproduce

Run `Prepare.ps1` to create an isolated, audio-disabled Unity project. Use Unity
6000.7.0f1, `-batchmode -noaudio -projectPath <copy>`:

- `-executeMethod PorscheWidebodyAuthoring.Inspect -quit` — source measurements.
- `-executeMethod PorscheWidebodyAuthoring.Build -quit` — bake art once.
- `-executeMethod PorscheWidebodyAuthoring.ValidateSavedKit -quit` — validate saved native assets.
- `-executeMethod PorscheBodyKitValidation.Run` — runtime/garage tests; exits itself.

`Run.ps1 -Phase Build` and `Run.ps1 -Phase Runtime` wrap the last two commands,
sync current Porsche scripts into the test copy, wait for Unity, and check results.

Do not run preference tests in the working project. Copy the generated
`Porsche GT Widebody` folder (including metas) and
`Assets/Resources/Garage/PorscheWidebody.asset` back after reviewing six views.
The authoring command refuses to overwrite an existing bake.

Checks cover persistent mesh channels, finite data, winding/normals, tyre-cylinder
and ground clearances, exact Factory restoration, purple/stock material switching,
fixed-color details, eight paint options, independent saves, track-selector
integration, and garage preview/cancel/apply/cards/keyboard behavior.
The known Unity 6 `UnityEditor.Search` startup indexing exception is excluded,
as in the other vehicle-kit tests; game errors and assertions still fail.

The reference is a stylized 2D design, not dimensioned CAD: this is a fitted 3D
interpretation for the existing game model, not a pixel-perfect replica.

## Bumper, windshield and exhaust correction

`Run.ps1 -Phase Repair` updates the existing bake without replacing its GUIDs.
The front fascia uses exclusive painted/black/amber surface regions instead of
overlaid indicator plates and duplicate panel returns. The splitter's two layers
no longer intersect. Original windshield glazing is kept in body material slot
one and excluded from the painted hood extraction.

The assembly now contains **21 parts**, including two hollow, polished rear
exhaust tips beside the diffuser. Diffuser clearance openings and afterfire
outlets match both tips; Factory restores the stock exhaust positions/directions.
The repair test checks projected fascia-triangle overlap, complete glazing and
absence of glass-atlas vertices in the painted hood. Runtime checks include the
dual exhaust and exact Factory restoration.

## Hood vent flicker correction

`Run.ps1 -Phase Hood` repairs only the existing hood mesh (same GUID), then
refreshes inspection views in a separate editor process. `-Phase Runtime`
also runs the hood regression check before the garage checks.

The hood skin owns its 6 mm rim returns. Intake liners begin below those returns
and follow the real clipped edge, avoiding the previous doubled walls. Each vent
has a recessed floor and closed-thickness louvers with separate footprints and
side clearances. Checks cover all hood triangles for positive-area coplanar
overlap and verify the three vent wells and nonoverlapping louver footprints.
