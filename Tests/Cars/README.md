# Wrangler, Porsche 911 and Dodge Viper

Playable prefabs live in `Assets/Prefab/Cars`. They use the existing default
tire/rim meshes, fitted to each model's wheel arches, with the shared arcade
controller, suspension, engine audio and driving effects.
The Wrangler's integrated rear spare is also replaced with the shared stock wheel.
All three original FBX assets use import **Scale Factor 0.6**. Prefabs are built
directly at that imported size, with no length normalization or second 0.6
reduction. Approximate lengths are 2.576 (Wrangler), 2.580 (Porsche 911) and
2.679 (Dodge Viper) Unity units; prefab root scale remains 1.

The cars are selectable in the garage and spawn on Track and Alpine Endless.
Saved car, paint and rim choices use independent stable IDs. Existing car IDs
are unchanged. No aftermarket body kits are supplied for these three cars.

Rebuild explicitly with **Tools > Chasing Horizon > Author Wrangler Porsche and Viper**.
This sets only these three FBX import scales to 0.6 and updates their prefabs,
garage previews and map spawns.

## Validation

Use a disposable Unity project copy, not the working editor. Copy
`UnityNewCarsValidation.cs` into that copy's `Assets/Editor`, then run:

```text
Unity.exe -batchmode -noaudio -projectPath "<copy>" -executeMethod UnityNewCarsValidation.Run -logFile "<log>"
```

Do not add `-quit`: the runner exits after checking prefab bindings, shared stock
wheel meshes, all rim designs, paint, saved selection, garage navigation, and
actual W-key acceleration, suspension, chase camera and Alpine streaming on
both maps. PlayerPrefs use a separate test company namespace.
The test editor and audio listener are explicitly muted; always pass `-noaudio`.
