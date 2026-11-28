using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastNight
{
    /// <summary>
    /// Every new run puts Lucía's memories, the documents and the pickups (medicine, candles, photos) anywhere in
    /// the house: on the furniture where things were meant to lie, or in any room at all — the attic, the basement,
    /// the crypt — on the floor against a wall or a piece of furniture. Single player and co-op alike.
    ///   - New places come from the walkable floor (the creature's navmesh, which covers the whole house): indoors
    ///     only (a ceiling above), flat floor, nothing in the way, not in a doorway, not in the co-op cells, and
    ///     apart from each other.
    ///   - A "seed" decides the draw: the same seed gives the same house. A continued run keeps its seed (it is in
    ///     the save), so things stay where they were; in co-op the host draws it and sends it with the start, so
    ///     everyone's house is the same (the same build: the same navmesh, the same order).
    ///   - Julián's note stays in his skeleton's hand.
    ///   - In the demo only the ground and first floors take part, so everything stays inside what can be played.
    ///   - Seed 0 is the house as designed (old saves without a seed).
    /// </summary>
    public static class ItemShuffle
    {
        /// <summary>The draw of the current run (0 = nothing moved).</summary>
        public static int Seed { get; private set; }

        /// <summary>Tests: use this seed instead of a random one.</summary>
        public static int? ForceSeed;

        static readonly string[] Fixed = { "nota_julian" };
        const float Spacing = 2.2f;   // metres between two things

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Seed = 0;

        public static int NewSeed() => ForceSeed ?? Random.Range(1, int.MaxValue);

        /// <summary>Put everything in its place for <paramref name="seed"/>; call before anything is taken or indexed.</summary>
        public static void Apply(int seed)
        {
            Seed = seed;
            if (seed == 0)
                return;
            var demo = DemoMode.Instance;
            bool Allowed(Vector3 p) => !Edition.IsDemo || demo == null || demo.InDemoFloors(p);
            var items = Object.FindObjectsByType<StoryItem>(FindObjectsInactive.Include)
                .Where(s => !Fixed.Contains(s.id)).Cast<Component>()
                .Concat(Object.FindObjectsByType<ResourcePickup>(FindObjectsInactive.Include))
                .Where(c => c != null && Allowed(c.transform.position))
                .OrderBy(c => c.name).ThenBy(c => c.transform.position.x).ThenBy(c => c.transform.position.z)   // the same order on every computer
                .ToList();
            if (items.Count == 0)
                return;
            var rng = new System.Random(seed);

            // the players and the creature stand in different places on each computer: out of the way of the rays,
            // so every computer finds the same places
            var movers = new List<Collider>();
            foreach (var who in Object.FindObjectsByType<FirstPersonController>(FindObjectsInactive.Exclude))
                movers.AddRange(who.GetComponentsInChildren<Collider>().Where(c => c.enabled));
            foreach (var who in Object.FindObjectsByType<MonsterAI>(FindObjectsInactive.Exclude))
                movers.AddRange(who.GetComponentsInChildren<Collider>().Where(c => c.enabled));
            foreach (var c in movers)
                c.enabled = false;
            try
            {
                Place(items, rng, Allowed, seed);
            }
            finally
            {
                foreach (var c in movers)
                    if (c != null)
                        c.enabled = true;
            }
        }

        static void Place(List<Component> items, System.Random rng, System.Func<Vector3, bool> Allowed, int seed)
        {
            // how high each thing sits over what it lies on (kept wherever it goes)
            var lift = items.Select(c => HeightOverSurface(c)).ToList();

            // the places: where things were (furniture) and as many again on floors all over the house
            var spots = items.Select(c => (at: c.transform.position, floor: false)).ToList();
            var keepOut = KeepOut();
            foreach (var p in FloorSpots(rng, items.Count * 4, keepOut))
                if (Allowed(p))
                    spots.Add((p, true));
            Shuffle(spots, rng);

            var taken = new List<Vector3>();
            var fixedOnes = Object.FindObjectsByType<StoryItem>(FindObjectsInactive.Include).Where(s => Fixed.Contains(s.id)).Select(s => s.transform.position).ToList();
            taken.AddRange(fixedOnes);
            int onFloor = 0, k = 0;
            for (int i = 0; i < items.Count; i++)
            {
                // the next free place far enough from the others (if none is left, the closest call)
                int pick = -1;
                for (int s = k; s < spots.Count && pick < 0; s++)
                    if (taken.All(t => (t - spots[s].at).sqrMagnitude > Spacing * Spacing))
                        pick = s;
                if (pick < 0)
                    pick = k < spots.Count ? k : 0;
                var spot = spots[pick];
                spots.RemoveAt(pick);
                Vector3 to = spot.at;
                if (spot.floor)
                {
                    to.y += lift[i];
                    onFloor++;
                }
                items[i].transform.position = to;
                items[i].transform.rotation = Quaternion.Euler(0f, rng.Next(360), 0f) * Quaternion.Euler(items[i].transform.eulerAngles.x, 0f, items[i].transform.eulerAngles.z);
                taken.Add(to);
            }
            Physics.SyncTransforms();
            Debug.Log($"[Objetos] {items.Count} recuerdos, documentos y recursos repartidos al azar por toda la casa " +
                      $"({onFloor} en lugares nuevos; semilla {seed}; por altura: " +
                      string.Join(", ", taken.Skip(fixedOnes.Count).GroupBy(p => Mathf.FloorToInt(p.y / 3f) * 3).OrderBy(g => g.Key).Select(g => $"{g.Key}m:{g.Count()}")) + ")");
        }

        static void Shuffle<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)   // Fisher-Yates
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        /// <summary>Height of the thing's pivot over the surface right under it (its own colliders aside).</summary>
        static float HeightOverSurface(Component c)
        {
            Vector3 p = c.transform.position;
            float best = float.MaxValue;
            foreach (var hit in Physics.RaycastAll(p + Vector3.up * 0.05f, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore))
                if (hit.distance < best && !hit.collider.transform.IsChildOf(c.transform))
                    best = hit.distance;
            return best < float.MaxValue ? Mathf.Clamp(best - 0.05f, 0.02f, 0.3f) : 0.05f;
        }

        /// <summary>Doorways and the cells under the crypt: nothing is left there.</summary>
        static List<(Vector3 at, float radius)> KeepOut()
        {
            var list = new List<(Vector3, float)>();
            foreach (var d in Door.All)
                if (d != null)
                    list.Add((d.transform.position, 1.3f));
            for (int n = 1; n <= 4; n++)
            {
                var cell = CoopCapture.Cell(n);
                if (cell != null)
                    list.Add((cell.position, 3f));
            }
            return list;
        }

        /// <summary>
        /// Up to <paramref name="count"/> random points on the walkable floor, indoors, pushed against a wall or a
        /// piece of furniture (things lie by the walls, not in the middle of a room).
        /// </summary>
        static List<Vector3> FloorSpots(System.Random rng, int count, List<(Vector3 at, float radius)> keepOut)
        {
            var result = new List<Vector3>();
            var mesh = NavMesh.CalculateTriangulation();
            if (mesh.indices == null || mesh.indices.Length < 3)
                return result;
            int tris = mesh.indices.Length / 3;
            var area = new float[tris];
            float total = 0f;
            for (int t = 0; t < tris; t++)
            {
                Vector3 a = mesh.vertices[mesh.indices[t * 3]], b = mesh.vertices[mesh.indices[t * 3 + 1]], c = mesh.vertices[mesh.indices[t * 3 + 2]];
                total += Vector3.Cross(b - a, c - a).magnitude * 0.5f;
                area[t] = total;   // running sum: pick by area
            }
            for (int tries = 0; tries < count * 12 && result.Count < count; tries++)
            {
                double r = rng.NextDouble() * total;
                int t = System.Array.BinarySearch(area, (float)r);
                if (t < 0) t = ~t;
                t = Mathf.Clamp(t, 0, tris - 1);
                Vector3 a = mesh.vertices[mesh.indices[t * 3]], b = mesh.vertices[mesh.indices[t * 3 + 1]], c = mesh.vertices[mesh.indices[t * 3 + 2]];
                float u = (float)rng.NextDouble(), v = (float)rng.NextDouble();
                if (u + v > 1f) { u = 1f - u; v = 1f - v; }
                Vector3 p = a + (b - a) * u + (c - a) * v;

                // against the nearest wall or furniture, in one of 8 directions
                float start = (float)rng.NextDouble() * 360f, bestD = float.MaxValue;
                Vector3 bestDir = Vector3.zero;
                for (int d = 0; d < 8; d++)
                {
                    Vector3 dir = Quaternion.Euler(0f, start + d * 45f, 0f) * Vector3.forward;
                    if (Physics.Raycast(p + Vector3.up * 0.25f, dir, out var wall, 1.5f, ~0, QueryTriggerInteraction.Ignore) && wall.distance < bestD)
                    {
                        bestD = wall.distance;
                        bestDir = dir;
                    }
                }
                if (bestD == float.MaxValue)
                    continue;   // the middle of a room
                p += bestDir * Mathf.Max(0f, bestD - 0.3f);

                if (!Physics.Raycast(p + Vector3.up * 0.4f, Vector3.down, out var floor, 1f, ~0, QueryTriggerInteraction.Ignore) || floor.normal.y < 0.95f)
                    continue;   // stairs, slopes, nothing under it
                p = floor.point;
                if (!Physics.Raycast(p + Vector3.up * 0.3f, Vector3.up, 6f, ~0, QueryTriggerInteraction.Ignore))
                    continue;   // open sky: the garden, not the house
                if (Physics.CheckSphere(p + Vector3.up * 0.25f, 0.18f, ~0, QueryTriggerInteraction.Ignore))
                    continue;   // inside a piece of furniture
                if (keepOut.Any(k => (k.at - p).sqrMagnitude < k.radius * k.radius))
                    continue;
                if (result.Any(q => (q - p).sqrMagnitude < 1f))
                    continue;
                result.Add(p);
            }
            return result;
        }
    }
}
