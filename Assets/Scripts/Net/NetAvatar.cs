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
        public bool ShowsBody => !hidden.Value;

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
        bool wasCaught;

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
            if (caught.Value && !wasCaught && animator != null)
                animator.SetTrigger(CaughtId);   // grabbed: the others see it happen
            wasCaught = caught.Value;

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
