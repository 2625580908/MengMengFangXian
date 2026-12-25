using System;
using System.Collections.Generic;
using System.Linq;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Explicit data-only iteration for the original Level4. No scene writes or menu entry.
public static class OriginalLevel4Data
{
    public const string Data = "Assets/_Game/Data/Level4OriginalBalance";
    public const string LevelPath = Data + "/Level.asset";
    const string Source = "Assets/_Game/Data/Level4Demo/";

    public static void Build()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Generate data in Edit Mode");
        EnsureFolder(Data);
        var level = Copy<LevelDefinition>("Level.asset", "level", "森林水庭 · 路线与搭配");
        level.rules = Copy<CombatRules>("Rules.asset", "rules", "原图搭配 · 战斗规则");
        level.presentation = Copy<LevelPresentation>("Presentation.asset", "presentation", "原图搭配 · 原有美术与表现");
        var deployment = Copy<LevelDeployment>("Deployment.asset", "deployment", "原图五座动物塔与三座机关");
        var waves = Copy<WaveSchedule>("Waves.asset", "waves", "八波路线与搭配");
        level.deployment = deployment;
        level.waves = waves;
        level.startMoney = 80;
        level.startLives = 20;
        level.enemySpeedScale = .65f;

        var crocodile = Copy<DirectTowerDefinition>("Crocodile.asset", "crocodile", "鳄鱼");
        var octopus = Copy<SplashTowerDefinition>("Octopus.asset", "octopus", "章鱼");
        var chicken = Copy<RollingTowerDefinition>("Chicken.asset", "chicken", "小鸡");
        var penguins = Copy<BeamTowerDefinition>("Penguins.asset", "penguins", "双企鹅");
        var rabbit = Copy<DirectTowerDefinition>("Rabbit.asset", "rabbit", "电耳兔");
        // Easier contest build: damage x1.5, attack intervals x0.7, movement x0.65.
        SetDirectDamage(crocodile, 42, 56, 73.5f);
        for (int i = 0; i < crocodile.levels.Length; i++) crocodile.levels[i].cooldown = 1.3125f;
        SetDirectDamage(rabbit, 21, 28, 36.75f);
        for (int i = 0; i < rabbit.levels.Length; i++) rabbit.levels[i].cooldown = .84f;
        float[] splashDamage = { 18, 23.4f, 28.8f };
        for (int i = 0; i < octopus.levels.Length; i++) { octopus.levels[i].damage = splashDamage[i]; octopus.levels[i].cooldown = 1.4f; }
        float[] beamDamage = { 21.6f, 25.92f, 30.24f };
        for (int i = 0; i < penguins.levels.Length; i++) penguins.levels[i].directDamage = beamDamage[i];
        penguins.checkingInterval = .14f;
        penguins.dizzySeconds = 1.68f;
        int[] eggDamage = { 60, 78, 96 };
        for (int i = 0; i < chicken.levels.Length; i++) { chicken.levels[i].damage = eggDamage[i]; chicken.levels[i].cooldown = 1.26f; }
        var towers = new Dictionary<string, TowerDefinition> {
            { "slot.octopus", octopus }, { "slot.chicken", chicken },
            { "slot.penguins", penguins }, { "slot.middle", crocodile }, { "slot.exit", rabbit }
        };
        for (int i = 0; i < deployment.towers.Length; i++)
        {
            var assignment = deployment.towers[i];
            assignment.tower = new TowerSelection { definition = towers[assignment.slotId] };
            assignment.displayName = assignment.tower.definition.displayName;
            assignment.initialNodeId = "level_1";
            deployment.towers[i] = assignment;
        }
        var rotor = Copy<MechanismDefinition>("Rotor.asset", "rotor", "上层旋转桥");
        var slide = Copy<MechanismDefinition>("Slide.asset", "slide", "平移接桥");
        rotor.animationSeconds = slide.animationSeconds = .65f;
        rotor.cooldownSeconds = slide.cooldownSeconds = 0;
        for (int i = 0; i < deployment.mechanisms.Length; i++)
        {
            var assignment = deployment.mechanisms[i];
            assignment.definition = assignment.definition.kind == MechanismKind.Rotor ? rotor : slide;
            deployment.mechanisms[i] = assignment;
        }

        // First-play calibration seeds: health lies between the two expected route outputs.
        // Keep original visuals, affinities and status formulas; tune from actual Play reports.
        var wind = Enemy("Enemy_runner.asset", "WindRunner.asset", "wind", "风·快兵", CombatElement.Wind, 396, 1.395f, .22f);
        var ice = Enemy("Enemy_armor.asset", "IceShell.asset", "ice", "冰壳兵", CombatElement.Ice, 468, .81f, .22f);
        var water = Enemy("Enemy_swarm.asset", "WaterPack.asset", "water", "水·群兵", CombatElement.Water, 396, .81f, .17f);
        var heavyWind = Heavy(wind, 456);
        var heavyIce = Heavy(ice, 540);
        var heavyWater = Heavy(water, 456);
        waves.rounds = new[] {
            Round(1, "第1波", "风快兵分批进入；西侧冰线克制风属性，下层接水延续冻结，建立两段火力的配合。", 20,
                Group(wind, 5, 0, 1.4f)),
            Round(2, "第2波", "冰壳兵排成长队；切到东侧滚蛋，用火属性克制与直线穿透处理较厚的目标。", 20,
                Group(ice, 6, 0, .65f)),
            Round(3, "第3波", "水属性敌人密集进入；东侧预处理后衔接下层水电火力，观察湿润、感电与半血追击。", 20,
                Group(water, 8, 0, .2f)),
            Round(4, "第4波", "风、冰、风依次到来；上层转桥西侧冰线、东侧火路、再回冰线，留出观察和切换的时间。", 20,
                Group(wind, 3, 0, 1), Group(ice, 4, 12, .65f), Group(wind, 3, 25, 1)),
            Round(5, "第5波", "已有三种敌人进入厚血阶段，不增加新的防护规则；先处理厚冰壳，再为较晚到来的厚风兵换回冰线。", 20,
                Group(ice, 4, 0, 1.5f, heavyIce), Group(wind, 2, 12, 1.4f, heavyWind)),
            Round(6, "第6波", "更密集的厚血水群通过同一条路；让多个敌人保持在水电接力区，放大实际传导收益。", 20,
                Group(water, 10, 0, .12f, heavyWater)),
            Round(7, "第7波", "厚风兵、厚水群、厚冰壳分段出现；按风走冰、水冰走火调整上层，不让出怪同时混成一团。", 20,
                Group(wind, 3, 0, 1, heavyWind), Group(water, 3, 12, .2f, heavyWater), Group(ice, 3, 24, .65f, heavyIce)),
            Round(8, "第8波", "综合运用八波已见能力：厚风兵、厚冰壳、厚风兵、厚水群；在各批进入上层转桥前切换，完成冰、火、冰、火接力。", 0,
                Group(wind, 3, 0, 1, heavyWind), Group(ice, 4, 14, .65f, heavyIce),
                Group(wind, 3, 29, 1, heavyWind), Group(water, 3, 41, .2f, heavyWater))
        };
        if (deployment.towers.Length != 5 || deployment.mechanisms.Length != 3 ||
            waves.rounds.Length != 8 || waves.rounds.Sum(x => x.groups.Sum(g => g.count)) != 67)
            throw new InvalidOperationException("Original Level4 data count mismatch");
        foreach (var asset in new NamedDataAsset[] {
            level, level.rules, level.presentation, deployment, waves, rotor, slide,
            crocodile, octopus, chicken, penguins, rabbit, wind, ice, water, heavyWind, heavyIce, heavyWater
        }) EditorUtility.SetDirty(asset);
        GameDataValidation.Validate(level);
        AssetDatabase.SaveAssets();
        Debug.Log("ORIGINAL_LEVEL4_DATA_BUILT waves=8 enemies=67 " + LevelPath);
    }

    static void SetDirectDamage(DirectTowerDefinition tower, params float[] damage)
    {
        for (int i = 0; i < tower.levels.Length; i++) tower.levels[i].damage = damage[i];
    }
    public static void VerifyEasyBalance()
    {
        var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(LevelPath);
        GameDataValidation.Validate(level);
        var config = new ResolvedLevelConfig(level);
        if (Mathf.Abs(config.EnemySpeedScale - .65f) > .0001f || level.deployment.towers.Length != 5 ||
            level.waves.rounds.Length != 8 || level.waves.rounds.Sum(x => x.groups.Sum(g => g.count)) != 67)
            throw new InvalidOperationException("Easy Level4 speed/deployment/wave mismatch");
        var expected = new Dictionary<string, float[]> {
            { "slot.middle", new[] { 42f, 56f, 73.5f, 1.3125f } },
            { "slot.exit", new[] { 21f, 28f, 36.75f, .84f } },
            { "slot.octopus", new[] { 18f, 23.4f, 28.8f, 1.4f } },
            { "slot.chicken", new[] { 60f, 78f, 96f, 1.26f } },
            { "slot.penguins", new[] { 21.6f, 25.92f, 30.24f, .14f } }
        };
        foreach (var assignment in level.deployment.towers)
        {
            if (assignment.tower.variant != null || !AssetDatabase.GetAssetPath(assignment.tower.definition).StartsWith(Data + "/", StringComparison.Ordinal))
                throw new InvalidOperationException("Easy Level4 must use its dedicated definitions without variant overrides");
            var tower = new ResolvedTower(assignment.tower);
            var values = expected[assignment.slotId];
            if (tower.Count != 3) throw new InvalidOperationException("Easy tower requires three upgrade stages");
            for (int i = 0; i < 3; i++)
                if (Mathf.Abs(tower.Stage(i + 1).damage - values[i]) > .0001f ||
                    Mathf.Abs((tower.Kind == AttackKind.Beam ? tower.CheckingInterval : tower.Stage(i + 1).cooldown) - values[3]) > .0001f)
                    throw new InvalidOperationException("Easy tower runtime/UI snapshot mismatch: " + assignment.slotId + "/" + (i + 1));
            if (tower.Kind == AttackKind.Beam && (Mathf.Abs(tower.DizzySeconds - 1.68f) > .0001f ||
                Enumerable.Range(1, 3).Any(i => tower.Stage(i).burnDamage != 0)))
                throw new InvalidOperationException("Easy penguin rest/burn mismatch");
        }
        Debug.Log("ORIGINAL_LEVEL4_EASY_BALANCE_PASS: five resolved towers, all upgrade stages, movement scale, eight waves/67 enemies");
    }
    static EnemyDefinition Enemy(string source, string file, string id, string label,
        CombatElement element, float health, float speed, float radius)
    {
        var enemy = Copy<EnemyDefinition>(source, "enemy." + id, label, file);
        var stats = enemy.stats;
        stats.element = element; stats.health = health; stats.speed = speed;
        stats.armorRatio = 0; stats.killGold = 4; stats.leakDamage = 1;
        stats.bodyRadius = radius; stats.capacityUnits = 1; stats.isBoss = false; stats.floorId = 0;
        enemy.stats = stats;
        return enemy;
    }
    static EnemyVariant Heavy(EnemyDefinition enemy, float health)
    {
        string path = Data + "/Heavy_" + enemy.name + ".asset";
        var variant = AssetDatabase.LoadAssetAtPath<EnemyVariant>(path);
        if (variant == null) { variant = ScriptableObject.CreateInstance<EnemyVariant>(); AssetDatabase.CreateAsset(variant, path); }
        variant.name = "Heavy_" + enemy.name;
        variant.id = enemy.id + ".heavy";
        variant.displayName = "厚血" + enemy.displayName;
        variant.description = "沿用同一模型、速度与属性，仅提高后半程生命值。";
        variant.basis = enemy;
        variant.health = new OptionalFloat { enabled = true, value = health };
        return variant;
    }
    static SpawnGroup Group(EnemyDefinition enemy, int count, float start, float gap, EnemyVariant variant = null) => new SpawnGroup {
        displayName = (variant != null ? variant.displayName : enemy.displayName) + " × " + count,
        enemy = new EnemySelection { definition = enemy, variant = variant },
        spawnPointId = "spawn.entry", count = count, startAtSeconds = start, gapSeconds = gap
    };
    static WaveRound Round(int number, string label, string purpose, int gold, params SpawnGroup[] groups) => new WaveRound {
        id = "level4.original.wave." + number, displayName = label, purpose = purpose, clearGold = gold, groups = groups
    };
    static T Copy<T>(string sourceName, string id, string label, string file = null) where T : NamedDataAsset
    {
        var source = AssetDatabase.LoadAssetAtPath<T>(Source + sourceName);
        if (source == null) throw new InvalidOperationException("Missing source " + sourceName);
        string path = Data + "/" + (file ?? sourceName);
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) { asset = Object.Instantiate(source); AssetDatabase.CreateAsset(asset, path); }
        else EditorUtility.CopySerialized(source, asset);
        asset.name = System.IO.Path.GetFileNameWithoutExtension(path);
        asset.id = "level4.original." + id;
        asset.displayName = label;
        asset.description = "原Level4场景内的简易数值配置；保留原路线、攻击方式、射程、波次及状态规则。";
        return asset;
    }
    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int split = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, split));
        AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
    }
}
