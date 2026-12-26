# Engine audio checks

Technical asset checks:

```
uv run --no-project --with numpy --with scipy python Tests/EngineAudio/check_assets.py
dotnet run --project Tests/Powertrain/Powertrain.Checks.csproj
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/EngineAudio/run_unity_checks.ps1
```

`UnityEngineAudioChecks.cs` is an isolated batch-editor test. Copy it into an
isolated project's `Assets/Editor` alongside the actual runtime scripts,
`Assets/Cars` prefabs and audio assets (the PowerShell runner does this), then run Unity with `-batchmode -nographics -executeMethod
UnityEngineAudioChecks.Run`. Do not install this runner in the live project.
It imports all profile banks, exercises actual Unity AudioSources/filters and
injects controller telemetry by reflection; it does not claim to be a road test.
The result is `EngineAudioResult.txt` in the isolated project.

The Unity checks also cover compressor fadeout under held full boost,
lift/rebuild, pitch-calibrated starts, recording crossovers, launch response and
garage acceleration at two pedal positions. Held throttle must retain the
loaded engine level at the governor. The PCM checks compare intake detail at
matched loudness between the loaded and coast beds. Authored banks play directly.
Legacy clip smoothing must preserve frame count/pitch calibration,
leave the recording body unchanged outside the 3 ms edge regions, and avoid
overshoot or stereo-channel mixing.

## Listening/Play Mode acceptance (not automated)

In Track or Alpine, select each of the eleven cars through the normal garage.
Use headphones and speakers at a safe volume, with unchanged master gain:

1. Idle for 10 seconds. No ticking loop seam, air-valve release or periodic pops.
2. Gently launch, then accelerate fully through all gears. No silent/notchy
   crossover, doubled firing pitch, octave jump or loudness bump. Pitch must
   follow actual revs, including the shift drop. Compare the six-cylinder BMW
   scream, smoother Skyline, bass-heavy Syclone, and the distinct four-cylinders.
3. Hold a steady RPM, then lift gradually and abruptly. Coast remains audible
   but darker/quieter; the note must not drop merely because the pedal closed.
   Slowly sweep both ways through 1900–2850, 2400–3900 and 4300–6000 RPM.
   Return to idle after redline: no abrupt idle/driving recording switch.
4. Turbo cars: load the engine above 4000 RPM while moving, then lift. Hear
   restrained spool/release, Lancer flutter + a short anti-lag packet. Hold
   full throttle at a steady high RPM for 10 seconds: spool fades, even with
   boost held. Listen for uneven firing and a sharper intake on recovery, with
   a distinct harder cut during a stationary burnout. Hold the coast: no repeating release. Reapply throttle: a brief
   pressure-build accent, not a queued pop burst.
5. NA cars: no turbo hiss/valve release. Check low-body/light intake differences
   between Tofu86, Peugeot and Roadster, not just loudness or pitch differences.
6. Free rev stationary, land from a jump, reverse, brake, sustain/link drifts,
   handbrake, reset, pause/resume and switch cars. No orphaned voices, stale
    boost or idle events. Existing tires/handbrake effects work.
7. Check full throttle + tires + release for listener/output clipping. Profile
   gains are conservative but individual WAV headroom does not guarantee the
   sum of all scene audio cannot clip. Adjust master/profile gains if necessary.

The banks use the project's original source recordings. They are designed
characters, not exact-model recordings.
The final in-game mix needs listening; passing format/state checks alone is
not proof of subjective sound quality.
