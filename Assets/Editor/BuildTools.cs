using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TheLastNight.EditorTools
{
    /// <summary>
    /// Release build for Windows: only the mansion scene, version and product info set, output in Builds/Windows.
    /// Batch: Unity -batchmode -projectPath . -executeMethod TheLastNight.EditorTools.BuildTools.BuildWindows -quit
    /// </summary>
    public static class BuildTools
    {
        const string Scene = "Assets/Scenes/Mansion.unity";
        const string Output = "Builds/Windows/TheLastNight.exe";

        [MenuItem("TheLastNight/Compilar para Windows")]
        public static void BuildWindows()
        {
            PlayerSettings.productName = "The Last Night";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) }
                .Concat(EditorBuildSettings.scenes.Where(s => s.path != Scene).Select(s => new EditorBuildSettingsScene(s.path, false)))
                .ToArray();

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log($"[Build] {s.result}: {s.totalErrors} errores, {s.totalWarnings} advertencias, {s.totalSize / (1024 * 1024)} MB, {s.totalTime.TotalSeconds:0}s → {Output}");
            if (Application.isBatchMode)
                EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
