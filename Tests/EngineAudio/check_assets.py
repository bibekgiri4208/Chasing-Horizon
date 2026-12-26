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
from build_banks import SPECS, OUT

# Check the actual shared recordings and the peak of the complete reference
# mix, including simultaneous throttle, RPM, transmission and limiter blends.
simulation = ROOT / "Assets/Audio/Engine Audio Simulation"
peaks = {}
masters = {}
for path in (simulation / "audio").rglob("*.wav"):
    meta = Path(str(path) + ".meta").read_text()
    assert "loadType: 0" in meta and "compressionFormat: 0" in meta and "forceToMono: 0" in meta
    rate, pcm = wavfile.read(path)
    assert rate in (44100, 48000) and pcm.ndim == 2 and pcm.shape[1] == 2
    x = pcm.astype(float) / (32768 if pcm.dtype == np.int16 else 1)
    assert np.isfinite(x).all() and np.max(abs(x)) <= 1
    assert np.max(abs(x[-1] - x[0])) < 5 * np.std(np.diff(x, axis=0)), (path, "discontinuous wrap")
    guid = re.search(r"guid: (\w+)", meta)[1]
    peaks[guid] = np.max(abs(x))
    if path.name.startswith(("limiter", "trany", "tw_")):
        continue
    assert peaks[guid] < .93 and np.max(abs(x.mean(axis=0))) < .001, (path, "clipping or DC")
    assert np.std(x.mean(axis=1)) > .75 * np.std(x), (path, "mono cancellation")
    frames = rate // 5
    rms = np.std(x[:len(x)//frames*frames].reshape(-1, frames, 2), axis=(1, 2))
    assert 20 * np.log10(rms.max()/rms.min()) < 5, (path, "level pumping")
    masters[guid] = (path.stem, np.std(x))
    if path.stem.endswith("_idle"):
        hz, power = welch(x.mean(axis=1), rate, nperseg=rate)
        assert len(x) > 9 * rate and np.std(x[:, 0] - x[:, 1]) > .005, path
        assert power[(hz >= 30) & (hz <= 110)].sum() > .3 * power.sum(), (path, "missing idle body")
        assert power.max() < .12 * power.sum(), (path, "idle drone")

assignments = {
    "BAC_Mono": ["Red Coupe", "Tofu86", "Roadster", "Lancer_Evo", "Peugeot"],
    "Procar": ["BMW M3", "Skyline", "Syclone", "Wrangler"],
    "Ferr_458": ["Porsche 911", "Dodge Viper"]
}
used = set()
runtime = (ROOT / "Assets/Scripts/CarEngineAudio.cs").read_text()
trim = float(re.search(r"EngineTrim = ([.\d]+)f", runtime)[1])
gear_trim = float(re.search(r"TransmissionTrim = ([.\d]+)f", runtime)[1])
for profile, cars in assignments.items():
    asset = simulation / (profile + ".asset")
    text = asset.read_text()
    bank = re.search(r"guid: (\w+)", Path(str(asset) + ".meta").read_text())[1]
    for car in cars:
        prefab = (ROOT / "Assets/Prefab/Cars" / (car + ".prefab")).read_text()
        assert f"engineProfile: {{fileID: 11400000, guid: {bank}," in prefab, car
        assert not re.search(r"^  (?:tailpipeLoop|whine|idleLoop|frontLow):", prefab, re.M), car
    levels = {}
    for field, guid, gain in re.findall(r"^  (\w+):\n    clip: .*guid: (\w+),.*\n    rpm: .*\n    volume: ([.\d]+)", text, re.M):
        used.add(guid)
        levels[field] = float(gain) * peaks[guid]
        if field.startswith("transmission"):
            levels[field] *= gear_trim
        elif field != "limiter":
            assert .1 < masters[guid][1] * float(gain) < .25, (profile, field, "driving loudness")
        assert 0 < float(gain) * trim < 1, (profile, field, "Unity volume cap")
    assert len(levels) == (5 if profile == "Procar" else 7)
    idle = re.search(r"^  idle: .*guid: (\w+),", text, re.M)[1]
    idle_gain = float(re.search(r"^  idleGain: ([.\d]+)", text, re.M)[1])
    assert masters[idle][0] == profile + "_idle" and .07 < masters[idle][1] * idle_gain < .095
    used.add(idle)
    rpm = np.arange(1800, 6501)
    angle = np.clip((rpm - 3000) / 3500, 0, 1) * np.pi / 2
    on = levels["onLow"]*np.cos(angle) + levels["onHigh"]*np.sin(angle) + levels.get("transmissionOn", 0)
    low = np.where(rpm <= 2700, np.hypot(levels["offLow"], peaks[idle] * idle_gain), levels["offLow"])
    off = low*np.cos(angle) + levels["offHigh"]*np.sin(angle) + levels.get("transmissionOff", 0)
    # Maximize across all pedal angles, conservatively allow full limiter at any RPM.
    peak = trim * (np.max(np.hypot(on, off)) + levels["limiter"])
    assert peak < 1, (profile, peak)
    print(f"PASS {profile}: {len(cars)} cars; {len(levels)+1} PCM layers with idle; worst coincident engine peak <= {peak:.3f}")
assert used == peaks.keys() and len(used) == 19

# Archived VehicleEngines materials remain independently reproducible.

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
    print(f"PASS {car:12} archived bank; mid centroid={centroid:6.0f}Hz, bass share={bass:.2f}")
assert tonal["Syclone"] < tonal["Skyline"] < tonal["BmwM3"], "six-cylinder tonal separation"
assert tonal["LancerEvo"] > tonal["Skyline"], "rally turbo exhaust edge"
assert tonal["Peugeot"] > tonal["Tofu86"] > tonal["Roadster"], "distinct NA spectral balance"
assert tonal["Peugeot"] > tonal["Roadster"], "rally vs roadster tonal separation"
print(f"PASS {len(report)} PCM assets: format, headroom, DC, seams/endpoints, hashes; no duplicated assets")
