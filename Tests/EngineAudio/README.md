# Engine audio checks

Technical asset checks:

```
uv run --no-project --with numpy --with scipy python Tests/EngineAudio/check_assets.py
dotnet run --project Tests/Powertrain/Powertrain.Checks.csproj
```

`UnityEngineAudioChecks.cs` is an isolated batch-editor test. Copy it into an
isolated project's `Assets/Editor` alongside the actual runtime scripts and
audio assets, then run Unity with `-batchmode -nographics -executeMethod
UnityEngineAudioChecks.Run`. Do not install this runner in the live project.
It imports all profile banks, exercises actual Unity AudioSources/filters and
injects controller telemetry by reflection; it does not claim to be a road test.
The result is `EngineAudioResult.txt` in the isolated project.

## Listening/Play Mode acceptance (not automated)

In Track or Alpine, select each of the eight cars through the normal garage.
Use headphones and speakers at a safe volume, with unchanged master gain:

1. Idle for 10 seconds. No ticking loop seam, air-valve release or periodic pops.
2. Gently launch, then accelerate fully through all gears. No silent/notchy
   crossover, doubled firing pitch, octave jump or loudness bump. Pitch must
   follow actual revs, including the shift drop. Compare the six-cylinder BMW
   scream, smoother Skyline, bass-heavy Syclone, and the distinct four-cylinders.
3. Hold a steady RPM, then lift gradually and abruptly. Coast remains audible
   but darker/quieter; the note must not drop merely because the pedal closed.
4. Turbo cars: load the engine above 4000 RPM while moving, then lift. Hear
   restrained spool/release, Lancer flutter + a short anti-lag packet. Hold
   the coast: no repeating release. Reapply throttle: no queued pop burst.
5. NA cars: no turbo hiss/valve release. Check low-body/light intake differences
   between Tofu86, Peugeot and Roadster, not just loudness or pitch differences.
6. Free rev stationary, land from a jump, reverse, brake, sustain/link drifts,
   handbrake, reset, pause/resume and switch cars. No orphaned voices, stale
   boost, idle events, or changed physics. Existing tires/handbrake effects work.
7. Check full throttle + tires + release for listener/output clipping. Profile
   gains are conservative but individual WAV headroom does not guarantee the
   sum of all scene audio cannot clip. Adjust master/profile gains if necessary.

Subjective realism and the final in-game mix need listening; passing format,
state and spectral checks alone is not proof of believable exact-model sound.
