# Annapurna menu billboard

The only scene addition is `Machapuchare - Annapurna mountain billboard`
in `Assets/Scenes/Main menu.unity`: one fixed, distant quad, behind the
existing hills. It does not move with the camera, cast shadows, write
depth, alter scene lights, or replace any scenery.

The transparent skyline is extracted from the user-provided
`Low-poly Annapurna skyline over Pokhara.png` reference. Its original
mountain detail is retained at 1131 × 220 pixels rather than claiming
additional detail from an upscale. The sky, UI and foreground are
excluded; utility cables/pole are locally repaired and the hidden lower
skirt is feathered. The material uses uncompressed sRGB, trilinear
filtering, mipmaps, and clamp wrapping.

Rebuild the texture with:

```powershell
uv run --with pillow --with numpy --with opencv-python python ArtSource/BuildAnnapurnaBillboard.py "C:\path\to\Low-poly Annapurna skyline over Pokhara.png"
```

Image generation was unavailable, so the supplied artwork is the source;
this is not newly generated or geographically verified panorama art.

## Lighting and atmosphere

The mountain material now separates warm painted snow lights from cool
shadow facets, with broad drifting cloud light. Its four-stratum,
height-integrated mist and aerial haze render on the transparent card
itself, since the scene's opaque volumetric pass cannot fog that card.
The mountain remains a billboard, not dynamically relit 3D geometry.

The existing 3D hills use opt-in `_LandscapeDepth` form lighting, matching
world-anchored cloud drift, and the menu's taller, patchier volumetric
valley mist. The foreground clear distance keeps the car/menu crisp.
`SakuraHills.ConfigureMenuAtmosphere` preserves this profile on rebuild.
No mesh, camera, sun transform, sky or UI layout changes are required.

Use the material's lighting/air sliders for art direction. Both landscape
shaders accept a hidden `_WeatherTime` override for deterministic previews;
the default `-1` uses live time, without moving the painted texture UVs.

## Drifting cloud particles

`Drifting mountain and valley mist` adds 30 prewarmed, soft cloud particles
at three real depth layers between 360 and 1880 metres. Their positions
are anchored to the authored landscape frame, not to the swaying camera.
They drift sideways, lift gently, and erode into wisps with slow procedural
noise. One sorted dynamic mesh renders all particles; no texture sheet,
per-particle GameObjects, physics, or extra lights are needed.

The dedicated mist shader renders after the mountain card, uses premultiplied
alpha, does not write depth or cast shadows, and fades intersections against
the atmosphere feature's complete opaque depth. Nearby trees, roofs, the
car and UI naturally remain in front. The peak area has no cloud emitters.
The effect is entirely additive to the existing fog/lighting profile.

The menu's underlying volumetric mist now uses the existing lightweight
six-sample integration at one-third resolution, rather than 24 samples at
half resolution. The mountain material enables `_MOUNTAIN_MIST_LOW` for
four strata instead of eight. All 30 visible drifting cloud particles,
their motion, opacity and soft intersections are unchanged.
