using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Explicit executeMethod only. Uses real graph/follower/components in a disposable unsaved scene.
public static class ChapterOneRouteChecks
{
    static int checks;
    static GameObject root;
    static TabletopRouteGraph graph;
    static void Check(bool value, string message)
    {
        if (!value) throw new Exception("ChapterOneRouteChecks: " + message);
        checks++;
    }
    static TabletopRouteGraph.Point P(Transform frame, Vector3 local) => new TabletopRouteGraph.Point { frame = frame, local = local };
    static TabletopRouteGraph.Road Road(Vector3 a, Vector3 b, params int[] next) => new TabletopRouteGraph.Road
    { points = new[] { P(root.transform, a), P(root.transform, b) }, next = next };
    static EnemyPathFollower Enemy(int road = 0)
    {
        var go = new GameObject("route-check-enemy");
        SceneManager.MoveGameObjectToScene(go, root.scene); go.transform.SetParent(root.transform);
        go.AddComponent<Rigidbody>().isKinematic = true;
        var enemy = go.AddComponent<EnemyBase>(); enemy.speed = 1; enemy.bodyRadius = .2f; enemy.capacityUnits = 1;
        var follower = go.AddComponent<EnemyPathFollower>(); follower.ResetPath(); follower.TeleportTo(road);
        return follower;
    }
    static void ClearEnemies()
    {
        foreach (var enemy in root.GetComponentsInChildren<EnemyBase>(true))
        {
            DisableEnemy(enemy.GetComponent<EnemyPathFollower>());
            UnityEngine.Object.DestroyImmediate(enemy.gameObject);
        }
    }
    static void DisableEnemy(EnemyPathFollower follower)
    {
        follower.gameObject.SetActive(false);
        // Edit-mode fixtures explicitly drive the real callback; Play Mode must verify automatic dispatch.
        typeof(EnemyPathFollower).GetMethod("OnDisable", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(follower, null);
    }
    static TabletopMechanism Mechanism(ChapterOneMechanismKind kind, int id)
    {
        var go = new GameObject(kind.ToString());
        SceneManager.MoveGameObjectToScene(go, root.scene); go.transform.SetParent(root.transform);
        var mechanism = go.AddComponent<TabletopMechanism>(); mechanism.id = id; mechanism.chapterOneKind = kind;
        mechanism.InitializeChapterOne(graph); return mechanism;
    }
    static void PrepareLeak(EnemyPathFollower follower)
    {
        // Register the fixture object with a real SubPool without invoking prefab authoring in Edit Mode.
        var pool = new SubPool(root.transform, follower.gameObject);
        var objects = (List<GameObject>)typeof(SubPool).GetField("m_objects", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(pool);
        objects.Add(follower.gameObject);
        follower.gameObject.AddComponent<PooledObjectAttachment>().SetPool(pool);
        LevelStatus.EnemyBaseList.Add(follower.GetComponent<EnemyBase>());
    }
    static float CenterGap(EnemyPathFollower a, EnemyPathFollower b) =>
        Vector3.Distance(graph.Sample(a.RoadIndex, a.Distance), graph.Sample(b.RoadIndex, b.Distance));
    static void CheckTerminalArrivals()
    {
        int oldLives = LevelStatus.Lives;
        int oldEnemyCount = LevelStatus.EnemyBaseList.Count;
        try
        {
            LevelStatus.Lives = 100;
            graph.roads = new[] { Road(new Vector3(0,0,-2), Vector3.zero), Road(new Vector3(0,0,2), Vector3.zero) };
            var a = Enemy(); var b = Enemy(1); PrepareLeak(a); PrepareLeak(b);
            float minimumGap = CenterGap(a, b);
            for (int frame = 0; frame < 100 && (a.IsOnRoad || b.IsOnRoad); frame++)
            {
                a.Advance(.05f, 200 + frame * .05f); minimumGap = Mathf.Min(minimumGap, CenterGap(a, b));
                b.Advance(.05f, 200 + frame * .05f); minimumGap = Mathf.Min(minimumGap, CenterGap(a, b));
            }
            Check(minimumGap >= a.BodyRadius + b.BodyRadius + .05f - .00001f, "opposed terminal arrivals never overlap centers");
            Check(a.GetComponent<EnemyBase>().isdead && b.GetComponent<EnemyBase>().isdead &&
                !a.gameObject.activeSelf && !b.gameObject.activeSelf && LevelStatus.Lives == 98 && LevelStatus.EnemyBaseList.Count == oldEnemyCount,
                "opposed arrivals call real EndPath, pool both enemies, debit lives and clear active list");
            ClearEnemies();

            a = Enemy(); PrepareLeak(a); a.Advance(1.7f, 300);
            Check(a.GetComponent<EnemyBase>().TryControl(20, Time.time), "terminal boundary front enemy freezes");
            b = Enemy(1); b.GetComponent<EnemyBase>().bodyRadius = .65f; PrepareLeak(b);
            a.Advance(1, 301); b.Advance(5, 301);
            Check(!a.GetComponent<EnemyBase>().isdead && Mathf.Abs(a.Distance - 1.7f) < .00001f,
                "frozen enemy outside reception threshold cannot advance or leak early");
            Check(b.GetComponent<EnemyBase>().isdead && !b.gameObject.activeSelf &&
                CenterGap(a, b) >= a.BodyRadius + b.BodyRadius + .05f - .00001f,
                "large opposed arrival reaches reception without overlapping frozen front");
            a.GetComponent<EnemyBase>().RestoreValues(); a.Advance(1, 302);
            Check(a.GetComponent<EnemyBase>().isdead && !a.gameObject.activeSelf && LevelStatus.Lives == 96 && LevelStatus.EnemyBaseList.Count == oldEnemyCount,
                "unfrozen final arrival calls EndPath and leaves no active enemies");
        }
        finally
        {
            foreach (var enemy in root.GetComponentsInChildren<EnemyBase>(true)) LevelStatus.EnemyBaseList.Remove(enemy);
            typeof(LevelStatus).GetField("_lives", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, oldLives);
            ClearEnemies();
        }
    }
    public static void Run()
    {
        if (Application.isPlaying) throw new Exception("Run in edit mode; checks advance an explicit clock.");
        var previous = SceneManager.GetActiveScene();
        var oldTable = TabletopLevel.Instance;
        var scene = EditorSceneManager.NewPreviewScene();
        var singleton = typeof(TabletopLevel).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public);
        checks = 0;
        try
        {
            root = new GameObject("chapter-one-disposable-check");
            SceneManager.MoveGameObjectToScene(root, scene);
            var table = root.AddComponent<TabletopLevel>(); singleton.SetValue(null, table);
            graph = root.AddComponent<TabletopRouteGraph>(); table.Graph = graph; graph.chapterOneRules = true;
            graph.roads = new[] { Road(Vector3.zero, new Vector3(2,0,0), 1), Road(new Vector3(2,0,0), new Vector3(2,0,4)) };
            var front = Enemy(); front.Advance(1, 0);
            Check(front.GetComponent<EnemyBase>().TryControl(20, Time.time), "front frozen by actual EnemyBase control");
            var back = Enemy(); back.Advance(10, 1);
            Check(back.Distance <= .55001f && front.Distance == 1, "large delta cannot cross frozen front");
            var third = Enemy(); var fourth = Enemy();
            Check(back.Distance - third.Distance >= .44999f && third.Distance - fourth.Distance >= .44999f, "spawn interval cannot overlap queued entry");
            ClearEnemies();
            front = Enemy(); var destroyed = Enemy();
            UnityEngine.Object.DestroyImmediate(destroyed.gameObject);
            Check(!destroyed.IsOnRoad && graph.CanPlace(front, 0, front.Distance), "destroyed follower registration is safely ignored");
            front.Advance(1, 0);
            Check(front.Distance >= .99999f, "destroyed follower cannot block a movement sweep");
            ClearEnemies();
            front = Enemy(1); front.Advance(.2f, 0); front.Paused = true;
            back = Enemy(); back.Advance(10, 1);
            Check(Vector3.Distance(front.transform.position, back.transform.position) >= .44999f, "corner sweep maintains radius sum plus gap across node");
            ClearEnemies();

            // The front enemy is turning across a queued follower at the contact tolerance.
            graph.roads = new[] {
                Road(Vector3.zero, new Vector3(2, 0, 0)),
                Road(new Vector3(.00003f, 0, .449999f), new Vector3(.00003f, 0, 2))
            };
            front = Enemy(); back = Enemy(1);
            front.Advance(.05f, 1);
            Check(front.Distance >= .04999f, "near-tangent bridge turn cannot be pinned by a queued follower");
            ClearEnemies();

            // Inlet pivot at origin: +X bridge rotates -90 degrees toward +Z; fixed exits remain fixed.
            var bridge = Mechanism(ChapterOneMechanismKind.M1, 1);
            graph.roads = new[] {
                Road(new Vector3(-2,0,0), Vector3.zero, 1),
                new TabletopRouteGraph.Road { points = new[] { P(bridge.transform, Vector3.zero), P(bridge.transform, new Vector3(2,0,0)) }, mechanism = 1, next = new[] {2,3} },
                Road(new Vector3(2,0,0), new Vector3(4,0,0)), Road(new Vector3(0,0,2), new Vector3(0,0,4)),
                Road(Vector3.zero, new Vector3(0,0,-2)) };
            graph.roads[0].bypass = 4;
            graph.roads[2].condition = 1; graph.roads[3].condition = 1; graph.roads[3].alternate = true;
            back = Enemy();
            Check(bridge.TryActivate(0), "empty actual bridge starts");
            back.Advance(3, .2f); Check(back.RoadIndex == 4, "moving arrival uses authored bypass");
            bridge.TickChapterOne(.6f);
            Check(Vector3.Distance(graph.Sample(1, 2), new Vector3(0,0,2)) < .0001f && graph.State(1), "physical 90 degree bridge aligns B");
            Check(graph.Sample(2, 0) == new Vector3(2,0,0), "fixed exit does not move");
            ClearEnemies(); back = Enemy(); back.Advance(3, 1);
            Check(back.RoadIndex == 4, "cooldown arrival bypasses");
            ClearEnemies(); back = Enemy(); back.Advance(3, 4.6f);
            Check(back.RoadIndex == 1 && bridge.OccupiedUnits == 1, "aligned bridge admits actual follower");
            Check(!bridge.TryActivate(5) && bridge.LastOperationRejection == MechanismRejection.Occupied, "occupied actual bridge refuses without new cooldown");
            back.Advance(3, 5); Check(back.RoadIndex == 3, "entered bridge keeps B exit");
            Check(bridge.OccupiedUnits == 1, "rear still on bridge retains occupancy");
            back.Advance(.21f, 5.21f); Check(bridge.OccupiedUnits == 0, "rear clearance releases bridge");
            ClearEnemies();

            var gate = Mechanism(ChapterOneMechanismKind.M5, 5);
            graph.roads = new[] { Road(new Vector3(-2,0,0), Vector3.zero, 1), Road(Vector3.zero, new Vector3(3,0,0), 2),
                Road(new Vector3(3,0,0), new Vector3(8,0,0)), Road(Vector3.zero, new Vector3(0,0,-4)) };
            graph.roads[0].bypass = 3; graph.roads[1].mechanism = 5;
            front = Enemy(); front.Advance(2, 0); front.Advance(3, .05f);
            Check(front.RoadIndex == 1 && front.Waiting && gate.OccupiedUnits == 1, "M5 holds actual follower on targetable road");
            var health = front.GetComponent<EnemyBase>(); health.startHealth = 100; health.RestoreValues();
            health.ReceiveCombatDamage(5); Check(health.CurrentHealth < 100, "waiting enemy remains damageable");
            Check(gate.TryActivate(.05f), "early release accepts operation");
            front.Advance(.01f, .09f); Check(front.RoadIndex == 1, "cannot leave before first 0.1 seconds");
            front.Advance(.01f, .1f); Check(front.RoadIndex == 2 && gate.OccupiedUnits == 1, "head exits but rear still occupies gate");
            back = Enemy(); back.Advance(2, .11f); Check(back.RoadIndex == 3, "release arrival bypasses actual gate");
            front.Advance(.21f, .31f); Check(gate.OccupiedUnits == 0 && Mathf.Abs(gate.ChapterState.CooldownUntil - 8.31f) < .0001f, "tail clearance begins cooldown");
            ClearEnemies(); back = Enemy(); back.Advance(2, 1); Check(back.RoadIndex == 3, "cooling gate bypasses actual follower");
            ClearEnemies(); back = Enemy(); back.GetComponent<EnemyBase>().capacityUnits = 6; back.Advance(2, 9);
            Check(back.RoadIndex == 3, "boss bypasses actual gate");
            ClearEnemies(); back = Enemy(); back.Advance(2, 9); Check(gate.OccupiedUnits == 1, "new cycle admitted");
            DisableEnemy(back); Check(gate.OccupiedUnits == 0, "pool disable callback releases occupancy");
            back.gameObject.SetActive(true); back.ResetPath(); back.Advance(2, 18); Check(gate.OccupiedUnits == 1, "pooled reuse admits fresh reservation");
            back.GetComponent<EnemyBase>().isdead = true; back.Advance(.01f, 18.1f);
            Check(gate.OccupiedUnits == 0, "death before pool disable releases reservation");
            ClearEnemies();
            front = Enemy(2); front.Advance(.2f, 100); front.Paused = true;
            back = Enemy(); back.Advance(2, 100); back.Advance(3, 100.2f); back.Advance(1, 102);
            Check(back.RoadIndex == 1 && back.Distance < 3 && gate.IsReleasing && gate.OccupiedUnits == 1,
                "expired gate waits only for physical exit space");
            Check(Vector3.Distance(front.transform.position, back.transform.position) >= .44999f && gate.ChapterState.CooldownUntil < 100,
                "blocked M5 exit neither overlaps nor starts cooldown");
            DisableEnemy(front); back.Advance(1, 102.1f); back.Advance(.21f, 102.31f);
            Check(back.RoadIndex == 2 && gate.OccupiedUnits == 0 && Mathf.Abs(gate.ChapterState.CooldownUntil - 110.31f) < .0001f,
                "cleared exit releases tail before starting cooldown");
            ClearEnemies();
            CheckTerminalArrivals();
            Debug.Log("PASS ChapterOneRouteChecks: " + checks + " actual graph/follower/mechanism assertions");
        }
        finally
        {
            try
            {
                if (root != null) { ClearEnemies(); UnityEngine.Object.DestroyImmediate(root); }
                if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            }
            finally
            {
                root = null; graph = null;
                if (previous.IsValid()) SceneManager.SetActiveScene(previous);
                singleton.SetValue(null, oldTable);
            }
        }
    }
}
