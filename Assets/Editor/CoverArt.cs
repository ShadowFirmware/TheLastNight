using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TheLastNight.EditorTools
{
    /// <summary>
    /// Game icon and store cover from the mansion at night (never the creature: no spoilers), rendered with the
    /// title screen's camera (fog, post-processing) and no UI.
    ///   Candidates: -executeMethod TheLastNight.EditorTools.CoverArt.Candidates -shotDir dir   (one PNG per view)
    ///   Final:      -executeMethod TheLastNight.EditorTools.CoverArt.Save -view N
    ///               → Assets/Art/Icono.png (1024², used by BuildTools) and Assets/Art/Portada.png (1260x1000,
    ///                 itch.io's cover ratio 630x500 at 2x)
    /// </summary>
    public static class CoverArt
    {
        const string Scene = "Assets/Scenes/Mansion.unity";

        /// <summary>(eye, look-at, field of view) in Unity coordinates: the front of the house faces -Z.</summary>
        static readonly (Vector3 eye, Vector3 at, float fov)[] Views =
        {
            (new Vector3(34f, 2.2f, -26f), new Vector3(18f, 6f, 2f), 50f),     // 0 three-quarters, from the lawn
            (new Vector3(20f, 1.6f, -30f), new Vector3(20f, 7f, 0f), 50f),     // 1 straight on, low
            (new Vector3(20f, 1.8f, -45f), new Vector3(20f, 6f, 0f), 40f),     // 2 from the gate, in the fog
            (new Vector3(50f, 12f, -35f), new Vector3(20f, 5f, 8f), 45f),      // 3 high, oblique
            (new Vector3(6f, 1.5f, -22f), new Vector3(22f, 7f, 2f), 55f),      // 4 from the left, looking up
            (new Vector3(20f, 3.6f, -38f), new Vector3(20f, 2.6f, 0f), 22f),    // 5 the icon: the gate and the lit door, close
        };

        /// <summary>The icon is tiny on a desktop: it gets its own, tighter framing (view 5).</summary>
        const int IconView = 5;

        /// <summary>
        /// Store screenshots (1920x1080, no UI, no creature): the player's eyes with their flashlight, in the house,
        /// plus the mansion from the garden. -shotDir (default Promo/Capturas).
        /// A shot either looks from eye to a point, or (item != null) stands in front of that object and looks at it.
        /// </summary>
        static readonly (string name, Vector3 eye, Vector3 at, float fov, bool flashlight, string item)[] Shots =
        {
            ("1_jardin", new Vector3(34f, 2.2f, -26f), new Vector3(18f, 6f, 2f), 50f, false, null),
            ("2_vestibulo", new Vector3(20.5f, 1.6f, 0.8f), new Vector3(20.5f, 2.6f, 8f), 62f, true, null),
            ("3_biblioteca", new Vector3(26.2f, 1.6f, 9.2f), new Vector3(36f, 1.0f, 2f), 62f, true, null),
            ("4_comedor", new Vector3(11f, 1.6f, 14f), new Vector3(3f, 1.0f, 22f), 62f, true, null),
            ("5_recuerdo", Vector3.zero, Vector3.zero, 55f, true, "Objeto__foto"),
        };

        const float ItemTurn = 40f;

        public static void Screenshots()
        {
            string dir = Arg("-shotDir") ?? "Promo/Capturas";
            Directory.CreateDirectory(dir);
            var cam = MakeCamera();
            // no spoilers: every copy of the creature goes
            var monster = GameObject.Find("Monstruo");
            if (monster != null) monster.SetActive(false);
            foreach (var m in Object.FindObjectsByType<CctvMonster>(FindObjectsInactive.Include))
                m.gameObject.SetActive(false);
            // the player's flashlight, as in the game
            var lamp = GameObject.Find("Linterna").GetComponent<Light>();
            var flashlight = Object.Instantiate(lamp.gameObject, cam.transform).GetComponent<Light>();
            flashlight.transform.localPosition = new Vector3(0.15f, -0.1f, 0f);
            flashlight.transform.localRotation = Quaternion.identity;
            foreach (var (name, eye, at, fov, useLamp, item) in Shots)
            {
                Vector3 from = eye, to = at;
                if (item != null)
                {
                    var t = GameObject.Find(item).transform;
                    to = t.position;
                    // stand 1.4 m away on the open side (towards the middle of the house), at eye height
                    Vector3 away = new Vector3(20f, to.y, 13f) - to;
                    away.y = 0f;
                    from = to + Quaternion.Euler(0f, ItemTurn, 0f) * away.normalized * 1.4f;   // turned a little: a floor lamp stands in the straight line
                    from.y = Mathf.Floor(to.y / 3.9f + 0.05f) * 3.9f + 1.55f;
                    var glow = new GameObject("BrilloCaptura").AddComponent<Light>();   // Glow.Memory, as at runtime
                    glow.type = LightType.Point;
                    glow.color = new Color(0.45f, 0.65f, 1f);
                    glow.intensity = 0.8f;
                    glow.range = 1.4f;
                    glow.transform.position = to + Vector3.up * 0.15f;
                }
                cam.transform.position = from;
                cam.transform.LookAt(to);
                cam.fieldOfView = fov;
                flashlight.enabled = useLamp;
                Render(cam, 1920, 1080, Path.Combine(dir, name + ".png"));
            }
            Object.DestroyImmediate(cam.gameObject);
            Debug.Log($"[CoverArt] {Shots.Length} capturas → {dir}");
            Done();
        }

        public static void Candidates()
        {
            string dir = Arg("-shotDir") ?? "Temp/Portadas";
            Directory.CreateDirectory(dir);
            var cam = MakeCamera();
            for (int i = 0; i < Views.Length; i++)
            {
                Aim(cam, i);
                Render(cam, 1280, 720, Path.Combine(dir, $"vista_{i}.png"));
            }
            Object.DestroyImmediate(cam.gameObject);
            Done();
        }

        public static void Save()
        {
            int view = int.TryParse(Arg("-view"), out var v) ? v : 0;
            Directory.CreateDirectory("Assets/Art");
            var cam = MakeCamera();
            Aim(cam, IconView);
            Render(cam, 1024, 1024, "Assets/Art/Icono.png",
                new Line("THE LAST NIGHT", "Creepster-Regular", 0.9f, 0.88f, Bone));
            Aim(cam, view);
            Render(cam, 1260, 1000, "Assets/Art/Portada.png",
                new Line("THE LAST NIGHT", "Creepster-Regular", 0.82f, 0.85f, Bone),
                new Line("La mansión Albarrán", "SpecialElite-Regular", 0.36f, 0.735f, Blood));
            Directory.CreateDirectory("Promo");   // 16:9 banner for devlogs and social media
            Render(cam, 1920, 1080, "Promo/Banner.png",
                new Line("THE LAST NIGHT", "Creepster-Regular", 0.62f, 0.85f, Bone),
                new Line("La mansión Albarrán · DEMO", "SpecialElite-Regular", 0.32f, 0.73f, Blood));
            Object.DestroyImmediate(cam.gameObject);
            AssetDatabase.Refresh();
            Debug.Log($"[CoverArt] vista {view} → Assets/Art/Icono.png, Assets/Art/Portada.png");
            Done();
        }

        internal static Camera MakeCamera()
        {
            EditorSceneManager.OpenScene(Scene);
            var menu = GameObject.Find("CamaraMenu").GetComponent<Camera>();
            var cam = new GameObject("CamaraPortada").AddComponent<Camera>();
            cam.CopyFrom(menu);
            cam.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            Stage();
            return cam;
        }

        /// <summary>
        /// Cover lighting (the scene is opened, never saved): in the game the flashlight carries the night, a
        /// still picture needs more moon, thinner fog and a few warm lights in the house, as if someone were home.
        /// </summary>
        static void Stage()
        {
            var moon = GameObject.Find("Luna").GetComponent<Light>();
            moon.intensity = 1.1f;
            moon.transform.rotation = Quaternion.Euler(28f, -20f, 0f);   // from behind the viewer's left: the facade catches it
            RenderSettings.ambientLight = new Color(0.07f, 0.08f, 0.12f);
            RenderSettings.fogDensity = 0.018f;
            void Warm(Vector3 at, float intensity, float range, Color c)
            {
                var l = new GameObject("LuzPortada").AddComponent<Light>();
                l.type = LightType.Point;
                l.transform.position = at;
                l.color = c;
                l.intensity = intensity;
                l.range = range;
                l.shadows = LightShadows.Soft;
            }
            Warm(new Vector3(20f, 2.6f, -1.2f), 3f, 7f, new Color(1f, 0.62f, 0.32f));    // the porch lamp
            Warm(new Vector3(20f, 2.2f, 2.5f), 6f, 9f, new Color(1f, 0.55f, 0.25f));     // the hall, through the door
            Warm(new Vector3(29f, 5.6f, 1.2f), 5f, 5f, new Color(1f, 0.6f, 0.3f));       // one window upstairs, lit
        }

        static void Aim(Camera cam, int i)
        {
            var (eye, at, fov) = Views[Mathf.Clamp(i, 0, Views.Length - 1)];
            cam.transform.position = eye;
            cam.transform.LookAt(at);
            cam.fieldOfView = fov;
        }

        /// <summary>A line of the title: text, font, width as a fraction of the image, centre height (0 bottom..1 top), colour.</summary>
        public struct Line
        {
            public string text, font;
            public float width, y;
            public Color color;
            public Line(string text, string font, float width, float y, Color color)
            {
                this.text = text; this.font = font; this.width = width; this.y = y; this.color = color;
            }
        }

        static readonly Color Bone = new Color(0.85f, 0.82f, 0.78f);       // the title screen's colours
        static readonly Color Blood = new Color(0.75f, 0.15f, 0.15f);

        static void Render(Camera cam, int w, int h, string file, params Line[] title)
        {
            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt;
            cam.aspect = w / (float)h;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = null;
            if (title.Length > 0)
            {
                var px = tex.GetPixels32();
                // a dark band behind the title so it reads over anything
                float top = title.Max(l => l.y) + 0.12f, bottom = title.Min(l => l.y) - 0.12f;
                for (int y = 0; y < h; y++)
                {
                    float v = y / (float)h;
                    float k = Mathf.Clamp01(Mathf.Min(v - bottom, top - v) / 0.08f) * 0.55f;
                    if (k <= 0f) continue;
                    for (int x = 0; x < w; x++)
                    {
                        var c = px[y * w + x];
                        px[y * w + x] = new Color32((byte)(c.r * (1 - k)), (byte)(c.g * (1 - k)), (byte)(c.b * (1 - k)), 255);
                    }
                }
                foreach (var line in title)
                    DrawLine(px, w, h, line);
                tex.SetPixels32(px);
                tex.Apply();
            }
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }

        /// <summary>
        /// Draws one line of text into the pixels from the font's glyph atlas (sized to <see cref="Line.width"/>),
        /// with a soft black shadow under it.
        /// </summary>
        static void DrawLine(Color32[] px, int w, int h, Line line)
        {
            var font = Resources.Load<Font>("Fuentes/" + line.font);
            // measure at 100 px, then ask the font for the size that fills the width
            int Measure(int size)
            {
                font.RequestCharactersInTexture(line.text, size);
                int sum = 0;
                foreach (char ch in line.text)
                    if (font.GetCharacterInfo(ch, out var ci, size)) sum += ci.advance;
                return Mathf.Max(1, sum);
            }
            int fontSize = Mathf.Clamp(Mathf.RoundToInt(100f * line.width * w / Measure(100)), 8, 400);
            int total = Measure(fontSize);

            // the atlas lives on the GPU: copy it to a readable texture
            var atlas = (Texture2D)font.material.mainTexture;
            var tmp = RenderTexture.GetTemporary(atlas.width, atlas.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(atlas, tmp);
            RenderTexture.active = tmp;
            var glyphs = new Texture2D(atlas.width, atlas.height, TextureFormat.RGBA32, false);
            glyphs.ReadPixels(new Rect(0, 0, atlas.width, atlas.height), 0, 0);
            glyphs.Apply();
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(tmp);

            // the line's vertical extent, to centre it on line.y
            int minY = int.MaxValue, maxY = int.MinValue;
            foreach (char ch in line.text)
                if (font.GetCharacterInfo(ch, out var ci, fontSize) && ci.glyphHeight > 0)
                {
                    minY = Mathf.Min(minY, ci.minY);
                    maxY = Mathf.Max(maxY, ci.maxY);
                }
            float baseline = line.y * h - (minY + maxY) / 2f;
            float shadow = Mathf.Max(2f, fontSize * 0.04f);
            for (int pass = 0; pass < 2; pass++)   // shadow first, then the letters
            {
                float pen = (w - total) / 2f;
                Color col = pass == 0 ? new Color(0f, 0f, 0f, 0.85f) : line.color;
                Vector2 off = pass == 0 ? new Vector2(shadow, -shadow) : Vector2.zero;
                foreach (char ch in line.text)
                {
                    if (!font.GetCharacterInfo(ch, out var ci, fontSize))
                        continue;
                    for (int gy = ci.minY; gy < ci.maxY; gy++)
                        for (int gx = ci.minX; gx < ci.maxX; gx++)
                        {
                            int x = Mathf.RoundToInt(pen + gx + off.x), y = Mathf.RoundToInt(baseline + gy + off.y);
                            if (x < 0 || x >= w || y < 0 || y >= h)
                                continue;
                            float s = (gx + 0.5f - ci.minX) / Mathf.Max(1, ci.maxX - ci.minX);
                            float t = (gy + 0.5f - ci.minY) / Mathf.Max(1, ci.maxY - ci.minY);
                            Vector2 uv = Vector2.Lerp(Vector2.Lerp(ci.uvBottomLeft, ci.uvBottomRight, s),
                                                      Vector2.Lerp(ci.uvTopLeft, ci.uvTopRight, s), t);
                            float a = glyphs.GetPixelBilinear(uv.x, uv.y).a * col.a;
                            if (a <= 0.003f)
                                continue;
                            var dst = px[y * w + x];
                            px[y * w + x] = new Color32(
                                (byte)Mathf.Lerp(dst.r, col.r * 255f, a), (byte)Mathf.Lerp(dst.g, col.g * 255f, a),
                                (byte)Mathf.Lerp(dst.b, col.b * 255f, a), 255);
                        }
                    pen += ci.advance;
                }
            }
            Object.DestroyImmediate(glyphs);
        }

        static string Arg(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        static void Done()
        {
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }
    }
}
