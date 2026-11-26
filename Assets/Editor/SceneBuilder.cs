using System;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace TheLastNight.EditorTools
{
    /// <summary>
    /// Builds Assets/Scenes/Casa.unity from the Blender exports: URP materials, monster animator + prefab,
    /// night lighting, post-processing, NavMesh, first-person player and the monster AI.
    /// Batch: Unity -batchmode -projectPath . -executeMethod TheLastNight.EditorTools.SceneBuilder.Build [-shotDir dir]
    /// </summary>
    public static partial class SceneBuilder
    {
        const string CasaFbx = "Assets/Models/Casa/Casa.fbx";
        const string CasaJson = "Assets/Models/Casa/casa_materiales.json";
        const string CasaTextures = "Assets/Models/Casa/Texturas/";
        const string CasaMaterials = "Assets/Models/Casa/Materiales/";
        const string MonsterDir = "Assets/Models/Monster/";
        const string MonsterFbx = MonsterDir + "Monstruo.fbx";
        const string MonsterTexPrefix = MonsterDir + "horrific-creature-3d-model-rozvyvsrzsu_Material_01_";
        const string ControllerPath = "Assets/Animations/Monstruo.controller";
        const string PrefabPath = "Assets/Prefabs/Monstruo.prefab";
        const string ScenePath = "Assets/Scenes/Casa.unity";
        const string NavMeshPath = "Assets/Scenes/Casa_NavMesh.asset";
        const string VolumePath = "Assets/Settings/Casa_PostProceso.asset";

        // The Blender model is 1.0 m tall; everything distance-based on the monster scales with this
        const float MonsterScale = 2.5f;
        // Ground speed (at 1 m scale) at which each in-place cycle's feet don't slide
        static readonly (string clip, float speed)[] FourLegs = { ("Quieto4", 0f), ("Caminar4", 0.35f), ("Correr4", 2.1f) };
        static readonly (string clip, float speed)[] TwoLegs = { ("Quieto4", 0f), ("Caminar2", 0.36f), ("Correr2", 2.0f) };

        static readonly string[] NoCollider = { "Flor_", "Tallos", "Pasto_Mechones", "Arbol_Copa", "Puertas", "cortina", "_agua" };
        static readonly string[] FlickeringLights = { "Pasillo_PB", "Cocina", "Sot_Almacen_N", "Bano_PP" };

        [Serializable] class MatInfo { public string name, color, normal, ms; public float[] baseColor, emission; public float smoothness; }
        [Serializable] class LightInfo { public string name; public float[] color; public float energy; }
        [Serializable] class CasaData { public MatInfo[] materials; public LightInfo[] lights; }

        [MenuItem("TheLastNight/Armar escena Casa")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            foreach (var dir in new[] { "Assets/Animations", "Assets/Prefabs", CasaMaterials.TrimEnd('/') })
                Directory.CreateDirectory(dir);

            var data = JsonUtility.FromJson<CasaData>(File.ReadAllText(CasaJson));
            ConfigureTextures();
            ConfigureNavMeshAgent();
            ConfigureBuilding(CasaFbx, data);
            var controller = BuildAnimator(ConfigureMonster());
            var prefab = BuildMonsterPrefab(controller);
            BuildScene(data, prefab);

            string shotDir = Arg("-shotDir");
            if (shotDir != null)
                Screenshots(shotDir);
            Debug.Log("[SceneBuilder] Escena lista: " + ScenePath);
        }

        // ------------------------------------------------------------------ assets
        static void ConfigureTextures()
        {
            var paths = Directory.GetFiles(CasaTextures).Where(p => !p.EndsWith(".meta")).Select(p => p.Replace('\\', '/')).ToList();
            paths.Add(MonsterTexPrefix + "BaseColor.png");
            paths.Add(MonsterTexPrefix + "Normal.png");
            paths.Add(MonsterDir + "Monstruo_MetallicSmoothness.png");
            foreach (var path in paths)
            {
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti))
                    continue;
                bool normal = path.Contains("_NormalGL") || path.EndsWith("_Normal.png");
                bool linear = path.Contains("_MS.") || path.Contains("MetallicSmoothness");
                bool dirty = false;
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (linear && ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }
                if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; dirty = true; }
                if (dirty)
                    ti.SaveAndReimport();
            }
        }

        static Material LitMaterial(string path)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            return m;
        }

        static void SetMaps(Material m, Texture color, Texture normal, Texture metallicSmoothness, Color tint, float smoothness)
        {
            m.SetTexture("_BaseMap", color);
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BumpMap", normal);
            m.SetTexture("_MetallicGlossMap", metallicSmoothness);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            if (normal != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            if (metallicSmoothness != null) m.EnableKeyword("_METALLICSPECGLOSSMAP"); else m.DisableKeyword("_METALLICSPECGLOSSMAP");
        }

        static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
        }

        /// <summary>URP materials from the export JSON (shared folder) remapped onto a building FBX.</summary>
        static void ConfigureBuilding(string fbx, CasaData data)
        {
            Texture Tex(string file) => string.IsNullOrEmpty(file) ? null : AssetDatabase.LoadAssetAtPath<Texture>(CasaTextures + file);
            var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
            foreach (var info in data.materials)
            {
                var m = LitMaterial(CasaMaterials + info.name + ".mat");
                var c = info.baseColor;
                SetMaps(m, Tex(info.color), Tex(info.normal), Tex(info.ms), new Color(c[0], c[1], c[2], c[3]), info.smoothness);
                if (c[3] < 0.99f)
                    MakeTransparent(m);
                if (info.emission != null && info.emission.Length == 3)
                {
                    m.SetColor("_EmissionColor", new Color(info.emission[0], info.emission[1], info.emission[2]));
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                if (new[] { "Flor", "Hierba", "Tallo", "Cortina", "Follaje" }.Any(info.name.Contains))
                    m.SetFloat("_Cull", (float)CullMode.Off);
                EditorUtility.SetDirty(m);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), info.name), m);
            }
            importer.bakeAxisConversion = true;
            importer.addCollider = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.SaveAndReimport();
        }

        static AnimationClip[] ConfigureMonster()
        {
            var m = LitMaterial(MonsterDir + "Monstruo.mat");
            SetMaps(m,
                AssetDatabase.LoadAssetAtPath<Texture>(MonsterTexPrefix + "BaseColor.png"),
                AssetDatabase.LoadAssetAtPath<Texture>(MonsterTexPrefix + "Normal.png"),
                AssetDatabase.LoadAssetAtPath<Texture>(MonsterDir + "Monstruo_MetallicSmoothness.png"),
                Color.white, 1f);
            EditorUtility.SetDirty(m);

            var importer = (ModelImporter)AssetImporter.GetAtPath(MonsterFbx);
            importer.bakeAxisConversion = true;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            foreach (var embedded in AssetDatabase.LoadAllAssetRepresentationsAtPath(MonsterFbx).OfType<Material>())
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(embedded), m);

            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                int bar = clip.name.LastIndexOf('|');
                if (bar >= 0)
                    clip.name = clip.name.Substring(bar + 1);
                clip.loopTime = !clip.name.StartsWith("Salto") && !clip.name.StartsWith("Matar");
                if (clip.loopTime)
                    clip.lastFrame -= 1;  // last baked frame repeats the first one
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            var result = AssetDatabase.LoadAllAssetRepresentationsAtPath(MonsterFbx).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToArray();
            Debug.Log("[SceneBuilder] Clips: " + string.Join(", ", result.Select(c => $"{c.name} ({c.length:0.00}s)")));
            return result;
        }

        static AnimatorController BuildAnimator(AnimationClip[] clips)
        {
            AnimationClip Clip(string n) => clips.First(c => c.name == n);
            AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Velocidad", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Bipedo", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Saltar", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Matar", AnimatorControllerParameterType.Trigger);
            var sm = ctrl.layers[0].stateMachine;

            AnimatorState Locomotion(string name, params (string clip, float speed)[] motions)
            {
                var state = ctrl.CreateBlendTreeInController(name, out var tree, 0);
                tree.blendParameter = "Velocidad";
                tree.useAutomaticThresholds = false;
                foreach (var (clip, speed) in motions)
                    tree.AddChild(Clip(clip), speed * MonsterScale);
                return state;
            }
            var four = Locomotion("Cuatro patas", FourLegs);
            var two = Locomotion("Dos patas", TwoLegs);
            sm.defaultState = four;

            var toTwo = four.AddTransition(two);
            toTwo.AddCondition(AnimatorConditionMode.If, 0, "Bipedo");
            toTwo.hasExitTime = false; toTwo.duration = 0.35f;
            var toFour = two.AddTransition(four);
            toFour.AddCondition(AnimatorConditionMode.IfNot, 0, "Bipedo");
            toFour.hasExitTime = false; toFour.duration = 0.25f;

            var jump = sm.AddState("Salto");
            jump.motion = Clip("Salto");
            var anyJump = sm.AddAnyStateTransition(jump);
            anyJump.AddCondition(AnimatorConditionMode.If, 0, "Saltar");
            anyJump.hasExitTime = false; anyJump.duration = 0.1f; anyJump.canTransitionToSelf = false;
            var land = jump.AddTransition(four);
            land.hasExitTime = true; land.exitTime = 0.9f; land.duration = 0.2f;

            // the kill (MonsterAI.Kill): from anything, once, and it stays on its last frame
            var kill = sm.AddState("Matar");
            kill.motion = Clip("Matar");
            var anyKill = sm.AddAnyStateTransition(kill);
            anyKill.AddCondition(AnimatorConditionMode.If, 0, "Matar");
            anyKill.hasExitTime = false; anyKill.duration = 0.12f; anyKill.canTransitionToSelf = false;

            AssetDatabase.SaveAssets();
            return ctrl;
        }

        static Transform FindDeep(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        static GameObject BuildMonsterPrefab(AnimatorController controller)
        {
            var root = new GameObject("Monstruo");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MonsterFbx));
            model.name = "Modelo";
            model.transform.SetParent(root.transform, false);

            // The rig faces an axis in Blender; snap the head-hips direction to the nearest 90° so it faces +Z
            var head = FindDeep(model.transform, "Head");
            var hips = FindDeep(model.transform, "Hips");
            Vector3 facing = head.position - hips.position;
            facing.y = 0f;
            float yaw = Mathf.Round(Vector3.SignedAngle(facing, Vector3.forward, Vector3.up) / 90f) * 90f;
            model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * model.transform.localRotation;

            var animator = model.GetComponent<Animator>();
            if (animator == null)
                animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            root.AddComponent<NavMeshAgent>();
            root.AddComponent<MonsterAI>().animator = animator;
            ApplyMonsterSize(root);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void ApplyMonsterSize(GameObject root)
        {
            float s = MonsterScale;
            root.transform.Find("Modelo").localScale = Vector3.one * s;

            var agent = root.GetComponent<NavMeshAgent>();
            agent.radius = 0.3f * s;
            agent.height = 1.1f * s;
            agent.angularSpeed = 300f;
            agent.acceleration = 4f * s;
            agent.stoppingDistance = 0.6f * s;

            var ai = root.GetComponent<MonsterAI>();
            ai.standHeight = 1.0f * s;
            ai.eyeHeight = 0.8f * s;
            ai.catchDistance = 0.9f * s;
            ai.wanderSpeed = 0.36f * s;
            ai.searchSpeed = 2.0f;
            ai.chaseSpeed = 4.0f;
            ai.runCycleSpeed = 2.1f * s;
        }

        /// <summary>Re-applies MonsterScale to the existing prefab and animator without rebuilding the scene.</summary>
        [MenuItem("TheLastNight/Ajustar tamaño del monstruo")]
        public static void ResizeMonster()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            ApplyMonsterSize(root);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            PrefabUtility.UnloadPrefabContents(root);

            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            foreach (var child in ctrl.layers[0].stateMachine.states)
            {
                if (!(child.state.motion is BlendTree tree))
                    continue;
                var table = child.state.name == "Dos patas" ? TwoLegs : FourLegs;
                var motions = tree.children;
                for (int i = 0; i < motions.Length; i++)
                    motions[i].threshold = table.First(t => t.clip == motions[i].motion.name).speed * MonsterScale;
                tree.children = motions;
                EditorUtility.SetDirty(tree);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[SceneBuilder] Monstruo escalado x{MonsterScale} (~{MonsterScale:0.0} m)");
        }

        static void ConfigureNavMeshAgent()
        {
            // Default agent sized for this house: 0.9 m doorways need a thin agent
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset").FirstOrDefault();
            if (settings == null)
                return;
            var so = new SerializedObject(settings);
            var agent = so.FindProperty("m_Settings").GetArrayElementAtIndex(0);
            agent.FindPropertyRelative("agentRadius").floatValue = 0.25f;
            agent.FindPropertyRelative("agentHeight").floatValue = 1.2f;
            agent.FindPropertyRelative("agentClimb").floatValue = 0.35f;
            agent.FindPropertyRelative("agentSlope").floatValue = 45f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ scene
        static void BuildScene(CasaData data, GameObject monsterPrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var casa = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CasaFbx));
            casa.name = "Casa";
            foreach (var col in casa.GetComponentsInChildren<MeshCollider>())
                if (NoCollider.Any(col.name.Contains))
                    Object.DestroyImmediate(col);
            foreach (var t in casa.GetComponentsInChildren<Transform>())
                if (t.GetComponent<MeshRenderer>() != null)
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject,
                        StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

            // Interior bulbs on the Blender light markers
            foreach (var info in data.lights)
            {
                var marker = FindDeep(casa.transform, info.name);
                if (marker == null)
                    continue;
                var light = marker.gameObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(info.color[0], info.color[1], info.color[2]);
                light.intensity = info.energy / 20f;
                light.range = 6.5f;
                light.shadows = LightShadows.None;
                if (FlickeringLights.Any(info.name.Contains))
                    marker.gameObject.AddComponent<LightFlicker>();
            }

            var moon = new GameObject("Luna").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.55f, 0.65f, 1f);
            moon.intensity = 0.25f;
            moon.shadows = LightShadows.Soft;
            moon.transform.rotation = Quaternion.Euler(40f, -35f, 0f);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.035f, 0.04f, 0.055f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.045f;
            RenderSettings.fogColor = new Color(0.02f, 0.025f, 0.035f);
            RenderSettings.sun = moon;

            var volume = new GameObject("PostProceso").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = PostProfile();

            // NavMesh from the house colliders (built before the player/monster exist)
            var navGo = new GameObject("NavMesh");
            var surface = navGo.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            AssetDatabase.DeleteAsset(NavMeshPath);
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);

            var playerSpawn = FindDeep(casa.transform, "Spawn_Jugador");
            var center = FindDeep(casa.transform, "Centro_Casa");
            var player = BuildPlayer(playerSpawn.position, center.position);

            var monsterSpawn = FindDeep(casa.transform, "Spawn_Monstruo");
            var monster = (GameObject)PrefabUtility.InstantiatePrefab(monsterPrefab);
            monster.transform.position = monsterSpawn.position;
            monster.transform.rotation = Quaternion.LookRotation(Flat(playerSpawn.position - monsterSpawn.position));
            monster.GetComponent<MonsterAI>().target = player.transform;

            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward; }

        static GameObject BuildPlayer(Vector3 spawn, Vector3 lookAt)
        {
            var player = new GameObject("Jugador") { tag = "Player" };
            player.transform.position = spawn + Vector3.up * 0.1f;
            player.transform.rotation = Quaternion.LookRotation(Flat(lookAt - spawn));
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.875f, 0f);
            cc.stepOffset = 0.35f;

            var camGo = new GameObject("Camara") { tag = "MainCamera" };
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.012f, 0.02f);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;

            var lamp = new GameObject("Linterna").AddComponent<Light>();
            lamp.transform.SetParent(camGo.transform, false);
            lamp.transform.localPosition = new Vector3(0.15f, -0.1f, 0f);
            lamp.type = LightType.Spot;
            lamp.color = new Color(1f, 0.95f, 0.85f);
            lamp.intensity = 6f;
            lamp.range = 18f;
            lamp.spotAngle = 55f;
            lamp.innerSpotAngle = 25f;
            lamp.shadows = LightShadows.Soft;

            var fps = player.AddComponent<FirstPersonController>();
            fps.cameraPivot = camGo.transform;
            fps.flashlight = lamp;
            return player;
        }

        static VolumeProfile PostProfile()
        {
            AssetDatabase.DeleteAsset(VolumePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumePath);
            void Keep(VolumeComponent c) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, profile); }

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.42f);
            vignette.smoothness.Override(0.5f);
            Keep(vignette);
            var grain = profile.Add<FilmGrain>(true);
            grain.intensity.Override(0.35f);
            Keep(grain);
            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(-30f);
            color.contrast.Override(12f);
            color.colorFilter.Override(new Color(0.9f, 0.95f, 1f));
            Keep(color);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.6f);
            bloom.threshold.Override(1.1f);
            Keep(bloom);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            Keep(tone);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // ------------------------------------------------------------------ verification renders (batch mode)
        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        static void Screenshots(string dir)
        {
            Directory.CreateDirectory(dir);
            var player = GameObject.Find("Jugador");
            var monster = GameObject.Find("Monstruo");
            var cam = player.GetComponentInChildren<Camera>();
            var clip = AssetDatabase.LoadAllAssetRepresentationsAtPath(MonsterFbx).OfType<AnimationClip>().First(c => c.name == "Caminar4");
            clip.SampleAnimation(monster.GetComponentInChildren<Animator>().gameObject, 0.4f);

            Shot(cam, Path.Combine(dir, "unity_jugador.png"));

            var extra = new GameObject("ShotCam").AddComponent<Camera>();
            extra.CopyFrom(cam);
            extra.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var casa = GameObject.Find("Casa");
            var bounds = casa.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("PB_Muros")).Select(r => r.bounds).First();
            extra.transform.position = bounds.center + new Vector3(-14f, 12f, -14f);
            extra.transform.LookAt(bounds.center);
            Shot(extra, Path.Combine(dir, "unity_exterior.png"));

            var fill = new GameObject("ShotFill").AddComponent<Light>();
            fill.type = LightType.Point; fill.range = 6f; fill.intensity = 3f;
            Vector3 m = monster.transform.position;
            Vector3 front = monster.transform.forward;
            extra.transform.position = m + front * 2.2f + monster.transform.right * 1.2f + Vector3.up * 1.0f;
            extra.transform.LookAt(m + Vector3.up * 0.5f);
            fill.transform.position = extra.transform.position + Vector3.up * 0.5f;
            Shot(extra, Path.Combine(dir, "unity_monstruo.png"));
            Debug.Log($"[SceneBuilder] monster at {m}, forward {front}, player at {player.transform.position}");
        }

        static void Shot(Camera cam, string file)
        {
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
