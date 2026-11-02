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

The controller uses **custom raycast suspension and arcade driving forces**.
There are no WheelColliders, wheel-torque simulation, traction-control cuts, or
gear shifts affecting acceleration. The Rigidbody still handles gravity,
collisions, suspension and jumps; driving never teleports or rotates the transform.

Acceleration responds immediately and stays constant until close to the speed
cap. Steering responds in about 0.1 seconds, with useful turning authority at
full speed rather than a realistic tire-slip steering restriction. Sideways grip
keeps ordinary corners planted. Hold the handbrake to loosen grip and slide;
release it to recover grip over 0.3 seconds. Brake before very tight corners.

Defaults are saved in `Assets/Prefab/Drift car red.prefab`, so scene instances
inherit them unless overridden. Stop and restart Play after changing the script.

| Setting | Default | Effect |
| --- | --- | --- |
| Top / Reverse Speed | 90 / 18 | Speed caps in km/h. Overspeed is braked, not snapped. |
| Acceleration | 8 | m/s²; about 2.1 seconds from 0 to 60 km/h. No rising torque curve. |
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
Airborne motion is left to gravity and collision physics. Gear/RPM properties are
display/audio information only and cannot cause acceleration surges.

Wheel visuals use ground travel for spin and ray length for suspension. The
original **180° Y rotations on FL and RL are preserved**. Use a unit-scale car
root and adjust the model's size before tuning suspension.

## Handling checks

After changing tuning, check these on a wide, flat collidable surface:

- Full-throttle launch: immediate response, even acceleration and a 90 km/h cap.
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

There is **one engine state**, owned by `ArcadeCarController`, not an independent
soundtrack/gearbox in the audio script. `ForwardSpeedKmh` measures signed road
speed (excluding falling velocity), `EngineLoad` follows driving vs braking, and
`EngineRpm` follows forward/reverse speed with a short response time. The arcade
drivetrain has no physical gear shifts, so there are no artificial RPM drops or
shift-triggered flutter. Handbrake/airborne throttle can free-rev; releasing it
returns to the speed-coupled RPM. None of this changes driving forces.
`Cmr2LancerAudio.Rpm` / `.Gear` directly expose the controller's values.

With the default 90 km/h cap, settled road-speed feedback is approximately
1000 RPM at rest, 2830 RPM at 30 km/h, 4670 RPM at 60 km/h, and 6500 RPM at
90 km/h. Tiny suspension-speed jitter below 0.2 km/h is excluded from idle RPM.
These are simplified arcade feedback values, not a simulated multi-gear engine.

Only one three-loop engine bank runs. Its low loop continues seamlessly from idle
into driving. Low and mid recordings have nearly the same native engine pitch:
**Front Sample RPM** defaults to 4200 / 4160 / 6120, separately from the timbre
crossover thresholds. Matching these pitches avoids mixing different apparent
engine speeds during crossfades. A 1000 RPM idle needs approximately **0.24x** on
the low recording; clamping it to 0.5x would sound like a 2100 RPM idle instead.
Throttle changes engine loudness immediately through the driving-load signal;
braking does not act like reverse throttle until the car is actually reversing.

The original PCM sample rates (22,050 / 32,000 Hz) are preserved, compression and
normalization are disabled, and Doppler/reverb are disabled on the emitters.
Loop copies get a 3 ms boundary overlap to suppress clicks; the source WAVs are
unchanged. Set **Loop Crossfade Ms** to zero before Play for raw loop boundaries.
**Master Volume**, **Chatter Volume**, and **Whine Volume** control the balance.
The five emitters are fully 3D by default and attached to the car, not a 2D
background layer. Whine is quiet (0.035) to avoid masking the engine.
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

Quick audio checks: idle without flutter, accelerate with continuously rising
pitch, hold a steady speed, lift at high RPM, brake
without revving, reverse, hold handbrake + throttle, release, pause/resume, reset.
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
