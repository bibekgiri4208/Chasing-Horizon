# Desert Dune surface art

Local painted-style source assets, not the old periodic ripple / polygon-crack
textures. `Tools/DesertArt/Build-PaintedSurfaces.ps1` produces the PNG paintings
and editable SVG brush gestures using layered translucent Bezier strokes.
The PNGs additionally contain a sparse embedded-grain pass.

| Pigment | Colour |
| --- | --- |
| Cream-apricot sand | `#E4BE96` |
| Compacted warm earth | `#B49678` |
| Sage cactus body | `#6E966B` |
| Painted cactus ribs | `#C2C991` |
| Dry wood | `#6E4730` |
| Sage-black silhouette ink | `#121B16` |

The paintings deliberately avoid regular waves, crack networks, paving-like
cells, hard borders and baked lighting. In-game material sampling blends three
independently rotated/offset impressions with explicit mip gradients, plus a
second broad paint scale on the sand.

Change the script's palette/gestures and rerun it, or edit/rasterize the SVGs into
the same PNG filenames. **Rebake Desert Ground Textures** imports the PNGs into
the existing Unity texture assets while retaining their GUIDs.

Lighting is separate: a three-colour terrain ramp and an illustrated prop shader
apply the scene sunlight/shadows. The natural volumetric atmosphere remains
enabled.
