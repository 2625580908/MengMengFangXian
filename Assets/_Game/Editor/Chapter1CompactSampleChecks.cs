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

// Explicit batch entry, graphics required, omit -quit. Never builds/saves scenes or changes combat data.
[InitializeOnLoad]
public static class Chapter1CompactSampleChecks
{
    const string Active = "CompactSampleChecks.Active", PathKey = Active + ".Path", Progress = "CuteDefense.Chapter1.Completed";
    const string Scene = "Assets/_Game/Scenes/Chapter1_1.unity", Source = "Assets/_Game/Scenes/Level_4.unity";
    static Report report;
    static Chapter1UI ui;
    static CompactSampleLesson lesson;
    static StatusManager manager, previousManager;
    static RoundSpawner spawner;
    static Chapter1CompactSampleCapture capture;
    static readonly Dictionary<string, Seen> seen = new Dictionary<string, Seen>();
    static int frame = -1, prepared = -1;
    static double touched;
    static float combatAt, windowAt = -1;
    static bool finishing, enteringReload, earlyProbe, occupiedProbe, tailProbe, movementProbe, cooldownProbe, flipped;
    static TabletopMechanism M => lesson.mechanism;
    static TabletopRouteGraph G => lesson.graph;
    static Episode E => report.episodes[report.episodes.Count - 1];
    static double Now => EditorApplication.timeSinceStartup;
    static void Require(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); }
    static Chapter1CompactSampleChecks()
    {
        if (!SessionState.GetBool(Active, false)) return;
        try { Load(); enteringReload = report.stage == "enter"; finishing = report.stage == "exit"; Hook(); }
        catch { }
        EditorApplication.delayCall += Resume;
    }
    static void Hook()
    {
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged -= State; EditorApplication.playModeStateChanged += State;
        Application.logMessageReceived -= Error; Application.logMessageReceived += Error;
    }
    static void Load() { report = JsonUtility.FromJson<Report>(File.ReadAllText(SessionState.GetString(PathKey, ""))); touched = Now; }
    public static void Run()
    {
        Require(Application.isBatchMode, "Explicit batch entry only; omit -quit/-nographics");
        Require(!SessionState.GetBool(Active, false) && !EditorApplication.isPlayingOrWillChangePlaymode, "Start in idle Edit Mode");
        for (int i = 0; i < SceneManager.sceneCount; i++) Require(!SceneManager.GetSceneAt(i).isDirty, "Unsaved scene; checker will not save it");
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/chapter1-playable-sample-20261027/verification/run-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")));
        Directory.CreateDirectory(folder);
        report = new Report { output = folder, startedUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion,
            progressHad = PlayerPrefs.HasKey(Progress), progressRaw = PlayerPrefs.GetInt(Progress, 0), timeScale = Time.timeScale,
            captureDelta = Time.captureDeltaTime, vsync = QualitySettings.vSyncCount, targetFps = Application.targetFrameRate };
        SessionState.SetString(PathKey, Path.Combine(folder, "report.json")); SessionState.SetBool(Active + ".had", report.progressHad);
        SessionState.SetInt(Active + ".raw", report.progressRaw); SessionState.SetBool(Active, true); Hook(); touched = Now; Save();
        try
        {
            Edit(); report.stage = "enter"; Save(); EditorApplication.EnterPlaymode();
        }
        catch (Exception e) { Finish(e.ToString()); }
    }
    static void Edit()
    {
        Require(File.Exists(Source) && File.Exists(Scene), "Build only the compact sample before this check");
        report.sourceHash = Hash(Source); report.sceneHash = Hash(Scene);
        EditorSceneManager.OpenScene(Source, OpenSceneMode.Single);
        var original = Object.FindObjectsByType<TabletopMechanism>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Single(x => x.rotate && Ancestors(x.transform).Any(t => t.name == "Three original mechanisms"));
        report.sourceParts = Parts(original);
        report.gearMeshes = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(x => x.name == "PivotGearRing").Select(x => Id(x.sharedMesh)).Distinct().ToArray();
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var table = Object.FindAnyObjectByType<TabletopLevel>(); Require(table != null, "Sample TabletopLevel missing");
        var graph = table.Graph; var sample = table.GetComponent<CompactSampleLesson>();
        Require(sample != null && graph.chapterOneRules && graph.compactChoiceSample, "Missing explicit sample opt-in/lesson");
        var mechanism = table.GetComponentsInChildren<TabletopMechanism>(true).Single(x => x.chapterOneKind == ChapterOneMechanismKind.M1);
        report.sampleParts = Parts(mechanism);
        foreach (var part in report.sourceParts)
        {
            // Fixed shaft is allowed to be shortened; source renderer geometry/materials on the moving bridge remain original.
            if (part.mesh.Contains("835408233962952350"))
            {
                var found = report.sampleParts.SingleOrDefault(x => x.mesh == part.mesh);
                Require(found != null, "Original bridge sharedMesh reference missing");
                Require(Vector3.Distance(found.meshSize, new Vector3(.62f, .3026f, 2.1236916f)) < .002f, "Original bridge mesh dimensions changed");
                Require(Vector3.Distance(found.scale, part.scale) < .0001f, "Original bridge transverse/Y/length scale changed");
                Require(found.materials.SequenceEqual(part.materials), "Original bridge materials changed");
                report.originalBridge = true;
            }
        }
        Require(report.originalBridge, "Could not locate authoritative original bridge mesh localID");
        foreach (var part in report.sourceParts)
        {
            var matches = report.sampleParts.Where(x => x.mesh == part.mesh).ToArray();
            Require(matches.Length >= report.sourceParts.Count(x => x.mesh == part.mesh), "Original moving part reference/count missing: " + part.name);
            Require(matches.Any(x => Vector3.Distance(x.scale, part.scale) < .0001f && Mathf.Abs(x.position.y-part.position.y) < .002f && x.materials.SequenceEqual(part.materials)),
                "Original moving part scale/Y/material changed: " + part.name);
        }
        Require(report.sourceParts.Count >= 6, "Authoritative source did not contain all six moving parts");
        Require(!mechanism.GetComponentsInChildren<Transform>(true).Any(x => x.name == "PivotGearRing" || x.name == "Narrow pivot axle"), "Fixed gear/axle incorrectly moves with bridge");
        Require(Vector3.Distance(table.transform.localScale, Vector3.one * .064f) < .0001f, "Board scale differs from approved .064 m/LU");
        Require(mechanism.transform.localScale == Vector3.one && mechanism.initialAlternate && mechanism.id == 2, "M1 root scale/initialB/id differs");
        Require(Mathf.Abs(Mathf.Abs(mechanism.endpointTurnDegrees) - 90) < .01f, "M1 is not an end-pivot quarter turn");
        var fixedGear = table.GetComponentsInChildren<MeshFilter>(true).Single(x => x.name == "PivotGearRing");
        Require(report.gearMeshes.Contains(Id(fixedGear.sharedMesh)) && Vector3.Distance(fixedGear.transform.lossyScale / table.transform.lossyScale.x, Vector3.one*.62f) < .001f, "Fixed original gear mesh/assembly .62 scale changed");
        Require(Mathf.Abs(mechanism.transform.InverseTransformPoint(fixedGear.transform.position).y + .075f) < .002f, "Fixed gear original relative Y changed");
        var shaft = table.GetComponentsInChildren<MeshFilter>(true).Single(x => x.name == "Narrow pivot axle");
        Require(Vector3.Distance(shaft.sharedMesh.bounds.size, new Vector3(.1488f,2.18f,.1488f)) < .002f, "Shaft differs from exact allowed axial-shortening whitelist");
        Require(graph.roads.Length == 10 && graph.roads.All(x => x.bypass < 0 && !x.portal), "Expected authored two-route graph, no bypass/portal third route");
        int[] pathA = { 0, 1, 3, 5, 7, 9 }, pathB = { 0, 2, 4, 6, 8, 9 };
        foreach (var path in new[] { pathA, pathB })
            for (int i = 0; i + 1 < path.Length; i++) Require(graph.roads[path[i]].next.Contains(path[i + 1]), "Directed path disconnected");
        Require(graph.roads[9].next.Length == 0 && graph.roads.Take(9).All(x => x.next.Length > 0), "Target is not the only sink");
        Vector3 pivot = table.transform.InverseTransformPoint(mechanism.transform.position);
        Vector3 aEnd = table.transform.InverseTransformPoint(graph.roads[3].points.Last().World) - pivot;
        Vector3 bEnd = table.transform.InverseTransformPoint(graph.roads[4].points.Last().World) - pivot;
        Require(Mathf.Abs(aEnd.x)<.001f && aEnd.z>2.7f && Mathf.Abs(bEnd.z)<.001f && bEnd.x>2.7f, "A/B are not genuinely north/east orthogonal ports");
        Quaternion rotation = mechanism.transform.localRotation;
        try
        {
            foreach (var path in new[] { pathA, pathB })
            {
                mechanism.transform.localRotation = rotation * Quaternion.AngleAxis(path == pathB ? mechanism.endpointTurnDegrees : 0, Vector3.up);
                foreach (int road in path)
                {
                    var points = graph.roads[road].points.Select(x => table.transform.InverseTransformPoint(x.World)).ToArray();
                    for (int i = 1; i < points.Length; i++)
                    {
                        Vector3 d = points[i] - points[i - 1];
                        Require(Mathf.Abs(d.x) < .001f || Mathf.Abs(d.z) < .001f, "World-diagonal navigation road " + road);
                        if (i < points.Length - 1)
                        {
                            Vector3 next = points[i + 1] - points[i];
                            if (Mathf.Abs(Vector3.Cross(new Vector3(d.x,0,d.z), new Vector3(next.x,0,next.z)).y) > .001f)
                                Require(Mathf.Abs(d.y) < .001f && Mathf.Abs(next.y) < .001f, "Slope meets a turning center without landing");
                        }
                    }
                }
                for (int i = 0; i + 1 < path.Length; i++)
                {
                    var a = graph.roads[path[i]].points.Last().World; var b = graph.roads[path[i+1]].points.First().World;
                    float seam = Vector3.Distance(a, b) / table.transform.lossyScale.x;
                    report.seams.Add((path == pathB ? "B" : "A") + ":" + path[i] + "->" + path[i+1] + "=" + seam.ToString("F5", CultureInfo.InvariantCulture));
                    Require(seam < .012f, "True 3D road interface gap " + seam + "LU");
                }
            }
        }
        finally { mechanism.transform.localRotation = rotation; }
        var foundation = table.transform.Find("Environment/Compact short court/Foundation").GetComponent<MeshFilter>();
        var handle = table.manipulation.handle; var grab = handle.GetComponent<BoxCollider>();
        var foundationCorners = BoundCorners(foundation.sharedMesh.bounds).Select(p => table.transform.InverseTransformPoint(foundation.transform.TransformPoint(p))).ToArray();
        var grabCorners = BoundCorners(new Bounds(grab.center,grab.size)).Select(p => table.transform.InverseTransformPoint(grab.transform.TransformPoint(p))).ToArray();
        var fBounds = new Bounds(foundationCorners[0],Vector3.zero); foreach(var p in foundationCorners) fBounds.Encapsulate(p);
        var gBounds = new Bounds(grabCorners[0],Vector3.zero); foreach(var p in grabCorners) gBounds.Encapsulate(p);
        Require(handle.surface == foundation.GetComponent<Renderer>() && Vector3.Distance(fBounds.center,gBounds.center)<.002f && Vector3.Distance(fBounds.size,gBounds.size)<.002f,
            "Grab input collider/surface differs from compact foundation real dimensions");
        report.grabLocalBounds = gBounds; report.foundationLocalBounds = fBounds;
        CheckOnlyFixedTowers(table,table.GetComponentsInChildren<TowerSlotBinding>(true));
        report.staticGraph = true; Trace("edit", "Raw mesh identity/scale, directed 3D graph and actual grab/foundation bounds checked; physical sweep/support requires Play observations");
    }
    static IEnumerable<Vector3> BoundCorners(Bounds b) { for(int i=0;i<8;i++) yield return b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)); }
    static IEnumerable<Transform> Ancestors(Transform t) { while (t != null) { yield return t; t = t.parent; } }
    static List<Part> Parts(TabletopMechanism m) => m.GetComponentsInChildren<MeshFilter>(true).Where(x => x.sharedMesh != null && (x.name == "Coral bridge" || x.name == "Brass flush edge" || x.name == "Deck joint" || x.name == "Luminous direction symbol")).Select(x => new Part {
        name = x.name, mesh = Id(x.sharedMesh), meshSize = x.sharedMesh.bounds.size, position = m.transform.InverseTransformPoint(x.transform.position),
        scale = new Vector3(x.transform.lossyScale.x/m.transform.lossyScale.x, x.transform.lossyScale.y/m.transform.lossyScale.y, x.transform.lossyScale.z/m.transform.lossyScale.z),
        materials = x.GetComponent<Renderer>() != null ? x.GetComponent<Renderer>().sharedMaterials.Select(Id).ToArray() : Array.Empty<string>()
    }).ToList();
    static string Id(Object o) => o != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out string guid, out long id) ? guid + ":" + id : "null";
    static string Hash(string p) { if (!File.Exists(p)) return "missing"; using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(p))).Replace("-", ""); }
    static void Resume()
    {
        if (!SessionState.GetBool(Active, false)) return;
        try { if (report == null) Load(); Hook(); if (report.stage == "exit") { finishing = true; if (!EditorApplication.isPlayingOrWillChangePlaymode) Exit(); }
            else if (enteringReload || report.stage == "enter") { if (EditorApplication.isPlaying) Entered(); }
            else Finish("Unexpected mid-run domain reload; live observations cannot be reconstructed"); }
        catch (Exception e) { Restore(); SessionState.SetBool(Active, false); Debug.LogException(e); EditorApplication.Exit(1); }
    }
    static void State(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && report != null && report.stage == "enter") Entered();
        if (state == PlayModeStateChange.ExitingPlayMode && !finishing) Finish("Unexpected Play exit", false);
        if (state == PlayModeStateChange.EnteredEditMode && finishing) Exit();
    }
    static void Entered() { Time.timeScale = 1; Time.captureDeltaTime = .02f; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; report.stage = "ready"; touched = Now; Save(); }
    static void Tick()
    {
        if (report == null || !SessionState.GetBool(Active, false)) return;
        if (EditorApplication.isPlaying) EditorApplication.QueuePlayerLoopUpdate();
        try
        {
            if (finishing) { if (!EditorApplication.isPlayingOrWillChangePlaymode || Now - touched > 30) Exit(); return; }
            Require((DateTime.UtcNow - DateTime.Parse(report.startedUtc, null, DateTimeStyles.RoundtripKind)).TotalSeconds < 1500, "Whole-run 1500s wall timeout");
            Require(report.errors.Count == 0, "Runtime error captured");
            if (!EditorApplication.isPlaying) { Require(Now - touched < 45, "Play transition timeout"); return; }
            if (frame == Time.frameCount) { Require(Now - touched < 30, "Actual Player loop stalled"); return; }
            frame = Time.frameCount; touched = Now;
            Require(SceneManager.GetActiveScene().name == "Chapter1_1", "Left sample scene");
            if (report.stage == "ready" || report.stage == "restart") { Ready(); return; }
            Observe();
            if (manager.Phase == LevelPhase.Won || manager.Phase == LevelPhase.Lost) { Terminal(); return; }
            if (manager.Phase == LevelPhase.Preparing) Prepare();
            else if (manager.Phase == LevelPhase.Combat) Combat();
        }
        catch (Exception e) { Finish(e.ToString()); }
    }
    static void Ready()
    {
        lesson = CompactSampleLesson.Current; manager = StatusManager.Current;
        ui = Object.FindObjectsByType<Chapter1UI>(FindObjectsSortMode.None).SingleOrDefault(x => !x.mainMenu && x.levelIndex == 1);
        if (lesson == null || manager == null || ui == null || LevelContext.Current == null || !LevelContext.Current.Ready || Time.timeSinceLevelLoad < .15f) return;
        if (report.stage == "restart" && ReferenceEquals(manager, previousManager)) return;
        Require(M.Alternate && !M.IsMoving && M.SuccessfulOperations == 0 && M.OccupiedUnits + M.ReservedUnits == 0, "Fresh/restarted M1 is not initial B/empty/zero operations");
        Require(LevelStatus.Round == 0 && LevelStatus.EnemyBaseList.Count == 0 && manager.Phase == LevelPhase.Preparing, "Fresh/restarted round/enemies/phase not reset");
        Require(LevelStatus.Lives == LevelContext.Current.Config.StartLives && LevelStatus.Money == LevelContext.Current.Config.StartMoney, "Fresh/restarted lives/money not reset");
        CheckOnlyFixedTowers(TabletopLevel.Instance,ui.towers);
        Require(ui.towers.Length == 2 && ui.operations.Length == 1 && ui.mechanismBindings[0] == M, "Expected fixed O/C and one bound M1 operation");
        foreach (var tower in ui.towers)
        {
            Require(tower.Level == 1 && (tower.Config.Special == Chapter1TowerSpecial.Octopus || tower.Config.Special == Chapter1TowerSpecial.Crocodile), "Unexpected fixed preset tower/level");
            int level = tower.Level, money = LevelStatus.Money;
            if (lesson.AllowTowerUpgrades)
            {
                int cost = tower.UpgradeCost;
                Require(tower.TryUpgrade() && tower.Level == level + 1 && LevelStatus.Money == money - cost, "Sample tower upgrade did not charge its configured cost");
                Require(tower.TryDowngrade() && tower.Level == level && LevelStatus.Money == money, "Sample tower refund did not restore the lesson baseline");
            }
            else
                Require(!tower.TryUpgrade() && !tower.TryDowngrade() && level == tower.Level && money == LevelStatus.Money, "Fixed tower old upgrade/refund entry mutated state");
        }
        if (report.episodes.Count == 2 && report.stage == "restart") { report.restartReset = true; Trace("final-restart", "Initial B/round0/empty/alive/fixed towers reset after real UI restart"); Finish(null); return; }
        report.episodes.Add(new Episode { policy = report.episodes.Count == 0 ? "correct-teaching" : "bounded-negative-probes", startTime = Time.time });
        spawner = Object.FindObjectsByType<RoundSpawner>(FindObjectsSortMode.None).Single(); spawner.ConfiguredEnemySpawned += Spawned;
        prepared = -1; seen.Clear(); earlyProbe = occupiedProbe = tailProbe = movementProbe = cooldownProbe = flipped = false; windowAt = -1;
        if (report.episodes.Count == 1) { capture = new Chapter1CompactSampleCapture(Path.Combine(report.output, "correct-play"), TabletopLevel.Instance); capture.Screenshot("01-main-runtime-initial-B"); }
        report.stage = "play"; Trace("ready", E.policy);
    }
    static void CheckOnlyFixedTowers(TabletopLevel table, TowerSlotBinding[] bindings)
    {
        Require(bindings.Length == 2 && bindings.Select(x => x.slotId).OrderBy(x => x).SequenceEqual(new[]{"A.octopus","B.crocodile"}), "Sample must have exactly the authored O/C tower identities");
        var attacks = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(x => x.gameObject.scene == table.gameObject.scene && x.isActiveAndEnabled &&
            (x is TurretShoot || x is TurretLazer || x is TurretThrowStone || x is TurrentAOE)).ToArray();
        report.activeAttackPaths = attacks.Select(x => HierarchyPath(x.transform)+":"+x.GetType().Name).ToArray();
        Require(attacks.Length == 2 && attacks.All(x => x is TurretShoot && bindings.Any(b => b.gameObject == x.gameObject)), "Scene has active legacy/extra attack scripts outside fixed O/C roots");
        var legacy = table.transform.Find("Gameplay/Turrets");
        report.legacyVisibleRendererPaths = legacy == null ? Array.Empty<string>() : legacy.GetComponentsInChildren<Renderer>(true)
            .Where(x => x.enabled && x.gameObject.activeInHierarchy).Select(x => HierarchyPath(x.transform)).ToArray();
        Require(report.legacyVisibleRendererPaths.Length == 0, "Retired legacy tower geometry remains visibly active under Gameplay/Turrets");
        var stations = table.GetComponentsInChildren<TabletopTowerPlacementLink>(true).Where(x => x.gameObject.activeInHierarchy).ToArray();
        Require(stations.Length == 2 && stations.All(x => bindings.Any(b => b.transform == x.tower)), "Visible extra/retired tower stations exist even if TurretLevel was removed");
        report.visibleTowerStations.Clear();
        foreach(var binding in bindings)
        {
            var link = stations.Single(x => x.tower == binding.transform);
            Require(link.art != null && link.art.gameObject.activeInHierarchy, "Fixed tower visible animal art missing");
            var art = link.art.GetComponent<MeshFilter>(); var seat = link.transform.Find("Seat")?.GetComponent<MeshFilter>();
            Require(art != null && seat != null && art.GetComponent<Renderer>().enabled && seat.GetComponent<Renderer>().enabled, "Fixed visible animal/platform mesh disabled or missing");
            Bounds ArtBounds(MeshFilter mesh)
            {
                var corners=BoundCorners(mesh.sharedMesh.bounds).Select(p=>table.transform.InverseTransformPoint(mesh.transform.TransformPoint(p))).ToArray();
                var b=new Bounds(corners[0],Vector3.zero);foreach(var p in corners)b.Encapsulate(p);return b;
            }
            var body = ArtBounds(art); var platform = ArtBounds(seat); var root = table.transform.InverseTransformPoint(binding.transform.position);
            var expected = binding.slotId == "A.octopus" ? new Vector3(-1.8f,2.4f,3.3f) : new Vector3(4.05f,2.4f,-1.8f);
            report.visibleTowerStations.Add(new TowerStation { path=HierarchyPath(link.transform), artPath=HierarchyPath(link.art), root=root, animalLocalBounds=body, seatLocalBounds=platform });
            Require(Vector3.Distance(root,expected)<.002f && Mathf.Abs(body.min.y-root.y)<.03f && Mathf.Abs(platform.max.y-root.y)<.12f,
                "Actual animal foot/visible seat is not mounted at authored road-level tower origin");
        }
    }
    static string HierarchyPath(Transform t) => t.parent == null ? t.name : HierarchyPath(t.parent)+"/"+t.name;
    static void Prepare()
    {
        if (prepared != LevelStatus.Round)
        {
            prepared = LevelStatus.Round; flipped = false; Trace("teaching-" + (prepared + 1), lesson.Tutorial);
            if (capture != null) capture.Screenshot("teaching-" + (prepared + 1));
        }
        if (!earlyProbe && prepared == 0)
        {
            if (manager.PreparationRemaining > 0) return;
            int round = LevelStatus.Round; manager.TrySpawnARound(); Click(ui.startWave, "initial-wrong-B-root-start-probe", true);
            Require(manager.Phase == LevelPhase.Preparing && round == LevelStatus.Round && !manager.CanStartRound, "Old start entry bypassed initialB lesson gate");
            E.startGuard = true; earlyProbe = true;
        }
        bool targetB = prepared == 1;
        if (M.Alternate != targetB && Available()) { Operate("prepare-" + (targetB ? "B" : "A")); return; }
        if (!manager.CanStartRound || !ui.startWave.interactable) return;
        combatAt = Time.time; E.startedRounds++; Click(ui.startWave, "start-" + (prepared + 1));
        Require(manager.Phase == LevelPhase.Combat && LevelStatus.Round == prepared + 1, "Real start button failed");
    }
    static bool Available() => !M.IsMoving && M.RemainingCooldown <= 0 && M.OccupiedUnits + M.ReservedUnits == 0;
    static void Operate(string action, bool reject = false)
    {
        int operations = M.SuccessfulOperations; bool state = M.Alternate;
        Click(ui.operations[0], action, reject);
        if (reject) Require(M.SuccessfulOperations == operations && M.Alternate == state, "Rejected operation changed dock/operation count");
        else Require(M.SuccessfulOperations == operations + 1 && M.IsMoving, "Actual operation Button UnityEvent did not start M1");
    }
    static void Combat()
    {
        Require(Time.time - combatAt < 160, "Wave exceeded160 game seconds");
        if (E.policy == "bounded-negative-probes" && LevelStatus.Round < 3 && !flipped && Available() &&
            Followers().Any(f => f.RoadIndex == 0 && f.Distance >= G.Length(0)*.55f))
        { flipped = true; Operate("negative-empty-reverse-before-first-W-arrival"); }
        if (!occupiedProbe && M.OccupiedUnits > 0)
        { Operate("occupied-refusal", true); Require(M.LastOperationRejection == MechanismRejection.Occupied, "Occupied rejection reason missing"); E.occupiedReject = occupiedProbe = true; }
        var active = Followers();
        if (!tailProbe && M.OccupiedUnits > 0 && !active.Any(x => x.RoadIndex == 3 || x.RoadIndex == 4))
        { Operate("tail-clearance-refusal", true); Require(M.LastOperationRejection == MechanismRejection.Occupied, "Tail clearance was not rotation-locked"); E.tailReject = tailProbe = true; }
        if (!movementProbe && M.IsMoving) { Operate("moving-refusal", true); E.movingReject = movementProbe = true; }
        if (!cooldownProbe && !M.IsMoving && M.RemainingCooldown > .1f && M.OccupiedUnits + M.ReservedUnits == 0)
        { Operate("cooldown-refusal", true); E.cooldownReject = cooldownProbe = true; }
        if (lesson.WaitingForFinalSwitch)
        {
            if (windowAt < 0)
            {
                windowAt = Time.time; E.windowAt = windowAt; E.windowDeadline = lesson.FinalSwitchDeadline;
                Require(lesson.FinalSwitchRemaining >= 7.95f && G.UncommittedEntrantCount == 0 && M.OccupiedUnits + M.ReservedUnits == 0, "Final window did not start after true tail clearance with>=8s");
                Trace("final-window", lesson.Tutorial); if (capture != null) capture.Screenshot("04-final-operation-window");
            }
            if (E.policy == "correct-teaching" && Time.time - windowAt > .3f && !M.Alternate && Available()) Operate("combat-final-B");
            if (E.policy == "bounded-negative-probes") Require(!M.Alternate, "Negative final-window probe unexpectedly left A");
        }
        if (lesson.FinalGroupReleased && !E.finiteRelease)
        {
            Require(windowAt >= 0 && Time.time >= E.windowDeadline - .03f, "Final group released before finite window");
            E.finiteRelease = true; E.finalReleaseAt = Time.time; E.finalReleaseB = M.Alternate;
            if (E.policy == "bounded-negative-probes") Require(!M.Alternate, "Non-operation finite-release probe was not current-A");
            Trace("finite-final-group-release", "currentB=" + M.Alternate);
        }
    }
    static EnemyPathFollower[] Followers() => Object.FindObjectsByType<EnemyPathFollower>(FindObjectsSortMode.None).Where(x => x.IsOnRoad).ToArray();
    static void Spawned(EnemyBase enemy, Wave group)
    {
        var stats = group.configuredEnemy.Stats;
        Require(Mathf.Abs(enemy.startHealth-stats.health) < .001f && Mathf.Abs(enemy.CurrentHealth-stats.health) < .001f && Mathf.Abs(enemy.speed-stats.speed) < .001f && Mathf.Abs(enemy.BodyRadius-stats.bodyRadius) < .001f,
            "Actual spawn stats differ from configured asset; no HP/speed/radius overrides allowed");
        E.spawned++; string key = enemy.GetEntityId().ToString() + ":" + enemy.SpawnVersion;
        seen[key] = new Seen { hp = enemy.CurrentHealth, origin = TabletopLevel.Local(enemy.transform.position), road = 0 };
        if (enemy.BodyRadius >= .29f) E.sawOrdinary = true;
        Trace("spawn", group.configuredEnemy.Id + ";" + key + ";HP=" + enemy.CurrentHealth + ";radius=" + enemy.BodyRadius);
    }
    static void Observe()
    {
        var active = Followers();
        foreach (var tower in ui.towers)
        {
            var shoot = tower.GetComponent<TurretShoot>(); var stage = tower.Config.Stage(1);
            Require(tower.Level == 1 && shoot != null && shoot.isActiveAndEnabled && Mathf.Abs(shoot.range-tower.Config.Range)<.001f && Mathf.Abs(shoot.verticalRange-tower.Config.VerticalRange)<.001f && Mathf.Abs(shoot.coolDown-stage.cooldown)<.001f && Mathf.Abs(shoot.chapterDamage-stage.damage)<.001f,
                "Fixed tower attack disabled/modified or level changed");
        }
        foreach (var f in active)
        {
            var enemy = f.GetComponent<EnemyBase>(); string key = enemy.GetEntityId().ToString() + ":" + enemy.SpawnVersion;
            Require(f.RoadIndex != 0 || !f.HasMechanismReservation(M.id), "W/upstream wait allocated a mechanism reservation");
            Require(f.RoadIndex >= 0 && f.RoadIndex < 10, "Enemy entered third/unrecognized route");
            if (seen.TryGetValue(key, out var old))
            {
                E.moved |= Vector3.Distance(TabletopLevel.Local(f.transform.position), old.origin) > .1f;
                if (enemy.CurrentHealth < old.hp - .001f)
                {
                    E.damage = true;
                    if (f.RoadIndex == 3 || f.RoadIndex == 5 || f.RoadIndex == 7) { if (!E.aDamage && capture != null) capture.Screenshot("02-A-real-encounter"); E.aDamage = true; }
                    if (f.RoadIndex == 4 || f.RoadIndex == 6 || f.RoadIndex == 8) { if (!E.bDamage && capture != null) capture.Screenshot("03-B-real-encounter"); E.bDamage = true; }
                }
                if (old.road == 0 && (f.RoadIndex == 1 || f.RoadIndex == 2) && M.OccupiedUnits > 0 && !M.IsMoving && M.RemainingCooldown <= 0) E.sameDockAdmission = true;
                old.hp = enemy.CurrentHealth; old.road = f.RoadIndex;
            }
        }
        if (active.Any(x => x.RoadIndex == 0 && x.Waiting))
        {
            E.waitingNoReservation = true; E.waitMoving |= M.IsMoving; E.waitCooldown |= !M.IsMoving && M.RemainingCooldown > 0;
        }
        if (M.IsMoving || M.RemainingCooldown > .001f) Require(M.ReservedUnits == 0 && M.OccupiedUnits == 0, "Moving/cooldown M1 admitted a reservation/occupant");
        if (spawner.SourceHolding) E.sourceHolding = true;
        E.maxOccupied = Mathf.Max(E.maxOccupied, M.OccupiedUnits); E.maxReserved = Mathf.Max(E.maxReserved, M.ReservedUnits);
        Require(M.OccupiedUnits + M.ReservedUnits <= M.Capacity, "Mechanism capacity overflow");
        if (capture != null && capture.Due) { Geometry(active); capture.Sample(JsonUtility.ToJson(Snapshot(active))); E.videoFrames = capture.Count; }
        else if (capture == null && Time.frameCount % 5 == 0) { Geometry(active); File.AppendAllText(Path.Combine(report.output, "negative-samples.jsonl"), JsonUtility.ToJson(Snapshot(active)) + "\n"); }
    }
    static void Geometry(EnemyPathFollower[] active)
    {
        Physics.SyncTransforms();
        for (int i = 0; i < active.Length; i++)
        {
            var a = active[i]; var colliders = a.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).ToArray();
            if (a.BodyRadius >= .29f) { E.ordinaryColliderObserved |= colliders.Length > 0; E.ordinaryBridgeObserved |= a.RoadIndex == 3 || a.RoadIndex == 4; }
            for (int j = i + 1; j < active.Length; j++)
            {
                var b = active[j]; if (a.FloorId != b.FloorId || Mathf.Abs(a.SurfaceLocalPosition.y - b.SurfaceLocalPosition.y) > .3f) continue;
                float gap = Vector3.Distance(TabletopLevel.Local(a.transform.position), TabletopLevel.Local(b.transform.position)) - a.BodyRadius - b.BodyRadius;
                E.minimumBodyGap = Mathf.Min(E.minimumBodyGap, gap);
                Require(gap >= -.015f, "Actual enemy body overlap " + gap + "LU at roads " + a.RoadIndex + "/" + b.RoadIndex);
                foreach (var ca in colliders) foreach (var cb in b.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger))
                    if (Physics.ComputePenetration(ca, ca.transform.position, ca.transform.rotation, cb, cb.transform.position, cb.transform.rotation, out _, out float distance))
                    { E.maxColliderPenetration = Mathf.Max(E.maxColliderPenetration, distance/TabletopLevel.UnitScale); Require(distance/TabletopLevel.UnitScale < .015f, "Ordinary actual colliders penetrated"); }
            }
            // Support queries are evidence, not proof that kinematic followers use physics locomotion.
            if (a.BodyRadius >= .29f && (a.RoadIndex == 3 || a.RoadIndex == 4))
            {
                for (int edge = -1; edge <= 1; edge++)
                {
                    Vector3 side = a.RoadIndex == 3 ? Vector3.right : Vector3.forward;
                    Vector3 p = a.SurfaceLocalPosition + side * (edge * a.BodyRadius * .95f);
                    bool support = Physics.RaycastAll(TabletopLevel.World(p + Vector3.up * .12f), -TabletopLevel.Instance.transform.up, TabletopLevel.Metres(.24f), ~0, QueryTriggerInteraction.Ignore)
                        .Any(h => h.collider.GetComponentInParent<EnemyBase>() == null && Mathf.Abs(TabletopLevel.Local(h.point).y - p.y) <= .06f);
                    E.supportSamples++; if (!support) E.unsupportedSamples++;
                }
            }
        }
    }
    static Sample Snapshot(EnemyPathFollower[] active) => new Sample { frame = Time.frameCount, time = Time.time, phase = manager.Phase.ToString(), round = LevelStatus.Round,
        lives = LevelStatus.Lives, spawned = E.spawned, currentB = M.Alternate, moving = M.IsMoving, cooldown = M.RemainingCooldown,
        occupied = M.OccupiedUnits, reserved = M.ReservedUnits, operations = M.SuccessfulOperations, sourceHolding = spawner.SourceHolding,
        deferredGroup = spawner.DeferredGroupIndex, uncommitted = G.UncommittedEntrantCount, windowDeadline = lesson.FinalSwitchDeadline, released = lesson.FinalGroupReleased,
        enemies = active.Select(f => new EnemySample { id = f.GetEntityId().ToString(), version = f.GetComponent<EnemyBase>().SpawnVersion, road = f.RoadIndex, distance = f.Distance,
            position = TabletopLevel.Local(f.transform.position), surface = f.SurfaceLocalPosition, hp = f.GetComponent<EnemyBase>().CurrentHealth, radius = f.BodyRadius,
            waiting = f.Waiting, reservation = f.HasMechanismReservation(M.id), colliders = string.Join(",", f.GetComponentsInChildren<Collider>().Where(c => c.enabled).Select(c => c.GetType().Name + ":trigger=" + c.isTrigger)) }).ToArray() };
    static void Terminal()
    {
        if (string.IsNullOrEmpty(ui.result.text)) return;
        E.outcome = manager.Phase.ToString(); E.endLives = LevelStatus.Lives; E.endTime = Time.time;
        if (capture != null) { capture.Screenshot("05-real-settlement"); capture.Dispose(); capture = null; }
        if (E.policy == "correct-teaching")
        {
            Require(manager.Phase == LevelPhase.Won && LevelStatus.Round == 3 && E.startedRounds == 3 && E.spawned == 16, "Correct unmodified strategy did not win all actual configured enemies");
            Require(E.startGuard && E.occupiedReject && E.sameDockAdmission && E.aDamage && E.bDamage && E.finiteRelease && E.finalReleaseB, "Correct teaching/occupied/admission/A-B-hit/final-switch evidence incomplete");
            Require(E.sawOrdinary && E.ordinaryBridgeObserved && E.ordinaryColliderObserved && E.supportSamples > 0 && E.unsupportedSamples == 0, "Ordinary bridge collider/support observations incomplete; inspect support/collider report");
        }
        else
        {
            Require(E.waitingNoReservation && E.waitMoving && E.waitCooldown && E.sourceHolding && E.finiteRelease && !E.finalReleaseB, "Negative W/movement/CD/source-hold/finite current-A release observations incomplete");
            Require(report.episodes.Any(x => x.tailReject), "Combined correct/negative episodes did not observe real live tail-clearance rotation refusal");
            report.naturalLoss = manager.Phase == LevelPhase.Lost ? "observed" : "not_observed (bounded unmodified negative policy did not lose)";
        }
        Trace("terminal", E.outcome + ";" + E.policy); RestoreProgress(); spawner.ConfiguredEnemySpawned -= Spawned;
        previousManager = manager; report.stage = "restart"; Click(ui.restart, "actual-restart"); Save();
    }
    static void Click(Button b, string action, bool negative = false)
    {
        Require(b != null && (negative || b.gameObject.activeInHierarchy && b.interactable), "Real button unavailable: " + action);
        Trace("input-before", action + ";interactable=" + b.interactable + ";negative=" + negative); b.onClick.Invoke(); Trace("input-after", action);
    }
    static void Trace(string action, string text)
    {
        if (report == null) return;
        File.AppendAllText(Path.Combine(report.output, "events.jsonl"), JsonUtility.ToJson(new Event { action = action, text = text, frame = Time.frameCount, time = Time.time, round = LevelStatus.Round, utc = DateTime.UtcNow.ToString("O") }) + "\n"); Save();
    }
    static void Error(string message, string stack, LogType type)
    {
        if (report == null || type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        bool editorOnly = stack != null && !stack.Replace('\\','/').Contains("Assets/_Game") &&
            ((message.StartsWith("ArgumentOutOfRangeException:") && stack.Contains("UnityEditor.Search.SearchDatabase.GetDefaultSearchDatabase") && stack.Contains("UnityEditor.Search.SearchInit.IndexationOnStartup")) ||
            (message.StartsWith("connection.state_change") && message.Contains("oldState=Connecting newState=Failed") && message.Contains("after 10 attempts") && stack.Contains("Unity.Relay.Editor.RelayService") && stack.Contains("Unity.AI.Tracing")));
        (editorOnly ? report.editorInfrastructureErrors : report.errors).Add(type + ": " + message + "\n" + stack);
    }
    static void RestoreProgress()
    {
        if (SessionState.GetBool(Active + ".had", false)) PlayerPrefs.SetInt(Progress, SessionState.GetInt(Active + ".raw", 0)); else PlayerPrefs.DeleteKey(Progress);
        PlayerPrefs.Save();
    }
    static void Restore()
    {
        RestoreProgress(); if (report == null) return;
        Time.captureDeltaTime = report.captureDelta; Time.timeScale = report.timeScale; QualitySettings.vSyncCount = report.vsync; Application.targetFrameRate = report.targetFps;
        report.progressRestored = PlayerPrefs.HasKey(Progress) == report.progressHad && (!report.progressHad || PlayerPrefs.GetInt(Progress) == report.progressRaw);
    }
    static void Finish(string error, bool stop = true)
    {
        if (finishing || report == null) return; finishing = true; report.stage = "exit"; touched = Now;
        if (error != null) report.failures.Add(error);
        if (report.episodes.Count > 0 && manager != null && E.outcome == "running") { E.endLives = LevelStatus.Lives; E.endTime = Time.time; E.outcome = manager.Phase.ToString(); }
        if (capture != null) { capture.Dispose(); capture = null; }
        if (spawner != null) spawner.ConfiguredEnemySpawned -= Spawned; Restore(); Save();
        if (stop && EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode(); else if (!EditorApplication.isPlayingOrWillChangePlaymode) Exit();
    }
    static void Exit()
    {
        Restore(); report.sourceUnchanged = Hash(Source) == report.sourceHash; report.sceneUnchanged = Hash(Scene) == report.sceneHash;
        report.tailClearanceRejected = report.episodes.Any(x => x.tailReject);
        report.passed = report.tailClearanceRejected && report.originalBridge && report.staticGraph && report.restartReset && report.progressRestored && report.sourceUnchanged && report.sceneUnchanged && report.failures.Count == 0 && report.errors.Count == 0;
        report.stage = "finished"; report.finishedUtc = DateTime.UtcNow.ToString("O"); Save(); SessionState.SetBool(Active, false);
        EditorApplication.update -= Tick; EditorApplication.playModeStateChanged -= State; Application.logMessageReceived -= Error;
        Debug.Log("COMPACT_SAMPLE_" + (report.passed ? "PASS " : "FAIL ") + report.output); EditorApplication.Exit(report.passed ? 0 : 1);
    }
    static void Save() { File.WriteAllText(SessionState.GetString(PathKey, ""), JsonUtility.ToJson(report, true)); }
    [Serializable] sealed class Report
    {
        public string output, startedUtc, finishedUtc, unity, stage = "edit", sourceHash, sceneHash, naturalLoss = "not_observed";
        public string scope = "1-1 only; real Button UnityEvents and actual Play frames, not XR/device acceptance. Physics collider/support observations do not establish physics-based locomotion or precision rotating sweep clearance. Other4/UI-layout/SDK unchanged. No combat parameter changes.";
        public bool tailClearanceRejected, progressHad, progressRestored, originalBridge, staticGraph, restartReset, sourceUnchanged, sceneUnchanged, passed;
        public int progressRaw, vsync, targetFps; public float captureDelta, timeScale;
        public Bounds grabLocalBounds, foundationLocalBounds;
        public string[] activeAttackPaths, legacyVisibleRendererPaths;
        public List<TowerStation> visibleTowerStations = new List<TowerStation>();
        public string[] gearMeshes;
        public List<Part> sourceParts = new List<Part>(), sampleParts = new List<Part>(); public List<string> seams = new List<string>();
        public List<Episode> episodes = new List<Episode>(); public List<string> failures = new List<string>(), errors = new List<string>(), editorInfrastructureErrors = new List<string>();
    }
    [Serializable] sealed class TowerStation { public string path, artPath; public Vector3 root; public Bounds animalLocalBounds, seatLocalBounds; }
    [Serializable] sealed class Part { public string name, mesh; public string[] materials; public Vector3 meshSize, scale, position; }
    [Serializable] sealed class Episode
    {
        public string policy, outcome = "running"; public float startTime, endTime, windowAt, windowDeadline, finalReleaseAt, minimumBodyGap = 999, maxColliderPenetration;
        public int startedRounds, spawned, endLives, maxOccupied, maxReserved, videoFrames, supportSamples, unsupportedSamples;
        public bool startGuard, occupiedReject, tailReject, movingReject, cooldownReject, sameDockAdmission, waitingNoReservation, waitMoving, waitCooldown, sourceHolding, finiteRelease, finalReleaseB,
            moved, damage, aDamage, bDamage, sawOrdinary, ordinaryColliderObserved, ordinaryBridgeObserved;
    }
    sealed class Seen { public float hp; public Vector3 origin; public int road; }
    [Serializable] sealed class Event { public string action, text, utc; public int frame, round; public float time; }
    [Serializable] sealed class Sample
    {
        public int frame, round, lives, spawned, occupied, reserved, operations, deferredGroup, uncommitted; public float time, cooldown, windowDeadline;
        public string phase; public bool currentB, moving, sourceHolding, released; public EnemySample[] enemies;
    }
    [Serializable] sealed class EnemySample { public string id; public int version, road; public float distance, hp, radius; public Vector3 position, surface; public bool waiting, reservation; public string colliders; }
}
