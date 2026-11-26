using UnityEngine;

namespace TheLastNight
{
    /// <summary>Boards nailed across a doorway in the demo: solid, and it tells the player what is behind.</summary>
    public class DemoBarrier : MonoBehaviour, IInteractable
    {
        public string area = "El ático";

        public string Prompt(PlayerInteractor player) => $"{area} · Disponible en el juego completo";

        public void Interact(PlayerInteractor player)
        {
            player.Message($"Tablas clavadas, firmes. {area} estará disponible en el juego completo.", 4f);
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayAt(Sound.Golpe, transform.position, 0.5f);
        }
    }
}
