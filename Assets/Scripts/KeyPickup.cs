using UnityEngine;

namespace TheLastNight
{
    /// <summary>A key lying in the house: keys unlock new areas (story objects drive the threat instead).</summary>
    public class KeyPickup : MonoBehaviour, IInteractable
    {
        public string keyId;

        void Start() => Glow.Add(transform, new Color(1f, 0.8f, 0.4f));

        public string Prompt(PlayerInteractor player) => $"E - Tomar la {KeyNames.Get(keyId)}";

        public void Interact(PlayerInteractor player)
        {
            GameState.Instance.MarkConsumed(name);
            GameState.Instance.AddKey(keyId);
            UIManager.Instance.Message($"Encontraste la {KeyNames.Get(keyId)}.");
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play2D(Sound.Recoger, 0.6f);
            Destroy(gameObject);
        }
    }
}
