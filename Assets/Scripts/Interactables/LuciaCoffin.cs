using UnityEngine;

namespace TheLastNight
{
    /// <summary>Lucía's empty coffin in the crypt: the special condition of the third ending.</summary>
    public class LuciaCoffin : MonoBehaviour, IInteractable
    {
        public string Prompt(PlayerInteractor player)
        {
            var endings = EndingManager.Instance;
            if (endings != null && endings.KnowsEverything)
                return "E - Abrir el ataúd de Lucía";
            return "«LUCÍA ALBARRÁN · 1988–1996». La tapa está suelta... todavía no sabes lo suficiente.";
        }

        public void Interact(PlayerInteractor player)
        {
            var endings = EndingManager.Instance;
            if (endings != null && endings.KnowsEverything)
                endings.OpenLuciasCoffin();
        }
    }
}
