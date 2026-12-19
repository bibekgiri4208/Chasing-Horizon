# Raycast suspension

The existing four raycast struts, driving forces, drift assist, tire grip,
steering inputs and anti-roll bars are retained. No WheelColliders or
independent decorative wheel bounce are added.

## Inspector tuning (`ArcadeCarController`)

- **Suspension Travel** is the full spring length in metres. The authored
  wheel centre is halfway down the strut; the original spring reference and
  approximately the original loaded ride height are retained.
- **Maximum Compression / Maximum Extension** are metres above/below each
  authored wheel centre, in **FL, FR, RL, RR** order. Each is bounded to half
  the spring travel. The defaults are 35 mm compression and 90 mm extension.
  These are suspension settings, not a guarantee of clearance against every
  original fender at steering lock. Different wheels need not share limits.
- **Suspension Spring / Damper** retain N/m and N·s/m units.
  **Compression Damping / Rebound Damping** separate bump absorption from
  recovery. Damping uses relative contact-normal velocity (including moving
  ground), rather than differences between noisy raycast lengths.
- **Bump Stop Range / Spring** add a quadratic spring before full bump.
  A predictive, force-limited physical end stop also acts on the chassis.
  Setting the progressive spring to zero does not disable the travel limit.
- **Maximum Suspension Load** bounds the total upward force per wheel,
  including end stops, in multiples of the whole car's weight.
- **Suspension Smoothing Time** defaults to 25 ms after interpolation of the
  previous/current physical wheel samples. **Maximum Visual Suspension Error**
  limits extra smoothing to 6 mm. The contact plane of the actual physics
  raycast also constrains rendered tires; there are no visual ground raycasts.
  Zero smoothing leaves interpolation enabled; zero error eliminates extra
  smoothing lag.
- **Visual Body Momentum** supplies measured-acceleration roll, squat and dive.
  A small sustained pitch load keeps acceleration/braking visible without
  exaggerated rocking. The damped motion has a shared 20 mm visual-travel
  budget, plus 1.2° pitch / 0.8° roll caps; combined motion is reduced as needed.
  These are presentation limits, not a guarantee of fender clearance.
  Constant-speed drift cornering is not treated as sustained braking.
- Enable **Suspension Gizmos** and select the car: cyan = available travel,
  red = full compression, yellow = progressive bump engagement, white =
  rendered tire radius, green = actual contact and normal.

These are raycast struts, not collision-solving tires. An instantaneous
terrain discontinuity beyond the available stroke, a wall, or an extreme
impact can exceed the physical force limit. The mesh remains within its
travel bounds while the chassis recovers; do not increase smoothing to hide
an unsuitable course collider or incorrect fender limit.

## Original car visuals

All car prefabs, body-kit parts/definitions and garage scene mesh references
have been restored to their pre-edit versions. The generated arch variants
and mesh-authoring tool have been removed from the project. No mesh reshaping
is part of the suspension implementation.

Full-lock fender clearance is not resolved or claimed by the physics tests.
It must not be used to justify automatically changing the original car models.

## Automated integration checks

Copy `UnitySuspensionChecks.cs` into `Assets/Editor` of an **isolated copy** of
this project. Run Unity 6000.7 with:

```text
Unity.exe -batchmode -nographics -noaudio -projectPath <copy> -executeMethod UnitySuspensionChecks.Run -logFile <log>
```

The `Run` method does not save scenes or prefabs or read keyboard/gamepad input.
It writes `SuspensionResult.txt`, then exits nonzero on failure. It exercises
all six actual vehicle prefabs on flat and banked ground, landings at 50/100 Hz,
independent travel, progressive bump forces, bounded physical end-stop force,
30/60/144 fps presentation, repeated road bumps under power, reset and
floating-origin history.
Panel-ink endpoint/side encoding is checked separately: its UV0 is a position,
UV1/2 contain face normals, and the original degenerate line quads must not be
processed as ordinary textured triangles.

For an original chassis-collider/inertia comparison and graphical captures,
copy an original snapshot of the six car prefabs (without `.meta` files) into
`Assets/Editor/SuspensionBefore` in the isolated copy.
`UnitySuspensionChecks.Capture` (omit `-nographics`) writes factory before/after
and fitted-kit images to `SuspensionPreviews`.

Run `Tests/IdleHold/UnityIdleHoldChecks.cs` as a regression check as well.

## Visual acceptance

On Track and Alpine Endless, inspect each car (factory and available body kits):

1. Rest on flat ground and a bank: all four tires should meet the road without
   frame-to-frame chatter. Compare 30, 60 and 144 fps.
2. Cross a low bump with one wheel, then diagonally. Watch compression and
   controlled rebound, including a tire leaving/rejoining the road.
3. Hold both steering locks over bumps, including assisted countersteer. Check
   the inside tire's front/rear shoulder against the arch, not just its top.
4. Accelerate, brake and link drifts: lean should remain subtle and the original
   drift/steering response should be unchanged.
5. Jump/land, reset, pause/resume and cross an Alpine origin shift: no stale
   wheel offset, runaway spring oscillation or detached smoke/skid source.

Automated checks do not establish subjective ride quality or guarantee
clearance for subsequently changed meshes, tire sizes, stance or body kits.
