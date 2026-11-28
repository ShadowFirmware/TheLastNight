using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TheLastNight
{
    /// <summary>
    /// In-game UI: crosshair and prompt, messages, progress, sanity, the four inventory slots, the item inspection view (the picture of what
    /// you picked up, its story underneath; pauses the game), fade to black and ending screens.
    /// IMGUI on a 1080p virtual canvas so it scales to any resolution; menus live in MenuManager.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        /// <summary>An inspection panel or ending is open: gameplay input is ignored.</summary>
        public bool BlocksInput => reading != null || ending != null
                                   || (GameManager.Instance != null && GameManager.Instance.LocalMenu);   // co-op pause menu
        public bool EndingReadyToClose => ending != null && endingType != null && endingType.Done && Time.unscaledTime - endingType.DoneAt > 1f;
        /// <summary>The intro or an ending is still being typed out.</summary>
        public bool Typing => (reading != null && readingType != null && !readingType.Done) || (ending != null && endingType != null && !endingType.Done);
        public bool IsReading => reading != null;
        /// <summary>A panel was closed this frame: the key that closed it must not also act on the world.</summary>
        public bool JustClosed => Time.frameCount - closedFrame <= 1;
        int closedFrame = -10;
        /// <summary>Id of the ending on screen, if any.</summary>
        public string ShownEnding => ending?.id;

        string prompt, message;
        float messageUntil, endingSince, fade, readingOpened, blood;
        Typewriter readingType, endingType;
        Texture2D bloodTex;
        StoryEntry reading, ending;
        Texture2D readingImage;
        Vector2 scroll;
        Font font;
        GUIStyle title, body, centre, small, hint, endingTitle, slotLabel;
        PlayerInteractor interactor;

        void Awake()
        {
            Instance = this;
            font = Resources.Load<Font>("Fuentes/SpecialElite-Regular");
        }

        void Start()
        {
            interactor = Players.Local;
        }

        public void SetPrompt(string text) => prompt = Controls.Localize(text);
        /// <summary>What the crosshair is offering right now (empty when nothing).</summary>
        public string Prompt => prompt;

        string hintText;
        float hintSince = -100f;
        readonly System.Collections.Generic.Queue<StoryEntry> queued = new System.Collections.Generic.Queue<StoryEntry>();

        /// <summary>A first-time tip in a box on the right for a few seconds (TutorialHints).</summary>
        public void ShowHint(string text)
        {
            hintText = text;
            hintSince = Time.unscaledTime;
        }

        /// <summary>Show a page after the one that is open now (or at once if none is).</summary>
        public void QueueReading(string heading, string text)
        {
            var entry = new StoryEntry { titulo = heading, texto = text };
            if (reading == null) ShowReading(entry);
            else queued.Enqueue(entry);
        }

        /// <summary>Close the open page and anything queued after it.</summary>
        public void CloseAll()
        {
            queued.Clear();
            CloseReading();
        }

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

        /// <summary>The story told on a typewriter (the intro): letters appear one by one with their sound.</summary>
        public void ShowTyped(string heading, string text)
        {
            ShowReading(heading, text);
            readingType = new Typewriter(text, Time.unscaledTime + 0.7f);
        }

        void Open(StoryEntry entry)
        {
            reading = entry;
            readingType = null;
            readingOpened = Time.unscaledTime;
            scroll = Vector2.zero;
            if (Session.PausesWorld)   // online, reading leaves you exposed: the house keeps going
                Time.timeScale = 0f;
        }

        public void CloseReading()
        {
            closedFrame = Time.frameCount;
            reading = null;
            readingImage = null;
            if (Session.PausesWorld)
                Time.timeScale = 1f;
            if (queued.Count > 0)
                ShowReading(queued.Dequeue());
        }

        public void ShowEnding(StoryEntry entry)
        {
            ending = entry;
            endingSince = Time.unscaledTime;
            endingType = new Typewriter(entry.texto, endingSince + 1.4f);
            fade = 1f;
            blood = 0f;
            splats.Clear();
        }

        /// <summary>Black at once (the bite).</summary>
        public void Blackout() => fade = 1f;

        /// <summary>Wipe the blood off the view (co-op: waking up in a cell after the attack).</summary>
        public void ClearBlood()
        {
            blood = 0f;
            splats.Clear();
        }

        /// <summary>Blood over the view, 0..1 (the creature's claw); it only grows.</summary>
        public void Bleed(float amount) => blood = Mathf.Max(blood, Mathf.Clamp01(amount));

        /// <summary>A splash on the view (screen units of a 1080p canvas): where, how big, how it runs down.</summary>
        struct Splat { public Vector2 at; public float size, angle, born, run; public int tex; }
        readonly System.Collections.Generic.List<Splat> splats = new System.Collections.Generic.List<Splat>();
        Texture2D[] splatTex;

        /// <summary>Drops of blood hitting the view (the kill): <paramref name="count"/> splashes, sized by <paramref name="scale"/>.</summary>
        public void Splatter(int count, float scale = 1f, bool anywhere = false)
        {
            float w = Screen.width * 1080f / Mathf.Max(1, Screen.height);
            for (int i = 0; i < count && splats.Count < 90; i++)
            {
                float big = Random.value;
                var at = new Vector2(Random.Range(-0.05f, 1.05f), Random.Range(-0.05f, 0.95f));
                var off = at - new Vector2(0.5f, 0.45f);
                if (!anywhere && Mathf.Abs(off.x) < 0.24f && Mathf.Abs(off.y) < 0.3f)   // keep the middle clear: its face is there
                    at = new Vector2(0.5f, 0.45f) + off.normalized * Random.Range(0.32f, 0.6f);
                splats.Add(new Splat
                {
                    at = new Vector2(at.x * w, at.y * 1080f),
                    size = (60f + big * big * 340f) * scale,
                    angle = Random.Range(0f, 360f),
                    born = Time.unscaledTime,
                    run = Random.Range(8f, 45f),
                    tex = Random.Range(0, 3),
                });
            }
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
            var kb = Keyboard.current;
            bool press = kb != null && (Controls.Pressed(GameAction.Interactuar) || kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame);
            if (ending != null && endingType != null)
            {
                endingType.Tick(Time.unscaledTime);
                if (press && !endingType.Done && Time.unscaledTime - endingSince > 1.5f)
                    endingType.Finish(Time.unscaledTime);   // first press: the whole text
            }
            if (reading == null)
                return;
            readingType?.Tick(Time.unscaledTime);
            // a fresh press is needed so the E that opened the panel doesn't close it
            if (press && Time.unscaledTime - readingOpened > 0.25f)
            {
                if (readingType != null && !readingType.Done)
                    readingType.Finish(Time.unscaledTime);   // first press shows it all, the second closes
                else
                    CloseReading();
            }
        }

        // ------------------------------------------------------------------ drawing
        void OnGUI()
        {
            BuildStyles();
            float scale = Screen.height / 1080f;
            float w = Screen.width / scale, h = 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            bool inMenu = GameManager.Instance != null && GameManager.Instance.Phase == GamePhase.Menu;
            bool dying = GameManager.Instance != null && GameManager.Instance.Phase == GamePhase.Capture;
            bool menuPage = MenuManager.Instance != null && MenuManager.Instance.IsOpen;   // pause, options...: they cover the HUD
            if (ending == null && !inMenu && !dying && !menuPage)
                DrawHud(w, h);
            if (blood > 0.001f && ending == null)
                DrawBlood(w, h);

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
            bool photoOut = PhotoController.Instance != null && PhotoController.Instance.IsOut;
            if (!hidden && !photoOut && reading == null)
            {
                // the dot grows and brightens over anything that can be used
                bool target = !string.IsNullOrEmpty(prompt);
                float s = target ? 12f : 6f;
                GUI.color = target ? new Color(1f, 0.92f, 0.75f, 0.95f) : new Color(1, 1, 1, 0.7f);
                GUI.DrawTexture(new Rect(w / 2 - s / 2, h / 2 - s / 2, s, s), Texture2D.whiteTexture);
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
                string keys = state.Keys.Count > 0 ? "\n" + Loc.T("hud.keys") + "\n" + string.Join("\n", state.Keys.Select(k => "  • " + KeyNames.Get(k))) : "";
                string goal = Guide.Objective();
                Shadowed(new Rect(30, 24, 760, 420),
                    (Edition.IsDemo && DemoMode.Instance != null   // the demo counts only what its two floors hold
                        ? Loc.F("hud.progress", DemoMode.Instance.FoundOf("objeto"), DemoMode.Instance.TotalOf("objeto"), DemoMode.Instance.FoundOf("documento"), DemoMode.Instance.TotalOf("documento"))
                        : Loc.F("hud.progress", state.Objects.Count, GameState.MainObjects, state.Documents.Count, state.TotalDocuments))
                    + (string.IsNullOrEmpty(goal) ? "" : "\n<color=#d8c79b>" + Loc.F("hud.objective", goal) + "</color>") + keys, small);
            }
            DrawHint(w);
            DrawInventory(w, h);
            DrawNames(w, h);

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
                string candle = sanity.CandleActive ? "   ·   " + Loc.F("hud.candle", Mathf.CeilToInt(sanity.CandleLeft)) : "";
                Shadowed(new Rect(30, h - 96, 900, 36), Loc.F("hud.sanity", sanity.StageName) + candle, small);
            }
        }

        /// <summary>
        /// Co-op: the name of each other player over their head, when they are in sight (within 25 m, nothing in
        /// between, not hidden): you know who is who without seeing anyone through the walls.
        /// </summary>
        void DrawNames(float w, float h)
        {
            if (!Session.IsOnline || NetAvatar.All.Count < 1)
                return;
            var cam = Players.LocalView;
            if (cam == null)
                return;
            nameStyle ??= new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, wordWrap = false, fontSize = 22 };
            float scale = Screen.height / 1080f;
            foreach (var a in NetAvatar.All)
            {
                if (a == null || a.IsOwner || !a.ShowsBody)
                    continue;
                Vector3 head = a.NameAnchor;
                Vector3 to = head - cam.transform.position;
                float d = to.magnitude;
                if (d > 25f || Vector3.Dot(cam.transform.forward, to) <= 0f)
                    continue;
                if (Physics.Raycast(cam.transform.position, to / d, d - 0.3f, ~0, QueryTriggerInteraction.Ignore))
                    continue;   // a wall in between
                Vector3 sp = cam.WorldToScreenPoint(head);
                var r = new Rect(sp.x / scale - 200f, (Screen.height - sp.y) / scale - 18f, 400f, 36f);
                var old = GUI.color;
                bool talking = VoiceChat.Instance != null && VoiceChat.Instance.IsSpeaking(a.OwnerClientId);
                GUI.color = talking ? new Color(0.55f, 1f, 0.6f, 0.95f) : new Color(1f, 1f, 1f, Mathf.Clamp01((25f - d) / 6f) * 0.9f);
                string text = talking ? a.DisplayName + "  )))" : a.DisplayName;
                Shadowed(r, text, nameStyle);
                GUI.color = old;
            }
            // everyone talking, wherever they are (you too), bottom right
            var voice = VoiceChat.Instance;
            if (voice == null || voice.Status != VoiceChat.State.On)
                return;
            float y = h - 150f;
            foreach (var a in NetAvatar.All)
            {
                if (a == null || !voice.IsSpeaking(a.OwnerClientId))
                    continue;
                var old = GUI.color;
                GUI.color = new Color(0.55f, 1f, 0.6f, 0.95f);
                Shadowed(new Rect(w - 430f, y, 400f, 32f), (a.IsOwner ? Loc.T("net.you") : a.DisplayName) + "  )))", talkStyle);
                GUI.color = old;
                y -= 32f;
            }
        }

        GUIStyle talkStyle => talkStyleCache ??= new GUIStyle(small) { alignment = TextAnchor.MiddleRight, wordWrap = false, fontSize = 22 };
        GUIStyle talkStyleCache;

        GUIStyle nameStyle;

        /// <summary>The current tip, in a box on the right; it fades in and out over a few seconds.</summary>
        void DrawHint(float w)
        {
            float age = Time.unscaledTime - hintSince;
            if (string.IsNullOrEmpty(hintText) || age > 9f)
                return;
            float a = Mathf.Clamp01(age / 0.4f) * Mathf.Clamp01((9f - age) / 0.8f);
            float bw = 520f, x = w - bw - 30f, y = 340f;   // below the centre messages
            float th = small.CalcHeight(new GUIContent(hintText), bw - 40f);
            GUI.color = new Color(0.03f, 0.03f, 0.04f, 0.8f * a);
            GUI.DrawTexture(new Rect(x, y, bw, th + 64f), Texture2D.whiteTexture);
            GUI.color = new Color(0.85f, 0.7f, 0.35f, a);
            GUI.DrawTexture(new Rect(x, y, 5f, th + 64f), Texture2D.whiteTexture);
            GUI.Label(new Rect(x + 20f, y + 10f, bw - 40f, 30f), Loc.T("hud.tip"), small);
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.Label(new Rect(x + 20f, y + 44f, bw - 40f, th), hintText, small);
            GUI.color = Color.white;
        }

        /// <summary>The four pockets, bottom centre: number, item, the selected one framed; "[E] usar" under it.</summary>
        void DrawInventory(float w, float h)
        {
            var inv = Inventory.Instance;
            if (inv == null)
                return;
            const float size = 104f, gap = 12f;
            float total = Inventory.Size * size + (Inventory.Size - 1) * gap;
            float x0 = (w - total) / 2, y = h - size - 64f;
            for (int i = 0; i < Inventory.Size; i++)
            {
                var r = new Rect(x0 + i * (size + gap), y, size, size);
                bool selected = inv.Selected == i;
                var item = inv[i];
                if (selected)   // frame
                {
                    GUI.color = new Color(1f, 0.85f, 0.55f, 0.9f);
                    GUI.DrawTexture(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), Texture2D.whiteTexture);
                }
                GUI.color = selected ? new Color(0.16f, 0.12f, 0.09f, 0.92f) : new Color(0.04f, 0.04f, 0.05f, 0.6f);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = new Color(1, 1, 1, selected ? 0.9f : 0.45f);
                GUI.Label(new Rect(r.x + 8, r.y + 4, size - 16, 28), Controls.KeyName(GameAction.Espacio1 + i), small);
                if (item != null)
                {
                    GUI.color = new Color(1, 1, 1, selected ? 1f : 0.75f);
                    var icon = ItemIcon(item.Value);
                    if (icon != null)
                        GUI.DrawTexture(new Rect(r.x + 8, r.y + 6, size - 16, size - 30), icon, ScaleMode.ScaleToFit);
                    GUI.Label(new Rect(r.x, r.y + size - 28, size, 26), Inventory.ShortName(item.Value), slotLabel);
                }
            }
            GUI.color = Color.white;

            var held = inv.SelectedItem;
            bool photoOut = PhotoController.Instance != null && PhotoController.Instance.IsOut;
            string hintText = photoOut ? Loc.T("hud.photo")
                : held != null ? Loc.F("hud.use", Controls.KeyName(GameAction.UsarObjeto), Inventory.NameOf(held.Value))
                : null;
            if (hintText != null)
                Shadowed(new Rect(0, y + size + 10, w, 34), hintText, hint);
        }

        Texture2D[] icons;

        Texture2D ItemIcon(ResourceType type)
        {
            icons ??= new[]
            {
                Resources.Load<Texture2D>("Iconos/medicamento"),
                Resources.Load<Texture2D>("Iconos/foto"),
                Resources.Load<Texture2D>("Iconos/vela"),
            };
            return icons[(int)type];
        }

        void DrawBlood(float w, float h)
        {
            if (bloodTex == null)
                bloodTex = MakeBlood();
            // the view goes red at the edges, splatter and drips over it; it throbs a little
            float beat = 0.9f + 0.1f * Mathf.Sin(Time.unscaledTime * 9f);
            GUI.color = new Color(0.4f, 0f, 0f, 0.24f * blood * beat);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(blood * 1.3f));
            GUI.DrawTexture(new Rect(0, 0, w, h), bloodTex, ScaleMode.StretchToFill);

            // fresh splashes: they hit, then run slowly down the view, thinning
            if (splatTex == null)
                splatTex = new[] { MakeSplat(11), MakeSplat(23), MakeSplat(47) };
            var m = GUI.matrix;
            foreach (var sp in splats)
            {
                float age = Time.unscaledTime - sp.born;
                float hit = Mathf.Clamp01(age / 0.06f);                    // it lands in an instant
                var c = new Vector2(sp.at.x, sp.at.y + sp.run * Mathf.Sqrt(age));
                float sz = sp.size * (0.6f + 0.4f * hit);
                var r = new Rect(c.x - sz / 2f, c.y - sz / 2f, sz, sz * 1.15f);
                GUI.matrix = m;
                GUIUtility.RotateAroundPivot(sp.angle, c);
                GUI.color = new Color(1f, 1f, 1f, hit * Mathf.Clamp01(1.1f - age * 0.05f));
                GUI.DrawTexture(r, splatTex[sp.tex], ScaleMode.StretchToFill);
            }
            GUI.matrix = m;
            GUI.color = Color.white;
        }

        /// <summary>One splash: a thick centre, a ragged rim, flung droplets and runs going down.</summary>
        static Texture2D MakeSplat(int seed)
        {
            const int N = 128;
            var rng = new System.Random(seed);
            var a = new float[N * N];
            void Blob(float cx, float cy, float r, float gain)
            {
                for (int y = Mathf.Max(0, (int)(cy - r * 2)); y < Mathf.Min(N, (int)(cy + r * 2) + 1); y++)
                    for (int x = Mathf.Max(0, (int)(cx - r * 2)); x < Mathf.Min(N, (int)(cx + r * 2) + 1); x++)
                    {
                        float d = ((x - cx) * (x - cx) + (y - cy) * (y - cy)) / (r * r);
                        a[y * N + x] += Mathf.Exp(-d * 2.5f) * gain;
                    }
            }
            Blob(64, 70, 22, 2.2f);
            for (int i = 0; i < 9; i++)   // lumps around the rim
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f, d = 14f + (float)rng.NextDouble() * 12f;
                Blob(64 + Mathf.Cos(ang) * d, 70 + Mathf.Sin(ang) * d, 6f + (float)rng.NextDouble() * 9f, 1.6f);
            }
            for (int i = 0; i < 26; i++)   // flung droplets
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f, d = 30f + (float)rng.NextDouble() * 30f;
                Blob(64 + Mathf.Cos(ang) * d, 70 + Mathf.Sin(ang) * d, 1.2f + (float)rng.NextDouble() * 3f, 1.8f);
            }
            for (int k = 0; k < 3; k++)    // runs down (texture row 0 is the bottom)
            {
                int x0 = 50 + rng.Next(28), len = 25 + rng.Next(40);
                for (int i = 0; i < len; i++)
                    Blob(x0 + Mathf.Sin(i * 0.2f) * 0.8f, 60 - i, 2.6f * (1f - 0.5f * i / len), 1.4f);
                Blob(x0, 60 - len, 3.6f, 1.6f);
            }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int i = 0; i < px.Length; i++)
            {
                float al = Mathf.Clamp01((a[i] - 0.35f) * 2.2f);
                float thick = Mathf.Clamp01(a[i] - 1f);
                byte r = (byte)(115 - 55 * thick);
                px[i] = new Color32(r, 0, (byte)(r * 0.05f), (byte)(al * 240));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Blood splatter made in code: blobs crowding the edges and drips running down from the top.</summary>
        static Texture2D MakeBlood()
        {
            const int W = 320, H = 180;
            var rng = new System.Random(66);
            var a = new float[W * H];
            for (int b = 0; b < 70; b++)
            {
                // mostly near the borders
                float u = (float)rng.NextDouble(), v = (float)rng.NextDouble();
                if (rng.NextDouble() < 0.75) { if (rng.NextDouble() < 0.5) u = u < 0.5f ? u * 0.25f : 1f - (1f - u) * 0.25f; else v = v < 0.5f ? v * 0.3f : 1f - (1f - v) * 0.3f; }
                float cx = u * W, cy = v * H, r = 4f + (float)rng.NextDouble() * 22f;
                for (int y = Mathf.Max(0, (int)(cy - r * 2)); y < Mathf.Min(H, (int)(cy + r * 2)); y++)
                    for (int x = Mathf.Max(0, (int)(cx - r * 2)); x < Mathf.Min(W, (int)(cx + r * 2)); x++)
                    {
                        float d = ((x - cx) * (x - cx) + (y - cy) * (y - cy)) / (r * r);
                        a[y * W + x] += Mathf.Exp(-d * 2.2f) * 1.6f;
                    }
            }
            for (int k = 0; k < 11; k++)   // drips from the top edge (texture row H-1 is the top)
            {
                int x0 = rng.Next(W), len = 20 + rng.Next(110);
                float wid = 1.8f + (float)rng.NextDouble() * 2.8f;
                for (int i = 0; i < len; i++)
                {
                    int y = H - 1 - i;
                    float wi = wid * (1f - 0.7f * i / len) + (i > len - 4 ? 1.2f : 0f);   // thins out, a drop at the end
                    for (int x = (int)(x0 - wi - 1); x <= x0 + wi + 1; x++)
                        if (x >= 0 && x < W && y >= 0)
                            a[y * W + x] += Mathf.Clamp01(wi + 0.5f - Mathf.Abs(x - x0)) * (0.95f - 0.35f * i / len);
                }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[W * H];
            for (int i = 0; i < px.Length; i++)
            {
                float al = Mathf.Clamp01(a[i]);
                byte shade = (byte)(70 + 60 * (1f - al));   // thicker = darker
                px[i] = new Color32(shade, 0, 0, (byte)(al * 235));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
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
            GUI.Label(new Rect(0, 0, pw - 24, textHeight), readingType != null ? readingType.Visible : reading.texto, body);
            GUI.EndScrollView();
            GUI.Label(new Rect(0, h - 70, w, 40), $"[{Controls.KeyName(GameAction.Interactuar)}]  {(readingType != null && !readingType.Done ? Loc.T("read.showAll") : Loc.T("read.continue"))}", hint);
            GUI.color = Color.white;
        }

        void DrawEnding(float w, float h)
        {
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            float t = Time.unscaledTime - endingSince;
            GUI.color = new Color(0.75f, 0.12f, 0.12f, Mathf.Clamp01(t / 1.5f));
            GUI.Label(new Rect(0, h * 0.12f, w, 160), ending.titulo, endingTitle);
            GUI.color = Color.white;
            float pw = Mathf.Min(1000f, w - 120f);
            GUI.Label(new Rect((w - pw) / 2, h * 0.3f, pw, h * 0.55f), endingType != null ? endingType.Visible : ending.texto, body);
            if (EndingReadyToClose)
            {
                GUI.color = new Color(1, 1, 1, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2f));
                bool room = CoopNetwork.Instance != null && CoopNetwork.Instance.InRun;
                GUI.Label(new Rect(0, h - 90, w, 40), Loc.T(room ? "end.room" : "end.menu"), hint);
                if (room)
                    GUI.Label(new Rect(0, h - 140, w, 40), Loc.T("end.leave"), hint);
                if (Edition.IsDemo && !string.IsNullOrEmpty(Edition.StoreUrl))
                    GUI.Label(new Rect(0, h - 140, w, 40), Loc.T("end.store"), hint);
            }
            GUI.color = Color.white;
        }

        /// <summary>
        /// Text typed out like on an old typewriter: about 30 letters a second, longer pauses after commas, full
        /// stops and line breaks, a key sound per letter and the carriage bell at each new line, a blinking "_".
        /// </summary>
        sealed class Typewriter
        {
            readonly string text;
            readonly float[] at;
            float start;
            int shown;
            bool silent;

            public bool Done => shown >= text.Length;
            public float DoneAt { get; private set; }
            public string Visible => Done ? text : text.Substring(0, shown) + (Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.45f ? "_" : " ");

            public Typewriter(string text, float start)
            {
                this.text = text ?? "";
                this.start = start;
                at = new float[this.text.Length];
                float t = 0f;
                for (int i = 0; i < at.Length; i++)
                {
                    at[i] = t;
                    char c = this.text[i];
                    t += 1f / 30f + (c == ',' || c == ';' ? 0.15f : c == '.' || c == '?' || c == '!' || c == ':' ? 0.35f : c == '\n' ? 0.25f : 0f);
                }
            }

            public void Finish(float now)
            {
                silent = true;
                start = now - 1e5f;
                Tick(now);
            }

            public void Tick(float now)
            {
                if (Done)
                    return;
                int n = shown;
                while (n < text.Length && at[n] <= now - start)
                    n++;
                var audio = AudioManager.Instance;
                if (!silent && audio != null && n > shown)
                {
                    char c = text[n - 1];
                    if (c == '\n')
                    {
                        if (n < 2 || text[n - 2] != '\n')
                            audio.PlayVaried(Sound.Retorno, 0.35f, 0.02f);
                    }
                    else if (!char.IsWhiteSpace(c))
                        audio.PlayVaried(Sound.Tecla, 0.3f, 0.15f);
                }
                shown = n;
                if (Done)
                    DoneAt = now;
            }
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
            small = new GUIStyle(GUI.skin.label) { font = font, fontSize = 24, richText = true, wordWrap = true };
            hint = new GUIStyle(GUI.skin.label) { font = font, fontSize = 24, alignment = TextAnchor.MiddleCenter };
            hint.normal.textColor = new Color(0.65f, 0.65f, 0.65f);
            slotLabel = new GUIStyle(GUI.skin.label) { font = font, fontSize = 17, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            slotLabel.normal.textColor = new Color(0.9f, 0.85f, 0.75f);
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
