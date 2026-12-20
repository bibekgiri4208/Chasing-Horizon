# Engine upgrade validation

Run `./Tests/EngineUpgrades/RunValidation.ps1` from PowerShell.
The test uses an isolated project with audio disabled; it does not run Play Mode or change saves in the working editor.

Generated output: `ValidationResult.txt`, `Engine-Garage.png`, `Engine-Default.png`, and `Engine-Turbo.png`.
The art pass also saves Skyline stock/widebody and Porsche stock/GT views plus
`ArtValidationResult.txt`. Tests trace 121 floor rays and 16 side/underside rays
through every car/body-kit enclosure, check the reference inline-six hardware,
and verify that the Porsche camera sees the engine over its wing.

Pure drivetrain checks also cover the 12% Turbo gain in both acceleration- and torque-limited gears, unchanged RPM/gearing, idle, and top-speed cap:

```powershell
dotnet run --project Tests/Powertrain/Powertrain.Checks.csproj
```
