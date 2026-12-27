# Drag Race

Choose **Play → Drag Race**. The lights count down automatically on entry and
restart. Hold **W** to rev and launch on green, or press **W** after green for a
later launch. **S** brakes. If you choose to hold the brake under throttle,
releasing it before green is a false start. Use **E** to shift up and **Q** to
shift down. **R** restarts. **Esc** or gamepad **Start** pauses and resumes.
The pause menu also offers **Restart Race**, **Options** (volume and fullscreen)
and **Exit to Main Menu**. From Options, **Esc** returns to the pause menu.

Gamepad: **R2 / RT** gas, **L2 / LT** brake, **R1 / RB** upshift,
**L1 / LB** downshift. Triggers are analog; shoulders shift once per press.
**Start / Options** pauses, **D-pad / left stick** navigates menus, and
**Cross / A** selects. **Circle / B** goes back from pause options.
Keyboard controls remain available alongside the controller.

The green light starts the clock. The top-left card shows time and distance.
The lower-right gauges show gear, speed, RPM and throttle; the gold band marks
the shift window. Reaction is the delay to the first launch input
(throttle on, brake off). The finish beam samples the nose at 1,000 m; the results
stay fixed while the car brakes on the 400 m shutdown strip.

## Tuning

Open `Assets/Scenes/DragRace.unity`. Expand **Drive** on the Drag Race root for
the torque curve, ratios, grip, clutch, limiter, speed cap, shift window and tree
timing. Under **Chassis**, adjust suspension frequency, damping, pitch per g
and launch squirm. The RB26 mix is on **Drag Engine Audio** on the same root.
The Main Camera's **Drag Chase Camera** controls the boom, pitch, FOV, spring,
damping, shift push, shake and shutter exposure. **Staging Angle** sets the
rear-quarter view that sweeps behind the car over the first 7.5 m. Set the
angle to zero to start centred. **Zoom In Seconds** and **Zoom Out Seconds**
control the shift cue independently of the clutch (0.28 s in, 0.52 s out).
**Shutter Ms** sets the peripheral blur exposure. **Speed Line Opacity** controls
the tapered strokes at the screen edges. **Speed Line Onset Kmh** and **Speed
Line Full Kmh** set their fade-in range (85–200 km/h). Shutter, opacity and shake
can each be set to zero independently.

`DragStripMesh` constructs the named scenery sections in Unity, including in
Scene view. The Skyline uses the existing riveted widebody kit at runtime.
The drag scene positions its front splitter at the starting beam.

## Unity smoke test

In a disposable copy of the project, set `m_DisableAudio: 1` and `m_Volume: 0`
in `ProjectSettings/AudioManager.asset`, copy `DragValidation.cs` to `Assets/Editor/`
and run the matching Unity Editor with:

```text
-batchmode -noaudio -projectPath "<copy>" -executeMethod DragValidation.Run -logFile "<log>"
```

The runner also pauses and mutes the listener for the test session. Omit `-quit`;
the runner exits with 0 on success. Add `-nographics` to skip
screenshots. With graphics enabled, `Launch.png`, `Pause.png`, `Options.png`,
`NoBlur.png`, `BlurOnly.png`, `Approach.png` and `Result.png` are written at
the project root. The three
approach frames isolate the shutter and speed lines at the same instant. The
runner also tests kit fitment, automatic staging, W-only launch, a manual false
start, restart, drivetrain timing, limiter, over-rev protection, shutdown, menu
navigation and keyboard- and gamepad-driven passes. It checks proportional
trigger input, single-press shoulder shifts, controller pause navigation, pause,
resume and menu focus during staging, racing and results, both menu exits, and
the original Training Track pause actions, controller and camera.
