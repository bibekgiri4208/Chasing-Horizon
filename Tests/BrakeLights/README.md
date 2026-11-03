# Unity brake lights and fades

Both car prefabs contain an editable fixture under:

```text
Car body / Brake Lights / Left Brake Light
                        / Right Brake Light
```

These are ordinary Unity **Light** components, not objects created only during
Play Mode. Each is a real-time spotlight with soft shadows and URP light data.
Their range, cone, color and peak intensity can be edited in the Unity Light
Inspector. A small Unity **Lens Flare (SRP)** supplies the visible source glow,
with depth occlusion and light-shape attenuation. Lens emission is restrained at
1.8; the whole-scene bloom boost has been removed.

`CarBrakeLights` fades each authored light's peak intensity, the source glow and
the lens emission together. The default envelope is **0.14 seconds on** and
**0.28 seconds off**, with smooth endpoints. Reapplying the brake during release
continues from the current brightness. Reset/disable clears the effect immediately.

## Play-test

Test Tofu86 and Drift car red separately in `Assets/Scenes/Track.unity`:

- Braking out of forward or reverse travel activates both lights; powered reverse
  and coasting do not. The stationary handbrake also activates them.
- Watch both the lamp and red illumination on the road while pressing/releasing:
  neither should snap on or off. Check short pedal taps and rapid reapplication.
- Inspect from the rear, side and front, with and without a barrier between the
  lamp and camera. The source glow should respect occlusion and lamp direction.
- Body pitch/lean must not detach the fixture from its original housings. Paint,
  number plate, reverse-light sections and indicators must not become emissive.
- Disable Bloom for a check: the Unity Lights must STILL illuminate nearby lit
  surfaces, and the SRP source-glow components must still render. Do not compensate
  for missing actual lighting by increasing global bloom.

## Batch integration checks

`UnityBrakeLightChecks.cs` is outside Assets intentionally. Copy it to an
**isolated validation project's** `Assets/Editor` folder along with the game's
assets/packages/settings, then run Unity in batch mode with:

```text
-batchmode -force-d3d11 -projectPath <validation-project>
-executeMethod UnityBrakeLightChecks.Run -logFile <checks.log>
```

The batch-only harness exits that validation editor after completion. It checks
authored Light references, real-time/shadow settings, 30/60/144-FPS fade timing,
matching light/flare intensity, reverse/handbrake/reset, native SRP flare rendering,
and actual road-pixel illumination with bloom, lens emission and flares disabled.
Captures are saved in the validation project's `UnityBrakeLightRenders` folder.
Tests use Linear color, an ARGBHalf target and `RenderPipeline.StandardRequest`
so volume updates and HDR follow the normal game-rendering path.

The fitted lens meshes come from the models' original red rear faces. After model
changes, rebuild them via **Tools > Chasing Horizon > Rebuild Brake Lens Meshes**,
then **Rebuild Unity Brake Light Fixtures** to refit the authored fixture positions.
The runtime controller uses per-instance emission blocks and never changes body
materials or requires runtime FBX Read/Write access.
