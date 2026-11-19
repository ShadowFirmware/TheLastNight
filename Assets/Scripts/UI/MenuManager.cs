using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Title, pause, options, credits and new-game confirmation screens. Drawn with IMGUI on a 1080p virtual
    /// canvas (scaled to any resolution) with the game's fonts. The title screen sits over the menu camera.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class MenuManager : MonoBehaviour
    {
        enum Page { None, Main, ConfirmNew, Options, Credits, Pause }

        public static MenuManager Instance { get; private set; }

        Page page = Page.Main, optionsReturn;
        float pageShownAt, creditsScroll;
        Font bodyFont, titleFont;
        GUIStyle title, titleCentered, subtitle, subtitleBig, button, label, small, smallCentered, credits;
        string creditsText;

        void Awake()
        {
            Instance = this;
            bodyFont = Resources.Load<Font>("Fuentes/SpecialElite-Regular");
            titleFont = Resources.Load<Font>("Fuentes/Creepster-Regular");
            var c = Resources.Load<TextAsset>("Creditos");
            creditsText = c != null ? c.text : "THE LAST NIGHT";
        }

        public bool IsOpen => page != Page.None;

        /// <summary>Esc: leave a sub-page, or resume from pause.</summary>
        public void Back()
        {
            switch (page)
            {
                case Page.Options:
                case Page.Credits:
                    Show(optionsReturn);
                    break;
                case Page.ConfirmNew:
                    Show(Page.Main);
                    break;
                case Page.Pause:
                    Resume();
                    break;
            }
        }

        void Show(Page p)
        {
            page = p;
            pageShownAt = Time.unscaledTime;
            creditsScroll = 0f;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null)
                return;
            if (gm.Phase == GamePhase.Paused && page == Page.None)
                Show(Page.Pause);
            else if (gm.Phase != GamePhase.Paused && gm.Phase != GamePhase.Menu && page != Page.None)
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

            if (page == Page.Main || page == Page.ConfirmNew || (optionsReturn == Page.Main && (page == Page.Options || page == Page.Credits)))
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
                case Page.Credits: CreditsPage(vw); break;
            }
            GUI.color = Color.white;
            GUI.matrix = old;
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
            GUI.Label(new Rect(118, 340, 900, 50), "La mansión Albarrán", subtitle);
            GUI.color = c;

            float y = 470;
            if (SaveManager.HasSave && Button(new Rect(120, y, 520, 64), "Continuar"))
                GameManager.Instance.StartGame(true);
            if (SaveManager.HasSave) y += 76;
            if (Button(new Rect(120, y, 520, 64), "Nueva partida"))
            {
                if (SaveManager.HasSave) Show(Page.ConfirmNew);
                else GameManager.Instance.StartGame(false);
            }
            y += 76;
            if (Button(new Rect(120, y, 520, 64), "Opciones")) { optionsReturn = Page.Main; Show(Page.Options); }
            y += 76;
            if (Button(new Rect(120, y, 520, 64), "Créditos")) { optionsReturn = Page.Main; Show(Page.Credits); }
            y += 76;
            if (Button(new Rect(120, y, 520, 64), "Salir")) GameManager.Instance.QuitGame();
            GUI.Label(new Rect(120, 1020, 600, 40), "v" + Application.version + "   ·   Usa audífonos.", small);
        }

        void ConfirmPage(float vw)
        {
            GUI.Label(new Rect(120, 330, 1100, 120), "¿Empezar de nuevo?\nSe perderá la partida guardada.", label);
            if (Button(new Rect(120, 500, 520, 64), "Sí, empezar de nuevo"))
                GameManager.Instance.StartGame(false);
            if (Button(new Rect(120, 576, 520, 64), "Cancelar"))
                Show(Page.Main);
        }

        void PausePage(float vw)
        {
            float x = vw / 2 - 260;
            GUI.Label(new Rect(0, 230, vw, 160), "PAUSA", titleCentered);
            if (Button(new Rect(x, 420, 520, 64), "Reanudar")) Resume();
            if (Button(new Rect(x, 496, 520, 64), "Opciones")) { optionsReturn = Page.Pause; Show(Page.Options); }
            if (Button(new Rect(x, 572, 520, 64), "Volver al menú")) GameManager.Instance.QuitToMenu();
            if (Button(new Rect(x, 648, 520, 64), "Salir del juego")) GameManager.Instance.QuitGame();
            GUI.Label(new Rect(0, 760, vw, 40), "Tu progreso se guarda en cada llave, recuerdo y documento.", smallCentered);
        }

        void OptionsPage(float vw)
        {
            float x = optionsReturn == Page.Main ? 120 : vw / 2 - 400;
            GUI.Label(new Rect(x, 180, 900, 90), "Opciones", subtitleBig);
            float y = 310;
            Settings.Sensitivity = Slider(x, ref y, "Sensibilidad del mouse", Settings.Sensitivity, 0.03f, 0.4f, $"{Settings.Sensitivity / 0.12f:0.0}x");
            Settings.Volume = Slider(x, ref y, "Volumen", Settings.Volume, 0f, 1f, $"{Settings.Volume * 100f:0}%");
            Settings.Brightness = Slider(x, ref y, "Brillo", Settings.Brightness, -1f, 1f, Settings.Brightness >= 0 ? $"+{Settings.Brightness:0.0}" : $"{Settings.Brightness:0.0}");
            bool inv = Toggle(x, ref y, "Invertir eje Y", Settings.InvertY);
            if (inv != Settings.InvertY) Settings.InvertY = inv;
            bool full = Toggle(x, ref y, "Pantalla completa", Settings.Fullscreen);
            if (full != Settings.Fullscreen) Settings.Fullscreen = full;
            string q = QualitySettings.names[Settings.Quality];
            GUI.Label(new Rect(x, y, 420, 50), "Calidad gráfica", label);
            if (Button(new Rect(x + 430, y - 4, 370, 56), q))
                Settings.Quality = (Settings.Quality + 1) % QualitySettings.names.Length;
            y += 90;
            if (Button(new Rect(x, y, 520, 64), "Volver")) Show(optionsReturn);
        }

        void CreditsPage(float vw)
        {
            float x = optionsReturn == Page.Main ? 120 : vw / 2 - 450;
            creditsScroll += Time.unscaledDeltaTime * 28f;
            float h = credits.CalcHeight(new GUIContent(creditsText), 900);
            float y = 1000 - creditsScroll;
            if (y + h < 120) creditsScroll = 0f;
            GUI.BeginGroup(new Rect(x, 120, 900, 820));
            GUI.Label(new Rect(0, y - 120, 900, h), creditsText, credits);
            GUI.EndGroup();
            if (Button(new Rect(x, 970, 520, 64), "Volver")) Show(optionsReturn);
        }

        // ------------------------------------------------------------------ widgets
        bool Button(Rect r, string text)
        {
            bool hover = r.Contains(Event.current.mousePosition);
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
            y += 70;
            return v;
        }

        bool Toggle(float x, ref float y, string name, bool value)
        {
            GUI.Label(new Rect(x, y, 420, 50), name, label);
            bool v = value;
            if (Button(new Rect(x + 430, y - 4, 370, 56), value ? "Sí" : "No"))
                v = !value;
            y += 70;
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
            credits = new GUIStyle(label) { fontSize = 28, alignment = TextAnchor.UpperLeft, richText = true };
        }
    }
}
