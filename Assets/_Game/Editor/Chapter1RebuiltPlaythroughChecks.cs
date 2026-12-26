using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CuteDefense.Chapter1;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Run: Unity -batchmode -nographics -projectPath <root> -executeMethod Chapter1RebuiltPlaythroughChecks.Run (omit -quit).
// Explicit batch entry only. SessionState resumes this invocation across Play Mode domain reloads.
// Evidence: ../SetupEvidence/chapter1-remaining-scenes-20261022/rebuilt-playthrough*.json and matching JSON-lines .log.
// Wall limits: run 1800s, scene 420s, load/stall/exit 30s; wave limit: 180 game seconds.
// The owning process should also impose an OS timeout for a native Editor/main-thread hang.
// This drives the real scene and button handlers; it does not replace combat or manufacture wins.
[InitializeOnLoad]
public static class Chapter1RebuiltPlaythroughChecks
{
    const string ActiveKey = "Chapter1RebuiltPlaythroughChecks.Active", PathKey = "Chapter1RebuiltPlaythroughChecks.Path";
    const string ProgressKey = "CuteDefense.Chapter1.Completed";
    const double RunTimeout = 1800, SceneTimeout = 420, LoadTimeout = 30;
    const float WaveTimeout = 180;
    static Report report;
    static Chapter1UI ui;
    static StatusManager manager, previousManager;
    static LevelContext context;
    static LevelRun level;
    static WaveRun wave;
    static RoundSpawner[] spawners;
    static int lastFrame = -1, preparedRound = -1, routeGroup, pauseFrame = -1, finalFrame;
    static float preparationBegan, waveBegan, retryRouteAt, pausedAt;
    static double requestedAt, sceneBegan, lastFrameAt, terminalAt;
    static bool terminalHandled, pauseDone, finishing, resumeEnteredPlay;
    static int previousM5Occupants;
    static float previousM5Deadline;
    static string preparationStep;
    static List<string> investmentPriorities;
    static int investmentTarget;
    static readonly Dictionary<EnemyPathFollower, PathSample> paths = new Dictionary<EnemyPathFollower, PathSample>();
    static readonly Dictionary<EnemyBase, SpawnSample> spawnSources = new Dictionary<EnemyBase, SpawnSample>();
    static readonly Dictionary<EnemyBase, CombatSample> observedEnemies = new Dictionary<EnemyBase, CombatSample>();

    static Chapter1RebuiltPlaythroughChecks()
    {
        if (!SessionState.GetBool(ActiveKey, false)) return;
        // Attach logging before scene Awake/Start can report startup errors after a reload.
        try
        {
            report = JsonUtility.FromJson<Report>(File.ReadAllText(SessionState.GetString(PathKey, "")));
            resumeEnteredPlay = report.stage == "EnteringPlay";
            finishing = report.stage == "Finishing";
            requestedAt = lastFrameAt = Now;
            Hook();
        }
        catch { /* Resume reports a corrupt checkpoint and exits the explicit batch run. */ }
        EditorApplication.delayCall += Resume;
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use batchmode without -quit; this checker exits the Editor itself.");
        if (SessionState.GetBool(ActiveKey, false)) throw new InvalidOperationException("A playthrough invocation is already active.");
        string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/chapter1-remaining-scenes-20261022"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "rebuilt-playthrough-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".json");
        report = new Report {
            startedUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion, output = path,
            originalProgressExisted = PlayerPrefs.HasKey(ProgressKey), originalProgressRaw = PlayerPrefs.GetInt(ProgressKey, 0),
            originalCaptureDelta = Time.captureDeltaTime, originalTimeScale = Time.timeScale,
            originalVsync = QualitySettings.vSyncCount, originalTargetFrameRate = Application.targetFrameRate
        };
        SessionState.SetString(PathKey, path);
        SessionState.SetBool(ActiveKey + ".ProgressExisted", report.originalProgressExisted);
        SessionState.SetInt(ActiveKey + ".ProgressRaw", report.originalProgressRaw);
        SessionState.SetBool(ActiveKey, true);
        Hook(); Save();
        try
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Start in Edit Mode");
            for (int i = 0; i < SceneManager.sceneCount; i++) Require(!SceneManager.GetSceneAt(i).isDirty, "Save open scenes before this explicit check");
            var enabledScenes = EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).ToArray();
            for (int i = 1; i <= 5; i++)
                Require(File.Exists(ScenePath(i)) && enabledScenes.Contains(ScenePath(i)), "Missing or disabled chapter scene " + i);
            Require(enabledScenes.Any(x => Path.GetFileNameWithoutExtension(x) == "START"), "START must be enabled in Build Settings");
            Record("explicit-run", "Single candidate policy. Direct scene loads are fixtures; UI events are not controller/hand input acceptance.");
            EditorSceneManager.OpenScene(ScenePath(1), OpenSceneMode.Single);
            report.stage = "EnteringPlay"; requestedAt = Now; Save();
            EditorApplication.EnterPlaymode();
        }
        catch (Exception e) { Finish(e.ToString()); }
    }

    static string ScenePath(int index) => "Assets/_Game/Scenes/" + Chapter1Progress.SceneName(index) + ".unity";
    static double Now => EditorApplication.timeSinceStartup;
    static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    static void Hook()
    {
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged -= PlayState; EditorApplication.playModeStateChanged += PlayState;
        Application.logMessageReceived -= Capture; Application.logMessageReceived += Capture;
    }
    static void Resume()
    {
        if (!SessionState.GetBool(ActiveKey, false)) return;
        try
        {
            if (report == null) report = JsonUtility.FromJson<Report>(File.ReadAllText(SessionState.GetString(PathKey, "")));
            Hook(); lastFrameAt = requestedAt = Now;
            if (report.stage == "Finishing") { finishing = true; if (!EditorApplication.isPlayingOrWillChangePlaymode) Exit(); }
            else if (resumeEnteredPlay || report.stage == "EnteringPlay")
            { if (EditorApplication.isPlaying && report.stage == "EnteringPlay") EnteredPlay(); }
            else Finish("Unexpected domain reload during active gameplay; spawn observations cannot be reconstructed safely.");
        }
        catch (Exception e)
        {
            // The last saved report includes the exact PlayerPrefs backup if disk recovery itself fails.
            Application.logMessageReceived -= Capture;
            if (SessionState.GetBool(ActiveKey + ".ProgressExisted", false)) PlayerPrefs.SetInt(ProgressKey, SessionState.GetInt(ActiveKey + ".ProgressRaw", 0));
            else PlayerPrefs.DeleteKey(ProgressKey);
            PlayerPrefs.Save();
            SessionState.SetBool(ActiveKey, false); Debug.LogException(e); EditorApplication.Exit(1);
        }
    }
    static void PlayState(PlayModeStateChange state)
    {
        if (report == null) return;
        if (state == PlayModeStateChange.EnteredPlayMode && report.stage == "EnteringPlay") EnteredPlay();
        if (state == PlayModeStateChange.ExitingPlayMode && !finishing) Finish("Play Mode exited before the checker completed.", false);
        if (state == PlayModeStateChange.EnteredEditMode && finishing) Exit();
    }
    static void EnteredPlay()
    {
        Time.captureDeltaTime = .02f; Time.timeScale = 1f;
        QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
        report.stage = "WaitingLevel"; requestedAt = lastFrameAt = Now; lastFrame = -1;
        Record("runtime-clock", "captureDelta=" + Time.captureDeltaTime + "; timeScale=" + Time.timeScale + "; fixedDelta=" + Time.fixedDeltaTime + "; vsync=" + QualitySettings.vSyncCount);
    }

    static void Tick()
    {
        if (report == null || !SessionState.GetBool(ActiveKey, false)) return;
        if (EditorApplication.isPlaying) EditorApplication.QueuePlayerLoopUpdate();
        try
        {
            if (finishing)
            {
                if (Now - requestedAt >= LoadTimeout) { report.failures.Add("Play Mode did not exit within 30 wall-clock seconds"); Exit(); }
                else if (!EditorApplication.isPlayingOrWillChangePlaymode) Exit();
                return;
            }
            Require((DateTime.UtcNow - DateTime.Parse(report.startedUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)).TotalSeconds < RunTimeout, "Whole-run wall-clock timeout (1800s)");
            Require(report.runtimeErrors.Count == 0, "Unity Error/Exception/Assert captured; inspect the accompanying log");
            if (!EditorApplication.isPlaying)
            {
                Require(Now - requestedAt < LoadTimeout, "Entering Play Mode timed out"); return;
            }
            if (lastFrame == Time.frameCount) { Require(Now - lastFrameAt < LoadTimeout, "Player loop made no progress for 30 wall-clock seconds"); return; }
            lastFrame = Time.frameCount; lastFrameAt = Now;
            if (report.stage == "WaitingMenu") { MenuReady(); return; }
            if (report.stage == "FinalNoLoop")
            {
                Require(SceneManager.GetActiveScene().name == "Chapter1_5" && ReferenceEquals(StatusManager.Current, manager) && manager.Phase == LevelPhase.Won, "Final next button reloaded or left the terminal level");
                if (Time.frameCount - finalFrame < 3) return;
                report.finalNoSelfLoop = true; Record("final-next-hidden-no-op", "Same terminal manager survived three actual frames");
                report.stage = "WaitingMenu"; requestedAt = Now; Click(ui.back, "return-menu"); Save(); return;
            }
            if (report.stage == "WaitingLevel" || report.stage == "WaitingRestart") { AwaitLevel(); return; }
            Require(manager != null && ui != null && context != null, "Active runtime objects disappeared without requested navigation");
            Require(Now - sceneBegan < SceneTimeout, "Per-scene wall-clock timeout (420s)");
            ObserveMechanisms();
            if (manager.Phase == LevelPhase.Won || manager.Phase == LevelPhase.Lost) { Terminal(); return; }
            if (manager.Phase == LevelPhase.Preparing) Prepare();
            else if (manager.Phase == LevelPhase.Combat) Combat();
        }
        catch (Exception e) { Finish(e.ToString()); }
    }

    static void AwaitLevel()
    {
        Require(Now - requestedAt < LoadTimeout, "Scene/UI initialization or restart timed out: " + report.expectedLevel);
        if (SceneManager.GetActiveScene().name != Chapter1Progress.SceneName(report.expectedLevel) || Time.timeSinceLevelLoad < .08f) return;
        var found = Object.FindObjectsByType<Chapter1UI>(FindObjectsSortMode.None).SingleOrDefault(x => !x.mainMenu && x.levelIndex == report.expectedLevel);
        var status = StatusManager.Current; var data = LevelContext.Current;
        if (found == null || status == null || data == null || !data.Ready || found.towers.Any(x => x.Config == null)) return;
        if (report.stage == "WaitingRestart" && ReferenceEquals(status, previousManager)) return;
        Require(status.Phase == LevelPhase.Preparing && LevelStatus.Round == 0 && LevelStatus.EnemyBaseList.Count == 0, "Fresh scene retained combat, rounds or enemies");
        Require(LevelStatus.Money == data.Config.StartMoney && LevelStatus.Lives == data.Config.StartLives && found.towers.All(x => x.Level == 1 && x.Refund == 0), "Fresh scene retained money, tower levels or paid principal");
        Require(status.PreparationRemaining > 9.5f, "Fresh scene skipped the initial ten-second preparation");
        ui = found; manager = status; context = data;
        Require(ui.mechanismBindings.All(x => x.OccupiedUnits == 0 && x.ReservedUnits == 0), "Fresh level/restart retained mechanism reservations or bridge occupancy");
        if (report.stage == "WaitingRestart")
        {
            Require(!ReferenceEquals(manager, previousManager), "Restart retained the previous manager instance");
            report.lossRestartReset = true; Record("loss-restart-reset", "Real restart: Lv1, zero principal, configured money/lives, round0, no enemies, no mechanism reservations/occupancy, ten-second preparation");
            if (report.mode == "loss-probe") Evaluate(); else ContinueAfterLoss(report.expectedLevel + 1);
            return;
        }
        level = new LevelRun {
            index = report.expectedLevel, mode = report.mode, loadOrigin = report.loadOrigin, scene = SceneManager.GetActiveScene().path,
            sceneHash = AssetDatabase.GetAssetDependencyHash(SceneManager.GetActiveScene().path).ToString(),
            definition = AssetDatabase.GetAssetPath(context.definition), definitionHash = AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(context.definition)).ToString(),
            definitionJson = JsonUtility.ToJson(context.definition), startMoney = LevelStatus.Money, startLives = LevelStatus.Lives, startedGameTime = Time.time, startedWall = Now
        };
        foreach (var slot in ui.towers)
            level.towers.Add(new TowerConfig { slot = slot.slotId, kind = slot.Config.Kind.ToString(), special = slot.Config.Special.ToString(),
                costs = Enumerable.Range(1, slot.MaxLevel).Select(n => slot.Config.Stage(n).node.cost).ToArray(),
                damage = Enumerable.Range(1, slot.MaxLevel).Select(n => slot.Config.Stage(n).damage).ToArray() });
        foreach (var round in context.definition.waves.rounds)
            foreach (var group in round.groups)
                level.groups.Add(new GroupConfig { wave = round.id, enemy = group.enemy.Id, count = group.count, at = group.startAtSeconds, gap = group.gapSeconds, statsJson = JsonUtility.ToJson(group.enemy.Resolve()) });
        report.levels.Add(level); sceneBegan = Now; preparedRound = -1; wave = null; terminalHandled = pauseDone = false; pauseFrame = -1; paths.Clear(); spawnSources.Clear(); observedEnemies.Clear(); previousM5Occupants = 0; previousM5Deadline = 0;
        CheckSelectionPaths();
        spawners = Object.FindObjectsByType<RoundSpawner>(FindObjectsSortMode.None);
        foreach (var spawner in spawners) spawner.ConfiguredEnemySpawned += Spawned;
        report.stage = "Active"; Record("scene-ready", report.mode + "; initial economy/phase/levels checked");
    }
    static void Detach()
    {
        if (spawners != null) foreach (var spawner in spawners) if (spawner != null) spawner.ConfiguredEnemySpawned -= Spawned;
        spawners = null;
    }
    static void Spawned(EnemyBase enemy, Wave group)
    {
        if (wave == null) return;
        spawnSources[enemy] = new SpawnSample { version = enemy.SpawnVersion, startAt = group.startAt };
        wave.spawned++; wave.spawnIds.Add(group.configuredEnemy.Id);
        observedEnemies[enemy] = new CombatSample { version = enemy.SpawnVersion, health = enemy.CurrentHealth, origin = enemy.GetComponent<EnemyPathFollower>().SurfaceLocalPosition };
        Record("spawn", group.configuredEnemy.Id + " version=" + enemy.SpawnVersion);
    }

    static void Prepare()
    {
        if (preparedRound != LevelStatus.Round)
        {
            if (wave != null && wave.outcome == "running") EndWave("cleared");
            Require(ui.mechanismBindings.All(x => x.OccupiedUnits == 0 && x.ReservedUnits == 0), "Clear field retained mechanism reservations/occupancy");
            preparedRound = LevelStatus.Round;
            var round = context.definition.waves.rounds[preparedRound];
            wave = new WaveRun { number = preparedRound + 1, id = round.id, expectedSpawns = round.groups.Sum(x => x.count), preparationObserved = manager.PreparationRemaining };
            level.waves.Add(wave); preparationBegan = Time.time - (10f - manager.PreparationRemaining);
            Record("preparation", "Next wave " + wave.number);
            investmentPriorities = new List<string>();
            foreach (var group in round.groups)
                foreach (string slot in Priorities(level.index, group)) if (!investmentPriorities.Contains(slot)) investmentPriorities.Add(slot);
            // First M5 wave keeps penguin Lv1; a normal downstream crocodile investment leaves time to observe genuine waiting.
            if (level.index == 3 && wave.number == 1) investmentPriorities = new List<string> { "B.crocodile", "B.penguin" };
            preparationStep = report.mode == "primary" ? "refund" : "invest"; investmentTarget = 2;
            if (report.mode == "loss-probe") investmentPriorities = wave.number == 1 ? new List<string> { "A.crocodile" } : new List<string>();
            routeGroup = 0; retryRouteAt = 0;
            int before = LevelStatus.Round;
            Require(!manager.CanStartRound && manager.PreparationRemaining > 0, "New preparation was already startable");
            Click(ui.startWave, "early-start-negative-probe", true);
            Require(manager.Phase == LevelPhase.Preparing && LevelStatus.Round == before, "Early manual start bypassed the minimum preparation");
            return;
        }
        // At most one economy button per actual frame lets Chapter1UI.Update refresh its real interactable state.
        if (preparationStep == "refund")
        {
            var tower = ui.towers.FirstOrDefault(x => x.Level > 1);
            if (tower != null) { Refund(tower); return; }
            // Concentrate only when the real refunded budget can pay both upgrades; never assume future kill income.
            var groups = context.definition.waves.rounds[wave.number - 1].groups;
            string specialist = level.index == 5 && wave.number == 5 ? "A.crocodile" : level.index == 3 && wave.number >= 3 && groups.Any(x => x.enemy.Resolve().element == CombatElement.Wind) ? "B.penguin"
                : level.index == 4 && groups.Any(x => x.enemy.Resolve().element == CombatElement.Wind) ? "A.penguin"
                : level.index == 5 && groups.Any(x => !x.enemy.Resolve().isBoss && x.enemy.Resolve().element == CombatElement.Wind && RouteB(level.index, x)) ? "B.penguin"
                : null;
            if (specialist != null)
            {
                var selected = ui.towers.Single(x => x.slotId == specialist);
                int fullCost = selected.Config.Stage(2).node.cost + selected.Config.Stage(3).node.cost;
                if (LevelStatus.Money >= fullCost)
                {
                    investmentPriorities = new List<string> { specialist };
                    Record("specialist-investment", specialist + " Lv3; actual refunded budget=" + LevelStatus.Money + "; full cost=" + fullCost);
                }
                else Record("specialist-unaffordable", specialist + " Lv3 needs=" + fullCost + "; actual refunded budget=" + LevelStatus.Money);
            }
            preparationStep = "invest";
        }
        if (preparationStep == "invest")
        {
            while (investmentTarget <= (report.mode == "primary" ? 3 : 2))
            {
                string id = investmentPriorities.FirstOrDefault(x => {
                    var tower = ui.towers.Single(t => t.slotId == x);
                    return tower.Level < investmentTarget && tower.Level < tower.MaxLevel && LevelStatus.Money >= tower.UpgradeCost;
                });
                if (id != null) { BuyOne(id); return; }
                investmentTarget++;
            }
            preparationStep = "route";
        }
        if (preparationStep == "route")
        {
            var first = context.definition.waves.rounds[wave.number - 1].groups[0];
            if (!SetRoute(report.mode == "loss-probe" || RouteB(level.index, first), "preparation")) return;
            preparationStep = "ready";
            return;
        }
        if (!manager.CanStartRound || !ui.startWave.interactable) return;
        Require(Time.time - preparationBegan >= 9.98f, "Preparation was shorter than ten game seconds");
        wave.preparationElapsed = Time.time - preparationBegan; wave.startMoney = LevelStatus.Money; wave.startLives = LevelStatus.Lives;
        wave.investment = string.Join(", ", ui.towers.Select(x => x.slotId + "=Lv" + x.Level));
        waveBegan = Time.time; wave.startedGameTime = Time.time;
        Click(ui.startWave, "manual-start");
        Require(manager.Phase == LevelPhase.Combat && LevelStatus.Round == wave.number, "UI start did not enter the expected combat round");
    }
    static void BuyOne(string id)
    {
        int index = Array.FindIndex(ui.towers, x => x.slotId == id);
        Require(index >= 0, "Strategy refers to a missing tower: " + id);
        var tower = ui.towers[index];
        int before = tower.Level, money = LevelStatus.Money, cost = tower.UpgradeCost;
        Click(TowerAction(index, false), "upgrade", false, id + " cost=" + cost);
        Require(tower.Level == before + 1 && LevelStatus.Money == money - cost, "UI upgrade did not charge the actual cost: " + id);
    }
    static void Refund(TowerSlotBinding tower)
    {
        int index = Array.IndexOf(ui.towers, tower), before = tower.Level, money = LevelStatus.Money, refund = tower.Refund;
        Click(TowerAction(index, true), "refund", false, tower.slotId + " paid=" + refund);
        Require(tower.Level == before - 1 && LevelStatus.Money == money + refund, "UI refund failed actual principal accounting: " + tower.slotId);
    }
    static Button TowerAction(int index, bool refund, bool select = true)
    {
        var menu = ui.TowerUpgrade;
        if (menu == null) return refund ? ui.refunds[index] : ui.upgrades[index];
        if (select)
        {
            Physics.SyncTransforms();
            Require(SelectHit(ui.towers[index], ui.SelectFromWorldHit) && menu.SelectedTower == ui.towers[index], "Could not open selected tower panel");
        }
        return (refund ? menu.DowngradeButtonUI : menu.UpgradeButtonUI).GetComponent<Button>();
    }
    static bool RouteB(int index, SpawnGroup group)
    {
        var stats = group.enemy.Resolve();
        if (index == 1) return false;
        if (index == 2) return stats.health >= 80;
        if (index == 3) return stats.element != CombatElement.Fire;
        if (index == 4) return stats.element == CombatElement.Water;
        if (index == 5 && report.mode == "primary" && wave != null && wave.number >= 3) return false;
        return !stats.isBoss && stats.element != CombatElement.Fire;
    }
    static string[] Priorities(int index, SpawnGroup group)
    {
        var stats = group.enemy.Resolve();
        if (index == 1) return new[] { ui.towers.Single(x => x.Config.Special == Chapter1TowerSpecial.Crocodile).slotId };
        if (index == 2) return RouteB(index, group) ? new[] { "B.crocodile" } : new[] { "A.octopus" };
        if (index == 3) return RouteB(index, group) ? new[] { "B.penguin", "B.crocodile" } : new[] { "A.octopus" };
        if (index == 4 && wave != null && wave.number == 4) return new[] { "B.crocodile", "B.rabbit" };
        if (index == 5 && report.mode == "primary" && wave != null && wave.number == 3) return new[] { "A.octopus", "A.crocodile" };
        if (index == 4) return stats.element == CombatElement.Water ? new[] { "B.crocodile", "B.rabbit" }
            : stats.element == CombatElement.Wind ? new[] { "A.penguin", "B.crocodile" } : new[] { "A.octopus", "B.crocodile" };
        if (stats.isBoss) return new[] { "A.crocodile", "A.octopus" };
        if (stats.element == CombatElement.Water) return new[] { "A.crocodile", "A.octopus" };
        return RouteB(index, group) ? new[] { "B.penguin", "A.crocodile" } : stats.health >= 80 ? new[] { "A.crocodile", "A.octopus" } : new[] { "A.octopus", "A.crocodile" };
    }

    static void Combat()
    {
        Require(Time.time - waveBegan < WaveTimeout, "Combat wave exceeded 180 game seconds");
        if (!pauseDone && LevelStatus.EnemyBaseList.Count > 0)
        {
            if (pauseFrame < 0) { Click(ui.pause, "pause-combat"); pauseFrame = Time.frameCount; pausedAt = Time.time; return; }
            if (Time.frameCount - pauseFrame < 2) return;
            Require(Time.timeScale == 0 && Mathf.Abs(Time.time - pausedAt) < .001f && manager.Phase == LevelPhase.Combat && !LevelStatus.CanRefund, "Pause changed combat phase or advanced game time");
            int money = LevelStatus.Money;
            for (int i = 0; i < ui.towers.Length; i++)
            {
                int before = ui.towers[i].Level;
                Click(TowerAction(i, true, false), "paused-combat-refund-negative-probe", true, ui.towers[i].slotId);
                Require(ui.towers[i].Level == before && LevelStatus.Money == money, "Paused combat accepted a refund");
            }
            int round = LevelStatus.Round;
            Click(ui.startWave, "combat-start-negative-probe", true);
            Require(LevelStatus.Round == round && manager.Phase == LevelPhase.Combat, "Combat started an overlapping round");
            Click(ui.pause, "resume-combat"); Require(Time.timeScale == 1, "Resume button did not resume");
            level.pausedCombatRefundBlocked = pauseDone = true;
        }
        if (!level.allOutEnemiesRemainGuarded && spawners.All(x => x.waveAllOut) && LevelStatus.EnemyBaseList.Count > 0)
        {
            int round = LevelStatus.Round, money = LevelStatus.Money;
            int[] before = ui.towers.Select(x => x.Level).ToArray();
            Require(!manager.CanStartRound && !LevelStatus.CanRefund, "All spawners finished but living enemies were treated as preparation");
            Click(ui.startWave, "all-out-live-enemies-start-negative-probe", true);
            for (int i = 0; i < ui.towers.Length; i++) Click(TowerAction(i, true, false), "all-out-live-enemies-refund-negative-probe", true);
            Require(manager.Phase == LevelPhase.Combat && LevelStatus.Round == round && LevelStatus.Money == money && before.SequenceEqual(ui.towers.Select(x => x.Level)), "Uncleared all-out round accepted start or refund");
            level.allOutEnemiesRemainGuarded = true;
            Record("all-out-still-combat", "Actual spawners all finished, living enemies=" + LevelStatus.EnemyBaseList.Count);
        }
        if (report.mode == "loss-probe") return;
        var groups = context.definition.waves.rounds[wave.number - 1].groups;
        int desiredGroup = routeGroup;
        for (int i = routeGroup + 1; i < groups.Length; i++)
        {
            // Arrival uses the saved 3D graph up to M1; cooling arrivals also use the authored bypass.
            var m1 = ui.mechanismBindings.Single(x => x.chapterOneKind == ChapterOneMechanismKind.M1);
            float inlet = DistanceBeforeMechanism(context.SpawnPoint(groups[i].spawnPointId).roadIndex, m1.id, new HashSet<int>());
            Require(!float.IsInfinity(inlet), "Spawn has no forward path to bound M1: " + groups[i].spawnPointId);
            float arrival = groups[i].startAtSeconds + inlet / (groups[i].enemy.Resolve().speed * context.Config.EnemySpeedScale);
            float lead = m1.animationSeconds + m1.cooldownSeconds + .2f;
            if (Time.time - waveBegan >= arrival - lead) desiredGroup = i;
        }
        if (desiredGroup > routeGroup && Time.time >= retryRouteAt)
            if (SetRoute(RouteB(level.index, groups[desiredGroup]), "group " + desiredGroup, groups[desiredGroup].startAtSeconds)) routeGroup = desiredGroup;
    }
    static bool SetRoute(bool alternate, string why, float earlierThan = float.NegativeInfinity)
    {
        int index = Array.FindIndex(ui.mechanismBindings, x => x.chapterOneKind == ChapterOneMechanismKind.M1);
        if (index < 0) { Require(level.index == 1 && !alternate, "M1 UI binding missing"); return true; }
        var mechanism = ui.mechanismBindings[index];
        if (mechanism.IsMoving) return false;
        if (mechanism.Alternate == alternate) return true;
        if (Time.time < retryRouteAt) return false;
        int inboundTail = LevelStatus.EnemyBaseList.Count(enemy => {
            if (enemy == null || enemy.isdead || !spawnSources.TryGetValue(enemy, out var source)
                || source.version != enemy.SpawnVersion || source.startAt >= earlierThan) return false;
            var path = enemy.GetComponent<EnemyPathFollower>();
            return path != null && !float.IsInfinity(DistanceBeforeMechanism(path.RoadIndex, mechanism.id, new HashSet<int>()));
        });
        if (mechanism.OccupiedUnits > 0 || mechanism.ReservedUnits > 0 || inboundTail > 0)
        {
            retryRouteAt = Time.time + 1f;
            Record("route-wait-for-tail", why + "; earlier-group entry/bridge enemies=" + inboundTail + "; reserved=" + mechanism.ReservedUnits + "; occupied=" + mechanism.OccupiedUnits);
            return false;
        }
        Click(ui.operations[index], "route-request", false, why + " target=" + (alternate ? "B" : "A"));
        bool accepted = mechanism.LastOperationRejection == MechanismRejection.None && mechanism.IsMoving;
        retryRouteAt = Time.time + 1f;
        Record(accepted ? "route-accepted" : "route-rejected", mechanism.LastOperationRejection + "; actualId=" + mechanism.id + "; reserved=" + mechanism.ReservedUnits + "; occupied=" + mechanism.OccupiedUnits + "; cooldown=" + mechanism.RemainingCooldown);
        if (accepted && !report.m1MovingRefusal) VerifyRefusal(index, MechanismRejection.Moving);
        return accepted;
    }

    static float DistanceBeforeMechanism(int roadIndex, int mechanismId, HashSet<int> visiting)
    {
        var graph = TabletopLevel.Instance.Graph;
        var road = graph.roads[roadIndex];
        if (road.mechanism == mechanismId || road.admissionMechanism == mechanismId) return 0;
        if (!visiting.Add(roadIndex)) return float.PositiveInfinity;
        float tail = float.PositiveInfinity;
        foreach (int next in road.next) tail = Mathf.Min(tail, DistanceBeforeMechanism(next, mechanismId, visiting));
        visiting.Remove(roadIndex);
        return graph.Length(roadIndex) + tail;
    }
    static void VerifyRefusal(int index, MechanismRejection reason)
    {
        var mechanism = ui.mechanismBindings[index];
        bool alternate = mechanism.Alternate, moving = mechanism.IsMoving;
        float cooldown = mechanism.RemainingCooldown;
        Click(ui.operations[index], "M1-" + reason + "-negative-probe");
        Require(mechanism.LastOperationRejection == reason && mechanism.Alternate == alternate && mechanism.IsMoving == moving
            && Mathf.Abs(mechanism.RemainingCooldown - cooldown) < .001f, "M1 refusal mutated its route, motion or cooldown: " + reason);
        if (reason == MechanismRejection.Moving) report.m1MovingRefusal = true;
        if (reason == MechanismRejection.Cooldown) report.m1CooldownRefusal = true;
        Record("M1-refused", reason + "; actual id=" + mechanism.id + "; cooldown=" + cooldown);
    }
    static bool SelectHit(Component root, Action<RaycastHit> select)
    {
        foreach (var proxy in root.GetComponentsInChildren<TabletopHitProxy>(true))
        {
            var collider = proxy.GetComponent<Collider>();
            if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy) continue;
            float offset = collider.bounds.extents.magnitude + .03f;
            foreach (var direction in new[] { Vector3.up, Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                if (collider.Raycast(new Ray(collider.bounds.center + direction * offset, -direction), out var hit, offset * 2))
                { select(hit); return true; }
        }
        return false;
    }
    static void CheckSelectionPaths()
    {
        Physics.SyncTransforms();
        foreach (var tower in ui.towers)
        {
            Require(SelectHit(tower, ui.SelectFromWorldHit) && ui.SelectedTower == tower, "Actual tower collider/selection handler failed: " + tower.slotId);
            Record("tower-selection-handler", tower.slotId + "; not a controller/hand event delivery test");
        }
        foreach (var mechanism in ui.mechanismBindings)
        {
            var binding = mechanism.GetComponent<MechanismBinding>();
            string expected = mechanism.chapterOneKind == ChapterOneMechanismKind.M1 ? "m1" : "m5";
            Require(binding != null && binding.instanceId == expected, "Mechanism instance binding mismatch");
            Require(SelectHit(mechanism, ui.SelectFromWorldHit) && ui.SelectedMechanism == mechanism, "Actual mechanism collider/selection handler failed: " + expected);
            Record("mechanism-selection-handler", expected + "; real int id=" + mechanism.id + "; activation remains with SwitchPathTrigger/operation button");
        }
        Require(ui.mechanismBindings.Count(x => x.chapterOneKind == ChapterOneMechanismKind.M1) == (level.index == 1 ? 0 : 1), "Expected a bound M1 outside the fixed-route first level");
        Require(ui.mechanismBindings.Count(x => x.chapterOneKind == ChapterOneMechanismKind.M5) == (level.index == 3 ? 1 : 0), "M5 should only be present in 1-3");
    }
    static void ObserveQueue()
    {
        var graph = TabletopLevel.Instance.Graph;
        var active = LevelStatus.EnemyBaseList.Where(x => x != null && !x.isdead).Select(x => x.GetComponent<EnemyPathFollower>()).Where(x => x != null && x.IsOnRoad).ToArray();
        for (int a = 0; a < active.Length; a++)
            for (int b = a + 1; b < active.Length; b++)
            {
                var first = active[a]; var second = active[b];
                if (graph.roads[first.RoadIndex].lane != graph.roads[second.RoadIndex].lane || first.FloorId != second.FloorId) continue;
                float actual = Vector3.Distance(first.SurfaceLocalPosition, second.SurfaceLocalPosition);
                float required = first.BodyRadius + second.BodyRadius + .05f;
                if (report.queuePairSamples == 0) Record("shared-lane-queue-sample", "Actual same-lane 3D centers; required=" + required + "; actual=" + actual);
                report.queuePairSamples++;
                if (first.RoadIndex == second.RoadIndex) report.sharedRoadPairSamples++;
                report.minimumQueueClearance = Mathf.Min(report.minimumQueueClearance, actual - required);
                Require(actual >= required - .01f, "Shared queue overlap: roads " + first.RoadIndex + "/" + second.RoadIndex + " actual=" + actual + " required=" + required);
            }
    }

    static void ObserveMechanisms()
    {
        foreach (var entry in observedEnemies)
        {
            if (entry.Key == null || entry.Key.SpawnVersion != entry.Value.version) continue;
            if (entry.Key.CurrentHealth < entry.Value.health - .01f) level.sawDamage = true;
            if (Vector3.Distance(entry.Key.GetComponent<EnemyPathFollower>().SurfaceLocalPosition, entry.Value.origin) > .01f) level.sawMovement = true;
        }
        if (report.mode == "primary" && level.sawDamage && !level.runtimeScreenshotRequested && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            level.runtimeScreenshotRequested = true;
            Chapter1RebuiltVisualChecks.CaptureRuntime(level.index);
            Record("runtime-screenshot-requested", "Actual combat damage observed; capture is not device/visual acceptance");
        }
        if (report.mode == "primary" && level.index == 5 && !report.bossScreenshotRequested && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null
            && LevelStatus.EnemyBaseList.Any(x => x != null && x.isBoss && !x.isdead && x.CurrentHealth > 0 && x.GetComponent<EnemyPathFollower>()?.IsOnRoad == true))
        {
            report.bossScreenshotRequested = true;
            Chapter1RebuiltVisualChecks.CaptureRuntime(5, "boss");
            Record("runtime-boss-screenshot-requested", "A living actual boss is on the authored road");
        }
        ObserveQueue();
        for (int i = 0; i < ui.mechanismBindings.Length; i++)
        {
            var mechanism = ui.mechanismBindings[i];
            if (mechanism.chapterOneKind == ChapterOneMechanismKind.M1 && level.index > 1 && !report.m1OccupiedRefusal && mechanism.OccupiedUnits > 0 && !mechanism.IsMoving && manager.Phase == LevelPhase.Combat)
            {
                bool before = mechanism.Alternate;
                Click(ui.operations[i], "occupied-M1-negative-probe");
                Require(mechanism.Alternate == before && !mechanism.IsMoving && mechanism.LastOperationRejection == MechanismRejection.Occupied, "Occupied M1 accepted a route change");
                report.m1OccupiedRefusal = true; Record("occupied-M1-refused", mechanism.LastOperationRejection.ToString());
            }
            if (mechanism.chapterOneKind == ChapterOneMechanismKind.M1 && !report.m1ReservationRefusal && mechanism.ReservedUnits > 0 && mechanism.OccupiedUnits == 0
                && !mechanism.IsMoving && Time.timeScale > 0 && manager.Phase == LevelPhase.Combat)
            {
                VerifyRefusal(i, MechanismRejection.Occupied);
                report.m1ReservationRefusal = true;
                Record("M1-reserved-admission-refused", "Actual reserved=" + mechanism.ReservedUnits + "; bridge occupancy=" + mechanism.OccupiedUnits);
            }
            if (mechanism.chapterOneKind == ChapterOneMechanismKind.M1 && !report.m1CooldownRefusal && !mechanism.IsMoving && mechanism.OccupiedUnits == 0 && mechanism.ReservedUnits == 0
                && mechanism.RemainingCooldown > .1f && Time.timeScale > 0 && (manager.Phase == LevelPhase.Preparing || manager.Phase == LevelPhase.Combat))
                VerifyRefusal(i, MechanismRejection.Cooldown);
            if (mechanism.chapterOneKind != ChapterOneMechanismKind.M5) continue;
            if (!report.m5ScreenshotRequested && mechanism.OccupantCount > 0 && !mechanism.IsReleasing && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                report.m5ScreenshotRequested = true;
                Chapter1RebuiltVisualChecks.CaptureRuntime(3, "m5");
                Record("runtime-M5-screenshot-requested", "Actual occupants=" + mechanism.OccupantCount + "; remainingHold=" + mechanism.RemainingHold);
            }
            if (previousM5Occupants > 0 && mechanism.OccupiedUnits > 0)
                Require(Mathf.Abs(mechanism.HoldDeadline - previousM5Deadline) < .001f, "M5 deadline was extended while already occupied");
            previousM5Occupants = mechanism.OccupantCount; previousM5Deadline = mechanism.HoldDeadline;
            if (mechanism.OccupiedUnits > 0 && mechanism.IsReleasing && mechanism.HoldDeadline > 0 && Time.time >= mechanism.HoldDeadline && !report.m5DeadlineReleased)
            { report.m5DeadlineReleased = true; Record("M5-absolute-deadline-release", "deadline=" + mechanism.HoldDeadline + "; now=" + Time.time + "; occupants=" + mechanism.OccupantCount); }
            if (report.m5Waited && report.m5DeadlineReleased && mechanism.OccupiedUnits > 0 && !mechanism.IsReleasing && mechanism.RemainingHold > 0 && Time.timeScale > 0)
            {
                Click(ui.operations[i], "M5-early-release");
                Require(mechanism.IsReleasing && mechanism.LastOperationRejection == MechanismRejection.None, "M5 occupied early-release rejected");
                report.m5EarlyReleased = true; Record("M5-release-accepted", "Absolute deadline=" + mechanism.HoldDeadline);
            }
            if (mechanism.OccupiedUnits > 0 && !report.m5Occupied) { report.m5Occupied = true; Record("M5-occupied", "units=" + mechanism.OccupiedUnits + "; deadline=" + mechanism.HoldDeadline); }
            foreach (var enemy in LevelStatus.EnemyBaseList.ToArray())
            {
                if (enemy == null || enemy.isdead) continue;
                var path = enemy.GetComponent<EnemyPathFollower>();
                if (path == null) continue;
                bool onM5 = TabletopLevel.Instance.Graph.roads[path.RoadIndex].mechanism == mechanism.id;
                if (paths.TryGetValue(path, out var sample) && sample.version == enemy.SpawnVersion && sample.onM5 && !onM5 && !report.m5Exited)
                { report.m5Exited = true; Record("M5-real-exit", "Living enemy advanced from the holding road to road " + path.RoadIndex); }
                paths[path] = new PathSample { version = enemy.SpawnVersion, onM5 = onM5 };
                bool heldAtExit = onM5 && path.Waiting && !path.Paused && !enemy.IsCrowdControlled && Time.timeScale > 0
                    && path.Distance >= TabletopLevel.Instance.Graph.Length(path.RoadIndex) - .001f && !mechanism.IsReleasing && mechanism.RemainingHold > 0;
                if (!heldAtExit || report.m5Waited) continue;
                report.m5Waited = true; Record("M5-real-wait", "At road exit, Waiting=true; remainingHold=" + mechanism.RemainingHold + "; health=" + enemy.CurrentHealth);
                // The first observed living hold must demonstrate the natural deadline, regardless of which wave reaches M5.
            }
        }
    }

    static void EndWave(string outcome)
    {
        wave.outcome = outcome; wave.endMoney = LevelStatus.Money; wave.endLives = LevelStatus.Lives; wave.gameSeconds = Time.time - wave.startedGameTime;
        if (outcome == "cleared") Require(wave.spawned == wave.expectedSpawns, "Actual configured spawn count differs in " + wave.id);
        Record("wave-" + outcome, "spawned=" + wave.spawned + "/" + wave.expectedSpawns);
    }
    static void Terminal()
    {
        if (!terminalHandled)
        {
            terminalHandled = true; terminalAt = Now;
            if (wave != null && wave.outcome == "running") EndWave(manager.Phase == LevelPhase.Won ? "cleared" : "lost");
            level.outcome = manager.Phase.ToString(); level.endLives = LevelStatus.Lives; level.endMoney = LevelStatus.Money;
            level.lastRound = LevelStatus.Round; level.remainingEnemies = LevelStatus.EnemyBaseList.Count;
            level.gameSeconds = Time.time - level.startedGameTime; level.wallSeconds = Now - level.startedWall;
            level.progressAtSettlement = Chapter1Progress.Completed;
            int money = LevelStatus.Money, round = LevelStatus.Round;
            int[] levels = ui.towers.Select(x => x.Level).ToArray();
            Click(ui.startWave, "terminal-start-negative-probe", true);
            for (int i = 0; i < ui.towers.Length; i++) { Click(TowerAction(i, false, false), "terminal-upgrade-negative-probe", true); Click(TowerAction(i, true, false), "terminal-refund-negative-probe", true); }
            Require(!LevelStatus.CanUpgrade && !LevelStatus.CanRefund && !manager.CanStartRound && money == LevelStatus.Money && round == LevelStatus.Round && levels.SequenceEqual(ui.towers.Select(x => x.Level)), "Terminal UI handlers accepted spending/refund/new wave");
            Record("level-" + level.outcome, "Actual phase; no victory was injected. " + (level.outcome == "Lost" ? "Candidate strategy failed; retained as balance evidence." : ""));
        }
        Require(Now - terminalAt < LoadTimeout, "Terminal UI did not settle or expose expected navigation");
        // A legacy win listener can pause before Chapter1UI.Update has run in the same frame.
        if (Time.timeScale != 0 || string.IsNullOrEmpty(ui.result.text)) return;
        if (manager.Phase == LevelPhase.Lost && !ui.result.text.Contains("基地失守")) return;
        if (manager.Phase == LevelPhase.Won && !ui.result.text.Contains(level.index == 5 ? "第一章完成" : "本关胜利")) return;
        level.progressAtSettlement = Chapter1Progress.Completed;
        if (manager.Phase == LevelPhase.Lost)
        {
            if (!report.lossRestartReset || report.mode == "loss-probe")
            {
                previousManager = manager; Detach(); report.stage = "WaitingRestart"; requestedAt = Now;
                Click(ui.restart, "restart-after-real-loss"); Save();
            }
            else ContinueAfterLoss(level.index + 1);
            return;
        }
        Require(LevelStatus.Lives > 0 && LevelStatus.Round == LevelStatus.TotalRound && LevelStatus.EnemyBaseList.Count == 0, "Won without surviving and clearing all rounds");
        if (report.mode == "loss-probe") { Finish("Baseline B-route probe unexpectedly won; a real failure/restart was not demonstrated."); return; }
        if (level.index < 5)
        {
            if (!ui.next.gameObject.activeInHierarchy || !ui.next.interactable) return;
            int next = level.index + 1; report.nextButtonTransitions++;
            Detach(); report.expectedLevel = next; report.loadOrigin = "won-next-button"; report.stage = "WaitingLevel"; requestedAt = Now;
            Click(ui.next, "next-level-button"); RestorePrefs(); Save();
        }
        else
        {
            Require(!ui.next.gameObject.activeSelf && ui.result.text.Contains("本关胜利") && Chapter1Progress.Completed == 5, "Final chapter UI did not finish/hide next");
            Detach(); report.stage = "FinalNoLoop"; finalFrame = Time.frameCount;
            Click(ui.next, "final-hidden-next-negative-probe", true); Save();
        }
    }
    static void ContinueAfterLoss(int next)
    {
        RestorePrefs();
        if (next > 5) { Evaluate(); return; }
        RequestFixture(next, "primary", "previous-strategy-lost-direct-fixture");
    }
    static void RequestFixture(int index, string mode, string origin)
    {
        Detach(); report.expectedLevel = index; report.mode = mode; report.loadOrigin = origin;
        report.stage = "WaitingLevel"; requestedAt = Now;
        Record("direct-scene-fixture", Chapter1Progress.SceneName(index) + "; does not test menu unlock/input delivery");
        Time.timeScale = 1; SceneManager.LoadScene(Chapter1Progress.SceneName(index)); Save();
    }
    static void MenuReady()
    {
        Require(Now - requestedAt < LoadTimeout, "Return-to-menu timed out");
        if (SceneManager.GetActiveScene().name != "START" || Time.timeSinceLevelLoad < .08f) return;
        var menu = Object.FindObjectsByType<Chapter1UI>(FindObjectsSortMode.None).SingleOrDefault(x => x.mainMenu);
        if (menu == null) return;
        Require(menu.levels.Length == 5 && menu.levels.All(button => button.interactable), "Chapter menu did not display five playable levels");
        report.returnedToCompletedMenu = true; Record("chapter-menu", menu.status.text); RestorePrefs();
        if (report.lossRestartReset) Evaluate();
        else RequestFixture(5, "loss-probe", "natural-loss-probe-direct-fixture");
    }

    static void Click(Button button, string action, bool negativeProbe = false, string detail = "")
    {
        Require(button != null, "Missing UI button for " + action);
        // Negative probes deliberately call the disabled handler, verifying its shared business guard as well as UI state.
        if (!negativeProbe) Require(button.gameObject.activeInHierarchy && button.interactable, "UI button unavailable: " + action + " " + detail);
        Record("button-before:" + action, detail + "; interactable=" + button.interactable + "; negativeProbe=" + negativeProbe);
        button.onClick.Invoke(); Record("button-after:" + action, detail);
    }
    static void Evaluate()
    {
        report.allFiveWon = report.levels.Count(x => x.mode == "primary" && x.outcome == "Won") == 5;
        var missing = new List<string>();
        if (!report.allFiveWon) missing.Add("At least one candidate level did not actually reach Won");
        if (report.nextButtonTransitions != 4) missing.Add("The full 1-to-5 chain through winning next buttons was not demonstrated");
        if (!report.lossRestartReset) missing.Add("No real loss followed by verified reset");
        if (!report.m1OccupiedRefusal || !report.m1MovingRefusal || !report.m1CooldownRefusal) missing.Add("M1 occupied/moving/cooldown refusal evidence incomplete");
        if (!report.m5Occupied || !report.m5Waited || !report.m5DeadlineReleased || !report.m5EarlyReleased || !report.m5Exited) missing.Add("M5 occupancy/wait/absolute deadline/UI early-release/living exit evidence incomplete");
        if (report.queuePairSamples == 0 || report.sharedRoadPairSamples == 0) missing.Add("No real shared-road queue pair observed");
        if (report.levels.Where(x => x.mode == "primary").Any(x => !x.sawDamage || !x.sawMovement)) missing.Add("Actual movement/combat damage not observed in every level");
        if (!report.finalNoSelfLoop || !report.returnedToCompletedMenu) missing.Add("Chapter-end navigation incomplete");
        if (report.levels.Where(x => x.mode == "primary").Any(x => !x.pausedCombatRefundBlocked)) missing.Add("Paused-combat refund guard not observed in every level");
        if (report.levels.Where(x => x.mode == "primary").Any(x => !x.allOutEnemiesRemainGuarded)) missing.Add("All-out but live-enemy guard not observed in every level");
        Finish(missing.Count == 0 ? null : string.Join("; ", missing));
    }
    static void RestorePrefs()
    {
        if (report.originalProgressExisted) PlayerPrefs.SetInt(ProgressKey, report.originalProgressRaw); else PlayerPrefs.DeleteKey(ProgressKey);
        PlayerPrefs.Save();
        report.progressRestored = PlayerPrefs.HasKey(ProgressKey) == report.originalProgressExisted && (!report.originalProgressExisted || PlayerPrefs.GetInt(ProgressKey) == report.originalProgressRaw);
    }
    static void Finish(string failure, bool requestStop = true)
    {
        if (report == null || finishing) return;
        finishing = true; report.stage = "Finishing"; requestedAt = Now;
        if (failure != null)
        {
            report.failures.Add(failure);
            // Capture before changing clocks or exiting Play; pooled enemies lose road ownership on disable.
            try { report.failureSnapshot = CaptureFailureSnapshot(); }
            catch (Exception e) { report.failureSnapshotError = e.ToString(); }
        }
        report.allFiveWon = report.levels.Count(x => x.mode == "primary" && x.outcome == "Won") == 5;
        if (level != null && level.outcome == "running")
        {
            level.outcome = "Aborted"; level.lastRound = LevelStatus.Round; level.endMoney = LevelStatus.Money; level.endLives = LevelStatus.Lives;
            level.remainingEnemies = LevelStatus.EnemyBaseList.Count; level.wallSeconds = Now - level.startedWall; level.gameSeconds = Time.time - level.startedGameTime;
        }
        if (wave != null && wave.outcome == "running")
        {
            wave.outcome = "aborted"; wave.endMoney = LevelStatus.Money; wave.endLives = LevelStatus.Lives;
            wave.gameSeconds = Time.time - wave.startedGameTime;
        }
        Detach(); RestorePrefs(); RestoreSettings(); Save();
        if (requestStop && EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode();
        else if (!EditorApplication.isPlayingOrWillChangePlaymode) Exit();
    }
    static FailureSnapshot CaptureFailureSnapshot()
    {
        var snapshot = new FailureSnapshot {
            scene = SceneManager.GetActiveScene().path, gameTime = Time.time, timeScale = Time.timeScale, frame = Time.frameCount,
            phase = StatusManager.Current != null ? StatusManager.Current.Phase.ToString() : "none",
            money = LevelStatus.Money, lives = LevelStatus.Lives, round = LevelStatus.Round, enemyListCount = LevelStatus.EnemyBaseList.Count
        };
        // Read mechanism state first: RemainingDistance below can query admission-rejection diagnostics.
        foreach (var mechanism in Object.FindObjectsByType<TabletopMechanism>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            snapshot.mechanisms.Add(new FailureMechanism {
                name = mechanism.name, id = mechanism.id, kind = mechanism.chapterOneKind.ToString(),
                occupiedUnits = mechanism.OccupiedUnits, reservedUnits = mechanism.ReservedUnits, occupants = mechanism.OccupantCount,
                alternate = mechanism.Alternate, moving = mechanism.IsMoving, cooldown = mechanism.RemainingCooldown,
                holdDeadline = mechanism.HoldDeadline, releasing = mechanism.IsReleasing
            });
        var graph = TabletopLevel.Instance != null ? TabletopLevel.Instance.Graph : null;
        foreach (var enemy in LevelStatus.EnemyBaseList.Where(x => x != null && !x.isdead).ToArray())
        {
            var path = enemy.GetComponent<EnemyPathFollower>();
            var item = new FailureEnemy {
                snapshotId = snapshot.enemies.Count, name = enemy.name, hp = enemy.CurrentHealth, spawnVersion = enemy.SpawnVersion,
                worldPosition = enemy.transform.position, hasFollower = path != null
            };
            if (path != null)
            {
                item.roadIndex = path.RoadIndex; item.distance = path.Distance; item.waiting = path.Waiting;
                item.isOnRoad = path.IsOnRoad; item.surfaceLocalPosition = path.SurfaceLocalPosition;
                item.paused = path.Paused; item.crowdControlled = enemy.IsCrowdControlled; item.bodyRadius = path.BodyRadius;
                // Strings preserve Infinity/NaN or a getter failure without producing invalid JSON or losing the other enemies.
                try { item.remainingDistance = path.RemainingDistance.ToString("R", CultureInfo.InvariantCulture); }
                catch (Exception e) { item.remainingDistance = "unavailable"; item.readError = e.ToString(); }
                if (graph != null && path.RoadIndex >= 0 && path.RoadIndex < graph.roads.Length)
                {
                    var road = graph.roads[path.RoadIndex];
                    item.roadName = road.name; item.roadLength = graph.Length(path.RoadIndex); item.lane = road.lane;
                    item.next = (int[])road.next.Clone(); item.bypass = road.bypass; item.admissionMechanism = road.admissionMechanism;
                    item.roadMechanism = road.mechanism;
                }
            }
            snapshot.enemies.Add(item);
        }
        return snapshot;
    }
    static void RestoreSettings()
    {
        Time.captureDeltaTime = report.originalCaptureDelta; Time.timeScale = report.originalTimeScale;
        QualitySettings.vSyncCount = report.originalVsync; Application.targetFrameRate = report.originalTargetFrameRate;
    }
    static void Exit()
    {
        RestorePrefs(); RestoreSettings();
        if (!report.progressRestored) report.failures.Add("Could not restore the exact original PlayerPrefs progress");
        report.finishedUtc = DateTime.UtcNow.ToString("O");
        report.passed = report.allFiveWon && report.failures.Count == 0 && report.runtimeErrors.Count == 0 && report.progressRestored;
        report.status = report.passed ? "passed" : "failed"; report.stage = "Finished"; Save();
        SessionState.SetBool(ActiveKey, false);
        EditorApplication.update -= Tick; EditorApplication.playModeStateChanged -= PlayState; Application.logMessageReceived -= Capture;
        Debug.Log("CH1_REBUILT_PLAYTHROUGH_" + (report.passed ? "PASS " : "FAIL ") + report.output
            + "; editorInfrastructureErrors=" + report.editorInfrastructureErrors.Count
            + (report.editorInfrastructureErrors.Count > 0 ? "; editor infrastructure faults remain unresolved" : ""));
        EditorApplication.Exit(report.passed ? 0 : 1);
    }
    static void Save() { if (report != null) File.WriteAllText(report.output, JsonUtility.ToJson(report, true)); }
    static void Record(string action, string detail)
    {
        var entry = new Trace { utc = DateTime.UtcNow.ToString("O"), action = action, detail = detail,
            scene = SceneManager.GetActiveScene().name, gameTime = Time.time, frame = Time.frameCount,
            phase = StatusManager.Current != null ? StatusManager.Current.Phase.ToString() : "none",
            round = LevelStatus.Round, money = LevelStatus.Money, lives = LevelStatus.Lives, enemies = LevelStatus.EnemyBaseList.Count };
        File.AppendAllText(Path.ChangeExtension(report.output, ".log"), JsonUtility.ToJson(entry) + Environment.NewLine); Save();
    }
    static bool IsKnownEditorFault(string message, string stack, LogType type)
    {
        if ((type != LogType.Exception && type != LogType.Error) || message == null || stack == null
            || stack.Replace('\\', '/').IndexOf("Assets/_Game", StringComparison.OrdinalIgnoreCase) >= 0) return false;
        bool search = message.StartsWith("ArgumentOutOfRangeException:", StringComparison.Ordinal)
            && stack.Contains("UnityEditor.Search.SearchDatabase.GetDefaultSearchDatabase (") && stack.Contains("UnityEditor.Search.SearchInit.IndexationOnStartup (");
        bool relay = message.StartsWith("connection.state_change", StringComparison.Ordinal) && message.Contains("oldState=Connecting newState=Failed")
            && message.Contains("WebSocketException: Unable to connect to the remote server (after 10 attempts)")
            && stack.Contains("Unity.Relay.Editor.RelayService") && stack.Contains("Unity.AI.Tracing");
        return search || relay;
    }
    static void Capture(string message, string stack, LogType type)
    {
        if (report == null || !SessionState.GetBool(ActiveKey, false)) return;
        bool infrastructure = IsKnownEditorFault(message, stack, type);
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
        {
            string evidence = type + ": " + message + "\n" + stack;
            if (infrastructure) report.editorInfrastructureErrors.Add(evidence);
            else report.runtimeErrors.Add(evidence);
        }
        Record(infrastructure ? "editor-infrastructure-" + type : "unity-" + type, message + "\n" + stack);
    }

    [Serializable] sealed class Report
    {
        public string startedUtc, finishedUtc, unity, output, status = "running", stage = "EnteringPlay", mode = "primary", loadOrigin = "initial-edit-scene-fixture";
        public string strategy = "Grouped routing from actual configuration; L4w4 invests B crocodile Lv2 + rabbit Lv2, A stays Lv1; L5w3 wind swarm and runners both use A octopus Lv2 + crocodile Lv2. Lv3 specialization requires an actually affordable refunded budget. First living M5 hold observes waiting and absolute deadline before early release. No game parameters, timeouts, life, money or damage are injected.";
        public string scope = "Game runtime acceptance of rebuilt Level4-derived 3D scenes only: real Play Mode + uGUI/selection handlers; desktop fixture loads. No flat-board coordinates, fixed route lengths or original whitebox indices are assumed. Known exact Search indexing and AI Assistant relay faults are fully preserved in editorInfrastructureErrors and remain unresolved; a passed game run does not imply an exception-free Unity environment. Not controller, hand, Android, PICO, menu-unlock or two-strategy balance acceptance.";
        public int expectedLevel = 1, originalProgressRaw, originalVsync, originalTargetFrameRate, nextButtonTransitions;
        public float originalCaptureDelta, originalTimeScale;
        public bool originalProgressExisted, progressRestored, passed, allFiveWon, lossRestartReset, finalNoSelfLoop, returnedToCompletedMenu;
        public bool m1OccupiedRefusal, m1MovingRefusal, m1CooldownRefusal, m1ReservationRefusal, m5Occupied, m5Waited, m5EarlyReleased, m5DeadlineReleased, m5Exited, m5ScreenshotRequested, bossScreenshotRequested;
        public int queuePairSamples, sharedRoadPairSamples; public float minimumQueueClearance = 1000;
        public FailureSnapshot failureSnapshot; public string failureSnapshotError;
        public List<LevelRun> levels = new List<LevelRun>();
        public List<string> failures = new List<string>(), runtimeErrors = new List<string>(), editorInfrastructureErrors = new List<string>();
    }
    [Serializable] sealed class FailureSnapshot
    {
        public string scene, phase; public float gameTime, timeScale; public int frame, money, lives, round, enemyListCount;
        public List<FailureEnemy> enemies = new List<FailureEnemy>(); public List<FailureMechanism> mechanisms = new List<FailureMechanism>();
    }
    [Serializable] sealed class FailureEnemy
    {
        public int snapshotId, spawnVersion, roadIndex = -1, lane, bypass = -1, admissionMechanism = -1, roadMechanism = -1;
        public string name, roadName, remainingDistance, readError; public float hp, distance, roadLength, bodyRadius;
        public bool hasFollower, waiting, isOnRoad, paused, crowdControlled; public Vector3 worldPosition, surfaceLocalPosition;
        public int[] next = Array.Empty<int>();
    }
    [Serializable] sealed class FailureMechanism
    {
        public string name, kind; public int id, occupiedUnits, reservedUnits, occupants;
        public bool alternate, moving, releasing; public float cooldown, holdDeadline;
    }
    [Serializable] sealed class LevelRun
    {
        public int index, startMoney, startLives, endMoney, endLives, lastRound, remainingEnemies, progressAtSettlement;
        public string mode, loadOrigin, scene, sceneHash, definition, definitionHash, definitionJson, outcome = "running";
        public float startedGameTime, gameSeconds;
        public double startedWall, wallSeconds;
        public bool pausedCombatRefundBlocked, allOutEnemiesRemainGuarded, sawDamage, sawMovement, runtimeScreenshotRequested;
        public List<WaveRun> waves = new List<WaveRun>();
        public List<TowerConfig> towers = new List<TowerConfig>();
        public List<GroupConfig> groups = new List<GroupConfig>();
    }
    [Serializable] sealed class WaveRun
    {
        public int number, expectedSpawns, spawned, startMoney, startLives, endMoney, endLives;
        public string id, investment, outcome = "running";
        public float preparationObserved, preparationElapsed, startedGameTime, gameSeconds;
        public List<string> spawnIds = new List<string>();
    }
    [Serializable] sealed class TowerConfig { public string slot, kind, special; public int[] costs; public float[] damage; }
    [Serializable] sealed class GroupConfig { public string wave, enemy, statsJson; public int count; public float at, gap; }
    [Serializable] sealed class Trace { public string utc, action, detail, scene, phase; public float gameTime; public int frame, round, money, lives, enemies; }
    sealed class PathSample { public int version; public bool onM5; }
    sealed class SpawnSample { public int version; public float startAt; }
    sealed class CombatSample { public int version; public float health; public Vector3 origin; }
}
