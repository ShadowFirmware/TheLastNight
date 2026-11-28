using System;
using System.Collections.Generic;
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
    /// direct-connection room has no voice). If the voice servers can't be reached it tries again a few times;
    /// the room page shows how it is going (and a button to try again). Options → Chat de voz switches it off.
    /// </summary>
    public class VoiceChat : MonoBehaviour
    {
        public enum State { Off, Connecting, On, Unavailable }

        public static VoiceChat Instance { get; private set; }
        public State Status { get; private set; } = State.Off;
        /// <summary>Why it couldn't connect (shown on the room page).</summary>
        public string LastError { get; private set; } = "";

        const int AudibleDistance = 24, ConversationalDistance = 2, Attempts = 4;
        string channel, room;
        float nextPosition, nextShout;
        int positionErrors;

        void Awake() => Instance = this;

        /// <summary>How many people are in this room's voice channel (you included).</summary>
        public int InChannel
        {
            get
            {
                try
                {
                    return Status == State.On && VivoxService.Instance.ActiveChannels.TryGetValue(channel, out var people) ? people.Count : 0;
                }
                catch (Exception) { return 0; }
            }
        }

        /// <summary>Join the voice channel of room <paramref name="roomCode"/>.</summary>
        public async void Join(string roomCode)
        {
            if (!Settings.VoiceChat || string.IsNullOrEmpty(roomCode) || Status == State.Connecting || Status == State.On)
                return;
            room = roomCode;
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                Status = State.Unavailable;   // a direct-connection room: no Unity services, no voice
                LastError = "";
                return;
            }
            Status = State.Connecting;
            channel = "tln_" + roomCode;
            for (int attempt = 1; attempt <= Attempts; attempt++)
            {
                try
                {
                    await VivoxService.Instance.InitializeAsync();
                    if (!VivoxService.Instance.IsLoggedIn)   // named after the connection, so each voice is matched to its player
                        await VivoxService.Instance.LoginAsync(new LoginOptions { DisplayName = "c" + LocalClient });
                    await VivoxService.Instance.JoinPositionalChannelAsync(channel, ChatCapability.AudioOnly,
                        new Channel3DProperties(AudibleDistance, ConversationalDistance, 1f, AudioFadeModel.InverseByDistance));
                    Status = State.On;
                    LastError = "";
                    positionErrors = 0;
                    transmitting = null;   // the microphone setting is applied on the next frame
                    Debug.Log($"[Voz] en el canal {channel} (intento {attempt})");
                    return;
                }
                catch (Exception e)
                {
                    LastError = e.Message;
                    Debug.LogWarning($"[Voz] intento {attempt} de {Attempts} falló: {e.Message}");
                    if (attempt < Attempts)
                        await Task.Delay(3000 * attempt);   // a network hiccup (the voice server's name not found...): wait and try again
                    if (this == null || room != roomCode)
                        return;   // left the room meanwhile
                }
            }
            Status = State.Unavailable;
        }

        /// <summary>The room page's "try again" button.</summary>
        public void Retry()
        {
            if (Status == State.Unavailable && !string.IsNullOrEmpty(room))
            {
                Status = State.Off;
                Join(room);
            }
        }

        public async Task LeaveAsync()
        {
            room = null;
            if (Status != State.On && Status != State.Connecting)
            {
                Status = State.Off;
                return;
            }
            Status = State.Off;
            try
            {
                await VivoxService.Instance.LeaveAllChannelsAsync();
                await VivoxService.Instance.LogoutAsync();
            }
            catch (Exception e) { Debug.LogWarning("[Voz] al salir: " + e.Message); }
        }

        static ulong LocalClient => Unity.Netcode.NetworkManager.Singleton != null ? Unity.Netcode.NetworkManager.Singleton.LocalClientId : 0;

        // ---------------------------------------------------------------- people
        readonly Dictionary<ulong, int> volumes = new Dictionary<ulong, int>();
        bool? transmitting;

        VivoxParticipant Find(ulong clientId)
        {
            if (Status != State.On)
                return null;
            try
            {
                if (!VivoxService.Instance.ActiveChannels.TryGetValue(channel, out var people))
                    return null;
                return clientId == LocalClient ? people.FirstOrDefault(p => p.IsSelf)
                                               : people.FirstOrDefault(p => !p.IsSelf && p.DisplayName == "c" + clientId);
            }
            catch (Exception) { return null; }
        }

        /// <summary>Is that player talking right now (you included)?</summary>
        public bool IsSpeaking(ulong clientId)
        {
            var p = Find(clientId);
            return p != null && p.SpeechDetected && !(clientId == LocalClient && transmitting == false);
        }

        /// <summary>Is that player in the voice channel?</summary>
        public bool HasVoice(ulong clientId) => Find(clientId) != null;

        /// <summary>How loud you hear that player, -50..50 (0 = as they are). Only for you.</summary>
        public int VolumeOf(ulong clientId) => volumes.TryGetValue(clientId, out var v) ? v : 0;

        public void SetVolume(ulong clientId, int volume)
        {
            volumes[clientId] = Mathf.Clamp(volume, -50, 50);
            var p = Find(clientId);
            if (p != null)
                try { p.SetLocalVolume(volumes[clientId]); } catch (Exception) { }
        }

        void ApplyMicrophone()
        {
            int mode = Settings.MicMode;
            bool want = mode == 0 || (mode == 1 && Controls.Held(GameAction.Hablar));
            if (transmitting == want)
                return;
            try
            {
                if (want) VivoxService.Instance.UnmuteInputDevice();
                else VivoxService.Instance.MuteInputDevice();
                transmitting = want;
            }
            catch (Exception e) { Debug.LogWarning("[Voz] micrófono: " + e.Message); }
        }

        void Update()
        {
            if (Status != State.On)
                return;
            ApplyMicrophone();   // every frame: push to talk must answer at once
            if (Time.unscaledTime < nextPosition)
                return;
            foreach (var kv in volumes)   // newcomers (or rejoined voices) get the volume you chose for them
            {
                var p = Find(kv.Key);
                if (p != null && p.LocalVolume != kv.Value)
                    try { p.SetLocalVolume(kv.Value); } catch (Exception) { }
            }
            nextPosition = Time.unscaledTime + 0.2f;
            var eye = Players.LocalView;
            if (eye == null)
                return;
            try
            {
                VivoxService.Instance.Set3DPosition(eye.gameObject, channel);   // you speak and listen from your head
                positionErrors = 0;
                ShoutCheck();
            }
            catch (Exception e)
            {
                // a moment's trouble (a scene reload, the channel still settling) must not silence the voice for good
                if (++positionErrors == 1 || positionErrors % 50 == 0)
                    Debug.LogWarning($"[Voz] posición ({positionErrors}): {e.Message}");
            }
        }

        /// <summary>Talking loud is a noise: the creature hears it (the guests' noises reach the host).</summary>
        void ShoutCheck()
        {
            if (Time.unscaledTime < nextShout || Players.LocalTransform == null || !Session.IsOnline)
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
