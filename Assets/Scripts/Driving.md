# Driving the car

Press Play in `Assets/Scenes/Track.unity` to drive **Tofu86** on the test ground.
`Assets/Scenes/Main menu.unity` still uses the red drift car.
The active car automatically connects the **MainCamera**-tagged
camera to its racing chase camera; no camera assignment is required.

In `Track.unity`, **Main Camera** already has a **Racing Chase Camera** component.
Before entering Play mode, select it and edit **Chase framing → Distance** in the
Inspector (default 4.5 metres), then save the scene. Height, look-ahead, smoothing
and speed-based framing are editable there too. The car fills in **Target** when
Play starts and reuses these saved settings instead of creating a new component.

| Action | Keyboard | Gamepad |
| --- | --- | --- |
| Accelerate | W / Up | Right trigger |
| Brake, then reverse | S / Down | Left trigger |
| Steer | A/D / Left/Right | Left stick |
| Handbrake / drift | Space | East face button (B / Circle) |
| Reset to starting position | R | Select / View |
| Toggle chase / free-look camera | V | — |
| Look around in free-look mode | Move mouse | — |
| Release free-look cursor / capture again | Esc / left click in Game view | — |

### Tofu86: easy arcade drift

Tofu86 now has a **Hot Slide-inspired, assisted drift tune**, not an exact copy
of that game's physics. Hold **W / right trigger**, build a little speed, then
steer to slide. No handbrake hold or expert countersteering is required.

- Automatic power drifts start above roughly **22 km/h** with meaningful steering.
  Small stick corrections stay in grip mode; stronger steering changes drift
  angle and corner radius.
- Keep accelerating and steering to hold the slide. Steer the other way to link
  into an opposite drift. Automatic yaw assistance catches excess rotation,
  and the front wheels visibly countersteer without losing the original camber.
- Release steering to straighten smoothly; lifting throttle or braking also
  exits the drift. **Space / B / Circle** is an optional stronger entry kick.
  Release it and continue on the throttle; holding it still slows/unloads the car.
- Momentum is redirected with bounded ground forces, not killed by sideways drag
  or replaced with a fake drift boost. Assist stops in the air. Reset clears it.
  Existing rear tyre trails respond to the resulting real wheel-contact slip.

Tofu86 uses a **4.8 m/s² acceleration cap**, **220 Nm peak torque** and gentler
0.8 m/s² coasting, reaching 60 km/h in about **3.8 seconds** in the flat-ground
checks. Forward/reverse caps remain **90 / 18 km/h**; the assisted forward cap
uses total ground speed so sideways movement cannot bypass it. Suspension, wheel
camber, camera settings, sound recordings and input bindings are unchanged.

The red car retains its previous grippy handling. **Easy Arcade Drift** is
opt-in on each prefab: enabled on Tofu86 only. **Drift Maximum Angle** (36°),
**Drift Path Turn Scale** (0.85), **Drift Yaw Assist** (4), entry rate (3.5/s) and
exit rate (1.8/s) tune angle, path curvature, stability and transitions. Entry and
exit use hysteresis to avoid flickering between grip and drift near thresholds.
Opposite-direction transfers use **Drift Direction Change Time** (0.3 s) to ramp
the slip target and path curvature: the chassis unwinds before the trajectory
pulls into the other turn. Yaw acceleration is softened during that crossover,
and camera look-ahead follows the transferred steering rather than instantly
jumping to the opposite key. This does not slow initial entry or change held
drift angles. Reset, disabling the controller and leaving the ground clear the
transfer state. The red car's handling and camera response are unchanged.

**V** switches between the normal automatic chase view and a free-look orbit
camera. Free look stays attached to the moving car, so driving controls continue
to work while the mouse looks around, including behind the car. Press **V** again
to smoothly return to the chase view. It is not a detached WASD flying camera.
Free look captures/hides the mouse cursor; **Esc**, pausing or losing focus releases
it. Left-click the Game view to capture it again. Disabling the camera restores
the previous cursor state. Camera collision avoidance remains active in both modes.

Both `Assets/Prefab/Cars/Tofu86.prefab` and
`Assets/Prefab/Cars/Drift car red.prefab` are playable: drag either into a scene
with a collidable surface. Each includes the same driving controls, raycast
suspension, automatic gearbox, body/wheel animation, chase-camera hookup and
existing Lancer audio setup (Tofu86 does not yet have a separate engine recording).
In `Track.unity`, the old display-only Tofu is replaced by the playable prefab at
the same position. The red car is retained but disabled. To drive it instead,
disable **Tofu86** and enable **Drift car red** before Play. Keep only one player
car active, since both read the same input and automatically claim the camera.

In `Track.unity`, **Track Test Area** is a paved proving ground with three zones.
All distances below are local to the starting car, which still faces forward:

| Zone | Location / use |
| --- | --- |
| **01 Handling** | Four marked lanes ahead: 9 cm suspension bumps at 21 m left; six slalom posts at 10 m left, spaced 10 m apart; the 1.1 m ramp straight ahead at 38 m; the 1.8 m ramp 14 m right at 62 m. Dashed boxes identify clear landing areas. |
| **02 Skidpad** | 61 m right / 65 m ahead. Inner and outer circles at 12 / 27 m, with a dashed 19.5 m driving radius. Use it for steady cornering, handbrake slides and grip recovery. The centre is painted, not a solid island. |
| **03 Braking** | The long straight on the far right, with a checkered start, 25 / 50 / 75 / 100 m references and an amber brake line. Ten-metre stopping references follow the brake line, then an open runoff. The adjacent lane provides a return route. |

Two offset barriers form a low-speed chicane beyond the slalom. The front apron,
pit bays and rear cross-connection let you move between tests without crossing a
jump landing. Signs, arrows and amber hatching separate stations. Road paint has
**no colliders**; only paving, original obstacles, low boundary curbs and sign
supports affect physics. The straight's far end is deliberately not walled off.
The facility builder leaves car spawn, original terrain, handling and audio alone.

Filtered road paint is excluded from lightmap baking and receives probe/sun
lighting instead. Its second UV channel stores shader shape data, not lightmap
charts; enabling **Contribute GI** on these three paint objects can trigger
Unity's `meshAtlasIndex >= 0` baking assertion. The builder preserves this exclusion
when rebuilding the ground or upgrading its markings.

The facility is baked into `Assets/Prefab/Track Test Area.prefab`; nothing is
generated during Play. To regenerate it, use **Tools → Chasing Horizon → Rebuild
Track Test Ground**. This replaces the **Proving Ground - Generated** subtree and
resets the original obstacle positions, so save custom edits separately first.
The editor builder lives in `Assets/Editor/TrackTestAreaBuilder.cs`.

The controller uses **custom raycast suspension and a wheel-coupled arcade
drivetrain**. There are no WheelColliders or tire-solver traction-control cuts.
Engine torque is converted into longitudinal force through the gearbox; the
Rigidbody handles gravity, collisions, suspension and jumps. Driving never
teleports or rotates the transform.

The **red-car grip tune** responds immediately and is capped at 3.2 m/s², with brief
torque dips during gear changes, never an extra launch boost.
Steering responds in about 0.1 seconds, with useful turning authority at
full speed rather than a realistic tire-slip steering restriction. Sideways grip
keeps ordinary corners planted. Hold the handbrake to loosen grip and slide;
release it to recover grip over 0.3 seconds. Brake before very tight corners.

The following table describes that original **red-car grip tune**; Tofu86's
drift-specific overrides are listed above. Defaults are saved in each prefab
under `Assets/Prefab/Cars`, so scene instances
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

Wheel visuals use ground travel for spin and ray length for suspension. Each
wheel's rolling axle is inferred from the thinnest dimension of its local mesh
bounds, including tire/rim children. Rolling happens around that axle **after**
the authored model orientation, preserving Tofu86's drift camber without wobble.
Steering turns the complete tilted wheel assembly. Mirrored wheels on the red
car still roll in the correct direction; their original **180° Y rotations on
FL and RL are preserved**. This is visual camber, not a change to tire grip or
suspension forces. Use a unit-scale car
root and adjust the model's size before tuning suspension.

### Visible body momentum

The shell has a small, damped spring response to **measured local acceleration**:
acceleration lifts the nose, braking dips it, cornering leans it outward, and
bumps/landings briefly compress it. This is visual body movement, **not physical
tyre-load transfer**. Longitudinal/lateral driving forces still act through the
Rigidbody centre; wheel suspension, grip, steering, acceleration, gearbox and
engine audio are unchanged. The wheels stay independent and follow their ground
rays rather than tilting with the body mesh.

**Visual Body Momentum** defaults: pitch 0.18° per m/s² (about 0.58° at the red
car's acceleration cap, 0.86° for Tofu86), roll 0.12° per m/s², capped at 1.2°
pitch / 1.5° roll. Extra vertical
mesh travel is capped at 4 mm to reduce wheel-arch overlap. **Body Spring Frequency**
is 2.1 Hz and **Body Spring Damping** is 0.9: subtle movement with almost no rebound,
rather than a loose, floaty chassis. The spring uses an analytic time step to
remain stable through low frame rates. Airborne body offsets settle toward
neutral; actual jump and landing attitude still belongs to the Rigidbody.
Reset/disable clears the
offsets and spring velocity. **Body Lean** scales the effect; zero disables it.

Check launch/lift, braking, left/right corners, reversing and jump/landing from
the chase camera. Confirm the shell does not visibly clip the wheel arches;
limits are tuning bounds, not a guarantee for differently scaled car models.

## Drift tyre marks

Both playable car prefabs include **Tire Skid Marks**. Sliding above 12 km/h
leaves two soft-edged rubber trails at the rear suspension contact points.
Slip is measured at each tyre, not inferred from pressing a steering key.
The handbrake can also leave marks while the rear tyres slide locked in a
straight line. Ordinary gripping turns and stationary revving do not emit marks.

Marks stay on the road rather than following the car. They break at jumps,
surface changes, sharp discontinuities, reset/teleport and loss of grip contact;
they do not bridge through the air or back to the spawn. By default, terrain and
surfaces attached to Rigidbodies are excluded. **Markable Layers** filters other
surfaces. Mark width comes from the actual wheel mesh, preserving Tofu86's camber.

Trails last **35 seconds**, fading over the final **8 seconds**. Soft edges,
subtle tread grooves and distance filtering keep them from looking like solid
black ribbons. They darken the existing road/paint lighting, cast no shadows and
have no colliders. The effect does not change grip, suspension or driving forces.
One world-space mesh per car uses a bounded **4096-segment ring**, not a growing
collection of GameObjects. Disabling emission lets old marks finish fading;
destroying the car or unloading the scene releases its generated mesh.

Adjust detection thresholds, width, lifetime and segment budget on **Tire Skid
Marks** in the car prefab; edit tint/opacity in `Assets/Effects/Tire Marks.mat`.
Restart Play after changing buffer/lifetime settings. This effect adds rubber
marks only, not tyre smoke.

## Handling checks

After changing tuning, check these on a wide, flat collidable surface:

- Full-throttle launch: immediate response, bounded acceleration, short shift
  dips matching audible gear changes, and a 90 km/h cap.
- Red-car corners at 60 and 90 km/h: responsive turning without sustained sideways sliding.
- Tofu86 power turns at 36, 60 and 90 km/h: easy entry without handbrake, a stable
  slide without spinning, and rear tyre trails. Link left/right slides and release
  steering to recover grip; verify total speed stays around the forward cap.
- Brake from 90 km/h: the car remains steerable and stops before entering reverse
  if you release the brake; hold the brake to reverse once stopped.
- Release throttle or brake while sitting on the speed cap: the limiter must not
  replace stronger coasting/braking with a tiny correction that holds top speed.
- Handbrake turn: the rear can slide intentionally. The red car regains grip on
  release; Tofu86 can continue drifting if throttle/steering are still held.
- Jump/landing: no acceleration or steering torque in midair; suspension settles on landing.
- Reset during a slide: velocity, steering, grip and suspension state reset.

## CMR2 Lancer audio

`CarEngineAudio` is already attached to the car prefab and uses the Lancer pack
in `Assets/Audio/PC Computer - Colin McRae Rally 20 - Lancer/lancer`.
Press Play with the scene's AudioListener enabled to hear it. No clip assignment
or extra AudioSources are needed; the component creates and manages its emitters.

| Original files | Reconstruction role |
| --- | --- |
| `fs-lancer.wav` | Low driving-engine loop; no longer the main idle sound. |
| `rm-lancer.wav` (Idle Loop) | Exhaust idle/low-rev layer, level-matched to the driving bank with a gentle 25 Hz subsonic cut. |
| `fm/ft-lancer.wav` | Mid/high engine timbres, pitch-matched to the same controller RPM. |
| `rs/rm/rt-lancer.wav` | Alternate driving bank; select **Use Rear Bank** before Play to audition it instead. Only one driving bank is selected; the separate idle layer blends into it. |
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
The controller's idle stays at 1800 RPM. Idle sample selection and EQ are handled
separately in the audio component and do not alter the drivetrain.

`CarEngineAudio.Rpm` / `.Gear` read the controller directly. Other useful
diagnostics are `WheelRpm`, `CoupledEngineRpm`, `OverallGearRatio`,
`EngineTorqueNm`, `DriveAcceleration`, `IsShifting` and `IsClutchSlipping`.
Every loop's pitch is `EngineRpm / its recording-reference RPM`. Audio only
reads state; it never changes the car's velocity, torque or gearbox.

Repeatable drivetrain checks are in `Tests/Powertrain`; run
`dotnet run --project Tests/Powertrain/Powertrain.Checks.csproj` with the .NET 10
SDK. These verify equations, torque/force identity and shift causality, not
subjective sound quality or original-game sample calibration.

One three-loop bank handles driving, with a separate **Idle Loop** at rest.
The prefab uses `rm-lancer.wav` for that idle instead of the previous `fs-lancer`
driving loop. **Idle To Driving RPM** spans 1950–3300 RPM, with a smooth
equal-power blend and 0.18 s timbre response. Neither raw pedal input nor road
speed switches the idle recording off. It also follows RPM during stationary
revving and returns as revs settle. Mechanical RPM, shifting and handling are
unchanged, as are the driving recordings and their pitch calibration.
**Idle Sample RPM** is 4210; **Idle Gain** is a recording trim of 0.48, not
another quiet-idle multiplier. Raw clip RMS is approximately 0.378 for RM versus
0.219 for FS: `0.378 * 0.48` closely matches `0.219 * 0.82` before filtering.
The **Idle High Pass Hz** is now 25 (Q 0.707), below the roughly 60 Hz idle firing
tone that the previous 70 Hz filter was cutting. The driving sources remain
unfiltered. Idle uses the same under-hood position and close player-car mix.

This is an alternative recording from the supplied pack, not a verified original
CMR2 idle take. **Idle Loop** can be replaced independently; use that recording's
native RPM in **Idle Sample RPM**. Clearing Idle Loop safely falls back to the
low driving loop rather than muting the engine. Restart Play after changing clips.

Low and mid driving recordings have nearly the same native engine pitch:
**Front Sample RPM** defaults to 4200 / 4160 / 6120, separately from the timbre
crossover thresholds. Matching these pitches avoids mixing different apparent
engine speeds during crossfades. **Idle Volume** is 0.48. Idle and driving layers
share one load/volume envelope, with an audible-load attack of 0.125 s and release
of 0.05 s. Near idle, only 25% of the full-load loudness increase is available;
the rest opens up progressively with actual RPM, reaching the existing 0.95
full-load target at 3300 RPM. This avoids a full-volume roar on the first gas
frame without disconnecting pitch from the engine. Voice fades use the same
0.05 s response in both directions to avoid crossfade bumps. Braking is not
reverse throttle until actually reversing. **Unloaded Volume** (0.65) is blended
in as RPM rises, keeping free revs lighter without cutting idle on a key press.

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
inside the engine bay; transmission whine sits lower in the chassis. All six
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

## PC image quality

The **PC** quality tier uses Forward+ rendering with **4x MSAA**, **1.5x render
scale** (2880 × 1620 internally for a 1920 × 1080 output), and full-resolution
opaque textures. The Track camera adds **High SMAA** instead of FXAA to smooth
road markings without temporal ghost trails. **64-bit HDR buffers** and a
**64-step HDR colour-grading LUT** improve highlight/gradient precision. This PC
pipeline is shared by the desktop scenes; mobile renderer settings are unchanged.

Tofu86's body, rim and tyre atlases keep their **native 1080px / 720px sizes**
instead of being resized to power-of-two dimensions. Desktop imports are
uncompressed, mipmapped and use trilinear / **16x anisotropic filtering**, keeping
small decals and angled surfaces cleaner without inventing higher-resolution art.

The paving uses **1024 × 1024 seamless albedo, normal and metallic/smoothness
maps**, with individual centimetre-scale aggregate chips in a darker binder,
stronger stone-edge normals and a rougher dry finish. A separate **32-metre wear
layer** adds broad weathering, stretched rubber scuffs and sparse broken
tar-repair seams, instead of repeating large stains with every 4-metre aggregate
tile. Mipmaps, trilinear and
16x anisotropic filtering keep small stones from becoming distant white noise.
Paving tangents are added for correct normal-map shading; mesh positions, UVs,
triangles and collision geometry are unchanged. The old `Asphalt Grain.png` is
retained as a fallback, not the active surface after the quality upgrade.
**Tools → Chasing Horizon → Refresh Asphalt Surface Only** regenerates just
these maps/material settings without opening or saving a scene. Road markings,
geometry, lighting, sky and driving physics are not changed by this operation.

PC ambient occlusion uses **stable interleaved-gradient sampling**, **12 samples**,
full resolution and the high-quality bilateral filter. This replaces animated
blue-noise sampling, which can look grainy without temporal accumulation. Its
lighter 0.32 intensity / 0.25 m radius keeps contact shading around the car and
obstacles without making road noise prominent. Distant AO fades out by 45 m.
Output dithering is disabled on both game cameras. Film grain is already zero;
motion blur and depth-of-field blur remain off. The painted sky is unchanged.
Track bloom is reduced from intensity 3 to **0.2**, with a **1.1 threshold** and
high-quality filtering: normal white paint/bodywork no longer produces a large
glowing halo, while very bright highlights retain a little bloom.
These changes remove noise at the source, rather than hiding it with blur or
aggressive sharpening. The sky artwork, sun, bloom balance and car controls are
unchanged by the broader Track quality upgrade.

Track uses balanced **trilight ambient fill** so unlit sides are not completely
flat/black, plus a **512px HDR environment reflection** covering the facility.
The cubemap captures only static scenery, not a frozen image of the player car.
It is baked once and referenced in **Custom** mode on **Track Environment
Reflection**; no six-camera reflection rendering runs during Play. Car paint
and alloy-rim smoothness are tuned to use this environment lighting.

**Tools → Chasing Horizon → Upgrade Track Visual Quality** reapplies these
settings, regenerates the surface maps and rebakes the reflection. It opens and
saves `Track.unity`, so save your current scene first. Re-run it after changing
the static surroundings or sky. The editor utility is
`Assets/Editor/TrackVisualQuality.cs`; no runtime generator is added.

The road stripes, arrows and skidpad circles also use **Filtered Road Paint**:
screen-space derivative filtering integrates each stripe across its pixel
footprint, so distant markings fade continuously instead of becoming a chain of
hard, flickering pixels. Circles are evaluated analytically rather than showing
polygon edges. An invisible geometry margin supports that filtering; it does
not widen the actual paint. Paint receives sun shadows but does not cast its own
tiny floating shadows or add colliders. The original block lettering is retained.
**Tools → Chasing Horizon → Upgrade Road Markings Only** updates just the three
paint meshes/materials, preserving the facility's existing object IDs and layout.

Directional shadows use a **4096 atlas**, **four cascades**, and **100 m distance**.
The cascade splits prioritize the car and nearby obstacles (8 / 22 / 50 m); reduced normal bias
keeps small objects' shadows closer to their bases. High-quality soft shadows
and screen-space ambient occlusion remain enabled. Mobile renderer settings are unchanged.

Desktop builds retain native-resolution borderless fullscreen, with a **1920 ×
1080** default for windowed mode and resizable windows. Player settings do **not**
change the Unity Editor's Game view resolution: select **1920 × 1080** (or your
monitor's native resolution) there, turn off **Low Resolution Aspect Ratios** if
shown, use **1x** display scale, and ensure **PC** is the active quality tier.
A small or scaled-down Game view can still look soft despite the render settings.

These settings cost more GPU time: 1.5x scale renders **125% more pixels** than
native resolution, about **44% more** than the previous 1.25x setting. HDR buffers
also use more bandwidth and the new surface maps use additional texture memory.
High-sample AO also costs more than the previous eight-sample mode, but is limited
to nearby surfaces; frame-time impact should be checked on your target PC.
If frame rate suffers, lower **Render Scale** to **1.25** or **1.0** in
`Assets/Settings/PC_RPAsset.asset` first; keep 4x MSAA and High SMAA enabled.
Check car silhouettes, thin lane paint and moving shadows while driving at
your target resolution; frame-rate and shadow-bias tuning still need an in-game
check on the target hardware.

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
