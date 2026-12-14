# BMW M3 widebody checks

Run in a **disposable copy** of the project, not the open working project.

- Inspect source: `-batchmode -quit -executeMethod BmwM3WidebodyAuthoring.Inspect`
- Bake/connect: `-batchmode -quit -executeMethod BmwM3WidebodyAuthoring.Build`
- Runtime/garage: `-batchmode -executeMethod BmwM3BodyKitValidation.Run`
  (No `-quit`; the validator exits after Play Mode checks.)
- Regressions: run `SkylineBodyKitValidation.Run`,
  `RedCoupeBodyKitValidation.Run` and `RoadsterBodyKitValidation.Run`.

The baker refuses to overwrite an existing kit. For a fresh bake, move the
copied BMW M3 Widebody output directory and copied
`Assets/Resources/Garage/BmwM3Widebody.asset`, including their `.meta` files,
outside that copy's `Assets` directory.

Results: `Library/BmwM3WidebodyValidation.result` and
`Library/BmwM3BodyKitValidation.result`.

Checks include persistent part assets, UV0/UV1, finite mesh data, normals/winding,
four conservative tyre clearances, road clearance, exact Factory restoration,
unchanged imported body transform and original brake lamps, quad afterfire,
eight paints with fixed trim/metal, independent saves, garage
preview/cancel/apply/cards/keyboard, and saved kit loading on Track/Alpine Endless.

Art and six inspection renders:
`Assets/3D Models/Cars/BMW M3 Widebody/Reference Kit/`.

In game: **Garage > BMW M3 > Customize > Body Kit > Riveted Widebody**.
Factory restores the stock car; the kit does not change driving physics.

## Verified bake

The 2026-12-14 bake passed geometry/fit checks and the full BMW M3
garage/Track/Alpine Endless validator in an isolated Unity 6000.7.0f1 copy.
All 13 reusable parts and six inspection views are included. Asset-reference
checks resolved all 445 GUID references across the 32 BMW native assets.
The Skyline, Red Coupe and Roadster body-kit regression validators also passed.
