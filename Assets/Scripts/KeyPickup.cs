using UnityEngine;

namespace TheLastNight
{
    /// <summary>A key lying in the house: keys unlock new areas (story objects drive the threat instead).</summary>
    public class KeyPickup : MonoBehaviour, ISharedInteractable
    {
        public string keyId;

        void Start() => Glow.Add(transform, Glow.Key);

        public string Prompt(PlayerInteractor player) => Loc.F("key.take", KeyNames.Get(keyId));

        public void Interact(PlayerInteractor player) => ApplyShared(0, true, player.transform.position);

        // co-op: keys belong to the group (HouseSync)
        public bool IsShared(PlayerInteractor player) => true;
        public bool HostAllows(int byPlayer) => gameObject.activeInHierarchy;

        /// <summary>A cell key (co-op): put away when used, it turns up again if someone is caught again.</summary>
        bool Reusable => keyId != null && keyId.StartsWith("Celda");

        public void ApplyShared(int byPlayer, bool mine, Vector3 at)
        {
            GameState.Instance.MarkConsumed(name);
            if (Session.IsOnline)
                KeyRing.Give(keyId, byPlayer);   // co-op: only in the pocket of whoever took it
            else
                GameState.Instance.AddKey(keyId);
            UIManager.Instance.Message(mine ? Loc.F("key.found", KeyNames.Get(keyId))
                                            : Loc.F("net.foundKey", HouseSync.PlayerName(byPlayer), KeyNames.Get(keyId)));
            if (mine && AudioManager.Instance != null)
                AudioManager.Instance.Play2D(Sound.Recoger, 0.6f);
            if (Reusable || Session.IsOnline)   // co-op keys can fall to the floor again (CoopCapture)
                gameObject.SetActive(false);
            else
                Destroy(gameObject);
        }
    }
}
