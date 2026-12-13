# Rally car look

All six body materials opt into the car-only mode in
`Assets/Shaders/CarInk.shader`. Other materials using this shader retain their
existing matte lighting.

- Authored panel normals, antialiased three-band diffuse daylight and bright
  saturated paint keep the low-poly design readable without exposing raw triangle
  tessellation as diamond-shaped shading. There are no specular, clearcoat,
  reflection or rim-light highlights.
- Glass uses a flat painted tint independent of triangle normals and baked
  reflection ramps. The coupe and Tofu's embedded glass atlas regions receive
  the same treatment without repainting their body panels.
- Display-pixel silhouette widths complement the existing baked panel ink.
- Original paint atlases, glass, trim, lamps and saved garage colors are retained.
- Rear lamps use warm HDR emission and the shared two-layer, occlusion-aware
  Unity source glow. Braking and handbraking retain the 0.14 s activation and
  0.28 s release fades. Released lenses remain bright red through their base
  pigment in `Assets/Shaders/ToonBrakeLens.shader`, independent of scene shadows,
  with brake emission, lights and halos off at idle.
- Alpine's bloom uses a 1.2 HDR threshold and moderate 0.18 intensity, keeping
  ordinary paint sharp while softening the bright lamp edges.

## Validation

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
all six cars. It checks shader errors, car-only material settings, saved paint,
glow occlusion settings, handbraking and fade timing at 30/60/144 FPS.
