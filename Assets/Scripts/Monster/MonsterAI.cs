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
        /// <summary>True while its prey's eyes are on the creature with nothing in between.</summary>
        public bool PlayerLooking { get; private set; }

        /// <summary>
        /// The player at THIS computer: how far the creature is and whether they are looking at it (sanity, the
        /// screen's static). Alone it is the same as its prey; in co-op it may be hunting someone else.
        /// </summary>
        public float DistanceToLocal => Players.LocalTransform != null ? Vector3.Distance(transform.position, Players.LocalTransform.position) : float.MaxValue;
        public bool LocalLooking { get; private set; }

        /// <summary>Who it is after (null when nobody is in play).</summary>
        public IPrey Target => prey;

        static readonly int VelocidadId = Animator.StringToHash("Velocidad");
        static readonly int BipedoId = Animator.StringToHash("Bipedo");
        static readonly int SaltarId = Animator.StringToHash("Saltar");

        NavMeshAgent agent;
        IPrey prey;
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
            if (prey is Object gone && gone == null)   // co-op: that player left the room
            {
                prey = null;
                target = null;
            }
            bool committed = prey != null && !prey.Caught && (State == MonsterState.Persiguiendo || State == MonsterState.Atacando);
            if (committed)
                return;
            var best = Prey.Nearest(transform.position);
            if (best != null && best != prey)
            {
                prey = best;
                target = best.Body;
            }
        }

        bool fixedTarget;

        void Start()
        {
            fixedTarget = target != null && target.GetComponent<PlayerInteractor>() == null;   // a test dummy, not a player
            if (target != null)
                prey = target.GetComponent<IPrey>();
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
        public void HuntFor(float seconds) => huntUntil = Mathf.Max(huntUntil, Time.time + seconds * ThreatManager.Aggression);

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
            PrepareKill();
            if (IsPuppet)
                puppetKilling = true;         // a guest being killed: its own copy plays it, the host's stream waits
            else
                enabled = false;
            State = MonsterState.Atacando;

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

        void PrepareKill()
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
            foreach (var twitch in GetComponentsInChildren<MonsterTwitch>())
                twitch.enabled = false;       // it edits the head after the animation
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
            if (IsPuppet)
            {
                UpdatePuppet();
                return;
            }
            ChooseTarget();
            if (State == MonsterState.Oculto || GameManager.IsBusy)
            {
                PlayerLooking = LocalLooking = false;
                return;
            }
            LocalLooking = SeenByLocal();
            var settings = ThreatManager.Instance != null ? ThreatManager.Instance.Current : null;
            PlayerLooking = ComputePlayerLooking();
            lookTime = PlayerLooking ? lookTime + Time.deltaTime : Mathf.Max(0f, lookTime - Time.deltaTime);
            float lookLimit = settings != null ? settings.lookTime : 2f;

            bool hidden = prey != null && prey.IsHidden;
            if (hidden && !playerWasHidden)   // it only knows the hiding place if it was watching
                sawPlayerHide = State == MonsterState.Persiguiendo && Time.time - lastSeen < 0.75f;
            playerWasHidden = hidden;
            bool detects = hidden ? sawPlayerHide : DetectsTarget();
            if (detects)
            {
                lastSeen = Time.time;
                lastKnownPosition = prey != null ? prey.CatchPoint : target.position;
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
                        if (Session.IsOnline && prey != null)
                            CoopCapture.HostCatch(this, prey);       // co-op: they end up in a cell, the others play on
                        else if (GameManager.Instance != null)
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
                MonsterNet.HostJumpAndRoar(this);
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
            MonsterNet.HostJumpAndRoar(this);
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
            if (prey != null && prey.IsHidden && !sawPlayerHide)
            {
                Wander();   // a good hiding place works even during the hunt
                return;
            }
            if (stateTime % 1f < Time.deltaTime || !agent.hasPath)
                agent.SetDestination(prey != null ? prey.CatchPoint : target.position);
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
            float hearing = prey == null ? hearingRange
                          : prey.IsSprinting ? sprintHearingRange
                          : prey.IsCrouching ? hearingRange * 0.5f : hearingRange;
            if (distance < hearing)
                return true;
            if (distance > sightRange || Vector3.Angle(transform.forward, toTarget) > sightAngle * 0.5f)
                return false;
            // seen when nothing stands in between (a remote player's body has no collider of its own)
            if (Physics.Raycast(eye, toTarget / distance, out var hit, distance, sightMask, QueryTriggerInteraction.Ignore))
                return hit.transform == target || hit.transform.IsChildOf(target) || hit.distance > distance - 0.35f;
            return true;
        }

        bool ComputePlayerLooking() => prey != null && !prey.IsHidden && SeenFrom(prey.EyePosition, prey.EyeForward);

        /// <summary>Is the player at this computer looking at it?</summary>
        bool SeenByLocal()
        {
            var me = Players.LocalController;
            return me != null && !me.IsHidden && SeenFrom(me.EyePosition, me.EyeForward);
        }

        bool SeenFrom(Vector3 eye, Vector3 forward)
        {
            Vector3 chest = transform.position + Vector3.up * standHeight * 0.6f;
            Vector3 to = chest - eye;
            if (to.magnitude > 35f || Vector3.Angle(forward, to) > 18f)
                return false;
            return !Physics.Raycast(eye, to.normalized, to.magnitude - 0.5f, sightMask, QueryTriggerInteraction.Ignore);
        }

        // ------------------------------------------------------------------ co-op
        /// <summary>
        /// On a guest's computer the creature is only a puppet: the host runs the real one and streams where it
        /// is and what it does (MonsterNet). It still counts as visible, near, looked at... for this player's
        /// sanity, static and sounds.
        /// </summary>
        public bool IsPuppet { get; private set; }

        Vector3 netPosition;
        Quaternion netRotation;
        bool puppetKilling;

        public void BecomePuppet()
        {
            IsPuppet = true;
            if (agent.enabled && agent.isOnNavMesh)
                agent.isStopped = true;
            agent.enabled = false;
            netPosition = transform.position;
            netRotation = transform.rotation;
        }

        /// <summary>
        /// Co-op, on every computer: the more players it hunts, the more monstrous it looks: 10 % bigger per
        /// extra player, its skin darker and redder, its twitches more violent. Alone it is left as it is.
        /// </summary>
        public void MakeMonstrous(int players)
        {
            float extra = Mathf.Clamp(players, 1, 4) - 1f;
            if (extra <= 0f || animator == null)
                return;
            float size = 1f + 0.1f * extra;
            animator.transform.localScale *= size;
            standHeight *= size;      // the kill distance and the headroom checks grow with it
            eyeHeight *= size;
            var tint = Color.Lerp(Color.white, new Color(0.72f, 0.42f, 0.4f), extra / 3f);
            foreach (var r in renderers)
                foreach (var m in r.materials)
                {
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.GetColor("_BaseColor") * tint);
                    else if (m.HasProperty("_Color")) m.SetColor("_Color", m.GetColor("_Color") * tint);
                }
            foreach (var twitch in GetComponentsInChildren<MonsterTwitch>(true))
            {
                twitch.jerkStrength *= 1f + 0.35f * extra;
                twitch.jerkInterval /= 1f + 0.3f * extra;
            }
            Debug.Log($"[Red] criatura para {players} jugadores: tamaño x{size:0.00}");
        }

        /// <summary>Puppet: the host's latest word on where it is and what it is doing.</summary>
        public void ApplyNet(Vector3 position, float yaw, MonsterState state, float speed, bool biped, float animSpeed)
        {
            if (puppetKilling)
                return;
            bool wasVisible = IsVisible;
            State = state;
            netPosition = position;
            netRotation = Quaternion.Euler(0f, yaw, 0f);
            if (IsVisible != wasVisible)
            {
                SetVisible(IsVisible);
                transform.SetPositionAndRotation(netPosition, netRotation);   // appears where it is, no sliding in
            }
            if (!IsVisible)
                return;
            animator.SetFloat(VelocidadId, speed, 0.15f, Time.deltaTime);
            animator.SetBool(BipedoId, biped);
            animator.speed = animSpeed;
        }

        /// <summary>Puppet: it leaps (a chase starts, or it lunges to catch someone).</summary>
        public void NetJump()
        {
            if (!puppetKilling && IsVisible)
                animator.SetTrigger(SaltarId);
        }

        /// <summary>Puppet: it is killing someone else here (seen from outside), at the host's position.</summary>
        public void NetKillAt(Vector3 position, float yaw)
        {
            PrepareKill();
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            SetVisible(true);
            animator.speed = 1f;
            animator.ResetTrigger(SaltarId);
            animator.SetFloat(VelocidadId, 0f);
            animator.SetTrigger(MatarId);
            State = MonsterState.Atacando;
            puppetKilling = true;
        }

        void UpdatePuppet()
        {
            LocalLooking = IsVisible && SeenByLocal();
            PlayerLooking = LocalLooking;
            if (puppetKilling || !IsVisible)
                return;
            float k = 1f - Mathf.Exp(-12f * Time.deltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, netPosition, k), Quaternion.Slerp(transform.rotation, netRotation, k));
        }

        /// <summary>
        /// Co-op: the kill is over and the run goes on: back to its normal self, gone for a while.
        /// (Alone the kill ends the run, so it never comes back from it.)
        /// </summary>
        public void RecoverAfterKill()
        {
            animator.Rebind();
            animator.Update(0f);
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (var twitch in GetComponentsInChildren<MonsterTwitch>())
                twitch.enabled = true;
            puppetKilling = false;
            if (IsPuppet)
            {
                State = MonsterState.Oculto;
                SetVisible(false);
                return;
            }
            enabled = true;
            agent.enabled = true;
            agent.Warp(transform.position);
            Vanish();
            if (MonsterSpawnManager.Instance != null)
                MonsterSpawnManager.Instance.Cooldown(25f);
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
