# Syclone and Peugeot

Both prefabs are playable and registered in the eight-car Garage, Track and
Alpine Endless. Existing selection IDs are unchanged. Factory paint is green
for Syclone and teal-blue for Peugeot; all eight Garage paint choices work.
The original imported meshes/textures are retained. New authored assets supply
the toon palette, split cabin glass, brake lenses and baked panel lines.
These two cars have factory bodywork only (no widebody kit).

## Repeatable authoring

`Tools > Chasing Horizon > Author Syclone and Peugeot` updates only these two
prefabs, their Garage showcases and scene selection references. It reuses
existing registered/prefab spawns rather than making duplicates.

## Validation

Prepare an isolated copy (never run batch Unity on the open working project):

1. Run `Tests/Alpine/PrepareValidation.ps1 -Destination <new-path>
   -IncludeMainMenu -IncludeTrackScene -IncludeAlpineScene`.
2. Copy `Assets/Editor`, `Assets/TextMesh Pro`, both new source car folders,
   with metadata into the copy.
3. Copy `Tests/CarLook/SyclonePeugeotValidation.cs` to its `Assets/Editor`.
4. Run Unity with `-batchmode -force-d3d11 -noaudio -projectPath <copy>
   -executeMethod SyclonePeugeotValidation.AuthorAndRun -job-worker-count 2
   -logFile <copy>/new-cars.log` (no `-quit`).

`NewCarValidation/Result.txt` reports scene selection, prefab bindings, toon
materials, glass, panel ink, paint, lamps, four-wheel ground contact, acceleration,
steering, braking and reset. Front/rear images are saved alongside it.
`MainMenuValidation.RunGarage` additionally exercises the eight-car carousel,
paint customization and Play-to-Alpine flow in Play Mode without requiring the
optional shrine/temple decorations. The full `MainMenuValidation.Run` still
checks those decorations and may fail if they have been intentionally removed.
Copy `Tests/CarLook/NewCarPlayValidation.cs` to the isolated editor folder and run
`NewCarPlayValidation.Run` (no `-quit`) to check both cars' actual scene activation,
chase-camera/Alpine-streaming ownership, ground contact and keyboard acceleration
in both Track and Alpine. Results are saved in `NewCarValidation/PlayResult.txt`.

Verified results are checked in as `SyclonePeugeotResult.txt`,
`SyclonePeugeotPlayResult.txt`, `EightCarGarageResult.txt` and
`EightCarLookResult.txt`. The targeted checks all pass, including the eight-car
desktop/mobile rendering regression at 65% render scale.
