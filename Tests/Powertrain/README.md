# Drivetrain invariants

Run from the project root with the .NET 10 SDK (no Unity or external test packages required):

```powershell
dotnet run --project Tests/Powertrain/Powertrain.Checks.csproj
```

The checks compile the **same** `Assets/Scripts/ArcadePowertrain.cs` used by the
car. Build outputs stay in the ignored test `bin` / `obj` directories.

Checks cover wheel-radius/speed RPM, locked-clutch gear ratios, torque-to-force
identity, shared load/shift force, all gears, bounded acceleration, reverse,
free revs, limiter, reset and invalid ratios at 30, 50 and 100 physics Hz.
Engine-upgrade checks verify Turbo's 12% torque/acceleration gain in both
force-limited and torque-limited gears, unchanged RPM, idle and speed cap.

These prove mechanical/state coupling, **not** whether a recording sounds good.
Idle sample quality and the original CMR2 mix still require listening against a
reference. Unity integration checks must additionally verify that the Rigidbody
uses the model's acceleration and each engine voice uses its RPM.
