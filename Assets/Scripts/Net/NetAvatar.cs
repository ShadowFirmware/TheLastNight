using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// A player's body as the OTHER players see it (co-op only). Every computer keeps its own first-person
    /// player exactly as in single player; this networked stand-in follows it (its owner copies the local
    /// player's position and heading every frame, NetworkTransform sends them, owner-authoritative) and is
    /// hidden on its owner's screen. One per connected player: it is NGO's player prefab, built by
    /// Editor/MultiplayerBuilder into Resources/Red/Avatar.
    /// </summary>
    public class NetAvatar : NetworkBehaviour
    {
        /// <summary>Everyone in the room, in join order.</summary>
        public static readonly List<NetAvatar> All = new List<NetAvatar>();

        [Tooltip("The lamp other players see in its hand")]
        public Light lamp;

        Renderer[] renderers;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        /// <summary>1 for the host, then 2, 3, 4 in the order people joined.</summary>
        public int Number => All.IndexOf(this) + 1;

        public override void OnNetworkSpawn()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            All.Add(this);
            All.Sort((a, b) => a.OwnerClientId.CompareTo(b.OwnerClientId));
            bool mine = IsOwner;
            foreach (var r in renderers)   // you don't see your own body: you are the camera
                r.enabled = !mine;
            if (lamp != null)
                lamp.enabled = !mine;
            name = $"Avatar_{OwnerClientId}";
            Debug.Log($"[Red] jugador {OwnerClientId} en la sala{(mine ? " (este equipo)" : "")}: {All.Count} en total");
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            Debug.Log($"[Red] jugador {OwnerClientId} salió: quedan {All.Count}");
        }

        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner)
                return;
            var me = Players.LocalTransform;
            if (me == null)
                return;
            transform.SetPositionAndRotation(me.position, Quaternion.Euler(0f, me.eulerAngles.y, 0f));
        }
    }
}
