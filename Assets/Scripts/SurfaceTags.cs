using UnityEngine;

namespace TheLastNight
{
    public enum Surface { Madera, Piedra, Hierba }

    /// <summary>
    /// What a mesh is made of, per triangle: each floor mesh has several materials (submeshes), so the editor
    /// stores where each submesh's triangles start and what that material sounds like underfoot (SceneBuilder).
    /// <see cref="Under"/> casts down from a point and answers wood, stone or grass.
    /// </summary>
    public class SurfaceTags : MonoBehaviour
    {
        public int[] triangleStart = new int[0];
        public Surface[] surface = new Surface[0];

        static readonly RaycastHit[] Hits = new RaycastHit[8];

        /// <summary>The material name decides the sound: grass and earth, stone (marble, tiles, concrete, paths, stone stairs) or wood.</summary>
        public static Surface FromMaterial(string material)
        {
            string m = material ?? "";
            if (m.Contains("Terreno") || m.Contains("Tierra") || m.Contains("Follaje"))
                return Surface.Hierba;
            if (m.Contains("Marmol") || m.Contains("Azulejo") || m.Contains("Concreto") || m.Contains("Camino")
                || m.Contains("Escalera") || m.Contains("Piedra") || m.Contains("MuroSotano") || m.Contains("Porcelana"))
                return Surface.Piedra;
            return Surface.Madera;
        }

        public Surface At(int triangle)
        {
            if (surface.Length == 0)
                return Surface.Madera;
            int lo = 0, hi = triangleStart.Length - 1;
            while (lo < hi)   // the last submesh starting at or before the triangle
            {
                int mid = (lo + hi + 1) / 2;
                if (triangleStart[mid] <= triangle) lo = mid; else hi = mid - 1;
            }
            return surface[lo];
        }

        /// <summary>What the feet at <paramref name="feet"/> are standing on (wood if nothing is known).</summary>
        public static Surface Under(Vector3 feet, Transform ignore = null)
        {
            int n = Physics.RaycastNonAlloc(feet + Vector3.up * 0.4f, Vector3.down, Hits, 1.6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Surface result = Surface.Madera;
            for (int i = 0; i < n; i++)
            {
                var h = Hits[i];
                if (ignore != null && h.collider.transform.IsChildOf(ignore))
                    continue;
                if (h.distance >= best)
                    continue;
                best = h.distance;
                var tags = h.collider.GetComponent<SurfaceTags>();
                result = tags != null ? tags.At(h.triangleIndex) : FromMaterial(h.collider.name);
            }
            return result;
        }
    }
}
