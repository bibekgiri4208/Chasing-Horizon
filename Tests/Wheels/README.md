# Drift wheel pack

Sixteen bevelled 3D rim designs: eight from the supplied PDF and eight additions
from `Chasing Horizon Drift Wheel Pack.png`, plus the original Factory option.
The additions are Retro 3, Cross 4, 4-Petal, 3-Piece 4-Spoke, Triangle 5,
Star 5, Slotted 12, and Double 3-Spoke. IDs 0–8 remain unchanged.
Models and their five materials are in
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

Run `Tests/Wheels/RunValidation.ps1` to prepare and validate a silent disposable
project, including images. It never opens or saves the working editor's scene.
Use `Tests/Wheels/RunValidation.ps1 -TofuStock` for the Tofu86 stock-rim
migration checks: exact shared mesh/material in prefab and showroom, retained
rim/tire envelopes and mounts, unchanged body/colliders, idempotent authoring,
and stock/custom/Factory restore on Training Track and Alpine Endless.
Results and before/after close-ups are checked in as `TofuStockValidation.txt`
and `TofuStock-Before.png` / `TofuStock-After.png`.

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
main-menu selection and immediate livery focus transfer without lingering highlights, no duplicate wheel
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
retaining solid mechanical geometry (normally a 1,500-triangle ceiling).
The additional 3-Piece design alone allows 2,400 triangles for its separate
assembly flange and twenty three-dimensional fasteners; other designs retain
the 1,500-triangle ceiling. The new petal and slotted faces are checked for
actual through-openings, and normalized bounds/material metadata are checked
for every mesh. Menu and driving tests include IDs 9–16.

Depth inspection additionally writes `WheelDepthAfter`, containing angled,
side-on, triangle-wireframe and fitted close-ups for every rim. To inspect a
pack without rebuilding it, run `UnityDriftWheelDepthValidation.Inspect` with
`-quit`; it writes `WheelDepthBefore`.

Checked-in depth captures are in `Depth/`. The sixteen-design pack passes
all 448 car/kit/design fitment combinations and the garage/driving tests.
Templates contain 730–2,250 triangles before substituting the retained factory
barrel; see `FitmentValidation.txt` for individual counts. The new Double
3-Spoke is also verified after loading Training Track and Alpine Endless.
Editable OBJ versions are in
`ArtSource/DriftWheels`; only the menu pictograms are 2D graphics.

`FactoryWheelComparison` output compares Factory / 6-Spoke / 5-Spoke Deep from
identical front, 35° and 65° camera poses. This checks tire-contact position,
the retained lip thickness and the original inner-barrel shading directly.
Checked-in comparisons are in `FactoryFit/`, ordered left to right:
Factory, 6-Spoke, 5-Spoke Deep. The new faces intentionally attach farther
outward than the recessed factory spokes, without changing the approved
barrel shading, lip, or structural thickness.
