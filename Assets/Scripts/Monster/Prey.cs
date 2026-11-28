using System.Collections.Generic;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Someone the creature can hunt: the player at this computer (FirstPersonController) or, on the co-op host,
    /// another player (their NetAvatar, which carries what their computer reports: hidden, running, where they
    /// look...). The creature only asks these questions, so it hunts a remote player exactly like the local one.
    /// </summary>
    public interface IPrey
    {
        Transform Body { get; }
        /// <summary>Where it must reach to grab them (a hiding place's exit when hidden).</summary>
        Vector3 CatchPoint { get; }
        bool IsHidden { get; }
        bool IsSprinting { get; }
        bool IsCrouching { get; }
        Vector3 EyePosition { get; }
        Vector3 EyeForward { get; }
        float EyeFov { get; }
        /// <summary>Out of play (locked in a cell, co-op): the creature leaves them alone.</summary>
        bool Caught { get; }
        /// <summary>The player at this computer.</summary>
        bool IsLocal { get; }
    }

    /// <summary>Everyone the creature may hunt right now.</summary>
    public static class Prey
    {
        static readonly List<IPrey> buffer = new List<IPrey>();

        /// <summary>The local player, plus (co-op host only) the other players; the caught are left out.</summary>
        public static List<IPrey> All
        {
            get
            {
                buffer.Clear();
                foreach (var p in Players.All)
                    if (p != null && p.Controller != null && !p.Controller.Caught)
                        buffer.Add(p.Controller);
                if (Session.IsOnline && Session.IsHost)
                    foreach (var a in NetAvatar.All)
                        if (a != null && !a.IsOwner && !a.Caught)
                            buffer.Add(a);
                return buffer;
            }
        }

        public static IPrey Nearest(Vector3 position)
        {
            IPrey best = null;
            float bestSqr = float.MaxValue;
            foreach (var p in All)
            {
                float d = (p.Body.position - position).sqrMagnitude;
                if (d < bestSqr)
                {
                    bestSqr = d;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>Can any player see <paramref name="point"/> (inside their view cone, nothing in between)?</summary>
        public static bool AnyoneSees(Vector3 point)
        {
            foreach (var p in All)
            {
                Vector3 to = point - p.EyePosition;
                if (Vector3.Angle(p.EyeForward, to) < p.EyeFov * 0.75f
                    && !Physics.Raycast(p.EyePosition, to.normalized, to.magnitude - 0.5f, ~0, QueryTriggerInteraction.Ignore))
                    return true;
            }
            return false;
        }
    }
}
