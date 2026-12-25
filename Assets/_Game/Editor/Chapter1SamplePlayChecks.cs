using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using CuteDefense.Chapter1;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Explicit batch entry: -executeMethod Chapter1SamplePlayChecks.Run, without -quit.
// Only Chapter1_1 enters Play. Level_4 is opened read-only in Edit Mode for the layout baseline.
// SessionState restores only this explicit run across Enter/Exit Play domain reloads. No device input is synthesized.
[InitializeOnLoad]
public static class Chapter1SamplePlayChecks
{
    const string Source = "Assets/_Game/Scenes/Level_4.unity", Sample = "Assets/_Game/Scenes/Chapter1_1.unity";
    const string Active = "Chapter1SamplePlayChecks.Active", Key = "CuteDefense.Chapter1.Completed";
    const double WallLimit = 900, TransitionLimit = 30;
    const float WaveLimit = 240;
    static Report report;
    static Chapter1UI ui;
    static TowerSlotBinding tower;
    static StatusManager manager, beforeRestart;
    static RoundSpawner[] spawners;
    static WaveResult wave;
    static int frame = -1, prepared = -1, pauseFrame = -1;
    static float preparingAt, combatAt, pausedAt;
    static double transitionAt, frameAt;
    static bool finishing, enteredReload;
    static readonly Dictionary<EnemyBase, EnemySample> enemies = new Dictionary<EnemyBase, EnemySample>();

    static Chapter1SamplePlayChecks()
    {
        if (!SessionState.GetBool(Active, false)) return;
        try { Load(); enteredReload = report.stage == "enter"; finishing = report.stage == "exit"; Hook(); }
        catch { /* Resume restores the separate progress backup if the checkpoint cannot be read. */ }
        EditorApplication.delayCall += Resume;
    }
    static double Now => EditorApplication.timeSinceStartup;
    static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static string Output => Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/chapter1-sample-1-1-20261022/sample-play.json"));
    static void Load() { report = JsonUtility.FromJson<Report>(File.ReadAllText(Output)); transitionAt = frameAt = Now; }
    static void Hook()
    {
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged -= State; EditorApplication.playModeStateChanged += State;
        Application.logMessageReceived -= Capture; Application.logMessageReceived += Capture;
    }
    public static void Run()
    {
        Check(Application.isBatchMode, "Use batchmode; the explicit checker exits the Editor itself");
        Check(!SessionState.GetBool(Active, false), "Sample check already active");
        Directory.CreateDirectory(Path.GetDirectoryName(Output));
        // Retain an earlier result rather than overwriting the only failure evidence.
        if (File.Exists(Output)) File.Copy(Output, Path.ChangeExtension(Output, ".previous-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".json"));
        report = new Report { startedUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion,
            hadProgress = PlayerPrefs.HasKey(Key), progressRaw = PlayerPrefs.GetInt(Key, 0),
            capture = Time.captureDeltaTime, scale = Time.timeScale, vsync = QualitySettings.vSyncCount, targetFps = Application.targetFrameRate };
        SessionState.SetBool(Active + ".had", report.hadProgress); SessionState.SetInt(Active + ".raw", report.progressRaw);
        SessionState.SetBool(Active, true); transitionAt = frameAt = Now; Hook(); Save();
        try
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Start in Edit Mode");
            for (int i = 0; i < SceneManager.sceneCount; i++) Check(!SceneManager.GetSceneAt(i).isDirty, "Save open scenes before running");
            Check(File.Exists(Source) && File.Exists(Sample), "Generate the Level4-derived Chapter1_1 sample first");
            report.sourceHash = Hash(Source);
            EditorSceneManager.OpenScene(Source, OpenSceneMode.Single);
            var basis = Object.FindAnyObjectByType<TabletopLevel>(); Check(basis != null, "Original TabletopLevel missing");
            report.sourceArt = Art(basis); report.sourceScale = basis.transform.localScale;
            EditorSceneManager.OpenScene(Sample, OpenSceneMode.Single);
            var sample = Object.FindAnyObjectByType<TabletopLevel>(); Check(sample != null, "Sample TabletopLevel missing");
            var actual = Art(sample).ToDictionary(x => x.path);
            foreach (var original in report.sourceArt)
            {
                if (!actual.TryGetValue(original.path, out var found)) { report.layoutDifferences.Add("Missing: " + original.path); continue; }
                if (found.mesh != original.mesh || !found.materials.SequenceEqual(original.materials)
                    || Vector3.Distance(found.position, original.position) > .001f || Quaternion.Angle(found.rotation, original.rotation) > .05f
                    || Vector3.Distance(found.scale, original.scale) > .001f)
                    report.layoutDifferences.Add("Mesh/material/relative pose changed: " + original.path);
            }
            Check(Vector3.Distance(sample.transform.localScale, report.sourceScale) < .0001f, "Sample changed original board scale");
            Check(report.sourceArt.Count > 0 && report.layoutDifferences.Count == 0, "Original visible approved-art layout differs; inspect layoutDifferences");
            report.layoutPreserved = true; report.sceneHash = AssetDatabase.GetAssetDependencyHash(Sample).ToString();
            report.stage = "enter"; Save(); EditorApplication.EnterPlaymode();
        }
        catch (Exception e) { Finish(e.ToString()); }
    }
    static string Hash(string path) { using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path))).Replace("-", ""); }
    static string AssetId(Object asset) => asset != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long id) ? guid + ":" + id : asset != null ? asset.name : "null";
    static string RelativePath(Transform node, Transform root)
    {
        if (node == root) return "";
        int occurrence = 0;
        for (int i = 0; i < node.GetSiblingIndex(); i++) if (node.parent.GetChild(i).name == node.name) occurrence++;
        return RelativePath(node.parent, root) + "/" + node.name + "[" + occurrence + "]";
    }
    static List<ArtRecord> Art(TabletopLevel table)
    {
        var root = table.GetComponentsInChildren<Transform>(true).SingleOrDefault(x => x.name == "Level4 approved art");
        Check(root != null, "Complete Level4 approved art hierarchy missing");
        return root.GetComponentsInChildren<Renderer>(true).Where(x => x.enabled && x.gameObject.activeInHierarchy && (x is MeshRenderer || x is SkinnedMeshRenderer))
            .Select(x => new ArtRecord { path = RelativePath(x.transform, root),
                mesh = AssetId(x is SkinnedMeshRenderer skin ? skin.sharedMesh : x.GetComponent<MeshFilter>()?.sharedMesh),
                materials = x.sharedMaterials.Select(AssetId).ToArray(), position = table.transform.InverseTransformPoint(x.transform.position),
                rotation = Quaternion.Inverse(table.transform.rotation) * x.transform.rotation,
                scale = new Vector3(x.transform.lossyScale.x / table.transform.lossyScale.x, x.transform.lossyScale.y / table.transform.lossyScale.y, x.transform.lossyScale.z / table.transform.lossyScale.z) }).ToList();
    }
    static void Resume()
    {
        if (!SessionState.GetBool(Active, false)) return;
        try
        {
            if (report == null) Load(); Hook();
            if (finishing || report.stage == "exit") { finishing = true; if (!EditorApplication.isPlayingOrWillChangePlaymode) Exit(); }
            else if (enteredReload || report.stage == "enter") { if (EditorApplication.isPlaying && report.stage == "enter") Entered(); }
            else Finish("Unexpected mid-game domain reload; runtime observations cannot be safely replayed");
        }
        catch (Exception e)
        {
            Application.logMessageReceived -= Capture; RestoreProgressBackup(); SessionState.SetBool(Active, false);
            Debug.LogException(e); EditorApplication.Exit(1);
        }
    }
    static void State(PlayModeStateChange state)
    {
        if (report == null) return;
        if (state == PlayModeStateChange.EnteredPlayMode && report.stage == "enter") Entered();
        if (state == PlayModeStateChange.ExitingPlayMode && !finishing) Finish("Unexpected Play Mode exit", false);
        if (state == PlayModeStateChange.EnteredEditMode && finishing) Exit();
    }
    static void Entered()
    {
        Time.captureDeltaTime = .02f; Time.timeScale = 1; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
        report.stage = "ready"; transitionAt = frameAt = Now; Save();
    }
    static void Tick()
    {
        if (report == null || !SessionState.GetBool(Active, false)) return;
        if (EditorApplication.isPlaying) EditorApplication.QueuePlayerLoopUpdate();
        try
        {
            if (finishing)
            {
                if (Now - transitionAt > TransitionLimit) { report.failures.Add("Exit Play exceeded 30 wall seconds"); Exit(); }
                else if (!EditorApplication.isPlayingOrWillChangePlaymode) Exit();
                return;
            }
            Check((DateTime.UtcNow - DateTime.Parse(report.startedUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)).TotalSeconds < WallLimit, "900-second wall timeout");
            Check(report.runtimeErrors.Count == 0, "Runtime/SDK/checker error captured; inspect runtimeErrors");
            if (!EditorApplication.isPlaying) { Check(Now - transitionAt < TransitionLimit, "Play entry timeout"); return; }
            Check(SceneManager.GetActiveScene().name == "Chapter1_1", "Checker left Chapter1_1 unexpectedly");
            if (frame == Time.frameCount) { Check(Now - frameAt < TransitionLimit, "Player loop stalled 30 wall seconds"); return; }
            frame = Time.frameCount; frameAt = Now;
            if (report.stage == "ready" || report.stage == "restart") { Ready(); return; }
            Observe();
            Check(ui.operations.All(x => x == null || !x.gameObject.activeInHierarchy || !x.interactable), "A mechanism operation became available");
            if (manager.Phase == LevelPhase.Won || manager.Phase == LevelPhase.Lost) { Terminal(); return; }
            if (report.stage == "upgrade")
            {
                int before = LevelStatus.Money; Click(ui.upgrades[0], "upgrade-Lv2");
                Check(tower.Level == 2 && LevelStatus.Money == before - 100 && tower.Refund == 100, "Lv2 upgrade did not charge/record 100");
                report.upgradeChecked = true; report.stage = "refund"; Save(); return;
            }
            if (report.stage == "refund")
            {
                int before = LevelStatus.Money; Click(ui.refunds[0], "preparation-refund");
                Check(tower.Level == 1 && LevelStatus.Money == before + 100 && tower.Refund == 0, "Preparation refund did not restore actual principal");
                report.refundChecked = true; report.stage = "reinvest"; Save(); return;
            }
            if (report.stage == "reinvest") { Click(ui.upgrades[0], "reinvest-Lv2"); Check(tower.Level == 2, "Reinvestment failed"); report.stage = "play"; Save(); return; }
            if (manager.Phase == LevelPhase.Preparing) Preparing(); else Combat();
        }
        catch (Exception e) { Finish(e.ToString()); }
    }
    static void Ready()
    {
        Check(Now - transitionAt < TransitionLimit, "Sample initialization/restart timeout");
        if (Time.timeSinceLevelLoad < .08f) return;
        var found = Object.FindObjectsByType<Chapter1UI>(FindObjectsSortMode.None).SingleOrDefault(x => !x.mainMenu && x.levelIndex == 1);
        var data = LevelContext.Current; var status = StatusManager.Current;
        if (found == null || data == null || !data.Ready || status == null) return;
        if (report.stage == "restart" && ReferenceEquals(status, beforeRestart)) return;
        Check(found.towers.Length == 1 && found.towers[0].slotId == "slot.exit", "Expected only the original slot.exit operable tower");
        ui = found; tower = ui.towers[0]; manager = status;
        Check(tower.Config != null && tower.Config.Special == Chapter1TowerSpecial.Crocodile, "slot.exit is not the configured crocodile");
        Check(data.Config.StartMoney == 120 && data.Config.StartLives == 8 && LevelStatus.Money == 120 && LevelStatus.Lives == 8, "Expected configured and actual 120 gold / 8 lives");
        Check(tower.Level == 1 && tower.Refund == 0 && LevelStatus.Round == 0 && LevelStatus.EnemyBaseList.Count == 0 && manager.Phase == LevelPhase.Preparing && manager.PreparationRemaining > 9.5f, "Fresh scene/restart retained state or skipped preparation");
        Check(data.definition.waves.rounds.Length == 3, "Sample must use three real rounds");
        Check(ui.operations.All(x => x == null || !x.gameObject.activeInHierarchy || !x.interactable)
            && !Object.FindObjectsByType<SwitchPathTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(x => x.isActiveAndEnabled), "Sample still exposes mechanism operations");
        Check(!Object.FindObjectsByType<TurretShoot>(FindObjectsSortMode.None).Any(x => x.isActiveAndEnabled && x != tower.GetComponent<TurretShoot>())
            && !Object.FindObjectsByType<TurretLazer>(FindObjectsSortMode.None).Any(x => x.isActiveAndEnabled)
            && !Object.FindObjectsByType<TurretThrowStone>(FindObjectsSortMode.None).Any(x => x.isActiveAndEnabled)
            && !Object.FindObjectsByType<TurrentAOE>(FindObjectsSortMode.None).Any(x => x.isActiveAndEnabled), "Another tower combat script remains operable");
        if (report.stage == "restart")
        {
            report.restartReset = true; Trace("restart-reset", "New manager; Lv1/zero principal/120 gold/8 lives/round0/empty field/ten-second preparation"); Finish(null); return;
        }
        report.definition = AssetDatabase.GetAssetPath(data.definition); report.definitionHash = AssetDatabase.GetAssetDependencyHash(report.definition).ToString();
        report.waveConfig = JsonUtility.ToJson(data.definition.waves); report.initialChecked = true;
        SelectTower(); preparingAt = Time.time - (10 - manager.PreparationRemaining);
        spawners = Object.FindObjectsByType<RoundSpawner>(FindObjectsSortMode.None); Check(spawners.Length == 1, "Expected one real spawner");
        spawners[0].ConfiguredEnemySpawned += Spawned;
        int before = LevelStatus.Round; Click(ui.startWave, "early-start-negative-probe", true);
        Check(manager.Phase == LevelPhase.Preparing && LevelStatus.Round == before, "Early start bypassed preparation");
        report.stage = "upgrade"; Trace("ready", "Only slot.exit, no mechanism operations; source approved-art structure preserved");
    }
    static void SelectTower()
    {
        Physics.SyncTransforms();
        var targets = tower.GetComponentsInChildren<TabletopHitProxy>(true).Select(x => x.GetComponent<Collider>()).Where(x => x != null && x.enabled && x.gameObject.activeInHierarchy);
        foreach (var collider in targets)
        {
            foreach (var direction in new[] { Vector3.up, Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                Vector3 origin = collider.bounds.center + direction * .3f;
                if (!collider.Raycast(new Ray(origin, -direction), out var hit, .6f)) continue;
                ui.SelectFromWorldHit(hit);
                if (ui.SelectedTower != tower) continue;
                report.selectionChecked = true; Trace("selection-handler", "Actual collider raycast -> Chapter1UI.SelectFromWorldHit -> slot.exit; not an XR/WorldClicked device delivery test"); return;
            }
        }
        throw new InvalidOperationException("No actual tower hit proxy could select slot.exit through Chapter1UI");
    }
    static void Preparing()
    {
        if (prepared != LevelStatus.Round)
        {
            if (wave != null) EndWave("cleared"); prepared = LevelStatus.Round;
            wave = new WaveResult { number = prepared + 1, expected = LevelContext.Current.definition.waves.rounds[prepared].groups.Sum(x => x.count), preparationRemaining = manager.PreparationRemaining };
            report.waves.Add(wave); preparingAt = Time.time - (10 - manager.PreparationRemaining); Trace("preparing", "Next wave " + wave.number);
        }
        if (!manager.CanStartRound || !ui.startWave.interactable) return;
        Check(Time.time - preparingAt >= 9.98f, "Preparation lasted less than ten game seconds");
        wave.preparationSeconds = Time.time - preparingAt; wave.startGold = LevelStatus.Money; wave.startLives = LevelStatus.Lives; combatAt = Time.time;
        Click(ui.startWave, "manual-start"); Check(manager.Phase == LevelPhase.Combat && LevelStatus.Round == wave.number, "Start button did not start the expected actual round");
    }
    static void Spawned(EnemyBase enemy, Wave group)
    {
        Check(wave != null, "Spawn occurred without manual wave start"); wave.spawned++;
        enemies[enemy] = new EnemySample { version = enemy.SpawnVersion, health = enemy.CurrentHealth, position = TabletopLevel.Local(enemy.transform.position) };
        Trace("spawn", group.configuredEnemy.Id + "; version=" + enemy.SpawnVersion);
    }
    static void Observe()
    {
        foreach (var pair in enemies.ToArray())
        {
            var enemy = pair.Key; var sample = pair.Value;
            if (enemy == null || enemy.SpawnVersion != sample.version) continue;
            if (Vector3.Distance(TabletopLevel.Local(enemy.transform.position), sample.position) > .01f) report.sawMovement = true;
            if (enemy.CurrentHealth < sample.health - .01f) report.sawCombatDamage = true;
        }
    }
    static void Combat()
    {
        Check(Time.time - combatAt < WaveLimit, "Actual wave exceeded 240 game seconds; retained full-layout path may be blocked or too long");
        if (report.sawCombatDamage && !report.runtimeScreenshotRequested && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            report.runtimeScreenshotRequested = true;
            Chapter1SampleVisualChecks.CaptureRuntime();
            Trace("runtime-screenshot-requested", "CaptureRuntime after observed combat damage; image/visual acceptance remains separate");
        }
        if (!report.pauseChecked && report.sawMovement)
        {
            if (pauseFrame < 0) { Click(ui.pause, "pause"); pausedAt = Time.time; pauseFrame = Time.frameCount; return; }
            if (Time.frameCount - pauseFrame < 2) return;
            Check(Time.timeScale == 0 && Mathf.Abs(Time.time - pausedAt) < .001f && manager.Phase == LevelPhase.Combat && !LevelStatus.CanRefund, "Pause advanced time or changed combat/refund phase");
            int money = LevelStatus.Money, level = tower.Level; Click(ui.refunds[0], "paused-refund-negative-probe", true);
            Check(LevelStatus.Money == money && tower.Level == level, "Paused combat accepted a refund");
            Click(ui.pause, "resume"); Check(Time.timeScale == 1, "Resume button failed"); report.pauseChecked = true; Save();
        }
        if (spawners[0].waveAllOut && LevelStatus.EnemyBaseList.Count > 0)
            Check(manager.Phase == LevelPhase.Combat && !manager.CanStartRound && !LevelStatus.CanRefund, "All-out enemies were mistaken for a cleared field");
    }
    static void EndWave(string outcome)
    {
        wave.outcome = outcome; wave.endGold = LevelStatus.Money; wave.endLives = LevelStatus.Lives; wave.gameSeconds = Time.time - combatAt;
        if (outcome == "cleared") Check(wave.spawned == wave.expected, "Actual spawn count differs in wave " + wave.number);
        Trace("wave-" + outcome, "Actual spawns=" + wave.spawned + "/" + wave.expected);
    }
    static void Terminal()
    {
        if (Time.timeScale != 0 || string.IsNullOrEmpty(ui.result.text)) return;
        report.actualPhase = manager.Phase.ToString(); report.lastRound = LevelStatus.Round; report.endGold = LevelStatus.Money; report.endLives = LevelStatus.Lives; report.enemiesRemaining = LevelStatus.EnemyBaseList.Count;
        if (wave != null && wave.outcome == "running") EndWave(manager.Phase == LevelPhase.Won ? "cleared" : "lost");
        report.won = manager.Phase == LevelPhase.Won;
        if (report.won) Check(LevelStatus.Lives > 0 && LevelStatus.Round == 3 && LevelStatus.EnemyBaseList.Count == 0 && report.waves.Count == 3, "Won without surviving and clearing all three waves");
        else report.failures.Add("Actual sample strategy lost in round " + LevelStatus.Round + "; no game parameters were changed");
        report.progressAtSettlement = Chapter1Progress.Completed; RestoreProgressBackup();
        if (spawners != null) spawners[0].ConfiguredEnemySpawned -= Spawned;
        beforeRestart = manager; report.stage = "restart"; transitionAt = Now; Trace("terminal", "Actual " + report.actualPhase + "; restarting only Chapter1_1");
        Click(ui.restart, "restart"); Save();
    }
    static void Click(Button button, string action, bool negative = false)
    {
        Check(button != null && (negative || button.gameObject.activeInHierarchy && button.interactable), "UI button unavailable: " + action);
        Trace("before-" + action, "interactable=" + button.interactable + "; negativeProbe=" + negative);
        button.onClick.Invoke(); Trace("after-" + action, "");
    }
    static void RestoreProgressBackup()
    {
        if (SessionState.GetBool(Active + ".had", false)) PlayerPrefs.SetInt(Key, SessionState.GetInt(Active + ".raw", 0)); else PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
        if (report != null) report.progressRestored = PlayerPrefs.HasKey(Key) == report.hadProgress && (!report.hadProgress || PlayerPrefs.GetInt(Key) == report.progressRaw);
    }
    static void Finish(string error, bool requestStop = true)
    {
        if (finishing || report == null) return;
        finishing = true; report.stage = "exit"; transitionAt = Now;
        if (error != null) report.failures.Add(error);
        if (!report.restartReset)
        {
            report.lastRound = LevelStatus.Round; report.endGold = LevelStatus.Money; report.endLives = LevelStatus.Lives; report.enemiesRemaining = LevelStatus.EnemyBaseList.Count;
            if (manager != null) report.actualPhase = manager.Phase.ToString();
        }
        if (spawners != null) foreach (var spawner in spawners) if (spawner != null) spawner.ConfiguredEnemySpawned -= Spawned;
        RestoreProgressBackup(); Settings(); Save();
        if (requestStop && EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
        else if (!EditorApplication.isPlayingOrWillChangePlaymode) Exit();
    }
    static void Settings() { Time.captureDeltaTime = report.capture; Time.timeScale = report.scale; QualitySettings.vSyncCount = report.vsync; Application.targetFrameRate = report.targetFps; }
    static void Exit()
    {
        RestoreProgressBackup(); Settings();
        report.sourceUnchanged = report.sourceHash == Hash(Source);
        report.passed = report.layoutPreserved && report.initialChecked && report.selectionChecked && report.upgradeChecked && report.refundChecked
            && report.sawMovement && report.sawCombatDamage && report.pauseChecked && report.won && report.restartReset && report.progressRestored
            && report.sourceUnchanged && report.failures.Count == 0 && report.runtimeErrors.Count == 0;
        report.stage = "finished"; report.finishedUtc = DateTime.UtcNow.ToString("O"); Save(); SessionState.SetBool(Active, false);
        EditorApplication.update -= Tick; EditorApplication.playModeStateChanged -= State; Application.logMessageReceived -= Capture;
        Debug.Log("CH1_SAMPLE_PLAY_" + (report.passed ? "PASS " : "FAIL ") + Output + "; separate unresolved editor infrastructure errors=" + report.editorInfrastructureErrors.Count);
        EditorApplication.Exit(report.passed ? 0 : 1);
    }
    static void Capture(string message, string stack, LogType type)
    {
        if (report == null || !SessionState.GetBool(Active, false)) return;
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        bool gameFreeStack = stack != null && stack.Replace('\\', '/').IndexOf("Assets/_Game", StringComparison.OrdinalIgnoreCase) < 0;
        bool search = type != LogType.Assert && gameFreeStack && message != null && message.StartsWith("ArgumentOutOfRangeException:", StringComparison.Ordinal)
            && stack.Contains("UnityEditor.Search.SearchDatabase.GetDefaultSearchDatabase (") && stack.Contains("UnityEditor.Search.SearchInit.IndexationOnStartup (");
        bool aiRelay = type != LogType.Assert && gameFreeStack && message != null && message.StartsWith("connection.state_change", StringComparison.Ordinal)
            && message.Contains("oldState=Connecting newState=Failed")
            && message.Contains("WebSocketException: Unable to connect to the remote server (after 10 attempts)")
            && stack.Contains("Unity.Relay.Editor.RelayService") && stack.Contains("Unity.AI.Tracing");
        bool infrastructure = search || aiRelay;
        (infrastructure ? report.editorInfrastructureErrors : report.runtimeErrors).Add(type + ": " + message + "\n" + stack);
        Trace(infrastructure ? "editor-infrastructure-error" : "runtime-error", type + ": " + message + "\n" + stack);
    }
    static void Trace(string action, string detail)
    {
        report.trace.Add(new TraceEntry { utc = DateTime.UtcNow.ToString("O"), action = action, detail = detail, frame = Time.frameCount,
            time = Time.time, phase = StatusManager.Current != null ? StatusManager.Current.Phase.ToString() : "none", round = LevelStatus.Round,
            gold = LevelStatus.Money, lives = LevelStatus.Lives, enemies = LevelStatus.EnemyBaseList.Count }); Save();
    }
    static void Save() { File.WriteAllText(Output, JsonUtility.ToJson(report, true)); }
    [Serializable] sealed class Report
    {
        public string scope = "Chapter1_1 Level4-derived sample only. Approved-art mesh/material/pose comparison is structural, not visual approval. Real Play + button/selection handlers, not XR/controller/hand or SDK acceptance. Known exact Search indexing and AI Assistant relay connection faults remain unresolved and separate; game acceptance does not imply an exception-free Editor environment.";
        public string startedUtc, finishedUtc, unity, stage = "enter", sourceHash, sceneHash, definition, definitionHash, waveConfig, actualPhase;
        public bool hadProgress, progressRestored, sourceUnchanged, passed, layoutPreserved, initialChecked, selectionChecked, upgradeChecked, refundChecked, sawMovement, sawCombatDamage, pauseChecked, won, restartReset, runtimeScreenshotRequested;
        public int progressRaw, progressAtSettlement, vsync, targetFps, lastRound, endGold, endLives, enemiesRemaining;
        public float capture, scale; public Vector3 sourceScale;
        public List<ArtRecord> sourceArt = new List<ArtRecord>(); public List<string> layoutDifferences = new List<string>();
        public List<WaveResult> waves = new List<WaveResult>(); public List<TraceEntry> trace = new List<TraceEntry>();
        public List<string> failures = new List<string>(), runtimeErrors = new List<string>(), editorInfrastructureErrors = new List<string>();
    }
    [Serializable] sealed class ArtRecord { public string path, mesh; public string[] materials; public Vector3 position, scale; public Quaternion rotation; }
    [Serializable] sealed class WaveResult { public int number, expected, spawned, startGold, startLives, endGold, endLives; public float preparationRemaining, preparationSeconds, gameSeconds; public string outcome = "running"; }
    [Serializable] sealed class TraceEntry { public string utc, action, detail, phase; public int frame, round, gold, lives, enemies; public float time; }
    sealed class EnemySample { public int version; public float health; public Vector3 position; }
}
