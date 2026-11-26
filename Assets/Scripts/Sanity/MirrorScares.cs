using System.Collections;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// A copy of the creature's model for illusions (no AI, no colliders) under a pivot that faces where the
    /// creature faces: the model keeps the local turn it has inside the monster prefab, so rotating the pivot
    /// towards the player makes it really face the player (copying the model alone left it looking backwards).
    /// </summary>
    public static class CreatureCopy
    {
        public static GameObject Make(GameObject model, string name)
        {
            var pivot = new GameObject(name);
            var copy = Object.Instantiate(model, pivot.transform);
            copy.name = "Modelo";
            copy.transform.localPosition = model.transform.localPosition;
            copy.transform.localRotation = model.transform.localRotation;
            copy.transform.localScale = model.transform.localScale;
            foreach (var c in copy.GetComponentsInChildren<Collider>())
                Object.Destroy(c);
            return pivot;
        }
    }

    /// <summary>
    /// Mirror hallucination: look into a mirror for more than two seconds and its face shows in the glass, then
    /// the creature itself leaps out of the mirror onto you - its roar, the camera shaking, black on impact -
    /// and more than half of your sanity is gone. Then there is nobody there. Every gaze can do it (the
    /// timer restarts when you look away), with a short pause between scares so it never chains.
    /// Mirrors come from the Espejo__NN__WxH / EspejoN__NN markers of the mansion.
    /// </summary>
    public class MirrorScares : MonoBehaviour
    {
        [System.Serializable]
        public class Mirror
        {
            public Transform centre, front;
            public Vector2 size = new Vector2(0.5f, 0.7f);
            [HideInInspector] public float gaze, readyAt;
        }

        public Mirror[] mirrors = new Mirror[0];
        public Material ghostMaterial;
        public float gazeSeconds = 2f;
        public float maxDistance = 4.5f;
        [Tooltip("Degrees between the view and the mirror centre that count as looking at it")]
        public float viewAngle = 14f;
        public float mirrorCooldown = 20f;
        [Tooltip("Sanity taken by the scare (it never kills: at least 1 is left)")]
        public float sanityLoss = 55f;
        [Tooltip("The creature model (no AI) that leaps out of the mirror")]
        public GameObject monsterModel;

        public static MirrorScares Instance { get; private set; }
        public bool Scaring { get; private set; }
        public int Count => mirrors.Length;

        float globalReady;
        GameObject ghost;
        MaterialPropertyBlock block;

        void Awake()
        {
            Instance = this;
            block = new MaterialPropertyBlock();
        }

        void Update()
        {
            var view = FirstPersonController.View;
            if (view == null || Scaring)
                return;
            var player = view.GetComponentInParent<FirstPersonController>();
            bool able = !GameManager.IsBusy && player != null && !player.IsHidden
                        && (UIManager.Instance == null || !UIManager.Instance.BlocksInput);
            Vector3 eye = view.transform.position;
            foreach (var m in mirrors)
            {
                if (!able || !LookingAt(m, eye, view.transform.forward))
                {
                    m.gaze = 0f;
                    continue;
                }
                m.gaze += Time.deltaTime;
                if (m.gaze >= gazeSeconds && Time.time >= m.readyAt && Time.time >= globalReady)
                {
                    m.gaze = 0f;
                    m.readyAt = Time.time + mirrorCooldown;
                    globalReady = Time.time + 6f;
                    StartCoroutine(Scare(m));
                    return;
                }
            }
        }

        bool LookingAt(Mirror m, Vector3 eye, Vector3 forward)
        {
            Vector3 to = m.centre.position - eye;
            float d = to.magnitude;
            if (d > maxDistance || d < 0.3f)
                return false;
            Vector3 normal = (m.front.position - m.centre.position).normalized;
            if (Vector3.Dot(normal, -to / d) < 0.35f)            // must be in front of the glass
                return false;
            if (Vector3.Angle(forward, to) > viewAngle)
                return false;
            return !Physics.Raycast(eye, to / d, d - 0.15f, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>The scare itself (also callable from tests).</summary>
        public void Trigger(int index)
        {
            if (index >= 0 && index < mirrors.Length && !Scaring)
                StartCoroutine(Scare(mirrors[index]));
        }

        IEnumerator Scare(Mirror m)
        {
            Scaring = true;
            var view = FirstPersonController.View;
            var player = view != null ? view.GetComponentInParent<FirstPersonController>() : null;
            if (player != null)
                player.enabled = false;                       // it has you: you cannot step back
            var cam = view != null ? view.transform : null;
            Vector3 camRest = cam != null ? cam.localPosition : Vector3.zero;
            Vector3 normal = (m.front.position - m.centre.position).normalized;
            var audio = AudioManager.Instance;
            if (audio != null)
            {
                audio.Play2D(Sound.Susto, 1f);
                audio.PlayAt(Sound.Grito, m.centre.position, 1f);
            }

            // 1. its face, for an instant, in the glass
            if (ghost == null)
            {
                ghost = GameObject.CreatePrimitive(PrimitiveType.Quad);
                ghost.name = "CaraEspejo";
                Destroy(ghost.GetComponent<Collider>());
                ghost.GetComponent<Renderer>().sharedMaterial = ghostMaterial;
                ghost.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            ghost.transform.rotation = Quaternion.LookRotation(-normal);
            ghost.transform.position = m.centre.position + normal * 0.01f;
            ghost.transform.localScale = Vector3.one * Mathf.Min(m.size.x, m.size.y) * 0.95f;
            ghost.SetActive(true);
            for (float t = 0f; t < 0.18f; t += Time.deltaTime)
            {
                SetAlpha(Mathf.Clamp01(t / 0.05f));
                yield return null;
            }
            ghost.SetActive(false);

            // 2. and then it is out of the mirror and leaping at you
            if (ScreenEffects.Instance != null)
                ScreenEffects.Instance.StaticBurst(0.6f, 0.5f);
            var body = Creature();
            Transform jaw = null;
            if (body != null)
            {
                Vector3 start = m.centre.position + normal * 0.3f;
                if (Physics.Raycast(start, Vector3.down, out var floor, 3f, ~0, QueryTriggerInteraction.Ignore))
                    start = floor.point;
                else
                    start.y -= 1.5f;
                body.transform.position = start;
                Vector3 toEye = cam.position - start;
                toEye.y = 0f;
                body.transform.rotation = Quaternion.LookRotation(toEye.sqrMagnitude > 0.01f ? toEye : normal);
                body.SetActive(true);
                var anim = body.GetComponentInChildren<Animator>();
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.Rebind();
                anim.SetTrigger("Saltar");
                foreach (var t in body.GetComponentsInChildren<Transform>())
                    if (t.name == "Jaw") jaw = t;
                const float leap = 0.42f;
                for (float t = 0f; t < leap; t += Time.deltaTime)
                {
                    float k = t / leap;
                    float ease = k * k * k;                   // slow out of the glass, then all at once
                    // where its mouth would have to be: right on your face
                    Vector3 mouthOffset = jaw != null ? jaw.position - body.transform.position : Vector3.up * 1.6f;
                    Vector3 target = cam.position - mouthOffset + (cam.position - start).normalized * 0.05f;
                    body.transform.position = Vector3.Lerp(start, target, ease);
                    if (cam != null)
                        cam.localPosition = camRest + Random.insideUnitSphere * 0.06f * k;
                    if (FlashlightController.Instance != null && Random.value < 0.3f)
                        FlashlightController.Instance.Fail(0.05f);
                    yield return null;
                }
                body.SetActive(false);
            }

            // 3. impact: black, static, and half of your mind gone
            var ui = UIManager.Instance;
            if (ui != null)
                ui.Blackout();
            if (ScreenEffects.Instance != null)
            {
                ScreenEffects.Instance.StaticBurst(1f, 0.9f);
                ScreenEffects.Instance.Pulse(1f);
            }
            if (audio != null)
                audio.Play2D(Sound.Golpe, 1f);
            if (SanitySystem.Instance != null)   // a hallucination: it does not kill, but it takes more than half
                SanitySystem.Instance.Value = Mathf.Max(1f, SanitySystem.Instance.Value - sanityLoss);
            if (cam != null)
                cam.localPosition = camRest;
            yield return new WaitForSeconds(0.25f);
            if (ui != null)
                yield return ui.Fade(0f, 0.6f);
            if (player != null && GameManager.Instance != null && GameManager.Instance.Phase == GamePhase.Playing)
                player.enabled = true;
            Scaring = false;
            yield return new WaitForSeconds(1.2f);
            if (LuciaVoices.Instance != null && Random.value < 0.5f)   // and somewhere, a giggle
                LuciaVoices.Instance.Say("risa", null, 0.5f);
        }

        void SetAlpha(float a)
        {
            var r = ghost.GetComponent<Renderer>();
            r.GetPropertyBlock(block);
            block.SetFloat("_Alpha", a);
            r.SetPropertyBlock(block);
        }

        GameObject creature;

        /// <summary>A copy of the creature's model (no AI, no colliders) for the leap.</summary>
        GameObject Creature()
        {
            if (creature == null && monsterModel != null)
            {
                creature = CreatureCopy.Make(monsterModel, "SaltoEspejo");
                creature.SetActive(false);
            }
            return creature;
        }
    }
}
