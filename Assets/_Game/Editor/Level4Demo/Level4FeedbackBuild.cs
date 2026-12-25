using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Explicit checks/build for the player-reported interaction, audio, state and range regressions.
public static class Level4FeedbackBuild
{
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/level4-feedback-20261104"));
    public static void Check()
    {
        CuteDefense.EditorData.Level4CombatChecks.Run();
        Level4EggSlopeChecks.Run();
        Level4RangeChecks.Run();
        Level4CombatPresentation.CheckIconGeometry();
        Level4DemoSetup.Validate();
    }
    public static void Build()
    {
        var feature = UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android).GetFeature<OpenXRExtensionLifetime>();
        if (feature == null || !feature.enabled) throw new InvalidOperationException("Preserve the verified Swan startup fix");
        Directory.CreateDirectory(Folder);
        string output = Path.Combine(Folder, "萌萌防线_Level4_射线音效与状态修订.apk");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).ToArray(),
            target = BuildTarget.Android, locationPathName = output, options = BuildOptions.Development
        });
        var result = report.summary;
        File.WriteAllText(Path.Combine(Folder, "android-build.json"), JsonUtility.ToJson(new Result {
            outcome = result.result.ToString(), errors = result.totalErrors, seconds = result.totalTime.TotalSeconds,
            apkBytes = File.Exists(output) ? new FileInfo(output).Length : 0
        }, true));
        if (result.result != BuildResult.Succeeded) throw new InvalidOperationException("Feedback build failed");
    }
    [Serializable] sealed class Result { public string outcome; public int errors; public double seconds; public long apkBytes; }
}
