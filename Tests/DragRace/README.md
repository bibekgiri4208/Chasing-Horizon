# Drag Race

Choose **Play → Drag Race**. Hold **S** to stage, then use **W** to build RPM.
Release **S** on green with **W** held. Releasing before green fouls the run.
Use **E** to shift up and **Q** to shift down. **R** restarts; **Esc** returns to the menu.

The green light starts the clock. Reaction is the delay to the first launch input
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
Shutter and shake can also be set to zero.
**Wing Trails** on the race root controls the white lines from the Skyline's
lower spoiler tips. They build from 90 to 150 km/h. Set opacity to zero to hide them.
`DragStripMesh` constructs the named scenery sections in Unity, including in
Scene view. The Skyline is a prefab instance with scene-only component removals.

## Unity smoke test

In a disposable copy of the project, copy `DragValidation.cs` to `Assets/Editor/`
and run the matching Unity Editor with:

```text
-batchmode -noaudio -projectPath "<copy>" -executeMethod DragValidation.Run -logFile "<log>"
```

The runner also pauses and mutes the listener for the test session. Omit `-quit`;
the runner exits with 0 on success. Add `-nographics` to skip
screenshots. With graphics enabled, `Launch.png`, `Approach.png`, `NoBlur.png`
and `Result.png` are written at the project root. The two approach frames compare
the same view with and without shutter blur. The runner compares the barriers and
the Skyline across these frames and tests drivetrain timing, limiter, over-rev
protection, shutdown, menu navigation, a false start, restart, a keyboard-driven
pass, return to menu and acceleration with the original Training Track controller and camera.
