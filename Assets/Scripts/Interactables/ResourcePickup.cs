using UnityEngine;

namespace TheLastNight
{
    public enum ResourceType { Medicamento, Fotografia, Vela }

    /// <summary>
    /// Sanity resources (design doc §5): medicine +30, candle slows sanity loss for a while, photos of Lucía are
    /// carried and looked at later with Q (+15, see PhotoController).
    /// </summary>
    public class ResourcePickup : MonoBehaviour, IInteractable
    {
        public ResourceType type;
        public float medicine = 30f;
        [Tooltip("Candle: sanity losses are multiplied by this")] public float candleLossMultiplier = 0.4f;
        public float candleSeconds = 90f;

        void Start() => Glow.Add(transform, new Color(1f, 0.85f, 0.6f), 0.35f);

        public string Prompt(PlayerInteractor player) => type switch
        {
            ResourceType.Medicamento => "E - Tomar el medicamento",
            ResourceType.Fotografia => "E - Guardar la foto de Lucía",
            _ => "E - Encender la vela",
        };

        public void Interact(PlayerInteractor player)
        {
            var sanity = SanitySystem.Instance;
            switch (type)
            {
                case ResourceType.Medicamento:
                    sanity.Change(medicine);
                    UIManager.Instance.Message("Las pastillas de mamá. El temblor de las manos se calma.");
                    break;
                case ResourceType.Fotografia:   // carried: taken out later with Q (PhotoController)
                    PhotoController.Instance.AddCharge();
                    UIManager.Instance.Message("Una foto de Lucía. La guardas en el bolsillo. (Q para mirarla)");
                    break;
                default:
                    sanity.ReduceLosses(candleLossMultiplier, candleSeconds);
                    UIManager.Instance.Message("La llama no da mucha luz, pero hace que el miedo pese menos.");
                    break;
            }
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play2D(Sound.Recoger, 0.5f);
            GameState.Instance.MarkConsumed(name);
            Destroy(gameObject);
        }
    }
}
