using UnityEngine;

namespace TheLastNight
{
    /// <summary>Lucía's empty coffin in the crypt: the special condition of the third ending.</summary>
    public class LuciaCoffin : MonoBehaviour, ISharedInteractable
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

        // co-op: what the group found opens it, and it ends the night for the whole group
        static bool Ready => EndingManager.Instance != null && EndingManager.Instance.KnowsEverything;
        public bool IsShared(PlayerInteractor player) => Ready;
        public bool HostAllows(int byPlayer) => Ready;
        public void ApplyShared(int byPlayer, bool mine, Vector3 at) => EndingManager.Instance.OpenLuciasCoffin();
    }
}
