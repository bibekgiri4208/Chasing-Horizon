# Fender mounting finish and readable fasteners

[Close-up comparison](../Tests/CarLook/FenderFinishComparison.png) ·
[Validation results](../Tests/CarLook/FenderFinishValidationResult.txt)

This is an editor bake of the **60 existing fenders across all 15 body kits**,
not another global outline or lighting filter.

- Refines the existing shell topology before fitting; it does not replace each
  vehicle's flare with a generic arch.
- Fits the outward skin against the actual fitted chassis. Projected triangle
  intersections check the interiors of the panels, not just their vertices.
- Fairs the mounting collar, keeps continuous paint UVs and smooth design normals,
  and shades the real mounting return. No second floating outline ribbon.
- Replaces existing tiny hardware with 13 mm bevelled hex heads, dark recessed
  sockets and 17 mm washers. Counts and mounting locations are retained. Smooth
  Drag Spec/Aero Style fenders do not gain unwanted rivets.
- Uses dedicated fixed-colour steel/contact materials, unaffected by paint choice.
- Preserves wheel-opening Y/Z profiles, deep wheel-well returns, mesh GUIDs,
  source car prefabs, wheels, handling, scene settings and the outer outline.
- Wrangler front hood-apron anchors get a limited downward fairing; their square
  flare profile is retained.

Only mesh assets, their finish labels, and material arrays on the 60 reusable
fender part prefabs change. Kit and inspection prefabs inherit those parts.
There is no runtime generation or new per-frame processing.

## Authoring

`Tools > Chasing Horizon > Bodywork > Clean Fender Mounts and Fasteners`

The `CH.FenderMountFinish.v1` asset label makes repeat application a no-op.
Apply this finishing pass after regenerating original kit art; do not run the
historical thin-shell migration over finished meshes.

## Reproduce validation

Prepare an isolated project, never batch-open the working editor:

```powershell
& 'Tests/CarLook/PrepareInnerShadingValidation.ps1' `
    -Destination '<isolated-path>' -IncludeFenderFinish
Start-Process 'D:/Unity Editor/6000.7.0f1/Editor/Unity.exe' -Wait -ArgumentList @(
    '-batchmode', '-force-d3d11', '-noaudio', '-projectPath', '"<isolated-path>"',
    '-executeMethod', 'FenderFinishValidation.Run', '-job-worker-count', '2',
    '-logFile', '"<isolated-path>/FenderFinish.log"'
)
```

`FenderFinish/` receives front/rear close-ups and whole-car captures for all kits.
Checks cover all 60 meshes, winding/normals/UVs, exact projected body intersections,
hardware counts, bounded width, mounting materials, preserved factory prefabs
and idempotence. Before/after images require a pre-finish project snapshot;
running on the already-finished assets checks preservation and idempotence.
