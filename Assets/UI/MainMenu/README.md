# Main menu

`Assets/Scenes/Main menu.unity` contains the editable menu and 3D car showcase.

- **Play** opens the Alpine Endless, Touge Downhill and Training Track selection.
- **Garage** shows one car at a time. Drag across the thumbnail, click its
  arrows, or use Left/Right on the keyboard or D-pad to browse. **Use Car**
  equips the preview for Track; **Back** cancels browsing.
- **Customize** previews liveries on the current car. **Apply** saves that car's
  livery for both Garage and Track; **Back** discards the preview. Exhaust, Hood,
  Fenders, and Spoilers show the factory fit until alternate parts are available.
- **Settings** provides master volume and desktop fullscreen controls.
- **Quit** exits the player (or stops Play Mode in the editor).
- Mouse/touch, keyboard navigation and gamepad navigation use the Input System.
- Escape / gamepad B returns from Garage or Settings.
- On Track, **Esc / Start** opens the pause menu. **Resume** continues driving,
  **Options** shares the main menu's volume and fullscreen preferences, and
  **Exit to Main Menu** leaves the current drive.

The main layout uses a 1672 × 941 design frame. `Sakura Parking.png` contains the
empty parking lot, including extra scenery around the 1678 × 937 reference crop.
The painting is projected onto a floor and wall so the live showcase can cast
shadows on the asphalt. The camera and canvas reveal more of the surroundings
on wider or taller screens without shifting the car out of its bay.
Cards and icons are vector UI meshes; text uses the bundled OFL-licensed Barlow
Condensed Bold Italic font (see `Fonts/OFL.txt`).

The scene's car is a visual-only prefab instance. The playable car prefab and Track
scene are not modified by the menu builder.

The main-menu camera's **Menu Drifting Leaves** component uses `Assets/Images/leaf.png`.
Adjust **Leaf Count** on that camera to change how busy the breeze looks.
On **Main Menu Controller**, set **Showcase Sway** to zero for a static camera.

## Authoring

**Tools → Chasing Horizon → Build Sakura Parking Lot** reprojects the artwork
after changes to the showcase framing. The mesh stores three-component projective
UVs; keep the painting's 2400 × 1364 dimensions and disable NPOT resizing.

Use **Tools → Chasing Horizon → Build Main Menu** to rebuild the generated UI,
showcase framing and scene-only lighting. Save any scene edits first. This command
replaces `Main Menu UI` and resets the menu camera/ground/light setup, so it is not
necessary for ordinary UI editing.

**Refresh Garage UI** updates only the Garage panel without rebuilding the showcase.

**Capture Main Menu Preview** renders a 1672 × 941 PNG to
`%TEMP%/opencode/chasing-horizon-main-menu.png`.

For an isolated background Play Mode smoke test:

```text
Unity.exe -batchmode -projectPath <isolated-project> -executeMethod MainMenuValidation.Run -logFile <log-path>
```

The test exits when finished. Do not supply `-quit` for the Play Mode test.
