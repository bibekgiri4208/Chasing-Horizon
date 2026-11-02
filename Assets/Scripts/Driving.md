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

The car has progressive throttle, five automatic gears with a brief power dip on
shifts, rear-biased AWD, traction control and front-biased braking with ABS.
Lift off to engine-brake; brake before a corner, then feed in throttle on exit.
Tap the handbrake to initiate a slide, release it, and balance throttle with
counter-steering. Rear grip returns progressively rather than snapping back.

The prefab's **Arcade Car Controller** exposes speed (km/h), torque, steering,
suspension, grip and camera auto-follow settings. **Rear Drive Bias**, **Power
Oversteer**, **Counter Steer Assist** and **Grip Recovery Time** tune drift feel.
Steering lock reduces with speed, with different inner/outer front wheel angles;
suspension and subtle body lean communicate acceleration and cornering loads.
Four WheelColliders are created at Play time from the wheel mesh bounds,
with neutral rotations independent of
the meshes. The original **180° Y rotations on FL and RL are preserved** when
applying steering, suspension and spin. Keep the car root uniformly scaled.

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
