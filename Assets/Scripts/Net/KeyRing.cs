using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Co-op: every key is in someone's pocket. Whoever picks a key up holds it, and only they can open its door
    /// (a locked part of the house, or a friend's cell); the others are told who found it. If the holder is
    /// caught or faints, their keys fall where they were, for anyone to pick up. Every computer keeps the same
    /// ring (the changes come through HouseSync / CoopCapture); this player's own keys are also in their
    /// GameState.Keys (the list on screen, the objectives). Alone, keys are simply yours (GameState).
    /// </summary>
    public static class KeyRing
    {
        static readonly Dictionary<string, int> holders = new Dictionary<string, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => holders.Clear();

        /// <summary>A run starts.</summary>
        public static void Begin() => holders.Clear();

        /// <summary>Player <paramref name="number"/> now holds <paramref name="key"/>.</summary>
        public static void Give(string key, int number)
        {
            holders[key] = number;
            if (number == HouseSync.LocalNumber && GameState.Instance != null)
                GameState.Instance.AddKey(key);
        }

        /// <summary>Nobody holds <paramref name="key"/> any more (dropped, or a cell key hidden again).</summary>
        public static void Take(string key)
        {
            holders.Remove(key);
            if (GameState.Instance != null)
                GameState.Instance.RemoveKey(key);
        }

        public static bool Holds(int number, string key) => holders.TryGetValue(key, out var n) && n == number;
        public static int HolderOf(string key) => holders.TryGetValue(key, out var n) ? n : 0;
        public static List<string> HeldBy(int number) => holders.Where(kv => kv.Value == number).Select(kv => kv.Key).OrderBy(k => k).ToList();
        public static IEnumerable<string> AllHeld => holders.Keys.OrderBy(k => k);
    }
}
