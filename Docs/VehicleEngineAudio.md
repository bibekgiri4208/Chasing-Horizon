# Vehicle engine audio and gearing

Choose an `EngineSimulationProfile` from `Assets/Audio/Engine Audio Simulation`
in **Car Engine Audio → Engine Profile** on any `Assets/Prefab/Cars` prefab
before starting Play Mode. Cars share the stereo recordings. Each car has its
own throttle, shift and limiter state. The active garage selection supplies
the driving instance on each track.

## Road speed and automatic shifts

All 11 cars use the original **54 km/h** governor, **3 m/s²** stock acceleration
and **32 km/h** tight drift target. **Drivetrain → Geared Speed Kmh** is the
car-specific speed at direct-drive redline (83–102 km/h). It calibrates the
shaft speed independently of the governor. Ratios are 3.50, 2.22, 1.63, 1.22,
1.00 and 0.88. Sixth is an overdrive; adding it leaves gears 1–5 unchanged.

On a full-pedal run the cars shift near 23, 36 and 50 km/h and settle in
fourth. A light pedal can select fifth and, after two seconds of stable
cruising near the cap with adequate RPM, sixth.

The automatic holds the current gear while drifting and for 350 ms after
release, including quick steering reversals. Sustained high shaft speed
(160 ms) or low RPM under power (320 ms) can still request a protective
shift. Driven-wheel slip contributes to RPM but not governor speed.

Pulling the handbrake while moving cuts drive and holds the selected gear.
The engine targets that gear's rolling RPM as the car slows, dropping toward
idle on lift. Releasing the handbrake matches revs progressively. Sliding
to a stop stays in this mode until release; press again at rest to free-rev.

## Playback

`CarEngineAudio` reads `ArcadeCarController` RPM, drive demand, braking,
burnout, shift, gear and limiter state. `EngineSimulationProfile.Evaluate`
returns the simulator's per-loop gains and pitches. At rest only the profile's
**Idle** clip plays, at native pitch and the profile's **Idle Gain**. Each
roughly ten-second loop is built from that profile's `offLow` and `onLow`
simulator samples, with its own exhaust cadence. Opening the throttle
brings in the loaded recording. On a lift the idle and coast recordings
crossfade between 1800 and 2700 controller RPM. The four driving loops use
the simulator's tuning at 5000 RPM and follow the crank proportionally.
For example, a 25% drop in RPM lowers their pitch by 25%.

Drive demand blends the pedal with the powertrain's delivered load. The
clutch torque dip briefly unloads the engine on an upshift. A held pedal at
54 km/h settles toward a lighter cruise sound as the governor tapers drive.
Free revs and stationary burnouts follow pedal demand directly.

Transmission sound fades in with wheel-coupled RPM, trimmed by 9 dB to keep
whine behind the engine. A neutral window and downshift blip follow real
gear changes. Procar omits the gearbox samples, as in the source. Free revs
and burnouts use each profile's limiter. On the road the shaft must stay at
redline for 200 ms outside a shift before a cut plays.

**Player Engine Direct Mix** keeps 26% of the engine in direct stereo.
The remaining 74% follows the rear emitter with distance attenuation beyond
2.75 m, so the exhaust moves with the car during slides and camera orbits.
**Effects Direct Mix** separately controls the gearbox, tires and afterfire.
**Tire Roll Volume** controls a low-pass copy of the tire scrub sound.
It follows wheel contact and road speed, fading out during a slide, in the
air or at a stop. Wheelspin raises engine pitch independently of tire roll.
Disable **Player Car Mix** for world-space vehicles. Silent loops release their Unity voices.
The older `VehicleEngines` banks, idle, pulse, intake and whine do not play
alongside the simulator. Drift tire effects and handbrake afterfire have
separate emitters.

See [reference, import and checks](../Tests/EngineAudio/README.md) for the
source build, limiter adaptation, WAV preparation and Unity validation.
