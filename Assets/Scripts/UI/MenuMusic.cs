using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Music for the title screen and the co-op room: Lucía's lullaby, slowed a little and far away in a cold
    /// room, fading in on the menu and out as soon as the night starts (the house has its own sounds).
    /// Added by MenuManager; follows the master volume.
    /// </summary>
    public class MenuMusic : MonoBehaviour
    {
        const float Volume = 0.3f;
        AudioSource music;

        void Start()
        {
            if (AudioManager.Instance == null)
                return;
            var holder = new GameObject("MusicaMenu");
            holder.transform.SetParent(transform, false);
            music = holder.AddComponent<AudioSource>();
            music.clip = AudioManager.Instance.Get(Sound.CajaMusical);
            music.loop = true;
            music.pitch = 0.88f;
            music.volume = 0f;
            music.spatialBlend = 0f;
            music.ignoreListenerPause = true;
            var room = holder.AddComponent<AudioReverbFilter>();
            room.reverbPreset = AudioReverbPreset.Stoneroom;
            music.Play();
        }

        void Update()
        {
            if (music == null)
                return;
            bool menu = GameManager.Instance != null && GameManager.Instance.Phase == GamePhase.Menu;
            music.volume = Mathf.MoveTowards(music.volume, menu ? Volume : 0f, Time.unscaledDeltaTime * (menu ? 0.15f : 0.6f));
        }
    }
}
