"""Technical asset/integration checks; does not substitute for listening."""
from pathlib import Path
import hashlib
import json
import re
import sys
import numpy as np
from scipy.io import wavfile
from scipy.signal import welch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools/EngineAudio"))
from build_banks import SPECS, OUT, guid

report = json.loads((OUT / "analysis.json").read_text())
seen = set()
for name, info in report.items():
    path = OUT / (name + ".wav")
    sr, pcm = wavfile.read(path)
    assert sr == 44100 and pcm.ndim == 1 and pcm.dtype == np.int16, name
    assert len(pcm) > sr * .1, name
    x = pcm.astype(float) / 32768
    assert .12 < np.sqrt(np.mean(x*x)) < .225, (name, "RMS")
    assert max(abs(x)) < .865, (name, "headroom")
    assert abs(x.mean()) < .008, (name, "DC")
    if info["wrap"] is not None:
        assert abs(x[-1] - x[0]) < .0001, (name, "wrap")
    else:
        assert x[0] == x[-1] == 0, (name, "one-shot endpoints")
    digest = hashlib.sha256(path.read_bytes()).hexdigest()
    assert digest == info["sha256"], (name, "manifest")
    assert digest not in seen, (name, "duplicate asset")
    seen.add(digest)
    meta = Path(str(path)+".meta").read_text()
    assert "loadType: 0" in meta and "compressionFormat: 0" in meta, name

prefabs = {"BmwM3": "BMW M3", "LancerEvo": "Lancer_Evo", "RedCoupe": "Red Coupe"}
tonal = {}
for car, bank, cylinders, body, bite, bright, drive, half, turbo, anti in SPECS:
    asset = OUT / (car + ".asset")
    text = asset.read_text()
    prefab = (ROOT / "Assets/Prefab/Cars" / (prefabs.get(car, car) + ".prefab")).read_text()
    assert f"engineProfile: {{fileID: 11400000, guid: {guid(str(asset.relative_to(ROOT)))}," in prefab, car
    for key in ("low", "mid", "high", "idle", "coastLow", "coastMid", "coastHigh"):
        assert re.search(rf"^  {key}: \{{fileID: 8300000, guid: [0-9a-f]{{32}}, type: 3\}}", text, re.M), (car, key)
    assert f"turbocharged: {int(turbo)}" in text and f"antiLag: {int(anti)}" in text, car
    if not turbo:
        assert "turboSpool: {fileID: 0}" in text and "boostRelease: {fileID: 0}" in text, car
    sr, raw = wavfile.read(OUT / (car + "-mid.wav"))
    f, power = welch(raw.astype(float)/32768, sr, nperseg=8192)
    centroid = float(np.sum(f*power) / np.sum(power))
    bass = float(np.sum(power[f < 500]) / np.sum(power))
    tonal[car] = centroid
    print(f"PASS {car:12} dedicated bank + prefab; mid centroid={centroid:6.0f}Hz, bass share={bass:.2f}")
assert tonal["Syclone"] < tonal["Skyline"] < tonal["BmwM3"], "six-cylinder tonal separation"
assert tonal["LancerEvo"] > tonal["Skyline"], "rally turbo exhaust edge"
assert tonal["Peugeot"] > tonal["Tofu86"] > tonal["Roadster"], "distinct NA spectral balance"
assert tonal["Peugeot"] > tonal["Roadster"], "rally vs roadster tonal separation"
print(f"PASS {len(report)} PCM assets: format, headroom, DC, seams/endpoints, hashes; no duplicated assets")
