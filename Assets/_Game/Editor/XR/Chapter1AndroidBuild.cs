using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CuteDefense.EditorXR
{
    public static class Chapter1AndroidBuild
    {
        [Serializable] class Result
        {
            public string target, result, output;
            public int errors, warnings;
            public ulong bytes;
            public double seconds;
        }
        public static void Run()
        {
            Chapter1OpenXRSetup.Verify();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length != 6 || !scenes[0].EndsWith("/START.unity") || scenes.Skip(1).Where((s,i) => !s.EndsWith("/Chapter1_" + (i + 1) + ".unity")).Any())
                throw new InvalidOperationException("Build must contain START followed by exactly five Chapter1 scenes");
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/chapter1-development-20261022"));
            Directory.CreateDirectory(folder);
            var output = Path.Combine(folder, "Chapter1MVP.apk");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = scenes, target = BuildTarget.Android, locationPathName = output,
                options = BuildOptions.Development
            });
            var summary = report.summary;
            File.WriteAllText(Path.Combine(folder, "android-build.json"), JsonUtility.ToJson(new Result {
                target = summary.platform.ToString(), result = summary.result.ToString(), output = output,
                errors = summary.totalErrors, warnings = summary.totalWarnings, bytes = summary.totalSize,
                seconds = summary.totalTime.TotalSeconds
            }, true));
            if (summary.result != BuildResult.Succeeded) throw new Exception("CH1 Android build failed: " + summary.result);
            Debug.Log("CH1_ANDROID_BUILD_PASS " + output);
        }
    }
}
