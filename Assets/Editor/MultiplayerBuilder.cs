using System.IO;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastNight.EditorTools
{
    /// <summary>
    /// Builds the co-op player prefab, Resources/Red/Avatar: what the OTHER players see of you (NetAvatar).
    /// The body is the Mixamo protagonist (Assets/Models/Protagonista, Humanoid) with a lamp in the right hand,
    /// animated by Resources/Red/Avatar.controller: standing (still / walk / run by speed), crouching (still /
    /// walk) and caught by the creature. The network parts are NetworkObject + an owner-authoritative
    /// NetworkTransform (position and heading only); NetAvatar drives the animator on every computer.
    /// Like the scenes, it is generated: change it here, never by hand.
    /// Batch: Unity -batchmode -quit -projectPath . -executeMethod TheLastNight.EditorTools.MultiplayerBuilder.BuildAvatar
    /// </summary>
    public static class MultiplayerBuilder
    {
        const string Folder = "Assets/Resources/Red";
        const string PrefabPath = Folder + "/Avatar.prefab";
        const string ControllerPath = Folder + "/Avatar.controller";
        const string Model = ProtagonistImport.Folder + "Protagonista.fbx";

        [MenuItem("TheLastNight/Armar prefab de multijugador")]
        public static void BuildAvatar()
        {
            Directory.CreateDirectory(Folder);
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            if (modelAsset == null)
            {
                Debug.LogError($"[Multijugador] falta {Model} (Tools/Blender/mixamo_import.py)");
                return;
            }
            ExtractTextures();
            LinkMaterials();
            var controller = BuildController();

            var root = new GameObject("Avatar");
            var body = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            PrefabUtility.UnpackPrefabInstance(body, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            body.name = "Cuerpo";
            body.transform.SetParent(root.transform, false);
            foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                r.updateWhenOffscreen = false;
            }
            var animator = body.GetComponent<Animator>() ?? body.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            // the lamp in the right hand, pointing where the player looks
            var hand = animator.avatar != null && animator.avatar.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            var holder = new GameObject("Linterna").transform;
            holder.SetParent(hand != null ? hand : root.transform, false);
            if (hand != null)
            {
                holder.localPosition = new Vector3(0f, 0.08f, 0.03f) / hand.lossyScale.x;
                holder.localScale = Vector3.one / hand.lossyScale.x;
            }
            else
                holder.localPosition = new Vector3(0.24f, 1.12f, 0.28f);
            var case_ = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            case_.name = "Cuerpo de la linterna";
            Object.DestroyImmediate(case_.GetComponent<Collider>());
            case_.transform.SetParent(holder, false);
            case_.transform.localScale = new Vector3(0.04f, 0.09f, 0.04f);
            case_.GetComponent<Renderer>().sharedMaterial = Material(Folder + "/AvatarLinterna.mat", new Color(0.12f, 0.12f, 0.12f));
            var lampGo = new GameObject("Luz");
            lampGo.transform.SetParent(root.transform, false);   // aimed by NetAvatar along the body's heading
            lampGo.transform.localPosition = new Vector3(0.25f, 1.15f, 0.35f);
            lampGo.transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
            var lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Spot;
            lamp.spotAngle = 48f;
            lamp.range = 14f;
            lamp.intensity = 6f;
            lamp.color = new Color(1f, 0.93f, 0.8f);
            lamp.shadows = LightShadows.None;   // other players' lamps stay cheap

            root.AddComponent<NetworkObject>();
            var nt = root.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            nt.SyncRotAngleX = false;
            nt.SyncRotAngleZ = false;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            nt.Interpolate = true;
            var avatar = root.AddComponent<NetAvatar>();
            avatar.lamp = lamp;
            avatar.lampHolder = holder;
            avatar.animator = animator;
            avatar.walkSpeed = 2.2f;
            avatar.runSpeed = 4.5f;
            avatar.crouchSpeed = 1.1f;

            bool human = animator.avatar != null && animator.avatar.isHuman;
            string handName = hand != null ? hand.name : "-";
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Debug.Log($"[Multijugador] {PrefabPath} listo: personaje {modelAsset.name}, humanoide {human}, " +
                      $"mano {handName}, NetworkObject {saved.GetComponent<NetworkObject>().PrefabIdHash}");
        }

        /// <summary>
        /// Mixamo embeds the textures in the FBX; URP only links them to the materials once they are files of their
        /// own: extract them next to the model (once) and re-import it.
        /// </summary>
        static void ExtractTextures()
        {
            string dir = ProtagonistImport.Folder + "Texturas";
            if (Directory.Exists(dir) && Directory.GetFiles(dir, "*.png").Length + Directory.GetFiles(dir, "*.jpg").Length > 0)
                return;
            Directory.CreateDirectory(dir);
            var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
            bool ok = importer.ExtractTextures(dir);
            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset(Model, ImportAssetOptions.ForceUpdate);
            Debug.Log($"[Multijugador] texturas extraídas: {ok} ({Directory.GetFiles(dir).Length / 2} archivos)");
        }

        /// <summary>
        /// The model comes with two untextured materials (Ch31_body: skin and clothes; Ch31_hair: hair and lashes).
        /// Make URP materials from the extracted textures and have the importer use them instead.
        /// </summary>
        static void LinkMaterials()
        {
            string tex = ProtagonistImport.Folder + "Texturas/", dir = ProtagonistImport.Folder + "Materiales";
            Directory.CreateDirectory(dir);
            var body = TexturedMaterial(dir + "/Cuerpo.mat", tex + "Ch31_1001_Diffuse.png", tex + "Ch31_1001_Normal.png", false);
            var hair = TexturedMaterial(dir + "/Pelo.mat", tex + "Ch31_1002_Diffuse.png", null, true);
            var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Ch31_body"), body);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Ch31_hair"), hair);
            importer.SaveAndReimport();
        }

        static Material TexturedMaterial(string path, string baseMap, string normalMap, bool cutout)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(baseMap));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.22f);
            if (normalMap != null)
            {
                mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalMap));
                mat.EnableKeyword("_NORMALMAP");
            }
            if (cutout)   // hair cards: cut where the texture is transparent, seen from both sides
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.45f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetFloat("_Cull", 0f);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static AnimationClip Clip(string name)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(ProtagonistImport.Folder + name + ".fbx")
                .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null)
                Debug.LogWarning($"[Multijugador] falta la animación {name}.fbx");
            return clip;
        }

        /// <summary>Speed (m/s), Crouch (bool), Caught (trigger).</summary>
        static AnimatorController BuildController()
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Caught", AnimatorControllerParameterType.Trigger);
            var sm = ac.layers[0].stateMachine;

            var still = Clip("Quieto");
            var walk = Clip("Caminar");
            var run = Clip("Correr");
            var crouchStill = Clip("AgachadoQuieto");
            var crouchWalk = Clip("AgachadoCaminar");
            var caught = Clip("Atrapado");

            // standing: still -> walk (2.2 m/s) -> run (4.5 m/s)
            var standing = sm.AddState("De pie");
            var standTree = new BlendTree { name = "De pie", blendParameter = "Speed", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(standTree, ac);
            if (still != null) standTree.AddChild(still, 0f);
            else standTree.AddChild(walk, 0f);            // no idle downloaded yet: a slow walk in place
            standTree.AddChild(walk, 2.2f);
            standTree.AddChild(run, 4.5f);
            if (still == null)
            {
                var kids = standTree.children;
                kids[0].timeScale = 0.15f;
                standTree.children = kids;
            }
            standing.motion = standTree;
            sm.defaultState = standing;

            // crouching: still -> walk (1.1 m/s)
            var crouching = sm.AddState("Agachado");
            var crouchTree = new BlendTree { name = "Agachado", blendParameter = "Speed", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(crouchTree, ac);
            crouchTree.AddChild(crouchStill, 0f);
            crouchTree.AddChild(crouchWalk, 1.1f);
            crouching.motion = crouchTree;

            var down = standing.AddTransition(crouching);
            down.AddCondition(AnimatorConditionMode.If, 0f, "Crouch");
            down.hasExitTime = false; down.duration = 0.2f;
            var up = crouching.AddTransition(standing);
            up.AddCondition(AnimatorConditionMode.IfNot, 0f, "Crouch");
            up.hasExitTime = false; up.duration = 0.2f;

            if (caught != null)
            {
                var grabbed = sm.AddState("Atrapado");
                grabbed.motion = caught;
                var any = sm.AddAnyStateTransition(grabbed);
                any.AddCondition(AnimatorConditionMode.If, 0f, "Caught");
                any.hasExitTime = false; any.duration = 0.1f;
                any.canTransitionToSelf = false;
                var back = grabbed.AddTransition(standing);   // then up again (in the cell, co-op)
                back.hasExitTime = true; back.exitTime = 1f; back.duration = 0.4f;
            }
            EditorUtility.SetDirty(ac);
            return ac;
        }

        static Material Material(string path, Color color)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.3f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
