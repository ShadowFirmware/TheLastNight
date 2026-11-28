using System.Linq;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Title, pause, options (with rebindable controls), credits and new-game confirmation screens. Drawn with IMGUI on a 1080p virtual
    /// canvas (scaled to any resolution) with the game's fonts. The title screen sits over the menu camera.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class MenuManager : MonoBehaviour
    {
        enum Page { None, Main, ConfirmNew, Options, Controls, Credits, Pause, HowTo, Notice, Online, Join, Lobby, Voices }

        public static MenuManager Instance { get; private set; }

        Page page = Page.Main, optionsReturn;
        float pageShownAt, creditsScroll, rebindDoneAt;
        Font bodyFont, titleFont;
        GUIStyle title, titleCentered, subtitle, subtitleBig, button, label, small, smallCentered, credits, keyStyle, howTo;
        string creditsText, creditsLang;

        /// <summary>The credits in the player's language (Creditos.txt, Creditos_en.txt...).</summary>
        string CreditsText
        {
            get
            {
                if (creditsText == null || creditsLang != Loc.Lang)
                {
                    var c = Loc.Resource("Creditos");
                    creditsText = c != null ? c.text : "THE LAST NIGHT";
                    creditsLang = Loc.Lang;
                }
                return creditsText;
            }
        }
        Texture2D headphones;
        GUIStyle noticeText, noticeBody, codeField, roomCode, nameField;
        string joinCode = "";

        /// <summary>The "use headphones" notice opens the game once per launch (not when coming back to the menu).</summary>
        static bool noticeShown;
        public bool ShowingNotice => page == Page.Notice;
        /// <summary>The co-op room page is open (tests).</summary>
        public bool ShowingRoom => page == Page.Lobby;

        /// <summary>Go on from the notice to the title screen (any key does it; capture runs call it).</summary>
        public void CloseNotice()
        {
            if (page == Page.Notice)
                Show(Page.Main);
        }
        const float NoticeSeconds = 7f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => noticeShown = false;   // domain reload is off in the editor

        void Awake()
        {
            Instance = this;
            if (CoopNetwork.Instance != null && CoopNetwork.Instance.Status == CoopNetwork.State.InRoom)
            {
                page = Page.Lobby;          // back from a co-op night: straight to the room
                pageShownAt = Time.unscaledTime;
            }
            else if (!noticeShown)
            {
                page = Page.Notice;
                pageShownAt = Time.unscaledTime;
            }
            noticeShown = true;
            bodyFont = Resources.Load<Font>("Fuentes/SpecialElite-Regular");
            titleFont = Resources.Load<Font>("Fuentes/Creepster-Regular");
            if (GetComponent<MenuMusic>() == null)
                gameObject.AddComponent<MenuMusic>();
        }

        public bool IsOpen => page != Page.None;

        /// <summary>Waiting for a key to rebind an action: Esc cancels it instead of leaving the page.</summary>
        public bool CapturingKey => rebinding != null;

        GameAction? rebinding;

        /// <summary>Esc: leave a sub-page, or resume from pause.</summary>
        public void Back()
        {
            if (rebinding != null)
            {
                rebinding = null;
                return;
            }
            switch (page)
            {
                case Page.Options:
                case Page.Credits:
                    Show(optionsReturn);
                    break;
                case Page.ConfirmNew:
                    Show(Page.Main);
                    break;
                case Page.Controls:
                    Show(Page.Options);
                    break;
                case Page.HowTo:
                    Show(Page.Pause);
                    break;
                case Page.Pause:
                    Resume();
                    break;
                case Page.Online:
                    Show(Page.Main);
                    break;
                case Page.Join:
                    Show(Page.Online);
                    break;
                case Page.Lobby:
                    LeaveRoom();
                    break;
                case Page.Voices:
                    Show(Page.Pause);
                    break;
            }
        }

        /// <summary>Capture runs: the Multijugador page, or the room once one is open.</summary>
        public void OpenOnline(bool room = false) => Show(room ? Page.Lobby : Page.Online);

        /// <summary>A co-op run is starting: the menu gets out of the way.</summary>
        public void CloseForRun() => page = Page.None;

        void LeaveRoom()
        {
            if (CoopNetwork.Instance != null)
                CoopNetwork.Instance.Leave();
            Show(Page.Online);
        }

        /// <summary>Opens Opciones (from the pause menu; capture runs).</summary>
        public void OpenOptions()
        {
            optionsReturn = Page.Pause;
            Show(Page.Options);
        }

        /// <summary>Opens Opciones → Controles (from the pause menu).</summary>
        public void OpenControls()
        {
            optionsReturn = Page.Pause;
            Show(Page.Controls);
        }

        void Show(Page p)
        {
            rebinding = null;
            page = p;
            pageShownAt = Time.unscaledTime;
            creditsScroll = 0f;
        }

        void Update()
        {
            if (rebinding != null)
            {
                var key = Controls.AnyKeyPressed();
                if (key == UnityEngine.InputSystem.Key.Escape)
                    rebinding = null;
                else if (key != UnityEngine.InputSystem.Key.None)
                {
                    Controls.Set(rebinding.Value, key);
                    rebinding = null;
                    rebindDoneAt = Time.unscaledTime;
                }
            }
            if (page == Page.Notice)
            {
                float t = Time.unscaledTime - pageShownAt;
                var kb = UnityEngine.InputSystem.Keyboard.current;
                var mouse = UnityEngine.InputSystem.Mouse.current;
                bool skip = t > 1f && ((kb != null && kb.anyKey.wasPressedThisFrame) || (mouse != null && mouse.leftButton.wasPressedThisFrame));
                if (skip || t > NoticeSeconds)
                    Show(Page.Main);
                return;
            }
            var gm = GameManager.Instance;
            if (gm == null)
                return;
            bool paused = gm.Phase == GamePhase.Paused || gm.LocalMenu;   // co-op: a menu over a house that goes on
            if (paused && page == Page.None)
                Show(Page.Pause);
            else if (!paused && gm.Phase != GamePhase.Menu && page != Page.None)
                page = Page.None;
        }

        void Resume()
        {
            page = Page.None;
            GameManager.Instance.Resume();
        }

        // ------------------------------------------------------------------ drawing
        void OnGUI()
        {
            if (page == Page.None)
                return;
            BuildStyles();
            GUI.depth = -10;
            float scale = Screen.height / 1080f;
            float vw = Screen.width / scale;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float fade = Mathf.Clamp01((Time.unscaledTime - pageShownAt) / 0.35f);

            if (page == Page.Notice)
            {
                NoticePage(vw);
                GUI.matrix = old;
                return;
            }
            if (page == Page.Controls || page == Page.HowTo)
                Darken(vw, 0.9f);
            else if (page == Page.Main || page == Page.ConfirmNew || page == Page.Online || page == Page.Join || page == Page.Lobby
                     || ((optionsReturn == Page.Main || optionsReturn == Page.Lobby) && (page == Page.Options || page == Page.Credits)))
                DrawTitleBackdrop(vw);
            else
                Darken(vw, 0.75f);

            GUI.color = new Color(1, 1, 1, fade);
            switch (page)
            {
                case Page.Main: MainPage(vw); break;
                case Page.ConfirmNew: ConfirmPage(vw); break;
                case Page.Pause: PausePage(vw); break;
                case Page.Options: OptionsPage(vw); break;
                case Page.Controls: ControlsPage(vw); break;
                case Page.HowTo: HowToPage(vw); break;
                case Page.Credits: CreditsPage(vw); break;
                case Page.Online: OnlinePage(); break;
                case Page.Join: JoinPage(); break;
                case Page.Lobby: LobbyPage(); break;
                case Page.Voices: VoicesPage(vw); break;
            }
            GUI.color = Color.white;
            GUI.matrix = old;
            if (Event.current.type == EventType.Repaint)
            {
                if (!anyHover) hovered = default;
                anyHover = false;
            }
        }

        void DrawTitleBackdrop(float vw)
        {
            // dark band on the left so the text reads over the garden
            for (int i = 0; i < 24; i++)
            {
                float a = Mathf.Lerp(0.85f, 0f, i / 23f);
                GUI.color = new Color(0, 0, 0, a);
                GUI.DrawTexture(new Rect(i * 40f, 0, 40f, 1080f), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
        }

        static void Darken(float vw, float alpha)
        {
            GUI.color = new Color(0, 0, 0, alpha);
            GUI.DrawTexture(new Rect(0, 0, vw, 1080f), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void MainPage(float vw)
        {
            // the title flickers like a failing bulb
            float flicker = Mathf.PerlinNoise(Time.unscaledTime * 3f, 0f) > 0.2f ? 1f : 0.35f;
            var c = GUI.color;
            GUI.color = new Color(0.85f, 0.82f, 0.78f, c.a * flicker);
            GUI.Label(new Rect(110, 150, 1100, 200), "THE LAST NIGHT", title);
            GUI.color = new Color(0.7f, 0.15f, 0.15f, c.a);
            GUI.Label(new Rect(118, 340, 900, 50), Loc.T("menu.subtitle"), subtitle);
            if (Edition.IsDemo)
            {
                GUI.color = new Color(0.85f, 0.82f, 0.78f, c.a * 0.8f);
                GUI.Label(new Rect(118, 392, 900, 50), Loc.T("menu.demo"), subtitle);
            }
            GUI.color = c;

            float y = 470;
            if (SaveManager.HasSave && Button(new Rect(120, y, 520, 64), Loc.T("menu.continue")))
                GameManager.Instance.StartGame(true);
            if (SaveManager.HasSave) y += 76;
            if (Button(new Rect(120, y, 520, 64), Loc.T("menu.new")))
            {
                if (SaveManager.HasSave) Show(Page.ConfirmNew);
                else GameManager.Instance.StartGame(false);
            }
            y += 76;
            if (!Edition.IsDemo)   // co-op is a mode of its own, only in the full game
            {
                if (Button(new Rect(120, y, 520, 64), Loc.T("menu.multiplayer")))
                {
                    CoopNetwork.Notice = null;
                    Show(Page.Online);
                }
                y += 76;
            }
            if (Button(new Rect(120, y, 520, 64), Loc.T("menu.options"))) { optionsReturn = Page.Main; Show(Page.Options); }
            y += 76;
            if (Button(new Rect(120, y, 520, 64), Loc.T("menu.credits"))) { optionsReturn = Page.Main; Show(Page.Credits); }
            y += 76;
            if (Button(new Rect(120, y, 520, 64), Loc.T("menu.quit"))) GameManager.Instance.QuitGame();
            GUI.Label(new Rect(120, 1020, 600, 40), Loc.F("menu.footer", Application.version), small);
        }

        /// <summary>Black screen at launch: headphones, a content warning, any key to go on.</summary>
        void NoticePage(float vw)
        {
            Darken(vw, 1f);
            float t = Time.unscaledTime - pageShownAt;
            float a = Mathf.Clamp01(t / 0.8f) * Mathf.Clamp01((NoticeSeconds - t) / 0.6f);
            if (headphones == null)
                headphones = MakeHeadphones();
            float cx = vw / 2f;
            GUI.color = new Color(0.85f, 0.82f, 0.78f, a);
            GUI.DrawTexture(new Rect(cx - 90f, 250f, 180f, 180f), headphones);
            GUI.Label(new Rect(0, 470, vw, 80), Loc.T("notice.title"), noticeText);
            GUI.color = new Color(0.75f, 0.72f, 0.68f, a);
            GUI.Label(new Rect(cx - 600f, 560, 1200, 90), Loc.T("notice.body"), noticeBody);
            GUI.color = new Color(0.9f, 0.45f, 0.4f, a);
            GUI.Label(new Rect(cx - 600f, 690, 1200, 60), Loc.T("notice.warning"), smallCentered);
            if (t > 1f)
            {
                GUI.color = new Color(1f, 1f, 1f, a * (0.35f + 0.25f * Mathf.Sin(Time.unscaledTime * 3f)));
                GUI.Label(new Rect(0, 960, vw, 40), Loc.T("notice.continue"), smallCentered);
            }
            GUI.color = Color.white;
        }

        /// <summary>A headphones icon drawn in code: the headband arc and two ear cups, anti-aliased.</summary>
        static Texture2D MakeHeadphones()
        {
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            Vector2 c = new Vector2(128f, 118f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    // headband: the upper half of a ring (texture y grows upwards)
                    float band = p.y >= c.y ? Mathf.Abs((p - c).magnitude - 88f) - 9f : 999f;
                    // ear cups: rounded boxes at both ends of the band
                    float cup = Mathf.Min(RoundBox(p - new Vector2(c.x - 88f, 92f), new Vector2(17f, 42f), 14f),
                                          RoundBox(p - new Vector2(c.x + 88f, 92f), new Vector2(17f, 42f), 14f));
                    float d = Mathf.Min(band, cup);
                    float alpha = Mathf.Clamp01(0.5f - d);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static float RoundBox(Vector2 p, Vector2 half, float r)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + new Vector2(r, r);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        // ------------------------------------------------------------------ co-op
        /// <summary>Multijugador: make a room or join one with its code.</summary>
        void OnlinePage()
        {
            GUI.Label(new Rect(120, 180, 1100, 90), Loc.T("net.title"), subtitleBig);
            GUI.Label(new Rect(120, 268, 1100, 50), Loc.T("net.subtitle"), label);
            GUI.Label(new Rect(120, 340, 400, 56), Loc.T("net.yourName"), label);
            string typedName = GUI.TextField(new Rect(430, 336, 420, 60), Settings.PlayerName, 16, nameField);
            if (typedName != Settings.PlayerName)
                Settings.PlayerName = typedName;   // used from the next room you make or join
            float y = 440;
            if (CoopSave.Exists && Button(new Rect(120, y, 520, 64), Loc.T("net.continue")))
            {
                CoopNetwork.Notice = null;
                var coop = CoopNetwork.Ensure();
                coop.ContinueSaved = true;
                coop.Host();
                Show(Page.Lobby);
            }
            if (CoopSave.Exists) y += 76;
            if (Button(new Rect(120, y, 520, 64), Loc.T("net.host")))
            {
                CoopNetwork.Notice = null;
                CoopNetwork.Ensure().Host();
                Show(Page.Lobby);
            }
            y += 76;
            if (Button(new Rect(120, y, 520, 64), Loc.T("net.join")))
            {
                CoopNetwork.Notice = null;
                joinCode = "";
                Show(Page.Join);
            }
            y += 76;
            if (Button(new Rect(120, y, 520, 64), Loc.T("common.back"))) Show(Page.Main);
            if (!string.IsNullOrEmpty(CoopNetwork.Notice))
                Warning(new Rect(120, y + 110, 1100, 80), CoopNetwork.Notice);
        }

        /// <summary>Type the room code (letters and digits, shown in capitals).</summary>
        void JoinPage()
        {
            GUI.Label(new Rect(120, 180, 1100, 90), Loc.T("net.join"), subtitleBig);
            GUI.Label(new Rect(120, 300, 1100, 50), Loc.T("net.codeLabel"), label);
            var e = Event.current;
            bool enter = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
            GUI.SetNextControlName("codigo");
            string typed = GUI.TextField(new Rect(120, 360, 520, 80), joinCode, 8, codeField);
            joinCode = new string(typed.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
            GUI.FocusControl("codigo");
            bool ready = joinCode.Length > 0 || (CoopNetwork.Instance != null && CoopNetwork.Instance.Direct);
            if ((Button(new Rect(120, 470, 520, 64), Loc.T("net.joinButton")) || enter) && ready)
            {
                CoopNetwork.Ensure().Join(joinCode);
                Show(Page.Lobby);
            }
            if (Button(new Rect(120, 546, 520, 64), Loc.T("common.back"))) Show(Page.Online);
        }

        /// <summary>The room: its code to share, who is in, and the host's button to start.</summary>
        void LobbyPage()
        {
            var coop = CoopNetwork.Instance;
            GUI.Label(new Rect(120, 180, 1100, 90), Loc.T("net.room"), subtitleBig);
            if (coop == null || coop.Status == CoopNetwork.State.Failed)
            {
                Warning(new Rect(120, 290, 1100, 120), coop != null ? coop.Error : CoopNetwork.Notice ?? "");
                if (Button(new Rect(120, 450, 520, 64), Loc.T("common.back")))
                    LeaveRoom();
                return;
            }
            if (coop.Status != CoopNetwork.State.InRoom)
            {
                GUI.Label(new Rect(120, 290, 1100, 60), Loc.T("net.connecting"), label);
                if (Button(new Rect(120, 450, 520, 64), Loc.T("common.back")))
                    LeaveRoom();
                return;
            }
            GUI.Label(new Rect(120, 280, 1100, 80), coop.Direct ? Loc.T("net.lan") : Loc.F("net.code", coop.Code), roomCode);
            if (!coop.Direct)
                GUI.Label(new Rect(120, 360, 1100, 40), Loc.T("net.codeHint"), small);
            float y = 430;
            GUI.Label(new Rect(120, y, 900, 50), Loc.F("net.players", coop.PlayerCount, CoopNetwork.MaxPlayers), label);
            y += 56;
            y = PlayerRows(150, y, true);
            // the voice chat: is it working here? (fewer in the channel than in the room = someone isn't connected)
            var voice = VoiceChat.Instance;
            string voiceLine = !Settings.VoiceChat ? Loc.T("net.voiceOff")
                : voice == null || coop.Direct ? Loc.T("net.voiceDirect")
                : voice.Status == VoiceChat.State.On ? Loc.F("net.voiceOn", voice.InChannel)
                : voice.Status == VoiceChat.State.Unavailable ? Loc.F("net.voiceFailed", voice.LastError)
                : Loc.T("net.voiceConnecting");
            GUI.Label(new Rect(120, y + 14, 1100, 40), voiceLine, small);
            if (voice != null && voice.Status == VoiceChat.State.Unavailable && !coop.Direct && Settings.VoiceChat
                && Button(new Rect(120, y + 56, 520, 56), Loc.T("net.voiceRetry")))
                voice.Retry();
            y = Mathf.Max(y + 130, 760);
            if (coop.IsHost)
            {
                if (Button(new Rect(120, y, 520, 64), Loc.T("net.start")))
                    coop.StartRun();
            }
            else
                GUI.Label(new Rect(120, y, 1100, 64), Loc.T("net.waiting"), label);
            if (Button(new Rect(120, y + 76, 520, 64), Loc.T("menu.options")))
            {
                optionsReturn = Page.Lobby;   // a setting to fix (the mic, the volume...) without leaving the room
                Show(Page.Options);
            }
            if (Button(new Rect(120, y + 152, 520, 64), Loc.T("net.leave")))
                LeaveRoom();
        }

        /// <summary>
        /// One row per player: name (host, you), a mark while they talk, and how loud you hear them (only for
        /// you; -50..50 for Vivox, shown 0-200 %). Returns the y under the last row.
        /// </summary>
        GUIStyle pingStyle;

        float PlayerRows(float x, float y, bool showPing = false)
        {
            var voice = VoiceChat.Instance;
            bool voiceOn = voice != null && voice.Status == VoiceChat.State.On;
            for (int i = 0; i < NetAvatar.All.Count; i++)
            {
                var a = NetAvatar.All[i];
                string who = a.DisplayName + (i == 0 ? " " + Loc.T("net.hostTag") : "") + (a.IsOwner ? " " + Loc.T("net.youTag") : "");
                bool talking = voiceOn && voice.IsSpeaking(a.OwnerClientId);
                var c = GUI.color;
                if (talking) GUI.color = new Color(0.55f, 1f, 0.6f, c.a);
                // the connection only in the room, before the night: its own column before the names (aligned)
                float nameX = showPing ? x + 175 : x;
                GUI.Label(new Rect(x, y, 40, 46), "·", label);
                GUI.Label(new Rect(nameX + (showPing ? 0 : 24), y, 620 - (nameX - x), 46), who + (talking ? "  )))" : ""), label);
                GUI.color = c;
                if (showPing)
                    Signal.Draw(new Rect(x + 24, y + 10, 34, 26), a.PingMs, pingStyle ??= new GUIStyle(label) { fontSize = Mathf.RoundToInt(label.fontSize * 0.8f), wordWrap = false, alignment = TextAnchor.MiddleLeft }, c.a);
                if (voiceOn && !a.IsOwner && voice.HasVoice(a.OwnerClientId))
                {
                    int v = voice.VolumeOf(a.OwnerClientId);
                    float nv = GUI.HorizontalSlider(new Rect(x + 640, y + 18, 220, 30), v, -50f, 50f);
                    if (Mathf.RoundToInt(nv) != v)
                        voice.SetVolume(a.OwnerClientId, Mathf.RoundToInt(nv));
                    GUI.Label(new Rect(x + 880, y, 120, 46), $"{(v + 50) * 2}%", label);
                }
                y += 48;
            }
            return y;
        }

        /// <summary>Co-op pause: everyone's voice and how loud you hear them.</summary>
        void VoicesPage(float vw)
        {
            float x = vw / 2 - 500;
            GUI.Label(new Rect(x, 150, 1000, 90), Loc.T("net.voices"), subtitleBig);
            GUI.Label(new Rect(x, 240, 1000, 40), Loc.T("net.voicesHint"), small);
            float y = PlayerRows(x, 300);
            if (Button(new Rect(x, Mathf.Max(y + 40, 560), 520, 64), Loc.T("common.back"))) Show(Page.Pause);
        }

        void Warning(Rect r, string text)
        {
            var c = GUI.color;
            GUI.color = new Color(0.95f, 0.45f, 0.4f, c.a);
            GUI.Label(r, text, label);
            GUI.color = c;
        }

        void ConfirmPage(float vw)
        {
            GUI.Label(new Rect(120, 330, 1100, 120), Loc.T("confirm.text"), label);
            if (Button(new Rect(120, 500, 520, 64), Loc.T("confirm.yes")))
                GameManager.Instance.StartGame(false);
            if (Button(new Rect(120, 576, 520, 64), Loc.T("confirm.cancel")))
                Show(Page.Main);
        }

        void PausePage(float vw)
        {
            float x = vw / 2 - 260;
            GUI.Label(new Rect(0, 200, vw, 160), Loc.T("pause.title"), titleCentered);
            string goal = Guide.Objective();
            if (!string.IsNullOrEmpty(goal))
                GUI.Label(new Rect(vw / 2 - 600, 350, 1200, 50), Loc.F("pause.objective", goal), smallCentered);
            float py = 420;
            if (Button(new Rect(x, py, 520, 64), Loc.T("pause.resume"))) Resume();
            py += 76;
            if (Button(new Rect(x, py, 520, 64), Loc.T("pause.howto"))) Show(Page.HowTo);
            py += 76;
            if (Button(new Rect(x, py, 520, 64), Loc.T("menu.options"))) { optionsReturn = Page.Pause; Show(Page.Options); }
            py += 76;
            if (Session.IsOnline)   // co-op: everyone's voice
            {
                if (Button(new Rect(x, py, 520, 64), Loc.T("net.voices"))) Show(Page.Voices);
                py += 76;
            }
            if (Button(new Rect(x, py, 520, 64), Loc.T("pause.menu"))) GameManager.Instance.QuitToMenu();
            py += 76;
            if (Button(new Rect(x, py, 520, 64), Loc.T("pause.quit"))) GameManager.Instance.QuitGame();
            GUI.Label(new Rect(0, py + 106, vw, 40), Loc.T("pause.saved"), smallCentered);
        }

        void OptionsPage(float vw)
        {
            float x = optionsReturn == Page.Main || optionsReturn == Page.Lobby ? 120 : vw / 2 - 450;
            GUI.Label(new Rect(x, 120, 900, 90), Loc.T("options.title"), subtitleBig);
            float y = 235;
            rowStep = 60;
            Settings.Sensitivity = Slider(x, ref y, Loc.T("options.sensitivity"), Settings.Sensitivity, 0.03f, 0.4f, $"{Settings.Sensitivity / 0.12f:0.0}x");
            Settings.Volume = Slider(x, ref y, Loc.T("options.volume"), Settings.Volume, 0f, 1f, $"{Settings.Volume * 100f:0}%");
            Settings.Brightness = Slider(x, ref y, Loc.T("options.brightness"), Settings.Brightness, -1f, 1f, Settings.Brightness >= 0 ? $"+{Settings.Brightness:0.0}" : $"{Settings.Brightness:0.0}");
            bool inv = Toggle(x, ref y, Loc.T("options.invert"), Settings.InvertY);
            if (inv != Settings.InvertY) Settings.InvertY = inv;
            GUI.Label(new Rect(x, y, 420, 50), Loc.T("options.display"), label);
            if (Button(new Rect(x + 430, y - 4, 480, 56), Loc.T("display." + Settings.WindowMode)))
                Settings.WindowMode = (Settings.WindowMode + 1) % 3;   // fullscreen → borderless → window
            y += rowStep;
            bool tips = Toggle(x, ref y, Loc.T("options.hints"), Settings.Hints);
            if (tips != Settings.Hints) Settings.Hints = tips;
            if (!Edition.IsDemo)   // co-op only
            {
                bool voice = Toggle(x, ref y, Loc.T("options.voice"), Settings.VoiceChat);
                if (voice != Settings.VoiceChat) Settings.VoiceChat = voice;
                GUI.Label(new Rect(x, y, 420, 50), Loc.T("options.mic"), label);
                if (Button(new Rect(x + 430, y - 4, 480, 56), Loc.F("mic." + Settings.MicMode, Controls.KeyName(GameAction.Hablar))))
                    Settings.MicMode = (Settings.MicMode + 1) % 3;   // voice activation → push to talk → off
                y += rowStep;
            }
            string q = QualitySettings.names[Settings.Quality];
            q = Loc.T("quality." + q, q);
            GUI.Label(new Rect(x, y, 420, 50), Loc.T("options.quality"), label);
            if (Button(new Rect(x + 430, y - 4, 480, 56), q))
                Settings.Quality = (Settings.Quality + 1) % QualitySettings.names.Length;
            y += rowStep;
            GUI.Label(new Rect(x, y, 420, 50), Loc.T("options.language"), label);
            if (Button(new Rect(x + 430, y - 4, 480, 56), Loc.Names[Loc.Index]))
                Loc.Next();
            y += rowStep + 14;
            rowStep = 70;
            if (Button(new Rect(x, y, 520, 64), Loc.T("options.controls"))) Show(Page.Controls);
            y += 72;
            if (Button(new Rect(x, y, 520, 64), Loc.T("common.back"))) Show(optionsReturn);
        }

        /// <summary>
        /// Two columns of actions with their key; click a key and press the new one (Esc cancels). A key that
        /// another action had is swapped with it. "Restablecer" brings back the defaults.
        /// </summary>
        void ControlsPage(float vw)
        {
            float colW = 820f, left = vw / 2 - colW - 20, right = vw / 2 + 20;
            GUI.Label(new Rect(left, 120, 1200, 90), Loc.T("controls.title"), subtitleBig);
            GUI.Label(new Rect(left, 200, 1600, 40),
                rebinding != null ? Loc.F("controls.waiting", Controls.Label(rebinding.Value)) : Loc.T("controls.help"), small);

            var actions = Controls.All;
            int half = 8;   // movement on the left, actions and inventory on the right
            for (int i = 0; i < actions.Length; i++)
            {
                bool l = i < half;
                float y = 270 + (l ? i : i - half) * 62;
                ControlRow(l ? left : right, y, colW, actions[i]);
            }
            float fy = 270 + (actions.Length - half) * 62;
            FixedRow(right, fy, colW, Loc.T("controls.wheel"), Loc.T("controls.wheelKey"));
            FixedRow(right, fy + 62, colW, Loc.T("controls.pause"), "Esc");

            float by = 900;
            if (Button(new Rect(left, by, 760, 64), Loc.T("controls.reset")))
            {
                Controls.ResetAll();
                rebinding = null;
            }
            if (Button(new Rect(left, by + 76, 520, 64), Loc.T("common.back"))) Show(Page.Options);
        }

        void ControlRow(float x, float y, float width, GameAction action)
        {
            bool waiting = rebinding == action;
            var key = Controls.Get(action);
            bool changed = key != Controls.Default(action);
            GUI.Label(new Rect(x, y, 470, 56), Controls.Label(action), label);
            var box = new Rect(x + 480, y + 4, 200, 50);
            var c = GUI.color;
            GUI.color = waiting ? new Color(0.6f, 0.12f, 0.1f, 0.85f * c.a)
                      : box.Contains(Event.current.mousePosition) ? new Color(1f, 1f, 1f, 0.16f * c.a)
                      : new Color(1f, 1f, 1f, 0.07f * c.a);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = c;
            string shown = waiting ? (Mathf.Repeat(Time.unscaledTime, 1f) < 0.6f ? "..." : "") : Controls.KeyName(key);
            if (GUI.Button(box, shown, keyStyle) && Time.unscaledTime - pageShownAt > 0.25f && Time.unscaledTime - rebindDoneAt > 0.2f)
            {
                rebinding = waiting ? null : action;
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play2D(Sound.Golpe, 0.2f);
            }
            if (changed && !waiting)   // show what it was by default
                GUI.Label(new Rect(x + 690, y, width - 690, 56), Loc.F("controls.default", Controls.KeyName(Controls.Default(action))), small);
        }

        void FixedRow(float x, float y, float width, string name, string key)
        {
            GUI.Label(new Rect(x, y, 470, 56), name, label);
            var c = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.5f * c.a);
            GUI.Label(new Rect(x + 480, y + 4, 260, 50), key, keyStyle);
            GUI.color = c;
        }

        /// <summary>The goal, how to survive and the controls (the same page shown after the intro).</summary>
        void HowToPage(float vw)
        {
            float pw = Mathf.Min(1400f, vw - 160f), x = (vw - pw) / 2;
            GUI.Label(new Rect(x, 70, pw, 90), Loc.T("howto.title"), subtitleBig);
            GUI.Label(new Rect(x, 170, pw, 760), Guide.HowToPlay(), howTo);
            if (Button(new Rect(x, 960, 520, 64), Loc.T("common.back"))) Show(Page.Pause);
        }

        void CreditsPage(float vw)
        {
            float x = optionsReturn == Page.Main ? 120 : vw / 2 - 450;
            creditsScroll += Time.unscaledDeltaTime * 28f;
            float h = credits.CalcHeight(new GUIContent(CreditsText), 900);
            float y = 1000 - creditsScroll;
            if (y + h < 120) creditsScroll = 0f;
            GUI.BeginGroup(new Rect(x, 120, 900, 820));
            GUI.Label(new Rect(0, y - 120, 900, h), CreditsText, credits);
            GUI.EndGroup();
            if (Button(new Rect(x, 970, 520, 64), Loc.T("common.back"))) Show(optionsReturn);
        }

        // ------------------------------------------------------------------ widgets
        float rowStep = 70;
        Rect hovered;
        bool anyHover;

        bool Button(Rect r, string text)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            if (hover && Event.current.type == EventType.Repaint)
            {
                anyHover = true;
                if (hovered != r)   // the cursor reaches a new option: a soft click
                {
                    hovered = r;
                    if (AudioManager.Instance != null)
                        AudioManager.Instance.PlayVaried(Sound.Tecla, 0.18f, 0.08f);
                }
            }
            var c = GUI.color;
            if (hover)
            {
                GUI.color = new Color(0.55f, 0.08f, 0.08f, 0.35f * c.a);
                GUI.DrawTexture(new Rect(r.x - 10, r.y + 6, r.width, r.height - 12), Texture2D.whiteTexture);
                GUI.color = new Color(1f, 0.85f, 0.8f, c.a);
            }
            bool pressed = GUI.Button(new Rect(r.x + (hover ? 12 : 0), r.y, r.width, r.height), (hover ? "› " : "") + text, button);
            GUI.color = c;
            // a click that was already on its way when the page opened (e.g. right after Esc, with the cursor
            // landing on a button) must not trigger it
            if (pressed && Time.unscaledTime - pageShownAt < 0.25f)
                return false;
            if (pressed && AudioManager.Instance != null)
                AudioManager.Instance.Play2D(Sound.Golpe, 0.25f);
            return pressed;
        }

        float Slider(float x, ref float y, string name, float value, float min, float max, string shown)
        {
            GUI.Label(new Rect(x, y, 420, 50), name, label);
            float v = GUI.HorizontalSlider(new Rect(x + 430, y + 18, 260, 30), value, min, max);
            GUI.Label(new Rect(x + 710, y, 120, 50), shown, label);
            y += rowStep;
            return v;
        }

        bool Toggle(float x, ref float y, string name, bool value)
        {
            GUI.Label(new Rect(x, y, 420, 50), name, label);
            bool v = value;
            if (Button(new Rect(x + 430, y - 4, 370, 56), value ? Loc.T("common.yes") : Loc.T("common.no")))
                v = !value;
            y += rowStep;
            return v;
        }

        void BuildStyles()
        {
            if (title != null)
                return;
            title = new GUIStyle(GUI.skin.label) { font = titleFont, fontSize = 150, alignment = TextAnchor.MiddleLeft };
            titleCentered = new GUIStyle(title) { alignment = TextAnchor.MiddleCenter, fontSize = 120 };
            titleCentered.normal.textColor = new Color(0.85f, 0.82f, 0.78f);
            subtitle = new GUIStyle(GUI.skin.label) { font = bodyFont, fontSize = 36 };
            subtitleBig = new GUIStyle(subtitle) { fontSize = 60 };
            subtitleBig.normal.textColor = new Color(0.85f, 0.82f, 0.78f);
            button = new GUIStyle(GUI.skin.label) { font = bodyFont, fontSize = 38, alignment = TextAnchor.MiddleLeft };
            button.normal.textColor = new Color(0.82f, 0.8f, 0.76f);
            button.hover.textColor = new Color(1f, 0.85f, 0.8f);
            label = new GUIStyle(GUI.skin.label) { font = bodyFont, fontSize = 30, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            label.normal.textColor = new Color(0.82f, 0.8f, 0.76f);
            small = new GUIStyle(label) { fontSize = 20 };
            small.normal.textColor = new Color(0.5f, 0.5f, 0.5f);
            smallCentered = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter };
            noticeText = new GUIStyle(subtitleBig) { alignment = TextAnchor.MiddleCenter };
            noticeBody = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            credits = new GUIStyle(label) { fontSize = 28, alignment = TextAnchor.UpperLeft, richText = true };
            howTo = new GUIStyle(label) { fontSize = 26, alignment = TextAnchor.UpperLeft, richText = true };
            keyStyle = new GUIStyle(GUI.skin.label) { font = bodyFont, fontSize = 28, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            keyStyle.normal.textColor = new Color(0.95f, 0.9f, 0.82f);
            keyStyle.hover.textColor = new Color(1f, 0.85f, 0.8f);
            codeField = new GUIStyle(GUI.skin.textField) { font = bodyFont, fontSize = 44, alignment = TextAnchor.MiddleCenter };
            codeField.normal.textColor = codeField.focused.textColor = codeField.hover.textColor = new Color(0.95f, 0.9f, 0.82f);
            roomCode = new GUIStyle(subtitleBig) { fontSize = 52 };
            nameField = new GUIStyle(codeField) { fontSize = 32, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(16, 16, 6, 6) };
            roomCode.normal.textColor = new Color(0.95f, 0.85f, 0.6f);
        }
    }
}
