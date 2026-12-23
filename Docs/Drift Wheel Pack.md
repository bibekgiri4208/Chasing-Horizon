# Drift wheel pack

The original eight rims follow the written specifications in
`Chasing_Horizon_Drift_Wheels.pdf` (its concept images have inconsistent counts).
Eight additional rims follow `Chasing Horizon Drift Wheel Pack.png`; their
actual spoke/slot counts match that selected reference sheet.

| Design | Construction | Hub recess | Root / tip width |
| --- | --- | --- | --- |
| 6-Spoke | Six trapezoids, 60° spacing | 0.14 R | 0.190 / 0.160 R |
| 5-Spoke Deep | Five concave spokes, three radial sections | 0.28 R | 0.270 / 0.200 R |
| Mesh | Two opposing sets of ten diagonal beams | 0.12 R | 0.060 / 0.045 R |
| TE37 Style | Six nearly rectangular bevelled spokes | 0.08 R | 0.240 / 0.220 R |
| Y-Spoke | Six stems, split at 0.52 R | 0.13 R | 0.180 / 0.080 R |
| 8-Spoke | Eight tapered rectangles, 45° spacing | 0.10 R | 0.130 / 0.100 R |
| Dish | Solid face with eight actual peripheral slots | 0.18 R | — |
| Turbine | Five directional blades, four radial sections | 0.12 R | 0.180 / 0.270 R |

## Additional selected designs

The existing IDs 0–8 are unchanged, including Factory. The additions use IDs
9–16, so existing per-car wheel saves remain compatible.

| ID | Design | Construction | Hub recess |
| --- | --- | --- | --- |
| 9 | 3-Spoke Retro | Three broad, gently swept bevelled spokes | 0.14 R |
| 10 | 4-Spoke Cross | Four thick, square-ended cross spokes | 0.12 R |
| 11 | 4-Petal | Continuous dished plate with four rounded through-openings | 0.16 R |
| 12 | 3-Piece 4-Spoke | Four cross spokes, assembly flange, twenty modeled fasteners | 0.12 R |
| 13 | Triangle 5-Spoke | Five tapered spokes with flared outer shoulders | 0.14 R |
| 14 | Star 5-Spoke | Five broad spokes with elongated through-slots | 0.13 R |
| 15 | Slotted 12 | Solid dished face with twelve peripheral through-slots | 0.16 R |
| 16 | Double 3-Spoke | Three paired spokes separated by long through-slots | 0.12 R |

The additions use the same five materials, dimensional envelope, face-fitting
metadata, five recessed lug wells, raised center cap, and structural thickness
as the original pack. Hole walls and chamfers are geometry, not dark decals.
Every design has its own single-color menu pictogram and compact label.

Shared dimensions: outer/inner lip 1.00/0.91 R, spoke connection 0.92 R,
hub 0.29 R, cap 0.14 R, five 0.038 R lug wells on a 0.21 R circle.
Barrels have 32 radial segments and a single lip bevel.
The five material colors are `#A39BA9`, `#BEB8C2`, `#292631`, `#514B5D`,
and `#746D7E`, using the existing **Matte Facets Ink** toon shader.
The original tire material is untouched.

The rim faces are volumetric meshes: rectangular spokes and Turbine blades
are lofted between full six-vertex cross-sections, not front-face cutouts.
Spokes have 0.14 R structural thickness (Mesh beams: 0.10 R), with actual
edge chamfers. Hubs are 0.10 R thick and have five modeled recessed hexagonal
bolt wells, solid hex nuts, and a raised bevelled cap with cylindrical sides.
The PDF triangle counts are estimates; the extra mechanical geometry is
retained instead of flattening these details to meet those estimates.

## Fitting and equipping

- **Garage > Customize > Wheels**: scroll the single-column list or preview
  with directional controls; click a row or **Apply** to equip.
  **Stock** restores the original rims (the saved Factory option).
- Short labels and single-color rim-design icons match the category buttons;
  no model thumbnails are loaded by the menu. Keyboard/gamepad focus scrolls
  each selected row into view.
- Names appear only on the wheel buttons, not repeated below the box. The
  rounded scroll rail/thumb sit inside the sloped border with a wider drag
  target; thumb length reflects the visible portion of the list.
- Wheels and Body Kit navigation wraps within the active list, including Tab
  and Shift-Tab. Enter/gamepad confirm equips the focused row; Escape/gamepad
  cancel returns to categories. Mouse category and footer buttons still work.
- Saves are independent per car. Driving scenes load the selected rims.
- The four existing alloy meshes define each fit, not a generic wheel diameter.
  Original tires, brake children, pivots, axle transforms, camber, suspension
  and body-kit stance are retained.
- Mounted wheels retain the actual factory tire-contact bead, rolled lip,
  inner barrel geometry, UVs and original shaded material. Only the spoke/hub
  design changes. Factory UV islands belonging to the old spokes are excluded.
- All cars, including Tofu86, use the shared cast-alloy stock rim and its
  measured customization profile. Tofu86's rim children adapt the shared mesh
  to its original tire envelope and local-Y axle; the tire and wheel mounts
  stay unchanged. Its copied showroom hierarchy uses the same mesh/material.
  Spoke attachments sit just behind the outer lip, as in the earlier outward
  iteration, rather than at the recessed factory hub plane. The approved
  concavity and thickness scales remain unchanged; attachment ends meet the
  retained lip opening without moving the tire or the barrel.
- UV2 marks the replaceable design geometry. Generic template barrels are
  omitted on cars; there is no duplicate bright ring over the original lip.
  Fitted mesh instances are cached and released with the car.
- Faces are oriented outwards for both import-axis conventions. Turbine has
  a separate mirrored model for the opposite side.
- Equipping custom rims never overwrites car prefabs or source meshes.

### Tofu86 stock rim

**Tools > Chasing Horizon > Use Shared Stock Rims on Tofu86** explicitly updates
the Tofu86 prefab and its four copied showroom rim children. It uses the exact
stock mesh and material from Red Coupe, also used by the other cars, rather
than generating an approximation. Its import-axis rotation, radius/width
scales, and authored-origin compensation preserve the former rim envelope.
Repeated application does not accumulate transforms. Garage authoring retains
this setup, and wheel-pack rebuilding uses the shared cast-alloy profile.
Original Tofu86 source assets are retained, but no longer used as its default
rim or customization barrel.

## Assets and rebuilding

Models, materials and inspection prefabs:
`Assets/Resources/Garage/DriftWheelPack`.
Pack definition: `Assets/Resources/Garage/DriftWheels.asset`.
Editable standalone OBJ models and their solid-color MTL are exported to
`ArtSource/DriftWheels` (including the opposite-side Turbine). These are actual
vertex/normal/face model files and do not reference image textures.

Use **Tools > Chasing Horizon > Build Drift Wheel Pack** explicitly.
Nothing generates during compilation, editor updates or `OnValidate`.
The six-spoke prototype's normalized bounds and fitting metadata are checked
before the other fifteen designs are generated.
**Tools > Chasing Horizon > Export Drift Wheel OBJ Models** exports the current
pack without regenerating it.

See `Tests/Wheels/README.md` for the disposable-project Unity validation runner.
Angled, side, wireframe and fitted-wheel depth captures are also produced,
so verification is not limited to a front-facing silhouette.
The runner checks all sixteen designs across every current car/body-kit
combination, seventeen menu entries, the new through-openings, independent
new-ID saves, and the Double 3-Spoke on both driving maps.
