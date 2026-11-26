using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// The player's eyes while the creature kills them (GameManager.KilledBy). Runs after the animation each frame
    /// (LateUpdate) so it reads the bones where they really are:
    ///   1. it rears up in front of you: you look at its face and scream;
    ///   2. the claw goes through your chest: the view snaps down to the wound, blood bursts out (KillGore);
    ///   3. it lifts you on its arm and brings its face to yours - the camera stays on its face ("Cara" bone)
    ///      while the jaws open wider and wider, the view narrowing, blood pulsing over your eyes;
    ///   4. it draws back and lunges: <see cref="Bitten"/> turns true on the bite frame.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class KillCamera : MonoBehaviour
    {
        public MonsterAI monster;
        public Vector3 eye0, down;

        public bool Bitten { get; private set; }
        /// <summary>The protagonist's scream, cut off by the bite.</summary>
        public AudioSource Voice { get; private set; }

        Transform cam;
        Camera view;
        Quaternion look;
        float liftBase = float.NaN, shake = 0.25f, started, fov0, nextPulse;
        bool impaled, lunging;
        KillGore gore;

        void Start()
        {
            view = FirstPersonController.View;
            cam = view.transform;
            look = cam.rotation;
            fov0 = view.fieldOfView;
            started = Time.time;
            // terror first, the moment it rears up in front of you; the same scream turns to agony at the impale
            if (AudioManager.Instance != null)
            {
                Voice = AudioManager.Instance.Play2DSource(Sound.GritoAgonia, 1f);
                Voice.priority = 0;   // never stolen by other sounds
            }
        }

        void OnDestroy()
        {
            if (view != null)
                view.fieldOfView = fov0;
        }

        void LateUpdate()
        {
            if (Bitten || monster == null)
                return;
            float dt = Time.deltaTime;
            float t = monster.KillClock;
            var ui = UIManager.Instance;
            if (t >= MonsterAI.BiteTime || Time.time - started > MonsterAI.KillLength + 2f)
            {
                Bitten = true;
                if (ui != null)
                {
                    ui.Splatter(18, 1.6f, true);   // the jaws close: a last spray over everything
                    ui.Bleed(1f);
                }
                if (gore != null)
                    gore.Spray(2.5f);
                return;
            }

            var hand = monster.Hand;
            if (!impaled && t >= MonsterAI.ImpaleTime)
            {
                impaled = true;
                shake = 1.4f;
                var audio = AudioManager.Instance;
                if (audio != null)
                    audio.Play2D(Sound.Desgarro, 0.75f);
                if (ui != null)
                {
                    ui.Bleed(0.6f);
                    ui.Splatter(9, 1.2f);
                }
                if (ScreenEffects.Instance != null)
                {
                    ScreenEffects.Instance.Pulse(1f);
                    ScreenEffects.Instance.StaticBurst(0.35f, 0.4f);
                }
                Vector3 fwd = transform.forward;
                gore = new GameObject("Sangre_Muerte").AddComponent<KillGore>();
                gore.Begin(eye0 + down.normalized * 0.45f, (Vector3.up * 0.6f + monster.transform.forward * -0.2f).normalized, hand);
                gore.Spray(1.6f);
                nextPulse = Time.time + 0.45f;
            }

            // carried on the claw: once it is through you, you rise and sink with it
            if (impaled && float.IsNaN(liftBase) && t > MonsterAI.ImpaleTime + 0.08f && hand != null)
                liftBase = hand.position.y;
            Vector3 eye = eye0;
            if (!float.IsNaN(liftBase) && hand != null)
                eye.y += Mathf.Max(0f, hand.position.y - liftBase);

            if (impaled)
            {
                // the heart still pumps: blood spurts from the wound, and some reaches your eyes
                if (Time.time >= nextPulse)
                {
                    float weak = Mathf.InverseLerp(MonsterAI.BiteTime, MonsterAI.ImpaleTime, t);   // 1 → 0
                    nextPulse = Time.time + Mathf.Lerp(0.85f, 0.5f, weak);
                    if (gore != null)
                        gore.Spray(0.5f + 0.7f * weak);
                    if (ui != null && Random.value < 0.75f)
                        ui.Splatter(Random.Range(1, 4), 0.9f);
                    shake = Mathf.Max(shake, 0.45f);
                }
                if (ui != null)
                    ui.Bleed(0.6f + (t - MonsterAI.ImpaleTime) * 0.16f);
            }

            bool stare = t >= MonsterAI.StareTime && t < MonsterAI.LungeTime;
            if (!lunging && t >= MonsterAI.LungeTime)
            {
                lunging = true;
                shake = 0.9f;
                if (AudioManager.Instance != null)   // it draws back and roars in your face before the bite
                    AudioManager.Instance.PlayAt(Sound.Grito, monster.Face, 0.3f);
            }
            float calm = stare ? 0.12f : impaled ? 0.25f : 0.1f;
            shake = Mathf.MoveTowards(shake, calm, dt * 1.6f);

            // its face; down at the claw in your chest; then its face again, close, until it bites
            bool lookingDown = impaled && t < MonsterAI.ImpaleTime + 0.7f;
            Vector3 target = lookingDown ? eye + down : monster.Face - Vector3.up * 0.1f;   // a little low: the open jaws in the middle
            float follow = lookingDown ? 12f : stare ? 9f : 7f;
            look = Quaternion.Slerp(look, Quaternion.LookRotation(target - eye), 1f - Mathf.Exp(-follow * dt));
            cam.position = eye + Random.insideUnitSphere * 0.025f * shake;
            cam.rotation = look * Quaternion.Euler(Random.Range(-2f, 2f) * shake, Random.Range(-2f, 2f) * shake, Random.Range(-5f, 5f) * shake);

            // the world shrinks to its mouth
            float narrow = stare ? Mathf.InverseLerp(MonsterAI.StareTime, MonsterAI.LungeTime, t) : lunging ? 1f : 0f;
            view.fieldOfView = Mathf.Lerp(view.fieldOfView, fov0 - 12f * narrow, 1f - Mathf.Exp(-3f * dt));
        }
    }
}
