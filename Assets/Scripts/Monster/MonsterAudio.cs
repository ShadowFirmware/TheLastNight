using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// The creature's voice while it is in the world: rattling breath that gets faster and louder in a chase,
    /// and clicks and growls at uneven intervals. All 3D, so you hear where it is before you see it.
    /// </summary>
    public class MonsterAudio : MonoBehaviour
    {
        public MonsterAI ai;
        public float breathVolume = 0.8f;
        public Vector2 vocalInterval = new Vector2(3f, 8f);

        AudioSource breath;
        float nextVocal;

        void Start()
        {
            if (ai == null)
                ai = GetComponent<MonsterAI>();
            breath = gameObject.AddComponent<AudioSource>();
            breath.clip = AudioManager.Instance != null ? AudioManager.Instance.Get(Sound.Respiracion) : null;
            breath.loop = true;
            breath.spatialBlend = 1f;
            breath.rolloffMode = AudioRolloffMode.Logarithmic;
            breath.minDistance = 2.5f;
            breath.maxDistance = 30f;
            breath.volume = 0f;
            if (breath.clip != null)
                breath.Play();
        }

        void Update()
        {
            if (breath == null || ai == null)
                return;
            bool chasing = ai.State == MonsterState.Persiguiendo || ai.State == MonsterState.Atacando;
            float target = ai.IsVisible ? (chasing ? 1f : 0.7f) * breathVolume : 0f;
            if (GameManager.Instance != null && GameManager.Instance.Phase == GamePhase.Capture)
                target *= 0.25f;   // killing the player: his scream must be heard over its breathing
            breath.volume = Mathf.MoveTowards(breath.volume, target, Time.deltaTime * 1.5f);
            breath.pitch = Mathf.Lerp(breath.pitch, chasing ? 1.25f : 0.95f, Time.deltaTime * 2f);

            if (!ai.IsVisible || GameManager.IsBusy || Time.time < nextVocal || AudioManager.Instance == null)
                return;
            float scale = chasing ? 0.45f : 1f;
            nextVocal = Time.time + Random.Range(vocalInterval.x, vocalInterval.y) * scale;
            float roll = Random.value;
            var sound = roll < 0.45f ? Sound.Chasquidos : Sound.Grunido;
            AudioManager.Instance.PlayAt(sound, transform.position + Vector3.up * 2f, chasing ? 1f : 0.75f);
        }
    }
}
