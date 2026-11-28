using System.Collections.Generic;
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

        /// <summary>
        /// The new store art, without lettering (Tools/Blender/cover_title.py adds the title): the protagonist from
        /// behind at the open gate, flashlight raised towards the mansion; a huge moon behind the roof, the house's
        /// windows warm and one of them red. Never the creature.
        ///   -executeMethod TheLastNight.EditorTools.CoverArt.Hero [-shotDir dir]  → fondo_portada.png, fondo_banner.png
        /// </summary>
        public static void Hero()
        {
            string dir = Arg("-shotDir") ?? "Promo/Fondos";
            Directory.CreateDirectory(dir);
            var cam = MakeCamera();
            var monster = GameObject.Find("Monstruo");
            if (monster != null) monster.SetActive(false);
            foreach (var m in Object.FindObjectsByType<CctvMonster>(FindObjectsInactive.Include))
                m.gameObject.SetActive(false);
            RenderSettings.fogDensity = 0.012f;
            RenderSettings.ambientLight = new Color(0.06f, 0.07f, 0.11f);

            // the protagonist, mid-step towards the house, just inside the gate
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Protagonista/Protagonista.fbx");
            var walk = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/Protagonista/Caminar.fbx").OfType<AnimationClip>()
                .First(c => !c.name.StartsWith("__preview__"));
            var hero = (GameObject)Object.Instantiate(model);
            var anim = hero.GetComponent<Animator>();
            walk.SampleAnimation(hero, walk.length * 0.3f);   // (sampling puts the body at the origin: place it after)
            Vector3 feet = new Vector3(HeroAt.x, 6f, HeroAt.y);
            if (Physics.Raycast(feet, Vector3.down, out var ground, 20f))
                feet = ground.point;
            hero.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, 4f, 0f));
            foreach (var r in hero.GetComponentsInChildren<SkinnedMeshRenderer>())
                r.updateWhenOffscreen = true;
            // the flashlight in the right hand, beam towards the door
            var hand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : hero.transform;
            var lamp = Object.Instantiate(GameObject.Find("Linterna").GetComponent<Light>().gameObject).GetComponent<Light>();
            Vector3 door = new Vector3(20f, 1.2f, -1f);
            lamp.transform.position = hand.position + hero.transform.forward * 0.12f;
            lamp.transform.rotation = Quaternion.LookRotation(door - lamp.transform.position);
            lamp.range = 60f;
            lamp.intensity *= 3f;
            lamp.spotAngle = 26f;
            var lens = GameObject.CreatePrimitive(PrimitiveType.Sphere);   // the lit lens itself
            Object.DestroyImmediate(lens.GetComponent<Collider>());
            lens.transform.position = lamp.transform.position;
            lens.transform.localScale = Vector3.one * 0.05f;
            lens.GetComponent<Renderer>().sharedMaterial = Glow(new Color(8f, 7.5f, 6f));
            Beam(lamp.transform.position, lamp.transform.forward, 16f, 26f);

            // windows: warm life downstairs, one red upstairs
            void Lit(Vector3 at, float intensity, float range, Color c)
            {
                var l = new GameObject("LuzPortada").AddComponent<Light>();
                l.type = LightType.Point; l.transform.position = at; l.color = c; l.intensity = intensity; l.range = range;
            }
            Lit(new Vector3(11f, 5.6f, 1.2f), 9f, 4.5f, new Color(1f, 0.06f, 0.04f));
            Lit(new Vector3(7f, 1.8f, 1.2f), 4f, 4f, new Color(1f, 0.6f, 0.3f));
            Lit(new Vector3(33f, 1.8f, 1.2f), 3f, 4f, new Color(1f, 0.6f, 0.3f));
            Lit(new Vector3(25f, 5.6f, 1.2f), 3f, 4f, new Color(1f, 0.55f, 0.25f));

            // the camera low behind them, the house far ahead up the path
            cam.transform.position = new Vector3(CamAt.x, feet.y + 1.15f, CamAt.y);
            cam.transform.LookAt(new Vector3(20.3f, 4.2f, 0f));
            cam.fieldOfView = 40f;

            // lit windows: a glowing pane just behind the glass where the camera sees a window (cover framing)
            cam.aspect = 1260f / 1000f;
            void Pane(float px, float py, Color c)
            {
                var ray = cam.ViewportPointToRay(new Vector3(px / 1260f, 1f - py / 1000f, 0f));
                if (!Physics.Raycast(ray, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore))
                    return;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.transform.position = hit.point + ray.direction * 0.35f;
                q.transform.rotation = Quaternion.LookRotation(ray.direction);
                q.transform.localScale = new Vector3(1.3f, 1.8f, 1f);
                q.GetComponent<Renderer>().sharedMaterial = Glow(c);
                var l = new GameObject("LuzVentana").AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(Mathf.Min(1f, c.r), Mathf.Min(1f, c.g), Mathf.Min(1f, c.b));
                l.intensity = 2.5f; l.range = 3.5f;
                l.transform.position = hit.point - ray.direction * 0.6f;
            }
            Pane(WinRed.x, WinRed.y, new Color(2.6f, 0.12f, 0.08f));
            Pane(WinWarm.x, WinWarm.y, new Color(1.6f, 0.75f, 0.3f));

            // the moon: huge, behind the roof to the right; stars
            var moonDir = Quaternion.AngleAxis(-11f, cam.transform.right) * Quaternion.AngleAxis(9f, Vector3.up) * cam.transform.forward;
            var moon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(moon.GetComponent<Collider>());
            moon.transform.position = cam.transform.position + moonDir * 160f;
            moon.transform.localScale = Vector3.one * 19f;
            moon.GetComponent<Renderer>().sharedMaterial = Glow(new Color(14f, 13.6f, 12.4f));
            moon.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var rng = new System.Random(5);
            var star = Glow(new Color(3f, 3.2f, 3.6f));
            for (int i = 0; i < 260; i++)
            {
                var d = Quaternion.AngleAxis((float)rng.NextDouble() * 32f - 4f, -cam.transform.right) * Quaternion.AngleAxis((float)rng.NextDouble() * 70f - 35f, Vector3.up) * cam.transform.forward;
                var p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(p.GetComponent<Collider>());
                p.transform.position = cam.transform.position + d * 150f;
                p.transform.localScale = Vector3.one * (0.12f + (float)rng.NextDouble() * 0.25f);
                p.GetComponent<Renderer>().sharedMaterial = star;
                p.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var luna = GameObject.Find("Luna").GetComponent<Light>();
            luna.transform.rotation = Quaternion.LookRotation(-moonDir);   // its light comes from it: rims the figure
            luna.intensity = 1.4f;
            luna.color = new Color(0.62f, 0.72f, 1f);

            // the look: glow around the lights, dark corners, contrast, a little grain
            var volume = new GameObject("VolumenPortada").AddComponent<UnityEngine.Rendering.Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            var profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(1.6f); bloom.threshold.Override(0.95f); bloom.scatter.Override(0.75f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.42f); vignette.smoothness.Override(0.5f);
            var grade = profile.Add<ColorAdjustments>(true);
            grade.contrast.Override(22f); grade.postExposure.Override(0.35f); grade.saturation.Override(10f);
            var grain = profile.Add<FilmGrain>(true);
            grain.intensity.Override(0.25f);
            volume.sharedProfile = profile;

            // the moon clear of the title in each format, half hidden behind the roof
            void MoonAt(float right, float up)
            {
                var d = Quaternion.AngleAxis(-up, cam.transform.right) * Quaternion.AngleAxis(right, Vector3.up) * cam.transform.forward;
                moon.transform.position = cam.transform.position + d * 160f;
                luna.transform.rotation = Quaternion.LookRotation(-d);
            }
            moon.transform.localScale = Vector3.one * 13f;
            MoonAt(23f, 13.2f);
            moon.SetActive(false);   // the cover is tall: the title fills its sky, the moon would crowd it
            Render(cam, 1260, 1000, Path.Combine(dir, "fondo_portada.png"));
            cam.fieldOfView = 34f;
            moon.SetActive(true);
            MoonAt(21.5f, 13f);
            Render(cam, 1920, 1080, Path.Combine(dir, "fondo_banner.png"));
            Object.DestroyImmediate(cam.gameObject);
            Debug.Log($"[CoverArt] fondos → {dir}");
            Done();
        }

        static Vector2 WinRed => V2("-ventanaRoja", new Vector2(555f, 432f));
        static Vector2 WinWarm => V2("-ventanaCalida", new Vector2(310f, 585f));

        /// <summary>A flashlight's beam made visible: a soft additive cone fading out along its length.</summary>
        static void Beam(Vector3 from, Vector3 dir, float length, float angle)
        {
            const int n = 24;
            float r = Mathf.Tan(angle * 0.5f * Mathf.Deg2Rad) * length;
            var rot = Quaternion.LookRotation(dir);
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                verts.Add(from + rot * new Vector3(0.02f * Mathf.Cos(a), 0.02f * Mathf.Sin(a), 0f)); uvs.Add(new Vector2(i / (float)n, 0f));
                verts.Add(from + rot * new Vector3(r * Mathf.Cos(a), r * Mathf.Sin(a), length)); uvs.Add(new Vector2(i / (float)n, 1f));
            }
            for (int i = 0; i < n; i++)
            {
                int k = i * 2;
                tris.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 });
            }
            var mesh = new Mesh();
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            var fade = new Texture2D(2, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
            {
                float t = y / 63f;
                float a = Mathf.Pow(1f - t, 1.6f) * Mathf.SmoothStep(0f, 1f, t * 12f);
                fade.SetPixel(0, y, new Color(1f, 1f, 1f, a)); fade.SetPixel(1, y, new Color(1f, 1f, 1f, a));
            }
            fade.Apply();
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3000;
            m.SetTexture("_BaseMap", fade);
            m.SetColor("_BaseColor", new Color(1f, 0.93f, 0.78f, 0.16f));
            var go = new GameObject("HazLinterna");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Vector2 HeroAt => V2("-heroe", new Vector2(18.9f, -31.4f));
        static Vector2 CamAt => V2("-camara", new Vector2(19.6f, -35.2f));
        static Vector2 V2(string arg, Vector2 fallback)
        {
            var a = Arg(arg);
            if (a == null) return fallback;
            var p = a.Split(',');
            return new Vector2(float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// The picture plus its lettering (from cover_title.py): the sky darkened a little behind the title, a soft
        /// shadow, a blood-red glow around the letters, then the letters.
        ///   -executeMethod TheLastNight.EditorTools.CoverArt.Compose -fondo a.png -titulo t.png -salida out.png
        /// </summary>
        public static void Compose()
        {
            var plate = Load(Arg("-fondo"));
            var title = Load(Arg("-titulo"));
            int w = plate.width, h = plate.height;
            var bg = plate.GetPixels();
            var tx = title.GetPixels();
            var alpha = tx.Select(c => c.a).ToArray();
            float diag = Mathf.Sqrt(w * w + h * h);
            var glow = Blur(alpha, w, h, Mathf.RoundToInt(diag * 0.012f));
            var wide = Blur(alpha, w, h, Mathf.RoundToInt(diag * 0.035f));
            var shadow = Blur(alpha, w, h, Mathf.RoundToInt(diag * 0.004f));
            int sx = Mathf.RoundToInt(diag * 0.003f);
            var red = new Color(0.85f, 0.06f, 0.03f);
            float top = 1f, bottom = 1f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (alpha[y * w + x] > 0.1f) { bottom = Mathf.Min(bottom, y / (float)h); top = Mathf.Max(top, y / (float)h); }
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                float band = Mathf.Clamp01(1f - Mathf.Abs(v - (bottom + 1f) / 2f) / ((1f - bottom) / 2f + 0.08f)) * 0.35f;   // the sky behind the title, darker
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    var c = bg[i] * (1f - band);
                    int si = Mathf.Clamp(y + sx, 0, h - 1) * w + Mathf.Clamp(x - sx, 0, w - 1);   // shadow below-right
                    c *= 1f - 0.75f * shadow[si];
                    float g = Mathf.Clamp01(glow[i] * 1.1f + wide[i] * 0.55f);
                    c = Color.white - (Color.white - c) * (Color.white - red * g);   // screen
                    c = Color.Lerp(c, tx[i], tx[i].a);
                    c.a = 1f;
                    bg[i] = c;
                }
            }
            var outTex = new Texture2D(w, h, TextureFormat.RGB24, false);
            outTex.SetPixels(bg);
            outTex.Apply();
            File.WriteAllBytes(Arg("-salida"), outTex.EncodeToPNG());
            Debug.Log($"[CoverArt] compuesta → {Arg("-salida")}");
            Done();
        }

        static Texture2D Load(string file)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(file));
            return t;
        }

        /// <summary>Box blur run three times (close to a gaussian) on a single channel.</summary>
        static float[] Blur(float[] src, int w, int h, int r)
        {
            var a = (float[])src.Clone();
            var b = new float[a.Length];
            r = Mathf.Max(1, r);
            for (int pass = 0; pass < 3; pass++)
            {
                for (int y = 0; y < h; y++)   // rows
                {
                    float sum = 0f; int row = y * w;
                    for (int x = -r; x <= r; x++) sum += a[row + Mathf.Clamp(x, 0, w - 1)];
                    for (int x = 0; x < w; x++)
                    {
                        b[row + x] = sum / (2 * r + 1);
                        sum += a[row + Mathf.Min(x + r + 1, w - 1)] - a[row + Mathf.Max(x - r, 0)];
                    }
                }
                for (int x = 0; x < w; x++)   // columns
                {
                    float sum = 0f;
                    for (int y = -r; y <= r; y++) sum += b[Mathf.Clamp(y, 0, h - 1) * w + x];
                    for (int y = 0; y < h; y++)
                    {
                        a[y * w + x] = sum / (2 * r + 1);
                        sum += b[Mathf.Min(y + r + 1, h - 1) * w + x] - b[Mathf.Max(y - r, 0) * w + x];
                    }
                }
            }
            return a;
        }

        static Material Glow(Color c)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", c);
            return m;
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
