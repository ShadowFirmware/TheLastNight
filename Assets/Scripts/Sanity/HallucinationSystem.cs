using UnityEngine;
using UnityEngine.AI;

namespace TheLastNight
{
    /// <summary>
    /// What low sanity does to perception (design doc §5). Nothing here can hurt the player:
    ///   Ansiedad      false sounds, faint distortion.
    ///   Alteración    doors and lights act up, footsteps behind you, doubtful glimpses of the creature.
    ///   Alucinación   frequent fake apparitions, static with no real threat, strong distortion.
    /// The fake creature is a copy of the model without AI; it vanishes as soon as it is looked at.
    /// </summary>
    public class HallucinationSystem : MonoBehaviour
    {
        public GameObject apparitionModel;

        Transform player;
        Camera view;
        GameObject apparition;
        float nextEvent, apparitionUntil;

        static readonly Sound[] FalseSounds = { Sound.Pasos, Sound.Susurro, Sound.Golpe, Sound.Rechinido };

        void Start()
        {
            player = FindAnyObjectByType<FirstPersonController>().transform;
            view = FirstPersonController.View;
            if (apparitionModel != null)
            {
                apparition = Instantiate(apparitionModel);
                apparition.name = "Alucinacion";
                foreach (var c in apparition.GetComponentsInChildren<Collider>())
                    Destroy(c);
                apparition.SetActive(false);
            }
            nextEvent = Time.time + 30f;
        }

        void Update()
        {
            var sanity = SanitySystem.Instance;
            if (sanity == null || GameManager.IsBusy)
                return;
            UpdateApparition();
            if (Time.time < nextEvent)
                return;

            switch (sanity.Stage)
            {
                case SanityStage.Estable:
                    nextEvent = Time.time + 5f;
                    return;
                case SanityStage.Ansiedad:
                    FalseSound();
                    if (ScreenEffects.Instance != null) ScreenEffects.Instance.Pulse(0.25f);
                    nextEvent = Time.time + Random.Range(20f, 40f);
                    break;
                case SanityStage.Alteracion:
                    float r = Random.value;
                    if (r < 0.35f) FalseSound();
                    else if (r < 0.6f && EnvironmentManager.Instance != null) EnvironmentManager.Instance.SlamNearbyDoor(player.position, 12f);
                    else if (r < 0.8f && EnvironmentManager.Instance != null) EnvironmentManager.Instance.FlickerNear(player.position, 12f, 2f);
                    else ShowApparition(10f, 16f, 1.5f);
                    nextEvent = Time.time + Random.Range(12f, 25f);
                    break;
                default:
                    if (Random.value < 0.55f) ShowApparition(6f, 12f, 1.2f);
                    else FalseSound();
                    if (ScreenEffects.Instance != null) ScreenEffects.Instance.StaticBurst(0.6f, 0.8f);
                    nextEvent = Time.time + Random.Range(6f, 12f);
                    break;
            }
            sanity.Change(-1f);   // supernatural events wear the mind down a little
        }

        void FalseSound()
        {
            if (AudioManager.Instance == null)
                return;
            Vector3 dir = Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward;
            AudioManager.Instance.PlayAt(FalseSounds[Random.Range(0, FalseSounds.Length)], player.position + dir * Random.Range(4f, 9f), 0.7f);
        }

        void ShowApparition(float minDistance, float maxDistance, float seconds)
        {
            if (apparition == null || apparition.activeSelf)
                return;
            // at the edge of the field of view, so it is only half seen
            for (int i = 0; i < 8; i++)
            {
                float side = Random.value < 0.5f ? -1f : 1f;
                Vector3 dir = Quaternion.Euler(0, side * Random.Range(30f, 50f), 0) * Flat(view.transform.forward);
                Vector3 p = player.position + dir * Random.Range(minDistance, maxDistance);
                if (!NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - player.position.y) > 2f)
                    continue;
                apparition.transform.position = hit.position;
                apparition.transform.rotation = Quaternion.LookRotation(Flat(player.position - hit.position));
                apparition.SetActive(true);
                apparitionUntil = Time.time + seconds;
                return;
            }
        }

        void UpdateApparition()
        {
            if (apparition == null || !apparition.activeSelf)
                return;
            Vector3 to = apparition.transform.position + Vector3.up * 1.5f - view.transform.position;
            bool looked = Vector3.Angle(view.transform.forward, to) < 15f;
            if (looked || Time.time > apparitionUntil)
            {
                apparition.SetActive(false);
                if (looked && ScreenEffects.Instance != null)
                    ScreenEffects.Instance.StaticBurst(0.5f, 0.4f);
            }
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }
    }
}
