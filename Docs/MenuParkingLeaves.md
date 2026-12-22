# Parking-lot leaves

The existing `MenuDriftingLeaves` component on the Main Camera now also creates
settled green leaves on the visible parking asphalt. No scene rebuild is needed.
Both effects are previewed in the Game view and run in the main menu only.

- **Fallen Leaf Count** controls the ground scatter (default 72). This is one
  cached mesh, not individual GameObjects, rigidbodies or particle systems.
- Existing **Leaf Count** (16 in the menu), **Light Tint** and **Dark Tint** control
  the sparse airborne batch and green palette. Leaves drift, gently tumble and fade/recycle
  entirely inside the visible frame, from near the pavement up through the trees
  and upper frame. Fresh leaves enter high in the frame rather than only near the road.
- Ground placement samples the existing asphalt evenly in world space, then
  rejects anything outside the Main Camera's frame or behind its opaque main-menu
  button column. This covers the farther parking bays as well as the road, rather
  than concentrating large leaves in foreground screen-space clusters.
  Every accepted leaf corner must be inside the frame; no off-screen field is built.
- The active car's body, wheels and body kit have a padded no-leaf footprint.
  Ground leaves cannot overlap it, and low airborne leaves cannot pass through
  or underneath the car. Switching/rotating the car updates this exclusion.
- Ground scatter is rebuilt only when the camera framing, asphalt transform/mesh,
  car footprint, count or inspector settings change. Ordinary drift never updates ground geometry.
- Both renderers are enabled only while their owning Main Camera renders, not for
  Scene view, reflection probes, other cameras or the preview UI compositing camera.
  Generated meshes/objects are temporary and cleaned up on disable/scene unload.

## Validation

Copy `Tests/MenuLighting/UnityParkingLeavesValidation.cs` into the Editor folder
of a silent disposable project prepared by `Tests/Underglow/PrepareValidation.ps1`.
Run Unity in batch mode with `-executeMethod UnityParkingLeavesValidation.Run`.
The runner exits itself and writes `ParkingLeavesValidation.result` plus
`parking-leaves-before.png`, `parking-leaves-after.png`, and
`parking-leaves-drifting.png` in that project.

Checks include sparse ground coverage across near/far depth bands, green colors,
all vertices inside the camera frustum, 60 seconds of drift with upper-frame
coverage, no ground leaves beneath any of the eleven cars (including rotation),
stationary settled leaves, landscape/portrait resizing, camera isolation,
shader compilation, and cleanup.
