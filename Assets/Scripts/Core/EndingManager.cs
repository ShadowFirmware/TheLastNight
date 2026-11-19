using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Endings (design doc §8), decided from verifiable variables:
    ///   final_escape   leave through the gate.
    ///   final_verdad   leave through the gate with all 6 objects and every secret document.
    ///   final_mansion  with everything collected, open Lucía's empty coffin in the crypt instead of leaving.
    /// </summary>
    public class EndingManager : MonoBehaviour
    {
        public static EndingManager Instance { get; private set; }

        void Awake()
        {
            Instance = this;
        }

        public bool HasAllObjects => GameState.Instance.Objects.Count >= GameState.MainObjects;
        public bool HasAllDocuments => GameState.Instance.Documents.Count >= GameState.Instance.TotalDocuments;
        public bool KnowsEverything => HasAllObjects && HasAllDocuments;

        public void Escape()
        {
            Finish(KnowsEverything ? "final_verdad" : "final_escape");
        }

        public void OpenLuciasCoffin()
        {
            Finish("final_mansion");
        }

        void Finish(string id)
        {
            var entry = StoryDatabase.Get(id);
            if (GameManager.Instance != null && entry != null)
                GameManager.Instance.EndGame(entry);
        }
    }
}
