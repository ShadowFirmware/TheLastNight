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
                return Loc.T("coffin.open");
            return Loc.T("coffin.notYet");
        }

        public void Interact(PlayerInteractor player)
        {
            var endings = EndingManager.Instance;
            if (endings != null && endings.KnowsEverything)
                endings.OpenLuciasCoffin();
        }
    }
}
