using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Every new run puts Lucía's memories, the documents and the pickups (medicine, candles, photos) in different
    /// places: they trade spots with each other at random, so each one still lies where something was meant to lie
    /// (a table, a shelf, the floor of a room). Single player and co-op alike.
    ///   - A "seed" decides the draw: the same seed gives the same house. A continued run keeps its seed (it is in
    ///     the save), so things stay where they were; in co-op the host draws it and sends it with the start, so
    ///     everyone's house is the same.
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
            var items = Object.FindObjectsByType<StoryItem>(FindObjectsInactive.Include)
                .Where(s => !Fixed.Contains(s.id)).Cast<Component>()
                .Concat(Object.FindObjectsByType<ResourcePickup>(FindObjectsInactive.Include))
                .Where(c => c != null && (!Edition.IsDemo || demo == null || demo.InDemoFloors(c.transform.position)))
                .OrderBy(c => c.name).ThenBy(c => c.transform.position.x).ThenBy(c => c.transform.position.z)   // the same order on every computer
                .ToList();
            var spots = items.Select(c => c.transform.position).ToList();
            var rng = new System.Random(seed);
            for (int i = spots.Count - 1; i > 0; i--)   // Fisher-Yates
            {
                int j = rng.Next(i + 1);
                (spots[i], spots[j]) = (spots[j], spots[i]);
            }
            for (int i = 0; i < items.Count; i++)
                items[i].transform.position = spots[i];
            Physics.SyncTransforms();
            Debug.Log($"[Objetos] {items.Count} recuerdos, documentos y recursos repartidos al azar (semilla {seed})");
        }
    }
}
