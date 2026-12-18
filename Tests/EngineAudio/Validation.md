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
