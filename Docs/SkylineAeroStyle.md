# Skyline — Aero Style

Select **Garage → Skyline → Customize → Body Kit → AERO STYLE**.
The card saves immediately; keyboard/gamepad arrows preview, **Apply** saves,
and backing out restores the saved kit. Select/equip Skyline in the garage to
drive it with the saved kit on Track or Alpine Endless.

This is a separate third choice. Factory and Riveted Widebody remain available.
Slot 2 is named Aero Style only for Skyline; the other cars keep Drag Spec.

## Art

Reference: `Blue Skyline Aero Style Kit.png`. The illustrated design is fitted
to the existing game's Skyline rather than replacing its cabin or wheel art:

- Smooth blue widened fenders with closed, deep dark inner returns, no rivets.
- Contoured deep-intake front fascia with amber markers and a short rounded
  painted lip. No projecting splitter shelf, stays or vertical corner fins.
- V2 hood: central extractor plus two narrow louver banks.
- Sculpted blue side skirts and twin recessed fender ducts. The original
  body skin is actually cut away behind their mouths; painted frames, dividers
  and deep dark walls replace the previous stuck-on black shapes.
- Raised rear-bumper surround, integrated graphite diffuser with two compact
  vertical strakes, an exhaust aperture and red center reflector. No exposed
  four-fin sawtooth assembly or long side bars.
- Single large hollow left-side exhaust, with its afterfire emitter aligned.
- Blue airfoil wing, blue endplates, two dark trunk-mounted supports.
- Seven individually fitted rear-window louver blades.

Fifteen native reusable part prefabs, a combined kit, a visual-only inspection
car and six views live in
`Assets/3D Models/Cars/Skyline Aero Style/Reference Kit/`.
`Assets/Resources/Garage/SkylineAeroStyle.asset` connects the baked meshes to
the existing garage and course spawning.

The original FBX, playable prefab, cabin/glass, wheel meshes, controller,
colliders and suspension are unchanged. Returning to Factory restores the
original body/lamp/ink meshes, wheel transforms and exhaust emitter.
The kit follows all eight existing paint choices without tinting its dark
trim, alloy, rear-window louvers or reflector. No runtime mesh generation.

## Reproducible checks

Use Unity 6000.7.0f1 in a disposable project copy, not the user's open project.

- Bake: `-batchmode -noaudio -executeMethod SkylineAeroStyleAuthoring.Build -quit`
  (refuses to overwrite an existing kit).
- Art and switching:
  `-batchmode -noaudio -executeMethod SkylineAeroStyleValidation.ValidateSavedKit -quit`.
- Update only the corrected bumpers, front fender ducts, lip, diffuser and
  derived shell, keeping existing asset GUIDs:
  `-batchmode -noaudio -executeMethod SkylineAeroStyleRevision.Rebuild -quit`.
- Refresh all standard and close-up views after a rebuild:
  `-batchmode -noaudio -executeMethod SkylineAeroStyleRevision.RenderInspection -quit`.
- Garage and driving: create `SkylineAeroValidation.disposable` in the copy;
  run `-batchmode -noaudio -executeMethod SkylineAeroStyleValidation.Run` without
  `-quit` (the validator exits itself).

Results: `Library/SkylineAeroStyleArtValidation.result` and
`Library/SkylineAeroStyleValidation.result`.
The delivered validation reports and garage screenshot are retained in
`Tests/BodyKits/SkylineAeroStyle/`.
The surface revision also adds close-up `FenderVent` / `BumperVent` and low
front/rear inspection renders, plus actual Track-camera front/rear/side
captures from the muted play-mode test.
Checks cover persistent meshes/materials, finite data, UVs, winding/normals,
closed fender shells and inner coverage, tyre/road clearance, all eight paints,
three-way switching and exact Factory restoration, garage naming and
preview/cancel/cards/apply/navigation, independent saves, saved course
spawns, and virtual-gamepad acceleration/movement on both courses.
Additional geometry checks confirm open intake mouths, cut-away fender skin,
recess depth, restricted lip dimensions, and exactly two compact diffuser strakes.
The vent cut locations use mesh bounds transformed into vehicle space, rather
than potentially stale `Renderer.bounds` values on unloaded prefab assets.
All test editor launches use `-noaudio`; the play-mode validator also mutes
its own AudioListener. Neither changes the user's system volume.
