using UnityEngine;

namespace TheLastNight
{
    /// <summary>Title-screen camera: a slow, slightly unsteady drift towards the mansion.</summary>
    public class MenuCameraDrift : MonoBehaviour
    {
        public float sway = 0.6f;
        public float dolly = 0.08f;

        Vector3 origin;
        Quaternion baseRotation;

        void Awake()
        {
            origin = transform.position;
            baseRotation = transform.rotation;
        }

        void Update()
        {
            float t = Time.unscaledTime;
            transform.position = origin + transform.forward * Mathf.Sin(t * 0.05f) * dolly * 20f
                                 + new Vector3(Mathf.PerlinNoise(t * 0.1f, 0f) - 0.5f, Mathf.PerlinNoise(0f, t * 0.1f) - 0.5f, 0f) * sway;
            transform.rotation = baseRotation * Quaternion.Euler((Mathf.PerlinNoise(t * 0.07f, 5f) - 0.5f) * 2f,
                                                                 (Mathf.PerlinNoise(9f, t * 0.07f) - 0.5f) * 3f, 0f);
        }
    }
}
