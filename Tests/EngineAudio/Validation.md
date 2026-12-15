# Validation — 2026-12-15

- **88/88** generated PCM assets passed format, RMS/headroom, DC, boundary/
  endpoint, SHA-256 and non-duplication checks.
- All **8** prefabs reference the intended unique profiles. Spectral checks
  distinguish the bass-heavy V6, smoother turbo six, brighter racing six,
  rally turbo and the three naturally aspirated four-cylinder treatments.
- Isolated **Unity 6000.7.0f1** batch-editor run passed **3746 assertions**:
  profile imports, decompressed clip access, idle, stationary free rev, RPM
  sweeps, matched pitches, shift smoothing/cuts, turbo-only pressure release,
  bounded lift exhaust, coast retention, throttle cancellation, reset,
  pause/resume, stop/restart, legacy fallback and emitter cleanup.
- No C# compiler errors or exceptions in the final isolated Unity log.
- Existing drivetrain checks passed at **10, 20 and 33.3 ms** steps.
- Git comparison confirmed no changes to the controller, drivetrain, original
  recordings or original audio importer settings. Prefab diffs add only the
  audio-profile references.

The Unity runner injects telemetry to test audio behaviour; it does not drive
the cars or capture the live game's output. **A final in-game listening pass
has not been performed.** Technical checks are not a claim of exact-model
acoustic fidelity or a guarantee against clipping when other scene audio sums.

Run commands and the listening checklist are in `README.md` in this directory.
