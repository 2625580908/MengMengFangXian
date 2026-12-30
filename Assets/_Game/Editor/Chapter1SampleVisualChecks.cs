using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Explicit sample review only; does not save scenes or touch other chapter levels.
public static class Chapter1SampleVisualChecks
{
    [Serializable] class Report
    {
        public bool originalGeometryPreserved;
        public int referenceMeshes, sampleMeshes;
        public Vector3 center, size, perspectivePosition;
        public Quaternion perspectiveRotation;
        public float fieldOfView = 42;
        public List<string> differences = new List<string>();
    }
    static Renderer[] Geometry(TabletopLevel table) => table.GetComponentsInChildren<Renderer>(true)
        .Where(x => (x is MeshRenderer || x is SkinnedMeshRenderer) && x.GetComponentInParent<Canvas>() == null).ToArray();
    static string PathOf(Transform t)
    {
        if (t.parent == null) return t.name;
        int ordinal = 0;
        for (int i = 0; i < t.GetSiblingIndex(); i++) if (t.parent.GetChild(i).name == t.name) ordinal++;
        return PathOf(t.parent) + "/" + t.name + "[" + ordinal + "]";
    }
    static Dictionary<string,string> Snapshot(Renderer[] renderers)
    {
        var result = new Dictionary<string,string>();
        foreach (var renderer in renderers)
        {
            var filter = renderer.GetComponent<MeshFilter>();
            var mesh = filter != null ? filter.sharedMesh : ((SkinnedMeshRenderer)renderer).sharedMesh;
            result.Add(PathOf(renderer.transform), AssetDatabase.GetAssetPath(mesh) + ":" + (mesh == null ? "null" : mesh.name) + "|" +
                renderer.transform.localToWorldMatrix.ToString("F6") + "|" + renderer.enabled + "|" + renderer.gameObject.activeInHierarchy + "|" +
                string.Join(";", renderer.sharedMaterials.Select(x => AssetDatabase.GetAssetPath(x))));
        }
        return result;
    }
    public static void BuildAndCapture()
    {
        CuteDefense.EditorChapter1.Chapter1SampleBuilder.BuildSampleOne();
        Run();
    }
    public static void CaptureAndPlay()
    {
        Run();
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/PlayableLevels/Chapter1_1.unity");
        Chapter1SamplePlayChecks.Run();
    }
    public static void Run()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) throw new InvalidOperationException("Screenshots require graphics");
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/chapter1-sample-1-1-20261022"));
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/PlayableLevels/Level_4.unity");
        var referenceTable = UnityEngine.Object.FindAnyObjectByType<TabletopLevel>();
        var referenceMeshes = Geometry(referenceTable);
        var before = Snapshot(referenceMeshes);
        var visible = referenceMeshes.Where(x => x.enabled && x.gameObject.activeInHierarchy).ToArray();
        Bounds bounds = visible[0].bounds;
        foreach (var renderer in visible.Skip(1)) bounds.Encapsulate(renderer.bounds);
        var report = new Report { referenceMeshes = referenceMeshes.Length, center = bounds.center, size = bounds.size };
        report.perspectivePosition = bounds.center + Quaternion.Euler(0, referenceTable.referenceYaw, 0) * new Vector3(1, 1.2f, -1.5f).normalized *
            (bounds.extents.magnitude / Mathf.Sin(21 * Mathf.Deg2Rad) * 1.2f);
        report.perspectiveRotation = Quaternion.LookRotation(bounds.center - report.perspectivePosition);
        Capture("original", bounds, report, folder);
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/PlayableLevels/Chapter1_1.unity");
        var sampleTable = UnityEngine.Object.FindAnyObjectByType<TabletopLevel>();
        var sampleMeshes = Geometry(sampleTable); report.sampleMeshes = sampleMeshes.Length;
        var after = Snapshot(sampleMeshes);
        foreach (var entry in before)
            if (!after.TryGetValue(entry.Key, out var value) || entry.Value != value) report.differences.Add(entry.Key);
        report.originalGeometryPreserved = report.differences.Count == 0;
        Capture("sample-1-1", bounds, report, folder);
        File.WriteAllText(Path.Combine(folder, "visual-comparison.json"), JsonUtility.ToJson(report, true));
        if (!report.originalGeometryPreserved) throw new InvalidOperationException("Original renderer changes: " + string.Join(", ", report.differences));
        Debug.Log("SAMPLE_VISUAL_PASS original=" + report.referenceMeshes + " sample=" + report.sampleMeshes);
    }
    // Capture a real combat frame with all sample panels in view, without changing gameplay.
    public static void CaptureRuntime()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
        var table = UnityEngine.Object.FindAnyObjectByType<TabletopLevel>();
        var points = new List<Vector3>();
        foreach (var renderer in Geometry(table).Where(x => x.enabled && x.gameObject.activeInHierarchy))
            points.AddRange(Corners(renderer.bounds));
        foreach (var canvas in table.GetComponentsInChildren<Canvas>().Where(x => x.enabled))
        {
            var corners = new Vector3[4]; ((RectTransform)canvas.transform).GetWorldCorners(corners); points.AddRange(corners);
        }
        var bounds = new Bounds(points[0], Vector3.zero);
        foreach (var point in points) bounds.Encapsulate(point);
        var direction = table.transform.rotation * Quaternion.Euler(0, table.referenceYaw, 0) * new Vector3(1, 1.2f, -1.5f).normalized;
        var go = new GameObject("Transient sample combat review camera"); var camera = go.AddComponent<Camera>();
        camera.fieldOfView = 42; camera.nearClipPlane = .01f; camera.farClipPlane = 100;
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.84f,.84f,.8f);
        camera.transform.rotation = Quaternion.LookRotation(-direction);
        float distance = .1f, tangent = Mathf.Tan(21 * Mathf.Deg2Rad);
        foreach (var point in points)
        {
            Vector3 offset = point - bounds.center;
            float depth = Vector3.Dot(offset, camera.transform.forward);
            distance = Mathf.Max(distance, Mathf.Abs(Vector3.Dot(offset, camera.transform.up)) / tangent - depth,
                Mathf.Abs(Vector3.Dot(offset, camera.transform.right)) / (tangent * (1600f / 1200)) - depth);
        }
        camera.transform.position = bounds.center + direction * distance * 1.1f;
        Canvas.ForceUpdateCanvases();
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/chapter1-sample-1-1-20261022"));
        Chapter1VisualChecks.Capture(camera, Path.Combine(folder, "sample-play-overview.png"));
        UnityEngine.Object.DestroyImmediate(go);
    }
    static IEnumerable<Vector3> Corners(Bounds bounds)
    {
        for (int i = 0; i < 8; i++) yield return bounds.center + Vector3.Scale(bounds.extents,
            new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
    }
    static void Capture(string name, Bounds bounds, Report report, string folder)
    {
        foreach (var old in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) old.enabled = false;
        var go = new GameObject("Transient matched sample review camera");
        var camera = go.AddComponent<Camera>();
        camera.nearClipPlane = .01f; camera.farClipPlane = 100; camera.fieldOfView = report.fieldOfView;
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.84f, .84f, .8f);
        camera.transform.SetPositionAndRotation(report.perspectivePosition, report.perspectiveRotation);
        foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) canvas.enabled = false;
        Canvas.ForceUpdateCanvases();
        Chapter1VisualChecks.Capture(camera, Path.Combine(folder, name + "-perspective.png"));
        camera.orthographic = true;
        camera.orthographicSize = Mathf.Max(bounds.size.z, bounds.size.x / (1600f / 1200)) * .55f;
        camera.transform.SetPositionAndRotation(bounds.center + Vector3.up * 10, Quaternion.Euler(90, 0, 0));
        Chapter1VisualChecks.Capture(camera, Path.Combine(folder, name + "-top.png"));
        UnityEngine.Object.DestroyImmediate(go);
    }
}
