using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Something in the house everyone shares in a co-op run (doors, keys, memories and documents, the
    /// pickups, the music box). Alone, <see cref="IInteractable.Interact"/> runs as always. Online, a use the
    /// group must agree on goes to the host (<see cref="HouseSync"/>), which decides and tells every computer.
    /// </summary>
    public interface ISharedInteractable : IInteractable
    {
        /// <summary>
        /// Does this use change the shared house? False keeps it on this computer only (reading a memory again,
        /// a locked door without its key, a full pocket): then Interact runs locally as in single player.
        /// </summary>
        bool IsShared(PlayerInteractor player);

        /// <summary>Host: can player <paramref name="byPlayer"/> do it now (still there, they hold the key...)? First request wins.</summary>
        bool HostAllows(int byPlayer);

        /// <summary>
        /// Every computer: it happened. <paramref name="byPlayer"/> is the player's number (1-4),
        /// <paramref name="mine"/> whether it was this computer's player, <paramref name="at"/> where they stood.
        /// </summary>
        void ApplyShared(int byPlayer, bool mine, Vector3 at);
    }

    /// <summary>
    /// The shared house over the network. Every computer loads the same mansion, so each shared thing gets the
    /// same id everywhere (its name and where it stands, taken when the run starts). A player's use goes to the
    /// host as a request; the host checks it (the first one to grab a candle gets it) and sends "it happened"
    /// to everyone, the host included, who then apply it to their own copy of the house.
    /// </summary>
    public static class HouseSync
    {
        const string RequestMessage = "tln_pedir", DoneMessage = "tln_hecho";

        static readonly Dictionary<string, ISharedInteractable> byId = new Dictionary<string, ISharedInteractable>();
        static readonly Dictionary<ISharedInteractable, string> idOf = new Dictionary<ISharedInteractable, string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            byId.Clear();
            idOf.Clear();
        }

        /// <summary>How many shared things the house has (tests).</summary>
        public static int Count => byId.Count;

        /// <summary>Give every shared thing its id: call when the run starts, before anything moves or is taken.</summary>
        public static void Index()
        {
            byId.Clear();
            idOf.Clear();
            var all = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include).OfType<ISharedInteractable>();
            foreach (var s in all)
            {
                var c = (Component)s;
                Vector3 p = c.transform.position;
                string id = $"{c.GetType().Name}:{c.name}@{Mathf.RoundToInt(p.x * 100)},{Mathf.RoundToInt(p.y * 100)},{Mathf.RoundToInt(p.z * 100)}";
                if (byId.ContainsKey(id))
                {
                    Debug.LogError("[Red] dos cosas compartidas con el mismo id: " + id);
                    continue;
                }
                byId[id] = s;
                idOf[s] = id;
            }
            Debug.Log($"[Red] casa compartida: {byId.Count} cosas");
        }

        public static string IdOf(ISharedInteractable s) => s != null && idOf.TryGetValue(s, out var id) ? id : null;

        /// <summary>This computer's player wants to use <paramref name="thing"/>.</summary>
        public static void Request(ISharedInteractable thing, Vector3 at)
        {
            var net = NetworkManager.Singleton;
            string id = IdOf(thing);
            if (net == null || id == null)
            {
                Debug.LogWarning("[Red] no se pudo pedir: " + (thing as Component)?.name);
                return;
            }
            if (net.IsHost)
            {
                Decide(net.LocalClientId, id, at);
                return;
            }
            using var w = new FastBufferWriter(256, Allocator.Temp, 4096);
            w.WriteValueSafe(id);
            w.WriteValueSafe(at);
            net.CustomMessagingManager.SendNamedMessage(RequestMessage, NetworkManager.ServerClientId, w);
        }

        /// <summary>CoopNetwork, once the connection is up.</summary>
        public static void Register(NetworkManager net)
        {
            var m = net.CustomMessagingManager;
            if (net.IsServer)
                m.RegisterNamedMessageHandler(RequestMessage, (sender, reader) =>
                {
                    reader.ReadValueSafe(out string id);
                    reader.ReadValueSafe(out Vector3 at);
                    Decide(sender, id, at);
                });
            m.RegisterNamedMessageHandler(DoneMessage, (sender, reader) =>
            {
                reader.ReadValueSafe(out string id);
                reader.ReadValueSafe(out int number);
                reader.ReadValueSafe(out Vector3 at);
                Apply(id, number, at);
            });
        }

        /// <summary>Host: let it happen (or not) and tell everyone.</summary>
        static void Decide(ulong requester, string id, Vector3 at)
        {
            int number = NumberOf(requester);
            if (!byId.TryGetValue(id, out var thing) || thing == null || (thing as Component) == null || !thing.HostAllows(number))
                return;   // already taken, not their key... the first request won
            var net = NetworkManager.Singleton;
            var others = net.ConnectedClientsIds.Where(c => c != net.LocalClientId).ToList();
            if (others.Count > 0)
            {
                using var w = new FastBufferWriter(256, Allocator.Temp, 4096);
                w.WriteValueSafe(id);
                w.WriteValueSafe(number);
                w.WriteValueSafe(at);
                net.CustomMessagingManager.SendNamedMessage(DoneMessage, others, w);
            }
            Apply(id, number, at);
        }

        static void Apply(string id, int number, Vector3 at)
        {
            if (!byId.TryGetValue(id, out var thing) || thing == null || (thing as Component) == null)
                return;
            thing.ApplyShared(number, number == LocalNumber, at);
        }

        /// <summary>Player number (1-4, join order) of a connection.</summary>
        public static int NumberOf(ulong clientId)
        {
            for (int i = 0; i < NetAvatar.All.Count; i++)
                if (NetAvatar.All[i].OwnerClientId == clientId)
                    return i + 1;
            return 0;
        }

        /// <summary>This computer's player number.</summary>
        public static int LocalNumber => NetworkManager.Singleton != null ? NumberOf(NetworkManager.Singleton.LocalClientId) : 0;

        /// <summary>The name of player <paramref name="number"/> (what they typed, or "Jugador 2").</summary>
        public static string PlayerName(int number) =>
            number >= 1 && number <= NetAvatar.All.Count ? NetAvatar.All[number - 1].DisplayName : Loc.F("net.player", number);
    }
}
