using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Explicit delivery commands for this single playable redesign; no editor menu.
public static class Level4StrategyDelivery
{
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath,"../../SetupEvidence/level4-strategy-redesign-20261104"));
    public static void Setup()
    {
        CuteDefense.EditorData.Level4CombatChecks.Run();
        Level4EggSlopeChecks.Run();
        Level4RangeChecks.Run();
        Level4StrategyTrafficChecks.Run();
        Level4StrategySightChecks.Run();
        Level4CombatPresentation.CheckIconGeometry();
        Level4StrategyDataSetup.Build();
        Level4StrategySetup.Build();
        Level4StrategySetup.Validate();
    }
    public static void RebuildLayout()
    {
        Level4StrategySetup.Build();
        Level4StrategySetup.Validate();
    }
    public static void Capture()
    {
        Level4StrategySetup.Validate();
        Directory.CreateDirectory(Folder);
        var table=UnityEngine.Object.FindFirstObjectByType<TabletopLevel>();
        foreach(var existing in UnityEngine.Object.FindObjectsByType<Camera>()) existing.enabled=false;
        var view=table.GetComponent<Level4RecordingView>(); view.resolution=new Vector2Int(1440,1080);
        var camera=view.EnsureCamera();
        SaveImage(camera,view.Output,"scene-perspective.png");
        var tray=table.GetComponentsInChildren<MeshRenderer>().Single(x=>x.name=="Square stone tray");
        float unit=table.transform.lossyScale.x;
        var traySize=tray.GetComponent<MeshFilter>().sharedMesh.bounds.size;
        camera.orthographic=true; camera.orthographicSize=Mathf.Max(traySize.z,traySize.x/camera.aspect)*.55f*unit;
        camera.transform.SetPositionAndRotation(tray.bounds.center+table.transform.up*(25*unit),table.transform.rotation*Quaternion.Euler(90,0,0));
        SaveImage(camera,view.Output,"scene-top.png");
        Debug.Log("LEVEL4_STRATEGY_CAPTURED "+Folder);
    }
    static void SaveImage(Camera camera, RenderTexture output, string name)
    {
        camera.Render(); var previous=RenderTexture.active; RenderTexture.active=output;
        var pixels=new Texture2D(output.width,output.height,TextureFormat.RGB24,false);
        try { pixels.ReadPixels(new Rect(0,0,output.width,output.height),0,0); pixels.Apply(); File.WriteAllBytes(Path.Combine(Folder,name),pixels.EncodeToPNG()); }
        finally { RenderTexture.active=previous; UnityEngine.Object.DestroyImmediate(pixels); }
    }
    public static void BuildAndroid()
    {
        Level4StrategySetup.Validate();
        var feature=UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android).GetFeature<OpenXRExtensionLifetime>();
        if(feature==null || !feature.enabled) throw new InvalidOperationException("Preserve verified Swan startup fix");
        Directory.CreateDirectory(Folder);
        string apk=Path.Combine(Folder,"萌萌防线_Level4_搭配策略新版.apk");
        var build=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=EditorBuildSettings.scenes.Where(x=>x.enabled).Select(x=>x.path).ToArray(),
            target=BuildTarget.Android, locationPathName=apk, options=BuildOptions.Development
        });
        File.WriteAllText(Path.Combine(Folder,"android-build.json"),JsonUtility.ToJson(new BuildResultData {
            outcome=build.summary.result.ToString(), errors=build.summary.totalErrors,
            seconds=build.summary.totalTime.TotalSeconds, apkBytes=File.Exists(apk)?new FileInfo(apk).Length:0
        },true));
        if(build.summary.result!=BuildResult.Succeeded) throw new InvalidOperationException("Strategy APK build failed");
    }
    [Serializable] sealed class BuildResultData { public string outcome; public int errors; public double seconds; public long apkBytes; }
}
