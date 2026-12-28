# Drag Race

Equip a car in the garage, then choose **Play → Drag Race**.
The race loads that car's saved body kit, paint, wheels, stance, underglow and
engine upgrade. Restart keeps the same build.

| Car | Engine profile | Manual gears | Limiter (RPM) |
| --- | --- | ---: | ---: |
| Skyline | RB26DETT twin-turbo inline-six | 6 | 8,000 |
| Syclone | Supercharged HEMI V8 | 4 | 6,200 |
| Red Coupe | RB26DETT twin-turbo inline-six | 5 | 8,000 |
| Roadster | 6.2 L cross-plane V8 | 6 | 6,600 |
| Lancer Evo | 4G63T turbo inline-four | 5 | 7,500 |
| Peugeot | 4G63T turbo inline-four | 5 | 7,500 |
| Dodge Viper | 5.2 L V10 | 6 | 8,700 |
| Tofu86 | 1.6 L 4A-GE Blacktop naturally aspirated inline-four | 5 | 8,200 |
| Porsche 911 | 4.0 L GT3 naturally aspirated flat-six | 6 | 9,000 |
| BMW M3 | 6.2 L cross-plane V8 | 6 | 6,600 |

The lights count down automatically on entry and
restart. Hold **W** to rev and launch on green, or press **W** after green for a
later launch. **S** brakes. If you choose to hold the brake under throttle,
releasing it before green is a false start. Use **E** to shift up and **Q** to
shift down. **R** restarts. **Esc** or gamepad **Start** pauses and resumes.
Pause opens on **Graphics**, with **Sound**, **Controls**, **Restart** and
**Exit to Main Menu** in the sidebar. Camera and Weather explain the
fixed drag view and course-specific weather.

Gamepad: **R2 / RT** gas, **L2 / LT** brake, **R1 / RB** upshift,
**L1 / LB** downshift. Triggers are analog; shoulders shift once per press.
**Start / Options** pauses, **D-pad / left stick** navigates menus, and
**Cross / A** selects. **Circle / B** goes back from pause options.
Keyboard controls remain available alongside the controller.

Move the **mouse** or tilt the **right stick** to orbit the car during staging
and racing. The camera holds your angle when you stop, even through launch.
Restarting restores the staging view. Pause and the time slip release the
pointer for menu selection.

The green light starts the clock. The top-left card shows time and distance.
The compact lower-right tachometer has an RPM needle, a scale ending at
the car's limiter,
digital speed and a gear tab. Its green rim segment marks the current gear's
perfect-shift RPM window; it brightens when traction, clutch engagement and RPM
allow a perfect shift. It disappears in top gear and after the run. The red arc
follows green and warns that RPM is maxing out in the final 120 RPM.
The rings, colored bands, ticks, hub and needle are
texture-free signed-distance shapes with screen-pixel antialiasing, independent
of camera MSAA. The lower bar shows throttle. Reaction is the delay to the first launch input
(throttle on, brake off). The finish beam samples the nose at 1,000 m; the results
stay fixed while the car brakes on the 400 m shutdown strip.

## Tuning

Open `Assets/Scenes/DragRace.unity`. Expand **Drive** (Skyline) or
the corresponding **[Car] Drive** on the Drag Race root for
the torque curve, ratios, grip, clutch, limiter, speed cap, shift window and tree
timing. Under **Chassis**, adjust suspension frequency, damping, pitch per g
and launch squirm. **Drag Engine Audio** controls master volume, turbo release
effects and the RB26 and HEMI mixes. The other engines use their audio bench mixes.
Under **Tyres and Wind**, **Rolling** follows tread speed and tyre radius,
**Wheelspin** adds scrub and squeal when the tyres lose grip, and **Wind**
builds from 30 to 250 km/h. Each level can be turned down to zero. Wind and
rolling continue through shifts and fade as the car slows in the shutdown area.

The Main Camera's **Drag Chase Camera** controls the boom, pitch, FOV, spring,
damping, shift push, shake and shutter exposure. **Staging Angle** sets the
rear-quarter view that sweeps behind the car over the first 7.5 m. Set the
angle to zero to start centred. **Look Around** sets the stick speed and mouse
sensitivity. **Shake** scales engine,
wheelspin and shift feedback plus the road and wind motion that builds from
45 to 235 km/h. **Zoom In Seconds** and **Zoom Out Seconds**
control the shift cue independently of the clutch (0.28 s in, 0.52 s out).
**Shutter Ms** sets the peripheral blur exposure. **Speed Line Opacity** controls
the tapered strokes at the screen edges. **Speed Line Onset Kmh** and **Speed
Line Full Kmh** set their fade-in range (85–200 km/h). Shutter, opacity and shake
can each be set to zero independently.

`DragStripMesh` constructs the named scenery sections in Unity, including in
Scene view. The **Drag Tarmac** material applies continuous aggregate, surface
wear and rubber to the strip and its paint. **Rubber Buildup** adjusts tyre
marks in both lanes. The race stages the fitted vehicle's nose at the starting beam.
The strip collider provides the projection surface for garage underglow.

## Unity smoke test

In a disposable copy of the project, set `m_DisableAudio: 1` and `m_Volume: 0`
in `ProjectSettings/AudioManager.asset`, copy `DragValidation.cs` to `Assets/Editor/`
and run the matching Unity Editor with:

```text
-batchmode -noaudio -projectPath "<copy>" -executeMethod DragValidation.Run -logFile "<log>"
```

Use a separate company/product name for test garage saves. The runner also
pauses and mutes the listener for the test session. Omit `-quit`;
the runner exits with 0 on success. Add `-nographics` to skip
screenshots. With graphics enabled, `StickLook.png`, `MouseLook.png`,
`Launch.png`, `Pause.png`, `Options.png`,
`PerfectShift.png`, `NoBlur.png`, `BlurOnly.png`, `Approach.png` and `Result.png` are written at
the project root. `Dial720.png` and `Dial1440.png` capture the shift window at
two additional native resolutions. The three
approach frames isolate the shutter and speed lines at the same instant. The
runner also tests stick and mouse orbit and angle retention, kit fitment, automatic staging, W-only launch, a manual false
start, restart, drivetrain timing, limiter, over-rev protection, shutdown, menu
navigation, a keyboard Skyline pass and a gamepad Syclone pass. `RearLook.png`
shows the view looking back at speed. `SycloneGrid.png`, `SycloneRun.png`,
`BmwM3Grid.png` and `SkylineAero.png` show the Drag Spec truck,
Drag Spec M3 and Aero Style Skyline. The runner also loads each additional car from the menu, saves
`<Car>Grid.png`, verifies the fitted kit, engine profile and dial, simulates a
manual kilometre and checks restart. It checks proportional
trigger input, single-press shoulder shifts, controller pause navigation, pause,
resume and menu focus during staging, racing and results, both menu exits, and
the original Training Track pause actions, controller and camera. Analog dial
checks cover needle synchronization, ordered scale labels, green-window
eligibility and hiding the band in top gear or after finishing.
Isolated 128 px and 512 px renders also check fractional edge coverage and
transparent pixels beyond the dial, catching hard aliased rims and angle-wrap
artifacts. These renders are saved as `DialCoverage128.png` and
`DialCoverage512.png`.
