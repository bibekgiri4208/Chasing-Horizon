# Stationary tire grip

`ArcadeCarController` now resists creep only below 0.25 m/s relative to the
ground, with at least three supported tires, no pedal input and no active drift.
Landing motion, fast yaw and slopes over 40 degrees bypass it. Correction is
force-limited to 6 m/s² and accounts for gravity plus the suspension/anti-roll
forces already accumulated this physics tick. It never freezes or repositions
the car, and does not suppress vertical suspension travel.

For isolated integration checks, copy `UnityIdleHoldChecks.cs` to the existing
Alpine validation project's `Assets/Editor` and run Unity with
`-batchmode -nographics -noaudio -executeMethod UnityIdleHoldChecks.Run`.
The project must contain the current scripts and six real car prefabs.
Read `IdleHoldResult.txt` after Unity exits.

Checks reproduce creep with the hold disabled, compare ten seconds at idle,
exercise all six cars on flat and compound slopes, verify accelerator/reverse
release and normal coasting, and check airborne/landing/drifting/support guards,
moving-ground relative speed and existing suspension support.
It also checks ten seconds of rest on the actual Alpine road at three locations,
including a handbrake parking case.
No keyboard/gamepad input or editor-window automation is used.

Measured compound-slope creep over ten seconds: **0.952 m before, under 1 mm
after**. All six prefabs passed. The three actual Alpine locations measured
under 0.1 mm of horizontal displacement over ten seconds.
