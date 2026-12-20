# Engine upgrades

Garage → **Upgrade** (below Customize) → **Engine** → **Default / Turbo**.

- The taller garage surround accommodates the extra button without overlapping Back / Use Car.
- Upgrade follows the Customize card/header styling. Engine options remain locked until Engine is selected.
- Arrows and keyboard/gamepad focus preview the engine without saving. Click an option or **Equip** to save it for that car.
- Escape / gamepad Cancel returns to categories first, closing the hood and discarding uncommitted previews. Back leaves Upgrade and restores the car selector.
- Default uses original power. Turbo adds **12% engine torque and powered acceleration**; the existing speed caps, gearing, brakes, suspension, and cosmetic Tunes remain unchanged.
- `TrackCarSelection` applies the saved upgrade before the chosen driving car activates, on every track.

## Showroom art

`Assets/Resources/Garage/Engines/` contains editable native Default / Turbo engine prefabs, materials, and per-car/per-body-kit bay definitions. The Turbo model adds a compressor scroll and visible impeller, turbine, wastegate, charge piping, silicone coupler, and intercooler.

`CarEngineShowcase` uses baked mesh partitions to open the actual body/hood and its panel ink, animates the hinge, and positions the engine inside a recessed bay. The close-up camera restores its original framing on exit. The Porsche 911 opens its rear engine deck and is viewed from behind. These are stylized shared engine models, not mechanically exact replicas of each car's real engine.

Nothing cuts imported meshes at runtime or modifies source car prefabs/colliders. Closing, disabling, or leaving Upgrade restores the exact original mesh references. Engine/bay geometry exists only on the menu showcase.

## Authoring / extending

- **Tools → Chasing Horizon → Author Engine Upgrades** rebuilds generated art and migrates only the garage/Upgrade UI in the main-menu scene. Save scene work before using it.
- Re-run the authoring command after changing a car body or body kit. `HoodBox` in `Assets/Editor/EngineUpgradeAuthoring.cs` defines each car's root-local opening.
- Keep `GarageEngines` option IDs append-only. Add new performance categories separately from cosmetic Customize / Tunes.
- `MainMenuBuilder` also includes Upgrade when rebuilding the garage.

## Checks

`dotnet run --project Tests/Powertrain/Powertrain.Checks.csproj`

`Tests/EngineUpgrades/RunValidation.ps1` runs a silent disposable Unity project: all cars/body kits, menu controls, engine previews and persistence, exact hood restoration, screenshots, and saved Turbo on all four tracks.
