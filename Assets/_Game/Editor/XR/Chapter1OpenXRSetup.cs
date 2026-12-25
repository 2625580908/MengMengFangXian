using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace CuteDefense.EditorXR
{
    // Explicit one-time configuration; no menu or automatic scene mutation.
    public static class Chapter1OpenXRSetup
    {
        const BuildTargetGroup Target = BuildTargetGroup.Android;
        const string Loader = "UnityEngine.XR.OpenXR.OpenXRLoader";
        public static void SelectProvider()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Leave Play Mode before configuring XR");
            var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(Target);
            if (general == null || general.AssignedSettings == null) throw new InvalidOperationException("Android XR settings are missing");
            var manager = general.AssignedSettings;
            foreach (var loader in manager.activeLoaders.ToArray())
                if (loader != null && loader.GetType().FullName != Loader && !XRPackageMetadataStore.RemoveLoader(manager, loader.GetType().FullName, Target))
                    throw new InvalidOperationException("Could not remove loader " + loader.name);
            if (!XRPackageMetadataStore.AssignLoader(manager, Loader, Target)) throw new InvalidOperationException("Could not select installed OpenXR loader");
            // Preserve the existing Android-only manual startup in VRPointerInput.
            manager.automaticLoading = false;
            manager.automaticRunning = false;
            general.InitManagerOnStart = false;
            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(general);
            ByteDance.PICO.XR.Editor.PXR_Utils.UpdateSDKSymbols();
            AssetDatabase.SaveAssets();
            Debug.Log("CH1_OPENXR_PROVIDER_SELECTED; next run ConfigureFeatures after domain reload");
        }
        public static void ConfigureFeatures()
        {
            FeatureHelpers.RefreshFeatures(Target);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(Target);
            if (settings == null) throw new InvalidOperationException("Android OpenXR settings missing");
            string[] required = {
                "ByteDance.PICO.OpenXR.PICOFeature",
                "ByteDance.PICO.OpenXR.OpenXRExtensions",
                "ByteDance.PICO.OpenXR.Interactions.PICO4ControllerProfile",
                "UnityEngine.XR.Hands.OpenXR.HandTracking",
                "UnityEngine.XR.OpenXR.Features.Interactions.HandInteractionProfile",
                "ByteDance.PICO.OpenXR.PassthroughFeature"
            };
            var features = settings.GetFeatures<OpenXRFeature>();
            foreach (string name in required)
            {
                var feature = features.SingleOrDefault(f => f != null && f.GetType().FullName == name);
                if (feature == null) throw new InvalidOperationException("Installed feature unavailable after reload: " + name);
                feature.enabled = true;
                EditorUtility.SetDirty(feature);
            }
#if ENABLE_PICO_OPENXR_SDK
            var pico = ByteDance.PICO.OpenXR.PXR_OpenXRProjectSetting.GetProjectConfig();
            pico.isHandTracking = true;
            pico.handTrackingSupportType = ByteDance.PICO.XR.HandTrackingSupport.ControllersAndHands;
            EditorUtility.SetDirty(pico);
#else
            throw new InvalidOperationException("PICO OpenXR mode has not compiled after provider selection");
#endif
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Verify();
        }
        public static void Verify()
        {
            var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(Target);
            if (general == null || general.AssignedSettings.activeLoaders.Count != 1 || !(general.AssignedSettings.activeLoaders[0] is OpenXRLoader))
                throw new InvalidOperationException("Android must select exactly one OpenXR provider");
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(Target);
            var enabled = settings.GetFeatures<OpenXRFeature>().Where(f => f != null && f.enabled).Select(f => f.GetType().FullName).ToArray();
            string[] required = { "ByteDance.PICO.OpenXR.PICOFeature", "ByteDance.PICO.OpenXR.OpenXRExtensions",
                "ByteDance.PICO.OpenXR.Interactions.PICO4ControllerProfile", "UnityEngine.XR.Hands.OpenXR.HandTracking",
                "UnityEngine.XR.OpenXR.Features.Interactions.HandInteractionProfile", "ByteDance.PICO.OpenXR.PassthroughFeature" };
            foreach (string feature in required)
                if (!enabled.Contains(feature)) throw new InvalidOperationException("Required feature not enabled: " + feature);
            var symbols = PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.Android).Split(';');
            if (!symbols.Contains("ENABLE_PICO_OPENXR_SDK") || symbols.Contains("ENABLE_PICO_XR_SDK"))
                throw new InvalidOperationException("PICO runtime symbols are inconsistent");
#if ENABLE_PICO_OPENXR_SDK
            var pico = ByteDance.PICO.OpenXR.PXR_OpenXRProjectSetting.GetProjectConfig();
            if (!pico.isHandTracking || pico.handTrackingSupportType != ByteDance.PICO.XR.HandTrackingSupport.ControllersAndHands)
                throw new InvalidOperationException("PICO project hand metadata missing");
#endif
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/chapter1-development-20261022"));
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "openxr-configuration.txt"), "Provider=" + general.AssignedSettings.activeLoaders[0].GetType().FullName + "\nEnabled=" + string.Join("\n", enabled) + "\nDevice runtime acceptance remains pending.\n");
            Debug.Log("CH1_OPENXR_CONFIG_VERIFIED " + string.Join(", ", enabled));
        }
    }
}
