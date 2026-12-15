"""Inspect original recordings without changing them. Run with numpy and scipy."""
from pathlib import Path
import numpy as np
from scipy.io import wavfile
from scipy.signal import find_peaks

ROOT = Path(__file__).resolve().parents[2]
for path in sorted((ROOT / "Assets/Audio").rglob("*.wav")):
    if "VehicleEngines" in str(path):
        continue
    sr, raw = wavfile.read(path)
    x = raw.astype(float)
    if raw.dtype.kind == "i":
        x /= 2 ** (raw.dtype.itemsize * 8 - 1)
    if x.ndim > 1:
        x = x.mean(axis=1)
    n = min(len(x), sr)
    spec = abs(np.fft.rfft(x[:n] * np.hanning(n)))
    peaks, _ = find_peaks(spec)
    peaks = sorted((i for i in peaks if 35 < i * sr / n < 1500), key=lambda i: spec[i], reverse=True)[:7]
    print(f"{path.name:30} {sr:5}Hz {len(x)/sr:5.2f}s rms={np.sqrt(np.mean(x*x)):.3f} "
          f"peak={max(abs(x)):.3f} peaks=" + ",".join(f"{i*sr/n:.1f}" for i in peaks))
