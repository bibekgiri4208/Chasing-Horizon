# BMW M3 Drag Spec checks

Reference: `BMW M3 Drag Spec Kit.png`, supplied with the request.

Art lives in `Assets/3D Models/Cars/BMW M3 Drag Spec/Reference Kit`.
Inspect FrontQuarter, RearQuarter, Front, Rear, Side and Top; use RearLowLeft
and RearLowRight to check the centered exhausts, lower bumper and fender returns.

Visual targets:

- Smooth angular, painted overfenders; no rivets.
- Three large front ducts, small white upper strips, swept canards and splitter.
- Broad low central scoop, with four hood louvers on either side.
- Recessed skirts with diagonal supports.
- Stepped rear valance, red center reflector, centered hollow twin exhausts.
- Louvers on the rear glass only, not on the side glass or roof.
- Low raised ducktail; no swan-neck or tall GT supports.
- Original M3 grille, lamp artwork, multispoke rims and wheel diameter.
- No vent-edge shimmer at shallow front/side viewing angles; inspect the three
  `HoodGlancing*` close-ups.
- Uniform original windshield glazing down to the cowl, with no pale hood/glass
  fragment along its bottom edge; inspect `WindshieldEdge`.

`BmwM3DragSpecArtResult.txt` records mesh and fit checks plus repeated
Factory/Widebody/Drag transitions, fixed trim, eight paints, original lamps,
original wheel artwork, factory restoration and unchanged physics/collision.
`BmwM3DragSpecSurfaceRepairResult.txt` records the hood/windshield repair checks.
`BmwM3DragSpecResult.txt` records the clean-cache Garage and course integration pass.

For the full scene/UI suite use `BmwM3DragSpecValidation.Run` in a disposable
project with the required marker. See `Docs/BmwM3DragSpec.md`.
