# Main menu scenery ink

`Menu scenery toon outlines` adds a welded inverted-hull batch for the
parking lot's remaining trees, houses, hill/woodland layers and utility
poles. Original meshes, materials, transforms,
lighting, car outlines, mountain artwork and mist are unchanged.

Tree outlines are about 2.2 pixels at 1080p; houses/poles are slightly
thinner. Hills use a thinner, cooler, distance-faded line. Width is
perspective-correct and scales with viewport height independently of URP render scale. Shared seam
vertices are welded in the derived mesh to avoid split hulls at corners.

The existing opaque depth hides ink behind foreground objects. The ink
draws before the existing atmospheric fog and cloud particles, so distant
hill contours remain integrated with the haze.

Performance: one extra geometry draw, sized to the remaining scenery,
with no runtime mesh updates, extra fullscreen
buffers, shadow casts or reflection captures. It is not a free effect,
but it does not add per-object outline renderers or post-processing passes.
The menu's fog and shadow optimizations remain enabled.

Adjust widths/colors in
`Assets/UI/MainMenu/Outlines/Scenery ink.mat`.
In Edit mode the derived mesh now refreshes automatically after deleting,
disabling, moving or changing source scenery, including Undo/Redo. Only
changed source geometry triggers a bake; camera/UI/particle changes do not.
Empty categories (including deleting the last tree) are valid and leave
no old ink behind. Automatic refresh saves only the derived mesh asset,
not the user's open scene or source models. It does not recreate an
intentionally deleted outline batch or add runtime polling.

The manual fallback is **Tools → Chasing Horizon → Refresh Menu Scenery
Toon Outlines**. This does not rebuild or alter original scenery.

Validation: copy `Tests/MenuLighting/UnityMenuSceneryOutlineValidation.cs`
to an isolated project's `Assets/Editor` and run
`-batchmode -executeMethod UnityMenuSceneryOutlineValidation.Run -quit`.
