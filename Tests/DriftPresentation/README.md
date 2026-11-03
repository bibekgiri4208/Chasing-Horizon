# Drift camera and smoke play-test

Open `Assets/Scenes/Track.unity` in Unity. Enable **one** car at a time; both
controllers share the same inputs and automatically target the Main Camera.

## Camera

- Accelerate and turn above 22 km/h: the view should follow the direction of
  travel while showing the car's sideways attitude, not lock to its rear bumper.
- Link left/right drifts: side sway and roll should transfer smoothly, with roll
  capped at 6 degrees. Braking adds a small forward pitch; acceleration pulls back.
- At 90 km/h the FOV approaches 75 degrees (60 at rest). Falling vertically
  should not increase the speed effect. Reverse should not orbit to the front.
- Press **V**, then move the mouse: automatic bank/look-ahead should not fight
  the orbit. Press V again for a smooth return. Escape releases the cursor.
- Drive near a barrier: the camera must retract before hitting it and ease out
  afterward. **R** resets the camera without residual banking or drift sway.
- For less tilt, lower **Motion Strength** on Main Camera > Racing Chase Camera.

## Smoke (check both car prefabs)

- Inspect the first 0.1 seconds of a slide at 30, 60 and 90 km/h, from the chase
  view and from the side. Fresh smoke must already be visible at both rendered
  rear tires, just above the tread/road intersection, with no detached gap.
- A sustained slide on the paved skidpad should build two rising rear-tire
  plumes. Short-lived smoke bridges the tires to the slower world-space billows;
  heat thickens the trail without hiding the beginning of it. Check on a slope
  as well: the source must follow the tire contact normal, not world-space Y.
- Check pavement/car intersections and drive through old smoke: edges should be
  soft, without bright additive glow or hard rectangular cards.
- Straight driving, standing still, airborne wheels and grass/terrain should not
  generate white tire smoke. Handbrake slides on pavement may generate smoke.
- Release the slide or disable the car: old clouds should keep drifting and
  disappear within about four seconds. Resetting clears the old smoke immediately.
- Smoke density, lifetime, wind and the per-tire particle cap are exposed on
  **Tire Smoke**. Each rear tire has caps of 600 plume particles and 96 short-lived
  source particles; no particle collisions or additional wheel raycasts are used.
  Emission follows the interpolated tire pose in LateUpdate, after wheel visuals.
  Profile GPU overdraw on the intended hardware, especially when looking back
  through both plumes.

These are visual acceptance checks; successful C# compilation does not establish
visual quality or frame-rate performance.
