using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Explicit review of the rebuilt saved scenes. Screenshots are separate from device acceptance.
public static class Chapter1RebuiltVisualChecks
{
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/chapter1-remaining-scenes-20261022"));
    [Serializable] class Review
    {
        public int level, meshObjects, missingScripts;
        public string scene;
        public string[] obstacleIntrusions, stationClearanceRisks;
        public Vector3 tablePosition, tableScale;
        public List<string> coreDifferences = new List<string>(), localDifferences = new List<string>(), towers = new List<string>(), mechanisms = new List<string>(), roads = new List<string>();
    }
    [Serializable] class Report { public List<Review> scenes = new List<Review>(); public Vector3 sharedCenter, sharedSize; public bool corePreserved; }
    static Renderer[] Geometry(TabletopLevel table) => table.GetComponentsInChildren<Renderer>(true)
        .Where(x => (x is MeshRenderer || x is SkinnedMeshRenderer) && x.GetComponentInParent<Canvas>() == null).ToArray();
    static string PathOf(Transform t)
    {
        if (t.parent == null) return t.name;
        int n = 0; for (int i = 0; i < t.GetSiblingIndex(); i++) if (t.parent.GetChild(i).name == t.name) n++;
        return PathOf(t.parent) + "/" + t.name + "[" + n + "]";
    }
    static Dictionary<string,string> Snapshot(TabletopLevel table) => Geometry(table).ToDictionary(x => PathOf(x.transform), x =>
        MeshId(x) + "|" + x.localToWorldMatrix.ToString("F6") + "|" + x.enabled + "|" + x.gameObject.activeInHierarchy + "|" +
        string.Join(";", x.sharedMaterials.Select(m => AssetDatabase.GetAssetPath(m))));
    static string MeshId(Renderer r)
    {
        Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
        return mesh != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out string guid, out long id) ? guid + ":" + id : "null";
    }
    static bool Core(string path) => path.Contains("/Planting[") || path.Contains("/Architecture[0]/Foundation[") ||
        path.Contains("/Architecture[0]/Water[") || path.Contains("/Architecture[0]/Ivory perimeter[");
    static Bounds BoundsOf(TabletopLevel table)
    {
        var rows = Geometry(table).Where(x => x.enabled && x.gameObject.activeInHierarchy).ToArray();
        if (rows.Length == 0) throw new InvalidOperationException("Missing original geometry");
        var result = rows[0].bounds; foreach (var row in rows.Skip(1)) result.Encapsulate(row.bounds); return result;
    }
    public static void RunModuleChecks()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        CuteDefense.EditorData.Chapter1CombatChecks.Run();
        CuteDefense.EditorChapter1.Chapter1OriginalRouteChecks.Run();
    }
    public static void RebuildAndPlay()
    {
        BuildAndCapture();
        Chapter1MeshClearanceChecks.Run();
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/PlayableLevels/Chapter1_1.unity");
        Chapter1RebuiltPlaythroughChecks.Run();
    }
    public static void MergeAndPlay()
    {
        CuteDefense.EditorChapter1.Chapter1OriginalRouteChecks.RunMergeChecks();
        Chapter1RebuiltPlaythroughChecks.Run();
    }
    public static void BuildReviewAndModules()
    {
        BuildAndCapture();
        Chapter1MeshClearanceChecks.Run();
        RunModuleChecks();
        CuteDefense.EditorChapter1.Chapter1OriginalRouteChecks.RunMergeChecks();
    }
    public static void BuildAndCapture()
    {
        CuteDefense.EditorChapter1.Chapter1RebuiltContentBuilder.BuildRemaining();
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Game/Scenes/PlayableLevels/Chapter1_1.unity");
        CuteDefense.EditorChapter1.Chapter1RebuiltContentBuilder.EnableSampleProgression();
        Run();
    }
    public static void CaptureAndPlay()
    {
        Run();
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/PlayableLevels/Chapter1_1.unity");
        Chapter1RebuiltPlaythroughChecks.Run();
    }
    public static void Run()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) throw new InvalidOperationException("Omit -nographics for scene review");
        Directory.CreateDirectory(Folder);
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/PlayableLevels/Level_4.unity");
        var table = Object.FindAnyObjectByType<TabletopLevel>(); var baseline = Snapshot(table);
        var originalPosition = table.transform.position; var originalScale = table.transform.localScale; float yaw = table.referenceYaw;
        var bounds = BoundsOf(table); var report = new Report();
        for (int i = 1; i <= 5; i++)
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Game/Scenes/PlayableLevels/Chapter1_" + i + ".unity");
            table = Object.FindAnyObjectByType<TabletopLevel>(); if (table == null) throw new InvalidOperationException("No tabletop in " + scene.path);
            bounds.Encapsulate(BoundsOf(table));
            var actual = Snapshot(table); var review = new Review { level = i, scene = scene.path, meshObjects = actual.Count, tablePosition = table.transform.position, tableScale = table.transform.localScale };
            if (Vector3.Distance(table.transform.position, originalPosition) > .00001f || Vector3.Distance(table.transform.localScale, originalScale) > .00001f) review.coreDifferences.Add("Original tabletop pose/scale changed");
            foreach (var item in baseline)
                if (!actual.TryGetValue(item.Key, out var value) || item.Value != value) (Core(item.Key) ? review.coreDifferences : review.localDifferences).Add(item.Key);
            foreach (var item in actual) if (!baseline.ContainsKey(item.Key)) review.localDifferences.Add("Added: " + item.Key);
            foreach (var root in scene.GetRootGameObjects()) foreach (var t in root.GetComponentsInChildren<Transform>(true)) review.missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
            foreach (var slot in table.GetComponentsInChildren<TowerSlotBinding>(true)) review.towers.Add(slot.slotId + " :: " + slot.displayName + " :: " + PathOf(slot.transform));
            foreach (var binding in table.GetComponentsInChildren<MechanismBinding>(true))
            { var m = binding.GetComponent<TabletopMechanism>(); review.mechanisms.Add(binding.instanceId + " :: id=" + m.id + " :: " + m.chapterOneKind); }
            for (int n = 0; n < table.Graph.roads.Length; n++)
            { var r = table.Graph.roads[n]; review.roads.Add(n + " " + r.name + " :: mechanism=" + r.mechanism + " :: next=" + string.Join(",",r.next) + " :: length=" + table.Graph.Length(n).ToString("F3")); }
            if (i >= 2)
            {
                review.obstacleIntrusions = CuteDefense.EditorChapter1.Chapter1OriginalRouteBuilder.FindObstacleIntrusions(table, i);
                review.stationClearanceRisks = CuteDefense.EditorChapter1.Chapter1OriginalTowerBuilder.StationClearanceRisks(table, i);
            }
            report.scenes.Add(review);
        }
        report.sharedCenter = bounds.center; report.sharedSize = bounds.size;
        report.corePreserved = report.scenes.All(x => x.coreDifferences.Count == 0 && x.missingScripts == 0);
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/PlayableLevels/Level_4.unity"); CaptureSaved("original", bounds, yaw);
        for (int i = 1; i <= 5; i++) { EditorSceneManager.OpenScene("Assets/_Game/Scenes/PlayableLevels/Chapter1_" + i + ".unity"); CaptureSaved("chapter1-" + i, bounds, yaw); }
        File.WriteAllText(Path.Combine(Folder,"saved-scene-review.json"),JsonUtility.ToJson(report,true));
        if (!report.corePreserved) throw new InvalidOperationException("Core original geometry changed or missing scripts; inspect saved-scene-review.json");
        Debug.Log("CH1_REBUILT_VISUAL_PASS saved scenes=5; original core preserved; local changes recorded");
    }
    static Camera NewCamera()
    {
        var camera = new GameObject("Transient rebuilt chapter review camera").AddComponent<Camera>();
        camera.fieldOfView = 42; camera.nearClipPlane = .01f; camera.farClipPlane = 100;
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.84f,.84f,.8f); return camera;
    }
    static void CaptureSaved(string name, Bounds bounds, float yaw)
    {
        foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) canvas.enabled = false;
        var camera = NewCamera(); Fit(camera, Corners(bounds).ToArray(), Quaternion.Euler(0,yaw,0) * new Vector3(1,1.2f,-1.5f).normalized);
        Chapter1VisualChecks.Capture(camera,Path.Combine(Folder,name+"-perspective.png"));
        camera.orthographic = true; camera.orthographicSize = Mathf.Max(bounds.size.z,bounds.size.x/(1600f/1200))*.55f;
        camera.transform.SetPositionAndRotation(bounds.center+Vector3.up*10,Quaternion.Euler(90,0,0));
        Chapter1VisualChecks.Capture(camera,Path.Combine(Folder,name+"-top.png")); Object.DestroyImmediate(camera.gameObject);
    }
    public static void CaptureRuntime(int level) => CaptureRuntime(level, "play");
    public static void CaptureRuntime(int level, string moment)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
        Directory.CreateDirectory(Folder); var table = Object.FindAnyObjectByType<TabletopLevel>(); var points = new List<Vector3>();
        foreach (var renderer in Geometry(table).Where(x=>x.enabled&&x.gameObject.activeInHierarchy)) points.AddRange(Corners(renderer.bounds));
        foreach (var canvas in table.GetComponentsInChildren<Canvas>().Where(x=>x.enabled))
        { var corners = new Vector3[4]; ((RectTransform)canvas.transform).GetWorldCorners(corners); points.AddRange(corners); }
        var camera = NewCamera(); Fit(camera,points.ToArray(),table.transform.rotation*Quaternion.Euler(0,table.referenceYaw,0)*new Vector3(1,1.2f,-1.5f).normalized);
        Canvas.ForceUpdateCanvases(); Chapter1VisualChecks.Capture(camera,Path.Combine(Folder,"chapter1-"+level+"-"+moment+".png")); Object.DestroyImmediate(camera.gameObject);
    }
    static void Fit(Camera camera, Vector3[] points, Vector3 direction)
    {
        var bounds = new Bounds(points[0],Vector3.zero); foreach (var p in points) bounds.Encapsulate(p);
        camera.transform.rotation = Quaternion.LookRotation(-direction); float distance = .1f, tangent = Mathf.Tan(21*Mathf.Deg2Rad);
        foreach (var p in points)
        { var o = p-bounds.center; float depth = Vector3.Dot(o,camera.transform.forward); distance = Mathf.Max(distance,Mathf.Abs(Vector3.Dot(o,camera.transform.up))/tangent-depth,Mathf.Abs(Vector3.Dot(o,camera.transform.right))/(tangent*(1600f/1200))-depth); }
        camera.transform.position = bounds.center+direction*distance*1.1f;
    }
    static IEnumerable<Vector3> Corners(Bounds b)
    { for(int i=0;i<8;i++) yield return b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)); }
}
