using UnityEngine;

namespace TheLastNight
{
    // new sounds go at the end: AudioManager overrides are stored by index
    public enum Sound { Estatica, Latido, Ambiente, Golpe, Pasos, Susurro, Rechinido, Grunido, Colapso, CajaMusical, Portazo, Recoger, Grito, Respiracion, Chasquidos }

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
                Sound.Portazo => Slam(rng),
                Sound.Grito => Scream(rng),
                Sound.Respiracion => Breathing(rng),
                Sound.Chasquidos => Clicks(rng),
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
        /// The creature's scream: a cluster of detuned, jittering voices gliding up into a shriek and collapsing,
        /// shaped by throat-like formants, torn by distortion and voice breaks, with a growl an octave below.
        /// </summary>
        static float[] Scream(System.Random r)
        {
            const float len = 3.4f;
            var src = Buffer(len);
            float[] ph = new float[5];
            float[] detune = { 1f, 1.019f, 0.983f, 1.41f, 0.5f };   // a tritone above and an octave below: wrong on purpose
            float[] gain = { 1f, 0.8f, 0.8f, 0.35f, 0.7f };
            for (int i = 0; i < src.Length; i++)
            {
                float t = i / (float)Rate;
                float glide = t < 0.7f ? Mathf.Lerp(330f, 820f, Mathf.SmoothStep(0, 1, t / 0.7f))
                                       : Mathf.Lerp(820f, 260f, Mathf.Pow((t - 0.7f) / (len - 0.7f), 0.7f));
                float jitter = 1f + 0.06f * (Mathf.PerlinNoise(t * 23f, 1.3f) - 0.5f) + 0.035f * Mathf.Sin(2f * Mathf.PI * 7.3f * t);
                float v = 0f;
                for (int k = 0; k < ph.Length; k++)
                    v += Saw(ref ph[k], glide * detune[k] * jitter) * gain[k];
                float env = Mathf.Min(1f, t / 0.05f) * (t > len - 0.9f ? Mathf.Exp(-(t - (len - 0.9f)) * 4f) : 1f);
                float breaks = Mathf.PerlinNoise(t * 9f, 7.7f) < 0.28f ? 0.25f : 1f;   // the voice tearing
                src[i] = v * env * breaks + Noise(r) * 0.35f * env;
            }
            // throat: an "aaah" that turns into "eeeh" as it peaks
            var f1 = BandPass(src, 820f, 4f);
            var f2 = BandPass(src, 1250f, 5f);
            var f3 = BandPass(src, 2800f, 6f);
            var s = new float[src.Length];
            for (int i = 0; i < s.Length; i++)
            {
                float x = f1[i] * 1.0f + f2[i] * 0.8f + f3[i] * 0.6f + src[i] * 0.08f;
                s[i] = (float)System.Math.Tanh(x * 4.5f);   // distortion
            }
            // a second, delayed and lower copy makes it sound bigger than a person
            int d = (int)(0.045f * Rate);
            for (int i = s.Length - 1; i >= d; i--)
                s[i] += 0.5f * s[i - d] * 0.9f;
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
            var a = BandPass(src, 650f, 1.2f);
            var b = BandPass(src, 1600f, 2.5f);
            for (int i = 0; i < src.Length; i++)
                src[i] = (float)System.Math.Tanh((a[i] + b[i] * 0.6f + src[i] * 0.15f) * 3f);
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
        static float[] Growl(System.Random r)
        {
            var src = Buffer(2.2f);
            float p1 = 0f, p2 = 0f;
            for (int i = 0; i < src.Length; i++)
            {
                float t = i / (float)Rate;
                float f = 72f + 18f * Mathf.Sin(2f * Mathf.PI * 0.6f * t) + 10f * (Mathf.PerlinNoise(t * 15f, 4f) - 0.5f);
                float rattle = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 27f * t);
                float env = Mathf.Min(1f, t * 5f) * Mathf.Exp(-Mathf.Max(0f, t - 1.4f) * 3.5f);
                src[i] = (Saw(ref p1, f) + 0.6f * Saw(ref p2, f * 1.007f) + Noise(r) * 0.6f) * rattle * env;
            }
            var a = BandPass(src, 420f, 3f);
            var b = BandPass(src, 900f, 4f);
            for (int i = 0; i < src.Length; i++)
                src[i] = (float)System.Math.Tanh((a[i] + b[i] * 0.5f + src[i] * 0.3f) * 3.5f);
            LowPass(src, 2500f);
            return src;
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

        static float Sum(this float[] a)
        {
            float t = 0f;
            foreach (var v in a) t += v;
            return t;
        }
    }
}
