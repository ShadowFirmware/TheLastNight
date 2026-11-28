using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Checkpoints: one is taken at the start and every time progress changes (key, object, document, unlocked door,
    /// inventory).
    /// It is written to disk so the run continues after closing the game. F9 wipes it and restarts.
    /// </summary>
    public class SaveManager : MonoBehaviour
    {
        [Serializable]
        class SaveData
        {
            public float[] position;
            public float yaw;
            public float sanity;
            public string[] keys, objects, documents, unlocked, consumed, inventory;
            /// <summary>Where things were put (ItemShuffle); 0 in saves from before it.</summary>
            public int seed;
        }

        /// <summary>The draw of the saved run (0 when there is none, or it is older than ItemShuffle).</summary>
        public static int SavedSeed()
        {
            if (!HasSave)
                return 0;
            try { return JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath)).seed; }
            catch (Exception) { return 0; }
        }

        public static SaveManager Instance { get; private set; }
        public static string SavePath => Path.Combine(Application.persistentDataPath, "thelastnight_partida.json");

        public bool LoadedFromSave { get; private set; }

        FirstPersonController player;
        Vector3 checkpointPosition;
        float checkpointYaw;
        float checkpointSanity = 100f;

        void Awake()
        {
            Instance = this;
        }

        public static bool HasSave => File.Exists(SavePath);

        /// <summary>Called when the run starts from the menu: continue the saved run or start over.</summary>
        public void Begin(bool continueSaved)
        {
            player = Players.LocalController;
            if (continueSaved && HasSave)
                Load();
            else
            {
                DeleteSave();
                Checkpoint();
            }
            GameState.Instance.Changed -= Checkpoint;
            GameState.Instance.Changed += Checkpoint;
        }

        void OnDestroy()
        {
            if (GameState.Instance != null)
                GameState.Instance.Changed -= Checkpoint;
        }

        public void Checkpoint()
        {
            if (player == null)
                return;
            checkpointPosition = player.SafePosition;
            checkpointYaw = player.transform.eulerAngles.y;
            checkpointSanity = SanitySystem.Instance != null ? SanitySystem.Instance.Value : 100f;
            var s = GameState.Instance;
            var data = new SaveData
            {
                position = new[] { checkpointPosition.x, checkpointPosition.y, checkpointPosition.z },
                yaw = checkpointYaw,
                sanity = checkpointSanity,
                keys = s.Keys.ToArray(), objects = s.Objects.ToArray(), documents = s.Documents.ToArray(),
                unlocked = s.UnlockedDoors.ToArray(), consumed = s.Consumed.ToArray(),
                inventory = Inventory.Instance != null ? Inventory.Instance.Save() : null,
                seed = ItemShuffle.Seed,
            };
            try { File.WriteAllText(SavePath, JsonUtility.ToJson(data)); }
            catch (IOException e) { Debug.LogWarning("No se pudo guardar la partida: " + e.Message); }
        }

        /// <summary>Back to the last checkpoint after a capture; progress is kept.</summary>
        public void RespawnAtCheckpoint()
        {
            player.Teleport(checkpointPosition, checkpointYaw);
            if (SanitySystem.Instance != null)
                SanitySystem.Instance.Value = Mathf.Max(checkpointSanity, 50f);
        }

        void Load()
        {
            SaveData data;
            try { data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath)); }
            catch (Exception e)
            {
                Debug.LogWarning("Partida guardada dañada, empezando de nuevo: " + e.Message);
                Checkpoint();
                return;
            }
            var s = GameState.Instance;
            foreach (var k in data.keys) s.Keys.Add(k);
            foreach (var o in data.objects) s.Objects.Add(o);
            foreach (var d in data.documents) s.Documents.Add(d);
            foreach (var c in data.consumed)
            {
                s.Consumed.Add(c);
                var go = GameObject.Find(c);
                if (go != null && !go.TryGetComponent<StoryItem>(out _)) Destroy(go);   // story items always stay
            }
            foreach (var u in data.unlocked)
            {
                s.UnlockedDoors.Add(u);
                var go = GameObject.Find(u);
                if (go != null && go.TryGetComponent<Door>(out var door)) door.ForceUnlock();
            }
            if (Inventory.Instance != null)
                Inventory.Instance.Load(data.inventory);
            checkpointPosition = new Vector3(data.position[0], data.position[1], data.position[2]);
            checkpointYaw = data.yaw;
            checkpointSanity = data.sanity;
            LoadedFromSave = true;
            RespawnAtCheckpoint();
            if (SanitySystem.Instance != null)
                SanitySystem.Instance.Value = data.sanity;
            if (ThreatManager.Instance != null)
                ThreatManager.Instance.SyncSilently();   // no "the house awakens" message for old progress
        }

        public static void DeleteSave()
        {
            if (File.Exists(SavePath))
                File.Delete(SavePath);
        }
    }
}
