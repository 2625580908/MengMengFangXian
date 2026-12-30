using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Explicit reference inspection only: no MenuItem and no scene/asset saving.
public static class Level4ReferenceAudit
{
    [Serializable] class Row { public string path, asset, materials; public Vector3 position, rotation, scale, size; }
    [Serializable] class Report
    {
        public string scene;
        public Vector3 tablePosition, tableRotation, tableScale, boundsCenter, boundsSize;
        public int transforms, meshRenderers;
        public List<Row> models = new List<Row>();
        public List<string> towers = new List<string>(), mechanisms = new List<string>(), roads = new List<string>();
    }
    public static void Run()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) throw new InvalidOperationException("Omit -nographics for reference capture");
        var scene = EditorSceneManager.OpenScene("Assets/_Game/Scenes/PlayableLevels/Level_4.unity");
        var table = UnityEngine.Object.FindAnyObjectByType<TabletopLevel>();
        if (table == null) throw new InvalidOperationException("Original Level4 tabletop missing");
        var meshes = table.GetComponentsInChildren<Renderer>(true).Where(x => x.enabled && x.gameObject.activeInHierarchy &&
            (x is MeshRenderer || x is SkinnedMeshRenderer) && x.GetComponentInParent<Canvas>() == null).ToArray();
        if (meshes.Length == 0) throw new InvalidOperationException("No reference geometry");
        var bounds = meshes[0].bounds;
        foreach (var mesh in meshes.Skip(1)) bounds.Encapsulate(mesh.bounds);
        var report = new Report { scene = scene.path, tablePosition = table.transform.position,
            tableRotation = table.transform.eulerAngles, tableScale = table.transform.localScale,
            boundsCenter = bounds.center, boundsSize = bounds.size,
            transforms = table.GetComponentsInChildren<Transform>(true).Length, meshRenderers = meshes.Length };
        foreach (var mesh in meshes)
        {
            var filter = mesh.GetComponent<MeshFilter>();
            var asset = filter != null ? AssetDatabase.GetAssetPath(filter.sharedMesh) : AssetDatabase.GetAssetPath(((SkinnedMeshRenderer)mesh).sharedMesh);
            report.models.Add(new Row { path = PathOf(mesh.transform), asset = asset,
                materials = string.Join(" | ", mesh.sharedMaterials.Select(m => m == null ? "MISSING" : AssetDatabase.GetAssetPath(m) + " :: " + m.shader.name)),
                position = table.transform.InverseTransformPoint(mesh.transform.position), rotation = mesh.transform.localEulerAngles,
                scale = mesh.transform.lossyScale, size = mesh.bounds.size });
        }
        foreach (var tower in table.GetComponentsInChildren<TowerSlotBinding>(true))
            report.towers.Add(tower.slotId + " :: " + PathOf(tower.transform) + " :: local=" + tower.transform.localPosition.ToString("F3"));
        foreach (var mechanism in table.GetComponentsInChildren<TabletopMechanism>(true))
            report.mechanisms.Add(PathOf(mechanism.transform) + " :: " + JsonUtility.ToJson(mechanism));
        var graph = table.Graph;
        if (graph != null) for (int i = 0; i < graph.roads.Length; i++)
        {
            var road = graph.roads[i];
            report.roads.Add(i + " " + road.name + " :: next=" + string.Join(",",road.next) + " :: mechanism=" + road.mechanism +
                " :: " + string.Join(" -> ", road.points.Select(p => (p.frame == null ? "NO_FRAME" : PathOf(p.frame)) + p.local.ToString("F3"))));
        }
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/chapter1-scene-revision-20261022"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder,"level4-reference-inventory.json"),JsonUtility.ToJson(report,true));
        foreach (var camera in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) camera.enabled = false;
        var go = new GameObject("Transient original Level4 review camera"); var review = go.AddComponent<Camera>();
        review.nearClipPlane = .01f; review.farClipPlane = 100f; review.fieldOfView = 42;
        review.clearFlags = CameraClearFlags.SolidColor; review.backgroundColor = new Color(.84f,.84f,.8f);
        review.transform.position = bounds.center + new Vector3(1f,1.2f,-1.5f).normalized * (bounds.extents.magnitude / Mathf.Sin(21 * Mathf.Deg2Rad) * 1.08f);
        review.transform.LookAt(bounds.center);
        Chapter1VisualChecks.Capture(review,Path.Combine(folder,"Level4-current-perspective.png"));
        review.orthographic = true; review.orthographicSize = Mathf.Max(bounds.size.z,bounds.size.x / (1600f/1200f)) * .55f;
        review.transform.SetPositionAndRotation(bounds.center + Vector3.up * 10,Quaternion.Euler(90,0,0));
        Chapter1VisualChecks.Capture(review,Path.Combine(folder,"Level4-current-top.png"));
        UnityEngine.Object.DestroyImmediate(go);
        Debug.Log("LEVEL4_REFERENCE_AUDIT_PASS objects=" + report.transforms + " meshes=" + report.meshRenderers + " bounds=" + bounds.size);
    }
    static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
