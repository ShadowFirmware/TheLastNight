using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Release check for the built game: run "TheLastNight.exe -capturaUI &lt;folder&gt;" and it walks through the
    /// title screen, intro, item inspection, a document, Lucía's photo, the HUD, pause, controls, the creature's kill and its ending, saving a
    /// screenshot of each (with the real UI) and then quits. Does nothing without that argument.
    /// </summary>
    public class UICaptureRunner : MonoBehaviour
    {
        string folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-capturaUI");
            if (i < 0 || i + 1 >= args.Length)
                return;
            Application.runInBackground = true;   // a capture run must not pause when its window loses focus
            var runner = new GameObject("UICaptureRunner").AddComponent<UICaptureRunner>();
            runner.folder = args[i + 1];
            DontDestroyOnLoad(runner.gameObject);
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            SaveManager.DeleteSave();
            yield return Shot("0_aviso_audifonos", 1.6f);
            MenuManager.Instance.CloseNotice();
            yield return Shot("1_menu", 3f);
            if (!Edition.IsDemo)   // the co-op pages: Multijugador and a room (direct, no internet needed)
            {
                MenuManager.Instance.OpenOnline();
                yield return Shot("1b_multijugador", 1f);
                var coop = CoopNetwork.Ensure();
                coop.UseDirect();
                coop.Host();
                MenuManager.Instance.OpenOnline(true);
                yield return Shot("1c_sala", 2f);
                var leaving = coop.LeaveAsync();
                while (!leaving.IsCompleted) yield return null;
            }
            GameManager.Instance.StartGame(false);
            yield return Shot("2_intro", 3f);          // half typed
            UIManager.Instance.CloseReading();
            yield return Shot("2b_como_jugar", 1.2f);
            UIManager.Instance.CloseAll();

            var player = FindAnyObjectByType<PlayerInteractor>();
            if (Edition.IsDemo)
            {
                // the demo: the boarded attic, a closed basement door, and its ending
                player.Controller.Teleport(new Vector3(23.6f, 7.85f, 15.6f), 180f);
                yield return Shot("d1_atico_tapiado", 1.5f);
                player.Controller.Teleport(new Vector3(23.95f, -3.85f, 15.0f), 180f);
                yield return Shot("d2_sotano_cerrado", 1.5f);
                GameManager.Instance.Pause();
                MenuManager.Instance.OpenOptions();
                yield return Shot("d0_opciones", 1f);
                GameManager.Instance.Resume();
                GameManager.Instance.EndGame(StoryDatabase.Get("final_demo"));
                yield return Shot("d3_fin_demo", 14f);
                SaveManager.DeleteSave();
                Application.Quit();
                yield break;
            }
            yield return Inspect(player, "foto", "3_foto");
            yield return Inspect(player, "periodico", "4_documento");
            yield return Inspect(player, "dibujo", "5_dibujo");

            FindObjectsByType<ResourcePickup>().First(r => r.type == ResourceType.Fotografia).Interact(player);
            PhotoController.Instance.TakeOut();
            yield return Shot("6_foto_lucia", 1.2f);
            PhotoController.Instance.PutAway();
            // the HUD with something in the pockets and a slot in hand
            FindObjectsByType<ResourcePickup>().First(r => r.type == ResourceType.Vela).Interact(player);
            FindObjectsByType<ResourcePickup>().First(r => r.type == ResourceType.Medicamento).Interact(player);
            Inventory.Instance.Select(1);
            yield return Shot("7_hud", 1.5f);

            GameManager.Instance.Pause();
            yield return Shot("8_pausa", 1f);
            MenuManager.Instance.OpenOptions();
            yield return Shot("8a_opciones", 1f);
            MenuManager.Instance.OpenControls();
            yield return Shot("8b_controles", 1f);
            GameManager.Instance.Resume();

            // the basement monitors, live: stand in front of them
            var cctv = CctvSystem.Instance;
            if (cctv != null)
            {
                Vector3 screensAt = cctv.ScreensCentre;
                Vector3 room = new Vector3(28.5f, screensAt.y, 19.5f);
                Vector3 back = room - screensAt;
                back.y = 0f;
                Vector3 stand = screensAt + back.normalized * 1.9f;
                stand.y = -3.9f;
                var face = Quaternion.LookRotation(-back).eulerAngles.y;
                player.Controller.Teleport(stand, face);
                yield return Shot("8c_monitoreo", 2.5f);
                // under the mausoleum: the cell with Julián, the lab, and the mausoleum itself
                player.Controller.Teleport(new Vector3(59.3f, -4.4f, 18.2f), 165f);
                yield return Shot("8d_celda", 1.5f);
                player.Controller.Teleport(new Vector3(60.4f, -4.4f, 14.5f), 95f, 32f);
                yield return Shot("8d2_esqueleto", 1.2f);
                yield return Inspect(player, "nota_julian", "8d3_nota");
                player.Controller.Teleport(new Vector3(54.8f, -4.4f, 18.0f), 215f);
                yield return Shot("8e_laboratorio", 1.5f);
                player.Controller.Teleport(new Vector3(56.2f, -0.6f, 25.0f), 70f);
                yield return Shot("8f_mausoleo", 1.5f);
                for (int k = 0; k < 3; k++)   // what each hidden camera is filming right now
                {
                    yield return new WaitForSecondsRealtime(1.5f);
                    foreach (var cam in cctv.cameras)
                        SaveFeed(cam, $"feed_{cam.name}_{k}");
                }
            }

            // a mirror: stand in front of it and let the face come out of the glass
            var scares = MirrorScares.Instance;
            if (scares != null && scares.Count > 0)
            {
                var m = scares.mirrors[0];
                Vector3 n = (m.front.position - m.centre.position).normalized;
                Vector3 stand = m.centre.position + n * 1.4f;
                stand.y = m.centre.position.y - 1.45f;
                Vector3 look = -n; look.y = 0f;
                player.Controller.Teleport(stand, Quaternion.LookRotation(look).eulerAngles.y);
                yield return Shot("8g_espejo_antes", 0.8f);
                scares.Trigger(0);
                yield return Shot("8h_espejo_salto", 0.36f);
                yield return Shot("8i_espejo_encima", 0.12f);
            }
            player.Controller.Teleport(player.transform.position, player.transform.eulerAngles.y + 180f);   // back to the mirror: no second scare
            yield return new WaitForSeconds(2.5f);   // let the mirror's static die down before the kill

            // the creature's kill, with the real UI (blood) on top, and the ending it leads to
            var monster = MonsterSpawnManager.Instance.monster;
            var p = player.transform.position;
            if (!MonsterSpawnManager.Instance.TryFindPoint(p, 3f, 8f, false, out var spawn))
                spawn = p + player.transform.forward * 3f;
            monster.Appear(MonsterState.Persiguiendo, spawn);
            GameManager.Instance.CapturePlayer();
            yield return Shot("9_muerte_encuentro", 0.45f);    // it rears up in front of you
            Debug.Log($"[Captura] encuentro: estatica={ScreenEffects.Instance.StaticLevel:0.00} reloj={monster.KillClock:0.00} fase={GameManager.Instance.Phase} camara-cara={Vector3.Distance(FirstPersonController.View.transform.position, monster.Face):0.00} visible={monster.IsVisible} cordura={SanitySystem.Instance.Value:0}");
            yield return Shot("9a_muerte_garra", 0.6f);        // the claw in your chest, blood
            yield return Shot("9b_muerte_mirada", 0.9f);       // face to face
            yield return Shot("9c_muerte_fauces", 0.5f);      // its jaws wide open
            yield return Shot("9d_muerte_salto", 0.45f);        // the lunge
            yield return Shot("9e_final", 9f);
            SaveManager.DeleteSave();
            Application.Quit();
        }

        IEnumerator Inspect(PlayerInteractor player, string id, string file)
        {
            var item = FindObjectsByType<StoryItem>().FirstOrDefault(s => s.id == id);
            if (item == null)
                yield break;
            item.Interact(player);
            yield return Shot(file, 1.5f);
            UIManager.Instance.CloseReading();
            yield return null;
        }

        void SaveFeed(Camera cam, string name)
        {
            var rt = cam.targetTexture;
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = old;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
        }

        IEnumerator Shot(string name, float wait)
        {
            // frame rate over the wait, so a capture run doubles as a quick benchmark of this machine
            int frames = 0;
            float start = Time.realtimeSinceStartup, worst = 0f;
            while (Time.realtimeSinceStartup - start < wait)
            {
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                frames++;
                yield return null;
            }
            float span = Time.realtimeSinceStartup - start;
            Debug.Log($"[Captura] {name}: {frames / Mathf.Max(span, 0.001f):0} fps de media, peor cuadro {worst * 1000f:0} ms, {Screen.width}x{Screen.height}, calidad {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return new WaitForEndOfFrame();
            yield return null;
        }
    }
}
