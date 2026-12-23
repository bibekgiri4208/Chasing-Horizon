# Main menu parking sunlight

The menu uses a 2.3-intensity warm directional sun, high-quality soft
shadows, tighter contact bias, cool skylight and warm ground bounce.
The existing sun direction, camera, UI, landscape, mist and mesh layout
are retained. Shared URP quality assets and driving materials are not edited.

`MenuParkingLighting` on the main camera enables a modest direct-light
boost and rough, warm environment reflections in the parking/car shaders.
These accents are camera-scoped and explicitly cleared after rendering,
so shared car paint retains its normal appearance on driving cameras.
Asphalt remains dry and rough; reflections are deliberately restrained.

The existing `Showcase Sky Reflection` probe now uses a box-projected,
256-pixel baked capture of the actual lot:
`Assets/UI/MainMenu/Countryside/Lighting/Parking lot sunlight.exr`.
Cars, the rider and drifting cloud particles are excluded during baking.
There are no recurring realtime probe captures.

To rebuild after changing the lot, use **Tools → Chasing Horizon →
Refresh Parking Lot Sunlight and Reflection**. This authoring command
changes only the lighting profile and reflection; it does not rebuild scenery.

Validation: copy `Tests/MenuLighting/UnityParkingSunlightValidation.cs`
into an isolated project's `Assets/Editor`, then run Unity with
`-batchmode -executeMethod UnityParkingSunlightValidation.Run -quit`.
It checks sunlight/shadows, the baked reflection, shader compilation,
visible lighting accents, camera isolation, a stationary menu camera and mist.

## Menu-only shadow budget

`MenuRenderBudget` temporarily clones the active URP asset in Play mode.
It caps shadow distance at 45 metres and cascades at two (a platform that
already uses one cascade keeps one). Resolution, high-quality soft
filtering, sunlight, baked reflections, render scale and AA are preserved.
The exact previous quality override is restored when the menu is disabled
or unloaded; shared PC/mobile pipeline assets are never edited.

Opening the scene in Edit mode does not switch the editor's pipeline.
The isolated `UnityMenuRenderBudgetValidation` test explicitly applies
the preview budget, checks preservation/restoration, and captures it.

## Clear village silhouettes

Local mist density and shaft strength are both **zero** in the saved menu
and its scenery builder. Do not turn them back on when rebuilding scenery.
The separate distant valley fog, cloud particles, hill softening and lighting stay enabled.

`AlpineAtmosphere.protectForegroundEdges` opts the menu into nearest-sample
MSAA depth for atmosphere only. URP's usual farthest-sample resolve can apply
background fog to a partially covered wire/pole pixel, producing a pale fringe.
Both renderer profiles reference `AtmosphereDepth.shader`; other scenes keep
their existing resolve by default. No extra render pass, increased resolution
or reduced antialiasing is needed.

Validation: copy `Tests/MenuLighting/UnityTownForegroundValidation.cs` into
the isolated project's `Assets/Editor`, then execute
`UnityTownForegroundValidation.Run`. Its thin-cable fixture checks foreground
coverage with 4x MSAA, unchanged distant fog and the non-MSAA path.
