# Body shading instead of inner lines

This documents the earlier soft-shading pass. The current additional, selective
body-surface accents are documented in [BodyForms.md](BodyForms.md); the legacy
mesh-line system described below remains disabled.

[Before/after comparison](InnerShadingComparison.png) ·
[Validation results](InnerShadingValidationResult.txt)

- Shared panel ink is off (`Panel Ink.mat`, `_LineWidth = 0`). The legacy shader
  emits degenerate geometry at zero width, so there is no residual antialias fringe.
  Existing mesh references remain for compatibility with Factory/body-kit swaps.
- `CarInk.shader` uses broad, soft diffuse bands and normal-oriented ambient fill
  to distinguish upper surfaces, bends and shaded side/underside planes.
- Desktop SSAO supplies soft contact shading in actual recesses and overlaps.
  Mobile keeps the same body-form shading without requiring SSAO.
- Flat glass, saved paint colours, the outer silhouette, scenery, physics and
  car/body-kit geometry are unchanged.

Material controls: **Body form shading** (default 0.85), **Body shadow softness**
(default 0.18). These affect only car materials with `_CarToon` enabled.

## Validation

Prepare an isolated copy, never batch-open the working project:

```powershell
& 'Tests/CarLook/PrepareInnerShadingValidation.ps1' -Destination '<isolated-path>'
Start-Process 'D:/Unity Editor/6000.7.0f1/Editor/Unity.exe' -Wait -ArgumentList @(
    '-batchmode', '-force-d3d11', '-noaudio', '-projectPath', '"<isolated-path>"',
    '-executeMethod', 'CarInnerShadingValidation.Run',
    '-job-worker-count', '2', '-logFile', '"<isolated-path>/InnerShading.log"'
)
```

The test captures all eleven cars / 26 Factory and body-kit variants, proves
that hiding the legacy stroke renderers changes zero pixels, verifies visible
body shading, and checks desktop/mobile shader compilation. Results and images
are written to `InnerShading/`. `CarLookValidation.cs` also expects the shared
inner stroke material to remain disabled.
