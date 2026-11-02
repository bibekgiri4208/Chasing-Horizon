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
surface to drive there. `Track.unity` does not currently contain a car.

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
- Handbrake turn: the rear can slide intentionally, then regains grip on release.
- Jump/landing: no acceleration or steering torque in midair; suspension settles on landing.
- Reset during a slide: velocity, steering, grip and suspension state reset.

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
