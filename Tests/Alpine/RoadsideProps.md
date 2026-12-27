# Roadside posts and timber bridges

- White roadside reflectors are independent breakaway objects, retaining the
  original 18 m spacing. They share one 84-vertex mesh per course. The dark band
  is paint on continuous faces: no extra boxes, internal caps, triangle strokes
  or vertical edge strips. Independent welded UV1 normals drive a black
  exterior silhouette (2.25 px at 1080p) while face normals retain toon lighting.
- Posts start planted as kinematic triggers. A moving car releases only the
  struck post into a light, spinning rigidbody with gravity and ground collision.
  It yields to the hitting chassis rather than becoming a fixed barrier. Debris
  expires after eight seconds or when its owning road chunk retires.
- Shared post geometry survives individual chunk/debris removal and is released
  once by the course. Posts remain in the streamed hierarchy for origin shifts.
- Chase/free-look obstruction checks ignore reflector colliders (including
  child colliders). A knocked post remains solid physics debris without acting
  like a wall that pulls the camera into the car. Real scenery still obstructs
  the camera normally.
- A car strike plays one short, spatial hollow-plastic clonk at the impact
  location. Gain/pitch follow impact speed; repeated contact cannot retrigger
  the same post. It respects master volume/pause and releases its emitter after
  playback. Unhit posts do not allocate audio sources. The original 0.32 s mono
  PCM asset is reproducible with `Tools/EngineAudio/build_pole_impact.ps1`.
- Timber has three-band lighting, restrained wood detail and black outlines.
  Deck planks retain their existing mesh/collider and surface height. The
  underside and longitudinal beams are continuous ribbons without caps/ink
  strokes at spline tessellation or chunk joins; support piles get smooth
  exterior shells, not ink along every box edge. Beam/pile shading does not
  repeat the deck's board seams and fasteners.
- Startup/deferred streaming budgets and vehicle handling are unchanged.

## Validation

Prepare an isolated project with `Tests/Alpine/PrepareValidation.ps1
-Destination <fresh-folder> -IncludeAlpineScene`, then run Unity with
`-batchmode -force-d3d11 -noaudio -projectPath <folder>
-executeMethod AlpineRoadsidePropsValidation.Begin -job-worker-count 2
-logFile <log>`.

`RoadsidePropsValidation.txt` reports geometry/shader/collision checks,
exterior-only post pixel coverage, a real moving-car hit, tumbling, origin
shifting, debris expiry and shared-mesh cleanup. `RoadsidePropsCaptures/`
contains post, bridge-deck and bridge-support renders. The test runs outside
the user's open Unity editor.

## Recorded result

Unity 6000.7.0f1 / D3D11 isolated graphics and Play Mode validation passed:
204 startup posts share one 84-vertex mesh; the post scan finds exterior ink
only; bridge deck collision remains identical to its rendered surface; a real
car hit produces translating/tumbling debris without stopping the chassis.
Floating-origin shifting, eight-second expiry, chunk retirement and course
teardown also passed. See [RoadsidePropsResult.txt](RoadsidePropsResult.txt) and
the [post/bridge captures](RoadsidePropsCaptures/). This is a functional/visual
check, not a new FPS benchmark.

For the post/camera regression, run `AlpinePostCameraValidation.Run` in the
isolated project with `-batchmode -nographics -noaudio`. It reproduces the close
solid-post sphere-cast hit and checks chase, orbit, tumbling debris, child
colliders, and preserved static/dynamic wall avoidance and recovery. Results
are written to `PostCameraValidation.txt` in that project.
Recorded [camera regression result](PostCameraResult.txt): PASS. The reproduced
post previously shortened the arm to 0.336 m; it now stays at 3.650 m, while a
real wall still retracts it to 2.100 m and recovers normally.

For audio, run `AlpinePoleAudioValidation.Begin` with `-batchmode -force-d3d11`
(omit `-noaudio`). It checks PCM data/scene wiring, playback on a real car hit,
spatial settings, the one-shot guard and emitter cleanup. Its isolated listener
is muted to avoid playing test sounds into the user's speakers.
Recorded [audio result](PoleAudioResult.txt): PASS. A real car hit starts one
spatial impact, repeated contact does not restart it, the emitter stays at the
strike location and is removed after playback. PCM peaks at 0.800 with silent
endpoints; the baked asset regenerates byte-for-byte. Playback was exercised
with the isolated listener muted, not subjectively auditioned.
