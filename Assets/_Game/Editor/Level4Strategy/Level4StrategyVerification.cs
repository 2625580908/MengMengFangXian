using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Explicit real-Play observer/controller. No scene saves, fabricated hits, enemy edits or win forcing.
[InitializeOnLoad]
public static class Level4StrategyVerification
{
    const string Key = "Level4StrategyVerification.Active";
    const string ScenePath = "Assets/_Game/Scenes/PlayableLevels/Level_4.unity";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/level4-strategy-redesign-20261104"));
    static Report report;
    static Policy current;
    static TabletopLevel table;
    static Level4DemoUI ui;
    static Level4RecordingView view;
    static Level4ComboFeedback feedback;
    static TabletopMechanism prepare, finish;
    static int frame = -1, prepared = -1, nextEnemyId;
    static float policyBegan, nextDecision, nextTrace;
    static bool exiting, combatHooked;
    static readonly Dictionary<EnemyBase, Track> live = new Dictionary<EnemyBase, Track>();
    static readonly List<Shot> captures = new List<Shot>();
    sealed class Track { public EnemyBase enemy; public EnemySample sample; public bool wasFrozen; public float lastIceHit = -100; public int iceStreak; }
    sealed class Shot { public string name; public Vector3 point; public int frame; }

    static Level4StrategyVerification()
    {
        if (!SessionState.GetBool(Key, false)) return;
        string file = PathOf("play-report.json");
        if (!File.Exists(file)) { SessionState.SetBool(Key, false); return; }
        report = JsonUtility.FromJson<Report>(File.ReadAllText(file));
        HookEditor();
    }
    public static void RunActive() { Run(false); }
    public static void RunCompare() { Run(true); }
    public static void RunNoUpgradeCompare() { Run(true,true); }
    static void Run(bool compare, bool noUpgrades=false)
    {
        if (!Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Use an idle batch Editor; this runner owns Play and Editor exit.");
        Directory.CreateDirectory(Folder);
        File.WriteAllText(PathOf("trace.jsonl"), "");
        report = new Report { started = DateTime.UtcNow.ToString("O"), compare = compare,
            captureDelta = Time.captureDeltaTime, timeScale = Time.timeScale,
            vsync = QualitySettings.vSyncCount, targetFps = Application.targetFrameRate, stage = "loading" };
        report.noUpgrades=noUpgrades;
        if(noUpgrades) report.policyRules="All towers remain Lv1, equal zero upgrade spend. Active: Ice/Water and visible dense Fire columns use Fire preprocessing; Wind/Boss use Water; Boss/Ice/Wind use the longer direct heavy-hit window; visible Fire/Water crowds pass Electric then Water heavy-hit. Fixed policies hold both selector settings. No enemy edits or fabricated hits.";
        report.policies.Add(new Policy { name = "active", active = true });
        if (compare)
            foreach (var item in new[] {
                new Policy { name = "fixed-water-croc" },
                new Policy { name = "fixed-water-rabbit", fixedRabbit = true },
                new Policy { name = "fixed-fire-croc", fixedFire = true },
                new Policy { name = "fixed-fire-rabbit", fixedFire = true, fixedRabbit = true }
            }) report.policies.Add(item);
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        SessionState.SetBool(Key, true); Save(); HookEditor();
        EditorApplication.EnterPlaymode();
    }
    static string PathOf(string name) => Path.Combine(Folder, name);
    static void HookEditor()
    {
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        Application.logMessageReceived -= Log; Application.logMessageReceived += Log;
    }
    static void HookCombat()
    {
        UnhookCombat();
        EnemyBase.StatusApplied += Status;
        EnemyBase.Removed += Removed;
        Chapter1Combat.ThermalHit += Thermal;
        Chapter1Combat.ConductionResolved += Conducted;
        combatHooked = true;
    }
    static void UnhookCombat()
    {
        if (!combatHooked) return;
        EnemyBase.StatusApplied -= Status;
        EnemyBase.Removed -= Removed;
        Chapter1Combat.ThermalHit -= Thermal;
        Chapter1Combat.ConductionResolved -= Conducted;
        combatHooked = false;
    }
    static void Log(string message, string stack, LogType type)
    {
        if (report == null || (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)) return;
        if (stack.Contains("Unity.AI.Tracing") && stack.Contains("Unity.Relay.Editor"))
            report.editorDiagnostics.Add(message + "\n" + stack);
        else
        {
            report.errorCount++;
            if (report.errors.Count < 120) report.errors.Add(message + "\n" + stack);
        }
        Save();
    }
    static void Tick()
    {
        if (report == null || !SessionState.GetBool(Key, false)) return;
        try
        {
            if (exiting || report.stage == "exit")
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode) Exit();
                return;
            }
            var wall = DateTime.UtcNow - DateTime.Parse(report.started, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            if (wall.TotalSeconds > 600) { Finish("Global 600s wall-clock bound exceeded"); return; }
            if (!Application.isPlaying || frame == Time.frameCount) return;
            frame = Time.frameCount;
            if (Time.timeSinceLevelLoad < .6f) return;
            if (table == null)
            {
                table = Object.FindFirstObjectByType<TabletopLevel>();
                ui = Object.FindFirstObjectByType<Level4DemoUI>();
                if (table == null || ui == null || ui.WaveButton == null || StatusManager.Current == null) return;
                current = report.policies[report.policyIndex];
                if (LevelContext.Current == null || LevelContext.Current.definition.id != "level4.strategy.level")
                    throw new InvalidOperationException("The scene does not use the isolated strategy definition.");
                prepare = table.GetComponentsInChildren<TabletopMechanism>().Single(x => x.id == 2);
                finish = table.GetComponentsInChildren<TabletopMechanism>().Single(x => x.id == 0);
                feedback = table.GetComponent<Level4ComboFeedback>();
                if (feedback == null) throw new InvalidOperationException("Real combo feedback observer missing");
                view = table.GetComponent<Level4RecordingView>();
                if (view == null) throw new InvalidOperationException("Recording view missing");
                view.resolution = new Vector2Int(1280, 720);
                var camera = view.EnsureCamera(); var head = Camera.main;
                if (head == null) { var go = new GameObject("Temporary strategy verification head"); go.tag = "MainCamera"; head = go.AddComponent<Camera>(); }
                head.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                Time.captureDeltaTime = .05f; Time.timeScale = 1; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
                policyBegan = Time.time; nextDecision = nextTrace = 0; prepared = -1; nextEnemyId = 0;
                live.Clear(); captures.Clear();
                current.started = DateTime.UtcNow.ToString("O"); current.startMoney = LevelStatus.Money;
                current.startLives = LevelStatus.Lives; current.definitionId = LevelContext.Current.definition.id;
                current.errorCountAtStart = report.errorCount;
                report.stage = "playing"; HookCombat();
                Trace("policyBegin", null, "Actual UI, native mechanism events, same conditional upgrade schedule");
                if (current.active) Capture("active-01-board");
                Save();
            }
            ProcessCaptures();
            ObserveEnemies();
            UpdateCounters();
            var manager = StatusManager.Current;
            if (manager.Phase == LevelPhase.Won || manager.Phase == LevelPhase.Lost)
            { EndPolicy(manager.Phase.ToString()); return; }
            if (Time.time - policyBegan > 350) { EndPolicy("Timeout"); return; }
            if (manager.Phase == LevelPhase.Preparing)
            {
                if (prepared != LevelStatus.Round)
                {
                    prepared = LevelStatus.Round;
                    if (!current.active) { Select(prepare, current.fixedFire); Select(finish, current.fixedRabbit); }
                    else if (prepared == 0) { Select(prepare, false); Select(finish, false); }
                    if (prepared == 2 && !report.noUpgrades) Upgrade("slot.middle");
                    Save();
                }
                // The real phase/animation rules remain in force; no combat-time occupied-bridge gate is added.
                if (manager.CanStartRound && !prepare.IsMoving && !finish.IsMoving)
                {
                    ui.WaveButton.onClick.Invoke(); current.startedWaves++;
                    Trace("waveBegin", null, "round=" + LevelStatus.Round);
                    Save();
                }
            }
            else if (manager.Phase == LevelPhase.Combat && Time.time >= nextDecision)
            {
                nextDecision = Time.time + .15f;
                if (current.active)
                {
                    var m1 = Leader("route.spawn", "route.prepare.rotor");
                    if (m1 != null) Select(prepare, PreferFire(m1));
                    var m2 = Leader("route.reaction.ice", "route.finish.rotor");
                    if (m2 != null) Select(finish, PreferRabbit(m2));
                }
                else { Select(prepare, current.fixedFire); Select(finish, current.fixedRabbit); }
            }
            if (Time.time >= nextTrace)
            {
                nextTrace = Time.time + 5;
                Trace("tick", null, "phase=" + manager.Phase + " alive=" + LevelStatus.EnemyBaseList.Count + " lives=" + LevelStatus.Lives + " gold=" + LevelStatus.Money);
                Save();
            }
        }
        catch (Exception e) { Finish(e.ToString()); }
    }
    static EnemyBase Leader(string approach, string bridge)
    {
        return LevelStatus.EnemyBaseList.Where(Chapter1Combat.CanHit)
            .Select(enemy => new { enemy, path = enemy.GetComponent<EnemyPathFollower>() })
            .Where(x => x.path != null && (Road(x.enemy) == approach || Road(x.enemy) == bridge))
            .OrderBy(x => Road(x.enemy) == bridge ? 0 : 1)
            .ThenBy(x => table.Graph.Length(x.path.RoadIndex) - x.path.Distance)
            .ThenBy(x => Get(x.enemy).sample.id).Select(x => x.enemy).FirstOrDefault();
    }
    static bool PreferFire(EnemyBase enemy)
    {
        if (enemy.isBoss || enemy.element == CombatElement.Wind) return false;
        if (enemy.element == CombatElement.Ice || enemy.element == CombatElement.Water) return true;
        return LevelStatus.EnemyBaseList.Count(other => other != enemy && Chapter1Combat.CanHit(other) &&
            other.FloorId == enemy.FloorId && Vector3.Distance(other.transform.position,enemy.transform.position) / TabletopLevel.UnitScale <= 2.2f) >= 2;
    }
    static bool PreferRabbit(EnemyBase enemy)
    {
        // This observer chooses a route; the rabbit itself retains its original half-health target preference.
        if (enemy.isBoss || enemy.element == CombatElement.Ice || enemy.element == CombatElement.Wind) return false;
        int neighbors = LevelStatus.EnemyBaseList.Count(other => other != enemy && Chapter1Combat.CanHit(other) &&
            other.FloorId == enemy.FloorId && Vector3.Distance(other.transform.position,enemy.transform.position) / TabletopLevel.UnitScale <= 2.2f);
        return neighbors >= 2;
    }
    static void Select(TabletopMechanism mechanism, bool desired)
    {
        if (mechanism.RequestedAlternate == desired) return;
        int before = mechanism.SuccessfulOperations;
        GameEvents.Instance.SwitchPath(mechanism.id);
        bool accepted = mechanism.SuccessfulOperations == before + 1;
        current.operations.Add(new Operation { time = Time.time - policyBegan, wave = LevelStatus.Round,
            mechanism = mechanism.id, alternate = desired, combat = StatusManager.Current.Phase == LevelPhase.Combat, accepted = accepted });
        if (!accepted) current.rejectedOperations++;
        else if (mechanism.id == 2)
        {
            current.m1Operations++;
            if (StatusManager.Current.Phase == LevelPhase.Combat && LevelStatus.Round == 5) current.wave5M1Operations++;
        }
        else
        {
            current.m2Operations++;
            if (StatusManager.Current.Phase == LevelPhase.Combat && LevelStatus.Round == 6) current.wave6M2Operations++;
        }
        Trace("switch", null, "mechanism=" + mechanism.id + " alternate=" + desired + " accepted=" + accepted);
    }
    static void Upgrade(string slotId)
    {
        var slot = table.GetComponentsInChildren<TowerSlotBinding>().Single(x => x.slotId == slotId);
        int cost = slot.UpgradeCost;
        var operation = new UpgradeRecord { afterWave = LevelStatus.Round, slot = slotId, cost = cost, moneyBefore = LevelStatus.Money };
        current.upgrades.Add(operation);
        if (slot.Level != 1 || LevelStatus.Money < cost) { operation.reason = "No equal-schedule upgrade: level or earned money insufficient"; return; }
        ui.SelectTower(slot); Canvas.ForceUpdateCanvases();
        ui.UpgradeButton.onClick.Invoke();
        operation.success = slot.Level == 2 && LevelStatus.Money == operation.moneyBefore - cost;
        operation.reason = operation.success ? "Original upgrade button succeeded" : "Original upgrade button failed";
        if (!operation.success) throw new InvalidOperationException("Upgrade UI failed for " + slotId);
        current.upgradeSpend += cost; ui.SelectTower(null);
        Trace("upgrade", null, slotId + " cost=" + cost);
    }
    static Track Get(EnemyBase enemy)
    {
        if (live.TryGetValue(enemy, out var track) && track.sample.spawnVersion == enemy.SpawnVersion) return track;
        track = new Track { enemy = enemy, sample = new EnemySample { id = ++nextEnemyId, spawnVersion = enemy.SpawnVersion,
            wave = LevelStatus.Round, element = enemy.element.ToString(), body = enemy.gameObject.name, boss = enemy.isBoss, startHealth = enemy.startHealth,
            spawnedAt = Time.time - policyBegan, lastWaterAt = -1, firstIceAt = -1, firstElectricAt = -1,
            waterToFirstIce=-1, waterToFirstElectric=-1, firstFrozenAt = -1, killedAt = -1, escapedAt = -1, endHealth = -1, lastHealth = enemy.CurrentHealth } };
        live[enemy] = track; current.enemies.Add(track.sample); RememberRoad(track); return track;
    }
    static string Road(EnemyBase enemy)
    {
        var path = enemy != null ? enemy.GetComponent<EnemyPathFollower>() : null;
        return path != null && table != null && path.RoadIndex >= 0 && path.RoadIndex < table.Graph.roads.Length
            ? table.Graph.roads[path.RoadIndex].name : "none";
    }
    static void RememberRoad(Track track)
    {
        string road = Road(track.enemy); var s = track.sample;
        if (s.roads.Count == 0 || s.roads[s.roads.Count - 1] != road) s.roads.Add(road);
        if (road.StartsWith("route.prepare.water"))
        {
            if (s.prepareRoute == "Fire") Violation(s, "Visited both preprocessing branches");
            s.prepareRoute = "Water";
            if (s.fireApplications > 0) Violation(s, "Chicken applied Fire to Water preprocessing choice");
        }
        if (road.StartsWith("route.prepare.fire"))
        {
            if (s.prepareRoute == "Water") Violation(s, "Visited both preprocessing branches");
            s.prepareRoute = "Fire";
        }
        if (road.StartsWith("route.finish.water")) s.finishRoute = "Croc";
        if (road.StartsWith("route.finish.electric")) s.finishRoute = "Rabbit";
    }
    static void Violation(EnemySample sample, string reason)
    {
        string message = "enemy=" + sample.id + " wave=" + sample.wave + " " + reason;
        if (!current.crossLaneViolations.Contains(message)) current.crossLaneViolations.Add(message);
    }
    static void ObserveEnemies()
    {
        foreach (var enemy in LevelStatus.EnemyBaseList.ToArray())
        {
            if (!Chapter1Combat.CanHit(enemy)) continue;
            var track = Get(enemy); RememberRoad(track);
            track.sample.lastHealth = enemy.CurrentHealth;
            track.sample.lastSeenAt = Time.time - policyBegan;
            bool frozen = enemy.IsFrozen;
            if (frozen && !track.wasFrozen)
            {
                current.frozenCount++; track.sample.freezeCount++;
                if (track.sample.firstFrozenAt < 0) track.sample.firstFrozenAt = Time.time - policyBegan;
                Queue("active-02-freeze", enemy.transform.position);
            }
            track.wasFrozen = frozen;
        }
        current.maxAlive = Mathf.Max(current.maxAlive, LevelStatus.EnemyBaseList.Count);
    }
    static void Status(EnemyBase enemy, CombatElement element)
    {
        if (current == null || table == null || enemy == null) return;
        var track = Get(enemy); RememberRoad(track); var s = track.sample;
        float time = Time.time - policyBegan; string road = Road(enemy);
        if (element == CombatElement.Water)
        {
            s.lastWaterAt = time; s.waterApplications++;
            if (road.StartsWith("route.prepare.fire")) Violation(s, "Water hit Fire preprocessing road");
            // The named return corridor intentionally brings Electric targets back to Croc.
            // Its dock is not part of that cooperation and remains guarded.
            if (road.StartsWith("route.finish.electric") && road != "route.finish.electric")
                Violation(s, "Croc Water hit non-cooperative Electric dock");
        }
        else if (element == CombatElement.Fire)
        {
            s.fireApplications++;
            if (s.prepareRoute == "Water") Violation(s, "Chicken applied Fire to Water preprocessing choice");
        }
        else if (element == CombatElement.Ice)
        {
            if (s.firstIceAt < 0)
            {
                s.firstIceAt = time; s.wetAtFirstIce = enemy.HasElement(CombatElement.Water, Time.time);
                s.waterToFirstIce = s.lastWaterAt >= 0 ? time - s.lastWaterAt : -1;
                current.handoffs.Add(new Handoff { enemy = s.id, wave = s.wave, reaction = "Ice", secondsSinceLastWater = s.waterToFirstIce, wetPresent = s.wetAtFirstIce, road = road });
            }
            if (road == "route.reaction.ice")
            {
                s.iceRoadPulses++;
                track.iceStreak = Time.time - track.lastIceHit <= .23f ? track.iceStreak + 1 : 1;
                track.lastIceHit = Time.time; s.maxIceRoadStreak = Mathf.Max(s.maxIceRoadStreak, track.iceStreak);
            }
        }
        else if (element == CombatElement.Electric)
        {
            if (s.firstElectricAt < 0)
            {
                s.firstElectricAt = time; s.wetAtFirstElectric = enemy.HasElement(CombatElement.Water, Time.time);
                s.waterToFirstElectric = s.lastWaterAt >= 0 ? time - s.lastWaterAt : -1;
                current.handoffs.Add(new Handoff { enemy = s.id, wave = s.wave, reaction = "Electric", secondsSinceLastWater = s.waterToFirstElectric, wetPresent = s.wetAtFirstElectric, road = road });
            }
            if (road.StartsWith("route.finish.water")) Violation(s, "Rabbit Electric hit Croc output road");
        }
        Trace("status", s, element + " hpBeforeHit=" + enemy.CurrentHealth.ToString("F2", CultureInfo.InvariantCulture) + " wet=" + enemy.HasElement(CombatElement.Water, Time.time));
    }
    static void Removed(EnemyBase enemy, bool escaped)
    {
        if (current == null || table == null || enemy == null) return;
        var track = Get(enemy); RememberRoad(track); var s = track.sample;
        if (!string.IsNullOrEmpty(s.terminal))
        {
            current.duplicateRemovalEvents++;
            Trace("duplicateRemoval", s, "escaped=" + escaped);
            return;
        }
        float time = Time.time - policyBegan;
        s.terminal = escaped ? "escaped" : "killed";
        s.endHealth = enemy.CurrentHealth; s.leakDamage = escaped ? enemy.deathCount : 0;
        s.lastHealth = enemy.CurrentHealth; s.lastSeenAt = time;
        if (escaped)
        {
            s.escapedAt = time; current.escapes++; current.nominalLeakDamage += enemy.deathCount;
        }
        else { s.killedAt = time; current.kills++; }
        Trace("removed", s, "terminal=" + s.terminal + " endHealth=" + s.endHealth.ToString("F2", CultureInfo.InvariantCulture) + " leakDamage=" + (escaped ? enemy.deathCount : 0));
    }
    static void Thermal(EnemyBase enemy, float actualDamage)
    {
        if (current == null || enemy == null || actualDamage <= 0) return;
        var s = Get(enemy).sample; current.thermalHits++; s.thermalHits++; s.thermalDamage += actualDamage;
        if (enemy.element == CombatElement.Ice) current.thermalHitsOnIce++;
        Queue("active-03-thermal", enemy.transform.position);
        Trace("thermal", s, "actualDamage=" + actualDamage.ToString("F2", CultureInfo.InvariantCulture));
    }
    static void Conducted(EnemyBase enemy, int targets, CombatElement attackElement)
    {
        if (current == null || enemy == null || targets <= 0) return;
        var s = Get(enemy).sample; current.conductionBatches++; s.conductionBatches++;
        if (attackElement == CombatElement.Water) current.waterConductionBatches++;
        if (targets >= 3 && attackElement == CombatElement.Water) current.waterThreeTargetBatches++;
        if (targets >= 3) { current.threeTargetBatches++; s.threeTargetBatches++; Queue("active-05-conduction-three", enemy.transform.position); }
        Queue("active-04-conduction", enemy.transform.position);
        var source = Chapter1Combat.SurfaceLocalPosition(enemy);
        var neighbors = LevelStatus.EnemyBaseList.Where(other => other != enemy && Chapter1Combat.CanHit(other) && other.FloorId == enemy.FloorId)
            .Select(other => {
                Vector3 delta = Chapter1Combat.SurfaceLocalPosition(other) - source;
                float horizontal = new Vector2(delta.x, delta.z).magnitude;
                bool height = Mathf.Abs(delta.y) <= Chapter1Combat.LayerHeightTolerance;
                return new ConductionNeighbor { enemy = Get(other).sample.id, element = other.element.ToString(), road = Road(other),
                    delta = delta, horizontalDistance = horizontal, heightDifference = Mathf.Abs(delta.y), sameFloor = true,
                    heightEligible = height, withinRadius1 = horizontal <= 1f, eligible = height && horizontal <= 1f };
            }).OrderBy(other => other.horizontalDistance).Take(5).ToList();
        Trace("conduction", s, "trigger=" + attackElement + " actualReceivers=" + targets + " wet=" + enemy.HasElement(CombatElement.Water, Time.time) + " nearestLiveAfterResolution=true",
            source, enemy.FloorId, neighbors);
    }
    static void UpdateCounters()
    {
        current.freezeBursts = feedback.FreezeBursts; current.thermalBursts = feedback.ThermalBursts;
        current.conductionBursts = feedback.ConductionBursts; current.threeTargetBursts = feedback.ThreeTargetBursts;
    }
    static void Queue(string name, Vector3 point)
    {
        if (!current.active || current.screenshots.Contains(name) || captures.Any(x => x.name == name)) return;
        captures.Add(new Shot { name = name, point = point, frame = Time.frameCount + 2 });
    }
    static void ProcessCaptures()
    {
        for (int i = captures.Count - 1; i >= 0; i--)
        {
            if (Time.frameCount < captures[i].frame) continue;
            var shot = captures[i]; var target = new GameObject("Temporary real reaction framing"); target.transform.position = shot.point;
            view.SetFocus(target.transform); Capture(shot.name); view.ClearFocus(); Object.DestroyImmediate(target); captures.RemoveAt(i);
        }
    }
    static void Capture(string name)
    {
        if (view == null) return;
        Canvas.ForceUpdateCanvases(); var camera = view.EnsureCamera(); camera.Render();
        var rt = view.Output; var old = RenderTexture.active; RenderTexture.active = rt;
        var image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        try { image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); image.Apply(); File.WriteAllBytes(PathOf(name + ".png"), image.EncodeToPNG()); }
        finally { RenderTexture.active = old; Object.DestroyImmediate(image); }
        if (!current.screenshots.Contains(name)) current.screenshots.Add(name);
    }
    static void EndPolicy(string outcome)
    {
        UpdateCounters(); current.outcome = outcome; current.finished = DateTime.UtcNow.ToString("O");
        current.gameSeconds = Time.time - policyBegan; current.endLives = LevelStatus.Lives;
        current.endMoney = LevelStatus.Money; current.reachedWave = LevelStatus.Round;
        current.completedWaves = outcome == "Won" || StatusManager.Current.Phase == LevelPhase.Preparing
            ? LevelStatus.Round : Mathf.Max(0, LevelStatus.Round - 1);
        current.outcomes = current.enemies.Where(x => x.terminal == "killed" || x.terminal == "escaped")
            .GroupBy(x => new { x.wave, x.element, x.body, x.boss })
            .Select(group => new OutcomeCount { wave = group.Key.wave, element = group.Key.element, body = group.Key.body,
                boss = group.Key.boss, kills = group.Count(x => x.terminal == "killed"), escapes = group.Count(x => x.terminal == "escaped") })
            .OrderBy(x => x.wave).ThenBy(x => x.element).ToList();
        current.gameErrors = report.errorCount - current.errorCountAtStart;
        if (current.active) Capture("active-06-settlement");
        Trace("policyEnd", null, outcome + " lives=" + current.endLives + " spend=" + current.upgradeSpend);
        UnhookCombat(); Save();
        if (report.policyIndex + 1 >= report.policies.Count) { Finish(null); return; }
        report.policyIndex++; report.stage = "loading"; Save();
        table = null; ui = null; view = null; feedback = null; prepare = finish = null; current = null;
        live.Clear(); captures.Clear(); Time.timeScale = 1;
        SceneManager.LoadScene("Level_4", LoadSceneMode.Single);
    }
    static void Trace(string kind, EnemySample sample, string detail, Vector3? sourceSurface = null, int sourceFloor = -1, List<ConductionNeighbor> nearestNeighbors = null)
    {
        if (current == null) return;
        File.AppendAllText(PathOf("trace.jsonl"), JsonUtility.ToJson(new TraceRow { kind = kind, policy = current.name,
            time = Time.time - policyBegan, wave = LevelStatus.Round, enemy = sample != null ? sample.id : 0,
            element = sample != null ? sample.element : "", road = sample != null && sample.roads.Count > 0 ? sample.roads[sample.roads.Count - 1] : "", detail = detail,
            sourceSurface = sourceSurface ?? Vector3.zero, sourceFloor = sourceFloor, nearestNeighbors = nearestNeighbors }) + "\n");
    }
    static void Finish(string failure)
    {
        if (exiting) return; exiting = true;
        report.failure = failure; report.stage = "exit"; Save(); UnhookCombat();
        Time.captureDeltaTime = report.captureDelta; Time.timeScale = report.timeScale;
        QualitySettings.vSyncCount = report.vsync; Application.targetFrameRate = report.targetFps;
        EditorApplication.ExitPlaymode();
    }
    static void Exit()
    {
        var active = report.policies[0];
        report.passed = string.IsNullOrEmpty(report.failure) && report.errorCount == 0 && active.outcome == "Won" &&
            active.completedWaves == 6 && active.freezeBursts > 0 && active.thermalHits > 0 && active.conductionBursts > 0 &&
            report.policies.All(x => !string.IsNullOrEmpty(x.outcome) && x.crossLaneViolations.Count == 0);
        report.showcaseComplete = report.passed && active.thermalHitsOnIce > 0 && active.threeTargetBatches > 0 &&
            active.wave5M1Operations >= 2 && active.wave6M2Operations >= 1 &&
            active.enemies.Any(x => x.element == "Wind" && x.freezeCount > 0 && x.maxIceRoadStreak >= 6);
        report.equalUpgradeSpend = report.policies.Select(x => x.upgradeSpend).Distinct().Count() == 1;
        report.finished = DateTime.UtcNow.ToString("O"); report.stage = "finished"; Save();
        SessionState.SetBool(Key, false); Application.logMessageReceived -= Log; EditorApplication.update -= Tick;
        Debug.Log("LEVEL4_STRATEGY_PLAY_" + (report.passed ? "PASS" : "FAIL") + " showcaseComplete=" + report.showcaseComplete + " " + PathOf("play-report.json"));
        EditorApplication.Exit(report.passed ? 0 : 1);
    }
    static void Save() { File.WriteAllText(PathOf("play-report.json"), JsonUtility.ToJson(report, true)); }

    [Serializable] sealed class Report
    {
        public string started, finished, stage, failure;
        public string scope = "Actual Unity Editor Play, fixed0.05s capture timestep; NOT headset tracking/usability, audio listening, device performance or human strategy acceptance.";
        public string policyRules = "Same scene/config/start gold and wave schedule. Upgrade Croc to2 after wave2 only if earned100 gold; no other upgrades. Starting80 plus two clear rewards30 makes this100 budget reachable for every policy that clears both waves. No enemy HP edits, fabricated damage, forced victories or setup regeneration.";
        public string metricLimits = "Terminal/killedAt/escapedAt/endHealth come only from EnemyBase.Removed before pool return; lastHealth is merely a transient observation and never establishes death or escape. Nominal leak damage is not clamped to remaining base lives; endLives is the actual clamped value. Conduction neighborhood is the nearest5 remaining live same-floor enemies after damage resolution; killed receivers are therefore absent from this neighborhood, while actualReceivers still counts them. Water applications on exactly route.finish.electric are intentional late Croc cooperation; its dock retains the cross-lane guard. Ice-road pulse count uses actual Ice StatusApplied events on named reaction road; current sole Ice source is Penguins. Handoff time is last actual Water application to first actual Ice/Electric application, not geometric estimate. Three-target count uses completed positive receiver batches.";
        public bool compare, noUpgrades, passed, showcaseComplete, equalUpgradeSpend;
        public int policyIndex, errorCount, vsync, targetFps;
        public float captureDelta, timeScale;
        public List<Policy> policies = new List<Policy>();
        public List<string> errors = new List<string>(), editorDiagnostics = new List<string>();
    }
    [Serializable] sealed class Policy
    {
        public string name, started, finished, definitionId, outcome;
        public bool active, fixedFire, fixedRabbit;
        public int startMoney, startLives, endMoney, endLives, upgradeSpend, startedWaves, completedWaves, reachedWave, maxAlive,
            m1Operations, m2Operations, wave5M1Operations, wave6M2Operations, rejectedOperations,
            frozenCount, freezeBursts, thermalHits, thermalHitsOnIce, thermalBursts, conductionBatches, conductionBursts,
            threeTargetBatches, threeTargetBursts, waterConductionBatches, waterThreeTargetBatches,
            kills, escapes, nominalLeakDamage, duplicateRemovalEvents, errorCountAtStart, gameErrors;
        public float gameSeconds;
        public List<EnemySample> enemies = new List<EnemySample>();
        public List<OutcomeCount> outcomes = new List<OutcomeCount>();
        public List<Operation> operations = new List<Operation>();
        public List<UpgradeRecord> upgrades = new List<UpgradeRecord>();
        public List<Handoff> handoffs = new List<Handoff>();
        public List<string> screenshots = new List<string>(), crossLaneViolations = new List<string>();
    }
    [Serializable] sealed class EnemySample
    {
        public int id, spawnVersion, wave, waterApplications, fireApplications, iceRoadPulses, maxIceRoadStreak,
            freezeCount, thermalHits, conductionBatches, threeTargetBatches, leakDamage;
        public string element, body, prepareRoute, finishRoute, terminal;
        public bool boss, wetAtFirstIce, wetAtFirstElectric;
        public float startHealth, lastHealth, spawnedAt, lastSeenAt, lastWaterAt, firstIceAt, firstElectricAt,
            waterToFirstIce, waterToFirstElectric, firstFrozenAt, thermalDamage, killedAt, escapedAt, endHealth;
        public List<string> roads = new List<string>();
    }
    [Serializable] sealed class OutcomeCount { public int wave, kills, escapes; public string element, body; public bool boss; }
    [Serializable] sealed class Operation { public int wave, mechanism; public float time; public bool alternate, combat, accepted; }
    [Serializable] sealed class UpgradeRecord { public int afterWave, cost, moneyBefore; public string slot, reason; public bool success; }
    [Serializable] sealed class Handoff { public int enemy, wave; public string reaction, road; public float secondsSinceLastWater; public bool wetPresent; }
    [Serializable] sealed class ConductionNeighbor {
        public int enemy; public string element, road; public Vector3 delta;
        public float horizontalDistance, heightDifference; public bool sameFloor, heightEligible, withinRadius1, eligible;
    }
    [Serializable] sealed class TraceRow {
        public string kind, policy, element, road, detail; public int wave, enemy, sourceFloor; public float time;
        public Vector3 sourceSurface; public List<ConductionNeighbor> nearestNeighbors;
    }
}
