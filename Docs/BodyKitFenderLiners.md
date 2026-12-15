# Deep wheel-well returns — all body kits

All ten kits are covered:

| Car | Kits |
| --- | --- |
| Red Coupe | Riveted Widebody |
| Skyline | Riveted Widebody |
| Roadster | Riveted Widebody |
| BMW M3 | Riveted Widebody |
| Tofu86 | Riveted Widebody |
| Lancer Evo | Riveted Widebody |
| Syclone | Riveted Widebody, Drag Spec |
| Peugeot | Riveted Widebody, Drag Spec |

The four Peugeot Drag Spec fenders already have deep closed returns. The other
36 fenders receive tapered inner shells, from at least 18 mm at their mounts to
180 mm at the wheel-well return. These hide the original bodywork behind the
arches without changing each kit's existing exterior panels, paint, rivets,
gaskets, materials, wheel meshes or stance.

Existing shell end caps are corrected where necessary so the returns face
outward and remain visible with normal backface culling. No two-sided shader
workaround, runtime mesh generation, factory-car, scene, collider or handling
changes are used.

## Authoring

`BodyKitFenderLinerAuthoring.InsidePoint` is shared by the existing widebody and
Syclone Drag Spec generators so new authoring does not reintroduce thin shells.
The Peugeot Drag Spec retains its already-correct custom liner geometry.

Editor menu: **Tools → Chasing Horizon → All Body Kits**.

Use a disposable Unity 6000.7.0f1 project copy:

- `-batchmode -executeMethod BodyKitFenderLinerAuthoring.RepairAll -quit`
- `-batchmode -executeMethod BodyKitFenderLinerAuthoring.ValidateAll -quit`
- `-batchmode -executeMethod BodyKitFenderLinerAuthoring.RefreshAllViews -quit`

The repair moves only paired inner-shell vertices. The migration records
original mesh data in `Library/BodyKitFenderLiners/` and checks unchanged exterior
and hardware positions, UVs, unaffected normals, material-slot membership and
asset GUIDs. Triangle connectivity is preserved; only winding may be corrected.

Validation covers all 40 fenders, shell closure/winding, inboard coverage rays,
four conservative tyre cylinders and road clearance per kit, all eight paints,
and exact Factory restoration on all eight cars.

Results:

- `Library/BodyKitFenderLinerRepair.result`
- `Library/BodyKitFenderLinerValidation.result`

Each kit's `Reference Kit/Previews/` contains refreshed standard views and
`FrontFenderInside` / `RearFenderInside` renders of its actual inner returns.
