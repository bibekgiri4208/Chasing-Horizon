# Syclone reference widebody

Equip via **Garage > Syclone > Customize > Body Kit > Riveted Widebody**.
Factory restores the original body, panel ink, wheel stance and exhaust outlets.

The kit follows `Syclone Bodykit Reference Sheet.png`: fixed graphite riveted
front/rear flares, extended skirts and bumper spats; a square-lamp front fascia
and splitter with alloy stays; green/paintable twin recessed hood louvers;
five-fin rear diffuser, hollow left-side dual exhausts and a black cross-braced,
bed-mounted swan-neck GT wing. The cab, bed, grille, glass, lamps, two-tone
cladding and factory wheel design remain Syclone-specific.

## Assets

- `Assets/3D Models/Cars/Syclone Widebody/Reference Kit`: 14 reusable native
  part prefabs, persistent meshes, full kit and visual-only inspection prefab.
- `Previews`: front/rear quarter, side, front, rear and top PNGs.
- `Assets/Resources/Garage/SycloneWidebody.asset`: runtime art/stance definition.
- No source model, stock prefab, scene, collider, suspension or handling edits.
- No runtime mesh generation. All eight paints work; graphite, rubber, wing and
  alloy hardware stay fixed.

## Reproduce validation

Use a **disposable project copy**, not the open working project. Include the
current scripts, car art, shaders/materials, Resources, TextMesh Pro and Main
menu, Track and Alpine Endless scenes.

Run Unity with `-batchmode -force-d3d11 -noaudio -projectPath <copy>`:

- `-quit -executeMethod SycloneWidebodyAuthoring.Inspect`: measured source/views.
- `-quit -executeMethod SycloneWidebodyAuthoring.Build`: bake/connect a new kit.
- `-quit -executeMethod SycloneWidebodyAuthoring.ValidateSavedKit`: saved-art checks.
- `-quit -executeMethod SycloneWidebodyAuthoring.RepairWingSupports`: targeted,
  GUID-preserving wing support repair; no full kit rebake.
- `-executeMethod SycloneBodyKitValidation.Run` (no `-quit`): runtime and garage tests.

Build intentionally refuses to replace existing art. Move the old output folder,
its `.meta`, and the resource asset/`.meta` outside the copy's Assets before
rebaking. Preserve script GUIDs when transferring baked assets.

## Verified

`SycloneWidebodyResult.txt`: finite mesh data, normals/winding, UV0/UV1,
14 persistent parts, valid materials, four conservative tyre cylinders and
road clearance, garage definition and six views.

`SycloneBodyKitResult.txt`: exact Factory round trip, original lamps/transforms,
dual exhaust/afterfire alignment, eight paints/fixed trim, separate per-car saves,
garage preview/cancel/apply/cards/keyboard, Factory/Widebody Track spawns and saved
kit on Alpine Endless. Validation ran with isolated preferences and unsaved scenes.

`SycloneBodyKitMenu.png` shows the actual garage customization menu.
Stock Syclone assets and all three scenes were hash-identical to the working
project after validation.

### Wing support correction

The swan-neck uprights now have 60 mm of closed-section width (previously 24 mm);
the diagonal braces are solid 28 mm tubes (previously 14 mm). Concave hook returns
use actual polygon-edge outward normals, fixing inward-facing surfaces that
disappeared from behind. Blade, endplates, mounts, materials and kit references
are retained.

`SycloneWingSupportsResult.txt` checks upright width and fore/aft depth, brace
diameter, welded-edge closure/orientation, normals and UV channels. These checks
also run against the saved kit and the runtime garage assembly. The previews
include additional low rear-left and rear-right views.
