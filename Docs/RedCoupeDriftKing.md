# Red Coupe — Drift King

Select **Garage → Red Coupe → Customize → Body Kit → DRIFT KING**.
Click the card to equip it, or preview with the arrow keys/controller and
choose **Apply**. Back cancels a preview. Factory (0), Riveted Widebody (1)
and Drift King (2) are separate choices under the existing per-car save key.

The supplied `Low Red Drift King Widebody Concept.png` guides the three
recessed front intakes, horizontal grille, fenced graphite splitter, broad
painted flares, recessed side louvers, stepped rocker extensions, twin hood
vents and body-colored GT wing. The rear is out of view in the reference;
the new chamfered rear bumper fits around the existing coupe diffuser
and quad outlets. Original wheel art, materials and scale are retained. The visual
wheel centers are spaced outward to fit the wider arches. Wheel design
selection remains independent of the kit.

The baked assembly, inspection car and renders are in
`Assets/3D Models/Cars/Red Coupe Drift King/Reference Kit/`. The garage
definition is `Assets/Resources/Garage/RedCoupeDriftKing.asset`, with a
matching opening hood in `Assets/Resources/Garage/Engines/RedCoupe-2.asset`.

## Unity 6000.7.0f1

- Rebuild: **Tools → Chasing Horizon → Red Coupe Drift King → Generate and Connect Kit**.
- Art checks: **Validate Saved Kit** in the same menu.
- Garage and course checks: in a disposable project copy, create an empty
  `RedCoupeValidation.disposable` file in the project root and run Unity with
  `-batchmode -noaudio -executeMethod RedCoupeBodyKitValidation.Run`
  (the validator exits itself). The test uses a separate preferences namespace.
- Reports: `Library/RedCoupeDriftKingArtValidation.result` and
  `Library/RedCoupeBodyKitValidation.result`. The garage capture is
  `Library/RedCoupeDriftKingMenu.png`.
