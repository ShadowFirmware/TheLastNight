using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastNight
{
    /// <summary>
    /// Decides when and where the creature shows up, using the "Aparicion__*" points placed in every room.
    /// Appearances happen out of the player's view; NavMesh movement is only used once it follows or chases.
    /// </summary>
    public class MonsterSpawnManager : MonoBehaviour
    {
        public MonsterAI monster;
        public List<Transform> points = new List<Transform>();
        [Tooltip("Seconds of calm at the start of a run")] public float initialGrace = 30f;

        public static MonsterSpawnManager Instance { get; private set; }

        float nextAppearance;

        /// <summary>
        /// Whom an appearance is about: its current prey, or the player nearest to it (alone: always you).
        /// In co-op the host decides for everyone: the creature turns up near someone in the group.
        /// </summary>
        IPrey Focus
        {
            get
            {
                var p = monster != null ? monster.Target : null;
                if (p != null && !p.Caught)
                    return p;
                return Prey.Nearest(monster != null ? monster.transform.position : Vector3.zero);
            }
        }
        float provokeAt = -1f;
        int provokedLevel;

        void Awake()
        {
            Instance = this;
        }

        void OnEnable() => GameEvents.Noise += OnNoise;
        void OnDisable() => GameEvents.Noise -= OnNoise;

        void Start()
        {
            nextAppearance = Time.time + initialGrace;
        }

        /// <summary>Delay the next appearance (after a capture or a chase).</summary>
        public void Cooldown(float seconds) => nextAppearance = Mathf.Max(nextAppearance, Time.time + seconds);

        /// <summary>
        /// The player took a memory: a few seconds after the scream the creature comes. Up to threat 2 it shows
        /// itself close by; from 3 on it hunts the player for a while and chases on sight.
        /// </summary>
        public void Provoke(int level)
        {
            provokedLevel = level;
            provokeAt = Time.time + Random.Range(3f, 6f);
        }

        void UpdateProvoked()
        {
            if (provokeAt < 0f || Time.time < provokeAt || GameManager.IsBusy)
                return;
            bool hunt = provokedLevel >= 3;
            if (monster.IsVisible)
            {
                if (hunt) monster.HuntFor(30f);
                provokeAt = -1f;
                return;
            }
            var mode = hunt ? MonsterState.Siguiendo : MonsterState.Acechando;
            var focus = Focus;
            if (focus == null)
                return;
            bool found = hunt ? TryFindPoint(focus.Body.position, 12f, 26f, false, out var point)
                              : TryFindPoint(focus.Body.position, 6f, 14f, true, out point);
            if (!found)
            {
                provokeAt = Time.time + 2f;   // nowhere suitable yet: try again shortly
                return;
            }
            provokeAt = -1f;
            monster.Appear(mode, point);
            if (hunt)
                monster.HuntFor(30f);
        }

        void Update()
        {
            if (monster == null)
                return;
            UpdateProvoked();
            if (monster.State != MonsterState.Oculto || GameManager.IsBusy || Time.time < nextAppearance)
                return;
            var t = ThreatManager.Instance;
            var settings = t.Current;
            nextAppearance = Time.time + Random.Range(settings.appearInterval.x, settings.appearInterval.y);

            MonsterState mode = t.Level switch
            {
                0 => MonsterState.Observando,
                1 or 2 => Random.value < 0.5f ? MonsterState.Observando : MonsterState.Acechando,
                3 or 4 => Random.value < 0.3f ? MonsterState.Observando : MonsterState.Acechando,
                _ => MonsterState.Siguiendo,
            };
            bool needSight = mode != MonsterState.Siguiendo;
            var who = Focus;
            if (who == null)
                return;
            if (TryFindPoint(who.Body.position, settings.appearDistance.x, settings.appearDistance.y, needSight, out var point))
                monster.Appear(mode, point);
            else
                nextAppearance = Time.time + 5f;   // nothing suitable right now; try again soon
        }

        void OnNoise(Vector3 position, float radius)
        {
            // a loud noise (music box, running) draws a hidden creature towards it from level 1 on
            if (monster == null || monster.State != MonsterState.Oculto || ThreatManager.Instance.Level < 1 || GameManager.IsBusy)
                return;
            var heard = Prey.Nearest(position);   // only if someone is near the noise
            if (heard == null || Vector3.Distance(position, heard.Body.position) > radius)
                return;
            if (TryFindPoint(position, 8f, 16f, false, out var point))
            {
                monster.Appear(MonsterState.Siguiendo, point);
                monster.Investigate(position);
            }
        }

        public bool TryFindPoint(Vector3 around, float minDistance, float maxDistance, bool needSightOfPlayer, out Vector3 result)
        {
            foreach (var p in points.OrderBy(_ => Random.value))
            {
                if (!NavMesh.SamplePosition(p.position, out var hit, 2f, NavMesh.AllAreas))
                    continue;
                Vector3 pos = hit.position;
                float d = Vector3.Distance(Flat(pos), Flat(around));
                if (d < minDistance || d > maxDistance || Mathf.Abs(pos.y - around.y) > 2.5f)
                    continue;
                if (Prey.AnyoneSees(pos + Vector3.up))   // never in front of anyone's eyes
                    continue;
                if (needSightOfPlayer && !HasLineOfSight(pos + Vector3.up * 2f, EyeNear(around)))
                    continue;
                result = pos;
                return true;
            }
            result = default;
            return false;
        }

        /// <summary>The eyes of the player standing at <paramref name="around"/> (the one it should be seen by).</summary>
        static Vector3 EyeNear(Vector3 around)
        {
            var p = Prey.Nearest(around);
            return p != null ? p.EyePosition : around + Vector3.up * 1.6f;
        }

        static bool HasLineOfSight(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            // stop short of the end point so the player's own capsule doesn't count as an obstacle
            return !Physics.Raycast(a, d.normalized, d.magnitude - 0.5f, ~0, QueryTriggerInteraction.Ignore);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
