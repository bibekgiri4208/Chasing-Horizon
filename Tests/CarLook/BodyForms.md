# Interior toon body accents

[Before/after gallery](BodyFormsComparison.png) ·
[Validation results](BodyFormsValidationResult.txt)

Adds interior definition to factory bodies and fitted kits without enabling the
rejected legacy mesh-edge strokes or changing overall lighting.

- A car-only shader pass records authored surface normals, glass regions and
  inverse view depth, depth-tested against the opaque scene.
- Thin dark accents pick out substantial visible folds, glass borders and depth
  breaks. A lighter, wider accent supports the same forms.
- Planar slopes and paint/texture changes do not generate ink. This does not
  invent hood/door seams where the original model has no surface information.
- Accents stay inside the visible car coverage, fade at distance and do not
  replace the existing outer silhouette.
- Fasteners and fender contact-shade materials opt out to avoid noisy tiny edges.
- Factory/kit geometry, paint settings, physics and scene lighting are unchanged.
  Legacy `Panel Ink.mat` stays at zero width.

Both PC and Mobile renderer assets expose the controls on the existing
`Car Outer Silhouette` feature:

| Control | Default |
| --- | --- |
| Body detail width pixels | 1.15 |
| Body detail strength | 0.78 |
| Body crease angle | 28 degrees |
| Body detail shade strength | 0.14 |

Set width to zero to disable only the interior accents and skip their normal/depth
buffer pass. This adds a car geometry pass and a full-screen composite; mobile
renderer correctness is tested in the Windows editor, not device performance.
It is screen-space, so very small/subpixel features can vary with viewing angle.

## Reproduce

Use an isolated project, never batch-open the active working editor:

```powershell
& 'Tests/CarLook/PrepareInnerShadingValidation.ps1' -Destination '<isolated-path>'
Start-Process 'D:/Unity Editor/6000.7.0f1/Editor/Unity.exe' -Wait -ArgumentList @(
    '-batchmode', '-force-d3d11', '-noaudio', '-projectPath', '"<isolated-path>"',
    '-executeMethod', 'CarBodyFormsValidation.Run', '-job-worker-count', '2',
    '-logFile', '"<isolated-path>/BodyForms.log"'
)
```

`BodyForms/` receives paired front/rear renders of all 26 factory/kit variants
across 11 cars, plus a mobile-renderer factory comparison. Checks verify visible
changes, an untouched flat surface, a real fold receiving ink, foreground
occlusion and shader compilation. These are functional checks, not an aesthetic
or on-device performance guarantee.
