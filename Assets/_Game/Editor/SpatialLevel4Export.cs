using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityGLTF;

// One-time source export for the independent native Spatial project. Invoke with -executeMethod.
public static class SpatialLevel4Export
{
    [Serializable] sealed class Snapshot
    {
        public string id;
        public int startMoney, startLives;
        public float enemySpeedScale, refundRatio;
        public Road[] roads;
        public Tower[] towers;
        public Mechanism[] mechanisms;
        public Enemy[] enemies;
        public Round[] rounds;
    }
    [Serializable] sealed class Road
    {
        public string name;
        public Vector3[] points;
        public int[] next;
        public int mechanism, condition, condition2, reverseMechanism;
        public bool alternate, alternate2, portal;
    }
    [Serializable] sealed class Tower
    {
        public string slotId, name, towerId, kind;
        public Vector3 position;
        public int initialLevel;
        public float range, verticalRange, checkingInterval, burnTriggerSeconds, attackSeconds, dizzySeconds;
        public Stage[] stages;
    }
    [Serializable] sealed class Stage
    {
        public string id;
        public int cost, maxTargets, burnDamage;
        public float damage;
        public float cooldown, radius, rollingSpeed, burnDuration;
    }
    [Serializable] sealed class Mechanism
    {
        public string instanceId, name;
        public int id;
        public Vector3 position, alternatePosition;
        public Quaternion rotation, alternateRotation;
        public bool rotate, changeMaterial;
        public float animationSeconds, cooldownSeconds;
    }
    [Serializable] sealed class Enemy
    {
        public string id, name;
        public EnemyStats stats;
    }
    [Serializable] sealed class Round
    {
        public string id, name;
        public int clearGold;
        public Group[] groups;
    }
    [Serializable] sealed class Group
    {
        public string enemyId, spawnPointId;
        public int count;
        public float startAtSeconds, gapSeconds;
    }

    public static void Run()
    {
        const string scenePath = "Assets/_Game/Scenes/PlayableLevels/Level_4.unity";
        var projectRoot = Directory.GetParent(Application.dataPath).FullName;
        var output = Path.Combine(projectRoot, "..", "Spatial Game", "NativeSpatialLevel4", "SourceExport");
        Directory.CreateDirectory(output);
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        var root = scene.GetRootGameObjects().Single(x => x.name == "TabletopRoot");
        var context = root.GetComponent<LevelContext>();
        var definition = context.definition;
        var graph = root.GetComponentInChildren<TabletopRouteGraph>(true);
        var data = new Snapshot
        {
            id = definition.id,
            startMoney = definition.startMoney,
            startLives = definition.startLives,
            enemySpeedScale = definition.enemySpeedScale,
            refundRatio = definition.rules.refundRatio,
            roads = graph.roads.Select(x => new Road
            {
                name = x.name,
                points = x.points.Select(p => root.transform.InverseTransformPoint(p.World)).ToArray(),
                next = x.next,
                mechanism = x.mechanism,
                condition = x.condition,
                condition2 = x.condition2,
                reverseMechanism = x.reverseMechanism,
                alternate = x.alternate,
                alternate2 = x.alternate2,
                portal = x.portal,
            }).ToArray(),
            towers = root.GetComponentsInChildren<TowerSlotBinding>(true).Select(x =>
            {
                var assignment = definition.deployment.towers.Single(a => a.slotId == x.slotId);
                var config = new ResolvedTower(assignment.tower);
                return new Tower
                {
                    slotId = x.slotId, name = x.displayName, towerId = config.Id, kind = config.Kind.ToString(),
                    position = root.transform.InverseTransformPoint(x.transform.position),
                    initialLevel = config.LevelOf(assignment.initialNodeId),
                    range = config.Range, verticalRange = config.VerticalRange,
                    checkingInterval = config.CheckingInterval, burnTriggerSeconds = config.BurnTriggerSeconds,
                    attackSeconds = config.AttackSeconds, dizzySeconds = config.DizzySeconds,
                    stages = Enumerable.Range(1, config.Count).Select(i =>
                    {
                        var s = config.Stage(i);
                        return new Stage { id = s.node.id, cost = s.node.cost, damage = s.damage,
                            maxTargets = s.maxTargets, burnDamage = s.burnDamage, cooldown = s.cooldown,
                            radius = s.radius, rollingSpeed = s.rollingSpeed, burnDuration = s.burnDuration };
                    }).ToArray(),
                };
            }).ToArray(),
            mechanisms = root.GetComponentsInChildren<MechanismBinding>(true).Select(x =>
            {
                var component = x.GetComponent<TabletopMechanism>();
                var assignment = definition.deployment.mechanisms.Single(a => a.instanceId == x.instanceId);
                return new Mechanism
                {
                    instanceId = x.instanceId, name = x.displayName, id = component.id,
                    position = root.transform.InverseTransformPoint(x.transform.position),
                    alternatePosition = root.transform.InverseTransformPoint(x.transform.parent.TransformPoint(component.alternatePosition)),
                    rotation = x.transform.localRotation, alternateRotation = component.alternateRotation,
                    rotate = component.rotate, changeMaterial = component.changeMaterial,
                    animationSeconds = assignment.definition.animationSeconds,
                    cooldownSeconds = assignment.definition.cooldownSeconds,
                };
            }).ToArray(),
            rounds = definition.waves.rounds.Select(x => new Round
            {
                id = x.id, name = x.displayName, clearGold = x.clearGold,
                groups = x.groups.Select(g => new Group { enemyId = g.enemy.Id,
                    spawnPointId = g.spawnPointId, count = g.count, startAtSeconds = g.startAtSeconds,
                    gapSeconds = g.gapSeconds }).ToArray(),
            }).ToArray(),
            enemies = definition.waves.rounds.SelectMany(r => r.groups).Select(g => g.enemy)
                .GroupBy(e => e.Id).Select(g => g.First()).Select(e => new Enemy
                { id = e.Id, name = e.Name, stats = e.Resolve() }).ToArray(),
        };
        File.WriteAllText(Path.Combine(output, "level4.json"), JsonUtility.ToJson(data, true));
        Debug.Log($"[SpatialLevel4Export] Data: {data.roads.Length} roads, {data.towers.Length} towers, " +
                  $"{data.mechanisms.Length} mechanisms, {data.enemies.Length} enemies, {data.rounds.Length} rounds");
        foreach (var sceneRoot in scene.GetRootGameObjects())
            Debug.Log($"[SpatialLevel4Export] Root {sceneRoot.name}: " +
                      sceneRoot.GetComponentsInChildren<MeshRenderer>(true).Length + " mesh renderers");
        var environment = root.transform.Find("Environment");
        foreach (var renderer in environment.GetComponentsInChildren<MeshRenderer>(true).Take(12))
        {
            var material = renderer.sharedMaterial;
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            Debug.Log($"[SpatialLevel4Export] Material {renderer.name}: {material.name} / {material.shader.name}, " +
                      $"base={(material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor").ToString() : "n/a")}, " +
                      $"color={(material.HasProperty("_Color") ? material.GetColor("_Color").ToString() : "n/a")}, " +
                      $"block={block.GetColor("_BaseColor")}");
        }
        BakeEnvironmentColors(environment);
        var externalExporter = new GLTFEditorExporter(new[] { environment });
        externalExporter.enableAnimation(false);
        externalExporter.SaveGLTFandBin(output, "Level4EnvironmentSource");
        Debug.Log("[SpatialLevel4Export] Environment glTF ready: " + Path.Combine(output, "Level4EnvironmentSource.gltf"));
        foreach (var enemy in definition.waves.rounds.SelectMany(round => round.groups)
                     .Select(group => new ResolvedEnemy(group.enemy)).GroupBy(item => item.Id).Select(group => group.First()))
        {
            var prefab = enemy.Prefab;
            Debug.Log($"[SpatialLevel4Export] Enemy {enemy.Id}: {AssetDatabase.GetAssetPath(prefab)}, " +
                      $"renderers={prefab.GetComponentsInChildren<Renderer>(true).Length}, " +
                      $"animators={prefab.GetComponentsInChildren<Animator>(true).Length}");
            foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
                Debug.Log($"[SpatialLevel4Export] EnemyRenderer {enemy.Id}: {renderer.name} / {renderer.GetType().Name} / " +
                          string.Join(",", renderer.sharedMaterials.Select(material => material == null ? "null" :
                              material.name + ":" + material.shader.name)));
            var loaded = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(prefab));
            try
            {
                var visual = loaded.GetComponentsInChildren<MeshRenderer>(true)
                    .Single(renderer => renderer.name != "Sphere");
                visual.sharedMaterials = visual.sharedMaterials.Select(material =>
                {
                    if (material == null || !material.shader.name.StartsWith("Minimalist/")) return material;
                    var replacement = new Material(Shader.Find("Standard")) { name = material.name + " Spatial" };
                    replacement.color = material.HasProperty("_Color1_F") ? material.GetColor("_Color1_F") : Color.white;
                    return replacement;
                }).ToArray();
                Debug.Log($"[SpatialLevel4Export] EnemyVisual {enemy.Id}: localPosition={visual.transform.localPosition}, " +
                          $"localScale={visual.transform.localScale}, prefabScale={loaded.transform.localScale}");
                var modelExporter = new GLTFEditorExporter(new[] { visual.transform });
                modelExporter.enableAnimation(false);
                modelExporter.SaveGLTFandBin(output, "Enemy_" + enemy.Id.Split('.').Last());
            }
            finally { PrefabUtility.UnloadPrefabContents(loaded); }
        }
    }

    static void BakeEnvironmentColors(Transform environment)
    {
        var white = new Material(Shader.Find("Standard")) { name = "Level4 baked vertex color" };
        foreach (var renderer in environment.GetComponentsInChildren<MeshRenderer>(true))
        {
            var source = renderer.sharedMaterial;
            var filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || source == null) continue;
            var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var colors = new Color[vertices.Length];
            var architectural = source.shader.name == "CuteDefense/Monument Court/Architectural Color";
            var top = architectural ? source.GetColor("_TopColor") : Color.white;
            var warm = architectural ? source.GetColor("_WarmColor") : Color.white;
            var cool = architectural ? source.GetColor("_CoolColor") : Color.white;
            var bottom = architectural ? source.GetColor("_BottomColor") : Color.white;
            var gradientColor = architectural ? source.GetColor("_GradientColor") : Color.white;
            var gradient = architectural ? source.GetFloat("_Gradient") : 0;
            var gradientBase = architectural ? source.GetFloat("_GradientBase") : 0;
            var gradientHeight = architectural ? source.GetFloat("_GradientHeight") : 1;
            var planar = architectural ? source.GetFloat("_PlanarGradient") : 0;
            var flatColor = source.HasProperty("_Color") ? source.GetColor("_Color") :
                source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : Color.white;
            for (int i = 0; i < vertices.Length; i++)
            {
                if (!architectural) { colors[i] = flatColor; continue; }
                var normal = renderer.transform.TransformDirection(normals[i]).normalized;
                var side = Mathf.Clamp01(.5f + Vector3.Dot(normal, new Vector3(-1, 0, .4f).normalized) * .5f);
                var color = Color.Lerp(cool, warm, side);
                color = Color.Lerp(color, top, Mathf.Clamp01(normal.y));
                color = Color.Lerp(color, bottom, Mathf.Clamp01(-normal.y));
                var height = Mathf.Clamp01((vertices[i].y - gradientBase) / Mathf.Max(.001f, gradientHeight));
                color = Color.Lerp(color, gradientColor, gradient * (1 - height) * (1 - Mathf.Abs(normal.y)));
                color = Color.Lerp(color, Color.Lerp(cool, top, Mathf.Clamp01(vertices[i].z / 43 + .5f)), planar);
                color.a = 1;
                colors[i] = color;
            }
            mesh.colors = colors;
            filter.sharedMesh = mesh;
            renderer.sharedMaterials = Enumerable.Repeat(white, mesh.subMeshCount).ToArray();
        }
    }
}
