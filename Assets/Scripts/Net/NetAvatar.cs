using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// A player's body as the OTHER players see it (co-op only). Every computer keeps its own first-person
    /// player exactly as in single player; this networked stand-in follows it (its owner copies the local
    /// player's position and heading every frame, NetworkTransform sends them, owner-authoritative) and is
    /// hidden on its owner's screen. One per connected player: it is NGO's player prefab, built by
    /// Editor/MultiplayerBuilder into Resources/Red/Avatar (the Mixamo protagonist).
    /// Animation: the speed comes from how fast the body moves on each screen (nothing extra is sent); only
    /// crouching is shared, written by the owner.
    /// </summary>
    public class NetAvatar : NetworkBehaviour, IPrey
    {
        /// <summary>Everyone in the room, in join order.</summary>
        public static readonly List<NetAvatar> All = new List<NetAvatar>();

        [Tooltip("The lamp other players see")]
        public Light lamp;
        [Tooltip("The flashlight in the right hand (the beam follows it)")]
        public Transform lampHolder;
        public Animator animator;
        [Tooltip("The player's speeds (FirstPersonController), to read speed as walk / run")]
        public float walkSpeed = 2.2f, runSpeed = 4.5f, crouchSpeed = 1.1f;

        // what its computer reports (the owner writes them): the host's creature hunts with them (IPrey)
        readonly NetworkVariable<bool> crouching = Owned(false);
        readonly NetworkVariable<bool> hidden = Owned(false);
        readonly NetworkVariable<bool> sprinting = Owned(false);
        readonly NetworkVariable<bool> caught = Owned(false);
        readonly NetworkVariable<Vector3> catchPoint = Owned(Vector3.zero);
        readonly NetworkVariable<Vector3> eyeForward = Owned(Vector3.forward);
        readonly NetworkVariable<float> eyeHeight = Owned(1.6f);
        /// <summary>How fast its player really walks (m/s, from their CharacterController): drives the legs.</summary>
        readonly NetworkVariable<float> moveSpeed = Owned(0f);
        CharacterController ownerBody;
        /// <summary>Round trip to the host in ms, measured BY the host (it sees every connection); 0 = not yet.</summary>
        readonly NetworkVariable<ushort> ping = new NetworkVariable<ushort>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        float nextPing;
        readonly NetworkVariable<Unity.Collections.FixedString64Bytes> playerName = Owned(new Unity.Collections.FixedString64Bytes());

        /// <summary>The name its player chose, or "Jugador N".</summary>
        public string DisplayName
        {
            get
            {
                string n = playerName.Value.ToString().Trim();
                return n.Length > 0 ? n : Loc.F("net.player", Number);
            }
        }

        /// <summary>Where the name floats, just above the head.</summary>
        public Vector3 NameAnchor => transform.position + Vector3.up * (crouching.Value ? 1.45f : 2.0f);
        public bool ShowsBody => !hidden.Value && capture == CaptureShow.None;   // no name over a body being killed

        static NetworkVariable<T> Owned<T>(T value) =>
            new NetworkVariable<T>(value, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // IPrey (a remote player, on the host)
        public Transform Body => transform;
        public Vector3 CatchPoint => catchPoint.Value;
        public bool IsHidden => hidden.Value;
        public bool IsSprinting => sprinting.Value;
        public bool IsCrouching => crouching.Value;
        public Vector3 EyePosition => transform.position + Vector3.up * eyeHeight.Value;
        public Vector3 EyeForward => eyeForward.Value;
        public float EyeFov => Players.LocalView != null ? Players.LocalView.fieldOfView : 70f;
        public bool Caught => caught.Value;
        public bool IsLocal => false;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int CrouchId = Animator.StringToHash("Crouch");
        static readonly int CaughtId = Animator.StringToHash("Caught");

        Renderer[] renderers;

        // ------------------------------------------------------------------ being caught, seen from outside
        enum CaptureShow { None, Playing, Gone }
        CaptureShow capture;
        Vector3 showPos;
        Quaternion showRot;

        /// <summary>
        /// Someone else's screen: this player was just caught. With the creature (<paramref name="monster"/>) the
        /// body follows its kill animation like the victim's camera does: it struggles in front of it, the claw
        /// goes through the chest and lifts it, the bite, and it drops dead to the floor. Without it (sanity gave
        /// out) the body writhes and collapses. It lies there until its player wakes up in the cell.
        /// (The victim's own first-person view is GameManager.KilledBy, unchanged.)
        /// </summary>
        public void PlayCapture(MonsterAI monster)
        {
            if (IsOwner || animator == null || !isActiveAndEnabled)
                return;
            StopAllCoroutines();
            StartCoroutine(CaptureRoutine(monster));
        }

        /// <summary>Tests: what the capture looks like right now (0 none, 1 playing, 2 gone).</summary>
        public int CaptureStage => (int)capture;
        public Vector3 ShownBodyPosition => animator != null ? animator.transform.position : transform.position;
        public Quaternion ShownBodyRotation => animator != null ? animator.transform.rotation : transform.rotation;

        IEnumerator CaptureRoutine(MonsterAI monster)
        {
            Vector3 at = transform.position;
            Quaternion face = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            showPos = at;
            showRot = face;
            capture = CaptureShow.Playing;
            if (monster != null)   // the kill event comes right after the news of the catch
                for (float w = 0f; w < 1.5f && monster.KillClock <= 0f; w += Time.deltaTime)
                    yield return null;
            if (monster != null)
            {
                Vector3 to = monster.transform.position - at;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                    face = Quaternion.LookRotation(to);
                showRot = face;
            }
            animator.speed = 1f;
            animator.Play("Atrapado", 0, 0f);   // recoiling, struggling
            yield return null;
            float clip = Mathf.Max(0.5f, animator.GetCurrentAnimatorStateInfo(0).length);

            Vector3 lyingAt = at;
            if (monster != null && monster.KillClock > 0f)
            {
                var audio = AudioManager.Instance;
                var hand = monster.Hand;
                animator.speed = Mathf.Clamp(clip / (MonsterAI.BiteTime + 0.4f), 0.35f, 1f);   // the struggle lasts until the bite
                while (monster != null && monster.KillClock < MonsterAI.ImpaleTime && monster.KillClock > 0f)
                    yield return null;

                // the claw through the chest: blood, and from here the body hangs from it
                var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                Vector3 wound = chest != null ? chest.position : at + Vector3.up * 1.3f;
                KillGore gore = null;
                if (hand != null)
                {
                    gore = new GameObject("Sangre_Companero").AddComponent<KillGore>();
                    gore.Begin(wound, (Vector3.up * 0.6f - (face * Vector3.forward) * 0.5f).normalized, hand);
                    gore.Spray(1.6f);
                    Destroy(gore.gameObject, 60f);
                }
                if (audio != null)
                    audio.PlayAt(Sound.Desgarro, wound, 0.8f);
                yield return null;
                Vector3 fromHand = hand != null ? at - hand.position : Vector3.zero;
                float nextPulse = Time.time + 0.45f;
                while (monster != null && monster.KillClock > 0f && monster.KillClock < MonsterAI.BiteTime)
                {
                    if (hand != null)   // lifted on the claw, brought to its face
                    {
                        showPos = hand.position + fromHand;
                        showPos.y = Mathf.Max(showPos.y, at.y);
                    }
                    float k = Mathf.InverseLerp(MonsterAI.ImpaleTime, MonsterAI.BiteTime, monster.KillClock);
                    showRot = face * Quaternion.Euler(-8f - 10f * k, 0f, 0f);   // sagging back, weaker and weaker
                    if (gore != null && Time.time >= nextPulse)
                    {
                        nextPulse = Time.time + Mathf.Lerp(0.5f, 0.85f, k);
                        gore.Spray(0.5f + 0.7f * (1f - k));
                    }
                    yield return null;
                }
                // the bite: the head comes off in its jaws; the body drops, blood pumping from the neck
                if (gore != null)
                    gore.Spray(2.5f);
                if (audio != null)
                {
                    audio.PlayAt(Sound.Mordida, showPos + Vector3.up * 1.6f, 1f);
                    audio.PlayAt(Sound.Desgarro, showPos + Vector3.up * 1.6f, 0.9f);
                }
                Behead();
                // dropped and shoved away from the creature, then gravity does the rest
                StartRagdoll((face * Vector3.back) * 1.6f + Vector3.up * 0.6f, monster);
                StartCoroutine(NeckBleeding());
            }
            else
            {
                yield return new WaitForSeconds(Mathf.Min(clip, 1.6f));   // fainting: a moment on their feet, then down
                StartRagdoll((face * Vector3.forward) * 0.4f, null);
            }

            yield return new WaitForSeconds(0.7f);
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayAt(Sound.Colapso, HipsPosition, 0.7f);

            // there until the house takes them (their player wakes up in a cell: a jump in position)
            for (float w = 0f; w < 14f && (transform.position - at).sqrMagnitude < 9f; w += Time.deltaTime)
                yield return null;
            capture = CaptureShow.Gone;
            yield return new WaitForSeconds(0.3f);
            EndCapture();
        }

        // ------------------------------------------------------------------ the limp body (built on the spot)
        readonly List<Component> ragdoll = new List<Component>();
        bool ragdolled;
        Transform head;
        Vector3 headScale = Vector3.one;
        GameObject stump;

        /// <summary>Tests: how high the hips are (the body lying on the floor: low).</summary>
        public Vector3 HipsPosition
        {
            get
            {
                var hips = animator != null ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
                return hips != null ? hips.position : transform.position;
            }
        }
        public bool Headless => head != null && head.localScale.sqrMagnitude < 0.001f;

        /// <summary>No head any more: it went into the jaws. A raw stump where the neck ends.</summary>
        void Behead()
        {
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            var neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            if (head == null)
                return;
            headScale = head.localScale;
            head.localScale = Vector3.zero;   // the hair is skinned to it too: all of it gone
            if (neck != null)
            {
                stump = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(stump.GetComponent<Collider>());
                stump.name = "Cuello";
                stump.transform.SetParent(neck, false);
                stump.transform.position = Vector3.Lerp(neck.position, head.position, 0.6f);
                stump.transform.localScale = Vector3.one * 0.11f / Mathf.Max(0.0001f, neck.lossyScale.x);
                var r = stump.GetComponent<Renderer>();
                var mat = Resources.Load<Material>("Efectos/Sangre");
                if (mat != null)
                    r.sharedMaterial = mat;
                else
                    r.material.color = new Color(0.35f, 0.02f, 0.02f);
            }
        }

        /// <summary>Spurts from the neck while the heart still beats, weaker each time; a pool grows under it.</summary>
        IEnumerator NeckBleeding()
        {
            var neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            if (neck == null)
                yield break;
            var air = new GameObject("Sangre_Cuello").AddComponent<KillGore>();   // the moment it tears
            air.Begin(neck.position, (Vector3.up + Random.insideUnitSphere * 0.3f).normalized, neck);
            air.Spray(2f);
            Destroy(air.gameObject, 60f);
            yield return new WaitForSeconds(0.9f);   // on the floor now
            if (neck == null || capture == CaptureShow.None)
                yield break;
            Vector3 along = head != null ? (head.position - neck.position).normalized : Vector3.up;
            var floor = new GameObject("Sangre_Cuello_Suelo").AddComponent<KillGore>();
            floor.Begin(neck.position + along * 0.08f, (along + Vector3.up * 0.25f).normalized, neck);
            Destroy(floor.gameObject, 60f);
            for (int beat = 0; beat < 9 && capture == CaptureShow.Playing; beat++)
            {
                floor.Spray(1.3f - beat * 0.12f);
                yield return new WaitForSeconds(0.45f + beat * 0.07f);
            }
        }

        /// <summary>
        /// Physics takes the body: capsules and joints on the humanoid's bones (hips, spine, arms, legs), the
        /// animator off. It falls and folds the way a body does. Removed again by <see cref="EndCapture"/>.
        /// </summary>
        void StartRagdoll(Vector3 push, MonsterAI monster)
        {
            if (ragdolled)
                return;
            ragdolled = true;
            animator.speed = 1f;
            var hips = Part(HumanBodyBones.Hips, HumanBodyBones.Spine, 0.15f, 12f, null);
            var spine = Part(HumanBodyBones.Spine, HumanBodyBones.Head, 0.15f, 14f, hips);
            var headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            if (headBone != null && !Headless && spine != null)   // still on: a ball on the chest's body
            {
                var ball = headBone.gameObject.AddComponent<SphereCollider>();
                ball.radius = 0.11f / Mathf.Max(0.0001f, headBone.lossyScale.x);
                ball.center = headBone.InverseTransformPoint(headBone.position + headBone.up * 0.08f);
                ragdoll.Add(ball);
            }
            var armL = Part(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 0.055f, 2.5f, spine);
            Part(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.045f, 2f, armL);
            var armR = Part(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 0.055f, 2.5f, spine);
            Part(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.045f, 2f, armR);
            var legL = Part(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.08f, 7f, hips);
            Part(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.06f, 4f, legL);
            var legR = Part(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.08f, 7f, hips);
            Part(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.06f, 4f, legR);
            animator.enabled = false;   // from here the bones belong to physics
            if (monster != null)        // it lets go: nothing of it should knock the body around
                foreach (var theirs in monster.GetComponentsInChildren<Collider>())
                    foreach (var c in ragdoll)
                        if (c is Collider mine)
                            Physics.IgnoreCollision(theirs, mine);
            foreach (var c in ragdoll)
                if (c is Rigidbody rb)
                    rb.linearVelocity = push;
        }

        /// <summary>One limb: a capsule from this bone to the next, a joint to the parent limb.</summary>
        Rigidbody Part(HumanBodyBones bone, HumanBodyBones toward, float radius, float mass, Rigidbody parent)
        {
            var b = animator.GetBoneTransform(bone);
            var end = animator.GetBoneTransform(toward);
            if (b == null || end == null)
                return null;
            float scale = Mathf.Max(0.0001f, b.lossyScale.x);
            Vector3 local = b.InverseTransformPoint(end.position);   // in the bone's own units
            int axis = Mathf.Abs(local.x) > Mathf.Abs(local.y) ? (Mathf.Abs(local.x) > Mathf.Abs(local.z) ? 0 : 2) : (Mathf.Abs(local.y) > Mathf.Abs(local.z) ? 1 : 2);
            var capsule = b.gameObject.AddComponent<CapsuleCollider>();
            capsule.direction = axis;
            capsule.radius = radius / scale;
            capsule.height = local.magnitude + capsule.radius;
            capsule.center = local * 0.5f;
            var rb = b.gameObject.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.6f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            ragdoll.Add(capsule);
            ragdoll.Add(rb);
            if (parent != null)
            {
                var joint = b.gameObject.AddComponent<CharacterJoint>();
                joint.connectedBody = parent;
                joint.enableProjection = true;
                bool knee = bone == HumanBodyBones.LeftLowerLeg || bone == HumanBodyBones.RightLowerLeg;
                bool elbow = bone == HumanBodyBones.LeftLowerArm || bone == HumanBodyBones.RightLowerArm;
                joint.lowTwistLimit = new SoftJointLimit { limit = knee || elbow ? -5f : -25f };
                joint.highTwistLimit = new SoftJointLimit { limit = knee || elbow ? 100f : 35f };
                joint.swing1Limit = new SoftJointLimit { limit = knee || elbow ? 5f : bone == HumanBodyBones.Spine ? 25f : 60f };
                joint.swing2Limit = new SoftJointLimit { limit = knee || elbow ? 5f : bone == HumanBodyBones.Spine ? 20f : 45f };
                ragdoll.Insert(0, joint);   // joints go first when it is taken apart
            }
            return rb;
        }

        void EndCapture()
        {
            StopAllCoroutines();
            capture = CaptureShow.None;
            for (int i = 0; i < ragdoll.Count; i++)
                if (ragdoll[i] != null)
                    DestroyImmediate(ragdoll[i]);
            ragdoll.Clear();
            ragdolled = false;
            if (stump != null)
                Destroy(stump);
            if (head != null)
                head.localScale = headScale;
            head = null;
            if (animator == null)
                return;
            animator.enabled = !IsOwner;
            animator.speed = 1f;
            animator.transform.localPosition = Vector3.zero;
            animator.transform.localRotation = Quaternion.identity;
            animator.Rebind();
            animator.Play("De pie", 0, 0f);
            speed = 0f;
            lastPosition = transform.position;
        }

        static void Write(NetworkVariable<bool> v, bool value)
        {
            if (v.Value != value)
                v.Value = value;
        }
        Vector3 lastPosition;
        float speed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        /// <summary>1 for the host, then 2, 3, 4 in the order people joined.</summary>
        public int Number => All.IndexOf(this) + 1;

        /// <summary>The walking speed this body shows (m/s), as seen on this screen.</summary>
        public float ShownSpeed => speed;
        public bool Crouching => crouching.Value;

        /// <summary>
        /// How far this player is from you, in ms (their round trip to the host; for the host, yours).
        /// -1 when there is nothing to show: the host looking at itself, or not measured yet.
        /// </summary>
        public int PingMs
        {
            get
            {
                var nm = NetworkManager;
                if (nm == null)
                    return -1;
                if (OwnerClientId == NetworkManager.ServerClientId)
                {
                    if (nm.IsServer)   // the host's own line: how its players reach it, on average
                    {
                        int sum = 0, count = 0;
                        foreach (var x in All)
                            if (x != null && x != this && x.ping.Value > 0) { sum += x.ping.Value; count++; }
                        return count > 0 ? sum / count : -1;
                    }
                    var mine = All.Find(x => x != null && x.IsOwner);   // the host is as far as my own connection
                    return mine != null && mine.ping.Value > 0 ? mine.ping.Value : -1;
                }
                return ping.Value > 0 ? ping.Value : -1;
            }
        }

        /// <summary>Host: measure every player's connection once a second.</summary>
        void Update()
        {
            if (!IsSpawned || !IsServer || OwnerClientId == NetworkManager.ServerClientId || Time.unscaledTime < nextPing)
                return;
            nextPing = Time.unscaledTime + 1f;
            var transport = NetworkManager.NetworkConfig.NetworkTransport;
            if (transport == null)
                return;
            ulong rtt = transport.GetCurrentRtt(OwnerClientId);
            ushort ms = (ushort)Mathf.Clamp((int)rtt, 1, 9999);
            if (Mathf.Abs(ms - ping.Value) >= 3 || ping.Value == 0)
                ping.Value = ms;
        }

        public override void OnNetworkSpawn()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            DontDestroyOnLoad(gameObject);   // going back to the room reloads the mansion: the players stay
            All.Add(this);
            All.Sort((a, b) => a.OwnerClientId.CompareTo(b.OwnerClientId));
            bool mine = IsOwner;
            foreach (var r in renderers)   // you don't see your own body: you are the camera
                r.enabled = !mine;
            if (lamp != null)
                lamp.enabled = !mine;
            if (animator != null)
                animator.enabled = !mine;  // nobody here looks at it
            if (animator != null && !mine)   // the Mixamo model's bounds are off (its scale): culling froze the legs while it slid
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (mine)
                playerName.Value = new Unity.Collections.FixedString64Bytes(Settings.CleanName(Settings.PlayerName).Trim());
            lastPosition = transform.position;
            name = $"Avatar_{OwnerClientId}";
            Debug.Log($"[Red] jugador {OwnerClientId} en la sala{(mine ? " (este equipo)" : "")}: {All.Count} en total");
        }

        public override void OnNetworkDespawn()
        {
            if (capture != CaptureShow.None)
                EndCapture();
            All.Remove(this);
            Debug.Log($"[Red] jugador {OwnerClientId} salió: quedan {All.Count}");
        }

        void LateUpdate()
        {
            if (!IsSpawned)
                return;
            if (IsOwner)
            {
                var me = Players.LocalController;
                if (me == null)
                    return;
                transform.SetPositionAndRotation(me.transform.position, Quaternion.Euler(0f, me.transform.eulerAngles.y, 0f));
                Write(crouching, me.IsCrouching);
                Write(hidden, me.IsHidden);
                Write(sprinting, me.IsSprinting);
                Write(caught, me.Caught);
                if ((catchPoint.Value - me.CatchPoint).sqrMagnitude > 0.01f)
                    catchPoint.Value = me.CatchPoint;
                if (Vector3.Angle(eyeForward.Value, me.EyeForward) > 3f)
                    eyeForward.Value = me.EyeForward;
                float eh = me.EyePosition.y - me.transform.position.y;
                if (Mathf.Abs(eyeHeight.Value - eh) > 0.05f)
                    eyeHeight.Value = eh;
                if (ownerBody == null)
                    ownerBody = me.GetComponent<CharacterController>();
                float v = 0f;
                if (ownerBody != null && ownerBody.enabled)
                {
                    var vel = ownerBody.velocity;
                    v = new Vector2(vel.x, vel.z).magnitude;
                }
                if (Mathf.Abs(moveSpeed.Value - v) > 0.15f || (v == 0f && moveSpeed.Value != 0f))
                    moveSpeed.Value = Mathf.Round(v * 10f) / 10f;
                return;
            }

            // hidden in a wardrobe or under a bed: nothing of them shows
            bool show = !hidden.Value;
            if (renderers != null && renderers.Length > 0 && renderers[0].enabled != show)
                foreach (var r in renderers)
                    r.enabled = show;
            if (lamp != null)
                lamp.enabled = show;
            if (capture != CaptureShow.None)
            {
                if (renderers != null)
                    foreach (var r in renderers)
                        r.enabled = capture != CaptureShow.Gone;
                if (lamp != null)
                    lamp.enabled = false;
                if (animator != null && !ragdolled)   // once it falls, physics owns the bones
                    animator.transform.SetPositionAndRotation(showPos, showRot);
                if (head != null)
                    head.localScale = Vector3.zero;
                return;
            }

            // someone else's body: animate it from how it moves here
            Vector3 delta = transform.position - lastPosition;
            lastPosition = transform.position;
            delta.y = 0f;
            float now = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
            if (now > runSpeed * 3f)   // a teleport, not a step
                now = 0f;
            now = Mathf.Max(now * 0.5f, moveSpeed.Value);   // what its player reports first; the movement seen here backs it up
            speed = Mathf.Lerp(speed, Mathf.Min(now, runSpeed), 1f - Mathf.Exp(-10f * Time.deltaTime));
            if (animator != null)
            {
                animator.SetFloat(SpeedId, speed < 0.15f ? 0f : speed);
                animator.SetBool(CrouchId, crouching.Value);
            }
            if (lamp != null && lampHolder != null)   // the beam leaves the hand, straight ahead
                lamp.transform.SetPositionAndRotation(lampHolder.position + transform.forward * 0.1f,
                    Quaternion.LookRotation(transform.forward * 0.98f - Vector3.up * 0.18f));
        }
    }
}
