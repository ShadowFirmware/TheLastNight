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
            var monsterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (monsterPrefab == null)
                monsterPrefab = BuildMonsterPrefab(BuildAnimator(ConfigureMonster()));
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
            Sys<HallucinationSystem>("HallucinationSystem").apparitionModel = monsterPrefab.transform.Find("Modelo").gameObject;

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

        /// <summary>Logs every key, hiding spot and floor that can't be walked to from the player spawn.</summary>
        static void CheckReachability(Vector3 from, GameObject mansion)
        {
            // pickups lie on tables: test the floor next to them, not the table top
            var pickups = mansion.GetComponentsInChildren<KeyPickup>().Cast<Component>()
                .Concat(mansion.GetComponentsInChildren<StoryItem>())
                .Concat(mansion.GetComponentsInChildren<ResourcePickup>())
                .Concat(mansion.GetComponentsInChildren<MusicBox>());
            var targets = pickups.Select(k => (k.name, k.transform.position + Vector3.down * 0.75f))
                .Concat(mansion.GetComponentsInChildren<HidingSpot>().Select(h => (h.name, h.exitPoint.position)))
                .Concat(new[] { ("Spawn_Monstruo", FindDeep(mansion.transform, "Spawn_Monstruo").position) })
                .Concat(new[] { ("Sotano", new Vector3(6f, -3.9f, 11.5f)), ("PrimerPiso", new Vector3(30f, 3.9f, 11.5f)),
                                ("Atico", new Vector3(10f, 7.8f, 12f)),
                                // service stair checkpoints (Unity x, height, Blender y)
                                ("PB_rellano_servicio", new Vector3(23f, 0f, 19.3f)), ("PP_pie_escalera", new Vector3(21.75f, 3.9f, 13.6f)),
                                ("PP_mitad_escalera", new Vector3(21.75f, 5.85f, 16f)), ("PP_rellano_servicio", new Vector3(23f, 3.9f, 19.3f)),
                                ("Atico_rellano", new Vector3(23f, 7.8f, 19.3f)), ("Atico_banda_este", new Vector3(23.2f, 7.8f, 14.5f)) })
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

        static void SetupDoor(Transform t, string name)
        {
            var door = t.gameObject.AddComponent<Door>();
            int lockAt = name.IndexOf("__LLAVE_");
            if (lockAt >= 0)
                door.keyId = name.Substring(lockAt + "__LLAVE_".Length);
            door.isExit = name.StartsWith("Reja__");
            t.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            if (door.keyId != null)
            {
                var mesh = t.GetComponent<MeshFilter>().sharedMesh;
                var obstacle = t.gameObject.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.center = mesh.bounds.center;
                obstacle.size = mesh.bounds.size + new Vector3(0.1f, 0.1f, 0.1f);
                obstacle.carving = true;
            }
        }

        /// <summary>Small pickups get a generous trigger box instead of their tiny mesh collider.</summary>
        static GameObject PickupCollider(Transform t)
        {
            foreach (var c in t.GetComponents<Collider>())
                Object.DestroyImmediate(c);
            var box = t.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.08f, 0f);
            box.size = new Vector3(0.4f, 0.25f, 0.4f);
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
            View("mansion_vestibulo.png", new Vector3(20f, 1.7f, 0.8f), new Vector3(19f, 3f, 9f));
            View("mansion_biblioteca.png", new Vector3(26f, 1.7f, 9.3f), new Vector3(36f, 1f, 2f));
            Vector3 m = monster.transform.position;
            View("mansion_monstruo.png", m + new Vector3(-6f, 1.8f, 0.2f), m + Vector3.up * 1.2f);   // down the hall
            Debug.Log($"[SceneBuilder] monster at {m}, player at {player.transform.position}");
        }
    }
}
