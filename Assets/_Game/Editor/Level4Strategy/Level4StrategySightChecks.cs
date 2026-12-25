using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Explicit Physics/real-acquisition checks. No scene saves, daily menu or runtime hook.
public static class Level4StrategySightChecks
{
    static int checks;
    static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new InvalidOperationException("[Level4 sight] " + message);
    }
    static void Lifecycle(Component component, string method)
        => component.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(component, null);
    public static void Run()
    {
        Check(!Application.isPlaying && TabletopLevel.Instance == null, "Use an idle Editor without a live tabletop");
        var previous = SceneManager.GetActiveScene(); string previousPath = previous.path;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            Check(string.IsNullOrEmpty(scene.path) || !scene.isDirty, "Do not replace an unsaved project scene");
        }
        var fixture = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); fixture.name = "Level_4";
        TabletopLevel table = null; checks = 0;
        try
        {
            GameObject New(string name)
            {
                var go = new GameObject(name); SceneManager.MoveGameObjectToScene(go, fixture);
                if (table != null) go.transform.SetParent(table.transform, false);
                return go;
            }
            table = New("Sight fixture tabletop").AddComponent<TabletopLevel>(); Lifecycle(table, "Awake");
            table.transform.SetPositionAndRotation(new Vector3(1, .8f, 2), Quaternion.Euler(0, 37, 0));
            table.transform.localScale = Vector3.one * .064f;
            int ground = LayerMask.NameToLayer("Ground"), enemyLayer = LayerMask.NameToLayer("Enemy");
            Check(ground >= 0 && enemyLayer >= 0, "Existing Ground and Enemy layers are required");
            var turret = New("Real target acquisition").AddComponent<TurretShoot>();
            turret.transform.localPosition = Vector3.up;
            turret.range = 3.5f; turret.verticalRange = 1.5f;
            turret.enemyLayer = 1 << enemyLayer; turret.layerToBlock = 1 << ground;
            var enemy = New("Real acquired enemy").AddComponent<EnemyBase>(); enemy.gameObject.layer = enemyLayer;
            enemy.startHealth = 100; enemy.armor = 0; enemy.value = 0; enemy.RestoreValues();
            enemy.gameObject.AddComponent<SphereCollider>().radius = .12f;
            enemy.transform.localPosition = new Vector3(0, 1, 2);
            var wall = New("Real Ground occluder"); wall.layer = ground;
            var box = wall.AddComponent<BoxCollider>(); box.size = new Vector3(.8f, 1f, .1f);
            var enemies = (List<EnemyBase>)typeof(TurretShoot).GetField("enemiesInRange", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(turret);
            bool Acquired()
            {
                Physics.SyncTransforms(); enemies.Clear();
                typeof(TurretShoot).GetMethod("GetEnemyQualified", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(turret, null);
                return enemies.Contains(enemy);
            }
            wall.SetActive(false);
            Check(Acquired(), "Unobstructed in-range target is acquired");
            wall.SetActive(true); wall.transform.localPosition = new Vector3(0, 1.25f, 1);
            Check(!Acquired(), "A Ground wall between the tower and target blocks acquisition");
            wall.transform.localPosition = new Vector3(0, 1.75f, 3);
            Physics.SyncTransforms();
            Vector3 direction = enemy.transform.position + Vector3.up * TabletopLevel.Metres(.5f) - turret.transform.position;
            Check(Physics.Raycast(turret.transform.position, direction, TabletopLevel.Metres(turret.range), turret.layerToBlock),
                "Fixture reproduces the old full-range false obstruction behind the target");
            Check(Acquired(), "A wall behind the actual target aim point does not block acquisition");
            wall.transform.localPosition = new Vector3(1.2f, 1.25f, 1);
            Check(Acquired(), "A wall beside the sight line does not block acquisition");
            wall.SetActive(false); enemy.transform.localPosition = new Vector3(0, 1, 3.6f);
            Check(!Acquired(), "Horizontal range remains unchanged");
            enemy.transform.localPosition = new Vector3(0, 3, 1);
            Check(!Acquired(), "Vertical ellipsoid filtering remains unchanged");
            Check(turret.range == 3.5f && turret.verticalRange == 1.5f && turret.layerToBlock.value == 8,
                "The checks retain the existing range and Ground-only mask");
            Debug.Log("LEVEL4_STRATEGY_SIGHT_CHECKS_PASS assertions=" + checks + "; real Physics, before/behind/side walls, original range and vertical filtering");
        }
        finally
        {
            if (table != null) Lifecycle(table, "OnDestroy");
            if (!string.IsNullOrEmpty(previousPath)) EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }
}
