using System.Linq;
using UnityEditor;

namespace TheLastNight.EditorTools
{
    /// <summary>
    /// Import settings for the Mixamo protagonist (Assets/Models/Protagonista, made by Tools/Blender/mixamo_import.py):
    /// everything is a Humanoid, so the animations (skeleton-only files) play on the character. Walking, running and
    /// crouching loop; the root stays in place (the game moves the player, the animation must not).
    /// </summary>
    public class ProtagonistImport : AssetPostprocessor
    {
        public const string Folder = "Assets/Models/Protagonista/";
        static readonly string[] Looping = { "Quieto", "Caminar", "Correr", "AgachadoQuieto", "AgachadoCaminar" };

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder))
                return;
            var model = (ModelImporter)assetImporter;
            model.animationType = ModelImporterAnimationType.Human;
            model.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            bool character = assetPath.EndsWith("/Protagonista.fbx");
            model.importAnimation = !character;
            model.importBlendShapes = character;
            model.importCameras = model.importLights = false;
        }

        /// <summary>Its textures: 2K is plenty for a body only the other players see; the normal map is one.</summary>
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder))
                return;
            var tex = (TextureImporter)assetImporter;
            tex.maxTextureSize = 2048;
            if (assetPath.Contains("_Normal"))
                tex.textureType = TextureImporterType.NormalMap;
        }

        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(Folder) || assetPath.EndsWith("/Protagonista.fbx"))
                return;
            var model = (ModelImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            var clips = model.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.name = name;
                c.loopTime = Looping.Contains(name);
                c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = true;   // bake root motion into the pose
                c.keepOriginalOrientation = c.keepOriginalPositionY = c.keepOriginalPositionXZ = true;
            }
            model.clipAnimations = clips;
        }
    }
}
