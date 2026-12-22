// Installs the packages the gameplay needs through the Package Manager API (no manual manifest edits).
// Menu: KU > Setup > Install Gameplay Packages
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace KU.EditorTools
{
    public static class KUPackageInstaller
    {
        static readonly string[] Packages = { "com.unity.cinemachine", "com.unity.ai.navigation" };
        static AddAndRemoveRequest request;

        [MenuItem("KU/Setup/Install Gameplay Packages")]
        public static void Install()
        {
            if (request != null && !request.IsCompleted) { Debug.Log("[KU] Package install already running..."); return; }
            Debug.Log("[KU] Installing: " + string.Join(", ", Packages));
            request = Client.AddAndRemove(packagesToAdd: Packages);
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if (request == null || !request.IsCompleted) return;
            EditorApplication.update -= Poll;
            if (request.Status == StatusCode.Success)
            {
                var names = request.Result.Where(p => Packages.Contains(p.name)).Select(p => $"{p.name}@{p.version}");
                Debug.Log("[KU] Packages installed: " + string.Join(", ", names));
                EditorUtility.DisplayDialog("KU", "Cinemachine and AI Navigation are installed.", "OK");
            }
            else
            {
                Debug.LogError("[KU] Package install failed: " + request.Error?.message);
            }
            request = null;
        }
    }
}
