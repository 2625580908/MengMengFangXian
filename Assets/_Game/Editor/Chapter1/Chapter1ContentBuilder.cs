// Agent-only authoring entry points: no MenuItem. Run explicitly through -executeMethod.
using System;
using System.IO;
using System.Linq;
using CuteDefense.Chapter1;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Object = UnityEngine.Object;

namespace CuteDefense.EditorChapter1
{
    public static partial class Chapter1ContentBuilder
    {
        public const string DataRoot = "Assets/_Game/Data/Chapter1";
        public const string SceneRoot = "Assets/_Game/Scenes/PlayableLevels/";
        const string SourceScene = SceneRoot + "Level_4.unity";
        const string StartScene = "Assets/_Game/Scenes/START.unity";
        static readonly string[] Titles = { "升级初试", "单群分工", "光束与冻结", "半血收尾", "首领路线" };
        static readonly string[] EnemyNames = { "焰脊兵", "火星小怪", "风鳍小怪", "风梭", "水纹兵", "风冠巨兽" };
        static Font Font => AssetDatabase.LoadAssetAtPath<Font>("Assets/_Game/Art/LegacyImported/UI/站酷仓耳渔阳体-W03.ttf");
        static T Asset<T>(string file, string id, string title) where T : NamedDataAsset
        {
            string path = DataRoot + "/" + file + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) { asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, path); }
            asset.id = "chapter1." + id; asset.displayName = title;
            asset.description = "第一章候选白盒；主2191/战斗40/敌人14/关卡74。新M1几何需运行重算，历史模拟不是本场景验收。";
            EditorUtility.SetDirty(asset); return asset;
        }
        static UpgradeNode Node(int i) => new UpgradeNode { id = "level_" + (i + 1), displayName = "Lv" + (i + 1), parentId = i == 0 ? "" : "level_" + i, cost = i == 0 ? 0 : i == 1 ? 100 : 150 };
        public static void BuildAll()
        {
            RequireCleanEditor();
            Directory.CreateDirectory(DataRoot);
            AssetDatabase.Refresh();
            ImportRabbit();
            CreateData();
            for (int level = 1; level <= 5; level++) BuildLevel(level);
            BuildStartMenu();
            var keep = EditorBuildSettings.scenes.Where(x => x.path != StartScene && !Enumerable.Range(1, 5).Any(i => x.path == ScenePath(i)))
                .Select(x => new EditorBuildSettingsScene(x.path, false));
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(StartScene, true) }
                .Concat(Enumerable.Range(1, 5).Select(i => new EditorBuildSettingsScene(ScenePath(i), true))).Concat(keep).ToArray();
            AssetDatabase.SaveAssets();
            ValidateAll();
            Debug.Log("[MVP-CONTENT-01] 五关候选数据/白盒/START章节菜单生成完毕；运行与双输入设备验收尚未执行。");
        }
        static void RequireCleanEditor()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("必须在编辑态运行");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("有未保存场景，停止生成以保留现有工作");
        }
        public static string ScenePath(int level) => SceneRoot + Chapter1Progress.SceneName(level) + ".unity";
        static LevelDefinition Definition(int level) => AssetDatabase.LoadAssetAtPath<LevelDefinition>(DataRoot + "/Level_" + level + ".asset");
        static TowerDefinition Tower(string key) => AssetDatabase.LoadAssetAtPath<TowerDefinition>(DataRoot + "/Tower_" + key + ".asset");
        static void CreateData()
        {
            var rules = Asset<CombatRules>("Rules", "rules", "第一章全额退款规则"); rules.refundRatio = 1;
            var presentation = Asset<LevelPresentation>("Presentation", "presentation", "复用Level4对象池效果");
            var source = AssetDatabase.LoadAssetAtPath<LevelDefinition>("Assets/_Game/Data/Levels/Sandbox/Level4/Level4_森林水庭测试关.asset");
            if (source == null) throw new InvalidOperationException("缺少Level4数据基线");
            presentation.effects = source.presentation.effects; presentation.makeSpawnedUnlit = true;
            CreateDirect("Crocodile", "鳄鱼", CombatElement.Water, Chapter1TowerSpecial.Crocodile, 3.5f, 1.5f, new[] { 48f, 64f, 84f });
            CreateDirect("Rabbit", "电耳兔", CombatElement.Electric, Chapter1TowerSpecial.ElectricRabbit, 3f, 1.2f, new[] { 24f, 32f, 42f });
            var octopus = Asset<SplashTowerDefinition>("Tower_Octopus", "tower.octopus", "章鱼");
            octopus.element = CombatElement.Water; octopus.special = Chapter1TowerSpecial.Octopus; octopus.range = 3.5f; octopus.verticalRange = 1.5f;
            octopus.levels = new[] { 16f, 20.8f, 25.6f }.Select((d, i) => new SplashStage { node = Node(i), damage = d, cooldown = 2, radius = 1.3f, maxTargets = 1 }).ToArray();
            var penguin = Asset<BeamTowerDefinition>("Tower_Penguin", "tower.penguin", "双企鹅");
            penguin.element = CombatElement.Ice; penguin.special = Chapter1TowerSpecial.Penguin; penguin.detectionRadius = .3f;
            penguin.checkingInterval = .2f; penguin.attackSeconds = 1.6f; penguin.dizzySeconds = 2.4f; penguin.burnTriggerSeconds = .8f;
            penguin.levels = new[] { 10f, 13f, 16f }.Select((d, i) => new BeamStage { node = Node(i), directDamage = d, burnDamage = 0, burnDuration = 1 }).ToArray();
            var enemies = new EnemyDefinition[6];
            string[] sourceKeys = { "normal_普通兵", "swarm_小兵", "swarm_小兵", "runner_快兵", "normal_普通兵", "normal_普通兵" };
            float[] health = { 100, 35, 35, 80, 100, 700 }, speed = { 1, 1.2f, 1.2f, 1.6f, 1, .55f }, radii = { .3f, .18f, .18f, .22f, .3f, .65f };
            var elements = new[] { CombatElement.Fire, CombatElement.Fire, CombatElement.Wind, CombatElement.Wind, CombatElement.Water, CombatElement.Wind };
            for (int i = 0; i < enemies.Length; i++)
            {
                var basis = AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/_Game/Data/Enemies/Enemy_" + sourceKeys[i] + ".asset");
                var enemy = Asset<EnemyDefinition>("Enemy_" + i, "enemy." + i, EnemyNames[i]);
                enemy.visual = CreateEnemyVisual(i, basis.visual);
                enemy.stats = new EnemyStats { health = health[i], speed = speed[i], bodyRadius = radii[i], capacityUnits = i == 5 ? 6 : 1,
                    leakDamage = i == 5 ? 8 : 1, killGold = i == 5 ? 0 : i == 1 || i == 2 ? 1 : 2, element = elements[i], isBoss = i == 5,
                    armorRatio = 0, floorId = 0, hoverHeight = .3f, sizeMultiplier = 1 };
                enemies[i] = enemy;
            }
            var m1 = Asset<MechanismDefinition>("Mechanism_M1", "mechanism.m1", "M1端点旋转桥");
            m1.kind = MechanismKind.Rotor; m1.animationSeconds = .6f; m1.cooldownSeconds = 4;
            var m5 = Asset<MechanismDefinition>("Mechanism_M5", "mechanism.m5", "M5有限暂存闸");
            m5.kind = MechanismKind.Slide; m5.animationSeconds = .1f; m5.cooldownSeconds = 8;
            var rounds = CandidateRounds(enemies);
            for (int i = 1; i <= 5; i++)
            {
                var waves = Asset<WaveSchedule>("Waves_" + i, "waves." + i, "1-" + i + "候选波次"); waves.rounds = rounds[i - 1];
                var deployment = Asset<LevelDeployment>("Deployment_" + i, "deployment." + i, "1-" + i + "固定部署");
                deployment.towers = Slots(i).Select(x => new TowerAssignment { slotId = x.id, displayName = x.title, initialNodeId = "level_1", tower = new TowerSelection { definition = Tower(x.kind) } }).ToArray();
                deployment.mechanisms = i == 3 ? new[] { Assignment("m1", m1), Assignment("m5", m5) } : new[] { Assignment("m1", m1) };
                var level = Asset<LevelDefinition>("Level_" + i, "level." + i, "1-" + i + " " + Titles[i - 1]);
                level.startMoney = 120; level.startLives = 8; level.enemySpeedScale = 1; level.rules = rules;
                level.waves = waves; level.deployment = deployment; level.presentation = presentation;
                GameDataValidation.Validate(level);
            }
            AssetDatabase.SaveAssets();
        }
        static MechanismAssignment Assignment(string id, MechanismDefinition value) => new MechanismAssignment { instanceId = id, displayName = value.displayName, definition = value };
        static void CreateDirect(string key, string title, CombatElement element, Chapter1TowerSpecial special, float range, float interval, float[] damage)
        {
            var tower = Asset<DirectTowerDefinition>("Tower_" + key, "tower." + key.ToLowerInvariant(), title);
            tower.element = element; tower.special = special; tower.range = range; tower.verticalRange = 1.5f;
            tower.levels = damage.Select((d, i) => new DirectStage { node = Node(i), damage = d, cooldown = interval }).ToArray();
        }
        struct Slot { public string id, title, kind; public Vector3 position; }
        static Slot S(string route, string kind, float x, float z) => new Slot { id = route + "." + kind.ToLowerInvariant(), title = route + "路" + (kind == "Crocodile" ? "鳄鱼" : kind == "Octopus" ? "章鱼" : kind == "Penguin" ? "双企鹅" : "电耳兔"), kind = kind, position = new Vector3(x, 0, z) };
        static Slot[] Slots(int level)
        {
            switch (level)
            {
                case 1: return new[] { S("A", "Crocodile", 4, -6) };
                case 2: return new[] { S("A", "Octopus", .5f, -6), S("B", "Crocodile", 4, 6) };
                case 3: return new[] { S("A", "Octopus", .5f, -6), S("B", "Penguin", -4.75f, 5), S("B", "Crocodile", 6.8f, 3.5f) };
                case 4: return new[] { S("A", "Octopus", .5f, -6), S("A", "Penguin", -2.75f, -5), S("B", "Crocodile", 2, 6), S("B", "Rabbit", 6.5f, 3.5f) };
                default: return new[] { S("A", "Octopus", .5f, -6), S("A", "Crocodile", 4, -6), S("B", "Penguin", -4.75f, 5), S("B", "Rabbit", 6.5f, 3.5f) };
            }
        }
        static WaveRound[][] CandidateRounds(EnemyDefinition[] enemies)
        {
            SpawnGroup G(int enemy, int count, float gap, float at = 0) => new SpawnGroup { enemy = new EnemySelection { definition = enemies[enemy] }, displayName = EnemyNames[enemy], spawnPointId = "spawn.entry", count = count, gapSeconds = gap, startAtSeconds = at };
            WaveRound R(params SpawnGroup[] groups) => new WaveRound { groups = groups };
            var all = new[] {
                new[] { R(G(0,3,3)), R(G(0,5,2)), R(G(0,8,1.5f)) },
                new[] { R(G(1,6,.8f)), R(G(0,4,2)), R(G(1,16,.45f)), R(G(0,6,1.8f),G(1,16,.45f,18)) },
                new[] { R(G(2,4,.4f)), R(G(1,16,.5f)), R(G(2,20,.45f)), R(G(3,8,1.1f)), R(G(1,16,.45f),G(2,20,.45f,20),G(3,4,1.1f,38)) },
                new[] { R(G(4,4,2)), R(G(4,8,.6f)), R(G(0,10,1)), R(G(2,12,.5f),G(4,6,1.2f,16)), R(G(0,10,.7f),G(4,12,.9f,20)) },
                new[] { R(G(0,10,1.5f)), R(G(1,30,.5f)), R(G(2,20,.5f),G(3,5,1.8f,20)), R(G(4,15,1.8f)), R(G(0,10,.7f),G(4,10,1.2f,20)), R(G(5,1,1),G(1,20,.5f,12)) }
            };
            for (int i = 0; i < all.Length; i++) for (int j = 0; j < all[i].Length; j++)
            {
                var round = all[i][j]; round.id = "chapter1." + (i + 1) + ".wave." + (j + 1); round.displayName = "第" + (j + 1) + "波";
                round.purpose = Chapter1UI.Lesson(i + 1); round.clearGold = j == all[i].Length - 1 ? 0 : 25; all[i][j] = round;
            }
            return all;
        }
        static UnitVisualProfile CreateEnemyVisual(int index, UnitVisualProfile basis)
        {
            float[] radius = { .3f, .18f, .18f, .22f, .3f, .65f };
            Color[] colors = { new Color(1,.3f,.18f), new Color(1,.4f,.3f), new Color(.35f,.95f,.7f), new Color(.2f,.8f,.55f), new Color(.2f,.55f,1), new Color(.35f,1,.65f) };
            string prefabPath = DataRoot + "/EnemyVisual_" + index + ".prefab";
            var instance = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(basis.prefab));
            try
            {
                instance.name = "Chapter1_" + EnemyNames[index];
                var renderers = instance.GetComponentsInChildren<Renderer>(true).Where(x => x is MeshRenderer || x is SkinnedMeshRenderer).ToArray();
                var bounds = new Bounds(); bool first = true;
                foreach (var renderer in renderers)
                {
                    if (first) { bounds = renderer.bounds; first = false; } else bounds.Encapsulate(renderer.bounds);
                    renderer.sharedMaterials = renderer.sharedMaterials.Select((material, slot) =>
                    {
                        if (material == null) return material;
                        string path;
                        // Stable asset name across editor sessions comes from the source GUID/local ID.
                        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(material, out string guid, out long localId);
                        path = DataRoot + "/EnemyMaterial_" + index + "_" + guid + "_" + localId + ".mat";
                        var tinted = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (tinted == null) { tinted = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(tinted, path); }
                        tinted.SetColor("_BaseColor", colors[index]);
                        if (material.HasProperty("_BaseMap")) tinted.SetTexture("_BaseMap", material.GetTexture("_BaseMap"));
                        else if (material.HasProperty("_MainTex")) tinted.SetTexture("_BaseMap", material.GetTexture("_MainTex"));
                        EditorUtility.SetDirty(tinted); return tinted;
                    }).ToArray();
                }
                float extent = Mathf.Max(bounds.extents.x, bounds.extents.z);
                if (extent <= 0) throw new InvalidOperationException("敌人模型无有效几何");
                instance.transform.localScale *= radius[index] / extent;
                PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(instance); }
            var view = Asset<UnitVisualProfile>("EnemyView_" + index, "visual.enemy." + index, EnemyNames[index] + "复用模型白盒");
            view.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath); view.icon = basis.icon;
            return view;
        }
        static void ImportRabbit()
        {
            string source = Path.GetFullPath("../../MengMengFangXian-main/Game Assets/ArtSource/AnimalTowerExpansion_20261014/remaining_ai/delivery/RabbitTower");
            foreach (string name in new[] { "RabbitTower.fbx", "RabbitTower_BaseColor.png" })
            {
                string target = DataRoot + "/" + name;
                if (!File.Exists(target))
                {
                    if (!File.Exists(Path.Combine(source, name))) throw new FileNotFoundException("缺少已交付电耳兔模型，停止生成，勿冒充美术完成", Path.Combine(source, name));
                    File.Copy(Path.Combine(source, name), target);
                }
                AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceSynchronousImport);
            }
            string materialPath = DataRoot + "/Rabbit.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null) { material = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(material, materialPath); }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(DataRoot + "/RabbitTower_BaseColor.png"));
            material.SetColor("_BaseColor", Color.white); EditorUtility.SetDirty(material);
        }
        static void BuildLevel(int levelIndex)
        {
            var scene = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
            var old = Object.FindAnyObjectByType<TabletopLevel>();
            if (old == null) throw new InvalidOperationException("Level4没有TabletopLevel");
            var templates = old.GetComponentsInChildren<TowerSlotBinding>(true);
            var croc = templates.First(x => x.Preview().Special == Chapter1TowerSpecial.Crocodile || x.slotId == "slot.exit");
            var octopus = templates.Single(x => x.slotId == "slot.octopus");
            var penguin = templates.Single(x => x.slotId == "slot.penguins");
            var table = new GameObject("Chapter1 Board · 1-" + levelIndex).AddComponent<TabletopLevel>();
            table.transform.position = new Vector3(0, .8f, 1); table.transform.localScale = Vector3.one * .064f;
            table.referenceYaw = 0; table.contentCenterHeight = .05f; table.bottom = -.02f;
            table.poolRoot = Child(table.transform, "PooledPrefabs");
            var context = table.gameObject.AddComponent<LevelContext>(); context.definition = Definition(levelIndex);
            table.gameObject.AddComponent<TabletopRangePreview>();
            var board = Cube(table.transform, "Board · drag rim to move, two hands to rotate/scale", new Vector3(0, -.16f, 0), new Vector3(15, .2f, 14), Material("Board", new Color(.13f,.2f,.19f)));
            var handle = board.AddComponent<TabletopHandle>(); handle.surface = board.GetComponent<Renderer>();
            table.manipulation = table.gameObject.AddComponent<TabletopManipulation>(); table.manipulation.handle = handle;
            var slots = Slots(levelIndex);
            foreach (var slot in slots)
            {
                var template = slot.kind == "Octopus" ? octopus : slot.kind == "Penguin" ? penguin : croc;
                var clone = Object.Instantiate(template.gameObject, table.transform, false);
                if (PrefabUtility.IsPartOfPrefabInstance(clone)) PrefabUtility.UnpackPrefabInstance(clone, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                clone.name = slot.title; clone.SetActive(true);
                clone.transform.localPosition = slot.position; clone.transform.localRotation = Quaternion.identity; clone.transform.localScale = Vector3.one;
                var binding = clone.GetComponent<TowerSlotBinding>(); binding.slotId = slot.id; binding.displayName = slot.title;
                clone.GetComponent<TurretLevel>().currentLevel = 1;
                ConfigureTowerVisual(clone, slot.kind);
            }
            foreach (var legacy in Object.FindObjectsByType<ButtonMaster>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(legacy);
            foreach (var legacy in Object.FindObjectsByType<TurretUpgrade>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(legacy);
            foreach (var legacy in Object.FindObjectsByType<RoundSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(legacy.gameObject);
            Object.DestroyImmediate(old.gameObject);
            ConfigureRoads(table, levelIndex);
            var spawn = Child(table.transform, "Start"); spawn.localPosition = new Vector3(-5,0,0);
            var spawnBinding = spawn.gameObject.AddComponent<SpawnPointBinding>(); spawnBinding.spawnPointId = "spawn.entry"; spawnBinding.displayName = "公共入口"; spawnBinding.roadIndex = 0;
            var spawner = spawn.gameObject.AddComponent<RoundSpawner>(); spawner.startPoint = spawn; spawner.poolManager = Object.FindAnyObjectByType<PoolManager>();
            var serialized = new SerializedObject(spawner); serialized.FindProperty("usesConfiguredData").boolValue = true; serialized.ApplyModifiedPropertiesWithoutUndo();
            var manager = Object.FindAnyObjectByType<StatusManager>(); manager.roundSpawners = new System.Collections.Generic.List<RoundSpawner> { spawner };
            CreateGameUI(table, levelIndex);
            GameDataValidation.Validate(context.definition, context);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene, ScenePath(levelIndex));
        }
        static void ConfigureTowerVisual(GameObject tower, string kind)
        {
            var followers = tower.GetComponentsInChildren<TabletopTowerArtFollower>(true);
            foreach (var link in tower.GetComponentsInChildren<TabletopTowerPlacementLink>(true)) Object.DestroyImmediate(link);
            foreach (var renderer in tower.GetComponentsInChildren<Renderer>(true))
                if (!(renderer is ParticleSystemRenderer) && !(renderer is LineRenderer)) renderer.enabled = followers.Any(f => renderer.transform.IsChildOf(f.transform));
            foreach (var collider in tower.GetComponentsInChildren<Collider>(true)) collider.enabled = collider.gameObject == tower && collider.isTrigger;
            foreach (var proxy in tower.GetComponentsInChildren<TabletopHitProxy>(true)) Object.DestroyImmediate(proxy);
            var target = tower.GetComponent<TabletopTarget>();
            if (target == null) target = tower.AddComponent<TabletopTarget>();
            target.id = -1;
            if (kind == "Rabbit")
            {
                foreach (var follower in followers) Object.DestroyImmediate(follower.gameObject);
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(DataRoot + "/RabbitTower.fbx"), tower.transform);
                visual.name = "电耳兔 · 历史已交付模型";
                var material = AssetDatabase.LoadAssetAtPath<Material>(DataRoot + "/Rabbit.mat");
                foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true)) renderer.sharedMaterials = renderer.sharedMaterials.Select(x => material).ToArray();
                NormalizeVisual(visual.transform, tower.transform, 1.25f);
                tower.GetComponent<TurretShoot>().myAnim = null;
            }
            else
            {
                for (int i = 0; i < followers.Length; i++)
                {
                    var visual = followers[i].transform;
                    visual.SetParent(tower.transform, true);
                    visual.localPosition = kind == "Penguin" && i > 0 ? new Vector3(4,0,0) : Vector3.zero;
                    NormalizeVisual(visual, tower.transform, 1.1f, kind == "Penguin" && i > 0 ? 4 : 0);
                }
            }
            target.renderers = tower.GetComponentsInChildren<Renderer>(true).Where(x => x.enabled && !(x is ParticleSystemRenderer) && !(x is LineRenderer)).ToArray();
            target.outlineMeshes = Array.Empty<Mesh>();
            var hit = Child(tower.transform, "MR 3cm hit target"); hit.localPosition = new Vector3(0,.55f,0); hit.gameObject.layer = LayerMask.NameToLayer("Turret");
            var box = hit.gameObject.AddComponent<BoxCollider>(); box.size = new Vector3(.8f,1.1f,.8f);
            hit.gameObject.AddComponent<TabletopHitProxy>().target = target; target.aimAnchor = hit;
            var shoot = tower.GetComponent<TurretShoot>();
            if (shoot != null)
            {
                var point = Child(tower.transform, "Chapter1 fire point"); point.localPosition = new Vector3(0,.4f,0); shoot.firePoint = point; shoot.animationGap = .2f;
            }
            var laser = tower.GetComponent<TurretLazer>();
            if (laser != null)
            {
                laser.beacon_0 = Child(tower.transform, "Chapter1 beam start"); laser.beacon_0.localPosition = new Vector3(0,.3f,0);
                laser.beacon_1 = Child(tower.transform, "Chapter1 beam end"); laser.beacon_1.localPosition = new Vector3(4,.3f,0);
                laser.id = -1; laser.floorId = 0;
            }
        }
        static void NormalizeVisual(Transform visual, Transform tower, float height, float x = 0)
        {
            var renderers = visual.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("模型没有Renderer：" + visual.name);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            float scale = height / (bounds.size.y / tower.lossyScale.y);
            visual.localScale *= scale;
            bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            var center = tower.InverseTransformPoint(bounds.center);
            var bottom = tower.InverseTransformPoint(new Vector3(bounds.center.x,bounds.min.y,bounds.center.z));
            visual.localPosition += new Vector3(x - center.x, .05f - bottom.y, -center.z);
        }
        static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name).transform; child.SetParent(parent, false); return child;
        }
        static Material Material(string name, Color color)
        {
            string path = DataRoot + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(material,path); }
            material.SetColor("_BaseColor", color); EditorUtility.SetDirty(material); return material;
        }
        static GameObject Cube(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); cube.name = name; cube.transform.SetParent(parent,false);
            cube.transform.localPosition = position; cube.transform.localScale = size; cube.GetComponent<Renderer>().sharedMaterial = material; return cube;
        }
        static void CreateGameUI(TabletopLevel table, int levelIndex)
        {
            var uiRoot = Child(table.transform, "Chapter1 UI");
            var ui = uiRoot.gameObject.AddComponent<Chapter1UI>(); ui.levelIndex = levelIndex;
            var canvas = Canvas(uiRoot, new Vector2(1040,1160));
            PlaceGamePanel(canvas);
            ui.title = Label(canvas.transform,"Title", "森林遗迹", 0,530,1000,46,32);
            ui.status = Label(canvas.transform,"Status", "准备", 0,480,1000,44,23);
            ui.tutorial = Label(canvas.transform,"Tutorial", Chapter1UI.Lesson(levelIndex), 0,405,990,100,22);
            ui.preview = Label(canvas.transform,"Preview", "下一波", -250,265,480,160,22);
            ui.mechanisms = Label(canvas.transform,"Mechanisms", "机关状态", 250,265,480,160,22);
            ui.towers = table.GetComponentsInChildren<TowerSlotBinding>(true);
            ui.upgrades = new Button[ui.towers.Length]; ui.refunds = new Button[ui.towers.Length]; ui.towerLabels = new Text[ui.towers.Length];
            for (int i = 0; i < ui.towers.Length; i++)
            {
                float y = 100 - i * 100;
                ui.towerLabels[i] = Label(canvas.transform,"Tower " + i,ui.towers[i].displayName, -150,y,680,84,21);
                ui.upgrades[i] = Button(canvas.transform,"升级",290,y + 20,150,42);
                ui.refunds[i] = Button(canvas.transform,"退一级",290,y - 28,150,42);
            }
            ui.mechanismBindings = table.GetComponentsInChildren<TabletopMechanism>(true);
            ui.operations = new Button[ui.mechanismBindings.Length];
            for (int i = 0; i < ui.operations.Length; i++)
                ui.operations[i] = Button(canvas.transform,ui.mechanismBindings[i].chapterOneKind == ChapterOneMechanismKind.M1 ? "M1 切换A/B" : "M5 提前放行",-245 + i * 360,-340,320,55);
            ui.startWave = Button(canvas.transform,"开始下一波",-330,-420,300,60);
            ui.pause = Button(canvas.transform,"暂停",0,-420,300,60);
            ui.restart = Button(canvas.transform,"重开本关",330,-420,300,60);
            ui.back = Button(canvas.transform,"返回选关",-170,-490,300,60);
            ui.next = Button(canvas.transform,"下一关",170,-490,300,60); ui.next.gameObject.SetActive(false);
            ui.result = Label(canvas.transform,"Result", "",0,-550,1000,50,25);
            ApplyGameUIClarity(ui,canvas);
            var worldUI = uiRoot.gameObject.AddComponent<DemoWorldUI>(); worldUI.panels = new[] { canvas }; worldUI.modalPanels = Array.Empty<Canvas>();
        }
        static void PlaceGamePanel(Canvas canvas)
        {
            canvas.transform.localPosition = new Vector3(15,2,0);
            canvas.transform.localRotation = Quaternion.Euler(15,35,0);
            canvas.transform.localScale = Vector3.one * .0125f;
        }
        static void ApplyGameUIClarity(Chapter1UI ui, Canvas canvas)
        {
            var legendTransform = canvas.transform.Find("Route legend");
            var legend = legendTransform != null ? legendTransform.GetComponent<Text>() : Label(canvas.transform,"Route legend","",0,165,1000,36,23);
            legend.text = ui.levelIndex == 1 ? "道路图例：A路青色 · 本关仅开放A路" : "道路图例：A路青色 · B路蓝色";
            if (ui.levelIndex != 1) return;
            ui.mechanisms.text = "M1 · 本关固定A路（不可切换）";
            for (int i = 0; i < ui.mechanismBindings.Length; i++)
                if (ui.mechanismBindings[i].chapterOneKind == ChapterOneMechanismKind.M1)
                {
                    ui.operations[i].interactable = false;
                    ui.operations[i].GetComponentInChildren<Text>(true).text = "本关固定A路";
                }
        }
        // Patches only chapter UI transforms/text. Does not regenerate boards/data, touch START or edit XR objects.
        public static void PatchGeneratedUI()
        {
            RequireCleanEditor();
            for (int level = 1; level <= 5; level++)
            {
                var scene = EditorSceneManager.OpenScene(ScenePath(level),OpenSceneMode.Single);
                var table = Object.FindAnyObjectByType<TabletopLevel>();
                Require(table != null,"章节桌面缺失：" + level);
                var ui = table.GetComponentInChildren<Chapter1UI>(true);
                Require(ui != null && !ui.mainMenu && ui.levelIndex == level,"章节UI绑定缺失：" + level);
                var canvas = ui.GetComponentInChildren<Canvas>(true);
                Require(canvas != null,"章节Canvas缺失：" + level);
                PlaceGamePanel(canvas);
                ApplyGameUIClarity(ui,canvas);
                CheckPanelOutsideBoard(ui,table);
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene),"章节UI保存失败：" + level);
            }
            Debug.Log("[MVP-CONTENT-01] PatchGeneratedUI PASS: five chapter side panels/route legends/fixed-A text saved; START, boards, data and XR objects were not edited. Visual/input verification still required.");
        }
        // Only replaces the generated menu and disables the previous menu UI. XR objects/providers are untouched.
        public static void BuildStartMenu()
        {
            var scene = EditorSceneManager.OpenScene(StartScene, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects()) if (root.name == "Chapter1 Menu") Object.DestroyImmediate(root);
            foreach (var old in Object.FindObjectsByType<StartUI>(FindObjectsInactive.Include, FindObjectsSortMode.None)) old.enabled = false;
            foreach (var old in Object.FindObjectsByType<DemoWorldUI>(FindObjectsInactive.Include, FindObjectsSortMode.None)) old.gameObject.SetActive(false);
            var rootUI = new GameObject("Chapter1 Menu");
            var ui = rootUI.AddComponent<Chapter1UI>(); ui.mainMenu = true;
            var canvas = Canvas(rootUI.transform,new Vector2(920,760));
            canvas.transform.localScale = Vector3.one * .001f;
            rootUI.transform.position = new Vector3(0,1.3f,1.15f);
            ui.title = Label(canvas.transform,"Title","萌萌防线 · 第一章 森林遗迹",0,320,880,70,36);
            ui.status = Label(canvas.transform,"Progress","第一章进度",0,255,880,50,26);
            ui.levels = Enumerable.Range(1,5).Select(i => Button(canvas.transform,"1-" + i + " · " + Titles[i - 1],0,175 - (i - 1) * 82,760,65)).ToArray();
            Label(canvas.transform,"Input hint","使用手柄射线或手势指针选择 · 已通关关卡可重玩",0,-270,880,65,23);
            var worldUI = rootUI.AddComponent<DemoWorldUI>(); worldUI.mainMenu = true; worldUI.panels = new[] { canvas }; worldUI.modalPanels = Array.Empty<Canvas>();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }
        static Canvas Canvas(Transform parent, Vector2 size)
        {
            var go = new GameObject("Panel",typeof(RectTransform),typeof(Canvas),typeof(CanvasGroup),typeof(GraphicRaycaster),typeof(TrackedDeviceGraphicRaycaster));
            go.transform.SetParent(parent,false);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)go.transform; rect.sizeDelta = size;
            var background = new GameObject("Background",typeof(RectTransform),typeof(Image)); background.transform.SetParent(go.transform,false);
            var bg = (RectTransform)background.transform; bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one; bg.offsetMin = bg.offsetMax = Vector2.zero;
            var image = background.GetComponent<Image>(); image.color = new Color(.035f,.075f,.09f,.96f); image.raycastTarget = false;
            return canvas;
        }
        static Text Label(Transform parent, string name, string value, float x, float y, float width, float height, int size)
        {
            var go = new GameObject(name,typeof(RectTransform),typeof(Text)); go.transform.SetParent(parent,false);
            var rect = (RectTransform)go.transform; rect.sizeDelta = new Vector2(width,height); rect.anchoredPosition = new Vector2(x,y);
            var label = go.GetComponent<Text>(); label.font = Font; label.fontSize = size; label.color = Color.white; label.text = value;
            label.alignment = TextAnchor.MiddleLeft; label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate; label.raycastTarget = false;
            return label;
        }
        static Button Button(Transform parent, string title, float x, float y, float width, float height)
        {
            var go = new GameObject(title,typeof(RectTransform),typeof(Image),typeof(Button)); go.transform.SetParent(parent,false);
            var rect = (RectTransform)go.transform; rect.sizeDelta = new Vector2(width,height); rect.anchoredPosition = new Vector2(x,y);
            go.GetComponent<Image>().color = new Color(.12f,.36f,.35f);
            var button = go.GetComponent<Button>(); var colors = button.colors; colors.highlightedColor = new Color(.5f,1, .8f); colors.disabledColor = new Color(.3f,.3f,.3f,.65f); button.colors = colors;
            var label = Label(go.transform,"Label",title,0,0,width - 12,height,24); label.alignment = TextAnchor.MiddleCenter;
            return button;
        }
    }
}
