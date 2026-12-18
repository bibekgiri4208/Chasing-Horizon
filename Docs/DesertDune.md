# Desert Dune

**Play → Desert Dune** starts the endless desert drift course. Training Track
remains the practice area.

## Revised drift layout and presentation

The initial broad sweeping road has been replaced. Desert now uses Alpine's
existing drift-course foundation, not a separate highway-like generator:

- A **5.3 m road**, tightly linked opposite-lock entries, genuine returning
  **180° hairpins**, and compact S-bends. No inserted straight connectors.
- The same smoothly subdivided road ribbon, banking, clipped terrain/verge
  joins, collision registration, reset handling and floating-origin streaming
  used by Alpine.
- Warm directional sunlight, cool sky fill, soft cascade shadows and a shared
  post-processing grade.
- **The existing Alpine volumetric-atmosphere renderer**, with shadowed
  ray-marched, height-dependent, patchy desert air. Uniform Unity fog is disabled.
- Painted apricot/honey sand and compacted earth, with translucent pigment
  washes and sparse brush scuffs. The old crack cells and periodic ripple
  textures have been removed.
- Rotated, randomly offset three-way texture blending at two scales, with
  explicit mip gradients: no regular square UV tiling or cell-edge mip seams.
- An explicit cream / apricot / rose-taupe cel-lighting ramp on the dunes.
- Curved, asymmetric toon cacti with modelled painted ribs and rounded caps, leafless branching trees,
  dry yucca, sandstone rocks, roadside reflectors and bend chevrons.
- Dedicated three-band illustrated prop shading and dark-sage silhouette ink.

The biome is opt-in (`AlpineEndlessRoad.desertBiome`). Existing Alpine scenes use
the unchanged default path, vegetation, water, terrain and materials. No shared
pipeline quality settings or car physics are re-authored.

## Assets and authoring

- Scene: `Assets/Scenes/Desert Dune.unity`.
- Materials/textures: `Assets/Desert Dune`.
- Editable source paintings: `ArtSource/Desert Dune` (PNG and SVG). Reproduce
  them with `Tools/DesertArt/Build-PaintedSurfaces.ps1`, then use **Rebake Desert
  Ground Textures** to import them without changing asset GUIDs.
- `DesertDuneEndless` is a small scene identity/inspection facade over the shared
  course component; it no longer generates its own road.
- **Tools → Chasing Horizon → Revise Desert Drift Course and Lighting** updates
  this scene only. **Rebuild Desert Dune Preview** reconstructs transient meshes.
- `DesertDuneBuilder.UpdateMenu` adds only this mode choice and its navigation,
  without rebuilding the garage or menu scenery.

## Validation

Run `Tests/Desert/RunValidation.ps1` against a disposable copy. It checks the
maximum low-curvature transfer across 12 seeds, returning hairpins, road
collision, volumetric-atmosphere configuration, shaders, textures, garage-car
selection and menu loading. Rendered driving views and a top-down layout are
saved in `Tests/Desert/Captures`.

Audio is disabled in the disposable project's `AudioManager`, its master volume
is zero, and a runtime listener mute supplies an additional safeguard. None of
these test-only changes alter the real game's audio settings.
