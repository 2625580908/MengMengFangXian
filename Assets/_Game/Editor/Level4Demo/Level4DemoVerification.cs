using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Explicit post-change checks of real gameplay; no menu and no automatic scene writes.
[InitializeOnLoad]
public static class Level4DemoVerification
{
    const string Key = "Level4DemoVerification.Active";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/level4-feedback-20261104"));
    static Report report;
    static Level4DemoUI ui;
    static TabletopLevel table;
    static Level4RecordingView view;
    static double wallStart;
    static int prepared = -1, frame = -1, phase;
    static float waveStart, began, lastOperation, lastShot;
    static bool finishing, restarted, occupiedSwitch;
    static readonly Dictionary<RollingStone, Vector3> eggPositions = new Dictionary<RollingStone, Vector3>();
    static int pendingRabbitFrame = -1;
    static Vector3 pendingRabbitPoint;
    static AudioManager observedAudio;
    static readonly Dictionary<EnemyBase, string> previousCombo = new Dictionary<EnemyBase, string>();
    static void ObserveSound(string name)
    {
        var entry = report.sounds.Find(x => x.name == name);
        if (entry == null) { entry = new SoundCount { name = name }; report.sounds.Add(entry); }
        entry.count++;
    }
    static Level4DemoVerification()
    {
        if (!SessionState.GetBool(Key, false)) return;
        report = JsonUtility.FromJson<Report>(File.ReadAllText(PathOf("play-report.json")));
        wallStart = EditorApplication.timeSinceStartup;
        Hook();
    }
    public static void Setup()
    {
        CuteDefense.EditorData.Level4CombatChecks.Run();
        Level4DemoSetup.Setup();
        Level4DemoSetup.Validate();
    }
    public static void FinalizeScene()
    {
        CuteDefense.EditorData.Level4CombatChecks.Run();
        Level4DemoSetup.RestoreOriginalEnemyVisuals();
        Level4DemoSetup.RepairRabbitPose();
        Level4DemoSetup.Validate();
    }
    public static void Run()
    {
        if (!Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Use an idle batch Editor; this runner controls its own exit.");
        Directory.CreateDirectory(Folder);
        File.WriteAllText(PathOf("play-trace.jsonl"), "");
        report = new Report { started = DateTime.UtcNow.ToString("O"), captureDelta = Time.captureDeltaTime,
            timeScale = Time.timeScale, vsync = QualitySettings.vSyncCount, targetFps = Application.targetFrameRate };
        EditorSceneManager.OpenScene(Level4DemoSetup.ScenePath);
        SessionState.SetBool(Key, true);
        report.stage = "entering"; Save(); Hook();
        wallStart = EditorApplication.timeSinceStartup;
        EditorApplication.EnterPlaymode();
    }
    static string PathOf(string name) => Path.GetFullPath(Path.Combine(Folder, name));
    static void Hook()
    {
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        Application.logMessageReceived -= Log; Application.logMessageReceived += Log;
    }
    static void Log(string message, string stack, LogType type)
    {
        if (report != null && (type == LogType.Error || type == LogType.Exception || type == LogType.Assert))
        {
            // This Editor-only assistant relay is not included in the Android player.
            // Preserve its full diagnostic separately rather than treating it as a game exception.
            if (stack.Contains("Unity.AI.Tracing") && stack.Contains("Unity.Relay.Editor"))
                report.editorDiagnostics.Add(message + "\n" + stack);
            else report.errors.Add(message + "\n" + stack);
            Save();
        }
    }
    static void Tick()
    {
        if (report == null || !SessionState.GetBool(Key, false)) return;
        try
        {
            if (finishing || report.stage == "exit")
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode) Exit();
                return;
            }
            if (EditorApplication.timeSinceStartup - wallStart > 600) { Finish("Post-change gameplay timed out"); return; }
            if (!Application.isPlaying || frame == Time.frameCount) return;
            frame = Time.frameCount;
            if (Time.timeSinceLevelLoad < .5f) return;
            if (report.stage == "menu")
            {
                var buttons = Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None);
                var entry = buttons.FirstOrDefault(x => x.name == "Stage 1-2");
                if (entry == null)
                {
                    var chapter = buttons.FirstOrDefault(x => x.name == "Chapter 1" && x.interactable);
                    if (chapter != null) chapter.onClick.Invoke();
                    return;
                }
                report.menuEntryWorked = entry.interactable;
                report.stage = "return"; Save(); entry.onClick.Invoke(); return;
            }
            if (table == null || ui == null)
            {
                table = Object.FindFirstObjectByType<TabletopLevel>();
                ui = Object.FindFirstObjectByType<Level4DemoUI>();
                if (table == null || ui == null || ui.WaveButton == null) return;
                view = table.GetComponent<Level4RecordingView>();
                view.resolution = new Vector2Int(1280, 720);
                var camera = view.EnsureCamera();
                var head = Camera.main;
                if (head == null)
                {
                    var go = new GameObject("Temporary verification head pose"); go.tag = "MainCamera";
                    head = go.AddComponent<Camera>(); head.enabled = false;
                }
                head.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                Time.captureDeltaTime = .05f; Time.timeScale = 1; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
                if (report.stage != "restart" && report.stage != "return") { began = Time.time; report.stage = "playing"; }
                if (report.stage != "restart") Capture("01-board-and-ui"); Save();
            }
            if (report.stage == "return")
            {
                report.menuEntryWorked &= gameObjectSceneIsLevel4();
                report.gameplayHandRayVisuals = VRPointerInput.VerifyGameplayHandRays();
                Finish(null); return;
            }
            if (report.stage == "restart")
            {
                if (LevelStatus.Round == 0 && LevelStatus.Lives == LevelContext.Current.Config.StartLives &&
                    LevelStatus.EnemyBaseList.Count == 0 && table.GetComponentsInChildren<TowerSlotBinding>().All(x => x.Level == 1))
                {
                    report.restartReset = true; Capture("09-restarted"); report.stage = "menu"; Save();
                    SceneManager.LoadScene("START"); table = null; ui = null;
                }
                return;
            }
            var manager = StatusManager.Current;
            if (manager == null) return;
            var presentation = table.GetComponent<Level4CombatPresentation>();
            if (observedAudio != AudioManager.Instance && AudioManager.Instance != null)
            {
                observedAudio = AudioManager.Instance;
                // Exercise out-of-order loop release/reuse before recording natural combat sounds.
                var sfx = GameObject.Find("SFXSource").GetComponent<AudioSource>();
                float volume = sfx.volume;
                observedAudio.SfxVolumeChanged(0);
                int a = observedAudio.PlaySFXLoop("Laser_continue"), b = observedAudio.PlaySFXLoop("Laser_continue");
                var stillPlaying = observedAudio.sfxSources[b];
                observedAudio.StopSFXLoop(a);
                int c = observedAudio.PlaySFXLoop("Laser_continue");
                observedAudio.StopSFXLoop(b);
                report.loopReuseWorked = a >= 0 && b != a && c == a && stillPlaying != null && !stillPlaying.gameObject.activeSelf && observedAudio.sfxSources.ContainsKey(c);
                observedAudio.StopSFXLoop(c); observedAudio.StopSFXLoop(c);
                report.loopReuseWorked &= observedAudio.sfxSources.Count == 0;
                observedAudio.SfxVolumeChanged(volume);
                observedAudio.SfxPlayed += ObserveSound;
            }
            report.statusIconsObserved |= presentation.ActiveStatusIcons > 0;
            report.wetIcons = Mathf.Max(report.wetIcons, presentation.ActiveIcons(CombatElement.Water));
            report.fireIcons = Mathf.Max(report.fireIcons, presentation.ActiveIcons(CombatElement.Fire));
            report.iceIcons = Mathf.Max(report.iceIcons, presentation.ActiveIcons(CombatElement.Ice));
            report.electricIcons = Mathf.Max(report.electricIcons, presentation.ActiveIcons(CombatElement.Electric));
            if (!report.fullBeamObserved)
            {
                var core = table.GetComponentsInChildren<LineRenderer>(true).FirstOrDefault(x => x.name.StartsWith("Eye beam core") && x.gameObject.activeInHierarchy && x.enabled && x.positionCount == 2 && Mathf.Abs(Vector3.Distance(x.GetPosition(0), x.GetPosition(1)) / TabletopLevel.UnitScale - 7.83f) < .03f && x.startWidth / TabletopLevel.UnitScale < .1f && x.startWidth > 0);
                if (core != null)
                {
                    report.fullBeamObserved = true;
                    var framing = new GameObject("Temporary actual beam framing");
                    framing.transform.position = (core.GetPosition(0) + core.GetPosition(1)) * .5f;
                    CaptureFocus("10-full-penguin-beam", framing.transform);
                    Object.DestroyImmediate(framing);
                }
            }
            var legacyMaster = Object.FindFirstObjectByType<ButtonMaster>();
            report.legacyUiRestored = legacyMaster != null && legacyMaster.enabled && ui.HudCanvas != null && GameObject.Find("Level4 battle HUD") == null;
            report.rabbitShots = AnimalAttackVfx.RabbitShots;
            report.waterImpacts = AnimalAttackVfx.WaterImpacts;
            if (AnimalAttackVfx.RabbitImpacts > report.rabbitImpacts && report.rabbitImpacts == 0)
            {
                pendingRabbitFrame = Time.frameCount + 1;
                pendingRabbitPoint = AnimalAttackVfx.LastRabbitImpactPosition;
            }
            if (pendingRabbitFrame >= 0 && Time.frameCount >= pendingRabbitFrame)
            {
                var focus = new GameObject("Temporary actual impact framing");
                focus.transform.position = pendingRabbitPoint;
                CaptureFocus("07-rabbit-electric-impact", focus.transform);
                Object.DestroyImmediate(focus);
                pendingRabbitFrame = -1;
            }
            report.rabbitImpacts = AnimalAttackVfx.RabbitImpacts;
            foreach (var egg in Object.FindObjectsByType<RollingStone>(FindObjectsSortMode.None))
            {
                if (!egg.IsChapterShot) continue;
                Vector3 point = TabletopLevel.Local(egg.transform.position);
                if (!report.eggDescended && eggPositions.TryGetValue(egg, out var previous) &&
                    point.y < previous.y - .01f && Vector3.Distance(point, previous) < 1)
                {
                    report.eggDescended = true;
                    CaptureFocus("04-egg-rolling-down-slope", egg.transform);
                }
                eggPositions[egg] = point;
            }
            if (presentation.FreezeEffects > report.freezeEffects)
                CaptureFocus("05-real-freeze", LevelStatus.EnemyBaseList.FirstOrDefault(x=>x!=null&&x.IsFrozen)?.transform);
            if (presentation.ExpandedConductionEffects > report.expandedConductionEffects && report.expandedConductionEffects == 0)
                CaptureFocus("06-real-conduction", LevelStatus.EnemyBaseList.FirstOrDefault(x=>x!=null&&!x.isdead&&x.HasElement(CombatElement.Electric,Time.time))?.transform);
            report.freezeEffects = presentation.FreezeEffects;
            report.conductionEffects = presentation.ConductionEffects;
            report.expandedConductionEffects = presentation.ExpandedConductionEffects;
            report.maxEnemies = Mathf.Max(report.maxEnemies, LevelStatus.EnemyBaseList.Count);
            foreach (var enemy in LevelStatus.EnemyBaseList)
            {
                if (!Chapter1Combat.CanHit(enemy)) continue;
                string combo = string.Join("+", new[] { CombatElement.Water, CombatElement.Ice, CombatElement.Fire, CombatElement.Electric }
                    .Where(x => enemy.HasElement(x, Time.time)).Select(x => x.ToString()));
                if (combo.Contains("+") && (!previousCombo.TryGetValue(enemy, out string prior) || prior != combo))
                {
                    previousCombo[enemy] = combo;
                    var path = enemy.GetComponent<EnemyPathFollower>();
                    string sample = "wave=" + LevelStatus.Round + " road=" + path.RoadIndex + " " + table.Graph.roads[path.RoadIndex].name + " enemy=" + enemy.element + " combo=" + combo;
                    if (!report.combinations.Contains(sample)) report.combinations.Add(sample);
                }
                if (enemy.HasElement(CombatElement.Fire, Time.time)) report.fireObserved = true;
                if (enemy.HasElement(CombatElement.Ice, Time.time)) report.iceObserved = true;
                if (enemy.HasElement(CombatElement.Electric, Time.time)) report.electricObserved = true;
                var follower = enemy.GetComponent<EnemyPathFollower>();
                int mechanism = table.Graph.roads[follower.RoadIndex].mechanism;
                if (!occupiedSwitch && mechanism >= 0 && Time.time - began > 3)
                {
                    var bridge = table.GetComponentsInChildren<TabletopMechanism>().Single(x => x.id == mechanism);
                    int before = bridge.SuccessfulOperations;
                    bridge.Activate(bridge.id);
                    report.switchWithEnemyAccepted = bridge.SuccessfulOperations == before + 1;
                    occupiedSwitch = true;
                }
            }
            if (manager.Phase == LevelPhase.Won || manager.Phase == LevelPhase.Lost)
            {
                report.outcome = manager.Phase.ToString(); report.endLives = LevelStatus.Lives;
                report.completedRounds = LevelStatus.Round;
                Capture("08-settlement");
                report.stage = "restart"; Save();
                restarted = true; ui.RestartButton.onClick.Invoke(); table = null; ui = null;
                return;
            }
            if (Time.time - began > 420) { Finish("Game-time bound exceeded; inspect route/coverage logs"); return; }
            if (manager.Phase == LevelPhase.Preparing)
            {
                if (prepared != LevelStatus.Round)
                {
                    prepared = LevelStatus.Round; phase = 0;
                    if (prepared == 0)
                    {
                        ui.TogglePause(); report.pauseWorked = Time.timeScale == 0; ui.TogglePause();
                        var rabbit = table.GetComponentsInChildren<TowerSlotBinding>().Single(x => x.slotId == "slot.exit");
                        ui.SelectTower(rabbit); CaptureFocus("02-rabbit-upgrade-card", rabbit.transform);
                        int money = LevelStatus.Money; ui.UpgradeButton.onClick.Invoke();
                        report.upgradeWorked = rabbit.Level == 2 && LevelStatus.Money == money - 100;
                        CaptureFocus("03-upgrade-completed", rabbit.transform); ui.SelectTower(null);
                    }
                    else
                    {
                        foreach (string slot in new[] { "slot.penguins", "slot.octopus", "slot.middle", "slot.chicken", "slot.exit" })
                        {
                            var tower = table.GetComponentsInChildren<TowerSlotBinding>().Single(x => x.slotId == slot);
                            if (tower.Level >= 2 || LevelStatus.Money < tower.UpgradeCost) continue;
                            ui.SelectTower(tower); ui.UpgradeButton.onClick.Invoke(); break;
                        }
                        ui.SelectTower(null);
                    }
                    SetBridge(2, false); SetBridge(1, false); SetBridge(0, prepared % 2 == 1);
                    Save();
                }
                if (manager.CanStartRound)
                { ui.WaveButton.onClick.Invoke(); waveStart = Time.time; report.startedRounds++; Capture("wave-" + report.startedRounds + "-begin"); Save(); }
            }
            else if (manager.Phase == LevelPhase.Combat)
            {
                if (phase == 0 && Time.time - waveStart > 8) { Capture("wave-" + LevelStatus.Round + "-battle"); phase = 1; }
                if (Time.time - lastOperation > 14)
                { lastOperation = Time.time; var bridge = table.GetComponentsInChildren<TabletopMechanism>().Single(x => x.id == 0); bridge.Activate(0); }
                if (Time.time - lastShot > 12)
                {
                    lastShot = Time.time;
                    File.AppendAllText(PathOf("play-trace.jsonl"), JsonUtility.ToJson(new Trace { time=Time.time-began, round=LevelStatus.Round,
                        lives=LevelStatus.Lives, enemies=LevelStatus.EnemyBaseList.Count, freezes=report.freezeEffects, arcs=report.conductionEffects,
                        roads=string.Join(";",LevelStatus.EnemyBaseList.Where(x=>x!=null&&!x.isdead).Select(x=>x.GetComponent<EnemyPathFollower>().RoadIndex+":"+x.CurrentHealth.ToString("0"))) })+"\n");
                    Save();
                }
            }
        }
        catch (Exception e) { Finish(e.ToString()); }
    }
    static bool gameObjectSceneIsLevel4() => table != null && table.gameObject.scene.name == "Level_4";
    static void SetBridge(int id, bool desired)
    {
        var bridge = table.GetComponentsInChildren<TabletopMechanism>().Single(x => x.id == id);
        if (bridge.RequestedAlternate != desired) bridge.Activate(id);
    }
    static void Capture(string name)
    {
        if (view == null) return;
        var camera = view.EnsureCamera();
        if (ui != null)
        {
            ui.SendMessage("Refresh", SendMessageOptions.DontRequireReceiver);
            ui.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
        }
        Canvas.ForceUpdateCanvases(); camera.Render();
        var rt = view.Output; var previous = RenderTexture.active; RenderTexture.active = rt;
        var pixels = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        try { pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0); pixels.Apply(); File.WriteAllBytes(PathOf(name+".png"),pixels.EncodeToPNG()); }
        finally { RenderTexture.active=previous; Object.DestroyImmediate(pixels); }
    }
    static void CaptureFocus(string name, Transform target)
    {
        if (view == null) return;
        view.SetFocus(target); Capture(name); view.ClearFocus();
    }
    static void Finish(string error)
    {
        if (finishing) return; finishing=true;
        report.failure=error; report.stage="exit"; Save();
        Time.captureDeltaTime=report.captureDelta; Time.timeScale=report.timeScale;
        QualitySettings.vSyncCount=report.vsync; Application.targetFrameRate=report.targetFps;
        EditorApplication.ExitPlaymode();
    }
    static void Exit()
    {
        report.passed=string.IsNullOrEmpty(report.failure)&&report.errors.Count==0&&report.outcome=="Won"&&report.restartReset&&report.menuEntryWorked&&report.upgradeWorked&&
            report.pauseWorked&&report.loopReuseWorked&&report.statusIconsObserved&&report.switchWithEnemyAccepted&&report.freezeEffects>0&&report.expandedConductionEffects>0&&report.fireObserved&&
            report.legacyUiRestored&&report.eggDescended&&report.rabbitShots>0&&report.rabbitImpacts>0;
        report.audioRestored = new[] { "whoosh_swish_high_fast_04", "Crocodile_hit_1", "bubble_effect_04", "waterball_drop", "GetHit", "Die_M", "egg", "DBCK Rock Cobbles Drop Single", "Laser_continue", "Rabbit charge snap", "Rabbit electric pop" }
            .All(name => report.sounds.Any(x => string.Equals(x.name,name,StringComparison.OrdinalIgnoreCase) && x.count > 0));
        report.passed &= report.audioRestored && report.gameplayHandRayVisuals >= 2 && report.fullBeamObserved;
        report.stage="finished"; report.finished=DateTime.UtcNow.ToString("O"); Save(); SessionState.SetBool(Key,false);
        Debug.Log("LEVEL4_POST_CHANGE_"+(report.passed?"PASS":"FAIL")+" "+PathOf("play-report.json")); EditorApplication.Exit(report.passed?0:1);
    }
    static void Save() { File.WriteAllText(PathOf("play-report.json"),JsonUtility.ToJson(report,true)); }
    public static void BuildAndroid()
    {
        Directory.CreateDirectory(Folder);
        var paths = EditorBuildSettings.scenes.Where(x=>x.enabled).Select(x=>x.path).ToArray();
        if (!paths.Contains(Level4DemoSetup.ScenePath)) throw new InvalidOperationException("Level4 missing from build scenes");
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes=paths,target=BuildTarget.Android,
            locationPathName=PathOf("萌萌防线_Level4_参赛Demo.apk"),options=BuildOptions.Development });
        File.WriteAllText(PathOf("android-build.json"),JsonUtility.ToJson(new AndroidBuildResult { outcome=result.summary.result.ToString(),
            errors=result.summary.totalErrors,bytes=result.summary.totalSize,seconds=result.summary.totalTime.TotalSeconds },true));
        if(result.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("Android build failed");
    }
    [Serializable] sealed class Report
    {
        public string started,finished,stage,failure,outcome;
        public bool passed,upgradeWorked,pauseWorked,switchWithEnemyAccepted,restartReset,menuEntryWorked,fireObserved,iceObserved,electricObserved,legacyUiRestored,eggDescended,audioRestored,loopReuseWorked,statusIconsObserved,fullBeamObserved;
        public int startedRounds,completedRounds,endLives,maxEnemies,gameplayHandRayVisuals,wetIcons,fireIcons,iceIcons,electricIcons,freezeEffects,conductionEffects,expandedConductionEffects,vsync,targetFps,rabbitShots,rabbitImpacts,waterImpacts;
        public float captureDelta,timeScale;
        public List<string> errors=new List<string>();
        public List<SoundCount> sounds = new List<SoundCount>();
        public List<string> combinations = new List<string>();
        public List<string> editorDiagnostics=new List<string>();
    }
    [Serializable] sealed class SoundCount { public string name; public int count; }
    [Serializable] sealed class Trace { public float time; public int round,lives,enemies,freezes,arcs; public string roads; }
    [Serializable] sealed class AndroidBuildResult { public string outcome;public int errors;public ulong bytes;public double seconds; }
}
