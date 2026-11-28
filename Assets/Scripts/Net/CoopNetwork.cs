using System;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// The co-op mode's connection (the single-player mode never creates it). The host makes a room and gets a
    /// six-letter code (Unity Relay through Multiplayer Services: works over the internet without opening
    /// ports); the others type the code to join; up to 4 players. The host starts the run for everyone.
    /// For tests and LAN parties a direct connection by IP also exists ("-red directo [ip]" on the command line).
    /// The host is the authority: from phase 2 on it decides what happens in the house.
    /// </summary>
    public class CoopNetwork : MonoBehaviour
    {
        public enum State { Idle, Connecting, InRoom, Failed }

        public const int MaxPlayers = 4;
        const ushort DirectPort = 7979;
        const string StartMessage = "tln_empezar";

        public static CoopNetwork Instance { get; private set; }

        /// <summary>Something to tell the player on the menu after leaving a room (the host closed it...).</summary>
        public static string Notice;

        public State Status { get; private set; } = State.Idle;
        /// <summary>Room code to share (empty for a direct connection).</summary>
        public string Code { get; private set; } = "";
        /// <summary>Why the last attempt failed, ready to show.</summary>
        public string Error { get; private set; } = "";
        public bool IsHost => net != null && net.IsHost;
        public bool Direct => direct;
        public int PlayerCount => NetAvatar.All.Count;

        /// <summary>Host: start from the group save (CoopSave) instead of a fresh house.</summary>
        public bool ContinueSaved { get; set; }

        NetworkManager net;
        ISession session;
        bool direct, leaving, started;
        string directAddress = "127.0.0.1";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            Notice = null;
        }

        /// <summary>The connection object, created the first time the co-op menu needs it.</summary>
        public static CoopNetwork Ensure()
        {
            if (Instance != null)
                return Instance;
            var prefab = Resources.Load<GameObject>("Red/Avatar");
            var go = new GameObject("Red");
            go.SetActive(false);
            var transport = go.AddComponent<UnityTransport>();
            var nm = go.AddComponent<NetworkManager>();
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                PlayerPrefab = prefab,
                EnableSceneManagement = false,   // everyone already has the mansion loaded
                ConnectionApproval = true,       // only players with this very same build (see Approve)
                ConnectionData = System.Text.Encoding.UTF8.GetBytes(BuildId),
            };
            nm.ConnectionApprovalCallback = Approve;
            var coop = go.AddComponent<CoopNetwork>();
            go.AddComponent<VoiceChat>();
            coop.net = nm;
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-red");
            if (i >= 0 && i + 1 < args.Length && args[i + 1] == "directo")
            {
                coop.direct = true;
                if (i + 2 < args.Length && !args[i + 2].StartsWith("-"))
                    coop.directAddress = args[i + 2];
            }
            go.SetActive(true);
            if (prefab != null)
                nm.AddNetworkPrefab(prefab);
            else
                Debug.LogError("[Red] falta Resources/Red/Avatar (TheLastNight → Armar prefab de multijugador)");
            nm.OnClientStarted += coop.OnStarted;
            nm.OnClientDisconnectCallback += coop.OnDisconnected;
            Instance = coop;
            return coop;
        }

        /// <summary>This exact build (changes with every build): two different builds don't play together well.</summary>
        static string BuildId => Application.buildGUID ?? "";
        const string WrongBuild = "tln_version";

        /// <summary>Host: let someone in only if they run the same build of the game.</summary>
        static void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            string theirs = request.Payload != null ? System.Text.Encoding.UTF8.GetString(request.Payload) : "";
            bool same = request.ClientNetworkId == NetworkManager.ServerClientId || BuildId.Length == 0 || theirs == BuildId;
            response.Approved = same;
            response.CreatePlayerObject = same;
            if (!same)
            {
                response.Reason = WrongBuild;
                Debug.LogWarning($"[Red] rechazado el jugador {request.ClientNetworkId}: otra versión del juego ({theirs} ≠ {BuildId})");
            }
        }

        /// <summary>Tests: connect by IP instead of a room code.</summary>
        public void UseDirect(string address = "127.0.0.1")
        {
            direct = true;
            directAddress = address;
        }

        // ------------------------------------------------------------------ rooms
        public async void Host()
        {
            if (Status == State.Connecting || Status == State.InRoom)
                return;
            Begin();
            try
            {
                if (direct)
                {
                    net.GetComponent<UnityTransport>().SetConnectionData("0.0.0.0", DirectPort, "0.0.0.0");
                    if (!net.StartHost())
                        throw new Exception("StartHost");
                }
                else
                {
                    await SignIn();
                    var options = new SessionOptions { MaxPlayers = MaxPlayers }.WithRelayNetwork();
                    session = await MultiplayerService.Instance.CreateSessionAsync(options);
                    Code = session.Code;
                }
                Status = State.InRoom;
                if (!direct) GetComponent<VoiceChat>().Join(Code);   // proximity voice from the lobby on
                Debug.Log($"[Red] sala creada{(direct ? " (directa)" : ": " + Code)}");
            }
            catch (Exception e) { Fail(e); }
        }

        public async void Join(string code)
        {
            if (Status == State.Connecting || Status == State.InRoom)
                return;
            Begin();
            try
            {
                if (direct)
                {
                    net.GetComponent<UnityTransport>().SetConnectionData(directAddress, DirectPort);
                    if (!net.StartClient())
                        throw new Exception("StartClient");
                    for (float t = 0f; !net.IsConnectedClient; t += 0.1f)
                    {
                        if (t > 15f || !net.IsListening)
                            throw new Exception("timeout");
                        await Task.Delay(100);
                    }
                }
                else
                {
                    code = (code ?? "").Trim().ToUpperInvariant();
                    if (code.Length == 0)
                        throw new ArgumentException("code");
                    await SignIn();
                    session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
                    Code = session.Code;
                }
                Status = State.InRoom;
                if (!direct) GetComponent<VoiceChat>().Join(Code);
                Debug.Log($"[Red] unido a la sala{(direct ? " (directa)" : ": " + Code)}");
            }
            catch (Exception e) { Fail(e); }
        }

        /// <summary>Leave the room (the host closes it for everyone) and stop the network.</summary>
        public void Leave() => _ = LeaveAsync();

        /// <summary>
        /// Leave and wait until the network has really stopped: NGO shuts down over the next frames, and
        /// destroying it in the middle of that disconnects twice and crashes the game.
        /// </summary>
        public async Task LeaveAsync()
        {
            if (leaving)
                return;
            leaving = true;
            Session.Set(false, false);
            ThreatManager.SetAggression(1f);
            try
            {
                var voice = GetComponent<VoiceChat>();
                if (voice != null)
                    await voice.LeaveAsync();
                if (session != null)
                    await session.LeaveAsync();
            }
            catch (Exception e) { Debug.LogWarning("[Red] al salir de la sala: " + e.Message); }
            session = null;
            if (net != null && net.IsListening)
                net.Shutdown();
            for (int frames = 0; net != null && net.ShutdownInProgress && frames < 300; frames++)
                await Task.Yield();   // Unity resumes this on the next frame
            Status = State.Idle;
            Code = "";
            NetAvatar.All.Clear();
            if (Instance == this)
                Instance = null;
            Destroy(gameObject);
        }

        void Begin()
        {
            Status = State.Connecting;
            Error = "";
            Code = "";
        }

        static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                // a profile per running copy, so two copies on one computer are two players
                var options = new InitializationOptions().SetProfile("p" + System.Diagnostics.Process.GetCurrentProcess().Id);
                await UnityServices.InitializeAsync(options);
            }
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        void Fail(Exception e)
        {
            Debug.LogWarning("[Red] no se pudo conectar: " + e);
            string m = e.Message ?? "";
            Error = Loc.F("net.error",
                e is ServicesInitializationException || m.Contains("project") || m.Contains("Project") ? Loc.T("net.noServices")
                : e is ArgumentException || e is SessionException ? Loc.T("net.badCode")
                : m == "timeout" || m == "StartClient" ? Loc.T("net.badCode")
                : m);
            Status = State.Failed;
            session = null;
            if (net != null && net.IsListening)
                net.Shutdown();
        }

        // ------------------------------------------------------------------ the run
        /// <summary>Host: everyone in the room starts playing.</summary>
        public void StartRun()
        {
            if (!IsHost || started)
                return;
            // where the memories, documents and pickups go this night (the group save keeps its draw)
            int seed = ContinueSaved && CoopSave.Exists ? CoopSave.SavedSeed() : ItemShuffle.NewSeed();
            using (var writer = new FastBufferWriter(8, Allocator.Temp))
            {
                writer.WriteValueSafe(seed);
                net.CustomMessagingManager.SendNamedMessageToAll(StartMessage, writer);
            }
            if (session != null)   // nobody joins halfway through
            {
                var hosted = session.AsHost();
                hosted.IsLocked = true;
                _ = hosted.SavePropertiesAsync();
            }
            BeginRun(seed);
            if (ContinueSaved && CoopSave.Exists)   // everyone starts from the group's saved progress
            {
                string json = CoopSave.Read();
                CoopSave.Apply(json);
                using var state = new FastBufferWriter(1024, Allocator.Temp, 65536);
                state.WriteValueSafe(json);
                var others = new System.Collections.Generic.List<ulong>();
                foreach (var id in net.ConnectedClientsIds)
                    if (id != net.LocalClientId) others.Add(id);
                if (others.Count > 0)
                    net.CustomMessagingManager.SendNamedMessage(StateMessage, others, state);
            }
            else
                CoopSave.Delete();                  // a new group run replaces the old one
            GameState.Instance.Changed += CoopSave.Save;   // checkpoints, kept by the host
        }

        const string StateMessage = "tln_estado";
        const string RoomMessage = "tln_sala";

        /// <summary>A run is being played (false in the room's lobby).</summary>
        public bool InRun => started;

        /// <summary>
        /// The night is over: back to this room's lobby without leaving it. Everyone reloads the mansion (a fresh
        /// house), keeps their connection, their body (NetAvatar) and the voice chat, and lands on the room page;
        /// the host can start again. When the host goes back, everyone goes with them. The room opens again to
        /// new players while in the lobby.
        /// </summary>
        public void BackToRoom()
        {
            if (!started)
                return;
            started = false;
            Session.Set(false, false);
            ThreatManager.SetAggression(1f);
            if (IsHost)
            {
                if (session != null)
                {
                    var hosted = session.AsHost();
                    hosted.IsLocked = false;
                    _ = hosted.SavePropertiesAsync();
                }
                var others = new System.Collections.Generic.List<ulong>();
                foreach (var id in net.ConnectedClientsIds)
                    if (id != net.LocalClientId) others.Add(id);
                if (others.Count > 0)
                {
                    using var w = new FastBufferWriter(8, Allocator.Temp);
                    w.WriteValueSafe((byte)1);
                    net.CustomMessagingManager.SendNamedMessage(RoomMessage, others, w);
                }
            }
            Debug.Log("[Red] de vuelta a la sala " + (Direct ? "(directa)" : Code));
            Time.timeScale = 1f;
            AudioListener.pause = false;
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }

        void OnStarted()
        {
            HouseSync.Register(net);
            if (!net.IsServer)
                net.CustomMessagingManager.RegisterNamedMessageHandler(RoomMessage, (sender, r) => BackToRoom());   // the host went back: so do we
            if (!net.IsServer)
                net.CustomMessagingManager.RegisterNamedMessageHandler(StateMessage, (sender, r) =>
                {
                    r.ReadValueSafe(out string json);
                    CoopSave.Apply(json);
                });
            MonsterNet.Register(net);
            CoopCapture.Register(net);
            if (net.IsServer)
                net.CustomMessagingManager.RegisterNamedMessageHandler(NoiseMessage, (sender, r) =>
                {
                    r.ReadValueSafe(out Vector3 at);
                    r.ReadValueSafe(out float radius);
                    GameEvents.MakeNoise(at, radius);   // a guest ran, or wound the music box: the creature hears it here
                });
            else
                GameEvents.Noise += ForwardNoise;
            net.CustomMessagingManager.RegisterNamedMessageHandler(StartMessage, (sender, reader) =>
            {
                reader.ReadValueSafe(out int seed);
                if (!net.IsHost)
                    BeginRun(seed);
            });
        }

        void BeginRun(int seed)
        {
            if (started)
                return;
            started = true;
            ItemShuffle.Apply(seed);   // same seed, same house on every computer (before the house is indexed)
            int slot = 0;
            for (int i = 0; i < NetAvatar.All.Count; i++)
                if (NetAvatar.All[i].IsOwner)
                    slot = i;
            HouseSync.Index();   // before anything in the house moves or is taken
            Session.Set(true, IsHost);
            Debug.Log($"[Red] empieza la partida: jugador {slot + 1} de {NetAvatar.All.Count}");
            if (MenuManager.Instance != null)
                MenuManager.Instance.CloseForRun();
            GameManager.Instance.StartOnline(slot);
        }

        void OnDisconnected(ulong clientId)
        {
            if (leaving || net == null || net.IsServer || clientId != net.LocalClientId)
                return;
            if (GameManager.IsOver)   // the night is over: the host closing the room is expected; let the ending be read
            {
                Leave();
                return;
            }
            // the host closed the room or the connection dropped: back to the title screen
            Notice = net.DisconnectReason == WrongBuild ? Loc.T("net.otherBuild") : Loc.T(started ? "net.disconnected" : "net.hostLeft");
            bool playing = started;
            Leave();
            if (playing && GameManager.Instance != null)
                GameManager.Instance.QuitToMenu();
        }

        const string NoiseMessage = "tln_ruido";
        float nextNoise;

        /// <summary>Guest: a noise this player made goes to the host, where the creature lives.</summary>
        void ForwardNoise(Vector3 at, float radius)
        {
            if (!started || net == null || !net.IsConnectedClient || Time.unscaledTime < nextNoise)
                return;
            nextNoise = Time.unscaledTime + 0.3f;
            using var w = new FastBufferWriter(32, Allocator.Temp);
            w.WriteValueSafe(at);
            w.WriteValueSafe(radius);
            net.CustomMessagingManager.SendNamedMessage(NoiseMessage, NetworkManager.ServerClientId, w);
        }

        void Update() => MonsterNet.HostTick();

        void OnDestroy()
        {
            GameEvents.Noise -= ForwardNoise;
            if (net != null)
            {
                net.OnClientStarted -= OnStarted;
                net.OnClientDisconnectCallback -= OnDisconnected;
            }
        }
    }
}
