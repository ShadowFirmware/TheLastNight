using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// A memory object (one of the six: advances the story and the threat) or a secret document (needed for the
    /// true endings). Text comes from Historia.json by id; reading it pauses the game.
    /// </summary>
    public class StoryItem : MonoBehaviour, IInteractable
    {
        public string id;

        StoryEntry Entry => StoryDatabase.Get(id);

        void Start()
        {
            Glow.Add(transform, Entry != null && Entry.tipo == "objeto" ? new Color(0.7f, 0.8f, 1f) : new Color(1f, 0.9f, 0.7f));
        }

        public string Prompt(PlayerInteractor player) =>
            Entry == null ? null : (Entry.tipo == "objeto" ? "E - Tomar: " : "E - Leer: ") + Entry.titulo;

        public void Interact(PlayerInteractor player)
        {
            var entry = Entry;
            if (entry == null)
                return;
            GameState.Instance.MarkConsumed(name);
            GameState.Instance.AddStory(entry);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play2D(Sound.Recoger, 0.6f);
            UIManager.Instance.ShowReading(entry);
            Destroy(gameObject);
        }
    }

    /// <summary>Faint light that helps spotting pickups in the dark.</summary>
    public static class Glow
    {
        public static void Add(Transform parent, Color color, float intensity = 0.6f)
        {
            var glow = new GameObject("Brillo").AddComponent<Light>();
            glow.transform.SetParent(parent, false);
            glow.transform.localPosition = Vector3.up * 0.15f;
            glow.type = LightType.Point;
            glow.color = color;
            glow.intensity = intensity;
            glow.range = 1.2f;
        }
    }
}
