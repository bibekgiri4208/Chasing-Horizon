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

The main layout uses a 1672 × 941 design frame. `Sakura Parking Lot` is an
editable 3D set. The asphalt, stripes, wheel stops, walls, street furniture,
houses, torii and trees can be inspected in the Scene view. The rear wall follows
the parking bays and the vending wall returns at 90°. Parking bays use the
showcase center and heading. The foreground uses vertex colours and real shadows.
Only the sky, Mount Fuji and distant hills use the `Fuji horizon.jpg` panorama.
Cards and icons are vector UI meshes; text uses the bundled OFL-licensed Barlow
Condensed Bold Italic font (see `Fonts/OFL.txt`).

The scene's car is a visual-only prefab instance. The playable car prefab and Track
scene are not modified by the menu builder.

The main-menu camera's **Menu Drifting Leaves** component uses `Assets/Images/leaf.png`.
Adjust **Leaf Count** on that camera to change how busy the breeze looks.
On **Main Menu Controller**, set **Showcase Sway** to zero for a static camera.

## Authoring

**Tools → Chasing Horizon → Build Sakura Parking Lot** rebuilds the generated
hierarchy and mesh sub-assets in `Sakura Parking Lot.asset`. It replaces manual
edits under that root. Edit `SakuraParkingLot.cs`, `SakuraVillage.cs`,
`SakuraStreetProps.cs` or `SakuraLandscape.cs` to keep changes across rebuilds.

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
