using System.IO;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheLastNight.EditorTools
{
    /// <summary>
    /// Builds the co-op player prefab, Resources/Red/Avatar: what the OTHER players see of you (NetAvatar).
    /// A placeholder body (coat, head, a lamp in the hand) until the protagonist's model exists; the network
    /// parts are NetworkObject + an owner-authoritative NetworkTransform (position and heading only).
    /// Like the scenes, it is generated: change it here, never by hand.
    /// Batch: Unity -batchmode -quit -projectPath . -executeMethod TheLastNight.EditorTools.MultiplayerBuilder.BuildAvatar
    /// </summary>
    public static class MultiplayerBuilder
    {
        const string Folder = "Assets/Resources/Red";
        const string PrefabPath = Folder + "/Avatar.prefab";

        [MenuItem("TheLastNight/Armar prefab de multijugador")]
        public static void BuildAvatar()
        {
            Directory.CreateDirectory(Folder);
            var coat = Material(Folder + "/AvatarAbrigo.mat", new Color(0.13f, 0.12f, 0.11f));
            var skin = Material(Folder + "/AvatarPiel.mat", new Color(0.62f, 0.5f, 0.42f));

            var root = new GameObject("Avatar");
            var body = Part(root, PrimitiveType.Capsule, "Cuerpo", new Vector3(0f, 0.75f, 0f), new Vector3(0.48f, 0.72f, 0.36f), coat);
            Part(root, PrimitiveType.Sphere, "Cabeza", new Vector3(0f, 1.62f, 0f), new Vector3(0.24f, 0.27f, 0.25f), skin);
            Part(root, PrimitiveType.Cube, "Linterna", new Vector3(0.24f, 1.12f, 0.28f), new Vector3(0.05f, 0.05f, 0.2f), coat);
            var lampGo = new GameObject("Luz");
            lampGo.transform.SetParent(root.transform, false);
            lampGo.transform.localPosition = new Vector3(0.24f, 1.12f, 0.4f);
            lampGo.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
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

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Debug.Log($"[Multijugador] {PrefabPath} listo (NetworkObject {saved.GetComponent<NetworkObject>().PrefabIdHash})");
        }

        static GameObject Part(GameObject root, PrimitiveType type, string name, Vector3 at, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());   // players don't collide yet (phase 2+)
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = at;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.On;
            return go;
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
            mat.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
