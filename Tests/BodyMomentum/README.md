# Subtle body momentum

The existing render-only body spring now retains 35% of the sustained pitch
load: a little nose lift under acceleration, nose dip under braking, and
outward lean during a drift. Constant-speed drift cornering is not mistaken
for sustained braking. All movement follows measured acceleration, not an
animation triggered just by pressing a pedal.

Pitch is capped at 1.2°, roll at 0.8°, and their combined visual travel with
heave at 20 mm. The shared travel cap can reduce the angles further. Motion
settles smoothly to neutral, fades out in the air, freezes when paused, and
clears on reset/disable. The coupe's separate inset lamp mesh follows its body.
Body-kit children inherit the same motion. Handling, chassis colliders,
wheel suspension and the equipped camber tune are unchanged.

`./Tests/BodyMomentum/RunValidation.ps1` prepares a silent disposable Unity
project and tests all eleven cars and every body kit at 30/60/144 fps.
Checks cover sustained acceleration/braking, drift direction changes,
combined limits, recovery, airborne/pause/reset/disable behaviour, lamps,
and unchanged wheel/chassis/handling data. The existing physical suspension
regressions run afterward.

These checks do not establish subjective visual quality or guarantee fender
clearance. In-game, accelerate, brake and link left/right slides on Track,
then repeat on Alpine/Desert. Look for gentle weight transfer, no excessive
rocking, attached lamps/body-kit pieces and unchanged road contact.
