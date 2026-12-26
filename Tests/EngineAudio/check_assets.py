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

prefabs = {"BmwM3": "BMW M3", "LancerEvo": "Lancer_Evo", "RedCoupe": "Red Coupe",
           "Porsche911": "Porsche 911", "DodgeViper": "Dodge Viper"}
assert {prefabs.get(spec[0], spec[0]) for spec in SPECS} == {
    p.stem for p in (ROOT / "Assets/Prefab/Cars").glob("*.prefab")}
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
    idle_rpm = int(re.search(r"  idleRpm: (\d+)", text)[1])
    assert idle_rpm * 3 >= 6500, (car, "idle pitch clips at redline")
    for band, rpm in (("idle", idle_rpm), ("low", 2400), ("mid", 4000), ("high", 6000)):
        for prefix in ("", "coast-") if band != "idle" else ("",):
            name = f"{car}-{prefix}{band}"
            sr, raw = wavfile.read(OUT / (name + ".wav"))
            x = raw.astype(float) / 32768
            assert len(x) >= sr * (6 if rpm >= 4000 else 4), (name, "short loop")
            # Check complete pulses and sustained energy over the wrap and every
            # interior join, not just the first and last sample.
            cycles = len(x) / sr * rpm * cylinders / 120
            assert abs(cycles - round(cycles)) < .001, (name, "fractional firing cycle")
            spectrum = abs(np.fft.rfft(x))
            assert spectrum[round(cycles)] > .15 * spectrum.max(), (name, "firing frequency")
            windows = np.roll(x, sr//20).reshape(-1, sr//10)
            levels = 10 * np.log10(np.mean(windows**2, axis=1))
            assert np.ptp(levels) < 4, (name, "level pumping", np.ptp(levels))
            # Compare tone separately from volume. The loaded intake should
            # carry more midrange detail even after matching overall energy.
            hz = np.fft.rfftfreq(len(x), 1/sr)
            detail = np.sum(spectrum[(hz > 750) & (hz < 5500)]**2) / np.sum(spectrum**2)
            if not prefix:
                loaded = x
                loaded_detail = detail
            else:
                assert len(loaded) == len(x) and np.corrcoef(loaded, x)[0,1] > .7, (name, "coast phase")
                assert loaded_detail > 1.2 * detail, (name, "loaded intake is buried")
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
