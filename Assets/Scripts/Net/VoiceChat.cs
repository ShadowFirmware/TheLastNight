using System;
using System.Linq;
using System.Threading.Tasks;
using Unity.Services.Core;
using Unity.Services.Vivox;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Proximity voice chat for co-op rooms (Vivox): you hear the others from where they stand, louder when they
    /// are close, gone beyond ~24 m; and the creature (on the host) hears whoever talks loud. It joins the room's
    /// channel as soon as you are in a room with a code (internet rooms: it needs Unity Gaming Services, so a
    /// direct-connection room has no voice). Options → Chat de voz switches it off.
    /// </summary>
    public class VoiceChat : MonoBehaviour
    {
        public enum State { Off, Connecting, On, Unavailable }

        public static VoiceChat Instance { get; private set; }
        public State Status { get; private set; } = State.Off;

        const int AudibleDistance = 24, ConversationalDistance = 2;
        string channel;
        float nextPosition, nextShout;

        void Awake() => Instance = this;

        /// <summary>Join the voice channel of room <paramref name="room"/>.</summary>
        public async void Join(string room)
        {
            if (!Settings.VoiceChat || string.IsNullOrEmpty(room) || Status == State.Connecting || Status == State.On)
                return;
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                Status = State.Unavailable;   // a direct-connection room: no Unity services, no voice
                return;
            }
            Status = State.Connecting;
            channel = "tln_" + room;
            try
            {
                await VivoxService.Instance.InitializeAsync();
                if (!VivoxService.Instance.IsLoggedIn)
                    await VivoxService.Instance.LoginAsync(new LoginOptions());
                await VivoxService.Instance.JoinPositionalChannelAsync(channel, ChatCapability.AudioOnly,
                    new Channel3DProperties(AudibleDistance, ConversationalDistance, 1f, AudioFadeModel.InverseByDistance));
                Status = State.On;
                Debug.Log("[Voz] en el canal " + channel);
            }
            catch (Exception e)
            {
                Status = State.Unavailable;
                Debug.LogWarning("[Voz] no disponible: " + e.Message);
            }
        }

        public async Task LeaveAsync()
        {
            if (Status != State.On && Status != State.Connecting)
                return;
            Status = State.Off;
            try
            {
                await VivoxService.Instance.LeaveAllChannelsAsync();
                await VivoxService.Instance.LogoutAsync();
            }
            catch (Exception e) { Debug.LogWarning("[Voz] al salir: " + e.Message); }
        }

        void Update()
        {
            if (Status != State.On || Time.unscaledTime < nextPosition)
                return;
            nextPosition = Time.unscaledTime + 0.2f;
            var eye = Players.LocalView;
            if (eye == null)
                return;
            try
            {
                VivoxService.Instance.Set3DPosition(eye.gameObject, channel);   // you speak and listen from your head
                ShoutCheck();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Voz] " + e.Message);
                Status = State.Unavailable;
            }
        }

        /// <summary>Talking loud is a noise: the creature hears it (the guests' noises reach the host).</summary>
        void ShoutCheck()
        {
            if (Time.unscaledTime < nextShout || Players.LocalTransform == null)
                return;
            if (!VivoxService.Instance.ActiveChannels.TryGetValue(channel, out var people))
                return;
            var me = people.FirstOrDefault(p => p.IsSelf);
            if (me != null && me.SpeechDetected && me.AudioEnergy > 0.65)
            {
                nextShout = Time.unscaledTime + 1.5f;
                GameEvents.MakeNoise(Players.LocalTransform.position, 9f);
            }
        }
    }
}
