using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TheLastNight
{
    /// <summary>
    /// In-game UI: crosshair and prompt, messages, progress, sanity, the item inspection view (the picture of what
    /// you picked up, its story underneath; pauses the game), fade to black and ending screens.
    /// IMGUI on a 1080p virtual canvas so it scales to any resolution; menus live in MenuManager.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        /// <summary>An inspection panel or ending is open: gameplay input is ignored.</summary>
        public bool BlocksInput => reading != null || ending != null;
        public bool EndingReadyToClose => ending != null && Time.unscaledTime - endingSince > 4f;
        public bool IsReading => reading != null;
        /// <summary>Id of the ending on screen, if any.</summary>
        public string ShownEnding => ending?.id;

        string prompt, message;
        float messageUntil, endingSince, fade, readingOpened;
        StoryEntry reading, ending;
        Texture2D readingImage;
        Vector2 scroll;
        Font font;
        GUIStyle title, body, centre, small, hint, endingTitle;
        PlayerInteractor interactor;

        void Awake()
        {
            Instance = this;
            font = Resources.Load<Font>("Fuentes/SpecialElite-Regular");
        }

        void Start()
        {
            interactor = FindAnyObjectByType<PlayerInteractor>();
        }

        public void SetPrompt(string text) => prompt = text;

        public void Message(string text, float seconds = 3.5f)
        {
            message = text;
            messageUntil = Time.unscaledTime + seconds;
        }

        /// <summary>Inspect a story item: its picture (Resources/Imagenes/&lt;id&gt;) above its text.</summary>
        public void ShowReading(StoryEntry entry)
        {
            Open(entry);
            readingImage = string.IsNullOrEmpty(entry.id) ? null : Resources.Load<Texture2D>("Imagenes/" + entry.id);
        }

        public void ShowReading(string heading, string text) => ShowReading(new StoryEntry { titulo = heading, texto = text });

        void Open(StoryEntry entry)
        {
            reading = entry;
            readingOpened = Time.unscaledTime;
            scroll = Vector2.zero;
            Time.timeScale = 0f;
        }

        public void CloseReading()
        {
            reading = null;
            readingImage = null;
            Time.timeScale = 1f;
        }

        public void ShowEnding(StoryEntry entry)
        {
            ending = entry;
            endingSince = Time.unscaledTime;
            fade = 1f;
        }

        public IEnumerator Fade(float to, float seconds)
        {
            float from = fade;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                fade = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            fade = to;
        }

        void Update()
        {
            if (reading == null)
                return;
            var kb = Keyboard.current;
            // a fresh press is needed so the E that opened the panel doesn't close it
            if (kb != null && (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
                && Time.unscaledTime - readingOpened > 0.25f)
                CloseReading();
        }

        // ------------------------------------------------------------------ drawing
        void OnGUI()
        {
            BuildStyles();
            float scale = Screen.height / 1080f;
            float w = Screen.width / scale, h = 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            bool inMenu = GameManager.Instance != null && GameManager.Instance.Phase == GamePhase.Menu;
            if (ending == null && !inMenu)
                DrawHud(w, h);

            if (fade > 0.001f)
            {
                GUI.color = new Color(0, 0, 0, fade);
                GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            if (reading != null)
                DrawInspection(w, h);
            if (ending != null)
                DrawEnding(w, h);
            GUI.matrix = Matrix4x4.identity;
        }

        void DrawHud(float w, float h)
        {
            bool hidden = interactor != null && interactor.Controller.IsHidden;
            if (!hidden && reading == null)
            {
                GUI.color = new Color(1, 1, 1, 0.7f);
                GUI.DrawTexture(new Rect(w / 2 - 3, h / 2 - 3, 6, 6), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            if (!string.IsNullOrEmpty(prompt) && reading == null)
                Shadowed(new Rect(w * 0.2f, h * 0.6f, w * 0.6f, 60), prompt, centre);
            if (!string.IsNullOrEmpty(message) && Time.unscaledTime < messageUntil)
            {
                float a = Mathf.Clamp01((messageUntil - Time.unscaledTime) / 0.6f);
                GUI.color = new Color(1, 1, 1, a);
                Shadowed(new Rect(w * 0.15f, h * 0.18f, w * 0.7f, 110), message, centre);
                GUI.color = Color.white;
            }

            var state = GameState.Instance;
            if (state != null)
            {
                string keys = state.Keys.Count > 0 ? "\nLlaves:\n" + string.Join("\n", state.Keys.Select(k => "  • " + KeyNames.Get(k))) : "";
                var photos = PhotoController.Instance;
                string photoLine = photos != null && photos.Charges > 0 ? $"\nFotos de Lucía: {photos.Charges}  [Q]" : "";
                Shadowed(new Rect(30, 24, 640, 360),
                    $"Recuerdos {state.Objects.Count}/{GameState.MainObjects}     Documentos {state.Documents.Count}/{state.TotalDocuments}{photoLine}{keys}", small);
            }

            var sanity = SanitySystem.Instance;
            if (sanity != null)
            {
                float v = sanity.Value / 100f;
                var bar = new Rect(30, h - 56, 300, 12);
                GUI.color = new Color(0, 0, 0, 0.6f);
                GUI.DrawTexture(bar, Texture2D.whiteTexture);
                GUI.color = Color.Lerp(new Color(0.6f, 0.1f, 0.15f), new Color(0.75f, 0.8f, 0.85f), v);
                GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * v, bar.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                Shadowed(new Rect(30, h - 96, 500, 36), "Cordura · " + sanity.StageName, small);
            }
        }

        void DrawInspection(float w, float h)
        {
            GUI.color = new Color(0, 0, 0, 0.9f);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float t = Mathf.Clamp01((Time.unscaledTime - readingOpened) / 0.55f);
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            float pw = Mathf.Min(1100f, w - 120f);
            float textTop = h * 0.14f;

            if (readingImage != null)
            {
                // the object comes up into view, turning slightly, then settles
                float maxH = h * 0.5f, maxW = pw;
                float aspect = readingImage.width / (float)readingImage.height;
                float ih = Mathf.Min(maxH, maxW / aspect), iw = ih * aspect;
                float s = Mathf.Lerp(0.82f, 1f, ease);
                var r = new Rect((w - iw * s) / 2, h * 0.05f + (1 - ease) * 60f + (ih - ih * s) / 2, iw * s, ih * s);
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(Mathf.Lerp(-6f, -1.2f, ease) + Mathf.Sin(Time.unscaledTime * 0.8f) * 0.4f,
                    Vector2.Scale(r.center, new Vector2(Screen.height / 1080f, Screen.height / 1080f)));
                GUI.color = new Color(0, 0, 0, 0.6f * ease);
                GUI.DrawTexture(new Rect(r.x + 14, r.y + 16, r.width, r.height), Texture2D.whiteTexture);
                GUI.color = new Color(1, 1, 1, ease);
                GUI.DrawTexture(r, readingImage, ScaleMode.ScaleToFit);
                GUI.matrix = m;
                GUI.color = Color.white;
                textTop = h * 0.05f + ih + 30f;
            }

            float textAlpha = Mathf.Clamp01((Time.unscaledTime - readingOpened - 0.25f) / 0.4f);
            GUI.color = new Color(1, 1, 1, textAlpha);
            GUI.Label(new Rect((w - pw) / 2, textTop, pw, 70), reading.titulo, title);
            var textRect = new Rect((w - pw) / 2, textTop + 76, pw, h * 0.9f - textTop - 76);
            float textHeight = body.CalcHeight(new GUIContent(reading.texto), pw - 24);
            scroll = GUI.BeginScrollView(textRect, scroll, new Rect(0, 0, pw - 24, textHeight));
            GUI.Label(new Rect(0, 0, pw - 24, textHeight), reading.texto, body);
            GUI.EndScrollView();
            GUI.Label(new Rect(0, h - 70, w, 40), "[E]  continuar", hint);
            GUI.color = Color.white;
        }

        void DrawEnding(float w, float h)
        {
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            float t = Time.unscaledTime - endingSince;
            GUI.color = new Color(0.75f, 0.12f, 0.12f, Mathf.Clamp01(t / 1.5f));
            GUI.Label(new Rect(0, h * 0.12f, w, 160), ending.titulo, endingTitle);
            GUI.color = new Color(1, 1, 1, Mathf.Clamp01((t - 1.2f) / 2f));
            float pw = Mathf.Min(1000f, w - 120f);
            GUI.Label(new Rect((w - pw) / 2, h * 0.3f, pw, h * 0.55f), ending.texto, body);
            if (EndingReadyToClose)
            {
                GUI.color = new Color(1, 1, 1, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2f));
                GUI.Label(new Rect(0, h - 90, w, 40), "[Enter]  volver al menú", hint);
            }
            GUI.color = Color.white;
        }

        void BuildStyles()
        {
            if (title != null)
                return;
            title = new GUIStyle(GUI.skin.label) { font = font, fontSize = 46, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = new Color(0.9f, 0.86f, 0.8f);
            body = new GUIStyle(GUI.skin.label) { font = font, fontSize = 28, wordWrap = true, richText = true };
            body.normal.textColor = new Color(0.86f, 0.83f, 0.78f);
            centre = new GUIStyle(GUI.skin.label) { font = font, fontSize = 30, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            small = new GUIStyle(GUI.skin.label) { font = font, fontSize = 24 };
            hint = new GUIStyle(GUI.skin.label) { font = font, fontSize = 24, alignment = TextAnchor.MiddleCenter };
            hint.normal.textColor = new Color(0.65f, 0.65f, 0.65f);
            endingTitle = new GUIStyle(GUI.skin.label) { font = Resources.Load<Font>("Fuentes/Creepster-Regular"), fontSize = 130, alignment = TextAnchor.MiddleCenter };
        }

        static void Shadowed(Rect r, string text, GUIStyle style)
        {
            var old = GUI.color;
            GUI.color = new Color(0, 0, 0, old.a);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
            GUI.color = old;
            GUI.Label(r, text, style);
        }
    }
}
