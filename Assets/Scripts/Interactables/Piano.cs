using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// The grand piano in the music room. Pressing its keys plays Lucía's lullaby on an out-of-tune piano: it
    /// calms you a little (her song), but a piano fills the whole house and the creature comes to it. While it
    /// plays it cannot be played again; afterwards it rests a while. In co-op anyone can play it and everyone
    /// hears it (HouseSync). Built by SceneBuilder at the "Piano__" marker over the keyboard.
    /// </summary>
    public class Piano : MonoBehaviour, ISharedInteractable
    {
        public float recoverPerSecond = 0.8f;
        public float listenRadius = 7f;
        public float noiseRadius = 40f;
        public float cooldown = 25f;

        AudioSource playing;
        float readyAt, nextNoise;

        /// <summary>Tests: the piano is sounding.</summary>
        public bool IsPlaying => playing != null && playing.isPlaying;

        public string Prompt(PlayerInteractor player)
        {
            if (IsPlaying) return Loc.T("piano.playing");
            if (Time.time < readyAt) return Loc.T("piano.rest");
            return Loc.T("piano.play");
        }

        public void Interact(PlayerInteractor player) => ApplyShared(0, true, player.transform.position);

        bool Ready => !IsPlaying && Time.time >= readyAt;
        public bool IsShared(PlayerInteractor player) => Ready;
        public bool HostAllows(int byPlayer) => Ready;

        public void ApplyShared(int byPlayer, bool mine, Vector3 at)
        {
            if (!Ready || AudioManager.Instance == null)
                return;
            playing = AudioManager.Instance.PlayAt(Sound.Piano, transform.position, 1f);
            if (playing != null)
            {
                playing.maxDistance = Mathf.Max(playing.maxDistance, 30f);   // it carries through the house
                readyAt = Time.time + playing.clip.length + cooldown;
            }
            if (mine && UIManager.Instance != null)
                UIManager.Instance.Message(Loc.T("piano.msg"));
            GameEvents.MakeNoise(transform.position, noiseRadius);
            nextNoise = Time.time + 2f;
        }

        void Update()
        {
            if (!IsPlaying)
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
