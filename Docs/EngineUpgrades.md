# Engine upgrades

Garage → **Upgrade** (below Customize) → **Engine** → **Default / Turbo**.

- The taller garage surround accommodates the extra button without overlapping Back / Use Car.
- Upgrade follows the Customize card/header styling. Engine options remain locked until Engine is selected.
- Arrows and keyboard/gamepad focus preview the engine without saving. Click an option or **Equip** to save it for that car.
- Escape / gamepad Cancel returns to categories first, closing the hood and discarding uncommitted previews. Back leaves Upgrade and restores the car selector.
- Default uses original power. Turbo adds **12% engine torque and powered acceleration**; the existing speed caps, gearing, brakes, suspension, and cosmetic Tunes remain unchanged.
- `TrackCarSelection` applies the saved upgrade before the chosen driving car activates, on every track.

## Showroom art

`Assets/Resources/Garage/Engines/` contains editable native Default / Turbo engine prefabs, materials, and per-car/per-body-kit bay definitions. The Turbo model follows the supplied image in `ArtSource/Engine Upgrades/`: six raised alloy runners, a long red side cover, large stepped silver compressor with a deep black intake, curved charcoal ducts and silver clamps, a finned front intercooler, and a yellow filler cap.

`CarEngineShowcase` uses baked mesh partitions to open the actual body/hood and its panel ink, animates the hinge, and positions the engine inside a recessed bay. Each car/body kit has a continuous opaque floor, four full-height walls, and overlapping body-fitted rim flanges; this lining is independent of engine scale and stays in place for both options. The close-up camera restores its original framing on exit. The Porsche 911 has separate inspection views: stock uses a rear-quarter view; GT folds the lid past vertical and looks down from the cabin side, clearing the large wing without hiding/removing it. The engine is oriented toward the inspection view. These are stylized shared engine models, not mechanically exact replicas of each car's real engine.

Nothing cuts imported meshes at runtime or modifies source car prefabs/colliders. Closing, disabling, or leaving Upgrade restores the exact original mesh references. Engine/bay geometry exists only on the menu showcase.
Generated parts are hidden and retired in place before deferred destruction, not
reparented during car activation/deactivation. This also supports same-frame
close/reopen and switching cars while inspecting an engine.

## Authoring / extending

- **Tools → Chasing Horizon → Author Engine Upgrades** rebuilds generated art and migrates only the garage/Upgrade UI in the main-menu scene. Save scene work before using it.
- Re-run the authoring command after changing a car body or body kit. `HoodBox` in `Assets/Editor/EngineUpgradeAuthoring.cs` defines each car's root-local opening.
- `TurboReferenceEngineAuthoring.cs` builds the reference-style Turbo hardware; `EngineCompartmentAuthoring.cs` fits the opaque enclosure to the actual body surface. Neither generates colliders.
- **Tools → Chasing Horizon → Refresh Engine Inspection Cameras** updates the generated per-kit camera/lid/model-orientation presets without rebuilding the engine or body meshes.
- Keep `GarageEngines` option IDs append-only. Add new performance categories separately from cosmetic Customize / Tunes.
- `MainMenuBuilder` also includes Upgrade when rebuilding the garage.

## Checks

`dotnet run --project Tests/Powertrain/Powertrain.Checks.csproj`

`Tests/EngineUpgrades/RunValidation.ps1` runs a silent disposable Unity project: all cars/body kits, floor/side coverage rays, reference-model features, menu controls, engine previews and persistence, exact hood restoration, screenshots, and saved Turbo on all four tracks. The separate art pass captures Skyline stock/widebody and Porsche stock/GT, and checks that at least four of the six intake runners are visible rather than hidden by the Porsche's hood or wing.
