# Underglow

Garage > Customize > Underglow: Off plus Ice White, Cyan, Electric Blue,
Ultraviolet, Hot Pink, Red, Orange, Gold and Neon Green.
Arrow/focus movement previews; clicking a swatch or Apply saves per car.
Leaving Customize discards unsaved previews. Saved colors load in all three driving modes.

The additive URP glow uses broad, smooth light diffusion with a fully feathered
boundary, no narrow HDR cores or dithering, and luminance-balanced colors so
white/cyan/gold/green do not overpower the other options.
The broader illuminated shoulder boosts visible daylight spill without a harsh center.
It composites onto the ground before the car's screen-space ink pass, preserving
black body/tire outlines instead of painting a colored rim over them.
The surface sits only 2 mm above the road without a camera-facing depth bias,
so it does not cut colored stripes through the tires' contact patches.
A reusable ground-conforming mesh follows road slopes, ignores the car's
own colliders and triggers, fades when airborne, and switches off when inverted.
Off allocates nothing on stock cars and disables rendering/updates on equipped cars.
No handling, colliders, source prefabs, scenes or road materials are modified.

## Validation

`uv run --no-project --offline python Tests/Underglow/check_falloff.py` checks
all nine colors for bounded peak energy, monotonic diffusion and a zero-value,
zero-slope mesh boundary without procedural grain.

Run `RunValidation.ps1` to prepare and test a silent disposable project and
copy the result/screenshots here. Alternatively run `PrepareValidation.ps1`, then:

```
Unity.exe -batchmode -noaudio -projectPath "<copy>" -executeMethod UnityUnderglowValidation.Run -job-worker-count 2 -logFile "<copy>/Validation.log"
```

Do not add `-quit`; the runner exits itself. Checks eleven cars/nine colors,
shader support, surface fit, Off, reuse, saves, garage input/preview/apply/cancel,
and loading in Track, Alpine Endless and Touge Downhill. Writes
`UnderglowValidation.result` and Off/White/Cyan/Pink/Gold/Green preview PNGs.
Off-versus-color pixel checks verify that black car/tire ink stays black while
the surrounding ground visibly receives the colored light.
