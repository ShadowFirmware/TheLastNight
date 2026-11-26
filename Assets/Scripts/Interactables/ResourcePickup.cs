using UnityEngine;

namespace TheLastNight
{
    public enum ResourceType { Medicamento, Fotografia, Vela }

    /// <summary>
    /// Sanity resources (design doc §5) lying in the house. Taking one puts it in the <see cref="Inventory"/>;
    /// it is used later from there: medicine +30, a lit candle burns in your hand for a while (sanity comes back slowly, losses are smaller), a photo of Lucía is
    /// looked at for +15 (PhotoController). If the four slots are full it stays where it is.
    /// </summary>
    public class ResourcePickup : MonoBehaviour, IInteractable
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
                return $"{Inventory.NameOf(type)} · Llevas los bolsillos llenos";
            return type switch
            {
                ResourceType.Medicamento => "E - Guardar el medicamento",
                ResourceType.Fotografia => "E - Guardar la foto de Lucía",
                _ => "E - Guardar la vela",
            };
        }

        public void Interact(PlayerInteractor player)
        {
            var inv = Inventory.Instance;
            if (inv == null || inv.IsFull)
            {
                player.Message("No te cabe nada más. Usa algo antes de tomar esto.");
                return;
            }
            GameState.Instance.MarkConsumed(name);   // before adding: adding takes the checkpoint
            inv.TryAdd(type);
            player.Message(type switch
            {
                ResourceType.Medicamento => "Las pastillas de mamá. Las guardas para cuando las necesites.",
                ResourceType.Fotografia => "Una foto de Lucía. La guardas en el bolsillo.",
                _ => "Una vela y unos cerillos. Los guardas.",
            });
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play2D(Sound.Recoger, 0.5f);
            Destroy(gameObject);
        }
    }
}
