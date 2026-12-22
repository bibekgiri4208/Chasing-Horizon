"""Numerical regression checks for the shader's feather and color energy."""
import math
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SHADER = (ROOT / "Assets/Resources/Garage/Underglow.shader").read_text()
PALETTE = (ROOT / "Assets/Scripts/UI/GarageUnderglow.cs").read_text()
VISUAL = (ROOT / "Assets/Scripts/CarUnderglow.cs").read_text()
assert '"Queue"="AlphaTest+49"' in SHADER, "Ground glow must composite before car ink, not tint it afterward."
assert not re.search(r"^\s*Offset\s", SHADER, re.MULTILINE), "No depth bias that pulls glow through tires."
lift = re.search(r"position = hit.point \+ hit.normal \* ([\d.]+)f", VISUAL)
assert lift and 0 < float(lift.group(1)) <= .003, "Keep the pool within 3 mm of the road."
assert "pool.receiveShadows = true" in VISUAL, "The ground pool must receive shadows."
assert "_MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN" in SHADER
assert "MainLightRealtimeShadow(shadowCoord)" in SHADER
assert "GetMainLightShadowFade(i.positionWS)" in SHADER
assert "energy *= lerp(.12h, 1.h, shadow) * ao.indirectAmbientOcclusion" in SHADER, (
    "Preserve cast/contact shadows instead of adding full emission over them."
)


def values(pattern):
    match = re.search(pattern, SHADER)
    assert match, f"Shader changed; update the matching falloff check: {pattern}"
    return tuple(float(value) for value in match.groups())


INNER, = values(r"inner = exp2\(-radiusSquared \* ([\d.]+)\)")
HALO, = values(r"halo = exp2\(-radiusSquared \* ([\d.]+)\)")
INNER_WEIGHT, HALO_WEIGHT = values(r"energy = \(inner \* ([\d.]+) \+ halo \* ([\d.]+)\)")
FEATHER_START, FEATHER_END = values(r"feather = 1 - smoothstep\(([\d.]+), ([\d.]+), abs\(uv\)\)")
LOW, HIGH, LUMA_START, LUMA_END = values(
    r"balance = lerp\(([\d.]+), ([\d.]+), smoothstep\(([\d.]+), ([\d.]+), luminance\)\)"
)
EXTENT_X, EXTENT_Z = values(r"metres = uv \* float2\(([\d.]+), ([\d.]+)\)")


def smoothstep(start, end, value):
    t = max(0.0, min(1.0, (value - start) / (end - start)))
    return t * t * (3 - 2 * t)


def energy(x, z):
    radius_squared = (x * EXTENT_X) ** 2 + (z * EXTENT_Z) ** 2
    diffusion = 2 ** (-radius_squared * INNER) * INNER_WEIGHT
    diffusion += 2 ** (-radius_squared * HALO) * HALO_WEIGHT
    return diffusion * (1 - smoothstep(FEATHER_START, FEATHER_END, abs(x))) * (
        1 - smoothstep(FEATHER_START, FEATHER_END, abs(z))
    )


colors = [tuple(int(c) / 255 for c in match) for match in re.findall(
    r"new\((\d+), (\d+), (\d+), 255\)", PALETTE
)]
assert len(colors) == 10
for rgb in colors[1:]:
    luma = sum(c * weight for c, weight in zip(rgb, (.2126, .7152, .0722)))
    balance = LOW + (HIGH - LOW) * smoothstep(LUMA_START, LUMA_END, luma)
    assert max(rgb) * energy(0, 0) * balance < 1, "No HDR core spikes."
    for angle in range(0, 91, 5):
        dx, dz = math.cos(math.radians(angle)), math.sin(math.radians(angle))
        samples = [energy(dx * i / 1000, dz * i / 1000) for i in range(1501)]
        assert all(b <= a + 1e-12 for a, b in zip(samples, samples[1:])), "No solid rail/ring."

for edge in (-1, 1):
    for step in range(-100, 101):
        t = step / 100
        assert energy(edge, t) == energy(t, edge) == 0, "All boundaries fully transparent."
        assert energy(edge * .999, t) < energy(0, 0) * 2e-6 and energy(t, edge * .999) < energy(0, 0) * 2e-6
assert max(energy(.95, 0), energy(0, .95)) < energy(0, 0) * .005, "Tail fades before the mesh edge."
# The visible shoulder should be stronger, not just the center hidden by the car.
shoulder_x = 1 / EXTENT_X
previous_shoulder = (2 ** -1.7 * .60 + 2 ** -.85 * .32) * (
    1 - smoothstep(FEATHER_START, FEATHER_END, shoulder_x)
)
assert energy(shoulder_x, 0) >= previous_shoulder * 1.4, "Daylight spill is visibly stronger."
assert energy(0, 0) <= .96, "Visibility boost must not reintroduce a blown-out center."
assert "noise(" not in SHADER and "dither" not in SHADER.replace("dithering", "")
print("PASS: nine colors below HDR spikes; smooth monotonic falloff; all edges fade to zero; no shader noise.")
