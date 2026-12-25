using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Explicit-check helper only. Temporary real cameras; no scene/UI/input/gameplay mutations.
public sealed class Chapter1CompactSampleCapture : IDisposable
{
    public const int Fps = 10, Width = 1280, Height = 960;
    readonly string folder;
    readonly Camera camera;
    readonly RenderTexture target;
    readonly Texture2D pixels;
    readonly Canvas[] panels;
    int count;
    float next;
    public int Count => count;
    public Chapter1CompactSampleCapture(string output, TabletopLevel table)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) throw new InvalidOperationException("Actual Play capture requires graphics; omit -nographics");
        folder = output; Directory.CreateDirectory(Path.Combine(folder, "frames")); Directory.CreateDirectory(Path.Combine(folder, "screenshots"));
        var points = new List<Vector3>(); var sources = new List<FramingSource>();
        var court = table.transform.Find("Environment/Compact short court");
        if (court == null) throw new InvalidOperationException("Compact court missing for actual-model framing");
        foreach (var renderer in table.GetComponentsInChildren<Renderer>(true))
        {
            Mesh mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh : renderer is MeshRenderer ? renderer.GetComponent<MeshFilter>()?.sharedMesh : null;
            bool selected = renderer.enabled && renderer.gameObject.activeInHierarchy && renderer.transform.IsChildOf(court) && renderer.GetComponentInParent<Canvas>() == null && mesh != null;
            var source = new FramingSource { path = PathOf(renderer.transform), type = renderer.GetType().Name, selected = selected, rawWorldBounds = renderer.bounds,
                reason = selected ? "Compact court actual sharedMesh bounds, transformed to world" : "Not active court model geometry; excludes canvas, particles, lines, and interaction helpers" };
            if (selected)
            {
                var corners = Corners(mesh.bounds).Select(renderer.transform.TransformPoint).ToArray();
                source.tightWorldBounds = BoundsOf(corners); points.AddRange(corners);
            }
            sources.Add(source);
        }
        foreach (var canvas in table.GetComponentsInChildren<Canvas>(true))
        {
            var corners = new Vector3[4]; ((RectTransform)canvas.transform).GetWorldCorners(corners);
            sources.Add(new FramingSource { path = PathOf(canvas.transform), type = "Canvas", rawWorldBounds = BoundsOf(corners), selected = false,
                reason = "Excluded from main video framing; bound teaching panels have separate actual UI screenshots" });
        }
        if (points.Count == 0) throw new InvalidOperationException("No actual compact model geometry for framing");
        var ui = table.GetComponentInChildren<CuteDefense.Chapter1.Chapter1UI>(true);
        panels = ui.GetComponentsInChildren<Canvas>(true).Where(x => x.enabled && x.gameObject.activeInHierarchy && x.renderMode == RenderMode.WorldSpace).ToArray();
        var go = new GameObject("Transient compact sample evidence camera") { hideFlags = HideFlags.DontSave };
        camera = go.AddComponent<Camera>(); camera.enabled = false; camera.fieldOfView = 42; camera.aspect = (float)Width / Height;
        camera.nearClipPlane = .005f; camera.farClipPlane = 100; camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.82f, .85f, .83f); camera.allowHDR = false; camera.allowMSAA = false;
        // New layout's canonical south-east view; no inherited Level4 reference yaw.
        float distance = Fit(points, table.transform.rotation * new Vector3(1, 1.3f, -1.5f).normalized);
        target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32); target.Create(); camera.targetTexture = target;
        pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        File.WriteAllText(Path.Combine(folder, "capture-settings.json"), JsonUtility.ToJson(new Settings {
            fps = Fps, width = Width, height = Height, captureDeltaTime = Time.captureDeltaTime, timeScale = Time.timeScale,
            position = camera.transform.position, rotation = camera.transform.rotation, fittedWorldBounds = BoundsOf(points), fittedLocalBounds = BoundsOf(points.Select(table.transform.InverseTransformPoint)),
            cameraDistanceMetres = distance, sources = sources.ToArray(), uiPanels = panels.Select(x => PathOf(x.transform)).ToArray(),
            method = "Actual Unity Play Camera.Render -> PNG, game-time 10fps, timeScale1/captureDeltaTime.02; wall speed may differ. Main video fits actual compact sharedMesh geometry, excludes generic Renderer.bounds/Canvas rectangles. Separate UI screenshots fit original active Graphic rectangles, no source UI transform/layout changes. Encode10fps for game-time playback; UI events are not XR-device acceptance."
        }, true));
    }
    float Fit(IEnumerable<Vector3> input, Vector3 direction)
    {
        var points = input.ToArray(); Bounds bounds = BoundsOf(points); camera.transform.rotation = Quaternion.LookRotation(-direction);
        float distance = .1f, tangent = Mathf.Tan(camera.fieldOfView*.5f*Mathf.Deg2Rad);
        foreach (var p in points)
        {
            var d = p-bounds.center; float depth = Vector3.Dot(d,camera.transform.forward);
            distance = Mathf.Max(distance,Mathf.Abs(Vector3.Dot(d,camera.transform.up))/tangent-depth,Mathf.Abs(Vector3.Dot(d,camera.transform.right))/(tangent*camera.aspect)-depth);
        }
        distance *= 1.08f; camera.transform.position = bounds.center+direction*distance; return distance;
    }
    static Bounds BoundsOf(IEnumerable<Vector3> input) { var points=input.ToArray(); var b=new Bounds(points[0],Vector3.zero); foreach(var p in points)b.Encapsulate(p);return b; }
    static IEnumerable<Vector3> Corners(Bounds b) { for(int i=0;i<8;i++)yield return b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)); }
    static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent)+"/"+t.name;
    public bool Due => Time.time + .0001f >= next;
    public void Sample(string metadata)
    {
        Render(Path.Combine(folder,"frames",count.ToString("D6")+".png"));
        File.AppendAllText(Path.Combine(folder,"frames.jsonl"),metadata+"\n");count++;next=Time.time+1f/Fps;
    }
    public void Screenshot(string name)
    {
        Render(Path.Combine(folder,"screenshots",name+".png"));
        var position=camera.transform.position;var rotation=camera.transform.rotation;
        try
        {
            for(int i=0;i<panels.Length;i++)
            {
                var canvas=panels[i];var points=new List<Vector3>();
                foreach(var g in canvas.GetComponentsInChildren<Graphic>(true).Where(x=>x.enabled&&x.gameObject.activeInHierarchy&&x.color.a>0&&(!(x is Text text)||!string.IsNullOrWhiteSpace(text.text))))
                { var corners=new Vector3[4];g.rectTransform.GetWorldCorners(corners);points.AddRange(corners); }
                if(points.Count==0)continue;
                Fit(points,-canvas.transform.forward);Render(Path.Combine(folder,"screenshots",name+"-ui-"+i+".png"));
            }
        }
        finally { camera.transform.SetPositionAndRotation(position,rotation); }
    }
    void Render(string path)
    {
        Canvas.ForceUpdateCanvases();camera.Render();var before=RenderTexture.active;
        try { RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,Width,Height),0,0);pixels.Apply();File.WriteAllBytes(path,pixels.EncodeToPNG()); }
        finally { RenderTexture.active=before; }
    }
    public void Dispose()
    {
        if(camera!=null){camera.targetTexture=null;Object.DestroyImmediate(camera.gameObject);}
        if(target!=null){target.Release();Object.DestroyImmediate(target);}if(pixels!=null)Object.DestroyImmediate(pixels);
    }
    [Serializable] sealed class FramingSource { public string path,type,reason;public bool selected;public Bounds rawWorldBounds,tightWorldBounds; }
    [Serializable] sealed class Settings
    {
        public int fps,width,height;public float captureDeltaTime,timeScale,cameraDistanceMetres;public Vector3 position;public Quaternion rotation;
        public Bounds fittedWorldBounds,fittedLocalBounds;public FramingSource[] sources;public string[] uiPanels;public string method;
    }
}
