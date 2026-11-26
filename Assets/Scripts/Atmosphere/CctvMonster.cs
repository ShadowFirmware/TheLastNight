using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// The creature on the cell feed: paces between the walls, stops, rises on two legs and stares into the
    /// camera, and sometimes is simply not there any more (with a burst of interference).
    /// </summary>
    public class CctvMonster : MonoBehaviour
    {
        public Animator animator;
        public Transform watchedFrom;
        public Vector2 xRange = new Vector2(-1.4f, 1.4f), zRange = new Vector2(-0.9f, 0.6f);
        public int feed;

        static readonly int VelocidadId = Animator.StringToHash("Velocidad");
        static readonly int BipedoId = Animator.StringToHash("Bipedo");

        Vector3 home, target;
        float until;
        int mode;   // 0 walk, 1 stare, 2 gone
        Renderer[] renderers;

        void Start()
        {
            home = transform.localPosition;
            renderers = GetComponentsInChildren<Renderer>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            NewTarget();
        }

        void NewTarget()
        {
            mode = 0;
            target = home + new Vector3(Random.Range(xRange.x, xRange.y), 0f, Random.Range(zRange.x, zRange.y));
            until = Time.time + 12f;
        }

        void Update()
        {
            float speed = 0f;
            if (mode == 0)
            {
                Vector3 to = target - transform.localPosition;
                to.y = 0f;
                if (to.magnitude < 0.15f || Time.time > until)
                {
                    float r = Random.value;
                    if (r < 0.35f) { mode = 1; until = Time.time + Random.Range(3f, 6f); }
                    else if (r < 0.45f) { Vanish(true); mode = 2; until = Time.time + Random.Range(4f, 9f); }
                    else NewTarget();
                }
                else
                {
                    speed = 0.85f;
                    transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.LookRotation(to), Time.deltaTime * 3f);
                    transform.localPosition += to.normalized * speed * Time.deltaTime;
                }
            }
            else if (mode == 1)
            {
                Vector3 to = watchedFrom.position - transform.position;   // it knows where the camera is
                to.y = 0f;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 4f);
                if (Time.time > until) NewTarget();
            }
            else if (Time.time > until)
            {
                Vanish(false);
                NewTarget();
            }
            animator.SetFloat(VelocidadId, speed, 0.2f, Time.deltaTime);
            animator.SetBool(BipedoId, mode == 1);
        }

        void Vanish(bool gone)
        {
            foreach (var r in renderers) r.enabled = !gone;
            if (CctvSystem.Instance != null)
                CctvSystem.Instance.Glitch(feed, 1f);
        }
    }
}
