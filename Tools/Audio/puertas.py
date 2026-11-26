"""Door sounds: Tools/Audio/puerta_original.mp3 -> Assets/Resources/Sonidos/*.wav
(AudioManager plays recordings in Resources/Sonidos, named like the Sound, before the generated sounds).

Source: «Squeaky Bathroom Door» by freesound_community, Pixabay (Pixabay Content License: free for commercial use,
no attribution required). One clean, high hinge squeak (0.35-1.15 s) in silence, recorded quiet, with no impact:
the latch, the locked rattle and the slam are synthesised here (the bolt's metal, the wooden leaf, the room).
  PuertaAbrir    the squeak                                        (Door.Open)
  PuertaCerrar   the squeak reversed (the hinge turns back), ending
                 in the latch at 1.70 s                            (Door.Close: started so the latch lands as it shuts)
  PuertaTrabada  three small knocks of handle and bolt            (Door: locked)
  Portazo        a heavy slam                                      (Door.Slam: environment, hallucinations)
Usage: blender -b --python puertas.py -- puerta_original.mp3 ../../Assets/Resources/Sonidos
"""
import aud, sys, os, numpy as np

src, out = sys.argv[sys.argv.index("--") + 1:][:2]
s = aud.Sound(src)
RATE = int(s.specs[0])
data = s.data()
mono = data.mean(axis=1) if data.ndim > 1 else data
mono = mono / np.abs(mono).max()
rng = np.random.default_rng(7)
LATCH_AT = 1.70     # must match Door.LatchAt


def lowpass(x, cutoff):
    a = 1.0 - np.exp(-2 * np.pi * cutoff / RATE)
    y = np.empty_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc += a * (v - acc)
        y[i] = acc
    return y


def impact(seconds, strength, heavy, pitch=1.0):
    """A door meeting its frame: the bolt's metal click, the wooden thud of the leaf, the room ringing after."""
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    click = rng.uniform(-1, 1, n) * np.exp(-t / 0.0035)
    click = click - lowpass(click, 1800 * pitch)                 # bright: metal
    bolt = rng.uniform(-1, 1, n) * np.exp(-np.maximum(t - 0.028, 0) / 0.004) * (t >= 0.028) * 0.6
    bolt = bolt - lowpass(bolt, 2500 * pitch)                    # the bolt dropping in, a moment later
    f = (70 if heavy else 95) * pitch
    thud = (np.sin(2 * np.pi * f * t) * np.exp(-t / (0.09 if heavy else 0.05))
            + 0.6 * np.sin(2 * np.pi * f * 1.9 * t) * np.exp(-t / 0.035))
    wood = lowpass(rng.uniform(-1, 1, n) * np.exp(-t / (0.05 if heavy else 0.025)), 900 * pitch) * 3.0
    x = click * 0.9 + bolt + thud * (1.3 if heavy else 0.9) + wood
    for delay, gain in ((0.023, 0.35), (0.041, 0.25), (0.067, 0.18), (0.11, 0.12), (0.17, 0.07)):   # the room
        d = int(delay * RATE)
        x[d:] += x[:-d] * gain
    x *= np.exp(-t / (0.35 if heavy else 0.2))
    return x / np.abs(x).max() * strength


def finish(x, drive, fade_out=0.08):
    x = x / np.abs(x).max()
    x = np.tanh(x * drive) / np.tanh(drive)                       # soft compression
    fin, fout = int(0.004 * RATE), int(fade_out * RATE)
    x[:fin] *= np.linspace(0, 1, fin)
    x[-fout:] *= np.linspace(1, 0, fout)
    return x * 0.95 / np.abs(x).max()


squeak = mono[int(0.30 * RATE): int(1.20 * RATE)].copy()
squeak[-int(0.06 * RATE):] *= np.linspace(1, 0, int(0.06 * RATE))
sounds = {}
sounds["PuertaAbrir"] = finish(squeak, 1.8, fade_out=0.1)

# closing: the squeak backwards, ending just as the leaf reaches the frame, then the latch
back = squeak[::-1].copy()
back[-int(0.05 * RATE):] *= np.linspace(1, 0.3, int(0.05 * RATE))
total = np.zeros(int((LATCH_AT + 0.6) * RATE))
at = int(LATCH_AT * RATE)
start = at - len(back) + int(0.02 * RATE)
total[start:start + len(back)] += back / np.abs(back).max() * 0.6
hit = impact(0.6, 1.0, heavy=False)
total[at:at + len(hit)] += hit[:len(total) - at]
sounds["PuertaCerrar"] = finish(total, 1.6, fade_out=0.15)

# locked: the handle pulled three times, the bolt knocking in its keeper
rattle = np.zeros(int(0.42 * RATE))
for when, gain, p in ((0.0, 1.0, 1.4), (0.11, 0.75, 1.55), (0.23, 0.55, 1.45)):
    k = impact(0.18, gain, heavy=False, pitch=p)
    i = int(when * RATE)
    rattle[i:i + len(k)] += k[:len(rattle) - i]
sounds["PuertaTrabada"] = finish(rattle, 1.5, fade_out=0.05)

sounds["Portazo"] = finish(impact(0.9, 1.0, heavy=True), 1.5, fade_out=0.2)

for name, x in sounds.items():
    path = os.path.join(out, name + ".wav")
    aud.Sound.buffer(x.astype(np.float32).reshape(-1, 1), RATE).write(
        path, RATE, aud.CHANNELS_MONO, aud.FORMAT_S16, aud.CONTAINER_WAV, aud.CODEC_PCM)
    print("DOOR", name, round(len(x) / RATE, 2), "s")
