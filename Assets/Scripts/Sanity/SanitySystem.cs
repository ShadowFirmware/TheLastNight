using System;
using UnityEngine;

namespace TheLastNight
{
    public enum SanityStage { Estable, Ansiedad, Alteracion, Alucinacion }

    /// <summary>
    /// Sanity 0..100 replaces health (design doc §5). Drops while seeing or being near the creature, after staying
    /// in the dark, and with disturbing events; resources restore it. A little comes back on its own in lit rooms
    /// or while hidden with nothing close, never above <see cref="regenCap"/>; a lit candle restores more.
    /// </summary>
    public class SanitySystem : MonoBehaviour
    {
        [Range(0, 100)] [SerializeField] float value = 100f;

        [Header("Loss per second")]
        public float seeingMonster = 6f;
        public float nearMonster = 2.5f;
        public float nearRadius = 12f;
        public float darkness = 0.6f;
        [Tooltip("Seconds in the dark before it starts to hurt")] public float darknessDelay = 20f;

        [Header("Recovery")]
        public float regenInLight = 0.4f;
        public float regenCap = 60f;

        public static SanitySystem Instance { get; private set; }
        public static event Action<SanityStage> StageChanged;

        public float Value
        {
            get => value;
            set => this.value = Mathf.Clamp(value, 0f, 100f);
        }

        public SanityStage Stage => value > 70 ? SanityStage.Estable : value > 40 ? SanityStage.Ansiedad
                                  : value > 20 ? SanityStage.Alteracion : SanityStage.Alucinacion;

        public string StageName => Stage switch
        {
            SanityStage.Estable => "estable",
            SanityStage.Ansiedad => "ansiedad",
            SanityStage.Alteracion => "alteración",
            _ => "alucinación",
        };

        /// <summary>True when no room light reaches the player (the flashlight doesn't count).</summary>
        public bool InDarkness { get; private set; }

        FirstPersonController player;
        SanityStage lastStage;
        float lossMultiplier = 1f, multiplierUntil, darkTime, recoverRate, recoverUntil, lightCheck, candleRecover;
        Light flame;

        void Awake()
        {
            Instance = this;
            player = GetComponent<FirstPersonController>();
        }

        /// <summary>Instant change: positive restores, negative hurts (scaled by an active candle).</summary>
        public void Change(float amount) => Value += amount < 0 ? amount * LossMultiplier : amount;

        /// <summary>Candle: losses are multiplied by <paramref name="multiplier"/> for a while.</summary>
        public void ReduceLosses(float multiplier, float seconds)
        {
            lossMultiplier = multiplier;
            multiplierUntil = Time.time + seconds;
        }

        /// <summary>
        /// A candle lit from the inventory: a flame in the hand for <paramref name="seconds"/>; sanity comes back at
        /// <paramref name="perSecond"/> (also while hidden) and losses are multiplied by <paramref name="lossFactor"/>.
        /// </summary>
        public void LightCandle(float seconds, float perSecond, float lossFactor)
        {
            ReduceLosses(lossFactor, seconds);
            candleRecover = perSecond;
            if (flame == null)
            {
                var cam = FirstPersonController.View != null ? FirstPersonController.View.transform : transform;
                flame = new GameObject("Llama_Vela").AddComponent<Light>();
                flame.transform.SetParent(cam, false);
                flame.transform.localPosition = new Vector3(0.28f, -0.3f, 0.45f);
                flame.type = LightType.Point;
                flame.color = new Color(1f, 0.68f, 0.35f);
                flame.range = 5f;
                flame.shadows = LightShadows.None;
            }
            flame.enabled = true;
        }

        /// <summary>Seconds left on the lit candle (0 when none).</summary>
        public float CandleLeft => Mathf.Max(0f, multiplierUntil - Time.time);

        /// <summary>Music box: restores <paramref name="perSecond"/> while it lasts.</summary>
        public void RecoverOverTime(float perSecond, float seconds)
        {
            recoverRate = perSecond;
            recoverUntil = Time.time + seconds;
        }

        public bool CandleActive => Time.time < multiplierUntil;
        float LossMultiplier => CandleActive ? lossMultiplier : 1f;

        void Update()
        {
            if (GameManager.IsBusy || Time.timeScale == 0f)
                return;
            float dt = Time.deltaTime;
            float loss = 0f;

            foreach (var m in MonsterAI.All)
            {
                if (!m.IsVisible)
                    continue;
                if (m.PlayerLooking)
                    loss += seeingMonster;
                float d = m.DistanceToPlayer;
                if (d < nearRadius)
                    loss += nearMonster * (1f - d / nearRadius);
            }

            if (Time.time >= lightCheck)
            {
                lightCheck = Time.time + 0.5f;
                InDarkness = EnvironmentManager.Instance != null && !EnvironmentManager.Instance.IsLit(transform.position + Vector3.up * 1.2f);
            }
            darkTime = InDarkness && !player.IsHidden ? darkTime + dt : 0f;
            if (darkTime > darknessDelay)
                loss += darkness;

            if (loss > 0f)
                Value -= loss * LossMultiplier * dt;
            else if ((!InDarkness || player.IsHidden) && value < regenCap)   // a lit room, or safe in a hiding place
                Value += regenInLight * dt;
            if (CandleActive)
                Value += candleRecover * dt;
            if (flame != null)
            {
                float left = CandleLeft;
                flame.enabled = left > 0f;
                // flickers, and gutters out over the last seconds
                flame.intensity = Mathf.Clamp01(left / 6f) * (1.4f + Mathf.PerlinNoise(Time.time * 7f, 0.3f) * 0.6f);
            }
            if (Time.time < recoverUntil)
                Value += recoverRate * dt;
            if (value <= 0f && GameManager.Instance != null)
            {
                GameManager.Instance.SanityCollapse();
                return;
            }

            var stage = Stage;
            if (stage != lastStage)
            {
                lastStage = stage;
                StageChanged?.Invoke(stage);
            }
        }
    }
}
