using System.Collections.Generic;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Who is playing. <see cref="Local"/> is the player at this computer (its camera, HUD, sanity, inventory,
    /// scares); <see cref="All"/> is everyone in the house (what the creature hunts). In single player both are
    /// the same one player. Systems ask here instead of searching the scene, so the co-op mode only has to
    /// register more players (PlayerInteractor does it, and marks which one is local).
    /// </summary>
    public static class Players
    {
        static readonly List<PlayerInteractor> all = new List<PlayerInteractor>();

        /// <summary>Everyone in the house, the local player included.</summary>
        public static IReadOnlyList<PlayerInteractor> All => all;

        /// <summary>The player at this computer (null in scenes without one).</summary>
        public static PlayerInteractor Local { get; private set; }

        public static FirstPersonController LocalController => Local != null ? Local.Controller : null;

        /// <summary>The local player's camera, also while the menu camera is showing.</summary>
        public static Camera LocalView => Local != null ? Local.Controller.Eye : null;

        public static Transform LocalTransform => Local != null ? Local.transform : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()   // domain reload is off in the editor
        {
            all.Clear();
            Local = null;
        }

        internal static void Register(PlayerInteractor player)
        {
            if (!all.Contains(player))
                all.Add(player);
            if (player.IsLocal)
                Local = player;
        }

        internal static void Unregister(PlayerInteractor player)
        {
            all.Remove(player);
            if (Local == player)
                Local = null;
        }

        /// <summary>The player nearest to <paramref name="position"/> that <paramref name="valid"/> accepts (all when null).</summary>
        public static PlayerInteractor Nearest(Vector3 position, System.Predicate<PlayerInteractor> valid = null)
        {
            PlayerInteractor best = null;
            float bestSqr = float.MaxValue;
            foreach (var p in all)
            {
                if (p == null || (valid != null && !valid(p)))
                    continue;
                float d = (p.transform.position - position).sqrMagnitude;
                if (d < bestSqr)
                {
                    bestSqr = d;
                    best = p;
                }
            }
            return best;
        }
    }

    /// <summary>
    /// The kind of run: alone, or online with other players (the co-op mode, not built yet — always alone for
    /// now). Online, the world never stops: reading a document or opening the pause menu leaves the house and
    /// the creature running for everyone.
    /// </summary>
    public static class Session
    {
        /// <summary>Playing with other people over the network.</summary>
        public static bool IsOnline { get; private set; }

        /// <summary>Online and this computer is the host (it decides what happens in the house).</summary>
        public static bool IsHost { get; private set; }

        /// <summary>CoopNetwork: a co-op run begins (online) or ends.</summary>
        internal static void Set(bool online, bool host)
        {
            IsOnline = online;
            IsHost = online && host;
        }

        /// <summary>Reading and the pause menu may freeze time (only when playing alone).</summary>
        public static bool PausesWorld => !IsOnline;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => IsOnline = IsHost = false;
    }

    /// <summary>
    /// The one door every interaction goes through (E on a door, a key, a memory...). Alone it acts at once.
    /// Online, a use that changes the shared house goes to the host, which decides and applies it for everyone
    /// (HouseSync); anything else stays on this computer.
    /// </summary>
    public static class Interactions
    {
        public static void Use(PlayerInteractor player, IInteractable target)
        {
            if (player == null || target == null)
                return;
            if (Session.IsOnline && target is ISharedInteractable shared && shared.IsShared(player))
            {
                HouseSync.Request(shared, player.transform.position);
                return;
            }
            target.Interact(player);
        }
    }
}
