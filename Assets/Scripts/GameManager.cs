using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace TheLastNight
{
    public enum GamePhase { Menu, Playing, Paused, Capture, Ending }

    /// <summary>
    /// Run flow: main menu (with its own camera over the garden), new game / continue, pause (Esc), capture
    /// sequence (fade to black, collapse, back to the last checkpoint keeping progress) and endings.
    /// Runs before the UI so Esc pauses only when no panel is open.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class GameManager : MonoBehaviour
    {
        public Camera menuCamera;
        public float captureBlackout = 2.5f;
        [Tooltip("Seconds of calm before the creature can first appear")] public float initialGrace = 30f;

        public static GameManager Instance { get; private set; }
        public GamePhase Phase { get; private set; } = GamePhase.Menu;
        /// <summary>An ending is on screen; the run is over.</summary>
        public static bool IsOver => Instance != null && Instance.Phase == GamePhase.Ending;
        /// <summary>Anything but normal play (menu, pause, capture, ending): AI and input stand still.</summary>
        public static bool IsBusy => Instance != null && Instance.Phase != GamePhase.Playing;

        /// <summary>How many times the player has been caught this run.</summary>
        public int Captures { get; private set; }

        FirstPersonController player;
        Camera playerCamera;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            Settings.ApplyAll();
        }

        void Start()
        {
            player = FindAnyObjectByType<FirstPersonController>();
            playerCamera = FirstPersonController.View;
            ShowMenuView(true);
        }

        // ------------------------------------------------------------------ flow
        public void StartGame(bool continueSaved)
        {
            ShowMenuView(false);
            Phase = GamePhase.Playing;
            SaveManager.Instance.Begin(continueSaved);
            if (MonsterSpawnManager.Instance != null)
                MonsterSpawnManager.Instance.Cooldown(continueSaved ? 15f : initialGrace);
            if (continueSaved)
                UIManager.Instance.Message("Partida continuada desde el último punto de control.", 4f);
            else
                UIManager.Instance.ShowReading("THE LAST NIGHT", StoryDatabase.Data.intro);
        }

        public void Pause()
        {
            if (Phase != GamePhase.Playing)
                return;
            Phase = GamePhase.Paused;
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }

        public void Resume()
        {
            if (Phase != GamePhase.Paused)
                return;
            Phase = GamePhase.Playing;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        /// <summary>Back to the title screen (the run stays saved at its last checkpoint).</summary>
        public void QuitToMenu()
        {
            Debug.Log("[GameManager] Volver al menú desde la fase " + Phase);
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void ShowMenuView(bool menu)
        {
            if (menuCamera != null)
            {
                menuCamera.gameObject.SetActive(menu);
                playerCamera.enabled = !menu;
                if (playerCamera.TryGetComponent<AudioListener>(out var listener))
                    listener.enabled = !menu;
            }
            player.enabled = !menu;
        }

        void Update()
        {
            var kb = Keyboard.current;
            var ui = UIManager.Instance;
            bool panel = ui != null && ui.BlocksInput;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !panel)
            {
                if (Phase == GamePhase.Playing) Pause();
                else if (Phase == GamePhase.Paused && MenuManager.Instance != null) MenuManager.Instance.Back();
            }
            if (Phase == GamePhase.Ending && ui != null && ui.EndingReadyToClose && kb != null
                && (kb.enterKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame))
                QuitToMenu();

            bool locked = Phase == GamePhase.Playing && !panel;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        // ------------------------------------------------------------------ capture and endings
        public void CapturePlayer()
        {
            if (Phase == GamePhase.Playing)
                StartCoroutine(Capture("Despiertas en el suelo. Te duele la cabeza... no fue un sueño."));
        }

        /// <summary>Sanity reached zero: the mind gives out, same penalty as being caught.</summary>
        public void SanityCollapse()
        {
            if (Phase == GamePhase.Playing)
                StartCoroutine(Capture("Tu mente no lo soportó. Despiertas temblando, sin saber cuánto tiempo pasó."));
        }

        IEnumerator Capture(string wakeMessage)
        {
            Phase = GamePhase.Capture;
            Captures++;
            player.enabled = false;
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play2D(Sound.Colapso, 1f);
            yield return UIManager.Instance.Fade(1f, 0.35f);
            yield return new WaitForSeconds(captureBlackout);
            if (player.IsHidden)
                player.Unhide();
            foreach (var monster in MonsterAI.All)
                if (monster.IsVisible)
                    monster.Vanish();
            SaveManager.Instance.RespawnAtCheckpoint();
            if (MonsterSpawnManager.Instance != null)
                MonsterSpawnManager.Instance.Cooldown(25f);
            player.enabled = true;
            UIManager.Instance.Message(wakeMessage, 5f);
            Phase = GamePhase.Playing;
            yield return UIManager.Instance.Fade(0f, 1.5f);
        }

        public void EndGame(StoryEntry ending)
        {
            if (Phase == GamePhase.Ending)
                return;
            Phase = GamePhase.Ending;
            player.enabled = false;
            foreach (var monster in MonsterAI.All.ToArray())   // Freeze disables it, which removes it from All
                monster.Freeze();
            SaveManager.DeleteSave();
            UIManager.Instance.ShowEnding(ending);
        }
    }
}
