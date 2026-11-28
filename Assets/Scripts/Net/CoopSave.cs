using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// The co-op run's save, kept by the host in its own file (the single-player save is never touched):
    /// the group's keys, memories, documents, unlocked doors and what was taken. Saved at every change, like the
    /// single-player checkpoints. "Continuar partida en grupo" makes a room that starts from it: the host loads
    /// it and sends it to everyone. What each player carries and the cells are not saved: a continued run
    /// starts with everyone free at the entrance, pockets empty. A group ending deletes it.
    /// </summary>
    public static class CoopSave
    {
        [Serializable]
        class Data
        {
            public string[] keys, objects, documents, unlocked, consumed;
            public int seed;
        }

        /// <summary>The saved night's draw of where things are (ItemShuffle).</summary>
        public static int SavedSeed()
        {
            try { return Exists ? JsonUtility.FromJson<Data>(Read()).seed : 0; }
            catch (Exception) { return 0; }
        }

        public static string SavePath => Path.Combine(Application.persistentDataPath, "thelastnight_grupo.json");
        public static bool Exists => File.Exists(SavePath);

        /// <summary>Host: the group's progress as it stands, written to disk.</summary>
        public static void Save()
        {
            if (!Session.IsOnline || !Session.IsHost || GameState.Instance == null)
                return;
            try { File.WriteAllText(SavePath, Current()); }
            catch (IOException e) { Debug.LogWarning("No se pudo guardar la partida en grupo: " + e.Message); }
        }

        public static void Delete()
        {
            if (File.Exists(SavePath))
                File.Delete(SavePath);
        }

        /// <summary>The saved progress (empty when there is none).</summary>
        public static string Read() => Exists ? File.ReadAllText(SavePath) : "";

        static string Current()
        {
            var s = GameState.Instance;
            return JsonUtility.ToJson(new Data
            {
                keys = KeyRing.AllHeld.Where(k => !k.StartsWith("Celda")).ToArray(),   // everyone's keys; cells are not kept
                objects = s.Objects.ToArray(),
                documents = s.Documents.ToArray(),
                unlocked = s.UnlockedDoors.Where(d => !d.StartsWith("Puerta__Celda")).ToArray(),
                consumed = s.Consumed.Where(c => !c.StartsWith("Llave__Celda")).ToArray(),
                seed = ItemShuffle.Seed,
            });
        }

        /// <summary>Every computer: put the house in the saved state (right after the run starts).</summary>
        public static void Apply(string json)
        {
            if (string.IsNullOrEmpty(json))
                return;
            Data data;
            try { data = JsonUtility.FromJson<Data>(json); }
            catch (Exception e)
            {
                Debug.LogWarning("Partida en grupo dañada, se empieza de nuevo: " + e.Message);
                return;
            }
            var s = GameState.Instance;
            foreach (var k in data.keys ?? new string[0]) KeyRing.Give(k, 1);   // a continued night: the host has them
            foreach (var o in data.objects ?? new string[0]) s.Objects.Add(o);
            foreach (var d in data.documents ?? new string[0]) s.Documents.Add(d);
            foreach (var c in data.consumed ?? new string[0])
            {
                s.Consumed.Add(c);
                var go = GameObject.Find(c);
                if (go != null && !go.TryGetComponent<StoryItem>(out _))
                    UnityEngine.Object.Destroy(go);   // story items always stay
            }
            foreach (var u in data.unlocked ?? new string[0])
            {
                s.UnlockedDoors.Add(u);
                var go = GameObject.Find(u);
                if (go != null && go.TryGetComponent<Door>(out var door))
                    door.ForceUnlock();
            }
            if (ThreatManager.Instance != null)
                ThreatManager.Instance.SyncSilently();
            s.NotifyChanged();
            Debug.Log($"[Red] partida en grupo continuada: {s.Keys.Count} llaves, {s.Objects.Count} recuerdos, {s.Documents.Count} documentos");
        }
    }
}
