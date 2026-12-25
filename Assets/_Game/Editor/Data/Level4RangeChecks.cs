using System;
using System.Reflection;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Explicit regression check for authored Level4 reach. No scene saving or automatic startup.
public static class Level4RangeChecks
{
    static int checks;
    static void Lifecycle(Component target, string method)
        => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new InvalidOperationException(message);
    }
    static void Equal(float actual, float expected, string message)
        => Check(Mathf.Abs(actual - expected) < .003f, message + ": " + actual + " != " + expected);
    public static void Run()
    {
        Check(!Application.isPlaying && TabletopLevel.Instance == null && LevelStatus.EnemyBaseList.Count == 0,
            "Run range checks in an idle Editor with no live tabletop");
        var previous = SceneManager.GetActiveScene();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var loaded = SceneManager.GetSceneAt(i);
            Check(string.IsNullOrEmpty(loaded.path) || !loaded.isDirty, "Do not replace an unsaved project scene for a batch check");
        }
        string previousPath = previous.path;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        scene.name = "Level_4";
        TabletopLevel table = null;
        Level4DemoProfile profile = null;
        int money = LevelStatus.Money;
        checks = 0;
        GameObject New(string name)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            return go;
        }
        EnemyBase Enemy(Vector3 surface, int floor = 0)
        {
            var enemy = New("Range check enemy").AddComponent<EnemyBase>();
            enemy.transform.position = TabletopLevel.World(surface);
            enemy.startHealth = 1000; enemy.value = 0; enemy.armor = 0; enemy.floorId = floor;
            enemy.RestoreValues(); LevelStatus.EnemyBaseList.Add(enemy);
            return enemy;
        }
        try
        {
            table = New("Range check tabletop").AddComponent<TabletopLevel>();
            table.Graph = table.gameObject.AddComponent<TabletopRouteGraph>();
            Lifecycle(table, "Awake");
            table.transform.SetPositionAndRotation(new Vector3(1, .8f, 2), Quaternion.Euler(0, 37, 0));
            table.transform.localScale = Vector3.one * .064f;
            profile = table.gameObject.AddComponent<Level4DemoProfile>();
            Lifecycle(profile, "Awake");
            Check(Level4DemoProfile.Active, "The Level4-only profile is active");
            table.Graph.roads = new[] { new TabletopRouteGraph.Road { name = "Authored long downhill road", points = new[] {
                new TabletopRouteGraph.Point { frame = table.transform, local = new Vector3(0, 2, 0) },
                new TabletopRouteGraph.Point { frame = table.transform, local = new Vector3(0, 0, 8) } } } };
            var chicken = New("Range check chicken").AddComponent<TurretThrowStone>();
            chicken.transform.SetParent(table.transform, false);
            chicken.transform.localPosition = new Vector3(0, 2.55f, 0);
            chicken.special = Chapter1TowerSpecial.Chicken;
            var muzzle = New("ThrowPosition").transform;
            muzzle.SetParent(chicken.transform, false); muzzle.localPosition = Vector3.forward * .562f;
            var trigger = chicken.gameObject.AddComponent<BoxCollider>(); trigger.isTrigger = true;
            trigger.center = new Vector3(-.06820965f, -.8866619f, 4.0332117f);
            trigger.size = new Vector3(1.2317381f, 2.5520284f, 7.002787f);
            Equal(chicken.ChapterRollRange, 6.972605f, "Level4 keeps the authored trigger's full reach from the muzzle");
            var distant = Enemy(new Vector3(0, .5f, 6));
            var stone = New("Full reach egg").AddComponent<RollingStone>();
            stone.LaunchChapter(TabletopLevel.Local(muzzle.position), Vector3.forward, 0, 10, 6, 1, chicken);
            stone.TickChapterStone(1, Time.time); Chapter1CombatQueue.Flush();
            Equal(distant.CurrentHealth, 990, "A real sloped egg hits past the old 3.5 LU cutoff");
            Check(stone.IsChapterShot, "The egg is still rolling after six logical units");
            Equal(TabletopLevel.Local(stone.transform.position).y, .4795f, "Longer reach still follows downhill surface height");
            stone.TickChapterStone(.2f, Time.time + .2f);
            Check(!stone.IsChapterShot, "The egg still ends at its authored reach");
            Lifecycle(profile, "OnDestroy");
            Equal(chicken.ChapterRollRange, 3.5f, "Other scenes retain the Chapter1 chicken range");
            Lifecycle(profile, "Awake");
            LevelStatus.EnemyBaseList.Clear();
            var near = Enemy(new Vector3(1, 0, 0));
            var far = Enemy(new Vector3(6.5f, 0, 0));
            var above = Enemy(new Vector3(6.5f, 1.229f, 0));
            var otherFloor = Enemy(new Vector3(6.5f, 0, 0), 1);
            var beam = New("Full reach penguin pair").AddComponent<TurretLazer>();
            beam.special = Chapter1TowerSpecial.Penguin; beam.element = CombatElement.Ice; beam.chapterDamage = 10;
            beam.beacon_0 = New("First eye").transform; beam.beacon_1 = New("Second eye").transform;
            beam.beacon_0.position = TabletopLevel.World(new Vector3(0, .55f, 0));
            beam.beacon_1.position = TabletopLevel.World(new Vector3(7.83f, .55f, 0));
            float now = Time.time;
            beam.TickChapterBeam(now);
            Check(beam.TryGetChapterBeam(out var start, out var end), "The pair begins a real attack round");
            Equal(Vector3.Distance(start, end) / TabletopLevel.UnitScale, 7.83f, "The visible and damaging axis spans both penguins");
            beam.TickChapterBeam(now + .2f); Chapter1CombatQueue.Flush();
            Check(near.CurrentHealth < 1000 && far.CurrentHealth < 1000, "One pulse hits both halves of the full beam");
            Equal(above.CurrentHealth, 1000, "Full reach still excludes stacked upper roads");
            Equal(otherFloor.CurrentHealth, 1000, "Full reach still respects floor IDs");
            Check(far.HasElement(CombatElement.Ice, now + .2f), "The farther half applies the real ice status");
            Debug.Log("LEVEL4_RANGE_CHECKS_PASS assertions=" + checks);
        }
        finally
        {
            Chapter1CombatQueue.Flush();
            LevelStatus.EnemyBaseList.Clear(); LevelStatus.Money = money;
            if (profile != null) Lifecycle(profile, "OnDestroy");
            if (table != null) Lifecycle(table, "OnDestroy");
            if (!string.IsNullOrEmpty(previousPath)) EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }
}
