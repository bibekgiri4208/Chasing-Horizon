# Sustained-load and limiter pass — 2026-12-26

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
