using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastNight
{
    /// <summary>
    /// Lucía's voice in the house (Resources/Voces/Lucia, made by Tools/Audio): now and then she calls Tomi,
    /// wants to play or giggles from somewhere behind the player, more often as the threat grows and sanity
    /// drops. She also speaks when the player hides, winds the music box or looks at her photo, and through
    /// the creature itself (deeper and torn) when it hunts or catches him. Groups are file names without
    /// "lucia_" and the trailing number: "jugar", "ver", "saludo", "risa"...
    /// </summary>
    public class LuciaVoices : MonoBehaviour
    {
        [Tooltip("Seconds between lines at threat 0 and at threat 6")]
        public Vector2 interval = new Vector2(110f, 32f);
        public float sanityCost = 1.5f;

        public static LuciaVoices Instance { get; private set; }
        public int ClipCount => clips.Length;

        AudioClip[] clips = new AudioClip[0];
        readonly Dictionary<string, AudioClip[]> groups = new Dictionary<string, AudioClip[]>();
        AudioClip last;
        float next;
        float hidingSpokenFor = -1f;

        void Awake()
        {
            Instance = this;
            if (Edition.IsDemo)   // the demo has no voice for her (the TTS placeholders stay out of it; BuildTools leaves the files out)
                return;
            clips = Resources.LoadAll<AudioClip>("Voces/Lucia");
            foreach (var g in clips.GroupBy(c => GroupOf(c.name)))
                groups[g.Key] = g.ToArray();
            next = Time.time + Random.Range(45f, 75f);
        }

        static string GroupOf(string clip)
        {
            string n = clip.StartsWith("lucia_") ? clip.Substring(6) : clip;
            if (n.StartsWith("risa")) return "risa";
            int bar = n.LastIndexOf('_');
            return bar > 0 && char.IsDigit(n[bar + 1]) ? n.Substring(0, bar) : n;
        }

        void Update()
        {
            if (GameManager.IsBusy || clips.Length == 0)
                return;
            var view = FirstPersonController.View;
            var player = view != null ? view.GetComponentInParent<FirstPersonController>() : null;
            if (player == null)
                return;

            // hiding: after a few seconds in there she sometimes knows
            if (player.IsHidden && hidingSpokenFor != player.HiddenSince && Time.time - player.HiddenSince > 4f)
            {
                hidingSpokenFor = player.HiddenSince;
                if (Random.value < 0.35f)
                    Say(Random.value < 0.5f ? "ver" : "jugar", Behind(player, 3f, 6f));
            }

            if (Time.time < next)
                return;
            float level = ThreatManager.Instance != null ? Mathf.Clamp01(ThreatManager.Instance.Level / 6f) : 0f;
            float wait = Mathf.Lerp(interval.x, interval.y, level);
            if (SanitySystem.Instance != null && SanitySystem.Instance.Value < 40f)
                wait *= 0.6f;
            next = Time.time + wait * Random.Range(0.7f, 1.3f);
            var any = clips.Where(c => c != last).ToArray();
            var clip = Random.value < 0.3f && groups.ContainsKey("risa") ? Pick(groups["risa"]) : any[Random.Range(0, any.Length)];
            Play(clip, Behind(player, 6f, 12f), 0.9f, false);
            if (SanitySystem.Instance != null)
                SanitySystem.Instance.Change(-sanityCost);
        }

        /// <summary>A point somewhere behind the player (on the floor if there is one), at child height.</summary>
        static Vector3 Behind(FirstPersonController player, float min, float max)
        {
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * -player.transform.forward;
            Vector3 p = player.transform.position + dir * Random.Range(min, max);
            if (NavMesh.SamplePosition(p, out var hit, 4f, NavMesh.AllAreas))
                p = hit.position;
            return p + Vector3.up * 1.1f;
        }

        AudioClip Pick(AudioClip[] options)
        {
            var c = options.Length > 1 ? options.Where(x => x != last).ElementAt(Random.Range(0, options.Length - 1)) : options[0];
            return c;
        }

        /// <summary>
        /// Say a line of the group at a point (null: right behind the player's ear). distorted: through the
        /// creature, lower and torn. Returns the source, or null when there is no such line.
        /// </summary>
        public AudioSource Say(string group, Vector3? at = null, float volume = 1f, bool distorted = false)
        {
            if (!groups.TryGetValue(group, out var options) || options.Length == 0)
                return null;
            Vector3 pos;
            if (at.HasValue)
                pos = at.Value;
            else
            {
                var view = FirstPersonController.View;
                pos = view != null ? view.transform.position - view.transform.forward * 0.6f + view.transform.right * 0.3f : Vector3.zero;
            }
            return Play(Pick(options), pos, volume, distorted);
        }

        AudioSource Play(AudioClip clip, Vector3 at, float volume, bool distorted)
        {
            last = clip;
            var go = new GameObject("VozLucia_" + clip.name);
            go.transform.position = at;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 2f;
            src.maxDistance = 30f;
            src.dopplerLevel = 0f;
            var reverb = go.AddComponent<AudioReverbFilter>();
            reverb.reverbPreset = AudioReverbPreset.Hallway;
            if (distorted)
            {
                src.pitch = 0.78f;
                go.AddComponent<AudioDistortionFilter>().distortionLevel = 0.45f;
                var low = go.AddComponent<AudioLowPassFilter>();
                low.cutoffFrequency = 2600f;
            }
            src.Play();
            Destroy(go, clip.length / src.pitch + 2f);
            return src;
        }
    }
}
