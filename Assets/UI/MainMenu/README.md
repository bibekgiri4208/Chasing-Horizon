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
houses, torii and trees can be inspected in the Scene view. The straight rear
wall, six equal bays, through lane and sidewalk share the parking frame. The
second bay is centered on the car. The vending area sits beyond the first bay.
The perspective camera uses a 55° vertical field of view at 16:9. The lot uses
the cars' cel-lighting bands, distance-faded ink and the Countryside asphalt
colour and normal maps. `ParkingMesh` stores surface types in vertex alpha and
panel corners in UV0 for the lot shader. `Highlands` contains the Mount Fuji,
ridge and cloud meshes; `Parking sky` uses the texture-free Alpine Sky shader.
Cards and icons are vector UI meshes; text uses the bundled OFL-licensed Barlow
Condensed Bold Italic font (see `Fonts/OFL.txt`).

The scene's car is a visual-only prefab instance. The playable car prefab and Track
scene are not modified by the menu builder.

The main-menu camera's **Menu Drifting Leaves** component uses `Assets/Images/leaf.png`.
Adjust **Leaf Count** on that camera to change how busy the breeze looks.
On **Main Menu Controller**, set **Showcase Sway** to zero for a static camera.

## Authoring

**Tools → Chasing Horizon → Build Sakura Parking Lot** updates the generated
hierarchy, mesh sub-assets in `Sakura Parking Lot.asset` and menu camera framing.
It resets authored prop transforms. Edit `SakuraParkingLot.cs`, `SakuraVillage.cs`,
`SakuraStreetProps.cs`, `SakuraLandscape.cs` or `SakuraHills.cs` to keep changes across rebuilds.

**Tools → Chasing Horizon → Refresh Menu Hills and Atmosphere** updates only the
terrain layers, open valley, distant woodland, menu atmosphere and camera far clip. It preserves
the rest of the scene, including removed scenery. The lot's `AlpineAtmosphere`
component controls valley haze and depth-aware distant blur; `Clear Distance`
and `Far Blur Start` keep the showcase sharp. Distant blur defaults to off on
driving tracks. Distant hills use open terrain strips without hidden rear
slopes or undersides. Coverage around the lot supports the garage's rear-engine
camera as well as the main-menu framing.
The backdrop uses overlapping, asymmetric mountain regions with continuous
multi-scale terrain relief, above lower wooded foothills. It does not connect
a row of cone-shaped peaks or repeat a circular wave profile. Edit the region
placements and relief in `SakuraHills.cs` to change the silhouette.
`Foothills - near` begins over 100 m from the lot, the middle terrain begins
at 300 m, and the main mountain crests sit roughly 1–1.5 km away. `Open valley`
connects these planes; `Valley woodland` provides small, metre-sized tree groups
as scale cues; a small receding farm lane runs through the open ground.
The former `Coppice` wall is disabled, with its objects and mesh IDs retained.
Menu-local haze and softening use these real distances rather than blurring
every background plane equally. The menu camera's far clip is 2,400 m.
Landscape vertex alpha `160` (`176` for distant canopies) selects continuous slope lighting and subtle
world-space surface variation in `SakuraParking.shader`; props retain their
existing cel lighting. This avoids rendering whole mountain faces as flat bands.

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
