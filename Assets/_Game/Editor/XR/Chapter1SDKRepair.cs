using System;
using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace CuteDefense.EditorXR
{
    // Explicit, user-approved replacement for the unavailable MCP package endpoint.
    public static class Chapter1SDKRepair
    {
        static AddRequest request;
        static double deadline;
        public static void AddCompositionLayers()
        {
            deadline = EditorApplication.timeSinceStartup + 240;
            request = Client.Add("com.unity.xr.compositionlayers");
            EditorApplication.update += Poll;
        }
        static void Poll()
        {
            if (!request.IsCompleted && EditorApplication.timeSinceStartup < deadline) return;
            EditorApplication.update -= Poll;
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/chapter1-development-20261022/sdk-review"));
            if (!request.IsCompleted || request.Status != StatusCode.Success)
            {
                string error = request.IsCompleted ? request.Error.message : "UPM request timed out";
                File.WriteAllText(Path.Combine(folder, "composition-install-error.txt"), error);
                Debug.LogError(error);
                EditorApplication.Exit(1);
                return;
            }
            File.WriteAllText(Path.Combine(folder, "composition-install.json"), JsonUtility.ToJson(request.Result, true));
            Debug.Log("CH1_COMPOSITION_INSTALLED " + request.Result.name + "@" + request.Result.version);
            EditorApplication.Exit(0);
        }
    }
}
