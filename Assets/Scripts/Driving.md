# Driving the car

Press Play in `Assets/Scenes/Main menu.unity`, which already contains the car
and a ground collider. The car automatically connects the **MainCamera**-tagged
camera to its racing chase camera; no camera assignment is required.

| Action | Keyboard | Gamepad |
| --- | --- | --- |
| Accelerate | W / Up | Right trigger |
| Brake, then reverse | S / Down | Left trigger |
| Steer | A/D / Left/Right | Left stick |
| Handbrake / drift | Space | East face button (B / Circle) |
| Reset to starting position | R | Select / View |

Drag `Assets/Prefab/Drift car red.prefab` into any other scene with a collidable
surface to drive there. Both `Main menu.unity` and `Track.unity` contain instances
of this prefab, including its Lancer audio setup.

The controller uses **custom raycast suspension and a wheel-coupled arcade
drivetrain**. There are no WheelColliders or tire-solver traction-control cuts.
Engine torque is converted into longitudinal force through the gearbox; the
Rigidbody handles gravity, collisions, suspension and jumps. Driving never
teleports or rotates the transform.

Powered acceleration responds immediately and is capped at 3.2 m/s², with brief
torque dips during gear changes, never an extra launch boost.
Steering responds in about 0.1 seconds, with useful turning authority at
full speed rather than a realistic tire-slip steering restriction. Sideways grip
keeps ordinary corners planted. Hold the handbrake to loosen grip and slide;
release it to recover grip over 0.3 seconds. Brake before very tight corners.

Defaults are saved in `Assets/Prefab/Drift car red.prefab`, so scene instances
inherit them unless overridden. Stop and restart Play after changing the script.

| Setting | Default | Effect |
| --- | --- | --- |
| Top / Reverse Speed | 90 / 18 | Speed caps in km/h. Overspeed is braked, not snapped. |
| Acceleration | 3.2 | Powered acceleration cap in m/s²; about 5.4 seconds from 0 to 60 km/h in Unity, including shifts. |
| Braking Deceleration | 16 | m/s²; S brakes before reversing. |
| Coasting Deceleration | 1.5 | m/s² lost while off the throttle. |
| Throttle / Steering Response | 10 / 10 | Input response per second, not engine or wheel torque. |
| Turn Rate / High Speed Turn Rate | 95 / 65 | Maximum turning degrees per second; raise for tighter arcade turns. |
| Turn Response | 10 | How quickly yaw follows steering; does not damp pitch/roll. |
| Lateral Grip / Drift Grip | 12 / 2 | Sideways velocity response per second, normal / handbrake. |
| Max Cornering Acceleration | 40 | Caps lateral correction in m/s², allowing arcade cornering forces. |
| Grip Recovery Time | 0.3 | Seconds to recover full grip after a handbrake slide. |
| Ground Layers | Everything | Collidable driving surfaces; triggers and this car's own colliders are ignored. |

Four spring/damper ground rays are positioned using the wheel mesh bounds.
Anti-roll forces stabilize the suspension. Driving forces follow the ground plane
and only act with road contact; steering torque needs at least two grounded wheels.
Airborne motion is left to gravity and collision physics. Gear, RPM, torque and
audio load all come from the same drivetrain step, before its force is applied.

Wheel visuals use ground travel for spin and ray length for suspension. The
original **180° Y rotations on FL and RL are preserved**. Use a unit-scale car
root and adjust the model's size before tuning suspension.

## Handling checks

After changing tuning, check these on a wide, flat collidable surface:

- Full-throttle launch: immediate response, bounded acceleration, short shift
  dips matching audible gear changes, and a 90 km/h cap.
- Corners at 60 and 90 km/h: responsive turning without sustained sideways sliding.
- Brake from 90 km/h: the car remains steerable and stops before entering reverse
  if you release the brake; hold the brake to reverse once stopped.
- Release throttle or brake while sitting on the speed cap: the limiter must not
  replace stronger coasting/braking with a tiny correction that holds top speed.
- Handbrake turn: the rear can slide intentionally, then regains grip on release.
- Jump/landing: no acceleration or steering torque in midair; suspension settles on landing.
- Reset during a slide: velocity, steering, grip and suspension state reset.

## CMR2 Lancer audio

`Cmr2LancerAudio` is already attached to the car prefab and uses the Lancer pack
in `Assets/Audio/PC Computer - Colin McRae Rally 20 - Lancer/lancer`.
Press Play with the scene's AudioListener enabled to hear it. No clip assignment
or extra AudioSources are needed; the component creates and manages its emitters.

| Original files | Reconstruction role |
| --- | --- |
| `fs-lancer.wav` | Continuous low engine loop, including idle; NOT a flutter effect. |
| `fm/ft-lancer.wav` | Mid/high engine timbres, pitch-matched to the same controller RPM. |
| `rs/rm/rt-lancer.wav` | Alternate recording bank; select **Use Rear Bank** before Play to audition it instead. Banks are not layered together. |
| `detidle.wav`, `det1.wav`–`det4.wav` | Retained in the source pack but deliberately not played. They are not verified continuous idle/engine sounds. |
| `chatter.wav` | One-shot turbo release only after lifting off while moving with boost. Never an idle loop or fake shift effect. |
| `whine.wav` | Speed-dependent transmission whine, stronger in reverse. |

There is **one drivetrain state**, in `ArcadePowertrain`, stepped by the car
controller. It supplies both the actual propulsion and the engine audio:

```text
wheel RPM = abs(road speed) / (2 * pi * measured wheel radius) * 60
coupled engine RPM = wheel RPM * selected gear ratio * final drive
driving force = applied engine torque * gear ratio * final drive * efficiency / radius
```

With a locked clutch, `EngineRpm` equals the coupled RPM exactly. There is no
speed exponent, extra sound-only launch RPM, or independent audio gearbox.
Changing throttle changes transmitted torque/load, not the locked RPM at a
fixed speed and gear. RPM can differ from wheel RPM during launch clutch slip,
gear changes or disconnected handbrake/airborne revving; those states are explicit.

Five automatic forward gears and reverse use the same shift state for **both**
driving force and sound. During a 0.16-second shift, torque smoothly dips toward
25% and returns to normal while engine RPM moves to the next ratio. Acceleration
never exceeds the selected cap. Reducing engine torque really reduces movement;
the gearbox is not decorative audio telemetry. The final drive is calibrated
from the measured wheel radius to reach redline at the selected forward speed cap.

The controller's **Wheel-Coupled Drivetrain** settings are:

| Setting | Default | Effect |
| --- | --- | --- |
| Forward Ratios | 4.5 / 2.5 / 1.6 / 1.15 / 0.9 | Positive, decreasing mechanical ratios. |
| Peak Torque | 160 | Engine torque in Nm, before gear reduction and the acceleration cap. |
| Efficiency | 0.9 | Drivetrain torque-transfer efficiency. |
| Upshift / Downshift RPM | 6200 / 2600 | Hysteresis prevents gear hunting; downshifts avoid overrev. |
| Shift Duration / Minimum Shift Torque | 0.16 / 0.25 | Shared shift timing and force/load reduction. |
| Launch Slip RPM | 600 | Up to 600 RPM above idle while the launch clutch slips (2400 RPM total at full throttle); it is not a driving-force boost. |
| Free Rev Rise / Fall Rate | 6500 / 4500 | RPM/second while handbraking or airborne; does not jump straight to redline. |
| Free Rev Limit / Limiter Drop | 6200 / 350 | Full unloaded throttle cycles between about 5850 and 6200 RPM with a load cut, not a turbo sample. |

Unloaded revs take about 0.7 seconds to reach the limiter from idle. Partial
throttle settles at an intermediate RPM; releasing throttle lets revs fall with
flywheel-like inertia rather than snapping to idle. `IsEngineUnloaded` and
`IsRevLimiterActive` expose this state. Limiter cuts never build boost or trigger
the chatter clip, including when entering a handbrake slide from boosted driving.
Idle remains the existing 1800 RPM fallback; this drivetrain change does not
replace or claim to fix the idle recording.

`Cmr2LancerAudio.Rpm` / `.Gear` read the controller directly. Other useful
diagnostics are `WheelRpm`, `CoupledEngineRpm`, `OverallGearRatio`,
`EngineTorqueNm`, `DriveAcceleration`, `IsShifting` and `IsClutchSlipping`.
Every loop's pitch is `EngineRpm / its recording-reference RPM`. Audio only
reads state; it never changes the car's velocity, torque or gearbox.

Repeatable drivetrain checks are in `Tests/Powertrain`; run
`dotnet run --project Tests/Powertrain/Powertrain.Checks.csproj` with the .NET 10
SDK. These verify equations, torque/force identity and shift causality, not
subjective sound quality or original-game sample calibration.

Only one three-loop engine bank runs. Its low loop continues seamlessly from idle
into driving. Low and mid recordings have nearly the same native engine pitch:
**Front Sample RPM** defaults to 4200 / 4160 / 6120, separately from the timbre
crossover thresholds. Matching these pitches avoids mixing different apparent
engine speeds during crossfades. The earlier 1000 RPM idle slowed this high-RPM
recording to **0.24x**, exaggerating its low-frequency wobble. The current 1800 RPM
fallback uses approximately **0.43x**, with a quieter **Idle Volume** of 0.24.
It is still a repitched running-engine recording, not a verified dedicated idle
take; a clean recorded idle is needed for an authentic original-game idle timbre.
Throttle changes engine loudness immediately through the driving-load signal;
braking does not act like reverse throttle until the car is actually reversing.
**Unloaded Volume** (0.65) keeps stationary/free-rev playback from using the full
driving-load roar, including while bouncing on the unloaded limiter.

The original PCM sample rates (22,050 / 32,000 Hz) are preserved, compression and
normalization are disabled, and Doppler/reverb are disabled on the emitters.
Loop copies get a 3 ms boundary overlap to suppress clicks; the source WAVs are
unchanged. Set **Loop Crossfade Ms** to zero before Play for raw loop boundaries.
**Master Volume**, **Chatter Volume**, and **Whine Volume** control the balance.
The player car uses a **close, dry foreground mix**, not distant world-car
attenuation. **Player Car Mix** is enabled on the prefab: **Player Direct Mix**
defaults to 0.65, keeping a centred direct component while the remaining 35%
follows the car's 3D emitter. This limits off-screen panning and level pumping as
the chase camera swings or pulls back. **Player Full Volume Radius** is 12 m.
Engine and turbo emitters sit at **Engine Emitter Offset** `(0, 0.35, 0.45)`
inside the engine bay; transmission whine sits lower in the chassis. All five
emitters remain children of the car and follow its movement/rotation.

The player mix bypasses listener effects and reverb zones, disables widening/
spatializer/Doppler processing, and uses foreground voice priority. It does not
move the global AudioListener, change clips, pitch, RPM or the existing base mix,
or duplicate the engine loops. These spatial settings can be adjusted during Play
for comparison. For NPC/distant cars, disable **Player Car Mix**: **Spatial Blend**
(default 1) and the ordinary 5 m world-source radius apply instead.
Whine remains quiet (0.035) to avoid masking the engine.
Audio pauses with `Time.timeScale = 0`, stops when the car/controller is disabled,
and clears turbo tails when stopped/reset. Restart Play after updating the audio
script so the old generated idle/overrun sources are removed.

This is a sample-based **reconstruction**, not a verified emulation of CMR2's
original mixer. The supplied ReadMe only identifies the game and extractor; it
does not specify sample roles, base RPMs, gain curves or playback logic. Pitch
calibration is informed by the recordings' engine harmonics, not original game
parameters. Matching the original exactly still needs a gameplay audio
reference or the game's sound parameters and an audible A/B comparison.
Keep the supplied ReadMe and credits with the assets.

Quick audio checks: idle without flutter, accelerate through actual upshifts
with matching short force dips, hold a steady speed/gear, lift at high RPM, brake
and downshift without applying engine power,
reverse, hold handbrake + throttle through the gradual rise/limiter, try partial
throttle, release and hear revs settle, pause/resume, reset.
Make sure the Game view's **Mute Audio** button is off when listening in Unity.

## Chase camera

The **Racing Chase Camera** component appears on the main camera during Play.
It follows a damped position/yaw anchor, blending the nose's direction with the
actual direction of travel during drifts. It has bump absorption, corner bank,
acceleration/braking movement, speed-based FOV and smooth obstacle recovery.
Increase **Yaw Smooth Time** for more turn lag; reduce **Velocity Heading
Influence** to frame more of the car's nose during slides. Set **Corner Bank** or
**Acceleration Movement** to zero if you prefer less camera motion.
To keep camera settings outside Play mode, add that component to the
scene camera and save the scene; the car will reuse it. Disable **Follow With Main
Camera** on the car if another system should control the camera instead.
