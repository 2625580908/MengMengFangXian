using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using CuteDefense.Data;
using CuteDefense.Runtime;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Explicit Level4 authoring operation. No automatic execution or daily editor menu.
public static class Level4DemoSetup
{
    public const string ScenePath = "Assets/_Game/Scenes/PlayableLevels/Level_4.unity";
    public const string Data = "Assets/_Game/Data/Level4Demo";
    const string Sandbox = "Assets/_Game/Data/Levels/Sandbox/Level4/";
    const string Chapter = "Assets/_Game/Data/Chapter1/";
    static string Evidence => Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/level4-contest-demo-20261103"));

    public static void Setup()
    {
        Require(!Application.isPlaying, "Run the authoring operation in Edit Mode");
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var table = Object.FindObjectsByType<TabletopLevel>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Single(x => x.gameObject.scene == scene);
        var context = table.GetComponent<LevelContext>();
        var slots = table.GetComponentsInChildren<TowerSlotBinding>(true).ToDictionary(x => x.slotId);
        Require(slots.Count == 5 && slots.ContainsKey("slot.exit"), "Expected the original five Level4 tower slots");
        var exit = slots["slot.exit"];
        var exitArt = exit.GetComponentInChildren<TabletopTowerPlacementLink>(true).art;
        string geometryBefore = GeometrySignature(table, exitArt);
        string graphBefore = EditorJsonUtility.ToJson(table.Graph);
        string sceneGuid = AssetDatabase.AssetPathToGUID(ScenePath);
        var towerPositions = slots.ToDictionary(x => x.Key, x => x.Value.transform.position);
        var mechanismPoses = table.GetComponentsInChildren<TabletopMechanism>(true)
            .ToDictionary(x => x.id, x => new Pose(x.transform.localPosition, x.transform.localRotation));
        EnsureFolder(Data);

        var level = Copy(Load<LevelDefinition>(Sandbox + "Level4_森林水庭测试关.asset"), "Level.asset", "level4.demo", "森林水庭 · 机关防线");
        var deployment = Copy(level.deployment, "Deployment.asset", "level4.demo.deployment", "森林水庭 · 固定伙伴与机关");
        var waves = Copy(level.waves, "Waves.asset", "level4.demo.waves", "森林水庭 · 六轮防守");
        level.rules = Copy(level.rules, "Rules.asset", "level4.demo.rules", "森林水庭 · 战斗规则");
        level.presentation = Copy(level.presentation, "Presentation.asset", "level4.demo.presentation", "森林水庭 · 表现组合");
        level.deployment = deployment;
        level.waves = waves;
        level.startMoney = 120;
        level.startLives = 20;
        level.enemySpeedScale = 1f;

        var crocodile = Copy(Load<DirectTowerDefinition>(Chapter + "Tower_Crocodile.asset"), "Crocodile.asset", "level4.demo.crocodile", "鳄鱼");
        var octopus = Copy(Load<SplashTowerDefinition>(Chapter + "Tower_Octopus.asset"), "Octopus.asset", "level4.demo.octopus", "章鱼");
        var penguins = Copy(Load<BeamTowerDefinition>(Chapter + "Tower_Penguin.asset"), "Penguins.asset", "level4.demo.penguins", "双企鹅");
        var rabbit = Copy(Load<DirectTowerDefinition>(Chapter + "Tower_Rabbit.asset"), "Rabbit.asset", "level4.demo.rabbit", "电耳兔");
        var chicken = Copy(Load<RollingTowerDefinition>("Assets/_Game/Data/Towers/Chicken_小鸡.asset"), "Chicken.asset", "level4.demo.chicken", "小鸡");
        crocodile.element = CombatElement.Water;
        crocodile.special = Chapter1TowerSpecial.Crocodile;
        crocodile.range = 3.5f;
        crocodile.verticalRange = 1.5f;
        for (int i = 0; i < 3; i++)
        {
            crocodile.levels[i].damage = new[] { 48f, 64f, 84f }[i];
            crocodile.levels[i].cooldown = 1.5f;
            octopus.levels[i].maxTargets = int.MaxValue;
            chicken.levels[i] = new RollingStage { node = Node(i), damage = new[] { 30, 39, 48 }[i], cooldown = 1.8f, rollingSpeed = 6f, maxTargets = int.MaxValue };
        }
        octopus.element = CombatElement.Water;
        octopus.special = Chapter1TowerSpecial.Octopus;
        penguins.element = CombatElement.Ice;
        penguins.special = Chapter1TowerSpecial.Penguin;
        // Damage uses the authored eye axis; detection does not create a sphere of beam damage.
        penguins.detectionRadius = .3f;
        rabbit.element = CombatElement.Electric;
        rabbit.special = Chapter1TowerSpecial.ElectricRabbit;
        chicken.element = CombatElement.Fire;
        chicken.special = Chapter1TowerSpecial.Chicken;
        var definitions = new Dictionary<string, TowerDefinition> {
            { "slot.middle", crocodile }, { "slot.exit", rabbit }, { "slot.octopus", octopus },
            { "slot.penguins", penguins }, { "slot.chicken", chicken }
        };
        for (int i = 0; i < deployment.towers.Length; i++)
        {
            var item = deployment.towers[i];
            item.tower = new TowerSelection { definition = definitions[item.slotId] };
            item.displayName = definitions[item.slotId].displayName;
            item.initialNodeId = "level_1";
            deployment.towers[i] = item;
            slots[item.slotId].displayName = item.displayName;
            new ResolvedTower(item.tower).Apply(slots[item.slotId].GetComponent<TurretLevel>());
        }
        for (int i = 0; i < deployment.mechanisms.Length; i++)
        {
            var item = deployment.mechanisms[i];
            item.definition = Copy(item.definition, item.definition.kind == MechanismKind.Rotor ? "Rotor.asset" : "Slide.asset",
                item.definition.kind == MechanismKind.Rotor ? "level4.demo.rotor" : "level4.demo.slide",
                item.definition.kind == MechanismKind.Rotor ? "旋转桥" : "平移桥");
            item.definition.animationSeconds = .65f;
            item.definition.cooldownSeconds = 0;
            deployment.mechanisms[i] = item;
        }

        var normal = Enemy("normal", "普通兵", "Enemy_normal_普通兵.asset", CombatElement.Fire, 160, 1.25f, 0, 3, 1);
        var swarm = Enemy("swarm", "小兵", "Enemy_swarm_小兵.asset", CombatElement.Fire, 100, 1.5f, 0, 2, 1);
        var runner = Enemy("runner", "快兵", "Enemy_runner_快兵.asset", CombatElement.Wind, 100, 2.1f, 0, 3, 1);
        var armor = Enemy("armor", "装甲兵", "Enemy_armor_装甲兵.asset", CombatElement.Electric, 240, 1, .5f, 8, 2);
        var elite = Enemy("elite", "精英", "Enemy_boss_精英.asset", CombatElement.Fire, 620, .8f, .25f, 20, 4);
        waves.rounds = new[] {
            Round(1, "看清道路", "观察水属性火力，亲手调整旋转桥。", 50, Group(normal, 5, 0, 1.8f)),
            Round(2, "冰水接力", "让同一目标带着霜蚀与湿润，触发冻结。", 55, Group(normal, 4, 0, 1.2f), Group(swarm, 5, 7, .65f)),
            Round(3, "密集来敌", "选择水电衔接，观察传导命中附近敌人。", 55, Group(swarm, 12, 0, .6f)),
            Round(4, "追击快兵", "快兵与普通兵交错，调整接驳并升级收尾火力。", 60, Group(runner, 4, 0, 1.2f), Group(normal, 4, 6, 1)),
            Round(5, "装甲与长队", "装甲需要持续输出，长队适合直线穿透。", 65, Group(armor, 3, 0, 2.2f), Group(swarm, 8, 5, .6f)),
            Round(6, "守住防线", "混合来敌中连续调度机关与火力。", 0, Group(elite, 1, 0, 1), Group(armor, 2, 5, 1.8f), Group(swarm, 8, 9, .6f), Group(runner, 3, 17, 1))
        };

        ReplaceExitAnimal(exit);
        context.definition = level;
        Add<Level4DemoProfile>(table.gameObject);
        var ui = Add<Level4DemoUI>(table.gameObject);
        ui.font = Load<TMP_FontAsset>("Assets/_Game/Art/LegacyImported/UI/优设标题圆 SDF.asset");
        Add<Level4CombatPresentation>(table.gameObject);
        Add<Level4RecordingView>(table.gameObject);
        foreach (var asset in new NamedDataAsset[] { level, deployment, waves, level.rules, level.presentation, crocodile, octopus, penguins, rabbit, chicken, normal, swarm, runner, armor, elite })
            EditorUtility.SetDirty(asset);
        foreach (var item in deployment.mechanisms) EditorUtility.SetDirty(item.definition);
        var entries = EditorBuildSettings.scenes.ToList();
        int index = entries.FindIndex(x => x.path == ScenePath);
        if (index >= 0) entries[index] = new EditorBuildSettingsScene(ScenePath, true);
        else entries.Add(new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = entries.ToArray();
        Require(EditorJsonUtility.ToJson(table.Graph) == graphBefore, "Road graph changed during setup");
        foreach (var item in towerPositions) Require(Vector3.Distance(slots[item.Key].transform.position, item.Value) < .000001f, "Tower station moved: " + item.Key);
        foreach (var mechanism in table.GetComponentsInChildren<TabletopMechanism>(true))
        {
            var pose = mechanismPoses[mechanism.id];
            Require(Vector3.Distance(pose.position, mechanism.transform.localPosition) < .000001f && Quaternion.Angle(pose.rotation, mechanism.transform.localRotation) < .001f, "Mechanism prototype pose changed");
        }
        Require(GeometrySignature(table, exit.GetComponentInChildren<TabletopTowerPlacementLink>(true).art) == geometryBefore,
            "A renderer, mesh, material, or geometry transform outside the replacement animal changed");
        GameDataValidation.Validate(level, context);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Require(AssetDatabase.AssetPathToGUID(ScenePath) == sceneGuid, "Level4 scene GUID changed");
        Directory.CreateDirectory(Evidence);
        File.WriteAllText(Path.Combine(Evidence, "scene-setup.json"), JsonUtility.ToJson(new SetupReport {
            scene = ScenePath, sceneGuid = sceneGuid, roads = table.Graph.roads.Length, towers = slots.Count,
            animalKinds = 5, mechanisms = mechanismPoses.Count, waves = waves.rounds.Length,
            enemies = waves.rounds.Sum(x => x.groups.Sum(g => g.count)), geometrySignature = geometryBefore,
            roadGraphUnchanged = true, otherGeometryUnchanged = true, originalTowerPositionsUnchanged = true,
            originalMechanismPosesUnchanged = true, isolatedData = Data,
            towerCoverage = DescribeCoverage(table, slots.Values), penguinEyeDistance = EyeDistance(table)
        }, true));
        Debug.Log("LEVEL4_DEMO_SETUP_COMPLETE " + Path.GetFullPath(Path.Combine(Evidence, "scene-setup.json")));
    }

    public static void Validate()
    {
        EditorSceneManager.OpenScene(ScenePath);
        var table = Object.FindFirstObjectByType<TabletopLevel>();
        GameDataValidation.Validate(table.GetComponent<LevelContext>().definition, table.GetComponent<LevelContext>());
        Require(table.Graph.roads.Length == 17, "Original Level4 must retain 17 road segments");
        Require(table.GetComponentsInChildren<TowerSlotBinding>(true).Length == 5, "Expected five towers");
        Require(table.GetComponentsInChildren<TabletopMechanism>(true).Length == 3, "Expected three mechanisms");
        Require(table.GetComponent<Level4DemoProfile>() != null, "Demo marker missing");
        Require(table.GetComponentsInChildren<TabletopTowerPlacementLink>(true).Count(x => x.art != null && x.art.name == "Level4 electric rabbit") == 1, "Replacement rabbit duplicated or missing");
        Debug.Log("LEVEL4_DEMO_SCENE_VALIDATED");
    }

    // Explicit cleanup of the abandoned material experiment; original source assets are read only.
    public static void RestoreOriginalEnemyVisuals()
    {
        Require(!Application.isPlaying, "Restore authored visual references in Edit Mode");
        string[] keys = { "normal", "swarm", "runner", "armor", "elite" };
        string[] sources = { "Enemy_normal_普通兵.asset", "Enemy_swarm_小兵.asset", "Enemy_runner_快兵.asset", "Enemy_armor_装甲兵.asset", "Enemy_boss_精英.asset" };
        var baseline = File.ReadAllText(Path.Combine(Evidence, "before-hashes.json"));
        var cleanup = keys.Select(key => Data + "/View_" + key + ".asset").Concat(new[] { Data + "/EnemyVisuals" }).ToArray();
        foreach (string path in cleanup)
            Require(!baseline.Contains("\"" + path + "\"") && !baseline.Contains("\"" + path + ".meta\"") && !baseline.Contains("\"" + path + "/"), "Refusing to delete an asset present before this task: " + path);
        for (int i = 0; i < keys.Length; i++)
        {
            var enemy = Load<EnemyDefinition>(Data + "/Enemy_" + keys[i] + ".asset");
            enemy.visual = Load<EnemyDefinition>("Assets/_Game/Data/Enemies/" + sources[i]).visual;
            EditorUtility.SetDirty(enemy);
        }
        AssetDatabase.SaveAssets();
        foreach (string path in cleanup)
            if (AssetDatabase.LoadMainAssetAtPath(path) != null || AssetDatabase.IsValidFolder(path))
                Require(AssetDatabase.DeleteAsset(path), "Could not remove our abandoned visual copy: " + path);
        Debug.Log("LEVEL4_ORIGINAL_ENEMY_VISUALS_RESTORED");
    }

    static void ReplaceExitAnimal(TowerSlotBinding exit)
    {
        var link = exit.GetComponentInChildren<TabletopTowerPlacementLink>(true);
        if (link.art.name == "Level4 electric rabbit") { FitUprightRabbit(exit, link); return; }
        if (PrefabUtility.IsPartOfPrefabInstance(exit))
            PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(exit), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        var old = link.art;
        var oldBounds = BoundsOf(old.GetComponentsInChildren<Renderer>(true));
        var rabbit = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Chapter + "RabbitTower.fbx"), link.transform);
        rabbit.name = "Level4 electric rabbit";
        rabbit.transform.SetPositionAndRotation(old.position, exit.GetComponentInParent<TabletopLevel>().transform.rotation * modelRotation());
        var renderers = rabbit.GetComponentsInChildren<Renderer>(true);
        var material = Load<Material>(Chapter + "Rabbit.mat");
        foreach (var renderer in renderers) renderer.sharedMaterials = renderer.sharedMaterials.Select(x => material).ToArray();
        // Fit this one replacement to the existing animal envelope; the station and prototype geometry stay fixed.
        var bounds = BoundsOf(renderers);
        rabbit.transform.localScale *= oldBounds.size.y / Mathf.Max(.000001f, bounds.size.y);
        bounds = BoundsOf(renderers);
        rabbit.transform.position += new Vector3(oldBounds.center.x - bounds.center.x, oldBounds.min.y - bounds.min.y, oldBounds.center.z - bounds.center.z);
        var oldFollower = old.GetComponent<TabletopTowerArtFollower>();
        if (oldFollower != null)
        {
            var follower = rabbit.AddComponent<TabletopTowerArtFollower>();
            EditorUtility.CopySerialized(oldFollower, follower);
        }
        link.art = rabbit.transform;
        var target = exit.GetComponent<TabletopTarget>();
        Require(target != null, "Original animal selection target missing");
        target.renderers = renderers;
        target.outlineMeshes = renderers.Select(x => x is SkinnedMeshRenderer skin ? skin.sharedMesh : x.GetComponent<MeshFilter>()?.sharedMesh).ToArray();
        target.aimAnchor = rabbit.transform;
        var collider = rabbit.AddComponent<BoxCollider>();
        collider.isTrigger = true;
        var local = new Bounds(rabbit.transform.InverseTransformPoint(bounds.center), Vector3.zero);
        for (int i = 0; i < 8; i++) local.Encapsulate(rabbit.transform.InverseTransformPoint(bounds.center + Vector3.Scale(bounds.extents,
            new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
        collider.center = local.center;
        collider.size = local.size;
        rabbit.gameObject.layer = old.gameObject.layer;
        rabbit.AddComponent<TabletopHitProxy>().target = target;
        Object.DestroyImmediate(old.gameObject);
        link.stationLocalPosition = link.transform.localPosition;
        link.artLocalPosition = rabbit.transform.localPosition;
    }

    static Quaternion modelRotation() => Load<GameObject>(Chapter + "RabbitTower.fbx").transform.localRotation;

    public static void RepairRabbitPose()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var table = Object.FindFirstObjectByType<TabletopLevel>();
        var exit = table.GetComponentsInChildren<TowerSlotBinding>(true).Single(x => x.slotId == "slot.exit");
        var link = exit.GetComponentInChildren<TabletopTowerPlacementLink>(true);
        Require(link.art.name == "Level4 electric rabbit", "Install the existing rabbit before its pose repair");
        string geometry = GeometrySignature(table, link.art);
        var station = exit.transform.position;
        FitUprightRabbit(exit, link);
        Require(Vector3.Distance(station, exit.transform.position) < .000001f, "Rabbit station moved");
        Require(geometry == GeometrySignature(table, link.art), "Geometry outside the rabbit changed");
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("LEVEL4_RABBIT_UPRIGHT_REPAIRED");
    }

    static void FitUprightRabbit(TowerSlotBinding exit, TabletopTowerPlacementLink link)
    {
        var rabbit = link.art;
        var renderers = rabbit.GetComponentsInChildren<Renderer>(true);
        var before = BoundsOf(renderers);
        // The FBX's authored up axis is retained by the accepted Chapter1 importer. The
        // crocodile visual has an unrelated root rotation and must not supply this pose.
        rabbit.rotation = exit.GetComponentInParent<TabletopLevel>().transform.rotation * modelRotation();
        var bounds = BoundsOf(renderers);
        rabbit.localScale *= before.size.y / Mathf.Max(.000001f, bounds.size.y);
        bounds = BoundsOf(renderers);
        rabbit.position += new Vector3(before.center.x - bounds.center.x, before.min.y - bounds.min.y, before.center.z - bounds.center.z);
        var collider = rabbit.GetComponent<BoxCollider>();
        if (collider != null)
        {
            bounds = BoundsOf(renderers);
            var local = new Bounds(rabbit.InverseTransformPoint(bounds.center), Vector3.zero);
            for (int i = 0; i < 8; i++) local.Encapsulate(rabbit.InverseTransformPoint(bounds.center + Vector3.Scale(bounds.extents,
                new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            collider.center = local.center;
            collider.size = local.size;
        }
        link.stationLocalPosition = link.transform.localPosition;
        link.artLocalPosition = rabbit.localPosition;
    }

    static EnemyDefinition Enemy(string key, string label, string source, CombatElement element, float health, float speed, float armor, int gold, int leak)
    {
        var enemy = Copy(Load<EnemyDefinition>("Assets/_Game/Data/Enemies/" + source), "Enemy_" + key + ".asset", "level4.demo.enemy." + key, label);
        enemy.stats.element = element;
        enemy.stats.health = health;
        enemy.stats.speed = speed;
        enemy.stats.armorRatio = armor;
        enemy.stats.killGold = gold;
        enemy.stats.leakDamage = leak;
        enemy.stats.bodyRadius = key == "swarm" ? .17f : key == "elite" ? .34f : .22f;
        enemy.stats.capacityUnits = key == "elite" ? 6 : key == "armor" ? 2 : 1;
        enemy.stats.isBoss = key == "elite";
        enemy.stats.floorId = 0;
        return enemy;
    }
    static SpawnGroup Group(EnemyDefinition enemy, int count, float start, float gap) => new SpawnGroup {
        displayName = enemy.displayName + " × " + count, enemy = new EnemySelection { definition = enemy },
        spawnPointId = "spawn.entry", count = count, startAtSeconds = start, gapSeconds = gap
    };
    static WaveRound Round(int number, string title, string purpose, int reward, params SpawnGroup[] groups) => new WaveRound {
        id = "level4.demo.wave." + number.ToString("D2"), displayName = title, purpose = purpose, clearGold = reward, groups = groups
    };
    static UpgradeNode Node(int index) => new UpgradeNode {
        id = "level_" + (index + 1), displayName = "Lv." + (index + 1), parentId = index == 0 ? "" : "level_" + index, cost = index == 0 ? 0 : index == 1 ? 100 : 150
    };
    static T Copy<T>(T source, string filename, string id, string label) where T : NamedDataAsset
    {
        Require(source != null, "Missing source for " + filename);
        string path = Data + "/" + filename;
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) { asset = Object.Instantiate(source); AssetDatabase.CreateAsset(asset, path); }
        else EditorUtility.CopySerialized(source, asset);
        asset.name = Path.GetFileNameWithoutExtension(filename);
        asset.id = id;
        asset.displayName = label;
        asset.description = "Level4参赛演示独立配置；基础参数来自战斗说明40版，波次与生命为本图调试值。";
        return asset;
    }
    static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        Require(asset != null, "Missing asset: " + path);
        return asset;
    }
    static T Add<T>(GameObject go) where T : Component => go.GetComponent<T>() ?? go.AddComponent<T>();
    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int index = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, index));
        AssetDatabase.CreateFolder(path.Substring(0, index), path.Substring(index + 1));
    }
    static Bounds BoundsOf(Renderer[] renderers)
    {
        Require(renderers.Length > 0, "Animal has no renderer");
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }
    static string PathOf(Transform item, Transform root) => item == root ? "" : PathOf(item.parent, root) + "/" + item.name;
    static string GeometrySignature(TabletopLevel table, Transform excludedAnimal)
    {
        var rows = new List<string>();
        foreach (var renderer in table.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.transform == excludedAnimal || renderer.transform.IsChildOf(excludedAnimal)) continue;
            if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;
            var mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh : renderer.GetComponent<MeshFilter>()?.sharedMesh;
            rows.Add(PathOf(renderer.transform, table.transform) + "|" + renderer.transform.localToWorldMatrix.ToString("F6") + "|" +
                AssetDatabase.GetAssetPath(mesh) + "|" + (mesh != null ? mesh.name : "") + "|" +
                string.Join(";", renderer.sharedMaterials.Select(AssetDatabase.GetAssetPath)) + "|" + renderer.enabled);
        }
        rows.Sort(StringComparer.Ordinal);
        using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n", rows)))).Replace("-", "").ToLowerInvariant();
    }
    static string[] DescribeCoverage(TabletopLevel table, IEnumerable<TowerSlotBinding> slots)
    {
        return slots.Select(slot => {
            var shoot = slot.GetComponent<TurretShoot>();
            var laser = slot.GetComponent<TurretLazer>();
            var p = table.transform.InverseTransformPoint(slot.transform.position);
            return slot.slotId + " @ " + p.ToString("F3") + (shoot != null ? " range=" + shoot.range + " vertical=" + shoot.verticalRange : laser != null ? " beam=" + table.transform.InverseTransformPoint(laser.beacon_0.position).ToString("F3") + " -> " + table.transform.InverseTransformPoint(laser.beacon_1.position).ToString("F3") : " fixed straight rolling attack");
        }).ToArray();
    }
    static float EyeDistance(TabletopLevel table)
    {
        var laser = table.GetComponentsInChildren<TurretLazer>(true).Single();
        return Vector3.Distance(laser.beacon_0.position, laser.beacon_1.position) / table.transform.lossyScale.x;
    }
    static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    [Serializable] sealed class SetupReport
    {
        public string scene, sceneGuid, geometrySignature, isolatedData;
        public int roads, towers, animalKinds, mechanisms, waves, enemies;
        public bool roadGraphUnchanged, otherGeometryUnchanged, originalTowerPositionsUnchanged, originalMechanismPosesUnchanged;
        public string[] towerCoverage;
        public float penguinEyeDistance;
    }
}
