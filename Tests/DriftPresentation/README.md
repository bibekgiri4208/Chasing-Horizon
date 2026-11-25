# Drift camera and smoke play-test

Open `Assets/Scenes/Track.unity` in Unity. Enable **one** car at a time; both
controllers share the same inputs and automatically target the Main Camera.

## Camera

- In the red coupe, accelerate above 16 km/h, steer and tap Space / gamepad B.
  Hold throttle and steer to sustain or link slides; straighten or lift to recover.
  Ordinary steering without a kick should grip. For Tofu86, accelerate and turn above 22 km/h.
  During the slide the view should follow the direction of
  travel while showing the car's sideways attitude, not lock to its rear bumper.
- Link left/right drifts: side sway and roll should transfer smoothly, with roll
  capped at 6 degrees. Braking adds a small forward pitch; acceleration pulls back.
- The red coupe tops out at 54 km/h and settles near 32 km/h in a powered, full-lock drift.
  The 90 km/h Tofu86 can reach the camera's full 75-degree FOV (60 at rest). Falling vertically
  should not increase the speed effect. Reverse should not orbit to the front.
- Press **V**, then move the mouse: automatic bank/look-ahead should not fight
  the orbit. Press V again for a smooth return. Escape releases the cursor.
- Drive near a barrier: the camera must retract before hitting it and ease out
  afterward. **R** resets the camera without residual banking or drift sway.
- For less tilt, lower **Motion Strength** on Main Camera > Racing Chase Camera.

## Smoke (check both car prefabs)

- Inspect the first 0.1 seconds of a slide at 25 and 40 km/h (also 60 and 90 km/h for Tofu86), from the chase
  view and from the side. Fresh smoke must already be visible at both rendered
  rear tires, just above the tread/road intersection, with no detached gap.
- A sustained slide on the paved skidpad should build two trails of rounded,
  cel-shaded puffs. Look for varied silhouettes that open up as the puffs age.
  Short-lived smoke bridges the tires to the slower world-space billows;
  heat thickens the trail without hiding the beginning of it. Check on a slope
  as well: the source must follow the tire contact normal, not world-space Y.
- Check pavement/car intersections and drive through old smoke: edges should be
  soft, without bright additive glow or hard rectangular cards.
- Straight driving, standing still, airborne wheels and grass/terrain should not
  generate white tire smoke. Handbrake slides on pavement may generate smoke.
- Release the slide or disable the car: old clouds should keep drifting and
  disappear within about two seconds. Resetting clears the old smoke immediately.
- Smoke density, lifetime, wind and the per-tire particle cap are exposed on
  **Tire Smoke**. Each rear tire has caps of 80 plume particles (96 on Tofu86)
  and 24 short-lived source particles. Both use the shared `Toon Smoke Cells`
  flipbook; no particle collisions or additional wheel raycasts are used.
  Emission follows the interpolated tire pose in LateUpdate, after wheel visuals.
  Profile GPU overdraw on the intended hardware, especially when looking back
  through both plumes.

These are visual acceptance checks; successful C# compilation does not establish
visual quality or frame-rate performance.
