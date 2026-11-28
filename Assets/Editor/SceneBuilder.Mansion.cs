using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace TheLastNight.EditorTools
{
    /// <summary>
    /// Builds Assets/Scenes/Mansion.unity from the procedural mansion (Tools: mansion_gen.py + export_unity.py).
    /// Object names from Blender drive the gameplay setup: Puerta__*, Reja__*, Llave__*, Escondite__*/Salida__*.
    /// Batch: Unity -batchmode -projectPath . -executeMethod TheLastNight.EditorTools.SceneBuilder.BuildMansion [-shotDir dir]
    /// </summary>
    public static partial class SceneBuilder
    {
        const string MansionFbx = "Assets/Models/Mansion/Mansion.fbx";
        const string MansionJson = "Assets/Models/Mansion/mansion_materiales.json";
        const string MansionScenePath = "Assets/Scenes/Mansion.unity";
        const string MansionNavMeshPath = "Assets/Scenes/Mansion_NavMesh.asset";

        [MenuItem("TheLastNight/Armar escena Mansión")]
        public static void BuildMansion()
        {
            AssetDatabase.Refresh();
            foreach (var dir in new[] { "Assets/Animations", "Assets/Prefabs", CasaMaterials.TrimEnd('/') })
                Directory.CreateDirectory(dir);

            var data = JsonUtility.FromJson<CasaData>(File.ReadAllText(MansionJson));
            ConfigureTextures();
            ConfigureNavMeshAgent();
            ConfigureBuilding(MansionFbx, data);
            // always rebuilt: the clips (and the kill) come from Monstruo.fbx
            var monsterPrefab = BuildMonsterPrefab(BuildAnimator(ConfigureMonster()));
            BuildBloodMaterial();
            BuildMansionScene(data, monsterPrefab);

            string shotDir = Arg("-shotDir");
            if (shotDir != null)
                MansionScreenshots(shotDir);
            Debug.Log("[SceneBuilder] Escena lista: " + MansionScenePath);
        }

        static void BuildMansionScene(CasaData data, GameObject monsterPrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var mansion = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MansionFbx));
            mansion.name = "Mansion";
            var all = mansion.GetComponentsInChildren<Transform>(true);
            TagSurfaces(mansion);   // before any renderer is stripped (the ramps)

            foreach (var t in all)
            {
                string n = t.name;
                if (n.StartsWith("Puerta__") || n.StartsWith("Reja__"))
                    SetupDoor(t, n);
                else if (n.StartsWith("Llave__"))
                    PickupCollider(t).AddComponent<KeyPickup>().keyId = n.Substring("Llave__".Length);
                else if (n.StartsWith("Objeto__") || n.StartsWith("Documento__"))
                    PickupCollider(t).AddComponent<StoryItem>().id = n.Substring(n.IndexOf("__") + 2);
                else if (n.StartsWith("Recurso__"))
                    PickupCollider(t).AddComponent<ResourcePickup>().type =
                        (ResourceType)System.Enum.Parse(typeof(ResourceType), n.Split("__")[1]);
                else if (n.StartsWith("CajaMusical__"))
                    PickupCollider(t).AddComponent<MusicBox>();
                else if (n.StartsWith("Piano__"))   // over the keyboard: a trigger the player's aim finds
                {
                    var aim = t.gameObject.AddComponent<SphereCollider>();
                    aim.isTrigger = true;
                    aim.radius = 0.55f;
                    t.gameObject.AddComponent<Piano>();
                }
                else if (n == "Tumba_Lucia")
                    t.gameObject.AddComponent<LuciaCoffin>();
                else if (n == "Rampas")   // invisible stair ramps: keep the collider only
                    Object.DestroyImmediate(t.GetComponent<MeshRenderer>());
                else if (n.StartsWith("Escondite__"))
                    SetupHidingSpot(t, n.Substring("Escondite__".Length), all);
                else if (t.GetComponent<MeshRenderer>() != null && !n.StartsWith("Exterior_Arboles"))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject,
                        StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            }

            // Failing bulbs where Blender had point lights
            foreach (var info in data.lights)
            {
                var marker = FindDeep(mansion.transform, info.name);
                if (marker == null)
                    continue;
                var light = marker.gameObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(info.color[0], info.color[1], info.color[2]);
                light.intensity = info.energy / 18f;
                light.range = 8f;
                light.shadows = LightShadows.None;
                if (Random.value < 0.5f)
                    marker.gameObject.AddComponent<LightFlicker>();
            }

            var moon = new GameObject("Luna").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.55f, 0.65f, 1f);
            moon.intensity = 0.3f;
            moon.shadows = LightShadows.Soft;
            moon.transform.rotation = Quaternion.Euler(40f, -35f, 0f);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.03f, 0.035f, 0.05f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.03f;
            RenderSettings.fogColor = new Color(0.02f, 0.025f, 0.035f);
            RenderSettings.sun = moon;

            var volume = new GameObject("PostProceso").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = PostProfile();

            // NavMesh through every doorway: door leaves are ignored, locked ones carve at runtime
            var surface = new GameObject("NavMesh").AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            AssetDatabase.DeleteAsset(MansionNavMeshPath);
            AssetDatabase.CreateAsset(surface.navMeshData, MansionNavMeshPath);

            var playerSpawn = FindDeep(mansion.transform, "Spawn_Jugador");
            var center = FindDeep(mansion.transform, "Centro_Casa");
            var player = BuildPlayer(playerSpawn.position, center.position);
            var interactor = player.AddComponent<PlayerInteractor>();
            interactor.viewCamera = player.GetComponentInChildren<Camera>();
            player.AddComponent<SanitySystem>();
            player.AddComponent<PhotoController>();
            player.AddComponent<Inventory>();
            player.GetComponent<FirstPersonController>().flashlight.gameObject.AddComponent<FlashlightController>();

            var monsterSpawn = FindDeep(mansion.transform, "Spawn_Monstruo");
            var monster = (GameObject)PrefabUtility.InstantiatePrefab(monsterPrefab);
            monster.transform.position = monsterSpawn.position;
            var ai = monster.GetComponent<MonsterAI>();
            ai.target = player.transform;
            ai.wanderRadius = 25f;
            ai.GetComponentInChildren<Animator>().gameObject.AddComponent<MonsterTwitch>().ai = ai;
            monster.GetComponent<NavMeshAgent>().enabled = false;   // MonsterAI enables it once the NavMesh is loaded
            monster.AddComponent<MonsterAudio>().ai = ai;
            SetupCctv(all, monsterPrefab);

            // Title-screen camera in the garden, the mansion on the right, room for the menu on the left
            var menuCam = new GameObject("CamaraMenu").AddComponent<Camera>();
            menuCam.transform.position = new Vector3(27f, 1.7f, -17f);
            menuCam.transform.LookAt(new Vector3(17f, 4.5f, 3f));
            menuCam.clearFlags = CameraClearFlags.SolidColor;
            menuCam.backgroundColor = new Color(0.01f, 0.012f, 0.02f);
            menuCam.fieldOfView = 55f;
            menuCam.gameObject.AddComponent<AudioListener>();
            menuCam.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            menuCam.gameObject.AddComponent<MenuCameraDrift>();

            // One object per system (design doc §9), all under "Sistemas"
            var systems = new GameObject("Sistemas").transform;
            T Sys<T>(string name) where T : Component
            {
                var go = new GameObject(name);
                go.transform.SetParent(systems, false);
                return go.AddComponent<T>();
            }
            Sys<GameState>("GameState");
            Sys<SaveManager>("SaveManager");
            Sys<GameManager>("GameManager").menuCamera = menuCam;
            Sys<MenuManager>("MenuManager");
            Sys<EndingManager>("EndingManager");
            Sys<UIManager>("UIManager");
            Sys<AudioManager>("AudioManager");
            Sys<ThreatManager>("ThreatManager");
            Sys<ScreenEffects>("ScreenEffects");
            Sys<EnvironmentManager>("EnvironmentManager");
            var spawner = Sys<MonsterSpawnManager>("MonsterSpawnManager");
            spawner.monster = ai;
            spawner.points = all.Where(x => x.name.StartsWith("Aparicion__")).ToList();
            Sys<LuciaVoices>("VocesLucia");
            Sys<TutorialHints>("Consejos");
            var mirrorScares = Sys<MirrorScares>("Espejos");
            SetupMirrors(mirrorScares, all);
            mirrorScares.monsterModel = monsterPrefab.transform.Find("Modelo").gameObject;
            Sys<HallucinationSystem>("HallucinationSystem").apparitionModel = monsterPrefab.transform.Find("Modelo").gameObject;
            Sys<DemoMode>("Demo").barriers = BuildDemoBarriers();   // after the NavMesh bake: they only carve it in the demo

            EditorSceneManager.SaveScene(scene, MansionScenePath);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != MansionScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(MansionScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();

            int doors = mansion.GetComponentsInChildren<Door>().Length;
            int keys = mansion.GetComponentsInChildren<KeyPickup>().Length;
            int spots = mansion.GetComponentsInChildren<HidingSpot>().Length;
            int story = mansion.GetComponentsInChildren<StoryItem>().Length;
            int resources = mansion.GetComponentsInChildren<ResourcePickup>().Length;
            Debug.Log($"[SceneBuilder] Mansión: {doors} puertas, {keys} llaves, {story} objetos/documentos, {resources} recursos, " +
                      $"{spots} escondites, {spawner.points.Count} puntos de aparición, {data.lights.Length} luces");
            CheckReachability(playerSpawn.position, mansion);
        }

        /// <summary>
        /// Boards nailed across the two attic doorways at the top of the service stair (the attic has no door
        /// leaves there). Solid, interactive (DemoBarrier), carving the NavMesh; inactive unless it is the demo.
        /// </summary>
        static GameObject BuildDemoBarriers()
        {
            var root = new GameObject("BarrerasDemo");
            var wood = AssetDatabase.LoadAssetAtPath<Material>(CasaMaterials + "AB_MaderaOscura.mat");
            // (centre of the doorway on the attic floor, wall runs along X?, side the stair is on)
            var doorways = new[] { (new Vector3(23.95f, 7.8f, 13f), true, 1f), (new Vector3(25f, 7.8f, 14.6f), false, 1f) };
            var rng = new System.Random(5);
            for (int i = 0; i < doorways.Length; i++)
            {
                var (c, alongX, side) = doorways[i];
                var b = new GameObject("Barrera_Atico_" + i);
                b.transform.SetParent(root.transform, false);
                b.transform.position = c + Vector3.up * 1.25f;
                b.transform.rotation = Quaternion.Euler(0f, alongX ? 0f : 90f, 0f);   // local X runs across the doorway
                var box = b.AddComponent<BoxCollider>();
                box.size = new Vector3(1.6f, 2.5f, 0.5f);
                b.AddComponent<DemoBarrier>().area = "atico";
                var obstacle = b.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.size = box.size;
                obstacle.carving = true;
                // the boards, on the stair side, a little crooked
                float face = (alongX ? side : -side) * 0.14f;
                float[] heights = { -0.85f, -0.35f, 0.2f, 0.7f };
                for (int k = 0; k < heights.Length + 1; k++)
                {
                    var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    plank.name = "Tabla";
                    Object.DestroyImmediate(plank.GetComponent<Collider>());
                    plank.transform.SetParent(b.transform, false);
                    bool diagonal = k == heights.Length;
                    plank.transform.localPosition = new Vector3(0f, diagonal ? 0f : heights[k], face + (diagonal ? 0.035f : 0f));
                    plank.transform.localRotation = Quaternion.Euler(0f, 0f, diagonal ? 38f : (float)(rng.NextDouble() * 8 - 4));
                    plank.transform.localScale = new Vector3(diagonal ? 2.1f : 1.55f, 0.16f, 0.035f);
                    plank.GetComponent<Renderer>().sharedMaterial = wood;
                }
            }
            root.SetActive(false);
            return root;
        }

        const string BloodDir = "Assets/Resources/Efectos/";

        /// <summary>
        /// Resources/Efectos/Sangre: wet blood for the kill (KillGore) - a dark red blot with ragged edges and
        /// satellite drops, on URP's lit particle shader (transparent, glossy) so the flashlight makes it shine.
        /// </summary>
        static void BuildBloodMaterial()
        {
            Directory.CreateDirectory(BloodDir);
            const int N = 128;
            var rng = new System.Random(7);
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            var px = new Color32[N * N];
            var blobs = new System.Collections.Generic.List<Vector3>();   // x, y, radius (in 0..1)
            blobs.Add(new Vector3(0.5f, 0.5f, 0.26f));
            for (int i = 0; i < 14; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = 0.12f + (float)rng.NextDouble() * 0.28f;
                blobs.Add(new Vector3(0.5f + Mathf.Cos(a) * d, 0.5f + Mathf.Sin(a) * d, 0.02f + (float)rng.NextDouble() * (0.11f - d * 0.15f)));
            }
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N, v = (y + 0.5f) / N, field = 0f;
                    foreach (var b in blobs)
                    {
                        float dx = u - b.x, dy = v - b.y;
                        field += b.z * b.z / Mathf.Max(1e-5f, dx * dx + dy * dy);
                    }
                    float edge = Mathf.PerlinNoise(u * 9f, v * 9f) * 0.5f;
                    float alpha = Mathf.Clamp01((field - 0.85f - edge) * 3f);
                    float edgeFade = Mathf.Clamp01(Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) * 12f);
                    alpha *= edgeFade;
                    float thick = Mathf.Clamp01(field - 1f);    // thicker = darker
                    byte r = (byte)Mathf.Lerp(205f, 105f, thick);   // fresh blood: bright at the edges, darker where thick
                    px[y * N + x] = new Color32(r, (byte)(r * 0.04f), (byte)(r * 0.04f), (byte)(alpha * 245f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            string texPath = BloodDir + "Sangre.png";
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(texPath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();

            // the pool: lit and glossy, it shines in the flashlight; the drops: unlit, so small ones stay red
            BloodMaterial(BloodDir + "Sangre.mat", "Universal Render Pipeline/Particles/Lit", texPath);
            BloodMaterial(BloodDir + "SangreGotas.mat", "Universal Render Pipeline/Particles/Unlit", texPath);
            AssetDatabase.SaveAssets();
        }

        static void BloodMaterial(string matPath, string shaderName, string texPath)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            var shader = Shader.Find(shaderName);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.shader = shader;
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.85f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetOverrideTag("RenderType", "Transparent");
            EditorUtility.SetDirty(mat);
        }

        /// <summary>Logs every key, hiding spot and floor that can't be walked to from the player spawn.</summary>
        static void CheckReachability(Vector3 from, GameObject mansion)
        {
            // pickups lie on tables: test the floor next to them, not the table top
            // (the co-op cell keys wait out of reach on purpose until someone is caught: CoopCapture)
            var pickups = mansion.GetComponentsInChildren<KeyPickup>().Where(k => !k.keyId.StartsWith("Celda")).Cast<Component>()
                .Concat(mansion.GetComponentsInChildren<StoryItem>())
                .Concat(mansion.GetComponentsInChildren<ResourcePickup>())
                .Concat(mansion.GetComponentsInChildren<MusicBox>());
            var targets = pickups.Select(k => (k.name, k.transform.position + Vector3.down * 0.75f))
                .Concat(mansion.GetComponentsInChildren<HidingSpot>().Select(h => (h.name, h.exitPoint.position)))
                .Concat(new[] { ("Spawn_Monstruo", FindDeep(mansion.transform, "Spawn_Monstruo").position) })
                .Concat(new[] { ("Sotano", new Vector3(6f, -3.9f, 11.5f)), ("PrimerPiso", new Vector3(30f, 3.9f, 11.5f)),
                                ("Atico", new Vector3(10f, 7.8f, 12f)),
                                // service stair checkpoints (Unity x, height, Blender y)
                                ("PB_rellano_servicio", new Vector3(23.9f, 0f, 20.2f)), ("PP_pie_escalera", new Vector3(21.95f, 3.9f, 13.8f)),
                                ("PP_mitad_escalera", new Vector3(21.95f, 5.85f, 16.95f)), ("PP_rellano_servicio", new Vector3(23.9f, 3.9f, 20.2f)),
                                ("Atico_rellano", new Vector3(23.9f, 7.8f, 20.2f)), ("Atico_banda_este", new Vector3(24f, 7.8f, 14.5f)),
                                // the mausoleum and what is under it
                                ("Mausoleo_altar", new Vector3(58.0f, -0.6f, 25.4f)), ("Mausoleo_descanso", new Vector3(56.2f, -2.5f, 28.8f)),
                                ("Antesala", new Vector3(56.0f, -4.4f, 20.5f)), ("Laboratorio", new Vector3(51.0f, -4.4f, 17.8f)),
                                ("Celda_dentro", new Vector3(60.5f, -4.4f, 14.0f)),
                                // the co-op cells: the corridor in front of them
                                ("Celdas_pasillo", new Vector3(45.85f, -4.4f, 20.6f)) })
                .ToList();
            NavMesh.SamplePosition(from, out var start, 3f, NavMesh.AllAreas);
            var path = new NavMeshPath();
            int ok = 0;
            foreach (var (name, pos) in targets)
            {
                bool reachable = NavMesh.SamplePosition(pos, out var end, 2f, NavMesh.AllAreas)
                                 && NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path)
                                 && path.status == NavMeshPathStatus.PathComplete;
                if (reachable) ok++;
                else Debug.LogWarning($"[SceneBuilder] Inalcanzable desde la entrada: {name} {pos}" +
                                      (path.corners.Length > 0 ? $" (el camino llega hasta {path.corners[path.corners.Length - 1]})" : ""));
            }
            Debug.Log($"[SceneBuilder] Alcanzables: {ok}/{targets.Count}");
        }

        /// <summary>Mirror jumpscares: one entry per Espejo__NN__WxH marker (its front from EspejoN__NN).</summary>
        static void SetupMirrors(MirrorScares scares, Transform[] all)
        {
            var list = new System.Collections.Generic.List<MirrorScares.Mirror>();
            foreach (var c in all.Where(t => t.name.StartsWith("Espejo__")))
            {
                var parts = c.name.Split(new[] { "__" }, System.StringSplitOptions.None);
                var front = all.FirstOrDefault(t => t.name == "EspejoN__" + parts[1]);
                if (front == null)
                    continue;
                var wh = parts.Length > 2 ? parts[2].Split('x') : new[] { "50", "70" };
                list.Add(new MirrorScares.Mirror { centre = c, front = front, size = new Vector2(float.Parse(wh[0]) / 100f, float.Parse(wh[1]) / 100f) });
            }
            scares.mirrors = list.ToArray();
            string matPath = "Assets/Models/Mansion/EspejoFantasma.mat";
            AssetDatabase.DeleteAsset(matPath);
            var mat = new Material(Shader.Find("TheLastNight/MirrorGhost"));
            mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Imagenes/espejo_cara.png"));
            AssetDatabase.CreateAsset(mat, matPath);
            scares.ghostMaterial = mat;
            Debug.Log($"[SceneBuilder] Espejos con susto: {list.Count}");
        }

        /// <summary>Footstep surfaces: for every mesh with a collider, where each material's triangles start.</summary>
        static void TagSurfaces(GameObject root)
        {
            int tagged = 0;
            foreach (var mc in root.GetComponentsInChildren<MeshCollider>(true))
            {
                var mf = mc.GetComponent<MeshFilter>();
                var mr = mc.GetComponent<MeshRenderer>();
                var mesh = mc.sharedMesh != null ? mc.sharedMesh : mf != null ? mf.sharedMesh : null;
                if (mesh == null || mr == null)
                    continue;
                var mats = mr.sharedMaterials;
                var starts = new int[mesh.subMeshCount];
                var kinds = new Surface[mesh.subMeshCount];
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    starts[i] = (int)(mesh.GetSubMesh(i).indexStart / 3);
                    kinds[i] = SurfaceTags.FromMaterial(i < mats.Length && mats[i] != null ? mats[i].name : mc.name);
                }
                var tags = mc.gameObject.AddComponent<SurfaceTags>();
                tags.triangleStart = starts;
                tags.surface = kinds;
                tagged++;
            }
            Debug.Log($"[SceneBuilder] Superficies etiquetadas: {tagged}");
        }

        const string CctvDir = "Assets/Models/Mansion/CCTV/";

        /// <summary>
        /// Basement monitors: a camera per CamCCTV__x empty (looking at Mira__x) renders into a small render
        /// texture; the Pantalla__N screens show them through the CCTV shader (every fifth one is dead snow).
        /// The sets get their own lights, the lab lamp swings, and a copy of the creature paces the cell.
        /// </summary>
        static void SetupCctv(Transform[] all, GameObject monsterPrefab)
        {
            var camMarks = all.Where(t => t.name.StartsWith("CamCCTV__")).OrderBy(t => t.name).ToArray();
            var screens = all.Where(t => t.name.StartsWith("Pantalla__")).OrderBy(t => t.name)
                .Select(t => t.GetComponent<Renderer>()).Where(r => r != null).ToArray();
            if (camMarks.Length == 0 || screens.Length == 0)
            {
                Debug.LogWarning("[SceneBuilder] Sin cámaras o pantallas de vigilancia");
                return;
            }
            Directory.CreateDirectory(CctvDir);
            var root = new GameObject("CCTV").transform;
            var font = Resources.Load<Font>("Fuentes/SpecialElite-Regular");
            var cameras = new System.Collections.Generic.List<Camera>();
            Transform cellCam = null;
            foreach (var mark in camMarks)
            {
                string id = mark.name.Substring("CamCCTV__".Length);
                var look = all.First(t => t.name == "Mira__" + id);
                string rtPath = CctvDir + $"CCTV_{id}.renderTexture";
                AssetDatabase.DeleteAsset(rtPath);
                var rt = new RenderTexture(320, 240, 16) { name = "CCTV_" + id };
                AssetDatabase.CreateAsset(rt, rtPath);
                var cam = new GameObject("CamaraCCTV_" + id).AddComponent<Camera>();
                cam.transform.SetParent(root, false);
                cam.transform.position = mark.position;
                cam.transform.LookAt(look.position);
                cam.fieldOfView = 72f;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 30f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.targetTexture = rt;
                cam.enabled = false;
                var camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                camData.renderPostProcessing = false;
                camData.renderShadows = false;
                // the burnt-in caption every surveillance recording has
                var caption = new GameObject("Rotulo").AddComponent<TextMesh>();
                caption.transform.SetParent(cam.transform, false);
                caption.transform.localPosition = new Vector3(-0.27f, -0.19f, 0.35f);
                caption.text = $"CAM 0{cameras.Count + 1}   {(id.StartsWith("lab") ? "LAB. LÁZARO" : "CELDA 2")}\n03-11-1996";
                caption.anchor = TextAnchor.LowerLeft;
                caption.characterSize = 0.0042f;
                caption.fontSize = 48;
                caption.color = new Color(1f, 1f, 1f, 0.85f);
                if (font != null)
                {
                    caption.font = font;
                    caption.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                }
                var ir = new GameObject("Infrarrojo").AddComponent<Light>();   // night-vision fill from the camera itself
                ir.transform.SetParent(cam.transform, false);
                ir.type = LightType.Spot;
                ir.spotAngle = 95f;
                ir.range = 10f;
                ir.intensity = 4f;
                ir.color = new Color(0.85f, 1f, 0.9f);
                ir.shadows = LightShadows.None;
                if (id == "celda") cellCam = cam.transform;
                cameras.Add(cam);
            }

            // light in the sets: the swinging bulb in the lab, a cold lamp over the cell
            var lamp = all.FirstOrDefault(t => t.name == "CCTV_Lampara");
            Light bulb = null;
            if (lamp != null)
            {
                bulb = new GameObject("LuzLampara").AddComponent<Light>();
                bulb.transform.SetParent(lamp, false);
                bulb.transform.position = lamp.position + Vector3.down * 1.2f;
                bulb.type = LightType.Point;
                bulb.range = 9f;
                bulb.intensity = 7f;
                bulb.color = new Color(1f, 0.85f, 0.65f);
                bulb.shadows = LightShadows.None;
            }
            var cellMark = all.FirstOrDefault(t => t.name == "Monstruo_Celda");
            if (cellMark != null)
            {
                var cellLight = new GameObject("LuzCelda").AddComponent<Light>();
                cellLight.transform.SetParent(root, false);
                cellLight.transform.position = cellMark.position + Vector3.up * 2.7f;
                cellLight.type = LightType.Point;
                cellLight.range = 8f;
                cellLight.intensity = 6f;
                cellLight.color = new Color(0.7f, 0.85f, 1f);
                cellLight.shadows = LightShadows.None;

                // the creature in its cell: a copy of the model (no AI), pacing and staring into the camera
                var pacing = new GameObject("MonstruoCelda");
                pacing.transform.SetParent(root, false);
                pacing.transform.position = cellMark.position;
                var model = Object.Instantiate(monsterPrefab.transform.Find("Modelo").gameObject, pacing.transform);
                model.name = "Modelo";
                // keeps the model's own local turn inside the prefab (180°): the pivot faces where it walks
                var walker = pacing.AddComponent<CctvMonster>();
                walker.animator = model.GetComponent<Animator>();
                walker.watchedFrom = cellCam;
                walker.feed = cameras.FindIndex(c => c.transform == cellCam);
            }

            string matPath = CctvDir + "CCTV_Pantalla.mat";
            AssetDatabase.DeleteAsset(matPath);
            var mat = new Material(Shader.Find("TheLastNight/CCTV"));
            mat.SetTexture("_MainTex", cameras[0].targetTexture);
            AssetDatabase.CreateAsset(mat, matPath);
            var feeds = new int[screens.Length];
            for (int i = 0; i < screens.Length; i++)
            {
                screens[i].sharedMaterial = mat;
                screens[i].shadowCastingMode = ShadowCastingMode.Off;
                feeds[i] = i % 5 == 4 ? -1 : i % cameras.Count;
            }
            var system = root.gameObject.AddComponent<CctvSystem>();
            system.cameras = cameras.ToArray();
            system.screens = screens;
            system.feedOfScreen = feeds;
            system.lamp = lamp;
            system.sheet = all.FirstOrDefault(t => t.name == "CCTV_Sabana");
            system.lampLight = bulb;
            Debug.Log($"[SceneBuilder] CCTV: {cameras.Count} cámaras, {screens.Length} pantallas");
        }

        static void SetupDoor(Transform t, string name)
        {
            var door = t.gameObject.AddComponent<Door>();
            int lockAt = name.IndexOf("__LLAVE_");
            if (lockAt >= 0)
                door.keyId = name.Substring(lockAt + "__LLAVE_".Length);
            door.isExit = name.StartsWith("Reja__");
            // the demo keeps the basement (the two doors at the foot of the service stair) and the mausoleum's
            // underground closed: you can go down the steps, but not through
            Vector3 p = t.position;
            if (name.StartsWith("Puerta__Sotano_") && p.x > 20.5f && p.x < 25.5f && p.z > 12.4f && p.z < 21.6f)
                door.demoArea = "sotano";
            else if (name.StartsWith("Puerta__Mausoleo"))
                door.demoArea = "cripta";
            t.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            if (door.keyId != null || door.demoArea != null)
            {
                var mesh = t.GetComponent<MeshFilter>().sharedMesh;
                var obstacle = t.gameObject.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.center = mesh.bounds.center;
                obstacle.size = mesh.bounds.size + new Vector3(0.1f, 0.1f, 0.1f);
                obstacle.carving = true;
                obstacle.enabled = door.keyId != null;   // demo doors: Door turns it on in the demo
            }
        }

        /// <summary>
        /// Small pickups get a generous trigger box around their actual mesh (at least 30 x 22 x 30 cm, a little
        /// taller than the object) instead of their tiny mesh collider: easy to point at from any side.
        /// </summary>
        static GameObject PickupCollider(Transform t)
        {
            foreach (var c in t.GetComponents<Collider>())
                Object.DestroyImmediate(c);
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            bool any = false;
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null)
                    continue;
                var b = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)   // corners into the pickup's local space
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = t.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                    else bounds.Encapsulate(p);
                }
            }
            if (!any)
                bounds = new Bounds(new Vector3(0f, 0.05f, 0f), new Vector3(0.2f, 0.1f, 0.2f));
            var size = bounds.size + new Vector3(0.1f, 0.12f, 0.1f);
            size = Vector3.Max(size, new Vector3(0.3f, 0.22f, 0.3f));
            var box = t.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center + new Vector3(0f, (size.y - bounds.size.y) * 0.5f - 0.02f, 0f);   // grow upwards, not into the table
            box.size = size;
            box.isTrigger = true;
            return t.gameObject;
        }

        static void SetupHidingSpot(Transform t, string id, Transform[] all)
        {
            var spot = t.gameObject.AddComponent<HidingSpot>();
            spot.exitPoint = all.FirstOrDefault(x => x.name == "Salida__" + id);
            spot.underBed = id.StartsWith("C");
        }

        static void MansionScreenshots(string dir)
        {
            Directory.CreateDirectory(dir);
            var player = GameObject.Find("Jugador");
            var monster = GameObject.Find("Monstruo");
            var cam = player.GetComponentInChildren<Camera>();
            var clip = AssetDatabase.LoadAllAssetRepresentationsAtPath(MonsterFbx).OfType<AnimationClip>().First(c => c.name == "Caminar2");
            clip.SampleAnimation(monster.GetComponentInChildren<Animator>().gameObject, 0.4f);
            Shot(cam, Path.Combine(dir, "mansion_jugador.png"));

            var extra = new GameObject("ShotCam").AddComponent<Camera>();
            extra.CopyFrom(cam);
            extra.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            extra.fieldOfView = 70f;
            var fill = new GameObject("ShotFill").AddComponent<Light>();
            fill.type = LightType.Point; fill.range = 14f; fill.intensity = 4f;

            // Blender (x, y, z) shows up in Unity as (x, z, y)
            void View(string file, Vector3 eye, Vector3 at)
            {
                extra.transform.position = eye;
                extra.transform.LookAt(at);
                fill.transform.position = eye + Vector3.up * 0.4f;
                Shot(extra, Path.Combine(dir, file));
            }
            View("mansion_exterior.png", new Vector3(55f, 20f, -45f), new Vector3(20f, 3f, 8f));
            View("mansion_vestibulo.png", new Vector3(20.5f, 1.7f, 0.6f), new Vector3(20.5f, 2.5f, 8f));
            View("mansion_escalera_servicio.png", new Vector3(24f, 1.7f, 13.3f), new Vector3(21.5f, 1.2f, 16f));
            View("mansion_biblioteca.png", new Vector3(26f, 1.7f, 9.3f), new Vector3(36f, 1f, 2f));
            Vector3 m = monster.transform.position;
            View("mansion_monstruo.png", m + new Vector3(-6f, 1.8f, 0.2f), m + Vector3.up * 1.2f);   // down the hall
            Debug.Log($"[SceneBuilder] monster at {m}, player at {player.transform.position}");
        }
    }
}
