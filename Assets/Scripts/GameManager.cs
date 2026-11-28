using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace TheLastNight
{
    public enum GamePhase { Menu, Playing, Paused, Capture, Ending }

    /// <summary>
    /// Run flow: main menu (with its own camera over the garden), new game / continue, pause (Esc), death
    /// (caught by the creature or sanity at zero: the run ends with "La mansión") and the other endings.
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
            player = Players.LocalController;
            playerCamera = Players.LocalView;
            ShowMenuView(true);
        }

        // ------------------------------------------------------------------ flow
        public void StartGame(bool continueSaved)
        {
            ShowMenuView(false);
            Phase = GamePhase.Playing;
            // a new run spreads the memories, documents and pickups at random; a continued one keeps its draw
            ItemShuffle.Apply(continueSaved && SaveManager.HasSave ? SaveManager.SavedSeed() : ItemShuffle.NewSeed());
            SaveManager.Instance.Begin(continueSaved);
            if (MonsterSpawnManager.Instance != null)
                MonsterSpawnManager.Instance.Cooldown(continueSaved ? 15f : initialGrace);
            if (continueSaved)
                UIManager.Instance.Message(Loc.T("game.continued"), 4f);
            else
            {
                UIManager.Instance.ShowTyped("THE LAST NIGHT", StoryDatabase.Data.intro);
                UIManager.Instance.QueueReading(Loc.T("howto.heading"), Guide.HowToPlay());   // then what to do and how
            }
        }

        /// <summary>
        /// A co-op run begins (CoopNetwork, on every computer at once): the shared house (HouseSync), the creature
        /// run by the host (MonsterNet), being caught = a cell under the crypt (CoopCapture). Nothing touches the
        /// single-player save. <paramref name="slot"/> 0-3 spreads the players out.
        /// </summary>
        public void StartOnline(int slot)
        {
            ShowMenuView(false);
            Phase = GamePhase.Playing;
            CoopCapture.Begin();
            MonsterNet.Begin();   // the host runs the creature, guests show a puppet of it
            if (MonsterSpawnManager.Instance != null)
            {
                MonsterSpawnManager.Instance.enabled = Session.IsHost;
                MonsterSpawnManager.Instance.Cooldown(initialGrace);
            }
            var me = Players.LocalController;
            if (me != null)
                me.Teleport(me.transform.position + me.transform.right * (slot - 1.5f) * 1.3f, me.transform.eulerAngles.y);
            UIManager.Instance.ShowTyped("THE LAST NIGHT", StoryDatabase.Data.intro);
            UIManager.Instance.QueueReading(Loc.T("howto.heading"), Guide.HowToPlay());
        }

        /// <summary>
        /// Co-op: this player has the pause menu open. The house, the creature and the others go on (only this
        /// player's input stops): the run is shared, nobody can freeze it for everyone.
        /// </summary>
        public bool LocalMenu { get; private set; }

        public void Pause()
        {
            if (Phase != GamePhase.Playing)
                return;
            if (Session.IsOnline)
            {
                LocalMenu = true;
                return;
            }
            Phase = GamePhase.Paused;
            if (Session.PausesWorld)   // online the house keeps going while your menu is open
            {
                Time.timeScale = 0f;
                AudioListener.pause = true;
            }
        }

        public void Resume()
        {
            if (LocalMenu)
            {
                LocalMenu = false;
                return;
            }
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
            if (CoopNetwork.Instance != null)   // leaving a co-op run leaves its room
                CoopNetwork.Instance.Leave();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Co-op: after an ending, back to the room's lobby (everyone, if the host does it).</summary>
        public void ReturnToRoom()
        {
            Debug.Log("[GameManager] Volver a la sala desde la fase " + Phase);
            if (CoopNetwork.Instance != null)
                CoopNetwork.Instance.BackToRoom();
            else
                QuitToMenu();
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
            bool panel = ui != null && (ui.IsReading || ui.ShownEnding != null);
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !panel && (MenuManager.Instance == null || !MenuManager.Instance.CapturingKey))
            {
                if (Phase == GamePhase.Playing && !LocalMenu) Pause();
                else if ((Phase == GamePhase.Paused || LocalMenu) && MenuManager.Instance != null) MenuManager.Instance.Back();
            }
            if (Phase == GamePhase.Ending && ui != null && ui.EndingReadyToClose && kb != null
                && (kb.enterKey.wasPressedThisFrame || Controls.Pressed(GameAction.Interactuar)))
            {
                if (CoopNetwork.Instance != null && CoopNetwork.Instance.InRun)
                    ReturnToRoom();          // co-op: the same room, ready for another night
                else
                    QuitToMenu();
            }
            if (Phase == GamePhase.Ending && CoopNetwork.Instance != null && CoopNetwork.Instance.InRun
                && ui != null && ui.EndingReadyToClose && kb != null && kb.escapeKey.wasPressedThisFrame)
                QuitToMenu();                // co-op: leave the room for the main menu
            if (Phase == GamePhase.Ending && Edition.IsDemo && !string.IsNullOrEmpty(Edition.StoreUrl) && ui != null && ui.EndingReadyToClose
                && kb != null && kb.spaceKey.wasPressedThisFrame)
                Application.OpenURL(Edition.StoreUrl);   // the end of the demo: the store / donation page

            bool locked = (Phase == GamePhase.Playing && !panel && !LocalMenu) || Phase == GamePhase.Capture;   // no cursor over a death
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        // ------------------------------------------------------------------ death and endings
        /// <summary>The creature caught the player: the run ends ("La mansión", killed).</summary>
        public void CapturePlayer()
        {
            if (Phase == GamePhase.Playing)
                StartCoroutine(Death(false));
        }

        /// <summary>Sanity reached zero: the mind gives out and the run ends ("La mansión", madness).</summary>
        public void SanityCollapse()
        {
            if (Phase != GamePhase.Playing)
                return;
            if (Session.IsOnline)   // co-op: you faint and wake up in a cell; the others play on
            {
                if (!faintAsked)
                {
                    faintAsked = true;
                    CoopCapture.RequestFaint();
                }
                return;
            }
            StartCoroutine(Death(true));
        }

        bool faintAsked;

        /// <summary>
        /// Co-op: caught (by <paramref name="monster"/>, or fainted when null). The death plays as in single player,
        /// then you wake up locked in cell <paramref name="cell"/> under the crypt, out of play until rescued.
        /// </summary>
        public void CoopCaptured(MonsterAI monster, int cell)
        {
            StartCoroutine(CoopCaptureRoutine(monster, cell));
        }

        IEnumerator CoopCaptureRoutine(MonsterAI monster, int cell)
        {
            LocalMenu = false;
            Phase = GamePhase.Capture;
            player.enabled = false;
            var ui = UIManager.Instance;
            if (monster != null)
                yield return KilledBy(monster);
            else
            {
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.Scream(0.55f);
                    AudioManager.Instance.Play2D(Sound.Colapso, 1f);
                }
                yield return new WaitForSeconds(0.8f);
                yield return ui.Fade(1f, 1.5f);
                yield return new WaitForSeconds(1.5f);
            }
            // waking up in the cell
            ui.ClearBlood();
            if (player.TryGetComponent<CharacterController>(out var cc))
                cc.enabled = true;
            var marker = CoopCapture.Cell(cell);
            if (marker != null)
                player.Teleport(marker.position, 0f);   // facing the bars
            player.Caught = true;
            faintAsked = false;
            if (SanitySystem.Instance != null)
                SanitySystem.Instance.Value = Mathf.Max(SanitySystem.Instance.Value, 60f);
            Phase = GamePhase.Playing;
            player.enabled = true;
            yield return ui.Fade(0f, 1.5f);
            ui.Message(Loc.F("net.inCell", cell), 8f);
        }

        IEnumerator Death(bool madness)
        {
            Phase = GamePhase.Capture;
            Captures++;
            player.enabled = false;
            var killer = madness ? null : MonsterAI.All.FirstOrDefault(m => m.IsVisible);
            if (killer != null)
                yield return KilledBy(killer);
            else
            {
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.Scream(madness ? 0.55f : 1f);
                    AudioManager.Instance.Play2D(Sound.Colapso, 1f);
                }
                yield return new WaitForSeconds(0.8f);
                yield return UIManager.Instance.Fade(1f, madness ? 1.8f : 0.2f);
                yield return new WaitForSeconds(captureBlackout * 0.6f);
            }
            Phase = GamePhase.Playing;   // EndGame takes it from here
            if (EndingManager.Instance != null)
                EndingManager.Instance.Die(madness);
            else
                EndGame(StoryDatabase.Get(madness ? "final_mansion_locura" : "final_mansion_muerte"));
        }

        /// <summary>
        /// Caught by the creature (clip "Matar"): it rears up in front of you, its claw goes through your chest
        /// and lifts you, it brings its face to yours and opens its jaws while you bleed and scream; then it
        /// lunges, the jaws close over your head and everything goes black. Only the protagonist's dying screams and the chewing are heard in the dark.
        /// The camera is carried by the claw and looks where the bones are, so it always matches the animation.
        /// </summary>
        IEnumerator KilledBy(MonsterAI monster)
        {
            var audio = AudioManager.Instance;
            var ui = UIManager.Instance;
            if (player.TryGetComponent<CharacterController>(out var cc))
                cc.enabled = false;           // the claw moves the body from here on
            if (PhotoController.Instance != null)
                PhotoController.Instance.PutAway();

            monster.Kill(player.transform);
            Vector3 toMonster = monster.transform.position - player.transform.position;
            toMonster.y = 0f;
            player.transform.rotation = Quaternion.LookRotation(toMonster);
            Vector3 eye0 = player.transform.position + Vector3.up * player.standEye;
            Vector3 down = player.transform.forward * 0.22f - Vector3.up * 0.75f;   // your own chest, the claw in it
            if (audio != null)
                audio.PlayAt(Sound.Grito, monster.transform.position + Vector3.up * 2f, 0.4f);   // its roar (low: his scream must be heard)
            if (LuciaVoices.Instance != null)
                LuciaVoices.Instance.Say("ver", monster.Mouth, 0.45f, true);   // "ya te encontré", in her voice

            // the camera follows the bones after the animation each frame (KillCamera.LateUpdate)
            var view = gameObject.AddComponent<KillCamera>();
            view.monster = monster;
            view.eye0 = eye0;
            view.down = down;
            while (!view.Bitten)
                yield return null;

            // the bite: black at once; in the dark, bones giving way, chewing and the last of his voice
            ui.Blackout();
            if (view.Voice != null)
                view.Voice.Stop();
            Destroy(view);
            if (audio != null)
            {
                audio.Play2D(Sound.Mordida, 1f);
                audio.Play2DSource(Sound.Ahogo, 0.9f);
            }
            yield return new WaitForSeconds(3.2f);
        }

        public void EndGame(StoryEntry ending)
        {
            if (Phase == GamePhase.Ending)
                return;
            LocalMenu = false;
            if (Session.IsOnline && Session.IsHost)
                CoopSave.Delete();   // the group's night is over
            Phase = GamePhase.Ending;
            player.enabled = false;
            foreach (var monster in MonsterAI.All.ToArray())   // Freeze disables it, which removes it from All
                monster.Freeze();
            SaveManager.DeleteSave();
            UIManager.Instance.ShowEnding(ending);
        }
    }
}
