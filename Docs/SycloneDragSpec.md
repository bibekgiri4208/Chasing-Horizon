# Syclone Drag Spec

Select **Garage > Syclone > Customize > Body Kit > Drag Spec**. Preview with
the arrows or keyboard, apply with the Drag Spec card or Apply, and cancel
with Back to restore the saved kit. Factory and Riveted Widebody remain available.
Peugeot and BMW M3 also offer their own Drag Spec; the remaining cars retain two choices.

## Art

Native meshes, reusable part prefabs, an assembled inspection prefab and six
standard views, two low rear views and isolated inside/underside views live in
`Assets/3D Models/Cars/Syclone Drag Spec/Reference Kit`.
The Garage definition is `Assets/Resources/Garage/SycloneDragSpec.asset`.

- High-rise hollow hood scoop and metal hood pins. The closed shell includes
  an inner chamber, sealed rear and floor, and a flange fitted to the actual hood.
- Close-fitting graphite front/rear wheel-arch fenders, not widebody extensions.
  Maximum half-width is 0.588 units on both axles, with a slim arch band,
  substantial closed inner shells, 180 mm inboard wheel-well returns, rolled lips and closed end caps. Visible from behind
  and underneath.
- Square-lamp front bumper, splitter and two alloy support rods.
- Extended skirts and three hollow side-exit pipes on each side.
- Shallow stepped rear valance and reflectors.
- Compact paintable cab-mounted spoiler with a red center lens: narrower span
  and shorter overhang to follow the reference.
- Exact original wheel meshes, rims, materials, size and stance.

All eight paints are supported. Graphite, tires, exhaust hardware and alloy
remain fixed. Afterfire follows all six side-facing outlets. Kit switching
restores the original body, panel ink, wheels/materials, stance and exhaust.
Source car prefabs, scenes, brake-light meshes, colliders and handling settings
are not edited. Mesh generation is editor-only.

## Authoring and validation

Editor menu: `Tools > Chasing Horizon > Syclone Drag Spec`.
Generation deliberately refuses to overwrite an existing kit. Preserve the
old output and resource definition before rebuilding.
The repair command updates the existing native mesh assets in place, preserving
their GUIDs, prefab connections and saved Garage choice.
`Refit Stock Width Wheel Fenders` changes only the four wheel-fender meshes;
it retains the original wheels and the existing intake, spoiler and other parts.

Run `SycloneDragSpecValidation.Run` with Unity `-batchmode -executeMethod`
in a **disposable project copy**, without `-quit`: the test exits itself.
It changes that copy's company name, preferences and open scenes.

Validated in Unity 6000.7.0f1:

- Persistent meshes, materials, UV0/UV1, normals, winding and finite data.
- Four tire clearances and road clearance.
- Stock-width fender limits, close to the original tire envelope, and a slim
  radial arch band to prevent widebody dimensions from returning.
- Closed, consistently wound solid fenders and intake, with normal backface
  culling enabled. Both fender faces have measured thickness; the scoop's flange
  is checked against the hood along both sides, including between mesh stations.
- Factory/Widebody/Drag Spec round trips, including exact original wheel
  meshes/materials/size/stance and child rim visibility.
- All eight paints and six outward-facing afterfire ignition flashes.
- Independent saves; Garage cards, keyboard wrapping, preview/cancel/apply.
- Saved Drag Spec on Track and Alpine Endless; Factory course restoration.
- Existing Syclone widebody and Peugeot kit integration regressions passed.
