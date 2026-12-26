# Vehicle engine banks

Authored derivatives of the project's **existing** engine/compressor recordings.
The original source WAVs and import settings are preserved. These are designed
engine characters, **not recordings of the exact vehicles**.

| Profile | Character | Recording perspective |
|---|---|---|
| BmwM3 | Metallic racing inline-six, raspy top-end | front |
| Skyline | Dense turbo inline-six, spool and blow-off | rear + intake |
| LancerEvo | Aggressive turbo rally four, flutter and lift anti-lag | rear + intake |
| Peugeot | Bright, high-revving raspy rally four (NA interpretation) | front |
| Syclone | Deep turbo V6, strong low/half-order body | rear + intake |
| Tofu86 | Raw naturally aspirated drift four, induction rasp | front |
| RedCoupe | Rounded street turbo four, gravelly midrange | rear + intake |
| Roadster | Lighter, cleaner naturally aspirated four | front |
| Porsche911 | Naturally aspirated flat-six, paired-bank growl and intake howl | front |
| DodgeViper | Naturally aspirated V10, five-cylinder bank and side-pipe body | rear + intake |
| Wrangler | Naturally aspirated utility six, softer exhaust and low-register pull | rear + intake |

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

Each profile has a dedicated idle, three loaded RPM bands, three coast bands,
an 11-second intake take and three transient variations. Turbo profiles
additionally have spool/release.
The engine voices retain the recordings' combustion/mechanical grain. Authored
cylinder firing rates, exhaust/intake resonances, saturation, spectral balance,
and recorded half-order body differ between profiles, not just playback pitch.
Coast beds use matched-RPM filtering and exhaust reflections; their waveform
length matches the loaded bed. Loaded beds add a parallel dry intake path
from the front mic, matched by firing rate and scaled by energy per car.
The additional intake take uses different front-mic sections at 4800 RPM.
Its mid/high balance follows the recorded pulse envelope and its playback
is independent of the 6 and 7.2 second exhaust loop points.
Files are mono 44.1 kHz 16-bit PCM, loaded
decompressed to avoid compressed-loop padding and transient latency.

Clip calibration: idle **2250**, low **2400**, mid **4000**, high **6000 RPM**.
Idle plays at **1800 RPM** (.8x); this leaves enough pitch range for it to
stay synchronized even while silent at 6500 RPM.
The front mid/high firing tones measure **138.25/204.1 Hz**, rear **140.25/206.54 Hz**.
The corresponding four-, six- and ten-cylinder rates use two, three and five
pulses per revolution. Longer takes are assembled with phase-aligned overlaps
on a circular timeline, including across sample zero. The 4/4/6/7.2 second
beds contain whole firing cycles. Matched coast and loaded beds share their
cut point and playback rate. Runtime uses the imported PCM directly.

`analysis.json` records duration, RMS, peak, loop boundary delta and SHA-256.
This verifies technical properties, not subjective fidelity. Exact-model
realism ultimately requires licensed multi-RPM/load recordings of each engine.
