# Porsche 911 and Dodge Viper

Playable prefabs live in `Assets/Prefab/Cars`. They use the existing default
tire/rim meshes, fitted to each model's wheel arches, with the shared arcade
controller, suspension, engine audio and driving effects.
Both original FBX assets use import **Scale Factor 0.6**. Prefabs are built
directly at that imported size, with no length normalization or second 0.6
reduction. Approximate lengths are 2.580 (Porsche 911) and
2.679 (Dodge Viper) Unity units; prefab root scale remains 1.

The cars are selectable in the garage and spawn on Track and Alpine Endless.
Saved car, paint and rim choices use independent stable IDs. Existing car IDs
are unchanged. Their aftermarket body kits have separate authoring tools.

Rebuild explicitly with **Tools > Chasing Horizon > Author Porsche and Viper**.
This sets only these two FBX import scales to 0.6 and updates their prefabs,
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

For the complete ten-car roster, copy `UnityCarRosterValidation.cs` into the
disposable project's `Assets/Editor` and run `UnityCarRosterValidation.Run`
without `-quit`. It checks stable serialized IDs, saved-selection fallback,
all three garage-enabled driving maps, engine-bay definitions, map options,
and garage order/wraparound in Play Mode.
