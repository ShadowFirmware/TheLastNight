using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// The demo (<see cref="Edition.IsDemo"/>): boards up the attic doorways (<see cref="barriers"/>), takes away
    /// the keys that only open closed areas, and once every memory and document of the ground and first floors
    /// has been found, ends the run with "final_demo" (buy the game / support it). In the full game it does nothing.
    /// The basement and the mausoleum are closed by their doors (Door.demoArea).
    /// </summary>
    public class DemoMode : MonoBehaviour
    {
        [Tooltip("Boards across the attic doorways (inactive in the full game)")]
        public GameObject barriers;
        [Tooltip("Keys that only open what the demo keeps closed")]
        public string[] hiddenKeys = { "Sotano" };
        [Tooltip("Height range (m) of the floors the demo opens: ground and first floor")]
        public Vector2 floors = new Vector2(-1.5f, 6.5f);

        public static DemoMode Instance { get; private set; }

        /// <summary>Ids of the memories and documents the demo asks for.</summary>
        public readonly List<string> Required = new List<string>();
        public int Found => Required.Count(id => GameState.Instance != null &&
                                                 (GameState.Instance.Objects.Contains(id) || GameState.Instance.Documents.Contains(id)));
        public bool Complete => Required.Count > 0 && Found >= Required.Count;

        /// <summary>How many memories ("objeto") or documents ("documento") the demo asks for, and how many are found.</summary>
        public int TotalOf(string tipo) => Required.Count(id => StoryDatabase.Get(id)?.tipo == tipo);
        public int FoundOf(string tipo) => Required.Count(id => StoryDatabase.Get(id)?.tipo == tipo && GameState.Instance != null &&
                                                                (GameState.Instance.Objects.Contains(id) || GameState.Instance.Documents.Contains(id)));

        float completeSince = -1f;
        bool ended;

        void Awake()
        {
            Instance = this;
            if (barriers != null)
                barriers.SetActive(Edition.IsDemo);
            if (!Edition.IsDemo)
                return;
            foreach (var key in FindObjectsByType<KeyPickup>(FindObjectsInactive.Include))
                if (hiddenKeys.Contains(key.keyId))
                    key.gameObject.SetActive(false);
            Required.AddRange(FindObjectsByType<StoryItem>(FindObjectsInactive.Include)
                .Where(s => InDemoFloors(s.transform.position))
                .Select(s => s.id).Distinct().OrderBy(id => id));
        }

        /// <summary>On the ground or first floor (what the demo lets you explore).</summary>
        public bool InDemoFloors(Vector3 p) => p.y > floors.x && p.y < floors.y;

        void Update()
        {
            if (!Edition.IsDemo || ended || GameManager.Instance == null || GameManager.Instance.Phase != GamePhase.Playing)
                return;
            // wait until the last page has been read and closed, then a breath before the end
            bool reading = UIManager.Instance != null && UIManager.Instance.BlocksInput;
            if (!Complete || reading)
            {
                completeSince = -1f;
                return;
            }
            if (completeSince < 0f)
                completeSince = Time.time;
            if (Time.time - completeSince < 1.5f)
                return;
            ended = true;
            var entry = StoryDatabase.Get("final_demo");
            if (entry != null)
                GameManager.Instance.EndGame(entry);
        }
    }
}
