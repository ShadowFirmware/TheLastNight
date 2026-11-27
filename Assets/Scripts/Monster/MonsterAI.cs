using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace TheLastNight
{
    public enum MonsterState { Oculto, Observando, Acechando, Siguiendo, Persiguiendo, Atacando }

    /// <summary>
    /// Finite state machine for the creature (design doc §6):
    ///   Oculto        not in the world; MonsterSpawnManager decides when it appears.
    ///   Observando    stands far away watching; vanishes if approached or stared at.
    ///   Acechando     shows up closer, briefly; may lunge into a chase at higher threat.
    ///   Siguiendo     moves between rooms with the NavMesh, keeping its distance, pressuring.
    ///   Persiguiendo  chases with the NavMeshAgent.
    ///   Atacando      reached the player: capture sequence.
    /// How long it stays, how close it comes and whether it chases come from ThreatManager.
    /// Without a ThreatManager/MonsterSpawnManager in the scene (the old house) it simply hunts.
    /// Animations are in place; the agent drives the "Velocidad" parameter.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class MonsterAI : MonoBehaviour
    {
        public Transform target;
        public Animator animator;

        [Header("Speeds (m/s)")]
        public float wanderSpeed = 0.9f;
        public float searchSpeed = 2.0f;
        public float chaseSpeed = 4.0f;

        [Header("Senses")]
        public float sightRange = 16f;
        public float sightAngle = 120f;
        public float hearingRange = 4f;
        public float sprintHearingRange = 9f;
        public float eyeHeight = 2.0f;
        public LayerMask sightMask = ~0;

        [Header("Behaviour")]
        public float wanderRadius = 25f;
        public float pounceDuration = 1.1f;
        public float loseTime = 6f;
        public float catchDistance = 2.2f;
        [Tooltip("Getting this close to an observing/stalking creature makes it vanish")]
        public float vanishDistance = 6f;
        public float followDistance = 10f;
        public UnityEvent onCatch;

        [Header("Body")]
        [Tooltip("Height when walking upright; under lower ceilings or door frames it drops to all fours")]
        public float standHeight = 2.5f;
        [Tooltip("Ground speed at which the run cycles' feet don't slide; faster movement speeds the animation up")]
        public float runCycleSpeed = 5.25f;

        public static readonly List<MonsterAI> All = new List<MonsterAI>();

        public MonsterState State { get; private set; } = MonsterState.Oculto;
        public bool IsVisible => State != MonsterState.Oculto;
        public float DistanceToPlayer => target != null ? Vector3.Distance(transform.position, target.position) : float.MaxValue;
        /// <summary>True while the player's camera is pointed at the creature with nothing in between.</summary>
        public bool PlayerLooking { get; private set; }

        static readonly int VelocidadId = Animator.StringToHash("Velocidad");
        static readonly int BipedoId = Animator.StringToHash("Bipedo");
        static readonly int SaltarId = Animator.StringToHash("Saltar");

        NavMeshAgent agent;
        FirstPersonController player;
        Camera view;
        Renderer[] renderers;
        bool standalone;
        float huntUntil = -1f;
        float stateTime, lookTime, lastSeen = -999f, chaseLimit;
        Vector3 lastKnownPosition;
        bool playerWasHidden, sawPlayerHide, pouncing;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
            renderers = GetComponentsInChildren<Renderer>(true);
        }

        /// <summary>
        /// Who it is after: the player nearest to it, kept while it is chasing or attacking (a hunt doesn't
        /// switch prey halfway). Alone there is only one choice. An explicit target set in the scene stays.
        /// </summary>
        void ChooseTarget()
        {
            if (fixedTarget)
                return;
            bool committed = target != null && (State == MonsterState.Persiguiendo || State == MonsterState.Atacando);
            if (committed && Players.All.Count > 0)
                return;
            var best = Players.Nearest(transform.position);
            if (best != null && best.transform != target)
            {
                target = best.transform;
                player = best.Controller;
                view = player.Eye;
            }
        }

        bool fixedTarget;

        void Start()
        {
            fixedTarget = target != null && target.GetComponent<PlayerInteractor>() == null;   // a test dummy, not a player
            if (target != null)
            {
                player = target.GetComponent<FirstPersonController>();
                view = player != null ? player.Eye : null;
            }
            ChooseTarget();
            // the agent starts disabled in the scene: by Start every NavMeshSurface has registered its data
            agent.enabled = true;
            standalone = MonsterSpawnManager.Instance == null || ThreatManager.Instance == null;
            if (standalone)
                Appear(MonsterState.Siguiendo, transform.position);
            else
                Vanish();
        }

        // ------------------------------------------------------------------ public API
        public void Appear(MonsterState state, Vector3 position)
        {
            agent.Warp(position);
            if (target != null)
                FaceInstantly(target.position);
            SetVisible(true);
            lookTime = 0f;
            Enter(state);
        }

        public void Vanish(bool withStatic = false)
        {
            if (withStatic && ScreenEffects.Instance != null)
                ScreenEffects.Instance.StaticBurst(0.8f, 0.6f);
            SetVisible(false);
            agent.isStopped = true;
            Enter(MonsterState.Oculto);
            if (MonsterSpawnManager.Instance != null)
                MonsterSpawnManager.Instance.Cooldown(8f);
        }

        /// <summary>Actively hunt the player (instead of keeping its distance) for a while: it was provoked.</summary>
        public void HuntFor(float seconds) => huntUntil = Mathf.Max(huntUntil, Time.time + seconds);

        /// <summary>Heads for the player and chases on sight: threat 5-6, while provoked, or in the old house.</summary>
        bool IsHunting => standalone || Time.time < huntUntil
                          || (ThreatManager.Instance != null && ThreatManager.Instance.Level >= 5);

        /// <summary>Go and check a noise (used by the spawn manager for the music box and running).</summary>
        public void Investigate(Vector3 position)
        {
            lastKnownPosition = position;
            lastSeen = Time.time;
            if (State == MonsterState.Siguiendo)
                agent.SetDestination(position);
        }

        // ------------------------------------------------------------------ the kill
        /// <summary>Kill animation timeline (clip "Matar", see Tools/Blender/monster_kill_anim.py), seconds.</summary>
        public const float ImpaleTime = 12f / 24f, BiteTime = 71f / 24f, KillLength = 105f / 24f;
        /// <summary>From here until <see cref="LungeTime"/> it holds you up and stares, face to face, jaws opening.</summary>
        public const float StareTime = 23f / 24f, LungeTime = 65f / 24f;
        /// <summary>Distance from the creature's feet to the player's in the kill (model units × scale).</summary>
        public float KillDistance => 0.8f * standHeight;   // standHeight is 1 model unit × the model scale

        static readonly int MatarId = Animator.StringToHash("Matar");
        Transform handBone, headBone, jawBone, faceBone;

        /// <summary>Seconds into the kill animation (0 until the "Matar" state is actually playing).</summary>
        public float KillClock
        {
            get
            {
                var st = animator.GetCurrentAnimatorStateInfo(0);
                return st.IsName("Matar") ? Mathf.Min(st.normalizedTime, 1f) * st.length : 0f;
            }
        }

        /// <summary>The claw that goes through the player.</summary>
        public Transform Hand => handBone;
        /// <summary>Centre of its face (bone "Cara", made by monster_kill_anim.py), where the kill camera looks.</summary>
        public Vector3 Face => faceBone != null ? faceBone.position : Mouth;
        /// <summary>Roughly the centre of the open mouth (the jaw hinge pushed forward along the jaw).</summary>
        public Vector3 Mouth => jawBone != null && headBone != null
            ? jawBone.position + (jawBone.position - headBone.position) * 0.9f
            : transform.position + Vector3.up * standHeight * 0.8f;

        /// <summary>
        /// The final attack: stand in front of the player (at <see cref="KillDistance"/>, where there is room),
        /// face them, and play "Matar": the right claw goes through their chest, then it bites their head.
        /// The AI stops for good; GameManager drives the camera from the bones.
        /// </summary>
        public void Kill(Transform victim)
        {
            if (handBone == null)
            {
                foreach (var t in animator.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Hand.R") handBone = t;
                    else if (t.name == "Head") headBone = t;
                    else if (t.name == "Jaw") jawBone = t;
                    else if (t.name == "Cara") faceBone = t;
                }
            }
            if (agent.enabled && agent.isOnNavMesh)
                agent.isStopped = true;
            agent.enabled = false;            // placed by hand from here on
            enabled = false;
            State = MonsterState.Atacando;
            foreach (var twitch in GetComponentsInChildren<MonsterTwitch>())
                twitch.enabled = false;       // it edits the head after the animation

            Vector3 feet = victim.position;
            Vector3 from = transform.position - feet;
            from.y = 0f;
            if (from.sqrMagnitude < 0.01f)
                from = victim.forward;
            float d = KillDistance;
            // keep the side it came from, unless a wall is in the way: then the first open side
            Vector3 dir = from.normalized;
            for (int i = 0; i < 8; i++)
            {
                var test = Quaternion.Euler(0f, (i % 2 == 0 ? 1 : -1) * 45f * ((i + 1) / 2), 0f) * from.normalized;
                if (!Physics.Raycast(feet + Vector3.up * 1.2f, test, d + 0.4f, sightMask, QueryTriggerInteraction.Ignore))
                {
                    dir = test;
                    break;
                }
            }
            transform.position = feet + dir * d;
            transform.rotation = Quaternion.LookRotation(-dir);
            SetVisible(true);
            animator.speed = 1f;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // the camera reads its bones every frame
            animator.ResetTrigger(SaltarId);
            animator.SetFloat(VelocidadId, 0f);
            animator.SetTrigger(MatarId);
        }

        /// <summary>Stops everything (endings, capture).</summary>
        public void Freeze()
        {
            if (agent.enabled && agent.isOnNavMesh)
                agent.isStopped = true;
            animator.SetFloat(VelocidadId, 0f);
            enabled = false;
        }

        // ------------------------------------------------------------------ state machine
        void Update()
        {
            ChooseTarget();
            if (State == MonsterState.Oculto || GameManager.IsBusy)
            {
                PlayerLooking = false;
                return;
            }
            var settings = ThreatManager.Instance != null ? ThreatManager.Instance.Current : null;
            PlayerLooking = ComputePlayerLooking();
            lookTime = PlayerLooking ? lookTime + Time.deltaTime : Mathf.Max(0f, lookTime - Time.deltaTime);
            float lookLimit = settings != null ? settings.lookTime : 2f;

            bool hidden = player != null && player.IsHidden;
            if (hidden && !playerWasHidden)   // it only knows the hiding place if it was watching
                sawPlayerHide = State == MonsterState.Persiguiendo && Time.time - lastSeen < 0.75f;
            playerWasHidden = hidden;
            bool detects = hidden ? sawPlayerHide : DetectsTarget();
            if (detects)
            {
                lastSeen = Time.time;
                lastKnownPosition = player != null ? player.CatchPoint : target.position;
            }

            switch (State)
            {
                case MonsterState.Observando:
                    agent.isStopped = true;
                    FaceTowards(target.position);
                    if (DistanceToPlayer < vanishDistance || lookTime > lookLimit || (stateTime > 12f && !PlayerLooking))
                        Vanish(settings != null && settings.staticOnLook && PlayerLooking);
                    break;

                case MonsterState.Acechando:
                    agent.isStopped = true;
                    FaceTowards(target.position);
                    bool provoked = DistanceToPlayer < vanishDistance || lookTime > lookLimit;
                    if (provoked && settings != null && Random.value < settings.chaseChance)
                        StartChase();
                    else if (provoked || (stateTime > 7f && !PlayerLooking))
                        Vanish(settings != null && settings.staticOnLook);
                    break;

                case MonsterState.Siguiendo:
                    agent.isStopped = false;
                    agent.speed = standalone ? wanderSpeed : searchSpeed;
                    bool hunting = IsHunting;
                    if (standalone)
                        Wander();
                    else if (hunting)
                        Hunt();
                    else
                        KeepFollowing();
                    if (detects && (hunting || DistanceToPlayer < 5f) || (lookTime > lookLimit && hunting))
                        StartChase();
                    else if (!hunting && lookTime > lookLimit)
                        Vanish(true);
                    else if (!hunting && stateTime > 35f)
                        Vanish();
                    break;

                case MonsterState.Persiguiendo:
                    if (pouncing)
                    {
                        agent.isStopped = true;
                        FaceTowards(lastKnownPosition);
                        if (stateTime >= pounceDuration) { pouncing = false; stateTime = 0f; }
                        break;
                    }
                    agent.isStopped = false;
                    agent.speed = settings != null && settings.chaseSpeed > 0f ? settings.chaseSpeed : chaseSpeed;
                    agent.SetDestination(lastKnownPosition);
                    if (detects && Vector3.Distance(transform.position, lastKnownPosition) < catchDistance)
                        Enter(MonsterState.Atacando);
                    else if (!detects && Time.time - lastSeen > loseTime)
                        LoseTrack();
                    else if (chaseLimit > 0f && stateTime > chaseLimit && DistanceToPlayer > catchDistance * 2f)
                        LoseTrack();
                    break;

                case MonsterState.Atacando:
                    agent.isStopped = true;
                    FaceTowards(target.position);
                    if (stateTime > 0.6f && !GameManager.IsBusy)
                    {
                        onCatch?.Invoke();
                        if (GameManager.Instance != null)
                            GameManager.Instance.CapturePlayer();   // the run ends: it stays, looming over the player
                        else
                        {
                            Debug.Log("El monstruo atrapó al jugador");
                            if (!standalone)
                                Vanish();
                            else
                                Enter(MonsterState.Siguiendo);
                        }
                    }
                    break;
            }
            if (!enabled)   // the catch just started the kill (Kill): the animation is in charge now
                return;
            stateTime += Time.deltaTime;
            UpdateAnimator();
        }

        void Enter(MonsterState next)
        {
            State = next;
            stateTime = 0f;
            if (next == MonsterState.Atacando)
            {
                animator.SetTrigger(SaltarId);
                if (AudioManager.Instance != null)
                    AudioManager.Instance.PlayAt(Sound.Grito, transform.position + Vector3.up * 2f, 1f);   // its roar, as it catches you
            }
        }

        void StartChase()
        {
            if (LuciaVoices.Instance != null && Random.value < 0.6f)   // her voice, through it
                LuciaVoices.Instance.Say(new[] { "donde", "ver", "saludo", "jugar" }[Random.Range(0, 4)], transform.position + Vector3.up * 2f, 1f, true);
            var settings = ThreatManager.Instance != null ? ThreatManager.Instance.Current : null;
            chaseLimit = settings != null ? settings.chaseDuration : 0f;
            lastSeen = Time.time;
            lastKnownPosition = target.position;
            pouncing = true;
            animator.SetTrigger(SaltarId);
            Enter(MonsterState.Persiguiendo);
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayAt(Sound.Grito, transform.position + Vector3.up * 2f, 1f);   // the same roar as when it is enraged
        }

        void LoseTrack()
        {
            if (IsHunting)
                Enter(MonsterState.Siguiendo);
            else
                Vanish();
        }

        void KeepFollowing()
        {
            // stay roughly followDistance away, towards the last place it heard or saw the player
            Vector3 goal = Time.time - lastSeen < 10f ? lastKnownPosition : target.position;
            Vector3 away = transform.position - goal;
            away.y = 0f;
            Vector3 want = goal + (away.sqrMagnitude > 0.01f ? away.normalized : -target.forward) * followDistance;
            if ((!agent.hasPath || agent.remainingDistance < 1f || stateTime % 3f < Time.deltaTime)
                && NavMesh.SamplePosition(want, out var hit, 4f, NavMesh.AllAreas))
                agent.SetDestination(hit.position);
        }

        /// <summary>Active hunt (threat 5-6): heads for the player, through the house, until it sees them.</summary>
        void Hunt()
        {
            if (player != null && player.IsHidden && !sawPlayerHide)
            {
                Wander();   // a good hiding place works even during the hunt
                return;
            }
            if (stateTime % 1f < Time.deltaTime || !agent.hasPath)
                agent.SetDestination(player != null ? player.CatchPoint : target.position);
        }

        void Wander()
        {
            if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance &&
                NavMesh.SamplePosition(transform.position + Random.insideUnitSphere * wanderRadius, out var hit, wanderRadius, NavMesh.AllAreas))
                agent.SetDestination(hit.position);
        }

        // ------------------------------------------------------------------ senses
        bool DetectsTarget()
        {
            if (target == null)
                return false;
            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            Vector3 toTarget = target.position + Vector3.up * 1.4f - eye;
            float distance = toTarget.magnitude;
            float hearing = player == null ? hearingRange
                          : player.IsSprinting ? sprintHearingRange
                          : player.IsCrouching ? hearingRange * 0.5f : hearingRange;
            if (distance < hearing)
                return true;
            if (distance > sightRange || Vector3.Angle(transform.forward, toTarget) > sightAngle * 0.5f)
                return false;
            if (Physics.Raycast(eye, toTarget / distance, out var hit, distance, sightMask, QueryTriggerInteraction.Ignore))
                return hit.transform == target || hit.transform.IsChildOf(target);
            return true;
        }

        bool ComputePlayerLooking()
        {
            if (view == null || (player != null && player.IsHidden))
                return false;
            Vector3 chest = transform.position + Vector3.up * standHeight * 0.6f;
            Vector3 to = chest - view.transform.position;
            if (to.magnitude > 35f || Vector3.Angle(view.transform.forward, to) > 18f)
                return false;
            return !Physics.Raycast(view.transform.position, to.normalized, to.magnitude - 0.5f, sightMask, QueryTriggerInteraction.Ignore);
        }

        // ------------------------------------------------------------------ presentation
        void SetVisible(bool visible)
        {
            foreach (var r in renderers)
                r.enabled = visible;
            animator.enabled = visible;
        }

        void UpdateAnimator()
        {
            float speed = agent.isStopped ? 0f : agent.velocity.magnitude;
            animator.SetFloat(VelocidadId, speed, 0.15f, Time.deltaTime);
            bool upright = State == MonsterState.Observando || State == MonsterState.Siguiendo;
            animator.SetBool(BipedoId, upright && HasHeadroom());
            animator.speed = speed > runCycleSpeed ? speed / runCycleSpeed : 1f;
        }

        bool HasHeadroom()
        {
            Vector3 probe = transform.position + transform.forward * (standHeight * 0.4f) + Vector3.up * 0.5f;
            return !Physics.Raycast(probe, Vector3.up, standHeight - 0.5f, sightMask, QueryTriggerInteraction.Ignore);
        }

        void FaceTowards(Vector3 point)
        {
            Vector3 dir = point - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 6f * Time.deltaTime);
        }

        void FaceInstantly(Vector3 point)
        {
            Vector3 dir = point - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(dir);
        }
    }
}
