using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// A memory object (one of the six: advances the story and the threat) or a secret document (needed for the
    /// true endings). Text comes from Historia.json by id; reading it pauses the game. It stays where it is:
    /// only the first look counts towards progress (and stirs the creature); later looks just show the story.
    /// </summary>
    public class StoryItem : MonoBehaviour, IInteractable
    {
        public string id;

        StoryEntry Entry => StoryDatabase.Get(id);
        bool IsObject => Entry != null && Entry.tipo == "objeto";
        Light glow;

        /// <summary>Already looked at in this run.</summary>
        public bool Seen
        {
            get
            {
                var s = GameState.Instance;
                return s != null && (s.Objects.Contains(id) || s.Documents.Contains(id));
            }
        }

        void Start()
        {
            glow = Glow.Add(transform, IsObject ? Glow.Memory : Glow.Document);
        }

        void Update()
        {
            if (glow != null)   // the glow fades once it has been read, so new things stand out
                glow.intensity = Mathf.MoveTowards(glow.intensity, Seen ? 0.12f : 0.6f, Time.deltaTime);
        }

        public string Prompt(PlayerInteractor player)
        {
            var entry = Entry;
            if (entry == null)
                return null;
            if (Seen)
                return (IsObject ? "E - Volver a ver: " : "E - Volver a leer: ") + entry.titulo;
            return (IsObject ? "E - Examinar: " : "E - Leer: ") + entry.titulo;
        }

        public void Interact(PlayerInteractor player)
        {
            var entry = Entry;
            if (entry == null)
                return;
            bool first = !Seen;
            if (first)
                GameState.Instance.AddStory(entry);   // progress and threat, only once
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play2D(Sound.Recoger, first ? 0.6f : 0.3f);
            UIManager.Instance.ShowReading(entry);
        }
    }

    /// <summary>Faint light that helps spotting pickups in the dark; its colour tells what it is.</summary>
    public static class Glow
    {
        public static readonly Color Key = new Color(1f, 0.88f, 0.15f);        // keys: yellow
        public static readonly Color Document = new Color(1f, 0.5f, 0.12f);    // documents: orange
        public static readonly Color Memory = new Color(0.45f, 0.65f, 1f);     // the six memories: blue
        public static readonly Color Resource = new Color(0.35f, 1f, 0.4f);    // medicine, candles, photos: green

        public static Light Add(Transform parent, Color color, float intensity = 0.6f)
        {
            var glow = new GameObject("Brillo").AddComponent<Light>();
            glow.transform.SetParent(parent, false);
            glow.transform.localPosition = Vector3.up * 0.15f;
            glow.type = LightType.Point;
            glow.color = color;
            glow.intensity = intensity;
            glow.range = 1.2f;
            return glow;
        }
    }
}
