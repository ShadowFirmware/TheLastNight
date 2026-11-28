using System.Collections.Generic;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace TheLastNight.EditorTools
{
    /// <summary>
    /// Adds the co-op mode's packages through the Package Manager, which picks the versions that go with this
    /// Unity: Netcode for GameObjects (sync), Multiplayer Services (room codes over Unity Relay + Lobby) and
    /// Multiplayer Play Mode (several players in one editor).
    /// Batch: Unity -batchmode -projectPath . -executeMethod TheLastNight.EditorTools.PackageInstaller.InstallMultiplayer
    /// (no -quit: it exits when the Package Manager is done).
    /// </summary>
    public static class PackageInstaller
    {
        static readonly string[] Multiplayer =
        {
            "com.unity.netcode.gameobjects",
            "com.unity.services.multiplayer",
            "com.unity.multiplayer.playmode",
            "com.unity.services.vivox",   // proximity voice chat
        };

        static AddAndRemoveRequest request;

        [MenuItem("TheLastNight/Instalar paquetes de multijugador")]
        public static void InstallMultiplayer()
        {
            request = Client.AddAndRemove(Multiplayer, null);
            EditorApplication.update += Wait;
        }

        static void Wait()
        {
            if (!request.IsCompleted)
                return;
            EditorApplication.update -= Wait;
            bool ok = request.Status == StatusCode.Success;
            if (ok)
                foreach (var p in request.Result)
                    Debug.Log($"[Paquetes] {p.name} {p.version}");
            else
                Debug.LogError("[Paquetes] falló: " + request.Error?.message);
            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
