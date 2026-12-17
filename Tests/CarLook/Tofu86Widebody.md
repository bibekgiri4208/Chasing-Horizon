# Tofu86 widebody checks

Use a **disposable project copy**, not the open working project:

- Inspect: `-batchmode -quit -executeMethod Tofu86WidebodyAuthoring.Inspect`
- Bake/connect: `-batchmode -quit -executeMethod Tofu86WidebodyAuthoring.Build`
- Runtime/garage: `-batchmode -executeMethod Tofu86BodyKitValidation.Run`
  (No `-quit`; the validator exits after Play Mode checks.)
- Regressions: `SkylineBodyKitValidation.Run`, `RedCoupeBodyKitValidation.Run`,
  `RoadsterBodyKitValidation.Run`, and `BmwM3BodyKitValidation.Run`.

The baker refuses to overwrite an existing kit. Preserve/move only the copied
`Assets/3D Models/Cars/Tofu86 Widebody` folder and
`Assets/Resources/Garage/Tofu86Widebody.asset`, including their `.meta` files,
outside the disposable copy's `Assets` directory before a replacement bake.

Results: `Library/Tofu86WidebodyValidation.result` and
`Library/Tofu86BodyKitValidation.result`.

Checks cover persistent native meshes/prefabs, UVs, normals/winding, conservative
cambered-tyre and road clearances, Factory restoration, original brake lamps,
quad afterfire, all eight paints, independent saves, garage preview/cancel/apply,
cards/keyboard, and saved kit loading on Track and Alpine Endless.

Art and six inspection renders:
`Assets/3D Models/Cars/Tofu86 Widebody/Reference Kit/`.

In game: **Garage > Tofu86 > Customize > Body Kit > Riveted Widebody**.
Factory restores the original body, stance/camber and exhaust. No handling changes.

## Inner-chassis shading

The widebody's original chassis behind the four wheel openings receives a
localized charcoal shading mask after garage paint is applied. This per-pixel
mask avoids painting whole shoulder triangles that also extend onto visible
exterior panels. Only the Tofu86 widebody body renderer opts in; Factory and all
other cars retain their existing shading. No meshes, UVs, shared materials or
physics are modified.

`Tofu86BodyKitValidation.Run` checks the mask on both body material slots, under
all eight paints, and verifies it is disabled on return to Factory.

Check front/rear wheel openings from low side and three-quarter views, on both
sides, with Factory, White, Red and Orange paints. The exposed chassis should
read as a dark continuation of the liners, without bright strips behind the
tyres (including the old arch shoulder behind each flare's crown). The visible
panels beside the headlights, doors and rear lamps must still follow body paint.
Switch to Factory and back to verify the stock body is unchanged.

The isolated shading check covers saved-kit mesh/tyre clearance, all eight
paints, both body material slots and Factory restoration. The full scene
validator currently fails the Alpine driving/brake-lamp/afterfire connection
check; the same failure reproduces with the original code and unmodified meshes.

The visual bake removes seven disconnected stock wing/exhaust/undertray islands.
Two original quarter-panel islands are narrowed into backing for the new flares,
so there are no open gaps behind them. The source FBX and playable prefab are
never edited.

The existing wide tyres keep their original mesh, scale and camber. Only their
lateral visual offsets change to meet the new arch lips; Factory restores them
exactly. The black wing uses no painted-submesh triangles, so changing the car's
paint never recolors its blade or endplates.

## Verified bake

The 2026-12-14 bake passed mesh/UV/winding checks, four conservative cambered
tyre-clearance checks, road clearance, and the complete Tofu86 garage/Track/Alpine
Endless validator in an isolated Unity 6000.7.0f1 copy. All 13 reusable parts and
six inspection views are included. Skyline, Red Coupe, Roadster and BMW M3
body-kit regression validators also passed. All six cars now have their own kit;
the older unsupported-car tests instead check Evo-specific art and independent saves.

After copying into the working project, all 461 GUID references across the 32
new native assets resolved, with no duplicate asset GUIDs.
