using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// The creature in a co-op run. Only the host runs it (AI, spawns, the hunt); every guest shows a puppet
    /// of it (MonsterAI.IsPuppet) that follows what the host streams 15 times a second: where it is, where it
    /// faces, its state (hidden, watching, chasing...) and its animation. Leaps, roars and kills are sent as
    /// events so nobody misses them.
    /// </summary>
    public static class MonsterNet
    {
        const string StateMessage = "tln_bestia", EventMessage = "tln_bestia_ev";
        const byte JumpRoar = 1, KillEvent = 3, Recover = 4;

        /// <summary>The creature of this run (kept even while a kill disables it).</summary>
        public static MonsterAI Tracked { get; private set; }
        static float nextSend;

        static readonly int VelocidadId = Animator.StringToHash("Velocidad");
        static readonly int BipedoId = Animator.StringToHash("Bipedo");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Tracked = null;

        /// <summary>The run starts: guests turn their creature into a puppet.</summary>
        public static void Begin()
        {
            Tracked = Object.FindAnyObjectByType<MonsterAI>(FindObjectsInactive.Include);
            int players = Mathf.Max(1, NetAvatar.All.Count);
            ThreatManager.SetAggression(players);   // x2, x3, x4 more aggressive (the host's creature decides)
            if (Tracked != null)
                Tracked.MakeMonstrous(players);     // ...and more monstrous on every screen
            if (Tracked != null && !Session.IsHost)
                Tracked.BecomePuppet();
        }

        public static void Register(NetworkManager net)
        {
            if (net.IsServer)
                return;
            var m = net.CustomMessagingManager;
            m.RegisterNamedMessageHandler(StateMessage, (sender, r) =>
            {
                r.ReadValueSafe(out Vector3 pos);
                r.ReadValueSafe(out float yaw);
                r.ReadValueSafe(out byte state);
                r.ReadValueSafe(out float speed);
                r.ReadValueSafe(out bool biped);
                r.ReadValueSafe(out float animSpeed);
                if (Tracked != null)
                    Tracked.ApplyNet(pos, yaw, (MonsterState)state, speed, biped, animSpeed);
            });
            m.RegisterNamedMessageHandler(EventMessage, (sender, r) =>
            {
                r.ReadValueSafe(out byte kind);
                r.ReadValueSafe(out Vector3 pos);
                r.ReadValueSafe(out float yaw);
                r.ReadValueSafe(out int victim);
                if (Tracked == null)
                    return;
                switch (kind)
                {
                    case JumpRoar:
                        Tracked.NetJump();
                        if (AudioManager.Instance != null)
                            AudioManager.Instance.PlayAt(Sound.Grito, pos + Vector3.up * 2f, 1f);
                        break;
                    case KillEvent:
                        if (victim != HouseSync.LocalNumber)   // the victim plays it through their own eyes (CoopCapture)
                            Tracked.NetKillAt(pos, yaw);
                        break;
                    case Recover:
                        Tracked.RecoverAfterKill();
                        break;
                }
            });
        }

        /// <summary>Host, every frame: send where it is (unreliable: a lost update is replaced by the next).</summary>
        public static void HostTick()
        {
            if (!Session.IsOnline || !Session.IsHost || Tracked == null || Time.unscaledTime < nextSend)
                return;
            nextSend = Time.unscaledTime + 1f / 15f;
            var others = Others();
            if (others == null)
                return;
            var t = Tracked.transform;
            var anim = Tracked.animator;
            using var w = new FastBufferWriter(64, Allocator.Temp);
            w.WriteValueSafe(t.position);
            w.WriteValueSafe(t.eulerAngles.y);
            w.WriteValueSafe((byte)Tracked.State);
            w.WriteValueSafe(anim != null && anim.enabled ? anim.GetFloat(VelocidadId) : 0f);
            w.WriteValueSafe(anim != null && anim.enabled && anim.GetBool(BipedoId));
            w.WriteValueSafe(anim != null ? anim.speed : 1f);
            NetworkManager.Singleton.CustomMessagingManager.SendNamedMessage(StateMessage, others, w, NetworkDelivery.UnreliableSequenced);
        }

        /// <summary>Host: it leapt and roared (a chase starts, or it lunges at someone).</summary>
        public static void HostJumpAndRoar(MonsterAI m)
        {
            if (Session.IsOnline && Session.IsHost && !m.IsPuppet)
                Event(JumpRoar, m.transform.position, 0f, 0);
        }

        /// <summary>Host: it is killing player <paramref name="victim"/> (already placed in front of them).</summary>
        public static void HostKill(MonsterAI m, int victim) =>
            Event(KillEvent, m.transform.position, m.transform.eulerAngles.y, victim);

        /// <summary>Host: the kill is over, it goes back to hunting.</summary>
        public static void HostRecover() => Event(Recover, Vector3.zero, 0f, 0);

        static void Event(byte kind, Vector3 pos, float yaw, int victim)
        {
            var others = Others();
            if (others == null)
                return;
            using var w = new FastBufferWriter(64, Allocator.Temp);
            w.WriteValueSafe(kind);
            w.WriteValueSafe(pos);
            w.WriteValueSafe(yaw);
            w.WriteValueSafe(victim);
            NetworkManager.Singleton.CustomMessagingManager.SendNamedMessage(EventMessage, others, w, NetworkDelivery.ReliableSequenced);
        }

        static System.Collections.Generic.List<ulong> Others()
        {
            var net = NetworkManager.Singleton;
            if (net == null || !net.IsServer)
                return null;
            var others = net.ConnectedClientsIds.Where(c => c != net.LocalClientId).ToList();
            return others.Count > 0 ? others : null;
        }
    }
}
