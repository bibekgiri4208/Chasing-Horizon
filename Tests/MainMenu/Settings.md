# Settings validation

Use a disposable copy of `Assets`, `Packages` and `ProjectSettings` with the
project's editor version. Both runners change the copy's company name for test
preferences. Keep graphics and audio enabled.

1. Copy `UnitySettingsValidation.cs` to `Assets/Editor` in the copy. Launch the
   editor with `-batchmode -noaudio -projectPath <copy> -executeMethod UnitySettingsValidation.Run`.
   Omit `-quit`: the runner checks Track, Touge and Drag pause screens, then
   exits after returning to the main menu. It checks camera switching,
   independent rain and night transitions, restart and input restoration.
   The PNGs in the copy's root use an orthographic preview camera to render
   the overlay at each target size. The **Resolution** row always reports
   the actual Game view size, not the capture target.
2. Copy `SettingsPlayerBenchmark.cs` to `Assets` in the copy and run the same
   batch command with `-executeMethod SettingsPlayerBenchmark.Build`.
3. Launch `SettingsPlayer/Settings.exe` with `-screen-fullscreen 0 -screen-width 1280
   -screen-height 720 --settings-test -logFile display.log`. This changes modes,
   cancels the preview, changes resolution, waits for the real 15-second timeout
   and saves Low with a custom 75% scale, SFX 37%, V-Sync off and Unlimited.
4. Relaunch with `--settings-restart` instead of `--settings-test` and a new
   log file. The player checks persistence, restores Low at 70%, enters Alpine
   Endless in daylight and compares Low, Ultra and Ultra at 100% scale
   (logged as Custom) without driving. Keep the window in focus
   and don't touch the driving controls. Each sample uses 4 seconds to settle,
   60 warm-up frames, then 240 frames. Look for `SETTINGS SAMPLE` in the log.
   CPU/GPU times are Unity frame timings; render counters come from
   `ProfilerRecorder`. Shadow caster count is a workload indicator, not GPU
   time spent on the shadow pass.

For silent runs use `-batchmode -noaudio` on both player launches. This skips
display changes and checks the saved volume in place of audio output. Keep
graphics enabled. The batch player explicitly renders the driving camera to
a matching offscreen texture, saving `alpine-*.png` after each sample. Check
the images before interpreting timings. Offscreen numbers exclude presentation.

For a pass-by-pass check in Frame Debugger, compare the shadow cascades,
SSAO, post-processing, volumetric buffers and ink passes on the same view.
Disable the debugger while recording timings.
