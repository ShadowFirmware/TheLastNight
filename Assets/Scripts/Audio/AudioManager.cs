using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Plays every game sound. Clips come from <see cref="overrides"/> when assigned (drag your recordings there
    /// in the Inspector), then from a recording in Resources/Sonidos named like the sound, and fall back to
    /// <see cref="ProceduralAudio"/>.
    /// Also runs the tension loops: ambience, proximity static and a heartbeat that rises as sanity falls.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        [Serializable]
        public class Override
        {
            public Sound sound;
            public AudioClip clip;
        }

        [Tooltip("Real recordings that replace the generated placeholder sounds")]
        public Override[] overrides = Array.Empty<Override>();
        [Range(0, 1)] public float ambienceVolume = 0.35f;

        public static AudioManager Instance { get; private set; }

        readonly Dictionary<Sound, AudioClip> cache = new Dictionary<Sound, AudioClip>();
        AudioSource ambience, staticLoop, heartbeat, oneShots, scream;

        void Awake()
        {
            Instance = this;
            ambience = Loop(Sound.Ambiente);
            staticLoop = Loop(Sound.Estatica);
            heartbeat = Loop(Sound.Latido);
            oneShots = gameObject.AddComponent<AudioSource>();

            // the scream rings through the whole house: its own source with a long hall reverb and an echo
            var screamGo = new GameObject("Grito");
            screamGo.transform.SetParent(transform, false);
            scream = screamGo.AddComponent<AudioSource>();
            var reverb = screamGo.AddComponent<AudioReverbFilter>();
            reverb.reverbPreset = AudioReverbPreset.Hallway;
            var echo = screamGo.AddComponent<AudioEchoFilter>();
            echo.delay = 320f;
            echo.decayRatio = 0.35f;
            echo.wetMix = 0.45f;
        }

        /// <summary>The creature's rage scream, heard everywhere in the house.</summary>
        public void Scream(float volume = 1f)
        {
            scream.pitch = UnityEngine.Random.Range(0.92f, 1.05f);
            scream.PlayOneShot(Get(Sound.Grito), volume);
        }

        public AudioClip Get(Sound sound)
        {
            if (cache.TryGetValue(sound, out var clip))
                return clip;
            foreach (var o in overrides)
                if (o.sound == sound && o.clip != null)
                    return cache[sound] = o.clip;
            // a real recording named after the sound (Resources/Sonidos/GritoAgonia.wav...) beats the generated one
            var recorded = Resources.Load<AudioClip>("Sonidos/" + sound);
            return cache[sound] = recorded != null ? recorded : ProceduralAudio.Create(sound);
        }

        public void Play2D(Sound sound, float volume = 1f) => oneShots.PlayOneShot(Get(sound), volume);

        AudioSource varied;

        /// <summary>
        /// A short 2D sound with a slightly different pitch every time (footsteps, typewriter keys), so repeating it
        /// never sounds like a loop.
        /// </summary>
        public void PlayVaried(Sound sound, float volume, float pitchSpread = 0.08f)
        {
            if (varied == null)
            {
                varied = gameObject.AddComponent<AudioSource>();
                varied.ignoreListenerPause = true;   // the typewriter also types on paused screens
            }
            varied.pitch = 1f + UnityEngine.Random.Range(-pitchSpread, pitchSpread);
            varied.PlayOneShot(Get(sound), volume);
        }

        /// <summary>A 2D sound on its own source, so it can be cut off (the protagonist's own voice).</summary>
        public AudioSource Play2DSource(Sound sound, float volume = 1f)
        {
            var go = new GameObject("Voz_" + sound);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = Get(sound);
            src.volume = volume;
            src.spatialBlend = 0f;
            src.Play();
            Destroy(go, src.clip.length + 0.1f);
            return src;
        }

        /// <summary>3D sound at a point, fading with distance.</summary>
        public AudioSource PlayAt(Sound sound, Vector3 position, float volume = 1f)
        {
            var go = new GameObject("Sonido_" + sound);
            go.transform.position = position;
            var src = go.AddComponent<AudioSource>();
            src.clip = Get(sound);
            src.volume = volume;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 2f;
            src.maxDistance = 30f;
            src.Play();
            Destroy(go, src.clip.length + 0.1f);
            return src;
        }

        AudioSource Loop(Sound sound)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = Get(sound);
            src.loop = true;
            src.volume = 0f;
            src.Play();
            return src;
        }

        void Update()
        {
            float s = ScreenEffects.Instance != null ? ScreenEffects.Instance.StaticLevel : 0f;
            float sanity = SanitySystem.Instance != null ? SanitySystem.Instance.Value : 100f;
            // while the player is being killed everything else steps back so his scream is heard
            float duck = GameManager.Instance != null && GameManager.Instance.Phase == GamePhase.Capture ? 0.3f : 1f;
            ambience.volume = Mathf.Lerp(ambience.volume, ambienceVolume * duck, Time.deltaTime * 6f);
            staticLoop.volume = Mathf.Lerp(staticLoop.volume, s * s * 0.6f * duck, Time.deltaTime * 6f);
            float fear = Mathf.Max(Mathf.InverseLerp(70f, 10f, sanity), s);
            heartbeat.volume = Mathf.Lerp(heartbeat.volume, fear * 0.8f * duck, Time.deltaTime * 2f);
            heartbeat.pitch = 0.9f + fear * 0.6f;
        }
    }
}
