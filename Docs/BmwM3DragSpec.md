# BMW M3 Drag Spec

Select **Garage > BMW M3 > Customize > Body Kit > Drag Spec**.
Factory and Riveted Widebody remain separate choices. Preview with arrows or
keyboard; Apply or the card saves the choice; Back cancels the preview.

## Reference-specific art

`Assets/3D Models/Cars/BMW M3 Drag Spec/Reference Kit` contains fourteen
native mesh assets, individual reusable part prefabs, the assembled kit,
an inspection car and front/rear/side/top preview images.
The Garage definition is `Assets/Resources/Garage/BmwM3DragSpec.asset`.

- Smooth sculpted front/rear flares, without the Widebody's bolts.
  Closed shells have 18 mm mounting thickness and 180 mm inboard returns.
- Angular three-duct front bumper, recessed white LED strips, paired canards
  and a stepped swept splitter, without splitter stays.
- Low central hollow hood scoop and two banks of four recessed hood louvers.
- Slotted side skirts with projecting lower rails and diagonal bridges.
- Stepped rear bumper, red center reflector and six-fin diffuser.
- Two large, hollow, polished exhaust tips in the center.
- Six rear-window louver blades fitted to the actual glass slope.
- Low raised ducktail with downturned ends, not the Widebody's tall GT wing.

The E36 grille, cabin, lamps and original multispoke wheel/rim artwork remain.
Visual wheel track follows the flares; diameter and wheel meshes are unchanged.
Factory restores the original body, ink, wheel transforms and exhaust outlets.
All eight existing paints work; ducts, alloy, LEDs and reflector stay fixed.
Inspection renders use reference purple; Garage uses the user's selected paint.
No factory prefab, existing widebody assets, scenes, colliders or handling are edited.
No geometry is generated at runtime.

## Authoring

Menu: `Tools > Chasing Horizon > BMW M3 Drag Spec`.
Generation refuses to overwrite an existing kit.
`Refine Saved Surfaces and Refresh Views` updates the fourteen native part
meshes in place, preserving their GUIDs, prefab connections and Garage definition.

`BmwM3DragSpecValidation.ValidateSavedKit` checks persistent art, mesh channels,
normals/winding, solid fenders, inboard coverage, tire/road clearances,
exhaust mouths and Factory/Widebody/Drag switching with all eight paints.
It does not change saved Garage preferences.
These source-project checks pass in Unity **6000.7.0f1**, including solid
spoiler geometry and feet fitted to the actual trunk surface.
The recorded report is `Tests/CarLook/BmwM3DragSpecArtResult.txt`.

### Hood surface repair

`Repair Hood Vents and Windshield Edge` updates only the hood, fitted inspection
shell and runtime body mesh, preserving their asset GUIDs and all other kit parts.
The 8 mm painted vent returns no longer share faces with the black liners
(which start 11 mm below the hood). The inset blades have closed undersides
and remain clear of the hood skin. The hood stops ahead of the windshield/cowl,
uses opaque source faces only, and the body keeps the complete original glass
submesh with its original UVs and glass material.

Additional `HoodGlancingLeft`, `HoodGlancingRight`, `HoodGlancingFront` and
`WindshieldEdge` previews cover the shallow viewing angles.

`BmwM3DragSpecValidation.Run` additionally tests Garage interaction,
independent saves and Track/Alpine Endless spawns. Run it only in a disposable
batch-mode project containing a `BmwDragSpecValidation.disposable` marker,
without `-quit`; it exits itself. It changes that copy's company name,
preferences and open scenes.
Copy `Assets`, `Packages` and `ProjectSettings`, but let Unity create a fresh
`Library`; copied script-import caches can leave ScriptableObjects unresolved.
