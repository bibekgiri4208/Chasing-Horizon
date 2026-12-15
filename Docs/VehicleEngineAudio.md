# Vehicle engine audio

All eight `Assets/Prefab/Cars` prefabs reference dedicated profiles in
`Assets/Audio/VehicleEngines`. Change the **Engine Profile** field on
`CarEngineAudio` to audition another profile. Clear it to restore the original
bank, idle and effects; the old serialized references are preserved.

## Runtime behaviour

- `CarEngineAudio` only reads `ArcadeCarController`. No wheel, torque, ratio,
  acceleration, speed limit or physics setting is changed.
- One lightly smoothed real engine RPM drives every combustion loop. Equal-power
  adjacent-RPM/idle blends keep the note continuous; correlated loaded/coast
  beds crossfade linearly to avoid a boost in loudness.
- Engine load/throttle opens the recorded exhaust tone. Lifting retains a
  quieter, darker RPM-matched coast bed rather than muting the motor.
- Shifts/limiter reduce combustion gain briefly, following the controller state.
- Only turbo profiles build audio pressure, play compressor spool and release
  pressure on a real lift/upshift after a loaded run. Standing free-revs do not
  generate fictitious boost. NA profiles have no turbo emitters or release.
- Lancer lift anti-lag is a short, bounded packet after a loaded high-RPM lift.
  Other profiles have one quieter high-RPM overrun transient with a cooldown.
  Nothing fires periodically at idle. Renewed throttle, shifts, loss of contact,
  reset or disabling the car cancels pending overrun events.
- Existing handbrake detonation/afterfire and tire scrub/squeal remain intact.
- Pause freezes all audio sources; reset clears pressure/queued one-shots;
  disabling stops voices; destruction frees generated legacy loop copies.

## Tuning

Profile assets expose band gains, RPM crossovers, idle trim, closed/open
exhaust cutoffs, RPM smoothing, turbo spool/bleed time, transient volume/count
and anti-lag. Master volume, player presence, tire mix and spatial settings
remain on the vehicle's `CarEngineAudio`. The profiles never infer identity
from an object's name and do not require a scene-wide setup/rebuild.

Vehicle authoring tools explicitly reassign the destination profile after
copying audio from a template, so rebuilding a model preserves its identity.
See `Assets/Audio/VehicleEngines/SOURCES.md` for source rights and rebuilding,
and `Tests/EngineAudio/README.md` for acceptance checks.
