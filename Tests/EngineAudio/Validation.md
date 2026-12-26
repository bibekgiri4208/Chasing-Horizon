# Simulator banks and drift gearing

Unity 6000.7.0f1 isolated checks passed for all 11 prefabs. All three banks
matched the 24 captured JavaScript mix cases within 0.00001 gain and pitch.
The controller/powertrain tests covered throttle, lift, shifts, reverse, free
rev limiter recovery, reset, pause, resume and cleanup. All 11 cars shifted
at 22.9–23.5, 35.9–37.0 and 48.8–50.4 km/h at full pedal and settled at
54 km/h in fourth (4198–5159 RPM) without activating the limiter. The
20% pedal cruise reached sixth. Brief wheelspin increased pitch while the
car held second through a drift lift and link.

With the accelerator held down, a one-second handbrake slide from 30 to
24 km/h kept all 11 cars in second without a limiter cut. The Red Coupe
went from 4810 to 3848 RPM. Holding through a stop and pressing again at
rest verified the transition back to stationary free revs.

Comparing the pre-audio powertrain with the updated one over 30 seconds at
30, 50 and 100 Hz, full-throttle acceleration matched for all 11 cars with
stock and turbo power. At 30% throttle, the additional cruise shift changed
speed by at most 0.017 km/h. See [vehicle settings](../../Docs/VehicleEngineAudio.md).

All 19 shared PCM loops passed stereo and wrap checks. For every prefab Unity
verified isolated native-pitch idle, overlap with the loaded loop on launch,
idle release at speed, and a coast-to-idle handoff. All three idle clips were
rebuilt with an empty project audio folder using only the simulator download.
Their 30–110 Hz shares of mono signal power are 63.6% (BAC_Mono), 35.1%
(Ferr_458) and 53.1% (Procar). Conservative
coincident engine-layer peak bounds at unity car master: BAC_Mono 0.348,
Ferr_458 0.648, Procar 0.450. These are engine-only bounds, not a measurement of the listener
or a subjective road test. The .NET drivetrain suite passed at 30, 50 and 100 Hz.

## Historical results for the retired banks

### Sustained-load and limiter pass — 2026-12-26

All 129 PCM assets passed the asset checks. Offline engine-only previews use
the measured Unity source volumes, pitches and filter cutoffs, with the previous
and new sustained engine plus the burnout limiter matched to −17.1 dBFS RMS.
For Skyline the middle 90% of 20 ms RMS levels spanned 0.7 dB in the previous
version, 2.2 dB in the new sustained pull and 8.4 dB on the limiter. Porsche
911 and Lancer spanned 1.1, 2.8 and approximately 8.5 dB respectively. These
figures measure variation, not subjective sound quality or spatial playback.

# Garage gearing and long-loop recordings — 2026-12-26

- Unity 6000.7.0f1 isolated batch checks: **5,431 assertions passed**. All 11
  garage prefabs resolved their own profiles. A flat-road powertrain simulation
  using their serialized settings shifted out of first at 22.9–23.5 km/h
  (full pedal) or 18.4–19.1 km/h (30% pedal). At 54 km/h, full-pedal RPM
  settled between 4,198 and 5,159, below the 6,500 RPM redline.
- All **118** PCM assets passed the asset checks, including firing frequencies,
  sustained level across joins, coast alignment and headroom. The .NET drivetrain
  checks passed at 30, 50 and 100 Hz.
- Full-load revision: a separate offline comparison rendered the seven combustion
  voices from Unity pitch, cutoff and volume traces at 50 Hz. Versus the earlier
  governor fade, mean RMS rose 2.8 dB in acceleration, 5.2 dB during shifts and
  5.2 dB at sustained top speed. At top speed the 750–5500 Hz band rose 8.0 dB.
  These are engine-only estimates, excluding tires, turbo effects, one-shots,
  listener gain and the scene mix. Listening in Play Mode is still needed.

# Recording-based correction — 2026-12-18

The rejected synthesized banks and synthesis tools have been removed. All 88
vehicle WAVs, their importers, the eight profiles, authoring generator and
source/rights notes have been restored to their pre-synthesis Git versions.
No new timbre, EQ, cylinder synthesis or source-recording replacement is applied.

Playback changes retained:

- Compressor follows boost buildup/acceleration and fades at settled RPM,
  rather than droning whenever pressure is held.
- Equal-power idle/RPM crossfades are restored for independent recordings.
  Loaded/coast derivatives still use their original linear crossfade.
- Recording pitch is calibrated before scheduled playback starts.
- Only a 3 ms region on either side of a loop seam is gently smoothed in
  memory. No samples are deleted, pitch calibration is unchanged, the original
  WAVs remain untouched, and the rest of the recording is copied exactly.

Validation of this corrected, recording-based version:

- `git diff --exit-code` confirms the entire `Assets/Audio/VehicleEngines`
  directory and recording-based generator match their pre-synthesis versions.
- All **88/88** original assets pass the original asset/hash/integration checks.
- Isolated Unity 6000.7.0f1 checks pass **3894 assertions**, including original
  clip imports, recording-body preservation, equal-power crossfades, held-boost
  spool fadeout, stereo-safe seam smoothing, pause/reset and emitter cleanup.
- `git diff --check` passes.

Result: `%LOCALAPPDATA%/Temp/opencode/engine-audio-20261218-140111/EngineAudioResult.txt`.
Log: the same directory's `validation-recordings.log`.
Previous synthesis test results do not establish this version's sound quality.

**An in-game listening pass is still required.** Numeric checks do not prove
good sound or exact-model fidelity, and cannot replace the user's judgement.
