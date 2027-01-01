# Vehicle engine audio

All eleven `Assets/Prefab/Cars` prefabs reference dedicated profiles in
`Assets/Audio/VehicleEngines`. Change the **Engine Profile** field on
`CarEngineAudio` to audition another profile. Clear it to restore the original
bank, idle and effects; the old serialized references are preserved.

## Runtime behaviour

- `CarEngineAudio` reads `ArcadeCarController` and shares the cockpit's RPM and gear.
  The controller's **Drivetrain** settings define mechanical gearing independently
  of the 54 km/h track speed governor. At full pedal the first shift is around
  23 km/h; lighter throttle selects earlier shifts and can reach fifth for cruising.
  Shift timing and the RPM at the governor vary by car.
- One lightly smoothed real engine RPM drives every combustion loop. Adjacent
  RPM/idle blends compensate for shared firing-pulse energy; correlated loaded/coast
  beds crossfade linearly to avoid a boost in loudness.
- Engine load/throttle opens the recorded exhaust tone. Lifting retains a
  quieter, darker RPM-matched coast bed rather than muting the motor.
- Pedal input brings the dry intake forward during clutch take-up. A shift briefly
  softens the intake while the engine matches revs. At the governor the transmission
  whine falls away; held throttle keeps the same loaded tone and level.
- With sustained high pedal at the speed cap or near redline, short uneven firing
  gaps vary the exhaust harmonics and intake attack. All combustion voices share
  a small timing variation around measured RPM. This changes audio only. Burnouts
  and unloaded revs follow the actual limiter cut and recovery instead.
- The intake has its own emitter and recording. The player mix keeps 22% direct
  sound, with the remaining sound positioned on the vehicle at full level within
  the chase-camera radius.
- Only turbo profiles build audio pressure, play compressor spool and release
  pressure on a real lift/upshift after a loaded run. Standing free-revs do not
  generate fictitious boost. NA profiles have no turbo emitters or release.
- Lancer lift anti-lag is a short, bounded packet after a loaded high-RPM lift.
  Other profiles have one quieter high-RPM overrun transient with a cooldown.
  Nothing fires periodically at idle. Renewed throttle, shifts, loss of contact,
  reset or disabling the car cancels pending overrun events.
- `ExhaustAfterfire` handles visible ignition for the garage cars, including
  Free Roam. A loaded pull above 55% of redline for at least 0.2 s primes
  the effect. A hard upshift above 80% of redline produces a short crack
  during the torque cut. A quick lift above 62% produces a smaller flame
  and a lower double pop. The handbrake cancels pending ignition. There
  is no flame on idle, stationary revs, downshifts or steady throttle.
  The sound plays once for all outlets and replaces the quieter profile
  overrun on that lift. `Tools/EngineAudio/build_afterfire.ps1` regenerates
  the two original 48 kHz mono PCM clips in `Assets/Audio`.
- Pause freezes all audio sources; reset clears pressure/queued one-shots;
  disabling stops voices; destruction frees generated legacy loop copies.

## Tuning

Profile assets expose band gains, RPM crossovers, idle trim, closed/open
exhaust cutoffs, RPM smoothing, turbo spool/bleed time, transient volume/count
and anti-lag. **Governor Bite** controls the strength of firing gaps at the cap;
**Intake Gain** sets the separate upper harmonics. Master volume, player
presence, tire mix and spatial settings
remain on the vehicle's `CarEngineAudio`. The profiles never infer identity
from an object's name and do not require a scene-wide setup/rebuild.

Vehicle authoring tools explicitly reassign the destination profile after
copying audio from a template, so rebuilding a model preserves its identity.
See `Assets/Audio/VehicleEngines/SOURCES.md` for source rights and rebuilding,
and `Tests/EngineAudio/README.md` for acceptance checks.
