# Engine audio

Assign **Engine Profile** on a prefab's `CarEngineAudio` to any of the three
`EngineSimulationProfile` assets in `Assets/Audio/Engine Audio Simulation`.
The component reads the local `ArcadeCarController`. Turn off **Player Car Mix**
for world-only emitters. Car authoring defaults:

| Bank | Cars | Soft / hard RPM | Cut hold / neutral window |
| --- | --- | --- | --- |
| BAC_Mono | Red Coupe, Tofu86, Roadster, Lancer_Evo, Peugeot | 8950 / 9000 | 0 / 50 ms |
| Ferr_458 | Porsche 911, Dodge Viper | 8800 / 8900 | 0 / 10 ms |
| Procar | BMW M3, Skyline, Syclone, Wrangler | 9000 / 9000 | 150 / 100 ms |

## Reference and adaptations

Source: [Mark Easting's simulator](https://markeasting.github.io/engine/),
[`engine/assets/index-8bea84d0.js`](https://github.com/markeasting/markeasting.github.io/tree/master/engine)
SHA-256 `28d650991f5c5c5aa1fb7a85e8b738b3b431683223cf787a058a92929d4c7aba`.
The importer reads the `Gm`, `Lg`, `Vg` and `qg` literals from a separate
download. It prepares 16 referenced stereo WAVs, three idle clips and three
profiles. For discontinuous edges it matches stereo phase by correlation
and overlaps the ends with a raised cosine (at most 18 ms).

`prepare_engine.py` masters the 12 driving takes offline. It estimates clipped
BAC peaks from local harmonics, anchors the 458's low frequencies in the
fuller mic, and reduces the Procar's 210 Hz resonance. Stereo-linked level
correction and EQ wrap around each loop.

The simulator has no standalone idle recordings. The importer builds each
idle from only the matching profile's two low-band WAVs. It re-spaces exhaust
pulses from `offLow` at idle cadence and uses `onLow` for mechanical detail.
The source recordings in the download are read-only.
Reimport from the **original** download, never from the prepared loops:

```powershell
uv run --no-project --with numpy --with scipy --with json5 python Tools/EngineAudio/import_simulator.py "path\to\engine"
```

`EngineSimulationProfile.Evaluate` ports `Qg.applySounds`. The four combustion
loops use the product of cosine fades over 3000–6500 RPM and 0–1 throttle,
with `(rpm - recordingRpm) * 0.2` cents of detune. Only BAC_Mono and Ferr_458
use `Gm`'s two gear-dependent loops. The
limiter is unpitched, with linear gain from 93% of soft limit to hard limit.
The profile assets contain the individual gains, including those above unity.
A shared 0.25 output trim precedes the car master and Unity spatial attenuation.

`CarEngineAudio` substitutes a native-pitch idle for the simulator's coast
layer at rest. A cosine crossfade hands off to coast over 1800–2700 RPM;
both follow closed-throttle gain. To match shaft speed, each of the four
driving layers plays at its reference pitch at 5000 RPM times `rpm / 5000`.
The shared correction cancels the simulator's exponential pitch slope while
retaining relative tuning, crossover RPM and the reference evaluator.
Gearbox gain is trimmed to 35% and follows wheel coupling and shift torque.
The limiter input is scaled separately to the
profile's ceiling, using the car's free-rev limit for unloaded revs and burnouts.
Brief road-speed governor contact and wheelspin spikes don't trigger cuts.
The controller supplies shift timing and
shaft speed; the bank supplies the brief neutral window and 0.8 downshift blip.
For coupled driving the load blend uses 45% pedal and 55% delivered load,
bounded by clutch torque on upshifts. The simulator's 0.2 throttle step
is time-scaled at 60 Hz. Cuts follow the
controller, with profile hold and 100 ms recovery. Simulator inertia, ratios,
damping and the UI-only limiter lamp hold are not audio inputs.

## Checks

```powershell
uv run --no-project --with numpy --with scipy python Tests/EngineAudio/check_assets.py
dotnet run --project Tests/Powertrain/Powertrain.Checks.csproj
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/EngineAudio/run_unity_checks.ps1
```

The Unity runner copies the scripts, audio and car prefabs to a disposable
project. `reference.csv` is a capture of the original `Qg.applySounds` with
`Xg` defaults: input RPM/throttle/gear, then gain and `2^(detune/1200)`
for each loop, omitting the absent Procar transmission pair. Tests also step
the actual `ArcadePowertrain` with each prefab's settings and feed the resulting
controller telemetry to Unity AudioSources. `Validation.md` contains historical
results for the older banks.

For final listening in Play Mode, idle each profile through a full loop, sweep
both ways across 1800–3000 RPM, lift gradually and abruptly, shift, hold a stationary
burnout, reverse, drift, reset and pause/resume. Check fourth at 54 km/h under
power, a light cruise into sixth, and gear retention during linked drifts and
brief wheelspin bursts. Listen for power falling away and returning during
each upshift. Coast in a straight line, tap the throttle, then enter a slide:
rolling contact should follow road speed through the tap and give way to
scrub in the slide. Orbit the stationary car and switch between cockpit and
chase views to check placement. The peak bound covers the engine layers only.
