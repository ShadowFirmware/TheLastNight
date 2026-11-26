using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// The basement monitors (Monitoreo): hidden cameras film Lucía's experiment room and the creature's cell
    /// (sets built far below the house) into small render textures, shown on the CRTs with the CCTV shader.
    /// The lab lamp swings and flickers, the small body under the sheet breathes and twitches, feeds glitch
    /// now and then and a few screens only show snow. Cameras render a few times a second and only while the
    /// player is near the room.
    /// </summary>
    public class CctvSystem : MonoBehaviour
    {
        public Camera[] cameras;
        public Renderer[] screens;
        [Tooltip("Feed shown by each screen (index into cameras), -1 = no signal")] public int[] feedOfScreen;
        public Transform lamp, sheet;
        public Light lampLight;
        public float framesPerSecond = 12f;
        public float activeDistance = 18f;

        public static CctvSystem Instance { get; private set; }
        public Vector3 ScreensCentre => screensCentre;

        float[] glitch;
        float next, lampBase, twitchUntil;
        int turn;
        Vector3 screensCentre, sheetScale;
        Quaternion lampRest;
        MaterialPropertyBlock block;

        void Awake()
        {
            Instance = this;
            block = new MaterialPropertyBlock();
            glitch = new float[cameras.Length];
            foreach (var cam in cameras)
                cam.enabled = false;               // rendered by hand, a few times a second
            foreach (var s in screens)
                screensCentre += s.bounds.center / screens.Length;
            if (lamp != null) lampRest = lamp.localRotation;
            if (sheet != null) sheetScale = sheet.localScale;
            if (lampLight != null) lampBase = lampLight.intensity;
        }

        /// <summary>A burst of interference on one feed (the creature vanishing, or just the old wiring).</summary>
        public void Glitch(int feed, float amount) => glitch[feed] = Mathf.Max(glitch[feed], amount);

        public int FeedOf(Camera cam) => System.Array.IndexOf(cameras, cam);

        void Update()
        {
            float t = Time.time;
            if (lamp != null)   // the bulb swings on its cable
                lamp.localRotation = lampRest * Quaternion.Euler(Mathf.Sin(t * 1.1f) * 9f, 0f, Mathf.Sin(t * 0.83f + 1f) * 6f);
            if (lampLight != null)
            {
                bool cut = Mathf.PerlinNoise(t * 2.3f, 0.7f) < 0.18f;
                lampLight.intensity = cut ? lampBase * 0.08f : lampBase * (0.8f + 0.4f * Mathf.PerlinNoise(t * 14f, 3f));
            }
            if (sheet != null)  // breathing that shouldn't be there, and now and then a jerk
            {
                if (t > twitchUntil + 6f && Random.value < Time.deltaTime * 0.12f)
                    twitchUntil = t + 0.35f;
                float jerk = t < twitchUntil ? Mathf.Sin(t * 60f) * 0.04f : 0f;
                sheet.localScale = new Vector3(sheetScale.x, sheetScale.y, sheetScale.z * (1f + 0.035f * Mathf.Sin(t * 1.6f) + jerk));
            }
            for (int i = 0; i < glitch.Length; i++)
            {
                if (Random.value < Time.deltaTime * 0.08f)
                    glitch[i] = Mathf.Max(glitch[i], Random.Range(0.3f, 0.8f));
                glitch[i] = Mathf.MoveTowards(glitch[i], 0f, Time.deltaTime * 1.5f);
            }

            var view = FirstPersonController.View;
            bool near = view != null && Vector3.Distance(view.transform.position, screensCentre) < activeDistance;
            if (near && t >= next && cameras.Length > 0)
            {
                next = t + 1f / (framesPerSecond * cameras.Length);
                cameras[turn].Render();            // one feed per tick, round robin
                turn = (turn + 1) % cameras.Length;
            }
            if (!near)
                return;
            for (int i = 0; i < screens.Length; i++)
            {
                int feed = feedOfScreen[i];
                screens[i].GetPropertyBlock(block);
                if (feed >= 0)
                    block.SetTexture("_MainTex", cameras[feed].targetTexture);
                block.SetFloat("_NoSignal", feed < 0 ? 1f : 0f);
                block.SetFloat("_Glitch", feed < 0 ? 0f : glitch[feed]);
                block.SetFloat("_Seed", i * 1.37f);
                screens[i].SetPropertyBlock(block);
            }
        }
    }
}
