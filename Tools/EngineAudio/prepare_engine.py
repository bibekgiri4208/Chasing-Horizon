"""Offline mastering for the in-game engine loops. All processing wraps at the seam."""
import numpy as np
from scipy import signal
from scipy.fft import rfft, irfft, rfftfreq
from scipy.io import wavfile
from scipy.ndimage import gaussian_filter1d, uniform_filter1d


def declip(x):
    # Estimate only the missing tops of the BAC power strokes. Repeatedly
    # retain the strongest local harmonics, then restore every known sample.
    # In particular, don't draw a straight line across 2 ms of clipped PCM.
    clipped = np.abs(x) >= 32767 / 32768
    if not clipped.any():
        return x
    y = x.copy()
    for floor in np.geomspace(.04, .0004, 24):
        _, _, spectrum = signal.stft(y, nperseg=1024, noverlap=768)
        spectrum *= np.maximum(0, 1 - floor / np.maximum(np.abs(spectrum), 1e-10))
        _, estimate = signal.istft(spectrum, nperseg=1024, noverlap=768)
        y[clipped] = np.sign(x[clipped]) * np.clip(np.abs(estimate[:len(x)][clipped]), 1, 1.8)
    return y


def equalize(x, rate, points):
    # Smooth, zero-phase EQ on a *periodic* signal; no filter start-up transient.
    hz = rfftfreq(len(x), 1 / rate)
    freq, db = np.array(points).T
    gain = 10 ** (np.interp(hz, freq, db) / 20)
    return irfft(rfft(x, axis=0) * gain[:, None], n=len(x), axis=0)


def finish(x, rms, peak):
    x -= x.mean(axis=0)
    x *= rms / np.std(x)
    # Round just the occasional outlying peak. Keep the rest completely linear.
    knee = peak * .84
    mask = np.abs(x) > knee
    x[mask] = np.sign(x[mask]) * (knee + (peak - knee) *
                                  np.tanh((np.abs(x[mask]) - knee) / (peak - knee)))
    return np.rint(x * 32767).astype("<i2")


def driving_loop(data, rate, bank, field, gain):
    x = data.astype(float) / (32768 if data.dtype == np.int16 else 1)
    if bank == "BAC_Mono":
        x = np.column_stack([declip(channel) for channel in x.T])
        bass = [(55, 10 if field == "onLow" else 6), (85, 5), (114, -2), (155, 0), (230, -1)]
    elif bank == "Ferr_458":
        # The two 458 mics partly cancel the engine's lower orders. Anchor
        # these in the fuller left mic; retain both mics for induction detail.
        low = equalize(x, rate, [(0, 0), (245, 0), (450, -48), (700, -96)])
        x += .85 * (low[:, :1] - low)
        lift = 10 if field == "onHigh" else 5
        bass = [(65, 3), (105, lift), (135, lift), (210, -.5), (275, -1)]
    else:
        # The Procar low takes are dominated by a narrow 210 Hz resonance.
        if field.endswith("Low"):
            lift = 12 if field == "onLow" else 4
            bass = [(65, lift), (110, lift - 1), (155, 3), (210, -5), (265, 0)]
        else:
            bass = [(65, 3), (125, 5), (180, 3), (270, 0)]
    x = equalize(x, rate, [(0, -96), (15, -30), (30, -5), *bass,
                          (420, -1), (950, -2.5), (2300, -2), (4600, 0), (8500, 1.5), (20000, 0)])
    # Smooth slow mic level changes on sustained takes. Link both channels,
    # leaving fast pulse dynamics and the stereo image alone.
    power = uniform_filter1d(np.mean(x*x, axis=1), rate // 5, mode="wrap")
    correction = np.clip((power.mean() / power)**.25, .8, 1.25)
    x *= uniform_filter1d(correction, rate // 8, mode="wrap")[:, None]
    # Level-match *after* the different simulator gains. Leave a natural
    # rise under load without the 458 swamping the other banks at full pedal.
    level = dict(onLow=.18, onHigh=.235, offLow=.12, offHigh=.15)[field]
    return finish(x, level / gain, min(.92, .86 / gain))


def idle_loop(bank, coast_path, power_path):
    # The simulator has no idle take. Re-space individual exhaust pulses
    # from this bank's offLow, retaining the stereo waveform of each pulse.
    # RPM, cylinders, measured dominant frequency, exhaust resonance at idle.
    rpm, cylinders, recorded_hz, body_hz = {
        "BAC_Mono": (970, 4, 114, 82),
        "Ferr_458": (1010, 8, 233, 103),
        "Procar": (895, 6, 211, 91),
    }[bank]
    rate, coast = wavfile.read(coast_path)
    coast = coast.astype(float) / 32768
    period = rate / recorded_hz
    fundamental = equalize(coast, rate, [(0, -80), (.7*recorded_hz, -45), (recorded_hz, 0),
                                         (1.3*recorded_hz, -45), (2*recorded_hz, -80)])
    peaks, _ = signal.find_peaks(fundamental.mean(axis=1), distance=.8*period)
    rng = np.random.default_rng(cylinders)
    sr = 44100
    count = round(rpm / 12) * cylinders  # ten seconds, whole four-stroke cycles
    drift = gaussian_filter1d(rng.normal(size=count), cylinders * 1.5, mode="wrap")
    intervals = 120 * sr / (rpm * cylinders) * (
        1 + .022 * drift / np.std(drift) + .024 * rng.normal(size=count))
    edges = np.rint(np.cumsum(np.r_[0, intervals])).astype(int)
    n = edges[-1]
    body = np.zeros((n, 2))
    # Align to the measured pulses rather than chopping at arbitrary PCM
    # positions. A short window leaves the exhaust decay independent of RPM.
    radius = round(sr * 1.2 / body_hz)
    time = np.arange(-radius, radius + 1)
    window = np.hanning(len(time))
    strengths = rng.uniform(.83, 1.15, cylinders)
    for i, start in enumerate(edges[:-1]):
        center = peaks[i % len(peaks)] + rng.normal(0, .065 * period)
        pos = center + time * (period * body_hz / sr)
        left = np.floor(pos).astype(int)
        frac = (pos - left)[:, None]
        pulse = coast[left % len(coast)] * (1 - frac) + coast[(left + 1) % len(coast)] * frac
        body[(start + time) % n] += pulse * (window * strengths[i % cylinders])[:, None]
    # Keep the exhaust centered and retain the upper harmonics that give
    # the lower two voices definition on speakers with little bass extension.
    bass = equalize(body, sr, [(0, 0), (115, 0), (290, -48), (500, -96)])
    body += .65 * (bass.mean(axis=1, keepdims=True) - bass)
    presence = 1 if bank == "Ferr_458" else 5
    body = equalize(body, sr, [(0, -96), (18, -30), (38, 0), (70, 1), (110, 0),
                               (165, presence), (410, presence), (900, 0), (2000, -3), (6000, -8)])
    energy = uniform_filter1d(np.mean(body*body, axis=1), sr // 6, mode="wrap")
    body *= (energy.mean() / energy[:, None])**.35

    # Preserve mechanical detail from this bank's onLow near its original
    # speed, so reducing the firing rate doesn't muffle the entire spectrum.
    power_rate, power = wavfile.read(power_path)
    detail = equalize(power.astype(float), power_rate,
                      [(0, -96), (300, -48), (600, -7), (1300, 0), (5500, 0), (12000, -18)])
    repeats = max(1, round(n / sr * power_rate / len(power) * .84))
    detail = signal.resample(np.tile(detail, (repeats, 1)), n, axis=0)
    body += detail * (.15 * np.std(body) / np.std(detail))
    return sr, finish(body, .165, .85)
