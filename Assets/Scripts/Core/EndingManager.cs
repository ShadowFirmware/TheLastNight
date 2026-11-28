using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Endings (design doc §8), decided from verifiable variables:
    ///   final_escape   leave through the gate.
    ///   final_verdad   leave through the gate with all 6 objects and every secret document.
    ///   final_mansion  with everything collected, open Lucía's empty coffin in the crypt instead of leaving.
    ///                  Dying is also "La mansión": final_mansion_muerte (caught) / final_mansion_locura (sanity 0).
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
            if (Session.IsOnline && Players.LocalController != null && Players.LocalController.Caught)
                Finish("final_abandonado");   // co-op: the others got out; you are still in your cell
            else
                Finish(KnowsEverything ? "final_verdad" : "final_escape");
        }

        public void OpenLuciasCoffin()
        {
            Finish("final_mansion");
        }

        /// <summary>Death ends the run too: "La mansión" keeps Tomás (caught by the creature, or lost to madness).</summary>
        public void Die(bool madness)
        {
            Finish(madness ? "final_mansion_locura" : "final_mansion_muerte");
        }

        void Finish(string id)
        {
            var entry = StoryDatabase.Get(id);
            if (GameManager.Instance != null && entry != null)
                GameManager.Instance.EndGame(entry);
        }
    }
}
