using UnityEngine;

namespace TheLastNight
{
    // new sounds go at the end: AudioManager overrides are stored by index
    public enum Sound { Estatica, Latido, Ambiente, Golpe, Pasos, Susurro, Rechinido, Grunido, Colapso, CajaMusical, Portazo, Recoger, Grito, Respiracion, Chasquidos, Desgarro, Mordida, GritoAgonia, Ahogo, Paso, Tecla, Retorno, Chillido, Susto, PasoPiedra, PasoHierba, PuertaAbrir, PuertaCerrar, PuertaTrabada, Piano }

    /// <summary>
    /// Placeholder sounds synthesised in code so the game is never silent. Every one of them can be replaced
    /// by a real recording in AudioManager (Inspector → Reemplazos).
    /// </summary>
    public static class ProceduralAudio
    {
        const int Rate = 22050;

        public static AudioClip Create(Sound sound)
        {
            var rng = new System.Random((int)sound * 7919 + 17);
            float[] s = sound switch
            {
                Sound.Estatica => Static(rng, 2f),
                Sound.Latido => Heartbeat(),
                Sound.Ambiente => Drone(rng),
                Sound.Golpe => Knock(rng),
                Sound.Pasos => Steps(rng),
                Sound.Susurro => Whisper(rng),
                Sound.Rechinido => Creak(rng),
                Sound.Grunido => Growl(rng),
                Sound.Colapso => Collapse(rng),
                Sound.CajaMusical => MusicBox(),
                Sound.Piano => PianoLullaby(rng),
                Sound.Portazo => Slam(rng),
                Sound.Grito => Scream(rng),
                Sound.Respiracion => Breathing(rng),
                Sound.Chasquidos => Clicks(rng),
                Sound.Desgarro => Impale(rng),
                Sound.Mordida => Bite(rng),
                Sound.GritoAgonia => AgonyScream(rng),
                Sound.Ahogo => Choking(rng),
                Sound.Paso => Step(rng),
                Sound.Tecla => TypeKey(rng),
                Sound.Retorno => CarriageReturn(rng),
                Sound.Chillido => Screech(rng, 1.3f),
                Sound.Susto => Sting(rng),
                Sound.PasoPiedra => StepStone(rng),
                Sound.PasoHierba => StepGrass(rng),
                // doors: the recordings in Resources/Sonidos are used; these are only the fallback
                Sound.PuertaAbrir => Creak(rng),
                Sound.PuertaCerrar => Knock(rng),
                Sound.PuertaTrabada => Knock(rng),
                _ => Chime(),
            };
            Normalize(s, 0.9f);
            var clip = AudioClip.Create("Proc_" + sound, s.Length, 1, Rate, false);
            clip.SetData(s, 0);
            return clip;
        }

        static float[] Buffer(float seconds) => new float[(int)(seconds * Rate)];
        static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);

        static void Normalize(float[] s, float peak)
        {
            float max = 1e-5f;
            foreach (var v in s) max = Mathf.Max(max, Mathf.Abs(v));
            for (int i = 0; i < s.Length; i++) s[i] *= peak / max;
        }

        /// <summary>Band-pass biquad (RBJ, constant 0 dB peak): returns a filtered copy.</summary>
        static float[] BandPass(float[] s, float freq, float q)
        {
            float w = 2f * Mathf.PI * freq / Rate, alpha = Mathf.Sin(w) / (2f * q), cos = Mathf.Cos(w);
            float a0 = 1f + alpha, b0 = alpha / a0, b2 = -alpha / a0, a1 = -2f * cos / a0, a2 = (1f - alpha) / a0;
            var o = new float[s.Length];
            float x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (int i = 0; i < s.Length; i++)
            {
                float y = b0 * s[i] + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = s[i]; y2 = y1; y1 = y;
                o[i] = y;
            }
            return o;
        }

        static float Saw(ref float phase, float freq)
        {
            phase += freq / Rate;
            phase -= Mathf.Floor(phase);
            return 2f * phase - 1f;
        }

        /// <summary>
        /// The creature's roar - its one voice, heard when a memory enrages it, when it lunges after you, when it
        /// catches you and in the mirrors. Deep and grotesque: a wet inhale, then a bellow that climbs from 60 to
        /// 130 Hz with a sub-octave and a sub-fifth underneath (a throat too big and torn), vocal fry rattling
        /// through it, a cavernous "ooaa" mouth, heavy distortion, fluid bubbling and a gargled collapse at the end,
        /// all over a sub-bass you feel in the floor.
        /// </summary>
        static float[] Scream(System.Random r)
        {
            const float len = 3.8f, inhale = 0.45f;
            var src = Buffer(len);
            float p1 = 0f, p2 = 0f, p3 = 0f, p4 = 0f;
            for (int i = 0; i < src.Length; i++)
            {
                float t = i / (float)Rate;
                if (t < inhale)   // a wet, sucking inhale before it
                {
                    float k = t / inhale;
                    src[i] = Noise(r) * k * k * 0.5f * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 19f * t));
                    continue;
                }
                float u = t - inhale, body = len - inhale;
                float f0 = u < 0.5f ? Mathf.Lerp(60f, 130f, Mathf.SmoothStep(0f, 1f, u / 0.5f))
                         : u < 2.3f ? 130f - 18f * (u - 0.5f) / 1.8f
                         : Mathf.Lerp(112f, 48f, (u - 2.3f) / (body - 2.3f));
                f0 *= 1f + 0.06f * (Mathf.PerlinNoise(t * 11f, 2.5f) - 0.5f) + 0.025f * Mathf.Sin(2f * Mathf.PI * 5.5f * t);
                float fry = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * (21f + 9f * Mathf.PerlinNoise(t * 3f, 8f)) * t);   // the rattle
                float env = Mathf.Min(1f, u / 0.08f) * (u > body - 0.7f ? Mathf.Exp(-(u - (body - 0.7f)) * 3.5f) : 1f);
                float v = Saw(ref p1, f0) + 0.9f * Saw(ref p2, f0 * 0.5f) + 0.55f * Saw(ref p3, f0 * 0.333f) + 0.3f * Saw(ref p4, f0 * 1.007f);
                src[i] = (v * fry + Noise(r) * 0.7f) * env;
            }
            // a huge mouth: low, wide formants ("ooaa"), then heavy distortion
            var f1 = BandPass(src, 280f, 1.8f);
            var f2 = BandPass(src, 620f, 2.2f);
            var f3 = BandPass(src, 1050f, 3f);
            var f4 = BandPass(src, 2300f, 4f);
            var s = new float[src.Length];
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float x = f1[i] * 1.4f + f2[i] * 1.1f + f3[i] * 0.55f + f4[i] * 0.25f + src[i] * 0.06f;
                s[i] = (float)System.Math.Tanh(x * 7f);
                if (t > inhale)   // the floor shakes
                {
                    float u = t - inhale;
                    s[i] += Mathf.Sin(2f * Mathf.PI * (32f + 8f * Mathf.Sin(2f * Mathf.PI * 0.7f * u)) * u) * 0.55f * Mathf.Min(1f, u / 0.2f) * Mathf.Exp(-u * 0.5f);
                }
            }
            for (float t = inhale + 0.1f; t < len - 0.2f; t += 0.03f + (float)r.NextDouble() * 0.09f)   // fluid in that throat
                Bubble(s, (int)(t * Rate), 70f + (float)r.NextDouble() * 220f, 0.05f, t > len - 1.2f ? 0.6f : 0.3f);
            LowPass(s, 4200f);
            // bigger than a person: a darker copy a moment later
            int d = (int)(0.06f * Rate);
            for (int i = s.Length - 1; i >= d; i--)
                s[i] += 0.4f * s[i - d];
            return s;
        }

        /// <summary>Wet, rattling breathing that loops: a slow inhale, a long gurgling exhale.</summary>
        static float[] Breathing(System.Random r)
        {
            var src = Buffer(4f);
            for (int i = 0; i < src.Length; i++)
            {
                float t = i / (float)Rate;
                float inhale = t < 1.5f ? Mathf.Sin(Mathf.PI * t / 1.5f) : 0f;
                float exhale = t > 1.8f && t < 3.8f ? Mathf.Sin(Mathf.PI * (t - 1.8f) / 2f) : 0f;
                float rattle = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 31f * t) * Mathf.PerlinNoise(t * 12f, 2f);
                src[i] = Noise(r) * (inhale * 0.6f + exhale * rattle);
                src[i] += exhale * 0.5f * Mathf.Sin(2f * Mathf.PI * 62f * t + 3f * Mathf.Sin(2f * Mathf.PI * 4f * t));
            }
            var a = BandPass(src, 480f, 1.4f);
            var b = BandPass(src, 1300f, 2.5f);
            for (int i = 0; i < src.Length; i++)
            {
                float t = i / (float)Rate;
                float exhale = t > 1.8f && t < 3.8f ? Mathf.Sin(Mathf.PI * (t - 1.8f) / 2f) : 0f;
                // a sub-growl under the exhale: the chest of something far too big
                float growl = Mathf.Sin(2f * Mathf.PI * 41f * t) * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 23f * t)) * exhale * 0.45f;
                src[i] = (float)System.Math.Tanh((a[i] * 1.2f + b[i] * 0.6f + src[i] * 0.15f) * 3.5f) + growl;
            }
            for (float t = 1.9f; t < 3.6f; t += 0.05f + (float)r.NextDouble() * 0.1f)   // fluid in the throat
                Bubble(src, (int)(t * Rate), 110f + (float)r.NextDouble() * 200f, 0.05f, 0.3f);
            for (int k = 0; k < 6; k++)                                                  // teeth clicking on the inhale
            {
                int at = (int)((0.2f + (float)r.NextDouble() * 1.1f) * Rate);
                for (int i = 0; i < 120 && at + i < src.Length; i++)
                    src[at + i] += Noise(r) * Mathf.Exp(-i / 15f) * 0.6f;
            }
            return src;
        }

        /// <summary>Teeth or bones clicking in uneven bursts that speed up.</summary>
        static float[] Clicks(System.Random r)
        {
            var s = Buffer(1.8f);
            float t = 0.05f, gap = 0.16f;
            while (t < 1.7f)
            {
                int i0 = (int)(t * Rate);
                float pitch = 1800f + (float)r.NextDouble() * 2200f;
                for (int i = 0; i < Rate * 0.03f && i0 + i < s.Length; i++)
                {
                    float tt = i / (float)Rate;
                    s[i0 + i] += (Noise(r) * Mathf.Exp(-tt * 900f) + Mathf.Sin(2f * Mathf.PI * pitch * tt) * Mathf.Exp(-tt * 160f)) * 0.8f;
                }
                gap = Mathf.Max(0.035f, gap * (0.78f + 0.3f * (float)r.NextDouble()));
                t += gap + (r.NextDouble() < 0.15 ? 0.25f : 0f);
            }
            return s;
        }

        /// <summary>One-pole low-pass, cutoff in Hz.</summary>
        static void LowPass(float[] s, float cutoff)
        {
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate), y = 0f;
            for (int i = 0; i < s.Length; i++) { y += a * (s[i] - y); s[i] = y; }
        }

        static float[] Static(System.Random r, float seconds)
        {
            var s = Buffer(seconds);
            for (int i = 0; i < s.Length; i++)
                s[i] = Noise(r) * (0.6f + 0.4f * Mathf.PerlinNoise(i / (float)Rate * 30f, 0f));
            return s;
        }

        static float[] Heartbeat()
        {
            var s = Buffer(1f);
            foreach (float start in new[] { 0f, 0.28f })
            {
                int i0 = (int)(start * Rate);
                for (int i = 0; i < Rate * 0.18f && i0 + i < s.Length; i++)
                {
                    float t = i / (float)Rate;
                    s[i0 + i] += Mathf.Sin(2f * Mathf.PI * 52f * t) * Mathf.Exp(-t * 28f) * (start == 0f ? 1f : 0.7f);
                }
            }
            return s;
        }

        static float[] Drone(System.Random r)
        {
            var s = Buffer(8f);   // loops seamlessly: every frequency fits a whole number of cycles in 8 s
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float lfo = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 0.125f * t);
                s[i] = (Mathf.Sin(2f * Mathf.PI * 41f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 55f * t)
                        + 0.35f * Mathf.Sin(2f * Mathf.PI * 61.25f * t)) * lfo + Noise(r) * 0.05f;
            }
            LowPass(s, 300f);
            return s;
        }

        static float[] Knock(System.Random r)
        {
            var s = Buffer(1.2f);
            foreach (float start in new[] { 0f, 0.35f, 0.62f })
            {
                int i0 = (int)(start * Rate);
                for (int i = 0; i < Rate * 0.12f; i++)
                {
                    float t = i / (float)Rate;
                    s[i0 + i] += (Noise(r) * 0.6f + Mathf.Sin(2f * Mathf.PI * 95f * t)) * Mathf.Exp(-t * 40f);
                }
            }
            LowPass(s, 900f);
            return s;
        }

        static float[] Steps(System.Random r)
        {
            var s = Buffer(2.4f);
            for (int k = 0; k < 4; k++)
            {
                int i0 = (int)((0.1f + k * 0.55f) * Rate);
                for (int i = 0; i < Rate * 0.15f; i++)
                {
                    float t = i / (float)Rate;
                    s[i0 + i] += Noise(r) * Mathf.Exp(-t * 30f) + 0.5f * Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-t * 25f);
                }
            }
            LowPass(s, 600f);
            return s;
        }

        static float[] Whisper(System.Random r)
        {
            var s = Buffer(1.8f);
            float b = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float n = Noise(r);
                b = n - b * 0.6f;   // brighter noise for the hiss
                float env = Mathf.Sin(Mathf.PI * t / 1.8f) * (0.5f + 0.5f * Mathf.Abs(Mathf.Sin(2f * Mathf.PI * 3.2f * t)));
                s[i] = b * env;
            }
            return s;
        }

        static float[] Creak(System.Random r)
        {
            var s = Buffer(1.3f);
            float phase = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float f = Mathf.Lerp(190f, 120f, t / 1.3f) + 15f * Mathf.Sin(2f * Mathf.PI * 7f * t);
                phase += f / Rate;
                float saw = 2f * (phase - Mathf.Floor(phase + 0.5f));
                s[i] = (saw * 0.8f + Noise(r) * 0.2f) * Mathf.Sin(Mathf.PI * t / 1.3f) * (Mathf.PerlinNoise(t * 25f, 3f) > 0.35f ? 1f : 0.3f);
            }
            LowPass(s, 1800f);
            return s;
        }

        /// <summary>A deep, wet growl with a vocal "oh" shape, rattling and distorted.</summary>
        /// <summary>
        /// The creature's growl: a throat dragging air through flesh. Vocal fry (irregular glottal clicks at
        /// 25-55 Hz) through a cavernous "uh", a sub-bass that you feel more than hear, wet bubbling, and a
        /// hiss of breath at the end; it swells, rattles harder in the middle and dies in a gurgle.
        /// </summary>
        static float[] Growl(System.Random r)
        {
            const float len = 2.6f;
            var src = Buffer(len);
            float next = 0f;
            for (int i = 0; i < src.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, t / 0.35f) * Mathf.Exp(-Mathf.Max(0f, t - 1.8f) * 3f);
                if (t >= next)   // a glottal click; the rate wanders and speeds up in the middle
                {
                    float rate = 26f + 22f * Mathf.Sin(Mathf.PI * t / len) + 10f * Mathf.PerlinNoise(t * 6f, 1f);
                    next = t + 1f / rate * (0.7f + 0.6f * (float)r.NextDouble());
                    int n = (int)(0.012f * Rate);
                    float g = env * (0.6f + 0.4f * (float)r.NextDouble());
                    for (int k = 0; k < n && i + k < src.Length; k++)
                        src[i + k] += g * Mathf.Exp(-k / (0.0025f * Rate)) * (k % 2 == 0 ? 1f : -0.6f);
                }
                src[i] += Noise(r) * 0.25f * env;
            }
            var f1 = BandPass(src, 320f, 2.2f);
            var f2 = BandPass(src, 720f, 3f);
            var f3 = BandPass(src, 1500f, 4f);
            var s = new float[src.Length];
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, t / 0.35f) * Mathf.Exp(-Mathf.Max(0f, t - 1.8f) * 3f);
                float sub = Mathf.Sin(2f * Mathf.PI * (36f + 6f * Mathf.Sin(2f * Mathf.PI * 0.8f * t)) * t) * 0.55f * env;
                float hiss = t > 1.6f ? Noise(r) * 0.12f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - 1.6f) / 1.0f)) : 0f;
                s[i] = (float)System.Math.Tanh((f1[i] * 1.3f + f2[i] * 0.8f + f3[i] * 0.35f + src[i] * 0.1f) * 5f) + sub + hiss;
            }
            for (float t = 0.2f; t < len - 0.3f; t += 0.04f + (float)r.NextDouble() * 0.12f)   // wet throat
                Bubble(s, (int)(t * Rate), 120f + (float)r.NextDouble() * 260f, 0.04f, 0.35f);
            LowPass(s, 3200f);
            return s;
        }

        /// <summary>
        /// A short inhuman screech (chase, jumpscares): a sawtooth sliding up to a shriek, ring-modulated by
        /// an inharmonic sine so it never sounds like a throat, shaking at 14 Hz, with a high, hissing edge.
        /// </summary>
        static float[] Screech(System.Random r, float len)
        {
            var s = Buffer(len);
            float p = 0f, p2 = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float f = t < 0.12f ? Mathf.Lerp(700f, 2300f, t / 0.12f) : 2300f - 900f * Mathf.Clamp01((t - 0.12f) / len) + 140f * Mathf.Sin(2f * Mathf.PI * 14f * t);
                float ring = Mathf.Sin(2f * Mathf.PI * f * 1.414f * t);
                float env = Mathf.Min(1f, t / 0.01f) * Mathf.Exp(-Mathf.Max(0f, t - len * 0.45f) * 5f);
                s[i] = (Saw(ref p, f) * ring * 0.8f + Saw(ref p2, f * 0.5f) * 0.3f + Noise(r) * 0.35f) * env;
            }
            var edge = BandPass(s, 3800f, 1.2f);
            var body = BandPass(s, 1500f, 1.5f);
            for (int i = 0; i < s.Length; i++)
                s[i] = (float)System.Math.Tanh((body[i] + edge[i] * 0.8f) * 6f);
            return s;
        }

        /// <summary>The jumpscare hit: a boom, a dissonant cluster stabbed at once, a metallic clang and a hiss.</summary>
        static float[] Sting(System.Random r)
        {
            var s = Buffer(2.2f);
            float[] cluster = { 55f, 58.3f, 110f, 116.5f, 233f, 246.9f, 466f, 493.9f, 932f };
            var ph = new float[cluster.Length];
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float v = Mathf.Sin(2f * Mathf.PI * (45f + 50f * Mathf.Exp(-t * 8f)) * t) * Mathf.Exp(-t * 2.5f) * 1.2f;   // boom
                float c = 0f;
                for (int k = 0; k < cluster.Length; k++)
                    c += Saw(ref ph[k], cluster[k] * (1f + 0.003f * Mathf.Sin(t * 5f + k)));
                v += c / cluster.Length * 1.6f * Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-t * 1.6f);
                foreach (var m in new[] { 1f, 2.76f, 5.4f, 8.93f })                                                       // clang
                    v += Mathf.Sin(2f * Mathf.PI * 523f * m * t) * Mathf.Exp(-t * (3f + m)) * 0.25f / m;
                v += Noise(r) * Mathf.Exp(-t * 12f) * 0.6f;
                s[i] = (float)System.Math.Tanh(v * 2.2f);
            }
            return s;
        }

        /// <summary>A step on stone, marble or tiles: a hard heel click, the toe a moment later, grit under the sole.</summary>
        static float[] StepStone(System.Random r)
        {
            var s = Buffer(0.28f);
            foreach (var (at, g) in new[] { (0f, 1f), (0.055f, 0.45f) })   // heel, then toe
            {
                int i0 = (int)(at * Rate);
                for (int i = 0; i + i0 < s.Length; i++)
                {
                    float t = i / (float)Rate;
                    s[i0 + i] += g * (Noise(r) * Mathf.Exp(-t * 180f) * 1.2f
                                    + Mathf.Sin(2f * Mathf.PI * 1900f * t) * Mathf.Exp(-t * 120f) * 0.3f
                                    + Mathf.Sin(2f * Mathf.PI * 95f * t) * Mathf.Exp(-t * 45f) * 0.5f);
                }
            }
            var grit = BandPass(s, 3500f, 1.2f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                s[i] = s[i] * 0.8f + grit[i] * 0.6f + Noise(r) * 0.08f * Mathf.Exp(-Mathf.Abs(t - 0.08f) * 40f);   // a little sand
            }
            return s;
        }

        /// <summary>A step on grass and dry leaves: a soft thud and a crackle of stems and leaves.</summary>
        static float[] StepGrass(System.Random r)
        {
            var s = Buffer(0.38f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                s[i] = Mathf.Sin(2f * Mathf.PI * 60f * t) * Mathf.Exp(-t * 35f) * 0.6f;               // the soft ground
            }
            for (int k = 0; k < 28; k++)                                                              // crackling
            {
                int at = (int)((0.01f + Mathf.Pow((float)r.NextDouble(), 1.6f) * 0.26f) * Rate);
                float g = 0.2f + 0.4f * (float)r.NextDouble();
                for (int i = 0; i < 70 && at + i < s.Length; i++)
                    s[at + i] += Noise(r) * g * Mathf.Exp(-i / 12f);
            }
            var rustle = new float[s.Length];
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                rustle[i] = Noise(r) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.3f)) * 0.35f;
            }
            rustle = BandPass(rustle, 4200f, 0.9f);
            var crack = BandPass(s, 2600f, 1.1f);
            for (int i = 0; i < s.Length; i++)
                s[i] = crack[i] * 0.9f + rustle[i] + s[i] * 0.25f;
            return s;
        }

        /// <summary>One footstep on the floorboards: a hollow knock, the scuff of the sole and sometimes a creak.</summary>
        static float[] Step(System.Random r)
        {
            var s = Buffer(0.32f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                s[i] = Mathf.Sin(2f * Mathf.PI * (55f + 40f * Mathf.Exp(-t * 40f)) * t) * Mathf.Exp(-t * 28f) * 1.1f
                     + Mathf.Sin(2f * Mathf.PI * 210f * t) * Mathf.Exp(-t * 22f) * 0.35f          // the hollow under the boards
                     + Noise(r) * Mathf.Exp(-t * 32f) * 0.6f
                     + Noise(r) * Mathf.Exp(-Mathf.Abs(t - 0.06f) * 60f) * 0.25f;   // the scuff of the sole
            }
            LowPass(s, 1800f);
            var creak = Buffer(0.32f);
            for (int i = (int)(0.03f * Rate); i < creak.Length; i++)
            {
                float t = i / (float)Rate - 0.03f;
                creak[i] = Mathf.Sin(2f * Mathf.PI * (520f + 90f * t) * t) * Mathf.Exp(-t * 14f) * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 33f * t)) * 0.12f;
            }
            for (int i = 0; i < s.Length; i++) s[i] += creak[i];
            return s;
        }

        /// <summary>A typewriter key: the type bar striking (sharp click), the thunk of the carriage and a tiny ring.</summary>
        static float[] TypeKey(System.Random r)
        {
            var s = Buffer(0.12f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                s[i] = Noise(r) * Mathf.Exp(-t * 900f) * 1.2f
                     + Noise(r) * Mathf.Exp(-t * 70f) * 0.35f
                     + Mathf.Sin(2f * Mathf.PI * 2400f * t) * Mathf.Exp(-t * 90f) * 0.15f;
            }
            var thunk = BandPass(s, 1200f, 1.5f);
            for (int i = 0; i < s.Length; i++) s[i] = s[i] * 0.6f + thunk[i] * 1.2f;
            return s;
        }

        /// <summary>End of a line: the carriage ratchets back and the bell rings.</summary>
        static float[] CarriageReturn(System.Random r)
        {
            var s = Buffer(1.0f);
            for (int k = 0; k < 14; k++)                                                              // ratchet
            {
                int at = (int)((0.02f + k * 0.017f) * Rate);
                for (int i = 0; i < 260 && at + i < s.Length; i++)
                    s[at + i] += Noise(r) * Mathf.Exp(-i / 40f) * 0.5f;
            }
            for (int i = (int)(0.27f * Rate); i < s.Length; i++)                                         // bell
            {
                float t = i / (float)Rate - 0.27f;
                s[i] += (Mathf.Sin(2f * Mathf.PI * 2093f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 5230f * t)) * Mathf.Exp(-t * 4.5f) * 0.6f;
            }
            return s;
        }

        static float[] Collapse(System.Random r)
        {
            var s = Buffer(2.6f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                s[i] = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(80f, 28f, t / 2.6f) * t) * Mathf.Exp(-t * 1.2f)
                       + Noise(r) * 0.5f * Mathf.Exp(-t * 3f);
            }
            LowPass(s, 400f);
            return s;
        }

        static float[] Slam(System.Random r)
        {
            var s = Buffer(1.0f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                s[i] = (Noise(r) + Mathf.Sin(2f * Mathf.PI * 60f * t) * 1.5f) * Mathf.Exp(-t * 9f);
            }
            LowPass(s, 1200f);
            return s;
        }

        static float[] MusicBox()
        {
            // Brahms' lullaby (public domain), plucked-bell timbre, ~12 s
            int[] notes = { 76, 76, 79, 76, 76, 79, 76, 79, 84, 83, 81, 81, 79, 74, 76, 77, 74, 74, 76, 77, 74, 77, 83, 81, 79, 83, 84 };
            float[] beats = { 0.5f, 0.5f, 1.5f, 0.5f, 0.5f, 1.5f, 0.5f, 0.5f, 1, 1, 1, 1, 1, 0.5f, 0.5f, 1, 1, 0.5f, 0.5f, 1.5f, 0.5f, 0.5f, 0.5f, 0.5f, 1, 1, 2 };
            float beat = 0.42f;
            var s = Buffer(beats.Sum() * beat + 1.5f);
            float time = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                float f = 440f * Mathf.Pow(2f, (notes[n] - 69) / 12f);
                int i0 = (int)(time * Rate);
                for (int i = 0; i < Rate * 1.4f && i0 + i < s.Length; i++)
                {
                    float t = i / (float)Rate;
                    s[i0 + i] += (Mathf.Sin(2f * Mathf.PI * f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * f * 3.01f * t)) * Mathf.Exp(-t * 3.5f);
                }
                time += beats[n] * beat;
            }
            return s;
        }

        /// <summary>
        /// The music room's grand piano, decades out of tune: Lucía's lullaby (Brahms, public domain) an octave
        /// lower than the music box, slow, with the left hand's chords; every key a little off and beating against
        /// its second string, one note always sour. Struck-string timbre: stretched overtones that die faster the
        /// higher they are, a felt thump at the attack. ~16 s.
        /// </summary>
        static float[] PianoLullaby(System.Random rng)
        {
            int[] notes = { 76, 76, 79, 76, 76, 79, 76, 79, 84, 83, 81, 81, 79, 74, 76, 77, 74, 74, 76, 77, 74, 77, 83, 81, 79, 83, 84 };
            float[] beats = { 0.5f, 0.5f, 1.5f, 0.5f, 0.5f, 1.5f, 0.5f, 0.5f, 1, 1, 1, 1, 1, 0.5f, 0.5f, 1, 1, 0.5f, 0.5f, 1.5f, 0.5f, 0.5f, 0.5f, 0.5f, 1, 1, 2 };
            float beat = 0.56f;
            float total = beats.Sum() * beat;
            var s = Buffer(total + 3f);
            var offKey = new System.Collections.Generic.Dictionary<int, float>();   // each key's own wrong tuning (cents)
            float Cents(int midi)
            {
                if (!offKey.TryGetValue(midi, out var c))
                    offKey[midi] = c = (float)(rng.NextDouble() * 2.0 - 1.0) * 22f;
                return c;
            }
            int sour = 79;   // this key went badly flat years ago
            void Strike(int midi, float at, float gain, float length)
            {
                float cents = Cents(midi) + (midi == sour ? -70f : 0f);
                float f = 440f * Mathf.Pow(2f, (midi - 69 + cents / 100f) / 12f);
                float beatHz = 1.2f + (float)rng.NextDouble() * 2.5f;   // the two strings disagree
                int i0 = (int)(at * Rate);
                int n = (int)(length * Rate);
                for (int k = 1; k <= 6; k++)
                {
                    float fk = k * f * Mathf.Sqrt(1f + 0.0004f * k * k);
                    if (fk > Rate * 0.45f)
                        break;
                    float amp = gain / Mathf.Pow(k, 1.15f);
                    float decay = 1.1f + 0.7f * k + f / 900f;
                    float w = 2f * Mathf.PI * fk / Rate, w2 = 2f * Mathf.PI * (fk + beatHz) / Rate;
                    for (int i = 0; i < n && i0 + i < s.Length; i++)
                    {
                        float t = i / (float)Rate;
                        float env = Mathf.Exp(-t * decay) * Mathf.Min(1f, t * 400f);
                        s[i0 + i] += amp * env * 0.5f * (Mathf.Sin(w * i) + Mathf.Sin(w2 * i));
                    }
                }
                for (int i = 0; i < Rate * 0.012f && i0 + i < s.Length; i++)   // the hammer's felt
                    s[i0 + i] += gain * 0.25f * Noise(rng) * (1f - i / (Rate * 0.012f));
            }
            float time = 0.1f;
            for (int n = 0; n < notes.Length; n++)
            {
                Strike(notes[n] - 12, time, 1f, 2.6f);
                time += beats[n] * beat;
            }
            // left hand: a low root and its chord at the start of every bar (3/4), I and V of C major
            int[][] chords = { new[] { 36, 48, 52, 55 }, new[] { 43, 47, 50, 55 } };
            int[] plan = { 0, 0, 1, 1, 1, 1, 0, 0, 0, 0 };
            for (int bar = 0; bar * 3 * beat < total && bar < plan.Length; bar++)
            {
                var chord = chords[plan[bar]];
                float at = 0.1f + bar * 3 * beat;
                Strike(chord[0], at, 0.8f, 3.0f);
                for (int c = 1; c < chord.Length; c++)
                    Strike(chord[c], at + beat * (c == 1 ? 1f : 2f) + 0.02f * c, 0.35f, 1.8f);
            }
            return s;
        }

        static float[] Chime()
        {
            var s = Buffer(0.6f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                s[i] = (Mathf.Sin(2f * Mathf.PI * 880f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1320f * t)) * Mathf.Exp(-t * 7f);
            }
            return s;
        }

        // ------------------------------------------------------------------ the kill
        /// <summary>A wet bubble: a short sine that rises in pitch as it pops.</summary>
        static void Bubble(float[] s, int at, float freq, float seconds, float gain)
        {
            float ph = 0f;
            int n = (int)(seconds * Rate);
            for (int i = 0; i < n && at + i < s.Length; i++)
            {
                float t = i / (float)n;
                ph += 2f * Mathf.PI * freq * (1f + 1.5f * t * t) / Rate;
                s[at + i] += Mathf.Sin(ph) * gain * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 4f)) * (1f - t);
            }
        }

        /// <summary>Bone breaking: a burst of sharp clicks.</summary>
        static void Cracks(float[] s, System.Random r, int at, int count, float spread, float gain)
        {
            for (int c = 0; c < count; c++)
            {
                int p = at + (int)(r.NextDouble() * spread * Rate);
                float g = gain * (0.4f + 0.6f * (float)r.NextDouble());
                for (int i = 0; i < 90 && p + i < s.Length; i++)
                    s[p + i] += Noise(r) * g * Mathf.Exp(-i / 14f);
            }
        }

        /// <summary>
        /// A man's voice screaming: hoarse glottal buzz (saw + a rough subharmonic) through "aah" formants,
        /// with pitch, loudness and how much blood is in the throat (gurgle) given over time.
        /// </summary>
        static float[] Voice(System.Random r, float seconds, System.Func<float, float> pitch, System.Func<float, float> loud,
                             System.Func<float, float> blood, float breath = 0.25f)
        {
            var src = Buffer(seconds);
            float p1 = 0f, p2 = 0f;
            for (int i = 0; i < src.Length; i++)
            {
                float t = i / (float)Rate;
                float a = loud(t), g = blood(t);
                float jit = 1f + 0.04f * (Mathf.PerlinNoise(t * 31f, 4.1f) - 0.5f) + 0.025f * Mathf.Sin(2f * Mathf.PI * 6.2f * t);
                float f = pitch(t) * jit;
                float v = Saw(ref p1, f) + 0.35f * Saw(ref p2, f * 0.5f);   // the rasp: half-pitch roughness
                // blood: the voice drowns and flutters
                float gurgle = 1f - g + g * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (24f + 8f * Mathf.PerlinNoise(t * 5f, 2f)) * t));
                src[i] = v * a * gurgle + Noise(r) * a * breath;
            }
            var f1 = BandPass(src, 760f, 4f);
            var f2 = BandPass(src, 1180f, 5f);
            var f3 = BandPass(src, 2550f, 6f);
            var s = new float[src.Length];
            for (int i = 0; i < s.Length; i++)
                s[i] = (float)System.Math.Tanh((f1[i] + f2[i] * 0.75f + f3[i] * 0.45f + src[i] * 0.05f) * 3.2f);
            // bubbles where there is blood
            for (float t = 0f; t < seconds; t += 0.015f + (float)r.NextDouble() * 0.05f)
            {
                float g = blood(t);
                if (r.NextDouble() < g * 0.9f)
                    Bubble(s, (int)(t * Rate), 220f + (float)r.NextDouble() * 520f, 0.02f + (float)r.NextDouble() * 0.03f, 0.35f * g);
            }
            return s;
        }

        static float Seg(float t, float a, float b) => Mathf.Clamp01((t - a) / (b - a));

        /// <summary>
        /// A screaming voice through formants that move: <paramref name="vowel"/> gives (F1, F2, F3) over time,
        /// so the scream can bend from "aah" to "no-o-o". Two detuned throats, a rough period-doubled buzz with
        /// heavy jitter, breath noise through the same mouth, blood gurgling in the throat, hard saturation.
        /// </summary>
        static float[] Shriek(System.Random r, float seconds, System.Func<float, float> pitch, System.Func<float, float> loud,
                              System.Func<float, float> blood, System.Func<float, Vector3> vowel, System.Func<float, float> rasp)
        {
            var s = Buffer(seconds);
            float p1 = 0f, p2 = 0f, p3 = 0f;
            // three state-variable band-passes, one per formant (Chamberlin; cut-offs change every sample)
            var lo = new float[3];
            var bd = new float[3];
            float[] gains = { 1f, 0.8f, 0.5f };
            float[] damp = { 0.22f, 0.16f, 0.12f };
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float a = loud(t), g = blood(t), ra = rasp(t);
                float jit = 1f + 0.06f * ra * (Mathf.PerlinNoise(t * 47f, 4.1f) - 0.5f)
                               + 0.03f * Mathf.Sin(2f * Mathf.PI * 7.3f * t) * (0.5f + ra);
                float f = pitch(t) * jit;
                // glottal buzz: two throats slightly apart, a sub-harmonic growl that comes with the rasp
                float v = Saw(ref p1, f) + 0.7f * Saw(ref p2, f * 1.013f) + 0.55f * ra * Saw(ref p3, f * 0.5f);
                float shimmer = 1f + 0.35f * ra * (Mathf.PerlinNoise(t * 90f, 7.7f) - 0.5f);
                float gurgle = 1f - g + g * (0.45f + 0.55f * Mathf.Sin(2f * Mathf.PI * (21f + 9f * Mathf.PerlinNoise(t * 4f, 2f)) * t));
                float src = v * a * shimmer * gurgle + Noise(r) * a * (0.35f + 0.4f * ra);
                Vector3 fm = vowel(t);
                float outv = 0f;
                for (int k = 0; k < 3; k++)
                {
                    float fc = Mathf.Min(fm[k], Rate / 6.5f);
                    float c = 2f * Mathf.Sin(Mathf.PI * fc / Rate);
                    lo[k] += c * bd[k];
                    float hi = src - lo[k] - damp[k] * bd[k];
                    bd[k] += c * hi;
                    outv += bd[k] * gains[k] * damp[k];
                }
                s[i] = (float)System.Math.Tanh((outv + src * 0.04f) * (2.6f + 2.5f * a));
            }
            for (float t = 0f; t < seconds; t += 0.012f + (float)r.NextDouble() * 0.04f)   // blood bubbling up
            {
                float g = blood(t);
                if (r.NextDouble() < g * 0.95f)
                    Bubble(s, (int)(t * Rate), 200f + (float)r.NextDouble() * 600f, 0.02f + (float)r.NextDouble() * 0.035f, 0.4f * g);
            }
            return s;
        }

        /// <summary>A sharp, panicked inhale (or a wet, whooping one when <paramref name="wet"/>) into <paramref name="s"/>.</summary>
        static void Gasp(float[] s, System.Random r, float at, float length, float gain, bool wet)
        {
            var g = Buffer(length);
            for (int i = 0; i < g.Length; i++)
            {
                float t = i / (float)Rate, k = t / length;
                float env = Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.6f));
                float whoop = wet ? 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 33f * t) : 1f;
                g[i] = Noise(r) * env * whoop;
            }
            var hiss = BandPass(g, wet ? 1300f : 1900f, 1.6f);
            var throat = BandPass(g, wet ? 520f : 900f, 3f);
            int start = (int)(at * Rate);
            for (int i = 0; i < g.Length && start + i < s.Length; i++)
                s[start + i] += (hiss[i] * 1.6f + throat[i] * (wet ? 1.4f : 0.6f)) * gain;
            if (wet)
                for (float t = 0f; t < length; t += 0.03f)
                    Bubble(s, start + (int)(t * Rate), 260f + (float)r.NextDouble() * 400f, 0.025f, 0.35f * gain);
        }

        /// <summary>
        /// Tomás's death, played from the moment the creature rears up (the bite cuts it at about 2.96 s):
        /// a panicked gasp and a cry of terror; at 0.5 s the claw goes in - the breath is punched out, then a
        /// raw, cracking scream of agony; a wet, whooping inhale; a second, higher scream that breaks into a
        /// sobbing "no-o-o" as blood fills his throat; whatever is left is a drowned whimper.
        /// </summary>
        static float[] AgonyScream(System.Random r)
        {
            const float len = 4.2f;
            Vector3 A = new Vector3(820f, 1250f, 2650f), E = new Vector3(620f, 1800f, 2700f),
                    O = new Vector3(560f, 950f, 2600f), U = new Vector3(380f, 820f, 2500f), N = new Vector3(300f, 1500f, 2500f);
            float Pitch(float t)
            {
                if (t < 0.5f) return Mathf.Lerp(330f, 520f, Seg(t, 0.2f, 0.32f));                       // terror
                if (t < 1.75f)                                                                         // agony
                {
                    float p = Mathf.Lerp(380f, 640f, Seg(t, 0.58f, 0.72f)) - 70f * Seg(t, 1.0f, 1.75f);
                    return Mathf.PerlinNoise(t * 5f, 3.3f) < 0.2f ? p * 1.45f : p;                     // the voice cracks up
                }
                if (t < 2.05f) return 300f;
                if (t < 3.3f)                                                                          // "no-o-o", sobbing
                {
                    float sob = 1f + 0.12f * Mathf.Sin(2f * Mathf.PI * 5.5f * t);
                    return Mathf.Lerp(560f, 380f, Seg(t, 2.1f, 3.3f)) * sob * (Mathf.PerlinNoise(t * 7f, 8f) < 0.18f ? 0.55f : 1f);
                }
                return 230f - 40f * Seg(t, 3.3f, 4.2f);
            }
            float Loud(float t)
            {
                if (t < 0.2f) return 0f;
                if (t < 0.47f) return 0.75f * Seg(t, 0.2f, 0.25f);
                if (t < 0.58f) return 0.05f;                                                           // the breath punched out
                if (t < 1.75f) return Mathf.Min(1f, (t - 0.58f) / 0.04f) * (1f - 0.25f * Seg(t, 1.4f, 1.75f));
                if (t < 2.05f) return 0f;
                if (t < 3.3f)
                {
                    float chop = Mathf.Repeat(t - 2.05f, 0.42f) < 0.36f ? 1f : 0.25f;                  // no - o - o
                    return 0.95f * chop * (1f - 0.35f * Seg(t, 2.8f, 3.3f));
                }
                float whimper = Mathf.Repeat(t - 3.3f, 0.3f);
                return 0.35f * (1f - Seg(t, 3.4f, 4.2f)) * (whimper < 0.18f ? Mathf.Sin(Mathf.PI * whimper / 0.18f) : 0f);
            }
            float Blood(float t) => Mathf.Clamp01(0.05f + Seg(t, 0.9f, 1.75f) * 0.35f + Seg(t, 2.05f, 3.4f) * 0.5f);
            float Rasp(float t) => t < 0.5f ? 0.4f : t < 1.75f ? 0.6f + 0.4f * Seg(t, 0.58f, 0.8f) : t < 3.3f ? 0.85f : 1f;
            Vector3 Vowel(float t)
            {
                if (t < 0.5f) return Vector3.Lerp(E, A, Seg(t, 0.25f, 0.45f));
                if (t < 1.75f) return Vector3.Lerp(A, E, Mathf.PerlinNoise(t * 3f, 1.7f) * 0.7f);       // the open mouth twists
                if (t < 3.3f)
                {
                    float ph = Mathf.Repeat(t - 2.05f, 0.42f) / 0.42f;                                // n - o, n - o ...
                    return ph < 0.18f ? Vector3.Lerp(N, O, ph / 0.18f) : Vector3.Lerp(O, U, (ph - 0.18f) * 0.6f);
                }
                return U;
            }
            var s = Shriek(r, len, Pitch, Loud, Blood, Vowel, Rasp);
            Gasp(s, r, 0f, 0.22f, 2.2f, false);       // seeing it rear up
            int hit = (int)(0.5f * Rate);              // the claw: the air punched out of the lungs
            for (int i = 0; i < (int)(0.09f * Rate); i++)
                s[hit + i] += Noise(r) * 1.4f * Mathf.Exp(-i / (float)Rate * 40f);
            Gasp(s, r, 1.76f, 0.3f, 2.4f, true);      // a whooping, bloody breath
            Gasp(s, r, 3.32f, 0.2f, 1.2f, true);
            int d = (int)(0.075f * Rate);              // a little of the hall: the scream comes back off the walls
            for (int i = s.Length - 1; i >= d; i--)
                s[i] += s[i - d] * 0.22f;
            return s;
        }

        /// <summary>After the bite, in the dark: muffled, drowning gurgles and a last breath.</summary>
        static float[] Choking(System.Random r)
        {
            const float len = 2.8f;
            var s = Voice(r, len,
                t => 170f - 50f * Seg(t, 0f, 2.2f),
                t => (1f - Seg(t, 0.3f, 2.2f)) * (Mathf.PerlinNoise(t * 7f, 3f) < 0.35f ? 0.1f : 0.7f),
                t => 0.95f, 0.15f);
            LowPass(s, 900f);   // through the creature's jaws
            for (int i = (int)(2.1f * Rate); i < s.Length; i++)   // the last exhale
            {
                float t = i / (float)Rate - 2.1f;
                s[i] += Noise(r) * 0.25f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t / 0.7f)) * (1f - t / 0.7f);
            }
            return s;
        }

        /// <summary>The claw going in: a dull blow, ribs cracking, a long wet tear.</summary>
        static float[] Impale(System.Random r)
        {
            var s = Buffer(1.3f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                s[i] += Mathf.Sin(2f * Mathf.PI * (48f + 30f * Mathf.Exp(-t * 30f)) * t) * Mathf.Exp(-t * 14f) * 1.4f;   // thump
            }
            Cracks(s, r, (int)(0.01f * Rate), 9, 0.05f, 1.2f);
            var tear = Buffer(1.3f);
            for (int i = 0; i < tear.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Seg(t, 0.02f, 0.06f) * Mathf.Exp(-(t - 0.06f) * 3.2f);
                tear[i] = Noise(r) * env * (0.4f + 0.6f * Mathf.PerlinNoise(t * 40f, 5f));
            }
            var wet = BandPass(tear, 480f, 1.4f);
            var hiss = BandPass(tear, 2100f, 2f);
            for (int i = 0; i < s.Length; i++) s[i] += wet[i] * 2.4f + hiss[i] * 0.5f;
            for (float t = 0.05f; t < 1.0f; t += 0.02f + (float)r.NextDouble() * 0.05f)
                Bubble(s, (int)(t * Rate), 200f + (float)r.NextDouble() * 400f, 0.03f, 0.5f * (1f - t));
            return s;
        }

        /// <summary>The bite: a skull giving way under the jaws, then slow chewing.</summary>
        static float[] Bite(System.Random r)
        {
            var s = Buffer(3.2f);
            for (int i = 0; i < (int)(0.4f * Rate); i++)
            {
                float t = i / (float)Rate;
                s[i] += Mathf.Sin(2f * Mathf.PI * 62f * t) * Mathf.Exp(-t * 12f) * 1.3f;
            }
            Cracks(s, r, 0, 34, 0.16f, 1.4f);
            float[] chews = { 0.7f, 1.15f, 1.6f, 2.1f, 2.65f };
            for (int c = 0; c < chews.Length; c++)
            {
                int at = (int)(chews[c] * Rate);
                float g = 0.75f - c * 0.11f;
                Cracks(s, r, at, 7, 0.08f, g);
                for (int i = 0; i < (int)(0.22f * Rate) && at + i < s.Length; i++)   // squelch
                {
                    float t = i / (float)Rate;
                    s[at + i] += Noise(r) * g * 0.6f * Mathf.Sin(Mathf.PI * t / 0.22f);
                }
                for (int b = 0; b < 4; b++)
                    Bubble(s, at + (int)(r.NextDouble() * 0.2f * Rate), 250f + (float)r.NextDouble() * 300f, 0.03f, g * 0.6f);
            }
            LowPass(s, 2600f);   // heard from inside, not from across a room
            return s;
        }

        static float Sum(this float[] a)
        {
            float t = 0f;
            foreach (var v in a) t += v;
            return t;
        }
    }
}
