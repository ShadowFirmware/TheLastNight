using System.Collections.Generic;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// The blood of the kill (KillCamera): spurts from the chest wound with every heartbeat, drips from the claw
    /// that went through it and pools on the floor underneath, spreading. Materials in Resources/Efectos (made by
    /// SceneBuilder): SangreGotas (unlit) for the drops, Sangre (lit, glossy) for the pool that shines in the flashlight.
    /// </summary>
    public class KillGore : MonoBehaviour
    {
        ParticleSystem spray, drip;
        Transform claw;
        Vector3 wound, dir;
        readonly List<(Transform t, float size, float grow)> pools = new List<(Transform, float, float)>();
        float started;

        public void Begin(Vector3 woundPoint, Vector3 sprayDirection, Transform clawBone)
        {
            wound = woundPoint;
            dir = sprayDirection;
            claw = clawBone;
            started = Time.time;
            var mat = Resources.Load<Material>("Efectos/Sangre");          // the pool (lit, glossy)
            var drops = Resources.Load<Material>("Efectos/SangreGotas");  // flying drops (unlit, stay red)
            spray = Make("Chorro", drops, 0.012f, 0.05f, 2.4f, 1.5f);
            drip = Make("Goteo", drops, 0.008f, 0.02f, 1.2f, 2f);
            var em = drip.emission;
            em.rateOverTime = 26f;
            var sh = drip.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.08f;
            spray.transform.position = wound;
            spray.transform.rotation = Quaternion.LookRotation(dir);
            var spraySh = spray.shape;
            spraySh.shapeType = ParticleSystemShapeType.Cone;
            spraySh.angle = 24f;
            spraySh.radius = 0.04f;
            drip.Play();

            // the pool under the body, a few overlapping blots that spread
            if (FloorBelow(wound, out var floor))
            {
                for (int i = 0; i < 4; i++)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    q.name = "Charco";
                    Destroy(q.GetComponent<Collider>());
                    var r = q.GetComponent<Renderer>();
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    q.transform.SetParent(transform, false);
                    Vector2 off = Random.insideUnitCircle * 0.25f;
                    q.transform.position = floor.point + floor.normal * (0.004f + i * 0.001f) + new Vector3(off.x, 0f, off.y);
                    q.transform.rotation = Quaternion.LookRotation(-floor.normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                    q.transform.localScale = Vector3.one * 0.01f;
                    pools.Add((q.transform, Random.Range(0.6f, 1.3f), Random.Range(0.25f, 0.5f)));
                }
            }
        }

        ParticleSystem Make(string name, Material mat, float minSize, float maxSize, float maxSpeed, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(maxSpeed * 0.35f, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.85f, 0.85f), new Color(0.5f, 0.45f, 0.45f));   // the red is in the texture
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var col = ps.collision;   // drops land and stay a moment on the floor
            col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.dampen = 0.9f;
            col.bounce = 0.05f;
            col.lifetimeLoss = 0.2f;
            col.quality = ParticleSystemCollisionQuality.Low;
            var stretch = ps.GetComponent<ParticleSystemRenderer>();
            stretch.renderMode = ParticleSystemRenderMode.Stretch;
            stretch.velocityScale = 0.015f;
            stretch.lengthScale = 1.1f;
            stretch.sharedMaterial = mat;
            stretch.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        /// <summary>The floor under a point: the first thing below that is not a body (the creature, a fallen player).</summary>
        static bool FloorBelow(Vector3 from, out RaycastHit floor)
        {
            floor = default;
            float best = float.MaxValue;
            foreach (var hit in Physics.RaycastAll(from, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= best || hit.collider.GetComponentInParent<MonsterAI>() != null
                    || hit.collider.attachedRigidbody != null || hit.collider.GetComponentInParent<NetAvatar>() != null)
                    continue;
                best = hit.distance;
                floor = hit;
            }
            return best < float.MaxValue;
        }

        /// <summary>One spurt from the wound; 1 = a heartbeat, more for the impale and the bite.</summary>
        public void Spray(float strength)
        {
            if (spray == null)
                return;
            spray.Emit((int)(70 * strength));
            for (int i = 0; i < pools.Count; i++)   // every spurt feeds the pool
                pools[i] = (pools[i].t, pools[i].size, pools[i].grow + 0.08f * strength);
        }

        void LateUpdate()
        {
            if (claw != null && drip != null)
                drip.transform.position = claw.position;
            float k = Mathf.Clamp01((Time.time - started) / 4f);
            foreach (var (t, size, grow) in pools)
                if (t != null)
                    t.localScale = Vector3.one * Mathf.Lerp(t.localScale.x, size * Mathf.Min(1.4f, grow) * Mathf.Sqrt(k), Time.deltaTime * 1.5f);
        }
    }
}
