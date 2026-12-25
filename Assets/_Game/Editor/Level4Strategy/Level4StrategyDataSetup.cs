using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using CuteDefense.Data;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Explicit isolated candidate data generation. No scene writes, startup hooks or editor menu.
// Rerunning Build deliberately restores these candidate values; Play tuning must be retained in code.
public static class Level4StrategyDataSetup
{
    public const string Data = "Assets/_Game/Data/Level4Strategy";
    public const string LevelPath = Data + "/Level.asset";
    public const string PrepareMechanism = "mech.prepare_rotor";
    public const string FinishMechanism = "mech.finish_rotor";
    const string Source = "Assets/_Game/Data/Level4Demo/";
    const string Note = "Level4搭配演示独立配置；路线、波次、生命为设计起始值，须以真实Play校准。克制、8秒附着与组合公式沿用现有实现。";

    public static void Build()
    {
        Require(!Application.isPlaying, "Generate candidate data in Edit Mode");
        var sourceHashes = Directory.GetFiles(Source, "*", SearchOption.AllDirectories)
            .ToDictionary(path => path, Hash);
        EnsureFolder(Data);
        var level = Copy<LevelDefinition>("Level.asset", "level", "森林水庭 · 搭配防线");
        level.rules = Copy<CombatRules>("Rules.asset", "rules", "搭配防线 · 战斗规则");
        level.presentation = Copy<LevelPresentation>("Presentation.asset", "presentation", "搭配防线 · 原有表现组合");
        var deployment = Copy<LevelDeployment>("Deployment.asset", "deployment", "搭配防线 · 固定伙伴与两次选路");
        var waves = Copy<WaveSchedule>("Waves.asset", "waves", "搭配防线 · 六轮来敌");
        level.deployment = deployment; level.waves = waves;
        // First upgrade is earned after the first wave; preserve the original upgrade UI and costs.
        level.startMoney = 80; level.startLives = 20; level.enemySpeedScale = 1f;

        var crocodile = Copy<DirectTowerDefinition>("Crocodile.asset", "crocodile", "鳄鱼");
        var octopus = Copy<SplashTowerDefinition>("Octopus.asset", "octopus", "章鱼");
        var chicken = Copy<RollingTowerDefinition>("Chicken.asset", "chicken", "小鸡");
        var penguins = Copy<BeamTowerDefinition>("Penguins.asset", "penguins", "双企鹅");
        var rabbit = Copy<DirectTowerDefinition>("Rabbit.asset", "rabbit", "电耳兔");
        var towers = new Dictionary<string, TowerDefinition> {
            { "slot.octopus", octopus }, { "slot.chicken", chicken }, { "slot.penguins", penguins },
            { "slot.middle", crocodile }, { "slot.exit", rabbit }
        };
        Require(deployment.towers.Length == 5, "Expected the original five logical tower slots");
        for (int i = 0; i < deployment.towers.Length; i++)
        {
            var item = deployment.towers[i];
            Require(towers.TryGetValue(item.slotId, out var tower), "Unknown slot: " + item.slotId);
            item.tower = new TowerSelection { definition = tower };
            item.displayName = tower.displayName; item.initialNodeId = "level_1";
            deployment.towers[i] = item;
        }
        var rotor = Copy<MechanismDefinition>("Rotor.asset", "rotor", "旋转选路桥");
        rotor.kind = MechanismKind.Rotor; rotor.animationSeconds = .65f; rotor.cooldownSeconds = 0;
        deployment.mechanisms = new[] {
            new MechanismAssignment { instanceId = PrepareMechanism, displayName = "入口选路 · 水或火", definition = rotor },
            new MechanismAssignment { instanceId = FinishMechanism, displayName = "收尾选路 · 直接重击 / 感电接力", definition = rotor }
        };

        var wind = Enemy("Enemy_runner.asset", "Enemy_WindRunner.asset", "wind_runner", "风·快兵",
            CombatElement.Wind, 280, 2.1f, 0, 4, 1, .22f, 1, false);
        var ice = Enemy("Enemy_armor.asset", "Enemy_IceShell.asset", "ice_shell", "冰壳兵",
            CombatElement.Ice, 450, .95f, 0, 8, 2, .22f, 2, false);
        ice.description += " 复用原装甲兵模型；只有冰属性自带冰壳，不叠加全向壳/普通护甲。";
        var leader = Enemy("Enemy_normal.asset", "Enemy_FireLeader.asset", "fire_leader", "火·领兵",
            CombatElement.Fire, 520, 1.6f, 0, 8, 2, .22f, 2, false);
        var fire = Enemy("Enemy_swarm.asset", "Enemy_FireSwarm.asset", "fire_swarm", "火·群兵",
            CombatElement.Fire, 160, 1.8f, 0, 2, 1, .17f, 1, false);
        var water = Enemy("Enemy_swarm.asset", "Enemy_WaterPack.asset", "water_pack", "水·群兵",
            CombatElement.Water, 260, 1.3f, 0, 3, 1, .17f, 1, false);
        var boss = Enemy("Enemy_elite.asset", "Enemy_FireBoss.asset", "fire_boss", "火·巨兽",
            CombatElement.Fire, 560, .7f, .25f, 20, 4, .34f, 6, true);
        waves.rounds = new[] {
            Round(1, "把快兵留在冰线里", "风快兵不怕湿润减速，但水与冰相遇仍能冻结。选水路，看它在冰线里多停一会。", 15,
                Group(wind, 2, 0, .55f), Group(wind, 1, 4.8f, 1)),
            Round(2, "给冰壳挂上火", "换一条路：滚蛋留下灼烧，再接上冰线，触发热裂并暂时解除冰壳。", 15,
                Group(ice, 2, 0, 4.5f)),
            Round(3, "长队走火，再接感电", "密集长队先用滚蛋穿透削血，接冰增伤，再让电兔与鳄鱼在回廊持续接力。看清队形，再决定路线。", 15,
                Group(leader, 1, 0, 1), Group(fire, 7, .35f, .08f)),
            Round(4, "追上半血后的水群", "水属性敌人半血后会加速。电耳兔克制水属性，也会优先追击半血目标；入口按战况选择。", 15,
                Group(water, 6, 0, .4f)),
            Round(5, "同一波，换两次处理方法", "风快兵、冰壳兵、风快兵接连到来。看清下一批敌人，再调整入口，不必等整波结束。", 15,
                Group(wind, 2, 0, .55f), Group(ice, 2, 6, 4), Group(wind, 2, 14, .55f)),
            Round(6, "把重火力留给巨兽", "让火巨兽直达较长的重击区；密集群怪先挂上感电，再在后段接水属性重击。留意后续冰壳兵与快兵，按来敌调整入口和出口。", 0,
                Group(boss, 1, 0, 1), Group(water, 6, 7, .4f), Group(ice, 1, 17, 1), Group(wind, 2, 23, .55f))
        };
        foreach (var asset in new NamedDataAsset[] {
            level, level.rules, level.presentation, deployment, waves, rotor,
            crocodile, octopus, chicken, penguins, rabbit, wind, ice, leader, fire, water, boss
        }) EditorUtility.SetDirty(asset);
        GameDataValidation.Validate(level);
        Require(waves.rounds.Sum(round => round.groups.Sum(group => group.count)) == 35, "Expected 35 candidate enemies");
        Require(ice.stats.armorRatio == 0, "Ice shell cannot stack with ordinary armor in this candidate");
        Require(boss.stats.armorRatio == .25f, "Keep the Fire boss's ordinary armor");
        AssetDatabase.SaveAssets();
        foreach (var pair in sourceHashes) Require(File.Exists(pair.Key) && Hash(pair.Key) == pair.Value,
            "Source Level4Demo asset changed: " + pair.Key);
        Debug.Log("LEVEL4_STRATEGY_DATA_BUILT sixWaves=6 enemies=35 " + LevelPath);
    }

    static EnemyDefinition Enemy(string sourceName, string filename, string id, string label,
        CombatElement element, float health, float speed, float armor, int gold, int leak, float radius, int capacity, bool boss)
    {
        var enemy = Copy<EnemyDefinition>(sourceName, "enemy." + id, label, filename);
        var stats = enemy.stats;
        stats.element = element; stats.health = health; stats.speed = speed; stats.armorRatio = armor;
        stats.killGold = gold; stats.leakDamage = leak; stats.bodyRadius = radius;
        stats.capacityUnits = capacity; stats.isBoss = boss; stats.floorId = 0;
        enemy.stats = stats;
        // Original visual/icon, size multiplier and hover height are retained from the source definition.
        return enemy;
    }
    static SpawnGroup Group(EnemyDefinition enemy, int count, float start, float gap) => new SpawnGroup {
        displayName = enemy.displayName + " × " + count, enemy = new EnemySelection { definition = enemy },
        spawnPointId = "spawn.entry", count = count, startAtSeconds = start, gapSeconds = gap
    };
    static WaveRound Round(int number, string label, string purpose, int gold, params SpawnGroup[] groups) => new WaveRound {
        id = "level4.strategy.wave." + number.ToString("D2"), displayName = label,
        purpose = purpose, clearGold = gold, groups = groups
    };
    static T Copy<T>(string sourceName, string id, string label, string filename = null) where T : NamedDataAsset
    {
        var source = AssetDatabase.LoadAssetAtPath<T>(Source + sourceName);
        Require(source != null, "Missing source: " + Source + sourceName);
        string path = Data + "/" + (filename ?? sourceName);
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) { asset = Object.Instantiate(source); AssetDatabase.CreateAsset(asset, path); }
        else EditorUtility.CopySerialized(source, asset);
        asset.name = Path.GetFileNameWithoutExtension(path); asset.id = "level4.strategy." + id;
        asset.displayName = label; asset.description = Note;
        return asset;
    }
    static string Hash(string path)
    {
        using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));
    }
    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int split = path.LastIndexOf('/'); EnsureFolder(path.Substring(0, split));
        AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
    }
    static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
}
