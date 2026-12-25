# Body momentum and wheel clearance

The render-only body spring retains half the sustained pitch load. The shell
leans and shifts outward in a corner and settles on release. All movement
follows measured acceleration. A constant-speed drift does not cause a
sustained nose dive.

Pitch is capped at 1.6°, roll at 2.5°, and sway at 7 mm. The controller limits
combined tilt and heave to 32 mm at the tire envelope. Front/rear clearance
allowances vary by car. As the wheels compress, the shell compensates with
up to 16 mm of lift and reduced tilt when needed. Motion
settles smoothly to neutral, fades out in the air, freezes when paused, and
clears on reset/disable. The coupe's separate inset lamp mesh follows its body.
Body-kit children inherit the same motion. Handling, chassis colliders,
wheel suspension and the equipped camber tune are unchanged.

`./Tests/BodyMomentum/RunValidation.ps1` prepares a silent disposable Unity
project and tests all eleven cars and every body kit at 30/60/144 fps.
Checks cover sustained acceleration/braking, drift direction changes,
combined limits, recovery, airborne/pause/reset/disable behaviour, lamps,
and unchanged wheel/chassis/handling data. The bump checks sample both tire
shoulders at steering lock on default and drift tunes, loading each corner
from rest through full compression. The existing physical suspension
regressions run afterward.

These checks do not establish subjective visual quality or guarantee fender
clearance. In-game, accelerate, brake and link left/right slides on Track,
then repeat on Alpine/Touge. Look for gentle weight transfer, no excessive
rocking, attached lamps/body-kit pieces and unchanged road contact.
