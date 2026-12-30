using System;
using System.Collections.Generic;
using System.Reflection;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Explicit real-follower regression checks; no scene saves, menus or automatic execution.
public static class IndependentEnemyChecks
{
    static int checks;
    static TabletopLevel table;
    static TabletopRouteGraph graph;
    static readonly List<GameObject> enemies = new List<GameObject>();
    static void Check(bool value, string message)
    { checks++; if (!value) throw new InvalidOperationException("[Independent enemies] " + message); }
    static void Equal(float value, float expected, string message)
        => Check(Mathf.Abs(value - expected) < .0001f, message + ": " + value + " != " + expected);
    static object Call(object target, string method, params object[] args)
        => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
    static GameObject New(string name, bool active = true)
    {
        var go = new GameObject(name); go.SetActive(active);
        SceneManager.MoveGameObjectToScene(go, table.gameObject.scene); go.transform.SetParent(table.transform, false); return go;
    }
    static EnemyPathFollower Follower(int road, float distance, float speed = 1)
    {
        var go = New("Independent movement check enemy"); enemies.Add(go);
        go.AddComponent<Rigidbody>().isKinematic = true;
        var enemy = go.AddComponent<EnemyBase>(); enemy.startHealth = 1000; enemy.speed = speed; enemy.bodyRadius = .22f; enemy.armor = 0; enemy.value = 0;
        enemy.RestoreValues(); LevelStatus.EnemyBaseList.Add(enemy);
        var follower = go.AddComponent<EnemyPathFollower>(); follower.ResetPath();
        if (road != 0) follower.TeleportTo(road);
        typeof(EnemyPathFollower).GetProperty("Distance").GetSetMethod(true).Invoke(follower, new object[] { distance });
        follower.Advance(0, Time.time); return follower;
    }
    static void Clear()
    {
        foreach (var go in enemies)
        {
            if (go == null) continue;
            graph.Unregister(go.GetComponent<EnemyPathFollower>());
            LevelStatus.EnemyBaseList.Remove(go.GetComponent<EnemyBase>()); Object.DestroyImmediate(go);
        }
        enemies.Clear();
    }
    public static void Run()
    {
        Check(!Application.isPlaying && TabletopLevel.Instance == null && LevelStatus.EnemyBaseList.Count == 0, "Use an idle batch Editor");
        checks = 0; var previous = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewPreviewScene(); scene.name = "Level_4";
        try
        {
            var root = new GameObject("Independent follower fixture"); SceneManager.MoveGameObjectToScene(root, scene);
            table = root.AddComponent<TabletopLevel>(); graph = root.AddComponent<TabletopRouteGraph>(); table.Graph = graph; Call(table, "Awake");
            table.poolRoot = table.transform;
            table.transform.SetPositionAndRotation(new Vector3(1, .8f, 2), Quaternion.Euler(0, 37, 0)); table.transform.localScale = Vector3.one * .064f;
            var profile = root.AddComponent<Level4DemoProfile>(); Call(profile, "Awake"); Check(Level4DemoProfile.Active, "Actual demo profile is active");
            TabletopRouteGraph.Road Road(Vector3 start, Vector3 end, params int[] next) => new TabletopRouteGraph.Road { next = next, points = new[] {
                new TabletopRouteGraph.Point { frame = table.transform, local = start }, new TabletopRouteGraph.Point { frame = table.transform, local = end } } };
            graph.roads = new[] {
                Road(Vector3.zero, Vector3.right * 3, 1),
                Road(Vector3.right * 3, new Vector3(3, 0, 4), 3),
                Road(new Vector3(3, 0, -3), Vector3.right * 3, 1),
                Road(new Vector3(3, 0, 4), new Vector3(3, 0, 20)) };
            float now = Time.time;

            var front = Follower(0, 1); front.Paused = true; graph.Register(front);
            var back = Follower(0, .2f); back.Advance(1.5f, now); front.Advance(1.5f, now);
            Equal(front.Distance, 1, "Paused leader stays still"); Equal(back.Distance, 1.7f, "Rear body passes a paused leader instead of queueing"); Check(!back.Waiting, "Paused peer does not set rear Waiting"); Clear();

            front = Follower(0, 1); var cold = front.GetComponent<EnemyBase>();
            cold.AttachElement(CombatElement.Water, now); Chapter1Combat.ResolveHits(new[] { new CombatHit(cold, 1) }, CombatElement.Ice, now);
            graph.Register(front); Check(cold.IsFrozen, "Leader is frozen by the actual combo"); back = Follower(0, .2f);
            front.Advance(1, now); back.Advance(1.5f, now);
            Equal(front.Distance, 1, "Frozen body itself stays stopped"); Equal(back.Distance, 1.7f, "Rear body passes a frozen leader"); Clear();

            front = Follower(0, .4f, .2f); graph.Register(front); back = Follower(0, 0);
            front.Advance(1, now); back.Advance(1, now);
            Equal(front.Distance, .6f, "Slow leader uses its own speed"); Equal(back.Distance, 1, "Fast follower overtakes without inheriting leader speed"); Clear();

            front = Follower(1, 0); front.Paused = true; graph.Register(front); back = Follower(0, 2.9f);
            back.Advance(.2f, now); Check(back.RoadIndex == 1, "Occupied next-road entrance does not reject an independent follower");
            back.Advance(.5f, now); Equal(back.Distance, .5f, "Follower continues around the corner through a stopped peer"); Clear();

            front = Follower(1, .2f); front.Paused = true; graph.Register(front);
            var a = Follower(0, 2.9f); var b = Follower(2, 2.9f);
            a.Advance(.2f, now); b.Advance(.2f, now); a.Advance(.4f, now); b.Advance(.4f, now);
            Check(a.RoadIndex == 1 && b.RoadIndex == 1, "Both merge arms enter independently");
            Equal(a.Distance, .4f, "First arm is not held by a junction owner"); Equal(b.Distance, .4f, "Second arm does not wait for first arm");
            Check(graph.JunctionOwnerCount == 0, "Demo movement never takes a crowd junction lock"); Clear();

            back = Follower(0, 2.9f); graph.roads[1].condition = 9; graph.roads[1].alternate = true;
            back.Advance(.2f, now); Check(back.RoadIndex == 0 && back.Waiting, "Unavailable physical route still waits");
            graph.Complete(9, true); back.Advance(0, now); Check(back.RoadIndex == 1, "Opening the selected route releases this body");
            graph.roads[1].condition = -1; Clear();

            graph.roads[1].mechanism = 7; back = Follower(1, .6f); graph.Begin(7); back.Advance(1, now);
            Equal(back.Distance, .6f, "Body on a moving bridge does not walk off it"); Check(back.Waiting, "Moving bridge is still a valid reason to wait");
            graph.Complete(7, false); back.Advance(.3f, now); Equal(back.Distance, .9f, "Body resumes when its bridge finishes");
            graph.roads[1].mechanism = -1; Clear();

            back = Follower(0, 0); back.GetComponent<EnemyBase>().AttachElement(CombatElement.Water, now); back.Advance(.5f, now);
            Equal(back.Distance, .425f, "A body's own wet slow still applies"); back.Slow(1); back.Advance(.5f, now);
            Equal(back.Distance, .675f, "Its explicit slow still applies independently"); Clear();

            front = Follower(0, .55f); front.Paused = true; graph.Register(front);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(body, scene);
            body.transform.SetParent(front.transform, false);
            body.transform.localScale = new Vector3(.5f, .6f, .8f);
            Check(graph.CanSpawn(0, .22f, 0), "Body radius alone would admit the next enemy");
            var context = New("Inactive source context", false).AddComponent<LevelContext>();
            var point = New("Source binding").AddComponent<SpawnPointBinding>(); point.spawnPointId = "entry"; point.roadIndex = 0;
            ((Dictionary<string, SpawnPointBinding>)typeof(LevelContext).GetField("spawnPoints", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(context)).Add("entry", point);
            var spawner = New("Inactive source spawner", false).AddComponent<RoundSpawner>();
            typeof(RoundSpawner).GetField("dataContext", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(spawner, context);
            var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(OriginalLevel4Data.Data + "/WindRunner.asset");
            Check(definition != null, "Use the real configured enemy definition");
            var wave = new Wave { configuredEnemy = new ResolvedEnemy(new EnemySelection { definition = definition }), spawnPointId = "entry" };
            Check(!(bool)Call(spawner, "CanSpawnConfigured", wave), "Visible model overlap holds the next spawn past the nominal interval");
            front.Paused = false; front.Advance(.5f, now);
            Check((bool)Call(spawner, "CanSpawnConfigured", wave), "Spawn resumes after the visible model clears");
            graph.roads[0].mechanism = 2; graph.Begin(2);
            Check(!(bool)Call(spawner, "CanSpawnConfigured", wave), "Source waits during rotor movement");
            graph.Complete(2, false); graph.roads[0].mechanism = -1; Clear();

            profile.enabled = false; graph.chapterOneRules = true;
            front = Follower(0, 0); front.Advance(1, now); Check(front.GetComponent<EnemyBase>().TryControl(20, now), "ChapterOne leader is actually controlled");
            back = Follower(0, 0); back.Advance(2, now);
            Check(back.Distance <= .5101f && Mathf.Abs(front.Distance - 1) < .0001f, "Non-demo ChapterOne spacing remains unchanged"); Clear();
            Debug.Log("INDEPENDENT_ENEMY_CHECKS_PASS assertions=" + checks + "; real Advance, paused/frozen/slow peers, turns, merges, spawn eligibility, own debuffs, moving bridge and ChapterOne regression");
        }
        finally
        {
            if (table != null) { Clear(); Object.DestroyImmediate(table.gameObject); }
            table = null; graph = null;
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            if (previous.IsValid()) SceneManager.SetActiveScene(previous);
        }
    }
}
