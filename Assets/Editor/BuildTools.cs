using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TheLastNight.EditorTools
{
    /// <summary>
    /// Release builds for Windows: only the mansion scene, studio, version, icon and window settings.
    ///   Full game → Builds/Windows/TheLastNight.exe
    ///   Demo      → Builds/Demo/TheLastNight_Demo.exe (scripting define TLN_DEMO: see Edition / DemoMode;
    ///               its own product name, so its saves and settings don't mix with the full game's; Lucía's
    ///               voice files are left out of it)
    /// Upload the folder WITHOUT "*_BackUpThisFolder_ButDontShipItWithYourGame" (debug symbols, not for players).
    /// Batch: Unity -batchmode -projectPath . -executeMethod TheLastNight.EditorTools.BuildTools.BuildWindows -quit
    ///        (or BuildDemo)
    /// </summary>
    public static class BuildTools
    {
        const string Scene = "Assets/Scenes/Mansion.unity";
        const string Icon = "Assets/Art/Icono.png";
        public const string Company = "AXOLOTL";
        public const string Version = "1.0.0";
        const string Voices = "Assets/Resources/Voces";
        const string VoicesAside = "Builds/_VocesFueraDeLaDemo";   // outside Assets (Unity ignores it) and not Temp (wiped on exit)

        [MenuItem("TheLastNight/Compilar para Windows")]
        public static void BuildWindows() => Build(false);

        [MenuItem("TheLastNight/Compilar DEMO para Windows")]
        public static void BuildDemo() => Build(true);

        static void Build(bool demo)
        {
            string output = demo ? "Builds/Demo/TheLastNight_Demo.exe" : "Builds/Windows/TheLastNight.exe";
            PlayerSettings.companyName = Company;
            PlayerSettings.productName = demo ? "The Last Night Demo" : "The Last Night";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Icon);
            if (icon != null)
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);   // the default icon, every size
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) }
                .Concat(EditorBuildSettings.scenes.Where(s => s.path != Scene).Select(s => new EditorBuildSettingsScene(s.path, false)))
                .ToArray();

            // the demo ships without Lucía's voice: everything in Resources goes into a build, so her folder is
            // moved out of Assets for the demo build and always put back afterwards
            bool voicesOut = demo && Directory.Exists(Voices);
            if (voicesOut)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(VoicesAside));
                if (Directory.Exists(VoicesAside)) Directory.Delete(VoicesAside, true);
                Directory.Move(Voices, VoicesAside);
                File.Move(Voices + ".meta", VoicesAside + ".meta");
                AssetDatabase.Refresh();
            }
            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { Scene },
                    locationPathName = output,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None,
                    extraScriptingDefines = demo ? new[] { "TLN_DEMO" } : null,
                });
            }
            finally
            {
                if (voicesOut)
                {
                    Directory.Move(VoicesAside, Voices);
                    File.Move(VoicesAside + ".meta", Voices + ".meta");
                    AssetDatabase.Refresh();
                }
            }
            PlayerSettings.productName = "The Last Night";   // the editor stays the full game
            var s = report.summary;
            Debug.Log($"[Build] {(demo ? "DEMO " : "")}{s.result}: {s.totalErrors} errores, {s.totalWarnings} advertencias, {s.totalSize / (1024 * 1024)} MB, {s.totalTime.TotalSeconds:0}s → {output}");
            if (Application.isBatchMode)
                EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
