using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Actual Play comparison only: original UI/mechanism events, equal upgrades, no HP edits or forced outcomes.
[InitializeOnLoad]
public static class OriginalLevel4Verification
{
    const string Key = "OriginalLevel4Verification.Active";
    const string ScenePath = "Assets/_Game/Scenes/PlayableLevels/Level_4.unity";
    // Filled from the original-scene inventory / fixed-policy measurements, never from future enemy spawns.
    public const bool WestAlternate = false;
    public const int ActiveLowerMask = 3;
    public const bool WaterWaveEast = true;
    static string Folder => Path.GetFullPath(Environment.GetEnvironmentVariable("CUTE_DEFENSE_LEVEL4_VERIFY_OUTPUT") ?? Path.Combine(Application.dataPath, "../../SetupEvidence/level4-independent-movement-20261105"));
    static Report report;
    static Policy current;
    static TabletopLevel table;
    static Level4DemoUI ui;
    static Level4RecordingView view;
    static TabletopMechanism[] mechanisms;
    static int frame = -1, prepared = -1, nextEnemy;
    static float began, nextDecision, nextSave;
    static bool exiting, hooked;
    static readonly Dictionary<EnemyBase, Track> live = new Dictionary<EnemyBase, Track>();
    static readonly HashSet<int> approachRoads = new HashSet<int>();
    static Shot shot;
    sealed class Track { public EnemySample sample; public bool frozen; }
    sealed class Shot { public string name; public Vector3 point; public int frame; }

    static OriginalLevel4Verification()
    {
        if (!SessionState.GetBool(Key, false)) return;
        string file = Path.Combine(Folder, "report.json");
        if (!File.Exists(file)) { SessionState.SetBool(Key, false); return; }
        report = JsonUtility.FromJson<Report>(File.ReadAllText(file)); HookEditor();
    }
    public static void RunFixedOnly() { Run(false, true); }
    public static void RunCompare() { OriginalLevel4Data.Build(); Run(true, true); }
    public static void RunActive() { Run(true, false); }
    public static void RunUpgradeCompare() { Run(true, true, "slot.middle"); }
    public static void RunPenguinUpgradeCompare() { Run(true, true, "slot.penguins"); }
    public static void RunProgressionActive() { OriginalLevel4Data.Build(); Run(true, false, null, true); }
    public static void RunEasyBalanceActive()
    {
        OriginalLevel4Data.VerifyEasyBalance();
        Environment.SetEnvironmentVariable("CUTE_DEFENSE_LEVEL4_VERIFY_OUTPUT", Path.GetFullPath(Path.Combine(Application.dataPath, "../Reports/Level4Easy")));
        Run(true, false, null, true);
    }
    static void Run(bool active, bool fixedPolicies, string upgradeSlot = null, bool progressionMode = false)
    {
        if (!Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Use an idle batch Editor; this runner owns Play and Editor exit.");
        Directory.CreateDirectory(Folder); File.WriteAllText(Path.Combine(Folder, "trace.jsonl"), "");
        report = new Report { started = DateTime.UtcNow.ToString("O"), stage = "loading", captureDelta = Time.captureDeltaTime,
            timeScale = Time.timeScale, vsync = QualitySettings.vSyncCount, targetFps = Application.targetFrameRate, requireActiveWin = active, upgradeMode = upgradeSlot != null, upgradeSlot = upgradeSlot, progressionMode = progressionMode };
        if (report.upgradeMode) report.scope = "Actual Editor Play, original scene/data; all policies buy the same " + upgradeSlot + " Lv2 upgrade for100 through original UI after wave1, no added money. Other towers remain Lv1. Not headset/performance/human acceptance; mask bit0=M0 bit1=M1 bit2=M2.";
        if (progressionMode) report.scope = "Actual Editor Play, active routing with self-earned original-UI upgrades: Croc2 -> Rabbit2 -> Croc3 -> Penguins2; Preparing only after wave1, max450 spend, no added money or level edits. This is normal-play feasibility, NOT an equal-investment policy comparison or headset acceptance.";
        if (active) report.policies.Add(new Policy { name = "active", active = true });
        if (fixedPolicies) for (int mask = 0; mask < 8; mask++) report.policies.Add(new Policy { name = "fixed-" + mask, mask = mask });
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        SessionState.SetBool(Key, true); Save(); HookEditor(); EditorApplication.EnterPlaymode();
    }
    static void HookEditor()
    {
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        Application.logMessageReceived -= Log; Application.logMessageReceived += Log;
    }
    static void HookCombat(bool value)
    {
        if (hooked) { EnemyBase.StatusApplied -= Status; EnemyBase.Removed -= Removed; Chapter1Combat.ThermalHit -= Thermal; Chapter1Combat.FreezeHit -= Freeze; Chapter1Combat.ConductionResolved -= Conducted; }
        hooked = value;
        if (value) { EnemyBase.StatusApplied += Status; EnemyBase.Removed += Removed; Chapter1Combat.ThermalHit += Thermal; Chapter1Combat.FreezeHit += Freeze; Chapter1Combat.ConductionResolved += Conducted; }
    }
    static void Log(string text, string stack, LogType type)
    {
        if (report == null || (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)) return;
        if (stack.Contains("Unity.AI.Tracing") && stack.Contains("Unity.Relay.Editor")) report.editorDiagnostics.Add(text + "\n" + stack);
        else { report.errorCount++; if (report.errors.Count < 80) report.errors.Add(text + "\n" + stack); }
        Save();
    }
    static void Tick()
    {
        if (report == null || !SessionState.GetBool(Key, false)) return;
        try
        {
            if (exiting || report.stage == "exit") { if (!EditorApplication.isPlayingOrWillChangePlaymode) Exit(); return; }
            if ((DateTime.UtcNow - DateTime.Parse(report.started, null, System.Globalization.DateTimeStyles.RoundtripKind)).TotalSeconds > 900)
            { Finish("900s wall-clock timeout"); return; }
            if (!Application.isPlaying || frame == Time.frameCount) return;
            frame = Time.frameCount; if (Time.timeSinceLevelLoad < .6f) return;
            if (table == null)
            {
                table = Object.FindFirstObjectByType<TabletopLevel>(); ui = Object.FindFirstObjectByType<Level4DemoUI>();
                if (table == null || ui == null || ui.WaveButton == null || StatusManager.Current == null) { table = null; return; }
                if (table.Graph.roads.Length != 17) throw new InvalidOperationException("Expected original 17-road Level4");
                current = report.policies[report.policyIndex]; mechanisms = table.GetComponentsInChildren<TabletopMechanism>().OrderBy(x => x.id).ToArray();
                if (mechanisms.Length != 3 || mechanisms.Where((x, i) => x.id != i).Any()) throw new InvalidOperationException("Expected original mechanisms 0/1/2");
                current.definition = LevelContext.Current.definition.id; current.startLives = current.lastLives = LevelStatus.Lives; current.startMoney = LevelStatus.Money;
                current.expectedWaves = LevelContext.Current.definition.waves.rounds.Length; current.errorAtStart = report.errorCount; current.started = DateTime.UtcNow.ToString("O");
                began = Time.time; nextDecision = nextSave = 0; prepared = -1; nextEnemy = 0; live.Clear(); shot = null;
                approachRoads.Clear(); var spawn = table.GetComponentsInChildren<SpawnPointBinding>().Single(x => x.spawnPointId == "spawn.entry");
                CollectApproach(spawn.roadIndex);
                view = table.GetComponent<Level4RecordingView>(); view.resolution = new Vector2Int(1280, 720);
                var camera = view.EnsureCamera(); var head = Camera.main;
                if (head == null) { var go = new GameObject("Temporary original-Level4 verification head"); go.tag = "MainCamera"; head = go.AddComponent<Camera>(); }
                head.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                Time.captureDeltaTime = .05f; Time.timeScale = 1; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
                report.stage = "playing"; HookCombat(true); Trace("begin", null, "mask bit0=M0 bit1=M1 bit2=M2");
                if (report.policyIndex == 0) Capture("board"); Save();
            }
            Observe(); ProcessShot();
            if (table.GetComponentsInChildren<TowerSlotBinding>().Any(x => x.Level !=
                (report.progressionMode ? current.purchases.LastOrDefault(p => p.slot == x.slotId)?.levelAfter ?? 1 :
                    report.upgradeMode && current.upgradeSucceeded && x.slotId == report.upgradeSlot ? 2 : 1)))
                throw new InvalidOperationException("Unexpected tower level outside the equal upgrade schedule");
            var manager = StatusManager.Current;
            if (manager.Phase == LevelPhase.Won || manager.Phase == LevelPhase.Lost) { EndPolicy(manager.Phase.ToString()); return; }
            if (Time.time - began > 900) { EndPolicy("Timeout"); return; }
            if (manager.Phase == LevelPhase.Preparing)
            {
                if (prepared != LevelStatus.Round)
                {
                    prepared = LevelStatus.Round;
                    if (report.upgradeMode && prepared == 1) UpgradeTarget();
                    if (report.progressionMode && prepared > 0) BuyProgression();
                    int mask = current.active ? ActiveLowerMask | (EastForWave(prepared) ? 4 : 0) : current.mask;
                    for (int id = 0; id < 3; id++) Select(id, (mask & (1 << id)) != 0);
                    Save();
                }
                if (manager.CanStartRound && mechanisms.All(x => !x.IsMoving))
                { VerifyPreview(prepared); ui.WaveButton.onClick.Invoke(); current.startedWaves++; Trace("waveBegin", null, ""); }
            }
            else if (manager.Phase == LevelPhase.Combat && current.active && Time.time >= nextDecision)
            {
                nextDecision = Time.time + .15f;
                var leader = LevelStatus.EnemyBaseList.Where(Chapter1Combat.CanHit)
                    .Select(x => new { enemy = x, path = x.GetComponent<EnemyPathFollower>() })
                    .Where(x => x.path != null && approachRoads.Contains(x.path.RoadIndex))
                    .OrderBy(x => table.Graph.roads[x.path.RoadIndex].mechanism == 2 ? 0 : 1)
                    .ThenBy(x => x.enemy.remainingDistance).Select(x => x.enemy).FirstOrDefault();
                if (leader != null) Select(2, leader.element == CombatElement.Ice ? !WestAlternate : leader.element == CombatElement.Wind ? WestAlternate : WaterWaveEast);
            }
            if (Time.time >= nextSave) { nextSave = Time.time + 2; Save(); }
        }
        catch (Exception e) { Finish(e.ToString()); }
    }
    static bool EastForWave(int zeroBased)
    {
        // Wave preview is visible to the player; future groups never drive combat-time decisions.
        var first = LevelContext.Current.definition.waves.rounds[zeroBased].groups.OrderBy(x => x.startAtSeconds).First().enemy.Resolve();
        return first.element == CombatElement.Wind ? WestAlternate : first.element == CombatElement.Ice ? !WestAlternate : WaterWaveEast;
    }
    static void VerifyPreview(int zeroBased)
    {
        Canvas.ForceUpdateCanvases();
        var preview = Object.FindObjectsByType<PreviewEnemyUI>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Single(x => x.gameObject.scene == table.gameObject.scene);
        string title = preview.BGImage.GetComponentInChildren<TMPro.TMP_Text>(true).text;
        if (title != "即将来敌") throw new InvalidOperationException("Preview title must remain short and fixed: " + title);
        var groups = LevelContext.Current.definition.waves.rounds[zeroBased].groups.GroupBy(x => x.enemy.Id).ToArray();
        if (preview.enemyCount != groups.Length || preview.indexs.Count != groups.Length)
            throw new InvalidOperationException("Preview enemy count differs from configured types");
        for (int i = 0; i < groups.Length; i++)
        {
            var expected = new ResolvedEnemy(groups[i].First().enemy); var entry = preview.previewElements[i];
            if (expected.Icon == null || entry.enemyImage.sprite != expected.Icon || !entry.enemyImage.enabled || !entry.enemyText.enabled ||
                entry.enemyText.text != "× " + groups[i].Sum(x => x.count))
                throw new InvalidOperationException("Preview must show its original enemy sprite and quantity only: " + groups[i].Key);
        }
        current.previewChecks++; Trace("previewVerified", null, "wave=" + (zeroBased + 1) + " title=" + title + " types=" + groups.Length);
    }
    static void CollectApproach(int road)
    {
        if (!approachRoads.Add(road) || table.Graph.roads[road].mechanism == 2) return;
        foreach (int next in table.Graph.roads[road].next) CollectApproach(next);
    }
    static void Select(int id, bool desired)
    {
        var mechanism = mechanisms[id]; if (mechanism.RequestedAlternate == desired) return;
        int before = mechanism.SuccessfulOperations; GameEvents.Instance.SwitchPath(id);
        var operation = new Operation { time = Time.time - began, wave = LevelStatus.Round, mechanism = id, alternate = desired,
            combat = StatusManager.Current.Phase == LevelPhase.Combat, accepted = mechanism.SuccessfulOperations == before + 1 };
        current.operations.Add(operation);
        if (operation.combat && LevelStatus.Round == current.expectedWaves && operation.accepted) current.finalWaveOperations++;
        if (!operation.accepted) current.rejectedOperations++;
        Trace("switch", null, "id=" + id + " alternate=" + desired + " accepted=" + operation.accepted);
    }
    static void BuyProgression()
    {
        string[] slots = { "slot.middle", "slot.exit", "slot.middle", "slot.penguins" };
        int[] costs = { 100, 100, 150, 100 }, levels = { 2, 2, 3, 2 };
        while (current.purchases.Count < slots.Length)
        {
            int step = current.purchases.Count;
            var slot = table.GetComponentsInChildren<TowerSlotBinding>().Single(x => x.slotId == slots[step]);
            if (slot.UpgradeCost != costs[step] || slot.Level + 1 != levels[step])
                throw new InvalidOperationException("Progression upgrade differs from original UI cost/level");
            if (LevelStatus.Money < costs[step]) return;
            var purchase = new Purchase { slot = slot.slotId, waveCompleted = LevelStatus.Round, moneyBefore = LevelStatus.Money, cost = costs[step] };
            ui.SelectTower(slot); Canvas.ForceUpdateCanvases(); ui.UpgradeButton.onClick.Invoke();
            purchase.moneyAfter = LevelStatus.Money; purchase.levelAfter = slot.Level;
            if (purchase.moneyBefore - purchase.moneyAfter != purchase.cost || slot.Level != levels[step])
                throw new InvalidOperationException("Earned-money progression UI purchase failed");
            current.upgradeSpend += purchase.cost; purchase.cumulativeSpend = current.upgradeSpend; current.purchases.Add(purchase); ui.SelectTower(null);
            if (current.upgradeSpend > 450) throw new InvalidOperationException("Progression exceeded450 budget");
            Trace("upgrade", null, purchase.slot + " cost=" + purchase.cost + " level=" + purchase.levelAfter + " cumulativeSpend=" + current.upgradeSpend); Save();
        }
    }
    static void UpgradeTarget()
    {
        var slot = table.GetComponentsInChildren<TowerSlotBinding>().Single(x => x.slotId == report.upgradeSlot);
        current.moneyBeforeUpgrade = LevelStatus.Money;
        if (slot.Level != 1 || slot.UpgradeCost != 100 || LevelStatus.Money < 100)
            throw new InvalidOperationException("Earned funds / upgrade cost do not match the equal schedule: " + report.upgradeSlot);
        ui.SelectTower(slot); Canvas.ForceUpdateCanvases(); ui.UpgradeButton.onClick.Invoke();
        current.moneyAfterUpgrade = LevelStatus.Money; current.levelAfterUpgrade = slot.Level;
        current.upgradeSpend = current.moneyBeforeUpgrade - current.moneyAfterUpgrade;
        current.upgradeSucceeded = slot.Level == 2 && current.upgradeSpend == 100;
        ui.SelectTower(null); Trace("upgrade", null, report.upgradeSlot + " actualSpend=" + current.upgradeSpend + " level=" + slot.Level); Save();
        if (!current.upgradeSucceeded) throw new InvalidOperationException("Original upgrade UI did not spend100 / reach Lv2: " + report.upgradeSlot);
    }
    static Track Get(EnemyBase enemy)
    {
        if (live.TryGetValue(enemy, out var t) && t.sample.spawnVersion == enemy.SpawnVersion) return t;
        t = new Track { sample = new EnemySample { id = ++nextEnemy, spawnVersion = enemy.SpawnVersion, wave = LevelStatus.Round,
            element = enemy.element.ToString(), body = enemy.name, startHP = enemy.startHealth, endHP = -1 } };
        live[enemy] = t; current.enemies.Add(t.sample); return t;
    }
    static int Road(EnemyBase enemy) => enemy.GetComponent<EnemyPathFollower>()?.RoadIndex ?? -1;
    static WaveResult Wave(int number)
    {
        var wave = current.waves.FirstOrDefault(x => x.wave == number);
        if (wave == null) { wave = new WaveResult { wave = number }; current.waves.Add(wave); }
        return wave;
    }
    static void Observe()
    {
        foreach (var enemy in LevelStatus.EnemyBaseList.ToArray())
        {
            if (!Chapter1Combat.CanHit(enemy)) continue;
            var t = Get(enemy); int road = Road(enemy);
            if (t.sample.roads.Count == 0 || t.sample.roads.Last() != road) t.sample.roads.Add(road);
            if (enemy.IsFrozen && !t.frozen) { t.sample.freezes++; Wave(t.sample.wave).freezes++; QueueShot("freeze", enemy.transform.position); }
            t.frozen = enemy.IsFrozen;
        }
    }
    static void Status(EnemyBase enemy, CombatElement element)
    {
        if (current == null || table == null) return;
        var s = Get(enemy).sample;
        s.status.Add(new StatusSample { time = Time.time - began, road = Road(enemy), element = element.ToString(), hpBeforeHit = enemy.CurrentHealth,
            wet = enemy.HasElement(CombatElement.Water, Time.time), ice = enemy.HasElement(CombatElement.Ice, Time.time), electric = enemy.HasElement(CombatElement.Electric, Time.time) });
        Trace("status", enemy, element.ToString());
    }
    static void Removed(EnemyBase enemy, bool escaped)
    {
        if (current == null || table == null) return;
        var s = Get(enemy).sample;
        if (!string.IsNullOrEmpty(s.terminal)) { current.duplicateRemovals++; return; }
        s.terminal = escaped ? "escaped" : "killed"; s.endHP = enemy.CurrentHealth; s.terminalAt = Time.time - began;
        s.roads.Add(Road(enemy)); var w = Wave(s.wave);
        if (escaped) { w.escapes++; w.nominalLeak += enemy.deathCount; w.actualLeak += Mathf.Max(0, current.lastLives - LevelStatus.Lives); current.lastLives = LevelStatus.Lives; w.escapedHP += enemy.CurrentHealth; }
        else w.kills++;
        Trace("removed", enemy, s.terminal);
    }
    static void Freeze(EnemyBase enemy)
    {
        if (current == null || table == null) return;
        var s = Get(enemy).sample; var w = Wave(s.wave); s.freezeHitCount++; w.freezeHits++;
        if (s.freezeHitCount == 2) w.repeatedFreezeEnemies++;
        s.comboHits.Add(new ComboHit { kind = "freeze", time = Time.time - began, road = Road(enemy), hp = enemy.CurrentHealth });
        Trace("freezeHit", enemy, "actualPositiveHit freezeHitCount=" + s.freezeHitCount); QueueShot("freeze", enemy.transform.position);
    }
    static void Thermal(EnemyBase enemy, float damage)
    {
        if (current == null || table == null) return;
        var s = Get(enemy).sample; var w = Wave(s.wave); s.thermalHits++; w.thermalHits++;
        if (s.thermalHits == 2) w.repeatedThermalEnemies++;
        s.comboHits.Add(new ComboHit { kind = "thermal", time = Time.time - began, road = Road(enemy), hp = enemy.CurrentHealth, damage = damage });
        Trace("thermal", enemy, "actualDamage=" + damage);
    }
    static void Conducted(EnemyBase enemy, int targets, CombatElement element)
    {
        if (current == null || table == null || targets <= 0) return;
        var s = Get(enemy).sample; var w = Wave(s.wave); s.conductionBatches++; w.conductionBatches++; w.conductedTargets += targets;
        bool wet = enemy.HasElement(CombatElement.Water, Time.time);
        if (wet) { w.wetConductionBatches++; s.wetConductionHits++; if (s.wetConductionHits == 2) w.repeatedWetConductionEnemies++; }
        s.comboHits.Add(new ComboHit { kind = wet ? "wetConduction" : "conduction", time = Time.time - began, road = Road(enemy),
            hp = enemy.CurrentHealth, targets = targets, attack = element.ToString() });
        Trace("conduction", enemy, "attack=" + element + " actualTargets=" + targets + " wet=" + enemy.HasElement(CombatElement.Water, Time.time));
        QueueShot("conduction", enemy.transform.position);
    }
    static void Trace(string kind, EnemyBase enemy, string detail)
    {
        if (current == null) return;
        File.AppendAllText(Path.Combine(Folder, "trace.jsonl"), JsonUtility.ToJson(new TraceRow { kind = kind, policy = current.name,
            time = Time.time - began, wave = LevelStatus.Round, enemy = enemy != null ? Get(enemy).sample.id : 0,
            road = enemy != null ? Road(enemy) : -1, hp = enemy != null ? enemy.CurrentHealth : -1, detail = detail }) + "\n");
    }
    static void QueueShot(string name, Vector3 point)
    {
        if (report.policyIndex != 0 || shot != null || current.screenshots.Contains(name)) return;
        shot = new Shot { name = name, point = point, frame = Time.frameCount + 2 };
    }
    static void ProcessShot()
    {
        if (shot == null || Time.frameCount < shot.frame) return;
        var go = new GameObject("Temporary actual effect framing"); go.transform.position = shot.point;
        view.SetFocus(go.transform); Capture(shot.name); view.ClearFocus(); Object.DestroyImmediate(go); shot = null;
    }
    static void Capture(string name)
    {
        Canvas.ForceUpdateCanvases(); var camera = view.EnsureCamera(); camera.Render();
        var old = RenderTexture.active; var rt = view.Output; RenderTexture.active = rt;
        var image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        try { image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); image.Apply(); File.WriteAllBytes(Path.Combine(Folder, current.name + "-" + name + ".png"), image.EncodeToPNG()); }
        finally { RenderTexture.active = old; Object.DestroyImmediate(image); }
        current.screenshots.Add(name);
    }
    static void EndPolicy(string outcome)
    {
        current.outcome = outcome; current.endLives = LevelStatus.Lives; current.endMoney = LevelStatus.Money;
        current.reachedWave = LevelStatus.Round; current.seconds = Time.time - began; current.errors = report.errorCount - current.errorAtStart;
        current.finished = DateTime.UtcNow.ToString("O"); Trace("end", null, outcome + " lives=" + current.endLives); HookCombat(false); Save();
        if (++report.policyIndex >= report.policies.Count) { Finish(null); return; }
        report.stage = "loading"; current = null; table = null; ui = null; view = null; mechanisms = null; live.Clear(); shot = null; Save();
        Time.timeScale = 1; SceneManager.LoadScene("Level_4", LoadSceneMode.Single);
    }
    static void Finish(string failure)
    {
        if (exiting) return; exiting = true; report.failure = failure; report.stage = "exit"; HookCombat(false); Save();
        Time.captureDeltaTime = report.captureDelta; Time.timeScale = report.timeScale; QualitySettings.vSyncCount = report.vsync; Application.targetFrameRate = report.targetFps;
        EditorApplication.ExitPlaymode();
    }
    static void Exit()
    {
        // A Lost policy is a legitimate measured outcome, not a runner failure or a fabricated pass.
        report.equalUpgrade = !report.progressionMode && report.policies.All(x => report.upgradeMode ? x.upgradeSucceeded && x.upgradeSpend == 100 : x.upgradeSpend == 0);
        report.passed = string.IsNullOrEmpty(report.failure) && report.errorCount == 0 && (report.progressionMode || report.equalUpgrade) && report.policies.All(x => x.outcome == "Won" || x.outcome == "Lost") &&
            (!report.requireActiveWin || report.policies.First(x => x.active).outcome == "Won");
        report.finished = DateTime.UtcNow.ToString("O"); report.stage = "finished"; Save(); SessionState.SetBool(Key, false);
        EditorApplication.update -= Tick; Application.logMessageReceived -= Log;
        Debug.Log("ORIGINAL_LEVEL4_COMPARE_" + (report.passed ? "VALID" : "INVALID") + " " + Path.Combine(Folder, "report.json"));
        EditorApplication.Exit(report.passed ? 0 : 1);
    }
    static void Save() => File.WriteAllText(Path.Combine(Folder, "report.json"), JsonUtility.ToJson(report, true));

    [Serializable] sealed class Report
    {
        public string started, finished, stage, failure, upgradeSlot;
        public string repeatMetrics = "freezes counts observed IsFrozen episode edges. freezeHits counts real positive-damage hits that refresh water+ice freeze. repeated*Enemies counts an enemy only when its actual per-kind combo hit/batch count reaches2. No status event alone establishes a combo damage/refresh result.";
        public string scope = "Actual Editor Play, original scene and production data, all towers Lv1 / zero upgrades; not headset/performance/human acceptance. mask bit0=M0 bit1=M1 bit2=M2; true M2 east/fire, false west/ice (inventory-confirmed before interpretation).";
        public bool passed, requireActiveWin, upgradeMode, equalUpgrade, progressionMode; public int policyIndex, errorCount, vsync, targetFps; public float captureDelta, timeScale;
        public List<Policy> policies = new List<Policy>(); public List<string> errors = new List<string>(), editorDiagnostics = new List<string>();
    }
    [Serializable] sealed class Policy
    {
        public string name, definition, started, finished, outcome; public bool active; public int mask, startLives, endLives, startMoney, endMoney, errorAtStart, errors, startedWaves, reachedWave, rejectedOperations, duplicateRemovals, expectedWaves, finalWaveOperations, previewChecks;
        [NonSerialized] public int lastLives;
        public bool upgradeSucceeded; public int upgradeSpend, moneyBeforeUpgrade, moneyAfterUpgrade, levelAfterUpgrade;
        public float seconds; public List<WaveResult> waves = new List<WaveResult>(); public List<EnemySample> enemies = new List<EnemySample>();
        public List<Purchase> purchases = new List<Purchase>(); public List<Operation> operations = new List<Operation>(); public List<string> screenshots = new List<string>();
    }
    [Serializable] sealed class Purchase { public string slot; public int waveCompleted, moneyBefore, moneyAfter, cost, levelAfter, cumulativeSpend; }
    [Serializable] sealed class WaveResult { public int wave, kills, escapes, actualLeak, nominalLeak, freezes, freezeHits, repeatedFreezeEnemies, thermalHits, repeatedThermalEnemies, conductionBatches, conductedTargets, wetConductionBatches, repeatedWetConductionEnemies; public float escapedHP; }
    [Serializable] sealed class EnemySample
    {
        public int id, spawnVersion, wave, freezes, freezeHitCount, thermalHits, conductionBatches, wetConductionHits; public string element, body, terminal; public float startHP, endHP, terminalAt;
        public List<int> roads = new List<int>(); public List<StatusSample> status = new List<StatusSample>(); public List<ComboHit> comboHits = new List<ComboHit>();
    }
    [Serializable] sealed class ComboHit { public string kind, attack; public float time, hp, damage; public int road, targets; }
    [Serializable] sealed class StatusSample { public float time, hpBeforeHit; public int road; public string element; public bool wet, ice, electric; }
    [Serializable] sealed class Operation { public float time; public int wave, mechanism; public bool alternate, combat, accepted; }
    [Serializable] sealed class TraceRow { public string kind, policy, detail; public float time, hp; public int wave, enemy, road; }
}
