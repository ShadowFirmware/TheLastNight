using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Co-op check with two copies of the built game on one computer (direct connection, no internet):
    ///   TheLastNight.exe -pruebaRed anfitrion &lt;folder&gt;     makes the room, waits for the guest, starts the run
    ///   TheLastNight.exe -pruebaRed invitado &lt;folder&gt;      joins 127.0.0.1 and waits for the start
    /// Then each stands three metres from the other, facing them: each must see the other's avatar where that
    /// player really is. Logs "[PruebaRed] PASS/FAIL ..." and "RESULTADO", saves a screenshot each and quits.
    /// Does nothing without the argument.
    /// </summary>
    public class NetTestRunner : MonoBehaviour
    {
        string role, folder;
        int failures;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-pruebaRed");
            if (i < 0 || i + 2 >= args.Length)
                return;
            Application.runInBackground = true;   // two windows: the one without focus must keep running
            var runner = new GameObject("NetTestRunner").AddComponent<NetTestRunner>();
            runner.role = args[i + 1];
            runner.folder = args[i + 2];
            DontDestroyOnLoad(runner.gameObject);
        }

        void Check(bool ok, string what)
        {
            Debug.Log($"[PruebaRed] {(ok ? "PASS" : "FAIL")} ({role}) {what}");
            if (!ok) failures++;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            bool host = role == "anfitrion";
            yield return new WaitForSeconds(2f);
            if (MenuManager.Instance != null)
                MenuManager.Instance.CloseNotice();
            var coop = CoopNetwork.Ensure();
            coop.UseDirect();
            if (host) coop.Host();
            else coop.Join("");
            // (Finish leaves the room and waits for the network to stop before quitting)

            float t = 0f;
            while (coop.Status != CoopNetwork.State.InRoom && coop.Status != CoopNetwork.State.Failed && t < 30f) { t += Time.unscaledDeltaTime; yield return null; }
            Check(coop.Status == CoopNetwork.State.InRoom, host ? "la sala se crea" : $"el invitado entra a la sala {coop.Error}");
            if (coop.Status != CoopNetwork.State.InRoom) { Finish(); yield break; }

            t = 0f;
            while (NetAvatar.All.Count < 2 && t < 60f) { t += Time.unscaledDeltaTime; yield return null; }
            Check(NetAvatar.All.Count == 2, $"los dos jugadores están en la sala ({NetAvatar.All.Count})");
            Check(NetAvatar.All.Count(a => a.IsOwner) == 1, "cada equipo controla un solo avatar");
            if (host)
            {
                yield return new WaitForSeconds(1.5f);
                coop.StartRun();
            }
            t = 0f;
            while (GameManager.Instance.Phase != GamePhase.Playing && t < 30f) { t += Time.unscaledDeltaTime; yield return null; }
            Check(GameManager.Instance.Phase == GamePhase.Playing && Session.IsOnline, "la partida empieza para los dos");
            Check(Session.IsHost == host, host ? "este equipo es el anfitrión" : "este equipo es invitado");
            Check(!Session.PausesWorld, "en red, leer no detiene el mundo");
            Check(MonsterSpawnManager.Instance == null || !MonsterSpawnManager.Instance.enabled, "la criatura no aparece todavía (fase 3)");
            UIManager.Instance.CloseAll();

            // stand face to face, three metres apart, in the garden in front of the house
            var me = Players.LocalController;
            Vector3 a = new Vector3(20f, 0.1f, -14f), b = a + Vector3.forward * 3f;
            Vector3 mine = host ? a : b, theirs = host ? b : a;
            me.Teleport(mine, Quaternion.LookRotation(theirs - mine).eulerAngles.y, 0f);
            // the shared house (phase 2): pick, on both computers, the same things before anyone touches them
            Check(HouseSync.Count > 20, $"la casa compartida tiene sus cosas ({HouseSync.Count})");
            var door = Door.All.Where(d => !d.Locked && !d.IsOpen && !d.isExit).OrderBy(d => Vector3.Distance(d.transform.position, a)).First();
            var key = FindObjectsByType<KeyPickup>().OrderBy(k => k.keyId).First();
            string keyId = key.keyId;
            var memory = FindObjectsByType<StoryItem>().First(x => x.id == "foto");
            var candle = FindObjectsByType<ResourcePickup>().Where(r => r.type == ResourceType.Vela).OrderBy(r => r.name).ThenBy(r => r.transform.position.x).First();
            yield return new WaitForSeconds(4f);
            var other = NetAvatar.All.FirstOrDefault(x => !x.IsOwner);
            float off = other != null ? Vector3.Distance(Flat(other.transform.position), Flat(theirs)) : 99f;
            Check(other != null && off < 0.6f, $"el otro jugador se ve donde está ({off:0.00} m)");
            var own = NetAvatar.All.FirstOrDefault(x => x.IsOwner);
            Check(own != null && own.GetComponentsInChildren<Renderer>().All(r => !r.enabled), "tu propio cuerpo no te tapa la vista");
            Check(other != null && other.GetComponentsInChildren<Renderer>().Any(r => r.enabled), "el cuerpo del otro se ve");
            yield return Shot(host ? "red_anfitrion" : "red_invitado");

            // the guest walks across in front of the host: the host must see it walking, not sliding
            if (host)
            {
                yield return new WaitForSeconds(2.5f);
                Check(other != null && other.ShownSpeed > 1.2f, $"el otro jugador camina con su animación ({(other != null ? other.ShownSpeed : 0f):0.0} m/s)");
                yield return Shot("red_anfitrion_caminando");
                yield return new WaitForSeconds(4f);   // the host stays until the guest is done
            }
            else
            {
                yield return new WaitForSeconds(0.5f);
                Vector3 from = b + Vector3.left * 2.5f;
                for (float w = 0f; w < 4f; w += Time.deltaTime)
                {
                    me.Teleport(from + Vector3.right * Mathf.PingPong(w * 2.2f, 5f), w * 2.2f % 10f < 5f ? 90f : 270f, 0f);
                    yield return null;
                }
            }

            // 1. the guest opens a door: it opens for the host too
            if (!host)
            {
                Interactions.Use(Players.Local, door);
                yield return new WaitForSeconds(1f);
                Check(door.IsOpen, "abrir una puerta la abre");
            }
            else
            {
                t = 0f;
                while (!door.IsOpen && t < 25f) { t += Time.deltaTime; yield return null; }
                Check(door.IsOpen, $"la puerta que abrió el invitado también se abre aquí ({door.name})");
            }

            // 2. the host takes a key: the guest has it too, and it is gone from the house
            double raceAt;
            if (host)
            {
                yield return new WaitForSeconds(1f);
                Interactions.Use(Players.Local, key);
                yield return null;
                Check(GameState.Instance.HasKey(keyId) && key == null, $"el anfitrión toma la {keyId}");
                raceAt = Unity.Netcode.NetworkManager.Singleton.ServerTime.Time + 8.0;
            }
            else
            {
                t = 0f;
                while (!(GameState.Instance.HasKey(keyId) && key == null) && t < 25f) { t += Time.deltaTime; yield return null; }
                Check(GameState.Instance.HasKey(keyId) && key == null, $"la llave que tomó el anfitrión también la tiene el invitado y desaparece ({keyId})");
                raceAt = Unity.Netcode.NetworkManager.Singleton.ServerTime.Time + 8.0;
            }

            // 3. the guest finds a memory: progress and threat go up for the group
            if (!host)
            {
                yield return new WaitForSeconds(1f);
                Interactions.Use(Players.Local, memory);
                yield return new WaitForSeconds(0.5f);
                Check(UIManager.Instance.IsReading, "quien encuentra el recuerdo lo lee");
                UIManager.Instance.CloseAll();
                Check(GameState.Instance.Objects.Contains("foto"), "el recuerdo cuenta para el progreso");
            }
            else
            {
                t = 0f;
                while (!GameState.Instance.Objects.Contains("foto") && t < 25f) { t += Time.deltaTime; yield return null; }
                yield return null;
                Check(GameState.Instance.Objects.Contains("foto") && !UIManager.Instance.IsReading,
                    "el recuerdo que encontró el invitado cuenta también aquí (sin abrirle la lectura)");
                Check(ThreatManager.Instance.Level == 1, $"la amenaza sube para todo el grupo ({ThreatManager.Instance.Level})");
            }

            // 4. both grab the same candle at the same moment: only one gets it
            while (Unity.Netcode.NetworkManager.Singleton.ServerTime.Time < raceAt) yield return null;
            int before = Inventory.Instance.Count(ResourceType.Vela);
            Interactions.Use(Players.Local, candle);
            yield return new WaitForSeconds(2f);
            int got = Inventory.Instance.Count(ResourceType.Vela) - before;
            Check(candle == null, "la vela desaparece de la casa para todos");
            Debug.Log($"[PruebaRed] VELA ({role}) {got}");
            yield return new WaitForSeconds(host ? 3f : 1f);
            Finish();
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
        }

        async void Finish()
        {
            Debug.Log($"[PruebaRed] RESULTADO ({role}): {(failures == 0 ? "OK" : "FALLÓ")} — {failures} fallos");
            if (CoopNetwork.Instance != null)
                await CoopNetwork.Instance.LeaveAsync();
            Debug.Log("[PruebaRed] red cerrada");
            Application.Quit(failures == 0 ? 0 : 1);
        }
    }
}
