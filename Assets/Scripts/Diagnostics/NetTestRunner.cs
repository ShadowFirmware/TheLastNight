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
            yield return new WaitForSeconds(4f);
            var other = NetAvatar.All.FirstOrDefault(x => !x.IsOwner);
            float off = other != null ? Vector3.Distance(Flat(other.transform.position), Flat(theirs)) : 99f;
            Check(other != null && off < 0.6f, $"el otro jugador se ve donde está ({off:0.00} m)");
            var own = NetAvatar.All.FirstOrDefault(x => x.IsOwner);
            Check(own != null && own.GetComponentsInChildren<Renderer>().All(r => !r.enabled), "tu propio cuerpo no te tapa la vista");
            Check(other != null && other.GetComponentsInChildren<Renderer>().Any(r => r.enabled), "el cuerpo del otro se ve");
            yield return Shot(host ? "red_anfitrion" : "red_invitado");
            yield return new WaitForSeconds(host ? 6f : 1f);   // the host stays until the guest has looked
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
