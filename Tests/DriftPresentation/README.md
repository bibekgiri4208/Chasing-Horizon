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
  capped at 2 degrees before Motion Strength (0.9 degrees on Alpine/Touge).
  Normal cornering has only a faint tilt. Framing, distance, FOV and follow behavior
  retain their original scene settings. Braking adds a small forward pitch; acceleration pulls back.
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
- On Alpine Endless, drift across asphalt, gravel shoulders, grass verges/meadows
  and a wooden bridge. Only asphalt produces white smoke. Grass produces a few
  small tan dust puffs and tumbling green/straw blades; gravel produces dust only.
  Bridges produce neither. Test with one rear tire on each surface, too.
- Off-road debris should be much sparser and smaller than the asphalt plume:
  defaults are 14 low dust puffs and 7 small grass clippings/second per rear tire.
  Dust uses a dedicated soft, feathered billboard material, not the road-smoke
  mesh/ink shader. Its maximum starting height is 65 cm and it fades within
  1.2 seconds. Clippings are single bent blades, 6.5–12 cm long, not crossed tufts.
  Straight driving and stationary handbrakes must
  not generate debris. On a surface change, old particles finish where they
  were born; there must be no interpolated streak joining different surfaces.
- Release the slide or disable the car: old clouds should keep drifting and
  disappear within about two seconds. Resetting clears the old smoke immediately.
- Smoke density, lifetime, wind and the per-tire particle cap are exposed on
  **Tire Smoke**. Each rear tire has caps of 80 plume particles (96 on Tofu86)
  and 24 short-lived source particles. Both use shared procedural puff meshes;
  no particle collisions or additional wheel raycasts are used.
  Emission follows the interpolated tire pose in LateUpdate, after wheel visuals.
  Profile GPU overdraw on the intended hardware, especially when looking back
  through both plumes.

These are visual acceptance checks; successful C# compilation does not establish
visual quality or frame-rate performance.

## First-person camera

Copy `CockpitChecks.cs` into `Assets/Editor` in an isolated copy of the project
and run with graphics:

```text
Unity.exe -batchmode -noaudio -projectPath <copy> -executeMethod CockpitChecks.Run -quit -logFile <log>
```

The check uses the Track grid, fits each car and kit with rotating samples of
paint, tune, wheel, engine and underglow choices, and exercises both steering
signs, hand and elbow motion, reset, exterior orbit, cockpit reuse, target
release and chase restoration. Inspect the `CockpitPreviews` car/kit images
and `Wide.png` for windshield clearance and dashboard fit. Check `Turn-42.png`
and `Turn42.png` for wrist contact at both locks. The check compares the Red
Coupe with and without outlines (`NoInk.png`) at the same pose, looking for
ink on the driver, wheel and dash and a clear view through the windshield.
Inspect dial markings and stitching for readability at both locks.
The control sequence taps the handbrake mid-shift, then holds it through a
reverse request. It checks grip
contact during lever travel, sleeve-to-glove contact, steering with the other
hand, finger opening and regripping, pause and reset. Compare the Red Coupe
and BMW `-Reach`, `-Shift` and `-Brake` captures on the two driving sides.
At rest, thumbs should sit inside the wheel, fingers behind it and boots on
opposite sides of the lower spoke. Compare `-Gas` with `-FootBrake` for knee
travel and load transfer, and `-Slip` for the driver's view into a drift.
The check exercises both pedals separately and together, including partial
trigger pressure, and checks stance width and boot contact through travel.
In Play mode use **Pause → Options → Camera** on Track and Touge,
check the selected view survives a scene change, then link drifts and compare
the wheel's top stripe against the front tires in exterior free look.

## Automated surface/emission checks

Copy `UnityTireSurfaceChecks.cs` into `Assets/Editor` of an isolated project copy.
Run Unity 6000.7 with:

```text
Unity.exe -batchmode -nographics -noaudio -projectPath <copy> -executeMethod UnityTireSurfaceChecks.Run -logFile <log>
```

The runner writes `TireSurfaceResult.txt` and exits nonzero on failure. It checks
generated/baked surface identities, road/grass/gravel/bridge emission, sparse
debris, straight/stationary gating, reset and cleanup using injected controller
telemetry. It does not save assets or establish visual quality.

## Rendered off-road preview

In an isolated graphical project copy, place `UnityTireSurfacePreview.cs` in
`Assets/Editor`. Run `UnityTireSurfacePreview.Capture` in batch mode **without**
`-nographics`. It renders the real red coupe at chase-camera scale on meadow
material while the actual tire-effect code emits/simulates a grass drift.
`ParticlePreviews/Current` contains chase and rear-quarter images, plus the same
rear-quarter view with particles hidden. Set `TIRE_PREVIEW_LABEL` to separate
before/after captures. Inspect these images; particle counts alone cannot prove
visibility, natural shapes, or fit with the game art.
