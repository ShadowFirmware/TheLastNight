using UnityEngine;

namespace TheLastNight
{
    /// <summary>Failing light bulb: smooth intensity wobble plus occasional short blackouts.</summary>
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        public float minFactor = 0.35f;
        public float wobbleSpeed = 6f;
        public float blackoutChance = 0.25f;

        Light bulb;
        float baseIntensity;
        float seed;

        void Awake()
        {
            bulb = GetComponent<Light>();
            baseIntensity = bulb.intensity;
            seed = Random.value * 100f;
        }

        void Update()
        {
            float wobble = Mathf.Lerp(minFactor, 1f, Mathf.PerlinNoise(seed, Time.time * wobbleSpeed));
            bool blackout = Mathf.PerlinNoise(seed + 17f, Time.time * 0.8f) < blackoutChance * 0.5f
                            && Mathf.PerlinNoise(seed + 3f, Time.time * 20f) > 0.4f;
            bulb.intensity = blackout ? 0f : baseIntensity * wobble;
        }
    }
}
