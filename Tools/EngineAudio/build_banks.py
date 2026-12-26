"""Non-destructive, deterministic, recording-based engine sound authoring.

uv run --no-project --with numpy --with scipy python Tools/EngineAudio/build_banks.py

No oscillators/noise generators are used as engine voices. Retains the grain,
combustion irregularity and mechanical texture of the project's recordings.
Only writes Assets/Audio/VehicleEngines. Source files are never overwritten.
"""
from pathlib import Path
import hashlib
import json
import uuid
import numpy as np
from scipy import signal
from scipy.ndimage import uniform_filter1d
from scipy.io import wavfile

ROOT = Path(__file__).resolve().parents[2]
AUDIO = ROOT / "Assets/Audio"
SOURCE = AUDIO / "PC Computer - Colin McRae Rally 20 - Lancer/lancer"
OUT = AUDIO / "VehicleEngines"
SR = 44100
NS = uuid.UUID("84531d54-4962-4ba3-8d9e-d3081b582ef3")

# Resonances belong to exhaust/intake geometry, not an arbitrary global pitch.
# car, recording perspective, cylinders, body/upper resonance Hz, brightness,
# saturation, half-order contribution, turbo, anti-lag
SPECS = [
    ("BmwM3", "f", 6, 310, 2450, 1.26, 1.65, .04, False, False),
    ("Skyline", "r", 6, 225, 1350, .83, 1.20, .09, True, False),
    ("LancerEvo", "r", 4, 290, 1950, 1.12, 1.55, .06, True, True),
    ("Peugeot", "f", 4, 390, 3100, 1.42, 1.85, .025, False, False),
    ("Syclone", "r", 6, 155, 780, .56, 1.30, .62, True, False),
    ("Tofu86", "f", 4, 470, 2750, 1.48, 1.45, .10, False, False),
    ("RedCoupe", "r", 4, 205, 1550, .88, 1.30, .12, True, False),
    ("Roadster", "f", 4, 340, 2250, 1.10, 1.10, .035, False, False),
    ("Porsche911", "f", 6, 255, 1700, 1.05, 1.42, .36, False, False),
    ("DodgeViper", "r", 10, 155, 1100, .84, 1.65, .95, False, False),
    ("Wrangler", "r", 6, 180, 1050, .72, 1.12, .28, False, False),
]
CHARACTERS = [
    "Racing inline-six: metallic bark, dry rasp and upper-register scream",
    "Turbo inline-six: smooth dense exhaust, rising spool and air-valve release",
    "Rally turbo four: hard exhaust bark, compressor flutter and lift anti-lag",
    "High-rev rally four: thin-wall exhaust rasp and bright induction bite",
    "Turbo V6: bass-heavy exhaust, half-order growl and subdued upper harmonics",
    "NA drift four: raw induction, open exhaust and high-RPM rasp, no turbo",
    "Street turbo four: rounded low-end, gravelly midrange and soft blow-off",
    "Lightweight NA four: nimble intake bark and a cleaner, lighter redline",
    "NA flat-six: paired bank growl with a bright induction howl under load",
    "NA V10: deep side-pipe throb and a hard five-cylinder bank snarl",
    "NA utility six: mellow low-register pull and restrained intake noise",
]
REPORT = {}


def guid(relative):
    return uuid.uuid5(NS, relative.replace("\\", "/")).hex


def folder(path):
    path.mkdir(parents=True, exist_ok=True)
    meta = Path(str(path) + ".meta")
    if not meta.exists():
        meta.write_text(f"fileFormatVersion: 2\nguid: {guid(str(path.relative_to(ROOT)))}\n"
                        "folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n"
                        "  userData: \n  assetBundleName: \n  assetBundleVariant: \n")


def read(path):
    rate, raw = wavfile.read(path)
    x = raw.astype(np.float64)
    if raw.dtype.kind == "i":
        x /= 2 ** (raw.dtype.itemsize * 8 - 1)
    if x.ndim > 1:
        x = x.mean(axis=1)
    x = signal.resample_poly(x, SR, rate)
    return x - x.mean()


def highpass(x, hz):
    return signal.sosfiltfilt(signal.butter(2, hz, "highpass", fs=SR, output="sos"), x)


def lowpass(x, hz):
    return signal.sosfiltfilt(signal.butter(2, hz, fs=SR, output="sos"), x)


def resonance(x, hz, q=.8):
    b, a = signal.iirpeak(hz, q, fs=SR)
    return signal.filtfilt(b, a, x)


def circular_colour(x, body, bite, bright, drive):
    # Pad with neighbouring periods so filters never add a silent lead-in.
    n = len(x)
    work = np.tile(x, 3)
    work = highpass(work, 32)
    chest = resonance(work, body, .68)
    rasp = resonance(work, bite, .95)
    air = work - lowpass(work, 1700)
    y = .68 * work + .68 * chest + .42 * bright * rasp + .16 * bright * air
    y = np.tanh(y * drive) / drive
    y = lowpass(y, min(10500, 5300 * bright + 1800))
    return y[n:2*n]


def loop_cut(loaded, coast, firing):
    # Rotate the already circular audio to a flat slope on BOTH tracks, near
    # the same combustion phase across bands. Keep the pair sample-aligned.
    phase = (np.arange(len(loaded)) * firing / SR + .5) % 1 - .5
    slope = np.maximum(abs(loaded - np.roll(loaded, 1)), abs(coast - np.roll(coast, 1)))
    cut = np.argmin(slope + .02 * abs(phase))
    for track in (loaded, coast):
        y = np.roll(track, -cut)
        # Ease the remaining sub-sample difference without silencing the pulse.
        edge = (y[-1] - y[0]) * .5 * np.linspace(1, 0, 32)**2
        y[:32] += edge
        y[-32:] -= edge[::-1]
        yield y


def character_colour(x, car):
    # The rear microphone is dominated by the firing fundamental. Restore the
    # recorded upper exhaust/induction detail for racing turbo profiles rather
    # than simply making that bass-heavy recording louder.
    n = len(x)
    work = np.tile(x, 3)
    low = lowpass(work, 450)
    upper = work - low
    if car == "Skyline":
        work = .48 * low + 1.45 * upper
    elif car == "LancerEvo":
        work = .43 * low + 1.9 * upper
    elif car == "RedCoupe":
        work = .85 * low + 1.3 * upper
    elif car == "Peugeot":
        work += .38 * highpass(work, 1700)
    elif car == "Tofu86":
        work += .48 * resonance(work, 820, 1.1)
    elif car == "Syclone":
        work = 1.12 * low + upper
    elif car == "Porsche911":
        work += .85 * resonance(work, 1150, 1.1) + .28 * low
    elif car == "DodgeViper":
        work = 1.4 * low + upper + .55 * resonance(work, 850)
    elif car == "Wrangler":
        work = 1.1 * low + upper
    return work[n:2*n]


def level(x, rms=.20):
    x = x - x.mean()
    x *= rms / max(1e-8, np.sqrt(np.mean(x*x)))
    # Gentle peak compression only; avoid flat-topped/fatiguing racing loops.
    if np.max(abs(x)) > .86:
        x = .86 * np.tanh(x / .86)
    return x * min(1., .86 / max(abs(x)))


def write(name, x, loop=True):
    path = OUT / (name + ".wav")
    x = level(x)
    if not loop:
        # Level/DC correction must not leave a step at one-shot endpoints.
        width = min(150, len(x) // 8)
        x[:width] *= np.linspace(0, 1, width)
        x[-width:] *= np.linspace(1, 0, width)
    wavfile.write(path, SR, np.round(x * 32767).astype("<i2"))
    rel = str(path.relative_to(ROOT)).replace("\\", "/")
    Path(str(path) + ".meta").write_text(
        f"fileFormatVersion: 2\nguid: {guid(rel)}\nAudioImporter:\n"
        "  externalObjects: {}\n  serializedVersion: 6\n  defaultSettings:\n"
        "    loadType: 0\n    sampleRateSetting: 0\n    sampleRateOverride: 44100\n"
        "    compressionFormat: 0\n    quality: 1\n    conversionMode: 0\n"
        "  platformSettingOverrides: {}\n  forceToMono: 1\n  normalize: 0\n"
        "  preloadAudioData: 1\n  loadInBackground: 0\n  ambisonic: 0\n"
        "  3D: 1\n  userData: Authored derivative; see SOURCES.md\n"
        "  assetBundleName: \n  assetBundleVariant: \n", newline="\n")
    REPORT[name] = dict(seconds=round(len(x)/SR, 4), rms=round(float(np.sqrt(np.mean(x*x))), 5),
                        peak=round(float(max(abs(x))), 5),
                        wrap=round(float(abs(x[-1]-x[0])), 6) if loop else None,
                        sha256=hashlib.sha256(path.read_bytes()).hexdigest())
    return f"{{fileID: 8300000, guid: {guid(rel)}, type: 3}}"


def recording(bank, rpm, firing, rng, seconds=None):
    # Measured firing frequencies, not the rounded RPM labels. Long, overlapping
    # takes preserve the actual exhaust texture. Select offsets in PAIRS of
    # pulses so the half-order rumble doesn't cancel during an overlap.
    mic = bank + ("t" if rpm >= 5500 else "m")
    native = {"fm": 138.25, "rm": 140.25, "ft": 204.1, "rt": 206.54}[mic]
    x = read(SOURCE / (mic + "-lancer.wav"))
    x = signal.resample(x, round(len(x) * native / firing))
    period = SR / firing
    # Measure the fundamental phase once to align intake/exhaust and RPM bands.
    phase = np.angle(np.sum(x * np.hanning(len(x)) * np.exp(-2j * np.pi * np.arange(len(x)) / period)))
    origin = round(-phase * period / (2 * np.pi))
    seconds = seconds or {1800: 5, 2400: 4, 4000: 6, 6000: 7.2}[rpm]
    n = round(seconds * SR)
    width = min(round(SR * .64), len(x) // 2)
    window = np.hanning(width)
    result, weights = np.zeros(n), np.zeros(n)
    # Circular overlap-add: the last take continues through sample zero, with
    # exactly the same weighting as any interior join. No end fade or DC bridge.
    count = int(np.ceil(2.4 * n / width))
    for i in range(count):
        pos = round(i * n / count)
        offset = (pos + origin) % (2 * period)
        pairs = int((len(x) - width - offset) / (2 * period))
        start = round(offset + rng.integers(1, pairs) * 2 * period)
        indices = (pos + np.arange(width)) % n
        result[indices] += x[start:start+width] * window
        weights[indices] += window
    return result / weights


def engine_loop(bank, rpm, firing, half, rng):
    x = recording(bank, rpm, firing, rng)
    if half:
        # Render a complete slower bank instead of cutting a time-stretched
        # recording halfway through a combustion cycle.
        lower = recording(bank, rpm, firing / 2, rng)
        x += half * lowpass(np.tile(lower, 3), 540)[len(x):2*len(x)]
    # The front microphone has a very narrow whistle at ten times the firing
    # rate. Tame that order before adding presence, particularly at idle.
    n = len(x)
    if bank == "f":
        x -= .65 * resonance(np.tile(x, 3), 10 * firing, 9)[n:2*n]
        if rpm <= 2400:
            x += .5 * lowpass(np.tile(x, 3), 380)[n:2*n]
    return x


def under_load(x, raw, car, bank, rpm, firing, rng):
    # Keep a dry microphone path around the exhaust colour/saturation. On the
    # rear-heavy cars use the matched front intake, not another copy of the bass.
    # The V10 side pipe follows a single five-cylinder bank.
    n = len(x)
    if bank == "r":
        rate = firing / 2 if car == "DodgeViper" else firing
        intake = np.tile(recording("f", rpm, rate, rng), 3)
        detail = highpass(intake, 550) - .55 * resonance(intake, 10 * rate, 9)
        mix = {"Skyline": .29, "LancerEvo": .33, "RedCoupe": .30,
               "Syclone": .24, "Wrangler": .27, "DodgeViper": .37}[car]
    else:
        # Retain the bite of individual intake strokes, especially as the
        # original high-RPM recording becomes more fundamental-heavy.
        intake = np.tile(raw, 3)
        detail = highpass(intake, 650) + .55 * resonance(intake, 1550, .85)
        mix = {"BmwM3": .22, "Porsche911": .27, "Peugeot": .13,
               "Tofu86": .18, "Roadster": .19}[car]
    detail = lowpass(detail, 9200)[n:2*n]
    # Set the contribution by energy so the louder rear mic doesn't bury it.
    mix *= {2400: .85, 4000: 1., 6000: 1.25}[rpm]
    return x + detail * (mix * np.std(x) / np.std(detail))


def even_level(x):
    # Gently reduce slow level swings at sustained throttle, leaving ignition
    # transients and cycle-to-cycle variation intact across the wrap.
    power = uniform_filter1d(x*x, round(.10 * SR), mode="wrap")
    power = uniform_filter1d(power, round(.08 * SR), mode="wrap")
    return x * np.clip((power.mean() / np.maximum(power, 1e-8))**.36, .8, 1.25)


def intake_loop(car, cylinders, bite, seed):
    # A separate front-mic take, not a delayed copy of the tailpipe. Keep the
    # firing order locked but let the upper harmonics move independently.
    rng = np.random.default_rng(3700 + seed)
    firing = 4800 * (5 if car == "DodgeViper" else cylinders) / 120
    a = recording("f", 4000, firing, rng, 11)
    b = recording("f", 6000, firing, rng, 11)
    # Irregular changes in intake resonance from the recorded engine envelope.
    envelope = uniform_filter1d(b*b, SR//4, mode="wrap")
    envelope = uniform_filter1d(envelope, SR//3, mode="wrap")
    blend = np.clip(.5 + .19 * (envelope - envelope.mean()) / envelope.std(), .1, .9)
    n = len(a)
    x = np.tile(a * blend + b * (1 - blend), 3)
    x -= .7 * resonance(x, 10 * firing, 8)
    x = highpass(x, 720)
    x = lowpass(x + .85 * resonance(x, bite, 1.1), 5100)[n:2*n]
    return next(loop_cut(x, x, firing))


def write_profile(index, spec, refs):
    car, bank, cylinders, body, bite, bright, drive, half, turbo, anti = spec
    asset = OUT / f"{car}.asset"
    text = ("%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &11400000\nMonoBehaviour:\n"
            "  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n"
            "  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n"
            "  m_GameObject: {fileID: 0}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n"
            "  m_Script: {fileID: 11500000, guid: 62e0d57a4fe94820b3ed4fb3a981c561, type: 3}\n"
            f"  m_Name: {car}\n  m_EditorClassIdentifier: Assembly-CSharp::EngineAudioProfile\n"
            f"  character: '{CHARACTERS[index]}'\n")
    for key in ("low", "mid", "high", "coastLow", "coastMid", "coastHigh"):
        text += f"  {key}: {refs[key]}\n"
    text += ("  recordingRpm: {x: 2400, y: 4000, z: 6000}\n"
             "  bandGain: {x: 0.9, y: 0.92, z: 0.95}\n"
             "  lowToMid: {x: 2400, y: 3900}\n  midToHigh: {x: 4300, y: 6000}\n"
             f"  idle: {refs['idle']}\n  idleRpm: 2250\n  idleGain: 0.82\n"
             "  idleCrossover: {x: 1900, y: 2850}\n  coastGain: 0.84\n"
             "  rpmSmoothingSeconds: 0.035\n"
             f"  closedThrottleCutoff: {{x: 1500, y: {3200 if turbo else 4800}}}\n"
             "  openThrottleCutoff: {x: 12500, y: 18000}\n"
             f"  intake: {refs['intake']}\n  intakeRpm: 4800\n"
             f"  intakeOffset: {{x: 0, y: 0.45, z: {-0.72 if car == 'Porsche911' else 0.8}}}\n"
             f"  intakeGain: {0.2 if turbo else 0.25}\n"
             f"  governorBite: {1.2 if anti else 1.08 if cylinders == 4 else .92 if turbo else 1.0}\n"
             f"  turbocharged: {int(turbo)}\n  turboSpool: {refs.get('spool', '{fileID: 0}')}\n"
             f"  boostRelease: {refs.get('release', '{fileID: 0}')}\n"
             f"  boostRpm: {{x: {2100 if car == 'Syclone' else 2500}, y: 5400}}\n"
             f"  spoolSeconds: {0.56 if car == 'Skyline' else 0.36}\n  bleedSeconds: 0.15\n"
             "  spoolVolume: 0.075\n  releaseVolume: 0.32\n  exhaustPops:\n")
    for ref in refs["pops"]:
        text += f"  - {ref}\n"
    text += f"  popVolume: {0.32 if anti else 0.19}\n  antiLag: {int(anti)}\n  liftPopCount: {3 if anti else 1}\n"
    asset.write_text(text, newline="\n")
    Path(str(asset)+".meta").write_text(
        f"fileFormatVersion: 2\nguid: {guid(str(asset.relative_to(ROOT)))}\n"
        "NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000\n"
        "  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
    print(f"{car:12} profile guid: {guid(str(asset.relative_to(ROOT)))}")


def main():
    folder(OUT)
    for index, spec in enumerate(SPECS):
        car, bank, cylinders, body, bite, bright, drive, half, turbo, anti = spec
        refs = {}
        refs["intake"] = write(f"{car}-intake", intake_loop(car, cylinders, bite, index))
        rng = np.random.default_rng(index)
        for band, rpm in (("idle", 1800), ("low", 2400), ("mid", 4000), ("high", 6000)):
            firing = rpm * cylinders / 120
            raw = engine_loop(bank, rpm, firing, half, rng)
            # Each bank has independently authored geometry, drive and harmonics.
            x = circular_colour(raw, body, bite, bright, drive)
            x = character_colour(x, car)
            x = even_level(x)
            if band == "idle":
                x = lowpass(np.tile(x, 3), 2600)[len(x):2*len(x)]
                # Store at 2250 RPM so even the inaudible idle voice tracks
                # redline below Unity's pitch ceiling of 3 and rejoins in phase.
                x = signal.resample(x, round(len(x) * 1800 / 2250))
                firing *= 2250 / 1800
                x = next(loop_cut(x, x, firing))
            else:
                # Matched combustion phase, reduced intake/upper rasp and a
                # longer exhaust reflection: a genuinely different coast voice.
                coast = lowpass(np.tile(x, 3), 2100 if turbo else 3400)[len(x):2*len(x)]
                delay = round(SR * (0.0018 if cylinders == 6 else .0027))
                coast = .86 * coast + .14 * np.roll(coast, delay)
                x = under_load(x, raw, car, bank, rpm, firing, rng)
                x, coast = loop_cut(x, coast, firing)
                refs["coast"+band.title()] = write(f"{car}-coast-{band}", coast)
            refs[band] = write(f"{car}-{band}", x)
        refs["pops"] = []
        for variation in range(3):
            raw = read(SOURCE / f"det{variation+1}.wav")
            # Retain real ignition transients, trim away the original engine bed.
            count = int(SR * (.15 + .035 * variation))
            onset = int(np.argmax(abs(raw[:int(SR*.22)])))
            start = max(0, onset - int(SR*.003))
            x = raw[start:start+count].copy()
            x = highpass(x, 65)
            x += .45 * resonance(x, body * 1.4, .7)
            x = lowpass(x, 2700 if car == "Syclone" else 3000 + bright * 2100)
            x *= np.exp(-np.arange(len(x)) / (SR * (.04 + .012 * variation)))
            x[:90] *= np.linspace(0, 1, 90)
            x[-220:] *= np.linspace(1, 0, 220)
            refs["pops"].append(write(f"{car}-pop-{variation+1}", x, False))
        if turbo:
            # Derive air/rotor texture from recorded compressor chatter, not a
            # sine sweep. Spool is quiet; the engine recordings remain dominant.
            raw = read(SOURCE / "chatter.wav")
            rotor_hz = {"Skyline": 2700, "LancerEvo": 2200, "Syclone": 1600, "RedCoupe": 1900}[car]
            air = highpass(raw, rotor_hz * .85)
            rotor = resonance(raw, rotor_hz, 2)
            spool = air * .7 + rotor * .3
            envelope = np.sqrt(np.maximum(1e-6, signal.sosfiltfilt(
                signal.butter(2, 22, fs=SR, output="sos"), spool * spool)))
            # Remove the release recording's flutter envelope from the sustained
            # spool bed; retain that envelope only in the rally release one-shot.
            # Keep only the steady part; overlap the unpitched air texture at
            # equal power instead of repeating the release's dying tail.
            spool = (spool / np.maximum(.02, envelope))[:SR]
            width = round(.14 * SR)
            fade = np.linspace(0, np.pi / 2, width)
            spool[:width] = spool[:width] * np.sin(fade) + spool[-width:] * np.cos(fade)
            spool = spool[:-width]
            spool = next(loop_cut(spool, spool, 0))
            refs["spool"] = write(f"{car}-spool", spool)
            raw = read(SOURCE / "chatter.wav") if anti else read(AUDIO / "TurboBlow.wav")
            if anti:
                raw = raw[:int(SR*.85)]
            raw = highpass(raw, 550 if anti else 950)
            raw = lowpass(raw, {"Skyline": 8500, "LancerEvo": 6200, "Syclone": 4800, "RedCoupe": 7000}[car])
            release_time = {"Skyline": .19, "LancerEvo": .32, "Syclone": .24, "RedCoupe": .16}[car]
            raw *= np.exp(-np.arange(len(raw)) / (SR * release_time))
            raw[:160] *= np.linspace(0, 1, 160)
            raw[-440:] *= np.linspace(1, 0, 440)
            refs["release"] = write(f"{car}-release", raw, False)
        write_profile(index, spec, refs)
    (OUT / "analysis.json").write_text(json.dumps(REPORT, indent=2) + "\n")
    print(f"Authored {len(REPORT)} mono PCM assets; originals untouched.")


if __name__ == "__main__":
    main()
