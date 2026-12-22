# Engine upgrade validation

Run `./Tests/EngineUpgrades/RunValidation.ps1` from PowerShell.
The test uses an isolated project with audio disabled; it does not run Play Mode or change saves in the working editor.

Generated output: `ValidationResult.txt`, `Engine-Garage.png`, `Engine-Default.png`, and `Engine-Turbo.png`.
The art pass also saves Skyline stock/widebody and Porsche stock/GT views plus
`ArtValidationResult.txt`. Tests trace 121 floor rays and 16 side/underside rays
through every car/body-kit enclosure, check the reference inline-six hardware,
and verify that the Porsche camera sees the engine over its wing.

The lifecycle pass runs `UnityEngineShowcaseLifecycleValidation.Run` and writes
`ShowcaseLifecycleResult.txt`. It checks all 26 car/body-kit combinations with an
open hood during car/ancestor deactivation, component disable, same-frame reopening,
and Skyline scene unload. Cleanup must restore meshes without reparenting during
activation callbacks, leaving duplicate bays, or updating a cleared bay definition.

Pure drivetrain checks also cover the 12% Turbo gain in both acceleration- and torque-limited gears, unchanged RPM/gearing, idle, and top-speed cap:

```powershell
dotnet run --project Tests/Powertrain/Powertrain.Checks.csproj
```
