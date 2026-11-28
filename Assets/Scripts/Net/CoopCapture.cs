using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace TheLastNight
{
    /// <summary>
    /// Being caught in a co-op run. Alone, the creature (or madness) ends the run. With others, the host decides:
    ///   1. the victim sees their death as in single player (KillCamera); the others see the attack from outside;
    ///   2. they wake up locked in their cell under the crypt (Celda__N, N = their player number), out of play:
    ///      the creature leaves them alone and their sanity stops draining;
    ///   3. the key of that cell (Llave__CeldaN) turns up somewhere in the house; whoever finds it and opens the
    ///      cell sets them free (the door locks again if they are caught again);
    ///   4. when everyone is caught, the run ends for all ("La mansión").
    /// </summary>
    public static class CoopCapture
    {
        const string CaughtMessage = "tln_atrapado", FaintMessage = "tln_desmayo", KeyMessage = "tln_llave_celda", EndMessage = "tln_fin", DropMessage = "tln_soltar";

        static readonly HashSet<int> caught = new HashSet<int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => caught.Clear();

        public static bool IsCaught(int number) => caught.Contains(number);
        public static int CaughtCount => caught.Count;

        /// <summary>The run starts.</summary>
        public static void Begin()
        {
            caught.Clear();
            KeyRing.Begin();
        }

        public static void Register(NetworkManager net)
        {
            var m = net.CustomMessagingManager;
            if (net.IsServer)
                m.RegisterNamedMessageHandler(FaintMessage, (sender, r) => HostFaint(HouseSync.NumberOf(sender)));
            if (net.IsServer)
                return;
            m.RegisterNamedMessageHandler(CaughtMessage, (sender, r) =>
            {
                r.ReadValueSafe(out int n);
                r.ReadValueSafe(out bool faint);
                OnCaught(n, faint);
            });
            m.RegisterNamedMessageHandler(KeyMessage, (sender, r) =>
            {
                r.ReadValueSafe(out int n);
                r.ReadValueSafe(out Vector3 at);
                HideKey(n, at);
            });
            m.RegisterNamedMessageHandler(DropMessage, (sender, r) =>
            {
                r.ReadValueSafe(out string key);
                r.ReadValueSafe(out Vector3 at);
                r.ReadValueSafe(out int from);
                Drop(key, at, from);
            });
            m.RegisterNamedMessageHandler(EndMessage, (sender, r) =>
            {
                r.ReadValueSafe(out string ending);
                End(ending);
            });
        }

        // ------------------------------------------------------------------ host
        /// <summary>Host: the creature reached <paramref name="prey"/>.</summary>
        public static void HostCatch(MonsterAI monster, IPrey prey)
        {
            int n = prey.IsLocal ? HouseSync.LocalNumber : (prey as NetAvatar)?.Number ?? 0;
            if (n == 0 || caught.Contains(n))
                return;
            Send(CaughtMessage, w => { w.WriteValueSafe(n); w.WriteValueSafe(false); });
            HostDropKeys(n, prey.Body.position);
            if (!prey.IsLocal)
                monster.Kill(prey.Body);    // the host sees it from outside, like everyone else
            OnCaught(n, false);             // the host's own player: its death plays here (and places the creature)
            MonsterNet.HostKill(monster, n);
            CoopNetwork.Instance.StartCoroutine(AfterCatch(monster, n));
        }

        /// <summary>This player's sanity gave out: in co-op the house takes them to a cell instead of ending the run.</summary>
        public static void RequestFaint()
        {
            var net = NetworkManager.Singleton;
            if (net == null)
                return;
            if (net.IsServer)
            {
                HostFaint(HouseSync.LocalNumber);
                return;
            }
            using var w = new FastBufferWriter(8, Allocator.Temp);
            w.WriteValueSafe((byte)0);
            net.CustomMessagingManager.SendNamedMessage(FaintMessage, NetworkManager.ServerClientId, w);
        }

        static void HostFaint(int n)
        {
            if (n == 0 || caught.Contains(n))
                return;
            Send(CaughtMessage, w => { w.WriteValueSafe(n); w.WriteValueSafe(true); });
            var body = n == HouseSync.LocalNumber ? Players.LocalTransform
                     : n - 1 < NetAvatar.All.Count ? NetAvatar.All[n - 1].transform : null;
            if (body != null)
                HostDropKeys(n, body.position);
            OnCaught(n, true);
            CoopNetwork.Instance.StartCoroutine(AfterCatch(null, n));
        }

        static IEnumerator AfterCatch(MonsterAI monster, int n)
        {
            yield return new WaitForSeconds(monster != null ? MonsterAI.KillLength + 1.2f : 3f);
            if (monster != null)
            {
                monster.RecoverAfterKill();
                MonsterNet.HostRecover();
            }
            if (caught.Count >= NetAvatar.All.Count)   // nobody left: the house wins
            {
                yield return new WaitForSeconds(3f);
                Send(EndMessage, w => w.WriteValueSafe("final_mansion_muerte"));
                End("final_mansion_muerte");
                yield break;
            }
            Vector3 at = KeySpot(n);
            Send(KeyMessage, w => { w.WriteValueSafe(n); w.WriteValueSafe(at); });
            HideKey(n, at);
        }

        /// <summary>Host: the keys player <paramref name="n"/> carried fall around <paramref name="at"/>, for everyone.</summary>
        static void HostDropKeys(int n, Vector3 at)
        {
            var keys = KeyRing.HeldBy(n);
            for (int i = 0; i < keys.Count; i++)
            {
                Vector3 spot = at + Quaternion.Euler(0f, i * 72f, 0f) * Vector3.forward * 0.45f;
                if (NavMesh.SamplePosition(spot, out var hit, 1.5f, NavMesh.AllAreas))
                    spot = hit.position;
                spot += Vector3.up * 0.03f;
                string key = keys[i];
                Send(DropMessage, w => { w.WriteValueSafe(key); w.WriteValueSafe(spot); w.WriteValueSafe(n); });
                Drop(key, spot, n);
            }
        }

        /// <summary>Every computer: <paramref name="key"/> lies at <paramref name="at"/>, held by nobody.</summary>
        static void Drop(string key, Vector3 at, int from)
        {
            KeyRing.Take(key);
            var pickup = Object.FindObjectsByType<KeyPickup>(FindObjectsInactive.Include).FirstOrDefault(k => k.keyId == key);
            if (pickup != null)
            {
                pickup.transform.position = at;
                pickup.gameObject.SetActive(true);
            }
            if (from != HouseSync.LocalNumber && UIManager.Instance != null)
                UIManager.Instance.Message(Loc.F("net.droppedKey", HouseSync.PlayerName(from), KeyNames.Get(key)), 6f);
        }

        /// <summary>Somewhere in the house the others can reach, well away from the cells.</summary>
        static Vector3 KeySpot(int n)
        {
            var cell = Cell(n);
            var spawner = MonsterSpawnManager.Instance;
            var candidates = spawner != null ? spawner.points.Where(p => p != null).OrderBy(_ => Random.value) : Enumerable.Empty<Transform>();
            foreach (var p in candidates)
            {
                if (cell != null && Vector3.Distance(p.position, cell.position) < 18f)
                    continue;
                if (NavMesh.SamplePosition(p.position, out var hit, 2f, NavMesh.AllAreas))
                    return hit.position + Vector3.up * 0.03f;
            }
            return cell != null ? cell.position + new Vector3(0f, 0.03f, 3.5f) : Vector3.zero;   // nothing better: just outside the cell
        }

        static void Send(string message, System.Action<FastBufferWriter> write)
        {
            var net = NetworkManager.Singleton;
            if (net == null || !net.IsServer)
                return;
            var others = net.ConnectedClientsIds.Where(c => c != net.LocalClientId).ToList();
            if (others.Count == 0)
                return;
            using var w = new FastBufferWriter(128, Allocator.Temp, 1024);
            write(w);
            net.CustomMessagingManager.SendNamedMessage(message, others, w, NetworkDelivery.ReliableSequenced);
        }

        // ------------------------------------------------------------------ every computer
        static void OnCaught(int n, bool faint)
        {
            caught.Add(n);
            if (n == HouseSync.LocalNumber)
            {
                if (GameManager.Instance != null)
                    GameManager.Instance.CoopCaptured(faint ? null : MonsterNet.Tracked, n);
                return;
            }
            if (UIManager.Instance != null)
                UIManager.Instance.Message(Loc.F("net.caught", HouseSync.PlayerName(n)), 6f);
            var avatar = n - 1 >= 0 && n - 1 < NetAvatar.All.Count ? NetAvatar.All[n - 1] : null;
            if (avatar != null)
                avatar.PlayCapture(faint ? null : MonsterNet.Tracked);   // the others see it happen, from outside
            if (avatar != null && AudioManager.Instance != null)
                AudioManager.Instance.PlayAt(Sound.GritoAgonia, avatar.transform.position + Vector3.up * 1.6f, 0.9f);
        }

        /// <summary>The cell is locked again and its key lies somewhere in the house.</summary>
        static void HideKey(int n, Vector3 at)
        {
            string id = "Celda" + n;
            KeyRing.Take(id);
            var key = Object.FindObjectsByType<KeyPickup>(FindObjectsInactive.Include).FirstOrDefault(k => k.keyId == id);
            if (key != null)
            {
                key.transform.position = at;
                key.gameObject.SetActive(true);
            }
            var door = CellDoor(n);
            if (door != null)
                door.Relock();
            if (UIManager.Instance != null && n != HouseSync.LocalNumber)
                UIManager.Instance.Message(Loc.F("net.keyHidden", n), 6f);
        }

        /// <summary>Door: a cell door was opened (with its key): its prisoner is free.</summary>
        public static void CellOpened(Door door)
        {
            int n = CellOf(door);
            if (n == 0 || !caught.Remove(n))
                return;
            if (n == HouseSync.LocalNumber)
            {
                if (Players.LocalController != null)
                    Players.LocalController.Caught = false;
                UIManager.Instance.Message(Loc.T("net.freedYou"), 5f);
            }
            else
                UIManager.Instance.Message(Loc.F("net.freed", HouseSync.PlayerName(n)), 5f);
        }

        static void End(string ending)
        {
            if (GameManager.Instance != null)
                GameManager.Instance.EndGame(StoryDatabase.Get(ending));
        }

        /// <summary>Where prisoner <paramref name="n"/> stands (the Celda__N marker).</summary>
        public static Transform Cell(int n)
        {
            var go = GameObject.Find("Celda__" + n);
            return go != null ? go.transform : null;
        }

        public static Door CellDoor(int n) => Door.All.Concat(Object.FindObjectsByType<Door>(FindObjectsInactive.Include))
            .FirstOrDefault(d => d != null && CellOf(d) == n);

        static int CellOf(Door d)
        {
            const string prefix = "Puerta__Celda";
            return d.name.StartsWith(prefix) && d.name.Length > prefix.Length && char.IsDigit(d.name[prefix.Length])
                ? d.name[prefix.Length] - '0' : 0;
        }
    }
}
