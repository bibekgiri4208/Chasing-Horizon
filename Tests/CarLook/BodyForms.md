# Interior toon body accents

[Previous and revised linework](BodyContourComparison.png) ·
[Validation results](BodyFormsValidationResult.txt)

Adds interior definition to factory bodies and fitted kits without enabling the
rejected legacy mesh-edge strokes or changing overall lighting.

- A car-only shader pass records view-space normals, glass, factory and fitted
  panel regions and inverse view depth, depth-tested against the opaque scene.
- A stroke needs support from multiple directions. A five-tap cross filter
  smooths only the stroke and inset shading mask. Small isolated facets drop out; flush
  kit seams remain visible even when the panels share a normal.
- With TAA, driving cameras reproject the previous stroke mask using the car's
  motion vectors. A second channel stores a depth key to reject newly exposed
  surfaces. Camera cuts, world shifts and resolution changes start fresh.
  The parked menu car averages coverage separately while its pose is fixed.
- The shell uses the engine opening in car coordinates, extended where the
  hood stamping continues toward the grille. Both lids on the 911 are masked.
  Dedicated hood meshes opt out across all slots. Raised lids also block
  outlines from nearby parts without producing their own exterior stroke.
- Riveted fenders and explicit [surface finishes](Coachwork.md) use panel
  borders instead of tracing each fastener or spoke. Planar slopes and paint
  changes do not generate ink.
- Accents stay inside visible body coverage and fade with distance.
  The silhouette (four pixels at 1080p) keeps a solid core with a softer outer edge.
  Exterior ink writes depth only where visible so late road paint stays behind it.
- Fasteners and fender contact-shade materials opt out to avoid noisy tiny edges.
- Factory/kit geometry, paint settings, physics and scene lighting are unchanged.
  Legacy `Panel Ink.mat` stays at zero width.

Both PC and Mobile renderer assets expose the controls on the existing
`Car Outer Silhouette` feature:

| Control | Default |
| --- | --- |
| Body detail width in pixels at 1080p | 1.55 |
| Body detail strength | 0.88 |
| Body crease angle | 35 degrees |
| Body detail shade strength | 0.20 |

Set body detail width to zero to skip the interior normal/depth pass,
stroke mask and filtered composite. Mobile
renderer correctness is tested in the Windows editor, not device performance.
It is screen-space, so very small/subpixel features can vary with viewing angle.

## Reproduce

Use an isolated project, never batch-open the active working editor. The preparation
script disables audio in the copy before Unity starts:

```powershell
& 'Tests/CarLook/PrepareInnerShadingValidation.ps1' -Destination '<isolated-path>'
Start-Process 'D:/Unity Editor/6000.7.0f1/Editor/Unity.exe' -WindowStyle Hidden -Wait -ArgumentList @(
    '-batchmode', '-force-d3d11', '-noaudio', '-projectPath', '"<isolated-path>"',
    '-executeMethod', 'CarBodyFormsValidation.Run', '-job-worker-count', '2',
    '-logFile', '"<isolated-path>/BodyForms.log"'
)
```

`BodyForms/` receives front, rear-quarter and chase renders of all 26 factory/kit
variants across 10 cars, plus a mobile-renderer factory comparison. A top-down
comparison checks the centre of each closed hood. Each raised lid is rendered
in isolation and compared with the entire ink feature disabled. Other checks verify
continuous contrast along a flush kit joint, clean adjacent paint, a real fold
receiving ink, exclusion of hardware and automatic silhouette-only trim, foreground
occlusion, late road paint and shader compilation. These are functional checks, not an aesthetic
or on-device performance guarantee.
