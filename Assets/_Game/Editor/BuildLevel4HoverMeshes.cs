// Historical/developer-only tool: intentionally has no MenuItem registration.
// See Docs/Engineering/Editor-Tools.md before invoking it.
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BuildLevel4HoverMeshes
{
    public static void Build()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.name != "Level_4") throw new System.InvalidOperationException("Open Level_4 before building hover meshes.");
        const string folder = "Assets/_Game/Art/Interaction/Level4HoverMeshes";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "Level4HoverMeshes");
        var generated = new Dictionary<Mesh, Mesh>();
        var targets = Object.FindObjectsByType<TabletopTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(t => t.gameObject.scene == scene && t.gameObject.activeInHierarchy).ToArray();
        foreach (var target in targets)
        {
            target.outlineMeshes = new Mesh[target.renderers.Length];
            for (int i = 0; i < target.renderers.Length; i++)
            {
                var source = target.renderers[i]?.GetComponent<MeshFilter>()?.sharedMesh;
                if (source == null) continue;
                if (!generated.TryGetValue(source, out var smooth))
                {
                    var path = folder + "/Outline_" + generated.Count.ToString("D2") + ".asset";
                    smooth = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (smooth == null)
                    {
                        smooth = MakeSmoothCopy(source);
                        AssetDatabase.CreateAsset(smooth, path);
                    }
                    else
                    {
                        var updated = MakeSmoothCopy(source);
                        EditorUtility.CopySerialized(updated, smooth);
                        Object.DestroyImmediate(updated);
                        EditorUtility.SetDirty(smooth);
                    }
                    generated.Add(source, smooth);
                }
                target.outlineMeshes[i] = smooth;
            }
            EditorUtility.SetDirty(target);
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Level 4 hover: {targets.Length} targets, {generated.Count} outline meshes.");
    }

    static Mesh MakeSmoothCopy(Mesh source)
    {
        using var dataArray = MeshUtility.AcquireReadOnlyMeshData(source);
        var data = dataArray[0];
        using var positions = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
        using var normals = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
        data.GetVertices(positions);
        data.GetNormals(normals);
        var sums = new Dictionary<Vector3, Vector3>();
        for (int i = 0; i < positions.Length; i++)
            sums[positions[i]] = sums.TryGetValue(positions[i], out var n) ? n + normals[i] : normals[i];
        var smoothNormals = new Vector3[positions.Length];
        for (int i = 0; i < smoothNormals.Length; i++)
            smoothNormals[i] = sums[positions[i]].normalized;
        var mesh = new Mesh { name = source.name + " smooth hover" };
        mesh.indexFormat = source.indexFormat;
        mesh.vertices = positions.ToArray();
        mesh.normals = smoothNormals;
        mesh.subMeshCount = data.subMeshCount;
        for (int submesh = 0; submesh < data.subMeshCount; submesh++)
        {
            using var indices = new NativeArray<int>(data.GetSubMesh(submesh).indexCount, Allocator.Temp);
            data.GetIndices(indices, submesh, true);
            mesh.SetTriangles(indices.ToArray(), submesh);
        }
        mesh.bounds = source.bounds;
        return mesh;
    }
}
