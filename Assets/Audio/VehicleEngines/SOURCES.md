# Vehicle engine banks

Authored derivatives of the project's **existing** engine/compressor recordings.
No original WAV or its importer settings were replaced. These are designed
engine characters, **not recordings of the exact vehicles**.

| Profile | Character | Recording perspective |
|---|---|---|
| BmwM3 | Metallic racing inline-six, raspy top-end | front |
| Skyline | Dense turbo inline-six, spool and blow-off | rear |
| LancerEvo | Aggressive turbo rally four, flutter and lift anti-lag | rear |
| Peugeot | Bright, high-revving raspy rally four (NA interpretation) | front |
| Syclone | Deep turbo V6, strong low/half-order body | rear |
| Tofu86 | Raw naturally aspirated drift four, induction rasp | front |
| RedCoupe | Rounded street turbo four, gravelly midrange | rear |
| Roadster | Lighter, cleaner naturally aspirated four | front |

## Sources and rights

- `../PC Computer - Colin McRae Rally 20 - Lancer/lancer/fm-lancer.wav`,
  `ft-lancer.wav`, `rm-lancer.wav`, `rt-lancer.wav`: recorded combustion beds.
- The same bank's `chatter.wav`: compressor air/rotor texture and rally flutter.
- The same bank's `det1.wav`, `det2.wav`, `det3.wav`: short exhaust transients.
- `../TurboBlow.wav`: air-valve release for the other turbo profiles.

The original pack's `ReadMe.txt` credits **Colin McRae Rally 2.0** and extractor
**YAGTAM**, using bfl-Works. It does not grant a redistribution licence.
These derivatives inherit the source recordings' rights; they are **not CC0**
or newly licensed recordings. Verify rights before distributing the game.
No third-party downloads or generative audio were added.

## Authoring

`Tools/EngineAudio/build_banks.py` rebuilds this directory deterministically
using NumPy/SciPy. Run from the repository:

```
uv run --no-project --with numpy --with scipy python Tools/EngineAudio/build_banks.py
```

Each profile has a dedicated idle, three loaded RPM bands, three coast bands
and three transient variations. Turbo profiles additionally have spool/release.
The engine voices retain the recordings' combustion/mechanical grain. Authored
cylinder firing rates, exhaust/intake resonances, saturation, spectral balance,
and recorded half-order body differ between profiles, not just playback pitch.
Coast beds use matched-RPM filtering and exhaust reflections; their waveform
length matches the loaded bed. Files are mono 44.1 kHz 16-bit PCM, loaded
decompressed to avoid compressed-loop padding and transient latency.

Calibration: idle **1800**, low **2400**, mid **4000**, high **6000 RPM**.
The original four-cylinder front mid/high calibrate to **4160/6120 RPM**;
rear to **4210/6190 RPM**. Six-cylinder profiles remap the firing order to
three pulses per revolution. This does not change the gameplay RPM/redline.
Loops are prepared offline without removing overlap samples. Runtime does not
shorten these loops or add the old four-cylinder tailpipe to a six-cylinder.

`analysis.json` records duration, RMS, peak, loop boundary delta and SHA-256.
This verifies technical properties, not subjective fidelity. Exact-model
realism ultimately requires licensed multi-RPM/load recordings of each engine.
