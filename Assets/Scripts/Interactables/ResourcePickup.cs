using UnityEngine;

namespace TheLastNight
{
    public enum ResourceType { Medicamento, Fotografia, Vela }

    /// <summary>
    /// Sanity resources (design doc §5) lying in the house. Taking one puts it in the <see cref="Inventory"/>;
    /// it is used later from there: medicine +30, a lit candle burns in your hand for a while (sanity comes back slowly, losses are smaller), a photo of Lucía is
    /// looked at for +15 (PhotoController). If the four slots are full it stays where it is.
    /// </summary>
    public class ResourcePickup : MonoBehaviour, ISharedInteractable
    {
        public const float MedicineAmount = 30f;
        /// <summary>Candle: sanity losses are multiplied by this for <see cref="CandleSeconds"/>.</summary>
        public const float CandleLossMultiplier = 0.4f;
        public const float CandleSeconds = 90f;
        /// <summary>Candle: sanity restored per second while it burns (about +27 in all).</summary>
        public const float CandleRecoverPerSecond = 0.3f;

        public ResourceType type;

        void Start() => Glow.Add(transform, Glow.Resource, 0.45f);

        public string Prompt(PlayerInteractor player)
        {
            var inv = Inventory.Instance;
            if (inv != null && inv.IsFull)
                return Loc.F("pickup.full", Inventory.NameOf(type));
            return Loc.T("pickup.prompt." + type);
        }

        public void Interact(PlayerInteractor player)
        {
            var inv = Inventory.Instance;
            if (inv == null || inv.IsFull)
            {
                player.Message(Loc.T("pickup.noRoom"));
                return;
            }
            ApplyShared(0, true, player.transform.position);
        }

        // co-op: it goes into the pockets of whoever reached it first (HouseSync); a full pocket stays local
        public bool IsShared(PlayerInteractor player) => Inventory.Instance != null && !Inventory.Instance.IsFull;
        public bool HostAllows(int byPlayer) => true;

        public void ApplyShared(int byPlayer, bool mine, Vector3 at)
        {
            GameState.Instance.MarkConsumed(name);   // before adding: adding takes the checkpoint
            if (mine && Inventory.Instance != null)
            {
                Inventory.Instance.TryAdd(type);
                UIManager.Instance.Message(Loc.T("pickup.got." + type));
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play2D(Sound.Recoger, 0.5f);
            }
            Destroy(gameObject);
        }
    }
}
