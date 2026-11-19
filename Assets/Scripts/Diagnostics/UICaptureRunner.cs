using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Release check for the built game: run "TheLastNight.exe -capturaUI &lt;folder&gt;" and it walks through the
    /// title screen, intro, item inspection, a document, Lucía's photo, the HUD, pause and an ending, saving a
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
            var runner = new GameObject("UICaptureRunner").AddComponent<UICaptureRunner>();
            runner.folder = args[i + 1];
            DontDestroyOnLoad(runner.gameObject);
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            SaveManager.DeleteSave();
            yield return Shot("1_menu", 3f);
            GameManager.Instance.StartGame(false);
            yield return Shot("2_intro", 1.5f);
            UIManager.Instance.CloseReading();

            var player = FindAnyObjectByType<PlayerInteractor>();
            yield return Inspect(player, "foto", "3_foto");
            yield return Inspect(player, "periodico", "4_documento");
            yield return Inspect(player, "dibujo", "5_dibujo");

            FindObjectsByType<ResourcePickup>().First(r => r.type == ResourceType.Fotografia).Interact(player);
            PhotoController.Instance.TakeOut();
            yield return Shot("6_foto_lucia", 1.2f);
            PhotoController.Instance.PutAway();
            yield return Shot("7_hud", 1.5f);

            GameManager.Instance.Pause();
            yield return Shot("8_pausa", 1f);
            GameManager.Instance.Resume();

            EndingManager.Instance.Escape();
            yield return Shot("9_final", 6f);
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

        IEnumerator Shot(string name, float wait)
        {
            yield return new WaitForSecondsRealtime(wait);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return new WaitForEndOfFrame();
            yield return null;
        }
    }
}
