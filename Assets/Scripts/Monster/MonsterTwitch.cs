using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Layers unnatural motion over the creature's animation (design doc §6: "irregular y poco natural"):
    /// the head tilts sideways while it watches you, and neck and head jerk sharply at random moments.
    /// Lives on the model (next to the Animator) and edits bones after animation in LateUpdate.
    /// </summary>
    public class MonsterTwitch : MonoBehaviour
    {
        public MonsterAI ai;
        [Tooltip("Head tilt while observing or stalking, degrees")] public float watchTilt = 32f;
        public Vector2 jerkInterval = new Vector2(0.8f, 3.5f);
        public float jerkStrength = 22f;

        Transform head, neck;
        float tilt, nextJerk;
        Vector3 jerk, jerkTarget;

        void Awake()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Head") head = t;
                else if (t.name == "Neck") neck = t;
            }
        }

        void LateUpdate()
        {
            if (ai == null || head == null || !ai.IsVisible)
                return;
            bool watching = ai.State == MonsterState.Observando || ai.State == MonsterState.Acechando;
            tilt = Mathf.MoveTowards(tilt, watching ? watchTilt : 0f, Time.deltaTime * 25f);

            if (Time.time >= nextJerk)
            {
                nextJerk = Time.time + Random.Range(jerkInterval.x, jerkInterval.y) * (watching ? 0.6f : 1f);
                jerkTarget = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * jerkStrength;
            }
            // snap towards the jerk almost instantly, drift back slowly: reads as a spasm
            jerk = Vector3.Lerp(jerk, jerkTarget, 1f - Mathf.Exp(-40f * Time.deltaTime));
            jerkTarget = Vector3.Lerp(jerkTarget, Vector3.zero, 1f - Mathf.Exp(-3f * Time.deltaTime));

            if (neck != null)
                neck.localRotation *= Quaternion.Euler(jerk * 0.4f);
            head.localRotation *= Quaternion.Euler(jerk * 0.6f) * Quaternion.AngleAxis(tilt, Vector3.up);
        }
    }
}
