using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace CuteDefense.EditorXR
{
    // Explicit migration/build entry points. Configure may reload scripts; run Verify separately afterwards.
    public static class RokidProjectSetup
    {
        const string StartScene = "Assets/_Game/Scenes/START.unity";
        const string Actions = "Assets/Samples/XR Interaction Toolkit/3.6.0/Starter Assets/XRI Default Input Actions.inputactions";
        const string SpatialSettings = "Assets/Settings/SpatialAdapterRuntimeSettings.asset";
        const string Loader = "UnityEngine.XR.OpenXR.OpenXRLoader";
        static readonly string[] Required = {
            "UnityEngine.XR.OpenXR.Features.RokidFeature",
            "UnityEngine.XR.OpenXR.Features.Interactions.RokidControllerProfile",
            "UnityEngine.XR.OpenXR.Features.Interactions.RokidHandTrackingProfile",
            "UnityEngine.XR.OpenXR.Features.RokidHandTrackingAim",
            "UnityEngine.XR.OpenXR.Features.RokidARFoundationFeature",
            "UnityEngine.XR.Hands.OpenXR.HandTracking"
        };
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/Rokid"));

        public static void Configure()
        {
            Require(!EditorApplication.isPlaying, "Leave Play Mode before configuring Rokid");
            Require(EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android, "Open this project with Android as the active build target");
            var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
            Require(general != null && general.AssignedSettings != null, "Android XR settings missing");
            var manager = general.AssignedSettings;
            foreach (var loader in manager.activeLoaders.ToArray())
                if (loader != null && loader.GetType().FullName != Loader)
                    Require(XRPackageMetadataStore.RemoveLoader(manager, loader.GetType().FullName, BuildTargetGroup.Android), "Could not remove " + loader.name);
            Require(XRPackageMetadataStore.AssignLoader(manager, Loader, BuildTargetGroup.Android), "Could not assign OpenXR loader");
            // VRPointerInput.Bootstrap owns the existing Android startup path.
            manager.automaticLoading = manager.automaticRunning = general.InitManagerOnStart = false;
            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(general);
            FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            Require(settings != null, "Android OpenXR settings missing");
            var features = settings.GetFeatures<OpenXRFeature>();
            foreach (var name in Required)
                Require(features.Any(f => f != null && f.GetType().FullName == name), "Installed Rokid/XR Hands feature missing: " + name);
            foreach (var feature in features.Where(f => f != null))
            {
                feature.enabled = Required.Contains(feature.GetType().FullName);
                EditorUtility.SetDirty(feature);
            }
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            EditorUtility.SetDirty(settings);
            var spatial = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(SpatialSettings);
            Require(spatial != null, "Spatial Adapter settings missing");
            var serialized = new SerializedObject(spatial);
            serialized.FindProperty("m_enableSpatialAdapter").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            InspectStartScene(true);
            // Same binding conversion as Rokid SDK's XRIActionsFix; preserve action IDs and asset GUID.
            var actions = File.ReadAllText(Actions);
            Require(actions.Contains("<MetaAimHand>") || actions.Contains("<RokidAimHand>"), "Expected hand aim bindings missing");
            File.WriteAllText(Actions, actions.Replace("<MetaAimHand>", "<RokidAimHand>"));
            AssetDatabase.ImportAsset(Actions, ImportAssetOptions.ForceUpdate);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.Android.optimizedFramePacing = false;
            var symbols = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';').Where(s => s.Length > 0 && s != "ENABLE_PICO_XR_SDK" && s != "ENABLE_PICO_INTERACTION_PACK").Append("USE_ROKID_OPENXR").Distinct();
            PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, string.Join(";", symbols));
            AssetDatabase.SaveAssets();
            Debug.Log("ROKID_CONFIGURED: run CuteDefense.EditorXR.RokidProjectSetup.Verify after script reload");
        }

        public static void Verify()
        {
            DemoWorldUI.VerifyStereoMenuGeometry();
            Require(EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android, "Android must be active");
            Require(PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) == ScriptingImplementation.IL2CPP && PlayerSettings.Android.targetArchitectures == AndroidArchitecture.ARM64, "Rokid requires IL2CPP ARM64");
            var symbols = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';');
            Require(symbols.Contains("USE_ROKID_OPENXR") && !symbols.Contains("ENABLE_PICO_XR_SDK") && !symbols.Contains("ENABLE_PICO_INTERACTION_PACK"), "Rokid runtime symbols inconsistent");
#if !USE_ROKID_OPENXR
            throw new InvalidOperationException("Wait for USE_ROKID_OPENXR script compilation before verifying");
#else
            var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
            Require(general != null && general.AssignedSettings != null, "Android XR settings missing");
            var manager = general.AssignedSettings;
            Require(manager.activeLoaders.Count == 1 && manager.activeLoaders[0] is OpenXRLoader, "Exactly one Android OpenXR loader required");
            Require(!general.InitManagerOnStart && !manager.automaticLoading && !manager.automaticRunning, "VRPointerInput must remain sole Android XR startup owner");
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            var enabled = settings.GetFeatures<OpenXRFeature>().Where(f => f != null && f.enabled).Select(f => f.GetType().FullName).OrderBy(x => x).ToArray();
            Require(enabled.SequenceEqual(Required.OrderBy(x => x)), "Unexpected enabled OpenXR feature set: " + string.Join(", ", enabled));
            var spatial = new SerializedObject(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(SpatialSettings));
            Require(!spatial.FindProperty("m_enableSpatialAdapter").boolValue, "PICO Spatial Adapter must be disabled");
            var actions = File.ReadAllText(Actions);
            Require(!actions.Contains("<MetaAimHand>") && actions.Contains("<RokidAimHand>{LeftHand}") && actions.Contains("<RokidAimHand>{RightHand}"), "Rokid aim bindings missing");
            InspectStartScene(false);
            var validation = new List<OpenXRFeature.ValidationRule>();
            OpenXRProjectValidation.GetCurrentValidationIssues(validation, BuildTargetGroup.Android);
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "configuration.json"), JsonUtility.ToJson(new Configuration {
                unity = Application.unityVersion, device = "Rokid AR Studio / Station Pro + Max Pro",
                startup = "VRPointerInput.Bootstrap: manual Android XR startup", features = enabled,
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                excludedPicoPlugins = PicoPlugins().Select(p => p.assetPath).ToArray(),
                validationIssues = validation.Select(v => (v.error ? "ERROR: " : "Warning: ") + v.message).ToArray(),
                deviceAcceptance = "pending; configuration verification is not runtime verification"
            }, true));
            Require(!validation.Any(v => v.error), "OpenXR validation failed: " + string.Join("; ", validation.Where(v => v.error).Select(v => v.message)));
            Debug.Log("ROKID_CONFIGURATION_VERIFIED " + Folder);
#endif
        }

        static void InspectStartScene(bool configure)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Require(!SceneManager.GetSceneAt(i).isDirty, "Save open scenes before Rokid configuration/verification");
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(StartScene);
                var roots = scene.GetRootGameObjects();
                Require(roots.SelectMany(r => r.GetComponentsInChildren<XROrigin>(true)).Any(), "START XR Origin missing");
                foreach (var behaviour in roots.SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true)).Where(b => b != null && (b.GetType().Namespace ?? "").StartsWith("ByteDance.PICO", StringComparison.Ordinal)).ToArray())
                {
                    Require(configure, "PICO behaviour still present in START: " + behaviour.GetType().FullName);
                    UnityEngine.Object.DestroyImmediate(behaviour);
                }
                foreach (var gate in roots.SelectMany(r => r.GetComponentsInChildren<PicoRuntimeHandGate>(true)))
                {
                    var data = new SerializedObject(gate);
                    var references = data.FindProperty("picoHandBehaviours");
                    if (configure)
                    {
                        references.ClearArray();
                        data.ApplyModifiedPropertiesWithoutUndo();
                        PrefabUtility.RecordPrefabInstancePropertyModifications(gate);
                    }
                    else Require(references.arraySize == 0, "PICO runtime gate still contains references");
                }
                if (configure) Require(EditorSceneManager.SaveScene(scene), "Could not save Rokid START rig configuration");
            }
            finally
            {
                if (previous.Any(s => s.isLoaded && s.isActive)) EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        // Managed DLLs supply types used by retained SDK scripts; only Android native/Java payloads are excluded.
        static PluginImporter[] PicoPlugins() => PluginImporter.GetAllImporters().Where(p =>
            p.assetPath.StartsWith("Packages/com.bytedance.pico.", StringComparison.Ordinal) &&
            p.GetCompatibleWithPlatform(BuildTarget.Android) && !p.assetPath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).ToArray();
        internal static bool IsRokidConfiguration()
        {
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            return settings != null && PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';').Contains("USE_ROKID_OPENXR") &&
                settings.GetFeatures<OpenXRFeature>().Any(f => f != null && f.enabled && f.GetType().FullName == Required[0]);
        }
        internal static void ExcludePicoPlugins()
        {
            // Dynamic delegates also stop excluding libraries if the user switches back to PICO.
            // Vendor PluginImporter .meta files remain untouched.
            foreach (var plugin in PicoPlugins()) plugin.SetIncludeInBuildDelegate(path => !IsRokidConfiguration());
        }

        public static void Build()
        {
            Verify();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            Require(scenes.Length > 0 && scenes[0] == StartScene, "Build must start with START");
            string apk = Path.Combine(Folder, "CuteDefense-Rokid-ARStudio.apk");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, target = BuildTarget.Android, locationPathName = apk, options = BuildOptions.Development });
            var summary = report.summary;
            File.WriteAllText(Path.Combine(Folder, "android-build.json"), JsonUtility.ToJson(new Result {
                result = summary.result.ToString(), output = apk, errors = summary.totalErrors, warnings = summary.totalWarnings,
                bytes = summary.totalSize, seconds = summary.totalTime.TotalSeconds, scenes = scenes
            }, true));
            Require(summary.result == BuildResult.Succeeded, "Rokid Android build failed: " + summary.result);
            Debug.Log("ROKID_ANDROID_BUILD_PASS " + apk);
        }

        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        [Serializable] class Configuration { public string unity, device, startup, deviceAcceptance; public string[] features, scenes, excludedPicoPlugins, validationIssues; }
        [Serializable] class Result { public string result, output; public int errors, warnings; public ulong bytes; public double seconds; public string[] scenes; }
    }

    // Run after SDK preprocessors so their include delegates cannot re-enable PICO native libraries.
    public sealed class RokidNativePluginExclusion : IPreprocessBuildWithReport, IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => int.MaxValue;
        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform == BuildTarget.Android && RokidProjectSetup.IsRokidConfiguration()) RokidProjectSetup.ExcludePicoPlugins();
        }
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            if (!RokidProjectSetup.IsRokidConfiguration()) return;
            string gradle = Path.Combine(path, "build.gradle");
            string content = File.ReadAllText(gradle);
            if (!content.Contains("com.google.code.gson:gson:"))
                File.WriteAllText(gradle, content + "\ndependencies { implementation 'com.google.code.gson:gson:2.10.1' }\n");
        }
    }
}
