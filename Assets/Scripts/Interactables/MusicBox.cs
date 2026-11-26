using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Lucía's music box (design doc §5): restores sanity gradually while it plays nearby, but the lullaby
    /// carries through the house and draws the creature. Reusable after a cooldown.
    /// </summary>
    public class MusicBox : MonoBehaviour, IInteractable
    {
        public float recoverPerSecond = 1.6f;
        public float listenRadius = 6f;
        public float noiseRadius = 30f;
        public float cooldown = 60f;

        AudioSource playing;
        float readyAt, nextNoise;

        public string Prompt(PlayerInteractor player)
        {
            if (playing != null) return "La caja musical está sonando...";
            if (Time.time < readyAt) return "La cuerda está floja. Espera un poco.";
            return "E - Darle cuerda a la caja musical";
        }

        public void Interact(PlayerInteractor player)
        {
            if (playing != null || Time.time < readyAt || AudioManager.Instance == null)
                return;
            playing = AudioManager.Instance.PlayAt(Sound.CajaMusical, transform.position, 0.9f);
            readyAt = Time.time + cooldown;
            UIManager.Instance.Message("La canción de cuna de Lucía. Algo en la casa también la está escuchando.");
            if (LuciaVoices.Instance != null)   // she giggles along
                LuciaVoices.Instance.Say("risa", transform.position + Vector3.up * 0.4f, 0.8f);
        }

        void Update()
        {
            if (playing == null)
                return;
            var sanity = SanitySystem.Instance;
            if (sanity != null && Vector3.Distance(sanity.transform.position, transform.position) < listenRadius)
                sanity.Change(recoverPerSecond * Time.deltaTime);
            if (Time.time >= nextNoise)
            {
                nextNoise = Time.time + 2f;
                GameEvents.MakeNoise(transform.position, noiseRadius);
            }
        }
    }
}
