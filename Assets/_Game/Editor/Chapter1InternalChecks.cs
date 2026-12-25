using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Chapter1InternalChecks
{
    [Serializable] class CheckResult { public string name; public bool passed; public string error; }
    [Serializable] class Report { public string unity; public string scope; public List<CheckResult> checks = new List<CheckResult>(); }
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Run explicit checks in Edit Mode");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var report = new Report { unity = Application.unityVersion, scope = "Module behavior checks; not Play Mode, Android build or PICO device acceptance" };
        Check(report, "phase-and-economy", CuteDefense.EditorData.LevelPhaseChecks.Run);
        Check(report, "combat", CuteDefense.EditorData.Chapter1CombatChecks.Run);
        Check(report, "routes-and-mechanisms", ChapterOneRouteChecks.Run);
        var path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/chapter1-development-20261022/module-checks.json"));
        File.WriteAllText(path, JsonUtility.ToJson(report, true));
        if (report.checks.Exists(c => !c.passed)) throw new Exception("CH1 module checks failed; see " + path);
        Debug.Log("CH1_MODULE_CHECKS_PASS " + path);
    }
    static void Check(Report report, string name, Action run)
    {
        var result = new CheckResult { name = name };
        try { run(); result.passed = true; }
        catch (Exception e) { result.error = e.ToString(); Debug.LogWarning("CH1_CHECK_FAILED " + name + " " + e); }
        report.checks.Add(result);
    }
}
