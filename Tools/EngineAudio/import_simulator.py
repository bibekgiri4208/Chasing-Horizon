"""Import the downloaded simulator's engine directory, without executing its JS.

uv run --no-project --with numpy --with scipy --with json5 python Tools/EngineAudio/import_simulator.py PATH_TO_ENGINE
"""
import re
import sys
from pathlib import Path
from uuid import NAMESPACE_URL, uuid5

import json5
import numpy as np
from scipy.io import wavfile
from scipy.signal import correlate

from prepare_engine import driving_loop, idle_loop


ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Audio/Engine Audio Simulation"
FIELDS = dict(on_low="onLow", on_high="onHigh", off_low="offLow", off_high="offHigh",
              limiter="limiter", tranny_on="transmissionOn", tranny_off="transmissionOff")
IDLE_GAIN = {"BAC_Mono": .48, "Ferr_458": .52, "Procar": .5}


def definitions(engine):
    js = (engine / "assets/index-8bea84d0.js").read_text(encoding="utf8")
    literals = js.split("const Gm=", 1)[1].split(",wc=Object.freeze", 1)[0]
    common, bac, ferr, procar = re.split(r",(?:Lg|Vg|qg)=", literals)
    for name, literal in zip(("BAC_Mono", "Ferr_458", "Procar"), (bac, ferr, procar)):
        yield name, json5.loads(literal.replace("...Gm", common[1:-1]))


def loop(source, destination, bank, field, gain):
    rate, data = wavfile.read(source)
    assert data.ndim == 2 and data.shape[1] == 2
    if not np.array_equal(data[0], data[-1]):
        # Match both channels with the same lag. Join the tail to the head with
        # zero-slope endpoints, then wrap into the next original sample. Keep
        # the short limiter's cadence and already circular recordings intact.
        n = min(round(.018 * rate), len(data) // 40)
        head = data[:n].astype(float)
        tail = data[-3*n:].astype(float)
        dot = sum(correlate(t, h, mode="valid") for t, h in zip(tail.T, head.T))
        energy = np.convolve(np.sum(tail**2, axis=1), np.ones(n), mode="valid")
        start = np.argmax(dot / np.sqrt(np.maximum(energy, 1e-12)))
        weight = (.5 - .5 * np.cos(np.linspace(0, np.pi, n)))[:, None]
        join = tail[start:start+n] * (1 - weight) + head * weight
        data = np.concatenate((data[n:-3*n+start], join.astype(data.dtype)))
    if field in ("onLow", "offLow", "onHigh", "offHigh"):
        data = driving_loop(data, rate, bank, field, gain)
    wavfile.write(destination, rate, data)


def meta(path, settings):
    file = Path(str(path) + ".meta")
    if file.exists():
        return re.search(r"^guid: (\w+)", file.read_text(), re.M)[1]
    guid = uuid5(NAMESPACE_URL, path.relative_to(ROOT).as_posix()).hex
    file.write_text(f"fileFormatVersion: 2\nguid: {guid}\n{settings}\n", encoding="utf8")
    return guid


def generate(engine):
    if engine.resolve() == OUT.resolve():
        raise ValueError("Use an original simulator download, separate from the output directory.")
    for folder in (OUT, OUT / "audio", OUT / "audio/458", OUT / "audio/procar"):
        folder.mkdir(exist_ok=True)
        meta(folder, "folderAsset: yes\nDefaultImporter:\n  externalObjects: {}")
    importer = """AudioImporter:
  externalObjects: {}
  serializedVersion: 6
  defaultSettings:
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 0
    quality: 1
    conversionMode: 0
  platformSettingOverrides: {}
  forceToMono: 0
  normalize: 0
  preloadAudioData: 1
  loadInBackground: 0
  ambisonic: 0
  3D: 1"""
    script = (ROOT / "Assets/Scripts/EngineSimulationProfile.cs.meta").read_text().split("guid: ")[1].strip()
    clips = {}
    for name, config in definitions(engine):
        asset = OUT / (name + ".asset")
        guid = meta(asset, "NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000")
        print(name, guid)
        tuning = config["engine"]
        text = f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 0}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {script}, type: 3}}
  m_Name: {name}
  m_EditorClassIdentifier: Assembly-CSharp::EngineSimulationProfile
"""
        for key, field in FIELDS.items():
            sample = config["sounds"].get(key)
            if sample is None:
                assert name == "Procar" and key.startswith("tranny_")
                continue
            path = sample["source"]
            if path not in clips:
                loop(engine / path, OUT / path, name, field, sample.get("volume", 1))
                clips[path] = meta(OUT / path, importer)
            text += f"""  {field}:
    clip: {{fileID: 8300000, guid: {clips[path]}, type: 3}}
    rpm: {sample.get('rpm', 1000):g}
    volume: {sample.get('volume', 1):g}
"""
        idle = OUT / "audio" / f"{name}_idle.wav"
        coast = OUT / config["sounds"]["off_low"]["source"]
        power = OUT / config["sounds"]["on_low"]["source"]
        wavfile.write(idle, *idle_loop(name, coast, power))
        text += f"""  softLimiterRpm: {tuning['soft_limiter']:g}
  limiterRpm: {tuning['limiter']:g}
  limiterMs: {tuning['limiter_ms']}
  shiftTimeMs: {config['drivetrain']['shiftTime']}
  idle: {{fileID: 8300000, guid: {meta(idle, importer)}, type: 3}}
  idleGain: {IDLE_GAIN[name]:g}
"""
        asset.write_text(text, encoding="utf8")


if __name__ == "__main__":
    generate(Path(sys.argv[1]))
