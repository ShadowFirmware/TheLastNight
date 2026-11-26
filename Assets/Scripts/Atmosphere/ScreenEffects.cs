using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TheLastNight
{
    /// <summary>
    /// Proximity static and sanity distortion (design doc §7). Static is the creature-distance indicator:
    ///   far: clean · medium: faint noise · close: grain, chromatic aberration · very close: heavy static.
    /// Looking at it and the threat level push it up. Sanity adds lens distortion, desaturation and vignette.
    /// Drives a high-priority runtime Volume plus a noise overlay.
    /// </summary>
    public class ScreenEffects : MonoBehaviour
    {
        public float farDistance = 25f;
        public float veryCloseDistance = 5f;

        public static ScreenEffects Instance { get; private set; }

        /// <summary>0..1, also read by the flashlight and the audio.</summary>
        public float StaticLevel { get; private set; }

        FilmGrain grain;
        ChromaticAberration chroma;
        LensDistortion lens;
        Vignette vignette;
        ColorAdjustments color;
        Texture2D noise;
        float burst, burstUntil, pulse, noiseRefresh;

        void Awake()
        {
            Instance = this;
            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.profile = profile;
            grain = profile.Add<FilmGrain>(true);
            chroma = profile.Add<ChromaticAberration>(true);
            lens = profile.Add<LensDistortion>(true);
            vignette = profile.Add<Vignette>(true);
            color = profile.Add<ColorAdjustments>(true);
            noise = new Texture2D(128, 128, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        }

        /// <summary>Short static spike with no real threat behind it (hallucinations, vanishing creature).</summary>
        public void StaticBurst(float amount, float seconds)
        {
            burst = Mathf.Max(burst, amount);
            burstUntil = Time.time + seconds;
        }

        /// <summary>Brief wobble of the image.</summary>
        public void Pulse(float amount) => pulse = Mathf.Max(pulse, amount);

        void Update()
        {
            float proximity = 0f;
            int threat = ThreatManager.Instance != null ? ThreatManager.Instance.Level : 3;
            foreach (var m in MonsterAI.All)
            {
                if (!m.IsVisible)
                    continue;
                float d = m.DistanceToPlayer;
                float p = 1f - Mathf.InverseLerp(veryCloseDistance, farDistance, d);
                p = p * p;
                if (m.PlayerLooking && threat >= 2)
                    p += 0.25f;
                proximity = Mathf.Max(proximity, p * Mathf.Lerp(0.7f, 1.15f, threat / 6f));
            }
            if (GameManager.Instance != null && GameManager.Instance.Phase == GamePhase.Capture)
                proximity *= 0.15f;   // being killed: its face must be seen, only the bursts (impale) tear the image
            if (Time.time > burstUntil)
                burst = Mathf.MoveTowards(burst, 0f, Time.deltaTime * 2f);
            StaticLevel = Mathf.Clamp01(Mathf.Max(proximity, burst));
            pulse = Mathf.MoveTowards(pulse, 0f, Time.deltaTime * 0.5f);

            float distortion = SanitySystem.Instance == null ? 0f : SanitySystem.Instance.Stage switch
            {
                SanityStage.Estable => 0f,
                SanityStage.Ansiedad => 0.15f,
                SanityStage.Alteracion => 0.35f,
                _ => 0.6f,
            };
            distortion += pulse;

            grain.intensity.Override(0.2f + StaticLevel * 0.8f);
            grain.response.Override(0.3f);
            chroma.intensity.Override(Mathf.Clamp01(StaticLevel * 0.9f + distortion * 0.5f));
            lens.intensity.Override(-distortion * 0.4f * (0.6f + 0.4f * Mathf.Sin(Time.time * 0.7f)));
            vignette.intensity.Override(0.38f + StaticLevel * 0.2f + distortion * 0.2f);
            bool dying = GameManager.Instance != null && GameManager.Instance.Phase == GamePhase.Capture;
            color.saturation.Override(dying ? -5f : -30f - distortion * 45f);   // dying: the blood must stay red
            color.postExposure.Override(-StaticLevel * 0.3f + Settings.Brightness * 0.8f);
        }

        void OnGUI()
        {
            float alpha = StaticLevel * StaticLevel * 0.45f;
            if (alpha < 0.01f)
                return;
            if (Time.unscaledTime > noiseRefresh)
            {
                noiseRefresh = Time.unscaledTime + 0.05f;
                var px = noise.GetPixels32();
                for (int i = 0; i < px.Length; i++)
                {
                    byte v = (byte)Random.Range(0, 256);
                    px[i] = new Color32(v, v, v, 255);
                }
                noise.SetPixels32(px);
                noise.Apply();
            }
            GUI.color = new Color(1, 1, 1, alpha);
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, Screen.width, Screen.height), noise,
                new Rect(Random.value, Random.value, Screen.width / 256f, Screen.height / 256f));
            GUI.color = Color.white;
        }
    }
}
