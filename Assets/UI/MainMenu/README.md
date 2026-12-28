# Main menu

`Assets/Scenes/Main menu.unity` contains the editable menu and 3D car showcase.

- **Play** opens the Alpine Endless, Touge Downhill and Training Track selection.
- **Garage** shows one car at a time. Drag across the thumbnail, click its
  arrows, or use Left/Right on the keyboard or D-pad to browse. **Use Car**
  equips the preview for Track; **Back** cancels browsing.
- **Customize** previews liveries on the current car. **Apply** saves that car's
  livery for both Garage and Track; **Back** discards the preview. Exhaust, Hood,
  Fenders, and Spoilers show the factory fit until alternate parts are available.
- **Settings** opens Graphics, Camera, Audio, Controls and Others. Confirm or
  Right enters a page. Up/Down switches pages in the sidebar and moves between
  rows in Graphics. Left/Right changes values. Tab / Shift+Tab or RB / LB
  switches categories directly. Escape / B returns to the sidebar, then exits.
  On Controls, Up/Down scrolls. Camera and Others are intentionally empty.
  In the player a mode or resolution change needs confirmation within 15
  seconds of the switch. Escape / B cancels it. The editor Game view owns
  its window, so the editor shows a labelled preview stored separately.
- **Quit** exits the player (or stops Play Mode in the editor).
- Mouse/touch, keyboard navigation and gamepad navigation use the Input System.
- Escape / gamepad B returns from Garage or Settings.
- In a drive, **Esc / Start** opens Pause directly on Graphics. The pause
  screen shares display, rendering, SFX, and controls with Settings. Camera
  switches between chase and cockpit where supported. On Touge Downhill,
  Weather controls Rain and Night independently; transitions continue when
  driving resumes. Start / Esc resumes from any page. B backs out of a row,
  then resumes. Point at the PAUSE tag and click Resume with the mouse.
  Restart resets the run or reloads a free-drive course. Exit to Main Menu
  uses the normal loading screen.

The main layout uses a 1672 × 941 design frame. `Sakura Parking Lot` is an
editable 3D set. The asphalt, stripes, wheel stops, walls, street furniture,
houses, torii and trees can be inspected in the Scene view. The straight rear
wall, six equal bays, through lane and sidewalk share the parking frame. The
second bay is centered on the car. The vending area sits beyond the first bay.
The perspective camera uses a 55° vertical field of view at 16:9. The lot uses
the cars' cel-lighting bands, distance-faded ink and the Countryside asphalt
colour and normal maps. `ParkingMesh` stores surface types in vertex alpha and
panel corners in UV0 for the lot shader. `Highlands` contains the painted
ridge layers and valley; `Parking sky` uses the texture-free Alpine Sky shader.
Settings uses the shared Exo 2 ExtraBold Italic SDF face, procedural cards and
the transparent icon sheet exported from `ArtSource/SettingsIcons.svg` at
2048 × 512. `Resources/SettingsScreen.prefab` is mounted on the existing
overlay once. Its `SettingsScreen` component lays out the live controls.

## Rendering preferences

`MenuSettings.Graphics.cs` clones the current URP asset before scene load.
`MenuRenderBudget` still caps only the showcase's shadows. The scene camera
gets a local volume for bloom and SSAO quality; the authored volume profiles
and the car and tire ink passes stay intact. The Windows presets are:

| Preset | Render scale | Sun shadow map / cascades / metres | Mip limit | Emission | AA | Post |
| --- | --- | --- | --- | --- | --- | --- |
| Low | 70% | 512 / 1 / 24 | 2 | 32% | Off | Off |
| Medium | 85% | 1024 / 2 / 45 | 1 | 58% | FXAA | On |
| High | 100% | 2048 / 3 / 75 | 0 | 85% | TAA | On |
| Ultra (original PC default) | 150% | 4096 / 4 / 100 | 0, forced anisotropy | 100% | MSAA 4x + High SMAA | On |

**Render Scale** sets the 3D camera resolution from 50% to 200% on each
axis, independently of the display mode and native-resolution overlay.
100% renders one pixel per output pixel; 150% renders 2.25 times as many.
Changing presets restores their scale. The PC default is uncapped with
V-Sync off. The selector filters AA by device support. Post-based AA requires Post
Processing. A dimmed Frame Limit is remembered for when V-Sync is off.
Custom denotes a change from the last preset. The game currently routes
effects through the listener, shared with the existing pause-menu slider.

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
hill billboards, open valley, distant woodland, menu atmosphere and camera far clip. It preserves
the rest of the scene, including removed scenery. The lot's `AlpineAtmosphere`
component controls valley haze and depth-aware distant blur; `Clear Distance`
and `Far Blur Start` keep the showcase sharp. Distant blur defaults to off on
driving tracks. The three cylindrical hill billboards surround the lot so the
garage's rear-engine camera is also covered. `PaintedHills` in `SakuraHills.cs`
places `Woodland spurs`, `Terraced forest` and `Cedar heights` at 105, 315
and 720 metres. Their transparent panoramas in `Annapurna/` each span 120°
and tile horizontally. The ink is painted into the canopy edges. The materials
use the mountain shader's haze and cloud lighting and draw back to front
after the valley mist. `Open valley` and `Valley woodland` form the valley floor.
The former `Coppice` wall is disabled, with its objects and mesh IDs retained.
The menu camera's far clip is 2,400 m.

For the parking area, adjust **Local Fog Density**, **Shaft Strength** and
**Shaft Color** on `Sakura Parking Lot → Alpine Atmosphere`. Each **Sun Openings**
entry specifies ground X, ground Z, radius in metres and brightness. **Shaft Slope**
aims the backlight through the maple independently of the car's key light;
zero follows the directional light. Local fog is composited after the painted
hills. Set its density to zero to skip this pass. `Countryside/Lighting/Canopy light.png`
controls the dappled sun across the parking bays and painted markings.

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
