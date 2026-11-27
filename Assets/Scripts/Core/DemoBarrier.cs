using UnityEngine;

namespace TheLastNight
{
    /// <summary>Boards nailed across a doorway in the demo: solid, and it tells the player what is behind.</summary>
    public class DemoBarrier : MonoBehaviour, IInteractable
    {
        [Tooltip("Which part of the house is behind (Idiomas: area.<this>)")]
        public string area = "atico";

        public string Prompt(PlayerInteractor player) => Loc.F("door.demo", Loc.T("area." + area));

        public void Interact(PlayerInteractor player)
        {
            player.Message(Loc.F("barrier.msg", Loc.T("area." + area)), 4f);
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayAt(Sound.Golpe, transform.position, 0.5f);
        }
    }
}
