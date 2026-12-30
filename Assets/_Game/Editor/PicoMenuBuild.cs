using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using ByteDance.PICO.IconConfigurator.Editor;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

public static class PicoMenuBuild
{
    const string InputActions = "Assets/Samples/XR Interaction Toolkit/3.6.0/Starter Assets/XRI Default Input Actions.inputactions";
    internal static bool Building { get; private set; }
    static readonly string[] Required = {
        "ByteDance.PICO.OpenXR.PICOFeature",
        // Keep the extension strings valid for the PICO native bridge through xrBeginSession.
        "OpenXRExtensionLifetime",
        "ByteDance.PICO.OpenXR.OpenXRExtensions",
        "ByteDance.PICO.OpenXR.PassthroughFeature",
        "ByteDance.PICO.OpenXR.Interactions.PICONeo3ControllerProfile",
        "ByteDance.PICO.OpenXR.Interactions.PICO4ControllerProfile",
        "ByteDance.PICO.OpenXR.Interactions.PICO4UltraControllerProfile",
        "UnityEngine.XR.Hands.OpenXR.HandTracking",
        "UnityEngine.XR.OpenXR.Features.Interactions.HandInteractionProfile"
    };

    // Invoke only in a separate PICO build copy. The main project targets Rokid.
    public static void Run()
    {
        var target = NamedBuildTarget.Android;
        var symbols = PlayerSettings.GetScriptingDefineSymbols(target).Split(';');
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android ||
            symbols.Contains("USE_ROKID_OPENXR") || !symbols.Contains("ENABLE_PICO_OPENXR_SDK"))
            throw new InvalidOperationException("Start the separate PICO project copy in Android with PICO OpenXR and without USE_ROKID_OPENXR.");
        var output = Environment.GetEnvironmentVariable("CUTE_DEFENSE_PICO_APK");
        if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Set CUTE_DEFENSE_PICO_APK.");
        output = Path.GetFullPath(output);

        var xr = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
        if (xr?.AssignedSettings == null || xr.AssignedSettings.activeLoaders.Count != 1 ||
            xr.AssignedSettings.activeLoaders[0] is not OpenXRLoader)
            throw new InvalidOperationException("Expected a single Android OpenXR loader.");
        FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
        var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        var features = settings.GetFeatures<OpenXRFeature>().Where(f => f != null).ToArray();
        foreach (var name in Required)
            if (!features.Any(f => f.GetType().FullName == name))
                throw new InvalidOperationException("Missing OpenXR feature: " + name);
        foreach (var feature in features)
        {
            feature.enabled = Required.Contains(feature.GetType().FullName);
            EditorUtility.SetDirty(feature);
        }
#if ENABLE_PICO_OPENXR_SDK
        var pico = ByteDance.PICO.OpenXR.PXR_OpenXRProjectSetting.GetProjectConfig();
        pico.isHandTracking = true;
        pico.handTrackingSupportType = ByteDance.PICO.XR.HandTrackingSupport.ControllersAndHands;
        EditorUtility.SetDirty(pico);
#endif
        settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
        EditorUtility.SetDirty(settings);
        foreach (var plugin in PluginImporter.GetAllImporters().Where(p =>
            p.assetPath.StartsWith("Packages/com.rokid.openxr/", StringComparison.Ordinal) &&
            p.GetCompatibleWithPlatform(BuildTarget.Android)))
            plugin.SetIncludeInBuildDelegate(_ => false);
        var bindings = File.ReadAllText(InputActions);
        var picoBindings = bindings.Replace("<RokidAimHand>", "<MetaAimHand>");
        if (bindings != picoBindings)
        {
            File.WriteAllText(InputActions, picoBindings);
            AssetDatabase.ImportAsset(InputActions, ImportAssetOptions.ForceSynchronousImport);
        }

        PlayerSettings.SetApplicationIdentifier(target, "com.traecode.cutedefense.pico");
        PlayerSettings.Android.bundleVersionCode = 54;
        PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
        AssetDatabase.SaveAssets();

        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var selectable = new[] { "Chapter1_1", "Level_4", "Chapter1_3", "Chapter1_4",
            "Chapter2_1", "Chapter2_2", "Chapter2_3", "Chapter2_4" };
        var enabledNames = scenes.Select(Path.GetFileNameWithoutExtension).ToHashSet(StringComparer.Ordinal);
        if (scenes.Length == 0 || !scenes[0].EndsWith("/START.unity", StringComparison.Ordinal) ||
            selectable.Any(scene => !enabledNames.Contains(scene)))
            throw new InvalidOperationException("Expected START first and all selectable scenes from Chapters 1 and 2.");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        BuildReport report;
        Building = true;
        try
        {
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, target = BuildTarget.Android,
                locationPathName = output, options = BuildOptions.None });
        }
        finally { Building = false; }
        if (report.summary.result != BuildResult.Succeeded || !File.Exists(output))
            throw new InvalidOperationException("PICO build failed: " + report.summary.result);
        Debug.Log("PICO_BUILD_SUCCEEDED " + output);
    }
}

public sealed class PicoLauncherIcon : IPostGenerateGradleAndroidProject
{
    const string Art = "Assets/_Game/Art/Branding";
    public int callbackOrder => 10000;

    public void OnPostGenerateGradleAndroidProject(string unityLibrary)
    {
        if (!PicoMenuBuild.Building) return;
        var launcher = Path.GetFullPath(Path.Combine(unityLibrary, "../launcher/src/main"));
        var manifestPath = Path.Combine(launcher, "AndroidManifest.xml");
        var manifest = XDocument.Load(manifestPath);
        var application = manifest.Root?.Element("application") ??
            throw new InvalidOperationException("Generated launcher manifest has no application element.");
        var res = Path.Combine(launcher, "res");
        var mipmap = Directory.CreateDirectory(Path.Combine(res, "mipmap-mdpi")).FullName;
        File.Copy(Path.Combine(Art, "Launcher.png"), Path.Combine(mipmap, "ic_spatial_launcher.png"), true);
        var drawable = Directory.CreateDirectory(Path.Combine(res, "drawable-nodpi")).FullName;
        // PICO's arrays list layers front to back, with a matching SDF for each.
        WriteLayer(drawable, "foreground", "LauncherForeground.png");
        WriteLayer(drawable, "background", "LauncherBackground.png");
        var values = Directory.CreateDirectory(Path.Combine(res, "values")).FullName;
        new XDocument(new XElement("resources",
            IconArray("icon_3d_list", ""), IconArray("icon_sdf_list", "_sdf")))
            .Save(Path.Combine(values, "drawables_3d.xml"));
        XNamespace android = "http://schemas.android.com/apk/res/android";
        application.SetAttributeValue(android + "icon", "@mipmap/ic_spatial_launcher");
        foreach (var (name, resource) in new[] { ("icon.3d.list", "icon_3d_list"), ("icon.sdf.list", "icon_sdf_list") })
        {
            var metadata = application.Elements("meta-data")
                .FirstOrDefault(element => (string)element.Attribute(android + "name") == name);
            if (metadata == null)
            {
                metadata = new XElement("meta-data", new XAttribute(android + "name", name));
                application.Add(metadata);
            }
            metadata.SetAttributeValue(android + "resource", "@array/" + resource);
        }
        manifest.Save(manifestPath);
    }

    static XElement IconArray(string name, string suffix) => new XElement("array",
        new XAttribute("name", name),
        new XElement("item", "@drawable/cute_defense_foreground" + suffix),
        new XElement("item", "@drawable/cute_defense_background" + suffix));

    static void WriteLayer(string output, string name, string source)
    {
        var path = Path.Combine(Art, source);
        var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        Texture2D sdf = null;
        try
        {
            if (!ImageConversion.LoadImage(image, File.ReadAllBytes(path)))
                throw new InvalidOperationException("Could not load launcher layer: " + path);
            File.Copy(path, Path.Combine(output, "cute_defense_" + name + ".png"), true);
            sdf = new IconSdfGeneratorService().Generate(image);
            File.WriteAllBytes(Path.Combine(output, "cute_defense_" + name + "_sdf.png"), sdf.EncodeToPNG());
        }
        finally
        {
            if (sdf != null) UnityEngine.Object.DestroyImmediate(sdf);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
