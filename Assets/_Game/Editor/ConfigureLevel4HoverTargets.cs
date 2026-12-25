// Historical/developer-only tool: intentionally has no MenuItem registration.
// See Docs/Engineering/Editor-Tools.md before invoking it.
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ConfigureLevel4HoverTargets
{
    public static void Refresh()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.name != "Level_4") throw new System.InvalidOperationException("Open Level_4 before refreshing hover targets.");
        var followers = Object.FindObjectsByType<TabletopTowerArtFollower>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var target in Object.FindObjectsByType<TabletopTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                     .Where(t => t.gameObject.scene == scene && t.gameObject.activeInHierarchy))
        {
            var art = followers.Where(f => f.target == target && f.gameObject.activeInHierarchy)
                .Select(f => f.GetComponent<MeshRenderer>()).Where(r => r != null).ToArray();
            target.renderers = (art.Length > 0 ? art : target.GetComponentsInChildren<MeshRenderer>(true))
                .Where(r => r.gameObject.activeInHierarchy && r.GetComponent<MeshFilter>()?.sharedMesh != null)
                .Cast<Renderer>().ToArray();
            EditorUtility.SetDirty(target);
        }
        BuildLevel4HoverMeshes.Build();
    }
}
