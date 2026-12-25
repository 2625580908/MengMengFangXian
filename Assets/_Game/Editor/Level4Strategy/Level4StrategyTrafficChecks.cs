using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Explicit real-follower regression checks. No scene saves, editor menu, or player startup hook.
public static class Level4StrategyTrafficChecks
{
    const float Radius = .17f, SafeGap = Radius * 2 + .05f, Delta = 1f / 120f;
    static int checks;
    static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new InvalidOperationException("[Level4 traffic] " + message);
    }
    static void Lifecycle(Component target, string method)
        => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    static void SetDistance(EnemyPathFollower follower, float distance)
    {
        typeof(EnemyPathFollower).GetProperty("Distance").GetSetMethod(true).Invoke(follower, new object[] { distance });
        follower.Advance(0, 0);
    }
    static EnemyPathFollower PassOwner(TabletopRouteGraph graph)
    {
        var passes = (IDictionary)typeof(TabletopRouteGraph).GetField("junctions", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(graph);
        if (!passes.Contains(2)) return null;
        var pass = passes[2];
        return (EnemyPathFollower)pass.GetType().GetField("owner").GetValue(pass);
    }
    static string State(EnemyPathFollower follower)
    {
        var enemy = follower.GetComponent<EnemyBase>();
        var trafficSpeed = typeof(EnemyPathFollower).GetProperty("TrafficSpeed", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(follower);
        return follower.name + " road=" + follower.RoadIndex + " distance=" + follower.Distance.ToString("F6") +
            " speed=" + follower.speed + " trafficSpeed=" + trafficSpeed + " waiting=" + follower.Waiting +
            " paused=" + follower.Paused + " controlled=" + enemy.IsCrowdControlled + " dead=" + enemy.isdead +
            " active=" + follower.isActiveAndEnabled;
    }
    public static void Run()
    {
        Check(!Application.isPlaying && TabletopLevel.Instance == null && LevelStatus.EnemyBaseList.Count == 0,
            "Use an idle Editor without a live tabletop");
        var previous = SceneManager.GetActiveScene(); string previousPath = previous.path;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            Check(string.IsNullOrEmpty(scene.path) || !scene.isDirty, "Do not replace an unsaved project scene");
        }
        checks = 0;
        try
        {
            RunCase(true, false, false, false);
            RunCase(true, false, false, true);
            RunCase(true, true, false, false);
            RunCase(true, true, true, false);
            RunCase(true, true, true, false, true);
            RunCase(false, false, false, false);
            Debug.Log("LEVEL4_STRATEGY_TRAFFIC_CHECKS_PASS assertions=" + checks + "; real Advance, two update orders, competing arm, paused-owner handoff/resume; Chapter1 unchanged");
        }
        finally
        {
            LevelStatus.EnemyBaseList.Clear();
            if (!string.IsNullOrEmpty(previousPath)) EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }
    static void RunCase(bool demo, bool competing, bool pauseInside, bool rearFirst, bool removeFront = false)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); scene.name = "Level_4";
        TabletopLevel table = null; Level4DemoProfile profile = null;
        var enemies = new List<GameObject>();
        GameObject New(string name) { var go = new GameObject(name); SceneManager.MoveGameObjectToScene(go, scene); return go; }
        try
        {
            table = New("Traffic fixture tabletop").AddComponent<TabletopLevel>();
            table.Graph = table.gameObject.AddComponent<TabletopRouteGraph>();
            Lifecycle(table, "Awake");
            table.transform.SetPositionAndRotation(new Vector3(1, .8f, 2), Quaternion.Euler(0, 37, 0));
            table.transform.localScale = Vector3.one * .064f;
            if (demo) { profile = table.gameObject.AddComponent<Level4DemoProfile>(); Lifecycle(profile, "Awake"); }
            var graph = table.Graph; graph.chapterOneRules = !demo;
            TabletopRouteGraph.Road Road(string name, Vector3 start, Vector3 end, params int[] next)
                => new TabletopRouteGraph.Road { name = name, lane = 0, next = next, points = new[] {
                    new TabletopRouteGraph.Point { frame = table.transform, local = start }, new TabletopRouteGraph.Point { frame = table.transform, local = end } } };
            graph.roads = new[] {
                Road("A straight incoming",new Vector3(0,0,-2),Vector3.zero,2),
                Road("B perpendicular incoming",new Vector3(-2,0,0),Vector3.zero,2),
                Road("Sole shared output",Vector3.zero,new Vector3(0,0,20)) };
            EnemyPathFollower Follower(string name, int road, float distance)
            {
                var go = New(name); enemies.Add(go); go.transform.SetParent(table.transform, false);
                var enemy = go.AddComponent<EnemyBase>(); enemy.startHealth = 100; enemy.speed = 1; enemy.bodyRadius = Radius; enemy.armor = 0; enemy.value = 0;
                enemy.RestoreValues(); LevelStatus.EnemyBaseList.Add(enemy);
                var follower = go.AddComponent<EnemyPathFollower>(); follower.ResetPath();
                if (road != 0) follower.TeleportTo(road);
                SetDistance(follower, distance); return follower;
            }
            // Give B the older order but a later arrival, so stealing the released lock is exercised.
            var other = competing ? Follower("Older B body", 1, .3f) : null;
            var front = Follower("A front body", 0, .6f);
            var following = Follower("A following body", 0, .6f - SafeGap);
            var order = competing ? new[] { other, front, following } : rearFirst ? new[] { following, front } : new[] { front, following };
            bool paused = false, resumed = false, checkedHandoff = false; float resumeAt = 0, pausedDistance = 0;
            float maxOutputGap = 0, minimumDistance = float.PositiveInfinity;
            for (int frame = 0; frame < 840; frame++)
            {
                float now = frame * Delta;
                if (pauseInside && !paused && front.RoadIndex == 2 && front.Distance > .12f && following.RoadIndex == 0 && following.Distance > 2 - SafeGap)
                {
                    following.Paused = true; paused = true; resumeAt = now + .65f; pausedDistance = following.Distance;
                    if (removeFront)
                    {
                        front.GetComponent<EnemyBase>().Die();
                        // Edit-mode fixtures invoke the real disable lifecycle explicitly.
                        Lifecycle(front, "OnDisable");
                        Check(front.GetComponent<EnemyBase>().isdead && !front.gameObject.activeSelf, "The old owner actually died and left traffic");
                        Check(PassOwner(graph) == following, "Unregister hands an already-entered approach to its paused following body");
                        order = new[] { other, following };
                    }
                }
                if (paused && !resumed && now >= resumeAt)
                {
                    Check(PassOwner(graph) == following, "The body already inside the approach retains the pass while paused");
                    Check(Mathf.Abs(following.Distance - pausedDistance) < .00001f, "Paused body did not move");
                    Check(other.RoadIndex == 1 && other.Distance <= 2 - SafeGap + .003f, "Other arm cannot claim the occupied node");
                    checkedHandoff = true; resumed = true; following.Paused = false;
                }
                foreach (var follower in order)
                {
                    follower.Advance(Delta, now);
                    for (int i = 0; i < order.Length; i++)
                        for (int j = i + 1; j < order.Length; j++)
                        {
                            float gap = Vector3.Distance(order[i].transform.position, order[j].transform.position) / TabletopLevel.UnitScale;
                            minimumDistance = Mathf.Min(minimumDistance, gap);
                            Check(gap >= SafeGap - .00015f, "Bodies overlap at a merge: " + gap + " " + graph.DescribeJunctions());
                        }
                }
                if (front.RoadIndex == 2 && following.RoadIndex == 2 && !pauseInside)
                    maxOutputGap = Mathf.Max(maxOutputGap, Mathf.Abs(front.Distance - following.Distance));
            }
            Check((removeFront || front.RoadIndex == 2) && following.RoadIndex == 2 && following.Distance > 1,
                "Both A bodies clear the merge; time=" + Time.time.ToString("R") + " profile=" + Level4DemoProfile.Active +
                " front={" + State(front) + "} following={" + State(following) + "} other={" + (other != null ? State(other) : "none") + "} " + graph.DescribeJunctions());
            if (demo && !pauseInside) Check(maxOutputGap >= SafeGap - .001f && maxOutputGap <= .55f, "Same-stream output was stretched: " + maxOutputGap);
            if (!demo) Check(maxOutputGap >= .7f, "The unrelated Chapter1 arbitration behavior changed");
            if (competing) Check(other.RoadIndex == 2 && other.Distance > 1, "The other incoming arm eventually passes without deadlock");
            if (pauseInside) Check(paused && resumed && checkedHandoff, "Paused approach handoff and recovery were exercised");
            Debug.Log("LEVEL4_TRAFFIC_CASE demo=" + demo + " competing=" + competing + " paused=" + pauseInside + " removeOwner=" + removeFront + " rearFirst=" + rearFirst + " minGap=" + minimumDistance.ToString("F4") + " outputGap=" + maxOutputGap.ToString("F4"));
        }
        finally
        {
            foreach (var enemy in enemies) if (enemy != null) Object.DestroyImmediate(enemy);
            LevelStatus.EnemyBaseList.Clear();
            if (profile != null) Lifecycle(profile, "OnDestroy");
            if (table != null) Lifecycle(table, "OnDestroy");
        }
    }
}
