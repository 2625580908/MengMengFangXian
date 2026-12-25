using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CuteDefense.EditorXR
{
    // Explicit build-warning review; never saves or changes scene contents.
    public static class Chapter1SceneChecks
    {
        public static void Run()
        {
            Chapter1OpenXRSetup.Verify();
            var lines = new System.Collections.Generic.List<string>();
            foreach (var entry in EditorBuildSettings.scenes.Where(s => s.enabled))
            {
                var scene = EditorSceneManager.OpenScene(entry.path);
                var transforms = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
                foreach (var t in transforms)
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) != 0)
                        throw new InvalidOperationException("Missing script in enabled scene " + entry.path + ": " + t.name);
                lines.Add(entry.path + ": " + transforms.Length + " objects; missing scripts=0");
            }
            if (lines.Count != 6) throw new InvalidOperationException("Expected six enabled scenes");
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/chapter1-development-20261022"));
            File.WriteAllLines(Path.Combine(folder, "enabled-scenes-missing-script-check.txt"), lines);
            Debug.Log("CH1_SCENES_PASS: six enabled scenes, no missing scripts; package Resources warnings are separately retained");
        }
    }
}
