# Drift wheel pack

Eight bevelled 3D rim designs from the supplied PDF specifications, plus the original
Factory option. Models and their five materials are in
`Assets/Resources/Garage/DriftWheelPack`. Rebuild with
**Tools > Chasing Horizon > Build Drift Wheel Pack**.

Rims fit the original alloy mesh's local bounds independently at all four
corners. Original tires, tire size, axle transforms, suspension, camber and
body-kit stance remain unchanged. Each face points outwards regardless of import
axis; Turbine uses a mirrored model on the opposite side.
Selections save separately per car and load before driving initialization.

The PDF's written specifications override its inconsistent concept art:
six split Y spokes, twenty cross-laced mesh beams, eight Dish slots, five
four-section Turbine blades, five lugs, and the specified colors and radii.
The original tire-contact lip and barrel use retained factory geometry, UVs
and shading. Spoke attachment ends use the earlier outward position just behind
the outer lip, while the approved design depth and thickness scales remain
unchanged. Only the attachment ends are matched to the lip's flared opening.

## Validation

Use a disposable project copy, never the working editor (the test uses its own
PlayerPrefs company namespace). Copy `UnityDriftWheelValidation.cs`,
`UnityDriftWheelDepthValidation.cs`, and `UnityFactoryWheelInspection.cs`
into the copy's `Assets/Editor`, then run:

```
Unity.exe -batchmode -projectPath "<copy>" -executeMethod UnityDriftWheelValidation.Run -logFile "<log>"
```

Do not add `-quit`. The runner exits itself. `-nographics` skips images.
Checks every car/body-kit/design combination, exact original rim envelopes,
unchanged tire meshes and stance, Factory restore, instance reuse, per-car
saves, short menu labels, vector rim icons, preview/apply, list scrolling,
keyboard list navigation, red-only hover without focus outlines on Wheels and
Body Kit rows, confined/wrapping list navigation with explicit cancel-to-category,
immediate main-menu and livery focus transfer without lingering highlights, no duplicate wheel
footer text, padded rounded-scrollbar containment at top/middle/bottom, disabled
submenu previews after returning to categories, and both maps.
Writes `DriftWheelFitment.result`, `DriftWheelValidation.result`,
`DriftWheelModels.png`, `DriftWheelCars.png`, `DriftWheelMenu.png`,
`DriftWheelMenu-Scrolled.png`, `DriftBodyKitMenu.png`, and `DriftSubmenuPreview.png`.

For UI changes, use `-executeMethod UnityDriftWheelValidation.RunMenu` instead:
this checks the existing pack's fitment, menu and both maps without rebuilding
the approved models or materials.

Checked-in results: `FitmentValidation.txt`, `GarageAndDrivingValidation.txt`.
Screenshots: `Models.png`, `Cars.png`, `Customization.png`,
`Customization-Scrolled.png`, `BodyKit.png`, `SubmenuPreview.png`.
The runner also requires untextured design-face materials, substantial 3D depth,
raised cap geometry, actual recessed lug hardware, the unchanged factory barrel
material and UVs, the outward lip attachment, and unchanged axial proportions. The written design
dimensions remain the guide; triangle-count estimates are secondary to
retaining solid mechanical geometry (a strict 1,500-triangle ceiling applies).

Depth inspection additionally writes `WheelDepthAfter`, containing angled,
side-on, triangle-wireframe and fitted close-ups for every rim. To inspect a
pack without rebuilding it, run `UnityDriftWheelDepthValidation.Inspect` with
`-quit`; it writes `WheelDepthBefore`.

Checked-in depth captures are in `Depth/`. The revised solid geometry passes
all 160 fitment combinations and the garage/driving tests; design templates
contain 770–1,058 triangles before substituting the retained factory barrel.
Editable OBJ versions are in
`ArtSource/DriftWheels`; only the menu pictograms are 2D graphics.

`FactoryWheelComparison` output compares Factory / 6-Spoke / 5-Spoke Deep from
identical front, 35° and 65° camera poses. This checks tire-contact position,
the retained lip thickness and the original inner-barrel shading directly.
Checked-in comparisons are in `FactoryFit/`, ordered left to right:
Factory, 6-Spoke, 5-Spoke Deep. The new faces intentionally attach farther
outward than the recessed factory spokes, without changing the approved
barrel shading, lip, or structural thickness.
