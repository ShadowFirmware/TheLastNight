using UnityEngine;
using UnityEngine.InputSystem;

namespace TheLastNight
{
    /// <summary>
    /// PlayerInteraction (design doc §9): finds what the player is pointing at and uses it with E.
    /// Small objects don't need pixel-perfect aim: a direct hit wins, otherwise the interactable closest to the
    /// crosshair (within reach, inside a cone that widens when you stand right next to it, and in plain sight).
    /// </summary>
    [RequireComponent(typeof(FirstPersonController))]
    public class PlayerInteractor : MonoBehaviour
    {
        public Camera viewCamera;
        public float reach = 2.8f;
        [Tooltip("Degrees off the crosshair an object still counts when the ray misses it")]
        public float aimAssistAngle = 14f;

        [Tooltip("The player at this computer (camera, HUD, input). Co-op: only the owner's is local.")]
        public bool isLocal = true;
        public bool IsLocal => isLocal;

        public FirstPersonController Controller { get; private set; }
        public Inventory Inventory { get; private set; }
        public SanitySystem Sanity { get; private set; }
        public PhotoController Photo { get; private set; }
        public FlashlightController Flashlight { get; private set; }
        /// <summary>Pointing at something in the house this frame (E acts on it rather than on the inventory).</summary>
        public bool HasTarget { get; private set; }
        /// <summary>What the crosshair is on this frame (null when nothing).</summary>
        public IInteractable Target { get; private set; }

        static readonly Collider[] Nearby = new Collider[96];
        static readonly RaycastHit[] Hits = new RaycastHit[32];

        void Awake()
        {
            Controller = GetComponent<FirstPersonController>();
            Inventory = GetComponent<Inventory>();
            Sanity = GetComponent<SanitySystem>();
            Photo = GetComponent<PhotoController>();
            Flashlight = GetComponentInChildren<FlashlightController>(true);
            Players.Register(this);
        }

        void OnDestroy() => Players.Unregister(this);

        public bool HasKey(string id) => GameState.Instance != null && GameState.Instance.HasKey(id);

        public void Message(string text, float seconds = 3.5f)
        {
            if (UIManager.Instance != null)
                UIManager.Instance.Message(text, seconds);
        }

        void Update()
        {
            var ui = UIManager.Instance;
            string prompt = null;
            HasTarget = false;
            Target = null;
            var keyboard = Keyboard.current;
            if (keyboard != null && !GameManager.IsBusy && (ui == null || (!ui.BlocksInput && !ui.JustClosed)))
            {
                if (Controller.IsHidden)
                {
                    prompt = Loc.T("hide.exit");   // shown with the bound key (Controls.Localize)
                    if (Controls.Pressed(GameAction.Interactuar))
                        Controller.Unhide();
                }
                else if (PhotoController.Instance != null && PhotoController.Instance.IsOut)
                {
                    // looking at Lucía's photo: nothing else until it is done (it can't be cancelled)
                }
                else
                {
                    var target = FindTarget(new Ray(viewCamera.transform.position, viewCamera.transform.forward));
                    HasTarget = target != null;
                    Target = target;
                    if (target != null)
                    {
                        prompt = target.Prompt(this);
                        if (Controls.Pressed(GameAction.Interactuar))
                            Interactions.Use(this, target);
                    }
                }
            }
            if (ui != null)
                ui.SetPrompt(prompt);
        }

        /// <summary>What a look along <paramref name="ray"/> would interact with, or null.</summary>
        public IInteractable FindTarget(Ray ray)
        {
            // 1. direct: the first interactable along a thin sphere cast, unless solid geometry comes first
            int n = Physics.SphereCastNonAlloc(ray, 0.05f, Hits, reach, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(Hits, 0, n, HitDistance.Instance);
            for (int i = 0; i < n; i++)
            {
                var col = Hits[i].collider;
                if (Own(col))
                    continue;
                var it = col.GetComponentInParent<IInteractable>();
                if (it != null)
                    return it;
                if (!col.isTrigger && Hits[i].distance > 0f)
                    break;
            }

            // 2. aim assist: the interactable nearest to the crosshair
            IInteractable best = null;
            float bestScore = float.MaxValue;
            n = Physics.OverlapSphereNonAlloc(ray.origin, reach, Nearby, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var col = Nearby[i];
                if (Own(col))
                    continue;
                var it = col.GetComponentInParent<IInteractable>();
                if (it == null)
                    continue;
                var bounds = col.bounds;
                Vector3 along = ray.origin + ray.direction * Mathf.Max(0f, Vector3.Dot(bounds.center - ray.origin, ray.direction));
                Vector3 p = col is MeshCollider mc && !mc.convex ? bounds.ClosestPoint(along) : col.ClosestPoint(along);
                Vector3 to = p - ray.origin;
                float dist = to.magnitude;
                if (dist > reach)
                    continue;
                float angle = dist < 0.05f ? 0f : Vector3.Angle(ray.direction, to);
                // right next to something a wider cone still feels like pointing at it
                float allowed = Mathf.Max(aimAssistAngle, Mathf.Atan2(0.3f, Mathf.Max(dist, 0.1f)) * Mathf.Rad2Deg);
                if (angle > allowed || !InSight(ray.origin, bounds.center, it))
                    continue;
                float score = angle + dist * 3f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = it;
                }
            }
            return best;
        }

        bool Own(Collider col) => col.transform.IsChildOf(transform);

        /// <summary>Nothing solid between the eye and the target (its own colliders don't count).</summary>
        bool InSight(Vector3 from, Vector3 to, IInteractable target)
        {
            Vector3 dir = to - from;
            float d = dir.magnitude;
            if (d < 0.05f)
                return true;
            int n = Physics.RaycastNonAlloc(from, dir / d, Hits, d - 0.05f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var col = Hits[i].collider;
                if (Own(col) || col.GetComponentInParent<IInteractable>() == target)
                    continue;
                // the surface an object rests on may graze the line near the end
                if (Hits[i].distance > d - 0.25f && Hits[i].normal.y > 0.7f)
                    continue;
                return false;
            }
            return true;
        }

        sealed class HitDistance : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly HitDistance Instance = new HitDistance();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }
}
