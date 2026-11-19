using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// The house reacting to the threat level (design doc §6): noises, doors closing on their own, flickering
    /// lights and, from level 4, lights going out. At level 6 half of the house goes dark for good.
    /// Also answers "is this spot lit?" for the sanity system.
    /// </summary>
    public class EnvironmentManager : MonoBehaviour
    {
        public static EnvironmentManager Instance { get; private set; }

        readonly List<Light> roomLights = new List<Light>();
        readonly Dictionary<Light, float> outUntil = new Dictionary<Light, float>();
        Transform player;
        float nextEvent;

        static readonly Sound[] Noises = { Sound.Golpe, Sound.Pasos, Sound.Rechinido, Sound.Susurro };

        void Awake()
        {
            Instance = this;
        }

        void OnEnable() => ThreatManager.LevelChanged += OnLevelChanged;
        void OnDisable() => ThreatManager.LevelChanged -= OnLevelChanged;

        void Start()
        {
            player = FindAnyObjectByType<FirstPersonController>().transform;
            // room bulbs only: not the flashlight, the moon or the little glows on pickups
            roomLights.AddRange(FindObjectsByType<Light>()
                .Where(l => l.type == LightType.Point && l.range > 3f && l.GetComponentInParent<FirstPersonController>() == null));
            nextEvent = Time.time + 40f;
        }

        public bool IsLit(Vector3 point)
        {
            foreach (var l in roomLights)
            {
                if (!l.enabled || l.intensity < 0.3f)
                    continue;
                Vector3 d = point - l.transform.position;
                if (d.magnitude > l.range * 0.8f)
                    continue;
                if (!Physics.Raycast(l.transform.position, d.normalized, d.magnitude - 0.3f, ~0, QueryTriggerInteraction.Ignore))
                    return true;
            }
            return false;
        }

        void OnLevelChanged(int level)
        {
            if (level < GameState.MainObjects)
                return;
            // final event: half the house goes dark
            foreach (var l in roomLights.Where((_, i) => i % 2 == 0))
                LightOut(l, float.MaxValue);
            SlamNearbyDoor(player.position, 30f);
        }

        void Update()
        {
            RestoreLights();
            var t = ThreatManager.Instance;
            if (t == null || GameManager.IsBusy || t.Current.environmentInterval == Vector2.zero || Time.time < nextEvent)
                return;
            var range = t.Current.environmentInterval;
            nextEvent = Time.time + Random.Range(range.x, range.y);

            float r = Random.value;
            Vector3 p = player.position;
            if (t.Level >= 4 && r < 0.3f)
            {
                LightsOut(p, 14f, 12f);
                if (FlashlightController.Instance != null) FlashlightController.Instance.Fail(1.2f);
            }
            else if (r < 0.55f)
                SlamNearbyDoor(p, 14f);
            else if (r < 0.75f)
                FlickerNear(p, 14f, 2.5f);
            else
                NoiseNear(p);
            if (SanitySystem.Instance != null)
                SanitySystem.Instance.Change(-2f);   // disturbing sounds and events
        }

        public void NoiseNear(Vector3 around)
        {
            if (AudioManager.Instance == null)
                return;
            Vector3 dir = Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward;
            AudioManager.Instance.PlayAt(Noises[Random.Range(0, Noises.Length)], around + dir * Random.Range(6f, 14f), 1f);
        }

        /// <summary>Closes an open door near the player that he isn't looking at, with a bang.</summary>
        public void SlamNearbyDoor(Vector3 around, float radius)
        {
            var cam = FirstPersonController.View;
            var door = Door.All
                .Where(d => d.IsOpen && !d.isExit && Vector3.Distance(d.transform.position, around) < radius)
                .Where(d => cam == null || Vector3.Angle(cam.transform.forward, d.transform.position - cam.transform.position) > 50f)
                .OrderBy(_ => Random.value).FirstOrDefault();
            if (door != null)
                door.Slam();
            else
                NoiseNear(around);
        }

        public void FlickerNear(Vector3 around, float radius, float seconds)
        {
            foreach (var l in roomLights.Where(l => Vector3.Distance(l.transform.position, around) < radius))
                StartCoroutine(Flicker(l, seconds));
        }

        System.Collections.IEnumerator Flicker(Light l, float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                l.enabled = Random.value > 0.5f && !outUntil.ContainsKey(l);
                yield return new WaitForSeconds(Random.Range(0.04f, 0.18f));
            }
            l.enabled = !outUntil.ContainsKey(l);
        }

        public void LightsOut(Vector3 around, float radius, float seconds)
        {
            foreach (var l in roomLights.Where(l => Vector3.Distance(l.transform.position, around) < radius))
                LightOut(l, Time.time + seconds);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play2D(Sound.Golpe, 0.4f);
        }

        void LightOut(Light l, float until)
        {
            outUntil[l] = until;
            l.enabled = false;
            if (l.TryGetComponent<LightFlicker>(out var f)) f.enabled = false;
        }

        void RestoreLights()
        {
            if (outUntil.Count == 0)
                return;
            foreach (var l in outUntil.Where(kv => Time.time > kv.Value).Select(kv => kv.Key).ToList())
            {
                outUntil.Remove(l);
                l.enabled = true;
                if (l.TryGetComponent<LightFlicker>(out var f)) f.enabled = true;
            }
        }
    }
}
