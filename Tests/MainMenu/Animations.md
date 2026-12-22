# Main menu animation

`MainMenuController.Start` installs presentation-only animation on the six menu
panels. Existing scenes pick it up automatically; no menu rebuild or tween
package is required. Fonts, card design and navigation actions stay unchanged.

- Panels slide 28 reference pixels into place over 0.32 seconds and fade in.
- Main navigation rows cascade 0.045 seconds apart; other controls use shorter
  sibling-based delays, capped at 0.12 seconds.
- Controls fade/slide in, respond subtly to pointer hover and focus, compress
  on mouse-down, and rebound after clicks or keyboard/controller submission.
- Slider handles, toggle boxes and color swatches get feedback without moving
  their control layouts or changing slider values.
- Garage captions, category/option descriptions, engine feedback and the volume
  readout softly reveal when their text changes.
- All timing is unscaled. Panel/input state switches immediately. Disabling or
  interrupting an animation restores authored positions, scale and opacity.
- Locked customization/engine alpha and interaction are separate from animated
  parent/control opacity. Runtime-created lists receive the same animation.
- Play/game modes, Garage and Upgrade use the same red-face/white-content
  hover treatment as Customize, without the white focus outline. Game modes
  share a single highlight across mouse, keyboard and gamepad; no mode is
  permanently marked red. Garage/Upgrade hover does not change preview actions.

The new interaction treatment is enabled by `ConfigureEntrance` only in the
main-menu panels; other users of the shared button component retain their
existing behavior.

## Validate

Copy `UnityMenuAnimationValidation.cs` into `Assets/Editor` of a silent disposable
project with current menu assets/scripts. Run Unity with:

`-batchmode -noaudio -executeMethod UnityMenuAnimationValidation.Run`

Do not pass `-quit`. The runner exits itself, producing `MenuAnimation.result`
and `menu-animation-settled.png`. It checks all panels, runtime options, press
feedback, zero-time-scale animation, locked groups, rapid interruptions,
transform restoration, typography and navigation.

`UnityMenuButtonDesignValidation.Run` also remains the visual/design regression
test for the silver/red button faces and single-row highlight.
