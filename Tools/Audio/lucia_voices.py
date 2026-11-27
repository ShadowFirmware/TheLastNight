"""Lucía's voice: turns the raw TTS lines (Tools/Audio/tts_raw, made by lucia_tts.ps1) into a little girl
and synthesises her giggles. Run with Blender's Python (it has numpy):

    blender -b --factory-startup --python Tools/Audio/lucia_voices.py -- <unity_project>

Writes Tools/Audio/Voces_TTS_provisionales/procesadas/*.wav (44.1 kHz mono), LOCAL ONLY: the Windows voice has no clear
license for a game, so these never go into Assets/Resources (the game) or the repo. To try them in the editor, copy them to
Assets/Resources/Voces/Lucia and take them out before building. Placeholders: a recorded line with the same file
name replaces any of them.

- Child voice: resampling raises pitch AND formants together (an adult's vocal tract becomes a small one),
  then a breath layer that follows the speech, a small room, trimmed and normalised.
- Giggles: short voiced "hee" bursts (high, jittery pitch through /i/ formants), aspirated onsets and a
  quick inhale at the end; one of them only whispered.
"""
import os, sys, wave
import numpy as np

PROJECT = sys.argv[sys.argv.index("--") + 1]
HERE = os.path.dirname(os.path.abspath(__file__))
RAW = os.path.join(HERE, "Voces_TTS_provisionales", "tts_raw")
OUT = os.path.join(HERE, "Voces_TTS_provisionales", "procesadas")
os.makedirs(OUT, exist_ok=True)
SR = 44100
rng = np.random.default_rng(7)

def read(path):
    with wave.open(path, "rb") as w:
        data = np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(np.float64) / 32768.0
        if w.getnchannels() == 2:
            data = data.reshape(-1, 2).mean(axis=1)
        return data, w.getframerate()

def write(path, x):
    x = np.clip(x, -1, 1)
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())

def band(x, lo, hi):
    """Brick-wall band-pass in the frequency domain."""
    X = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / SR)
    X[(f < lo) | (f > hi)] = 0
    return np.fft.irfft(X, len(x))

def shape(x, formants):
    """Give a buzz the colour of a vowel: gaussian resonances (centre Hz, width Hz, gain)."""
    X = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / SR)
    H = sum(g * np.exp(-0.5 * ((f - c) / bw) ** 2) for c, bw, g in formants) + 0.02
    return np.fft.irfft(X * H, len(x))

def envelope(x, ms=20):
    n = max(1, int(SR * ms / 1000))
    return np.sqrt(np.convolve(x * x, np.ones(n) / n, mode="same"))

def comb(x, delay_ms, g):
    d = int(SR * delay_ms / 1000)
    y = x.copy()
    for s in range(d, len(y), d):
        e = min(s + d, len(y))
        y[s:e] += g * y[s - d:e - d]
    return y

def room(x, wet=0.14):
    """A small, bare room: a few early reflections and a short tail."""
    pad = np.concatenate([x, np.zeros(int(SR * 0.6))])
    early = np.zeros_like(pad)
    for ms, g in ((11, 0.28), (17, 0.2), (23, 0.14), (31, 0.1)):
        d = int(SR * ms / 1000)
        early[d:] += g * pad[:-d]
    tail = sum(comb(pad, ms, 0.6) for ms in (29.7, 37.1, 41.1, 43.7)) / 4
    tail = band(tail, 150, 6000)
    return pad + early * 0.6 + tail * wet

def finish(x, fade_ms=12):
    e = envelope(x, 10)
    on = np.where(e > 10 ** (-45 / 20))[0]
    if len(on):
        x = x[max(0, on[0] - int(SR * 0.03)): min(len(x), on[-1] + int(SR * 0.25))]
    n = int(SR * fade_ms / 1000)
    x[:n] *= np.linspace(0, 1, n); x[-n:] *= np.linspace(1, 0, n)
    return x / (np.max(np.abs(x)) + 1e-9) * 0.89

def childlike(x, sr, factor=1.32):
    """Resample: pitch and formants up by `factor` (and a bit faster, as children talk)."""
    t = np.arange(0, len(x) - 1, factor * sr / SR)
    y = np.interp(t, np.arange(len(x)), x)
    breath = band(rng.standard_normal(len(y)), 1800, 7500) * envelope(y, 25) * 0.55
    return y + breath

for name in sorted(os.listdir(RAW)) if os.path.isdir(RAW) else []:
    if not name.endswith(".wav"):
        continue
    x, sr = read(os.path.join(RAW, name))
    y = finish(room(childlike(x, sr)))
    write(os.path.join(OUT, "lucia_" + name), y)
    print("VOZ", name, f"{len(y) / SR:.2f}s")

# ---------------------------------------------------------------- giggles
def giggle(bursts, whisper=False, f0=560.0, seed=0):
    g = np.random.default_rng(seed)
    out = [np.zeros(int(SR * 0.05))]
    vowel = [(360, 110, 1.0), (2750, 320, 0.8), (3450, 420, 0.45)]   # "ee"
    for k in range(bursts):
        dur = g.uniform(0.07, 0.11)
        n = int(SR * dur)
        t = np.arange(n) / SR
        pitch = f0 * (1 - 0.035 * k) * (1 + 0.04 * np.sin(2 * np.pi * 9 * t)) * (1 + 0.02 * g.standard_normal())
        phase = 2 * np.pi * np.cumsum(pitch) / SR
        buzz = sum(np.sin(h * phase) / h for h in range(1, 14))
        noise = g.standard_normal(n)
        src = noise * 0.9 if whisper else buzz * 0.8 + noise * np.exp(-t / 0.02) * 0.5
        env = np.minimum(1, t / 0.008) * np.exp(-t / (dur * 0.55)) * (1 - 0.06 * k)
        out.append(shape(src * env, vowel))
        out.append(np.zeros(int(SR * g.uniform(0.04, 0.075))))
    n = int(SR * 0.35)
    t = np.arange(n) / SR                                                     # the little inhale after
    out.append(band(g.standard_normal(n), 1500, 4500) * np.sin(np.pi * t / 0.35) * 0.25)
    return np.concatenate(out)

for name, b, w, f, s in (("risa_1", 4, False, 560, 1), ("risa_2", 7, False, 600, 2), ("risa_3", 5, False, 520, 3), ("risa_susurro", 5, True, 0, 4)):
    y = finish(room(giggle(b, w, f, s), 0.2))
    write(os.path.join(OUT, f"lucia_{name}.wav"), y)
    print("RISA", name, f"{len(y) / SR:.2f}s")
print("DONE", sorted(os.listdir(OUT)))
