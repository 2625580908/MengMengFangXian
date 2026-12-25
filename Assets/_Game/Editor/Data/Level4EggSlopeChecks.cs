using System;
using System.Collections.Generic;
using System.Reflection;
using CuteDefense.Data;
using UnityEngine;

// Explicit post-change road/ramp checks. No scene save, daily menu, or player startup hook.
public static class Level4EggSlopeChecks
{
    static readonly List<GameObject> objects = new List<GameObject>();
    static TabletopLevel table;
    static int checks;
    static GameObject New(string name)
    {
        var go = new GameObject(name); objects.Add(go); return go;
    }
    static void Check(bool condition, string message)
    {
        checks++; if (!condition) throw new InvalidOperationException(message);
    }
    static void Equal(float actual, float expected, string message)
        => Check(Mathf.Abs(actual - expected) < .003f, message + ": " + actual + " != " + expected);
    static TabletopRouteGraph.Road Road(Vector3 a, Vector3 b, params int[] next)
        => new TabletopRouteGraph.Road { points = new[] {
            new TabletopRouteGraph.Point { frame = table.transform, local = a },
            new TabletopRouteGraph.Point { frame = table.transform, local = b } }, next = next };
    static EnemyBase Enemy(Vector3 point, int floor = 0)
    {
        var enemy = New("Ramp check enemy").AddComponent<EnemyBase>();
        enemy.transform.position = TabletopLevel.World(point);
        enemy.startHealth = 1000; enemy.armor = 0; enemy.value = 0; enemy.floorId = floor;
        enemy.RestoreValues(); LevelStatus.EnemyBaseList.Add(enemy); return enemy;
    }
    static RollingStone Egg(Vector3 start, Vector3 direction, float damage = 10)
    {
        var stone = New("Ramp rolling egg").AddComponent<RollingStone>();
        stone.LaunchChapter(start, direction, 0, damage, 6, 1, null); return stone;
    }
    public static void Run()
    {
        Check(!Application.isPlaying && TabletopLevel.Instance == null && LevelStatus.EnemyBaseList.Count == 0,
            "Run the slope checks in an idle Editor without a live tabletop");
        int money = LevelStatus.Money; checks = 0;
        try
        {
            table = New("Ramp check tabletop").AddComponent<TabletopLevel>();
            table.Graph = table.gameObject.AddComponent<TabletopRouteGraph>();
            // Invoke the real component's setup explicitly; Edit Mode does not automatically call Awake.
            typeof(TabletopLevel).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(table, null);
            table.transform.SetPositionAndRotation(new Vector3(1, .8f, 2), Quaternion.Euler(0, 37, 0));
            table.transform.localScale = Vector3.one * .064f;
            table.Graph.roads = new[] {
                Road(new Vector3(0, 2, 0), new Vector3(0, 1.5f, 1), 1),
                Road(new Vector3(0, 1.5f, 1), new Vector3(0, 0, 4)) };
            var start = new Vector3(0, 2.55f, 0);
            var path = new TabletopLocalBody.StraightRollPath(start, Vector3.forward, 3.5f);
            Check(path.Grounded, "The real graph supplies the egg height");
            Check(path.TryHeight(2.5f, out float height), "Connected downhill road remains available");
            Equal(height, .75f, "The sampled height follows the ramp across a road boundary");
            var first = Enemy(new Vector3(0, 1.5f, 1));
            var second = Enemy(new Vector3(0, 1, 2));
            var upper = Enemy(new Vector3(0, 2.729f, 1));
            var otherFloor = Enemy(new Vector3(0, 1.5f, 1), 1);
            var wide = Enemy(new Vector3(.31f, 1.5f, 1));
            var egg = Egg(start, Vector3.forward);
            Quaternion rotation = egg.transform.rotation;
            Equal(TabletopLevel.Local(egg.transform.position).y, 2.12f, "The egg starts at road height plus its original rolling radius");
            egg.TickChapterStone(.25f, Time.time);
            Equal(TabletopLevel.Local(egg.transform.position).y, 1.37f, "The egg moves down the real slope");
            Equal(first.CurrentHealth, 990, "The downhill enemy is hit on the sloped trajectory");
            Equal(upper.CurrentHealth, 1000, "An overlapping upper floor is not hit");
            Equal(otherFloor.CurrentHealth, 1000, "An enemy with another floor ID is not hit");
            Equal(wide.CurrentHealth, 1000, "The authored 0.6 LU width is retained");
            Check(first.HasElement(CombatElement.Fire, Time.time), "The rolling hit still applies fire");
            Check(Quaternion.Angle(rotation, egg.transform.rotation) > 1, "Visible egg rotation follows travel");
            egg.TickChapterStone(.1f, Time.time + .1f);
            Equal(first.CurrentHealth, 990, "One egg does not hit the same spawn twice");
            Equal(second.CurrentHealth, 989, "Penetration still strengthens the next enemy hit");
            Equal(TabletopLevel.Local(egg.transform.position).x, 0, "The egg retains its horizontal firing line");
            egg.TickChapterStone(.5f, Time.time + .6f);
            Check(!egg.IsChapterShot, "The egg expires at the original range");

            table.Graph.roads = new[] {
                Road(new Vector3(0, 2, 0), new Vector3(0, 2, 1), 1),
                Road(new Vector3(0, 2, 1), new Vector3(3, 2, 1)) };
            path = new TabletopLocalBody.StraightRollPath(start, Vector3.forward, 3.5f);
            Equal(path.EndDistance, 1, "A road corner cannot turn the projectile");
            Check(!path.TryHeight(1.1f, out height), "The egg does not acquire a surface around the corner");

            table.Graph.roads = new[] {
                Road(new Vector3(0, 2, 0), new Vector3(0, 2, 1), 1, 2),
                Road(new Vector3(0, 2, 1), new Vector3(3, 2, 1)),
                Road(new Vector3(0, 2, 1), new Vector3(0, .5f, 4)) };
            path = new TabletopLocalBody.StraightRollPath(start, Vector3.forward, 3.5f);
            Equal(path.EndDistance, 3.5f, "At a fork the egg continues straight instead of turning into the first listed exit");

            table.Graph.roads = new[] {
                Road(new Vector3(0, 2, 0), new Vector3(0, 2, 1), 1),
                Road(new Vector3(0, 2, 2), new Vector3(0, 1, 4)) };
            path = new TabletopLocalBody.StraightRollPath(start, Vector3.forward, 3.5f);
            Equal(path.EndDistance, 1, "A disconnected road across a void is not a landing shortcut");

            table.Graph.roads = new[] {
                Road(new Vector3(0, 2, 0), new Vector3(0, 2, 1), 1),
                Road(new Vector3(0, 2, 1), new Vector3(0, 1, 3)) };
            table.Graph.roads[1].mechanism = 9;
            path = new TabletopLocalBody.StraightRollPath(start, Vector3.forward, 3.5f);
            Check(path.TryHeight(1.5f, out height), "A connected stable bridge is a rolling surface");
            table.Graph.Begin(9);
            Check(!path.TryHeight(1.5f, out height), "A moving bridge cannot teleport the egg onto its new deck");
            Check(!path.CanAdvance(.5f, 2.5f), "A large frame cannot sweep across an unavailable bridge");
            Debug.Log("LEVEL4_EGG_SLOPE_CHECKS_PASS assertions=" + checks);
        }
        finally
        {
            if (table != null) typeof(TabletopLevel).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(table, null);
            foreach (var go in objects) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            objects.Clear(); LevelStatus.EnemyBaseList.Clear(); LevelStatus.Money = money;
        }
    }
}
