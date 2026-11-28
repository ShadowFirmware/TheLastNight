using System;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Threat level = story objects recovered (0..6). Each level has its own appearance, chase and
    /// environment settings; level 6 starts the final event.
    /// </summary>
    public class ThreatManager : MonoBehaviour
    {
        [Serializable]
        public class LevelSettings
        {
            [Tooltip("Seconds between monster appearances")] public Vector2 appearInterval;
            [Tooltip("Distance from the player where it appears")] public Vector2 appearDistance;
            [Tooltip("Seconds the player can look at it before it vanishes (or attacks)")] public float lookTime;
            [Tooltip("Chance that being seen or approached turns into a chase")] [Range(0, 1)] public float chaseChance;
            [Tooltip("Seconds a chase lasts before it gives up (0 = until it loses you)")] public float chaseDuration;
            public float chaseSpeed;
            [Tooltip("Seconds between environment events (doors, lights, noises); 0 = none")] public Vector2 environmentInterval;
            [Tooltip("Looking at the creature causes static")] public bool staticOnLook;
        }

        public LevelSettings[] levels =
        {
            new LevelSettings { appearInterval = new Vector2(70, 100), appearDistance = new Vector2(16, 26), lookTime = 2.5f, chaseChance = 0f, chaseDuration = 0, chaseSpeed = 0, environmentInterval = Vector2.zero },
            new LevelSettings { appearInterval = new Vector2(50, 75), appearDistance = new Vector2(12, 20), lookTime = 2.0f, chaseChance = 0f, chaseDuration = 0, chaseSpeed = 0, environmentInterval = new Vector2(40, 70) },
            new LevelSettings { appearInterval = new Vector2(40, 60), appearDistance = new Vector2(10, 16), lookTime = 1.8f, chaseChance = 0f, chaseDuration = 0, chaseSpeed = 0, environmentInterval = new Vector2(35, 55), staticOnLook = true },
            new LevelSettings { appearInterval = new Vector2(35, 50), appearDistance = new Vector2(9, 14), lookTime = 1.5f, chaseChance = 0.5f, chaseDuration = 8, chaseSpeed = 3.0f, environmentInterval = new Vector2(30, 45), staticOnLook = true },
            new LevelSettings { appearInterval = new Vector2(25, 40), appearDistance = new Vector2(6, 11), lookTime = 1.2f, chaseChance = 0.65f, chaseDuration = 12, chaseSpeed = 3.4f, environmentInterval = new Vector2(20, 35), staticOnLook = true },
            new LevelSettings { appearInterval = new Vector2(15, 25), appearDistance = new Vector2(8, 14), lookTime = 1.0f, chaseChance = 0.85f, chaseDuration = 25, chaseSpeed = 3.8f, environmentInterval = new Vector2(15, 28), staticOnLook = true },
            new LevelSettings { appearInterval = new Vector2(6, 10), appearDistance = new Vector2(8, 16), lookTime = 0.8f, chaseChance = 1f, chaseDuration = 0, chaseSpeed = 4.2f, environmentInterval = new Vector2(10, 18), staticOnLook = true },
        };

        public static ThreatManager Instance { get; private set; }
        public static event Action<int> LevelChanged;

        public int Level { get; private set; } = -1;
        /// <summary>
        /// Co-op: how many players are hunted (1 alone). Each one makes the creature more aggressive: it comes
        /// N times as often, chases N times as long, gets a roll per player to turn a sighting into a chase,
        /// shows up a little closer, tolerates being stared at less and runs a bit faster (capped, so a sprint
        /// can still save you). Alone everything stays as designed.
        /// </summary>
        public static float Aggression { get; private set; } = 1f;

        public static void SetAggression(float players)
        {
            Aggression = Mathf.Max(1f, players);
            if (Instance != null)
                Instance.scaledFor = -1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Aggression = 1f;

        LevelSettings scaled;
        int scaledFor = -1;
        float scaledAggression;

        public LevelSettings Current
        {
            get
            {
                var basis = levels[Mathf.Clamp(Level, 0, levels.Length - 1)];
                if (Aggression <= 1f)
                    return basis;
                if (scaledFor != Level || scaledAggression != Aggression)
                {
                    float a = Aggression, extra = a - 1f;
                    scaled = new LevelSettings
                    {
                        appearInterval = basis.appearInterval / a,
                        appearDistance = basis.appearDistance * Mathf.Max(0.7f, 1f - 0.1f * extra),
                        lookTime = basis.lookTime / (1f + 0.25f * extra),
                        chaseChance = 1f - Mathf.Pow(1f - basis.chaseChance, a),
                        chaseDuration = basis.chaseDuration * a,
                        chaseSpeed = basis.chaseSpeed > 0f ? Mathf.Min(basis.chaseSpeed * (1f + 0.08f * extra), 4.8f) : 0f,
                        environmentInterval = basis.environmentInterval / Mathf.Sqrt(a),
                        staticOnLook = basis.staticOnLook,
                    };
                    scaledFor = Level;
                    scaledAggression = a;
                }
                return scaled;
            }
        }
        public bool FinalEvent => Level >= GameState.MainObjects;

        void Awake()
        {
            Instance = this;
        }

        /// <summary>
        /// A memory was taken: the creature screams through the house, the image tears and the flashlight
        /// stutters, and soon after it comes for the player (MonsterSpawnManager.Provoke).
        /// </summary>
        void Enrage(int level)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Scream(Mathf.Lerp(0.75f, 1f, level / (float)GameState.MainObjects));
            if (ScreenEffects.Instance != null)
            {
                ScreenEffects.Instance.StaticBurst(0.55f + level * 0.05f, 2.2f);
                ScreenEffects.Instance.Pulse(0.5f);
            }
            if (FlashlightController.Instance != null)
                FlashlightController.Instance.Fail(0.8f);
            if (SanitySystem.Instance != null)
                SanitySystem.Instance.Change(-6f);
            if (MonsterSpawnManager.Instance != null)
                MonsterSpawnManager.Instance.Provoke(level);
        }

        /// <summary>Adopt the current level without announcing it (loading a saved run).</summary>
        public void SyncSilently()
        {
            Level = Mathf.Clamp(GameState.Instance.Objects.Count, 0, GameState.MainObjects);
            LevelChanged?.Invoke(Level);
        }

        void Update()
        {
            int level = Mathf.Clamp(GameState.Instance.Objects.Count, 0, GameState.MainObjects);
            if (level == Level)
                return;
            bool first = Level < 0;
            Level = level;
            LevelChanged?.Invoke(level);
            if (!first && level > 0)
            {
                var lines = StoryDatabase.Data.amenaza;
                if (lines != null && level < lines.Length && UIManager.Instance != null)
                    UIManager.Instance.Message(lines[level], 6f);
                Enrage(level);
            }
        }
    }
}
