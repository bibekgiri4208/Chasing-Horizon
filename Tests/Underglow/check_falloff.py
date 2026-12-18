"""Numerical regression checks for the shader's feather and color energy."""
import math
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SHADER = (ROOT / "Assets/Resources/Garage/Underglow.shader").read_text()
PALETTE = (ROOT / "Assets/Scripts/UI/GarageUnderglow.cs").read_text()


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
        assert energy(edge * .999, t) < 1e-6 and energy(t, edge * .999) < 1e-6
assert energy(.95, 0) < .0005 and energy(0, .95) < .002, "Tail fades before the mesh edge."
assert "noise(" not in SHADER and "dither" not in SHADER.replace("dithering", "")
print("PASS: nine colors below HDR spikes; smooth monotonic falloff; all edges fade to zero; no shader noise.")
