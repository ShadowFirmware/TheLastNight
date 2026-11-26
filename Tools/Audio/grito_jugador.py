"""The player's death scream: Tools/Audio/grito_jugador_original.mp3 -> Assets/Resources/Sonidos/GritoAgonia.wav
(AudioManager plays recordings in Resources/Sonidos before the generated sounds).

Source: «Male Horror Scream 08» by Universfield, Pixabay (Pixabay Content License: free for commercial use, no
attribution required). It screams from the first instant, so 0.55 s of silence go in front: the kill plays it
as the creature rears up and the scream bursts as the claw goes in (MonsterAI.ImpaleTime + the 0.12 s blend);
the bite cuts it off. Mono, soft compression so it is heard over the creature, normalised.
Usage: blender -b --python grito_jugador.py -- grito_jugador_original.mp3 ../../Assets/Resources/Sonidos/GritoAgonia.wav
"""
import aud, sys, numpy as np

src, dst = sys.argv[sys.argv.index("--") + 1:][:2]
s = aud.Sound(src)
rate = int(s.specs[0])
a = s.data().mean(axis=1)
a = a[int(0.05 * rate): int(4.95 * rate)]
a = a / np.abs(a).max()
drive = 2.5
a = np.tanh(a * drive) / np.tanh(drive)
fin, fout = int(0.01 * rate), int(0.2 * rate)
a[:fin] *= np.linspace(0, 1, fin)
a[-fout:] *= np.linspace(1, 0, fout)
a = np.concatenate([np.zeros(int(0.55 * rate)), a]) * 0.97 / np.abs(a).max()
aud.Sound.buffer(a.astype(np.float32).reshape(-1, 1), rate).write(
    dst, rate, aud.CHANNELS_MONO, aud.FORMAT_S16, aud.CONTAINER_WAV, aud.CODEC_PCM)
print("CONV", round(len(a) / rate, 2), "s ->", dst)
