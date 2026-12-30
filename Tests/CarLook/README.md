# Rally car look

See [Coachwork.md](Coachwork.md) for the current material controls, matched
[Garage and gameplay renders](CoachworkComparison.png), and timing results.

For interior toon definition on factory bodies and kits, see
[BodyForms.md](BodyForms.md).

For the fender/chassis interface and hardware finish, see
[FenderFinish.md](../../Docs/FenderFinish.md).

The factory bodies opt into the car-only mode in
`Assets/Shaders/CarInk.shader`. Other materials using this shader retain their
existing matte lighting.

- Authored normals and soft diffuse bands define the body planes. Paint,
  graphite, rubber, alloy and satin have different highlights. Desktop ambient
  occlusion adds contact shade inside recesses and overlaps.
- Glass uses a blue tint with restrained daylight reflections. The coupe and
  Tofu's embedded glass atlas regions receive the same treatment.
- Near-black **outer silhouettes** (4 pixels at 1080p, scaled with viewport
  height by `Assets/Shaders/ScreenStyle.hlsl`) are drawn from one
  combined car mask (body, glass, wheels and trim). Ink is drawn outside that
  mask only, not on body faces, submesh boundaries or window interiors.
  `CarOuterOutlineFeature` on both renderer assets controls width/color;
  a width of 0 disables the exterior. Filtered interior accents have their
  own width. The legacy mesh-edge strokes stay disabled (shared line width 0).
  See `OuterOutlinePreview.png` and `OuterOutlineTofuPreview.png`.
- Original paint atlases, glass, trim, lamps and saved garage colors are retained.
- Syclone and Peugeot use regraded green/blue paint atlases, separate toon glass,
  shared rubber/alloy, panel ink, brake lamps and the same driving/effects setup.
  Both support saved paint colors and selection on Track and Alpine.
- Rear lamps use warm HDR emission and the shared two-layer, occlusion-aware
  Unity source glow. Braking and handbraking retain the 0.14 s activation and
  0.28 s release fades. Released lenses remain bright red through their base
  pigment in `Assets/Shaders/ToonBrakeLens.shader`, independent of scene shadows,
  with brake emission, lights and halos off at idle.
- Alpine's bloom uses a 1.2 HDR threshold and moderate 0.18 intensity, keeping
  ordinary paint sharp while softening the bright lamp edges.

## Validation

Use a disposable copy with an isolated company name for saved preferences.
Before starting Unity, set `m_DisableAudio: 1` and `m_Volume: 0` in that
copy's `ProjectSettings/AudioManager.asset`. Keep `-noaudio` enabled too.

For resolution checks, copy `Tests/CarLook/ResolutionInkValidation.cs` into
`Assets/Editor` of an isolated project with the PC renderer and project shaders.
Run Unity with `-batchmode -noaudio -force-d3d11 -executeMethod ResolutionInkValidation.Run -quit`.
It compares car and scenery stroke coverage against 1080p at 720p, 1440p,
2160p and 2560×1080, allowing 15% for sampling and antialiasing.
It also measures the exterior car and smoke passes on two tilted test
surfaces with equal projected area. At 1080p with a 60° vertical field of
view, the PC renderer at 150% scale gave these equivalent pixel widths:

| Surface depth | Car | Smoke (standard strength) |
| ---: | ---: | ---: |
| 4.5 m | 3.93 | 1.83 |
| 9 m | 2.05 | 0.96 |
| 18 m | 1.04 | 0.50 |
| 28.8 m | 0.65 | 0.31 |

At 90° and 4.5 m the widths fell to 2.33 and 1.11 pixels. Free Roam uses
twice the standard smoke width for temporal antialiasing. See the
[same drift at 5, 10 and 20 m](DriftOutlines.png) in the 1080p High player.
`Tests/FreeRoam/Run.ps1 -Captures` saves the three full frames as
`DriftInk5.png`, `DriftInk10.png` and `DriftInk20.png`.

Never run the batch test against the open working project. Prepare an isolated
copy using `Tests/Alpine/PrepareValidation.ps1 -Destination <new-path>
-IncludeAlpineScene`, copy `Assets/TextMesh Pro` into its `Assets` directory,
and copy these files to its `Assets/Editor` directory:

- `Tests/CarLook/CarLookValidation.cs`
- `Assets/Editor/BrakeLightPrefabBuilder.cs`
- `Assets/Editor/BrakeLightMeshBuilder.cs`

Run Unity with a graphics device:

```powershell
& 'D:/Unity Editor/6000.7.0f1/Editor/Unity.exe' -batchmode -force-d3d11 -noaudio `
  -projectPath '<isolated-path>' -executeMethod CarLookValidation.Run `
  -job-worker-count 2 -logFile '<isolated-path>/CarLook.log'
```

Do not pass `-quit`; the check exits when finished. It writes
`CarLookUpdated/Result.txt` and front/rear/chase PNGs with the brakes off/on for
all eight cars, plus chase views using both desktop and mobile pipelines at 65%
render scale. It checks shader errors, exterior-only ink (pixel comparison with
no changes to the fill), foreground occlusion, disabled inner strokes, saved
paint, glow occlusion settings, handbraking and fade timing at 30/60/144 FPS.

## Wide-body spoiler fins

All six wide-body kits have forward-facing endplates. Only the fin profiles are
mirrored along the car's front/rear axis; the wing blades, support bars (including
the BMW swan necks), mounting hardware and materials are unchanged.

Copy `WidebodySpoilerChecks.cs` into `Assets/Editor` of an isolated project with
the current editor authoring scripts and all six body-kit assets. Run
`-batchmode -executeMethod WidebodySpoilerChecks.Run` (no `-quit`).
`WidebodySpoilerResult.txt` checks both fins on each car, mesh winding/normals,
UV channels and reusable-part/kit/inspection prefab references.
The one-time `WidebodySpoilerChecks.Repair` entry point also verifies that every
non-fin vertex, normal, tangent and triangle remains unchanged, and refreshes
the six inspection views. Run it only against an isolated copy of the old meshes;
it skips fins that are already correctly oriented.
