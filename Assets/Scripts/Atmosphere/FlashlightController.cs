using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// The flashlight stays on (design doc §7) but stutters when the creature is close, and goes dark
    /// while the player hides.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class FlashlightController : MonoBehaviour
    {
        [Tooltip("Static level from which the flashlight starts failing")]
        public float failFrom = 0.6f;

        /// <summary>The local player's (each player carries its own).</summary>
        public static FlashlightController Instance => Players.Local != null ? Players.Local.Flashlight : null;

        [Tooltip("How fast the beam catches up with the view (lower = heavier hand)")]
        public float follow = 10f;

        Light lamp;
        FirstPersonController player;
        Transform view;
        Quaternion aim;
        float baseIntensity, offUntil, nextFlicker;

        void Awake()
        {
            lamp = GetComponent<Light>();
            baseIntensity = lamp.intensity;
            player = GetComponentInParent<FirstPersonController>();
            view = transform.parent;
            aim = transform.rotation;
        }

        void LateUpdate()
        {
            // the beam trails the camera a little, like a hand holding it
            aim = Quaternion.Slerp(aim, view.rotation, 1f - Mathf.Exp(-follow * Time.deltaTime));
            transform.rotation = aim;
        }

        /// <summary>Forced failure (environment events).</summary>
        public void Fail(float seconds) => offUntil = Mathf.Max(offUntil, Time.time + seconds);

        void Update()
        {
            float s = ScreenEffects.Instance != null ? ScreenEffects.Instance.StaticLevel : 0f;
            if (s > failFrom && Time.time > nextFlicker)
            {
                // the closer it is, the more often and longer it cuts out
                float k = Mathf.InverseLerp(failFrom, 1f, s);
                offUntil = Time.time + Random.Range(0.05f, 0.15f + 0.35f * k);
                nextFlicker = offUntil + Random.Range(0.15f, 1.2f - 0.9f * k);
            }
            bool hidden = player != null && player.IsHidden;
            lamp.enabled = !hidden && Time.time >= offUntil;
            lamp.intensity = baseIntensity * (1f - 0.25f * s * Mathf.PerlinNoise(Time.time * 15f, 0f));
        }
    }
}
