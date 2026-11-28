using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>Game-wide events so systems don't need to know about each other.</summary>
    public static class GameEvents
    {
        /// <summary>A sound the monster can hear: position and audible radius in metres.</summary>
        public static event Action<Vector3, float> Noise;
        public static void MakeNoise(Vector3 position, float radius) => Noise?.Invoke(position, radius);
    }

    [Serializable]
    public class StoryEntry
    {
        public string id, tipo, titulo, texto;
    }

    [Serializable]
    public class StoryFile
    {
        public string intro;
        public string[] amenaza;
        public StoryEntry[] entradas;
        public StoryEntry[] finales;
    }

    /// <summary>
    /// Narrative texts, loaded from Assets/Resources/Historia.json (Spanish) or Historia_&lt;code&gt;.json in the
    /// player's language (Loc). The ids are the same in every language.
    /// </summary>
    public static class StoryDatabase
    {
        static StoryFile data;

        public static StoryFile Data => data ??= JsonUtility.FromJson<StoryFile>(Loc.Resource("Historia").text);

        /// <summary>Forget the loaded texts (the language changed).</summary>
        public static void Reload() => data = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => data = null;

        public static StoryEntry Get(string id) =>
            Data.entradas.Concat(Data.finales).FirstOrDefault(e => e.id == id);

        public static int CountOf(string tipo) => Data.entradas.Count(e => e.tipo == tipo);
    }

    /// <summary>Progress of the current run: keys (unlock areas), objects (story + threat), documents (endings).</summary>
    public class GameState : MonoBehaviour
    {
        public const int MainObjects = 6;

        public static GameState Instance { get; private set; }

        public readonly HashSet<string> Keys = new HashSet<string>();
        public readonly HashSet<string> Objects = new HashSet<string>();
        public readonly HashSet<string> Documents = new HashSet<string>();
        public readonly HashSet<string> UnlockedDoors = new HashSet<string>();
        public readonly HashSet<string> Consumed = new HashSet<string>();

        /// <summary>Raised whenever progress changes (used for checkpoints, threat and UI).</summary>
        public event Action Changed;

        public int TotalDocuments => StoryDatabase.CountOf("documento");

        void Awake()
        {
            Instance = this;
        }

        public bool HasKey(string id) => Keys.Contains(id);

        public void AddKey(string id) { Keys.Add(id); Changed?.Invoke(); }

        /// <summary>A key leaves the group's hands (a cell key hidden again, co-op).</summary>
        public void RemoveKey(string id) { if (Keys.Remove(id)) Changed?.Invoke(); }

        public void AddStory(StoryEntry entry)
        {
            (entry.tipo == "objeto" ? Objects : Documents).Add(entry.id);
            Changed?.Invoke();
        }

        public void MarkUnlocked(string doorName) { UnlockedDoors.Add(doorName); Changed?.Invoke(); }

        /// <summary>Something else worth a checkpoint changed (what the player carries).</summary>
        public void NotifyChanged() => Changed?.Invoke();

        /// <summary>Pickups removed from the world, so a loaded save can remove them again.</summary>
        public void MarkConsumed(string objectName) => Consumed.Add(objectName);
    }
}
