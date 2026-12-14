# Roadster widebody checks

Run in a **disposable copy** of the Unity project, not the open working project.
For a fresh bake, first move the copied `Roadster Widebody` output folder and
`Assets/Resources/Garage/RoadsterWidebody.asset` (with their `.meta` files)
outside that copy's `Assets` directory. The baker deliberately refuses to
overwrite an existing kit.

- Bake: `-batchmode -quit -executeMethod RoadsterWidebodyAuthoring.Build`
- Garage/track tests: `-batchmode -executeMethod RoadsterBodyKitValidation.Run`
  (No `-quit`: the validator exits after its Play Mode checks.)
- Regressions: run `SkylineBodyKitValidation.Run` and
  `RedCoupeBodyKitValidation.Run` the same way.
- Existing-kit surface repair:
  `-batchmode -quit -executeMethod RoadsterWidebodyAuthoring.RepairVisuals`.
  This updates the four fender meshes and rally lamps **in place**, preserving
  their GUIDs and all garage/prefab references.

Results are written to `Library/RoadsterWidebodyValidation.result` and
`Library/RoadsterBodyKitValidation.result`.

The bake checks normals, winding, both UV channels, tyre clearance and road
clearance. The runtime checks cover exact Factory restoration, visual stance,
quad afterfire, original brake lamps, eight paints, fixed yellow/metal/trim
materials, independent saves, garage preview/apply/cancel/cards/navigation,
Factory/Widebody on Track, and the saved kit on Alpine Endless.
They also reject discontinuous fender paint UVs/split coat normals and require
the convex lamp lenses to sit clearly ahead of the hollow housing/bezel.

Six inspection views and the reusable parts are under
`Assets/3D Models/Cars/Roadster Widebody/Reference Kit/`.
The stock Roadster prefab and driving physics are not edited.
