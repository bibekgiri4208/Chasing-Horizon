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
