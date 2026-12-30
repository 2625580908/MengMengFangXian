using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

// Explicit startup compatibility operation; no package changes or editor menu.
public static class OpenXRExtensionLifetimeSetup
{
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/swan-startup-crash-20261103"));
    public static void Enable()
    {
        OpenXRExtensionLifetimeChecks.Run();
        FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
        var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        var feature = settings.GetFeature<OpenXRExtensionLifetime>();
        if (feature == null) throw new InvalidOperationException("OpenXR extension lifetime feature was not discovered");
        feature.enabled = true;
        EditorUtility.SetDirty(feature);
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
        Verify();
        Debug.Log("OPENXR_EXTENSION_LIFETIME_ENABLED");
    }
    static void Verify()
    {
        var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        var feature = settings.GetFeature<OpenXRExtensionLifetime>();
        if (feature == null || !feature.enabled) throw new InvalidOperationException("Lifetime feature must be enabled");
        var priority = new SerializedObject(feature).FindProperty("priority");
        if (priority == null || priority.intValue <= 100) throw new InvalidOperationException("Lifetime hook must precede the PICO hook");
        var enabled = settings.GetFeatures<OpenXRFeature>().Where(x => x != null && x.enabled).Select(x => x.GetType().FullName).ToArray();
        foreach (string required in new[] { "ByteDance.PICO.OpenXR.OpenXRExtensions", "UnityEngine.XR.Hands.OpenXR.HandTracking",
            "UnityEngine.XR.OpenXR.Features.Interactions.HandInteractionProfile", "ByteDance.PICO.OpenXR.PassthroughFeature" })
            if (!enabled.Contains(required)) throw new InvalidOperationException("An existing XR capability is missing: " + required);
        foreach (string path in new[] { "Packages/manifest.json", "Packages/packages-lock.json", "Packages/com.bytedance.pico.xr/Runtime/Android/PxrPlatform.aar", "Assets/_Game/Scenes/PlayableLevels/Level_4.unity" })
        {
            string digest;
            using (var sha = SHA256.Create()) digest = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
            if (!File.ReadAllText(Path.Combine(Folder, "before-hashes.json")).Contains("\"" + path + "\": \"" + digest + "\""))
                throw new InvalidOperationException("Startup fix unexpectedly changed " + path);
        }
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Path.Combine(Folder, "enabled-features.txt"), string.Join("\n", enabled));
    }
    public static void Build()
    {
        Verify();
        string output = Path.Combine(Folder, "萌萌防线_Level4_启动修复.apk");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).ToArray(),
            target = BuildTarget.Android, locationPathName = output, options = BuildOptions.Development
        });
        var result = report.summary;
        File.WriteAllText(Path.Combine(Folder, "android-build.json"), JsonUtility.ToJson(new Result {
            outcome = result.result.ToString(), errors = result.totalErrors, seconds = result.totalTime.TotalSeconds,
            apkBytes = File.Exists(output) ? new FileInfo(output).Length : 0
        }, true));
        if (result.result != BuildResult.Succeeded) throw new InvalidOperationException("Startup fix build failed");
    }
    [Serializable] sealed class Result { public string outcome; public int errors; public double seconds; public long apkBytes; }
}
