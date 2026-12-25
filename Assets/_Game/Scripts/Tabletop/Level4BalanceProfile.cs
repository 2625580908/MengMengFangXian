using System;
using System.Collections.Generic;
using UnityEngine;

// Historical migration schema only. Current gameplay reads CuteDefense.Data assets through LevelContext.
// Kept to deserialize the archived baseline and compare migration results; not a configuration entry point.
public sealed class Level4BalanceProfile : ScriptableObject
{
    public enum EnemyKind { Normal, Swarm, Runner, Armor, Boss }

    [Serializable] public class EnemyStats
    {
        public float health;
        public float speed;
        [Range(0, 100)] public float armorPercent;
        public int killGold;
        public int leakDamage;
        public float sizeMultiplier = 1f;
        public float hoverHeight;
    }
    [Serializable] public class DirectTier
    {
        public int damage;
        public float cooldown;
    }
    [Serializable] public class DirectTower
    {
        public float range;
        public float verticalRange;
        public int level2Cost;
        public int level3Cost;
        public DirectTier[] levels;
    }
    [Serializable] public class SplashTier
    {
        public int damage;
        public float cooldown;
        public float radius;
        public int maxTargets;
    }
    [Serializable] public class SplashTower
    {
        public float range;
        public float verticalRange;
        public int level2Cost;
        public int level3Cost;
        public SplashTier[] levels;
    }
    [Serializable] public class StoneTier
    {
        public int damage;
        public float cooldown;
        public float rollingSpeed;
        public int maxTargets;
    }
    [Serializable] public class StoneTower
    {
        public int level2Cost;
        public int level3Cost;
        public StoneTier[] levels;
    }
    [Serializable] public class LaserTier
    {
        public int directDamage;
        public int burnDamage;
        public float burnDuration;
    }
    [Serializable] public class LaserTower
    {
        public float detectionRadius;
        public float checkingInterval;
        public float burnTriggerSeconds;
        public float attackSeconds = 5f;
        public float dizzySeconds = 2f;
        public int level2Cost;
        public int level3Cost;
        public LaserTier[] levels;
    }
    [Serializable] public class MechanismStats
    {
        public int id;
        public float animationSeconds;
        public float cooldownSeconds;
    }
    [Serializable] public class WaveGroup
    {
        public EnemyKind enemy;
        public int count;
        public float startAtSeconds;
        public float gapSeconds;
    }
    [Serializable] public class RoundStats
    {
        public string purpose;
        public int clearGold;
        public WaveGroup[] groups;
    }
    [Serializable] public class EffectStats
    {
        public string prefabName;
        public float sizeMultiplier = 1f;
    }

    [Header("Level 4 economy and movement")]
    public int startMoney = 120;
    public int startLives = 20;
    public float enemySpeedScale = 1f;

    [Header("Enemies (logic units per second; armor is percent)")]
    public EnemyStats normal = new EnemyStats();
    public EnemyStats swarm = new EnemyStats();
    public EnemyStats runner = new EnemyStats();
    public EnemyStats armor = new EnemyStats();
    public EnemyStats boss = new EnemyStats();

    [Header("Towers: one level entry for each of levels 1, 2, 3")]
    public DirectTower exitCrocodile = new DirectTower();
    public DirectTower middleCrocodile = new DirectTower();
    public SplashTower octopus = new SplashTower();
    public StoneTower chicken = new StoneTower();
    public LaserTower penguins = new LaserTower();

    [Header("Mechanisms and rounds")]
    public MechanismStats[] mechanisms;
    public RoundStats[] rounds;

    [Header("Pooled attack effect size in Level 4 only")]
    public EffectStats[] effects;

    public static Level4BalanceProfile Current =>
        UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Level_4"
            ? Resources.Load<Level4BalanceProfile>("Level4Balance") : null;

    public static string PrefabName(EnemyKind kind)
    {
        switch (kind)
        {
            case EnemyKind.Swarm: return "EnemyMinion";
            case EnemyKind.Runner: return "EnemyRunner";
            case EnemyKind.Armor: return "EnemyArmor";
            case EnemyKind.Boss: return "EnemyBoss";
            default: return "EnemyGI";
        }
    }

    public EnemyStats EnemyFor(string prefabName)
    {
        switch (prefabName)
        {
            case "EnemyMinion": return swarm;
            case "EnemyRunner": return runner;
            case "EnemyArmor": return armor;
            case "EnemyBoss": return boss;
            default: return normal;
        }
    }

    public void ApplyEnemy(EnemyBase enemy, string prefabName)
    {
        var stats = EnemyFor(prefabName);
        enemy.startHealth = stats.health;
        enemy.speed = stats.speed;
        enemy.armor = stats.armorPercent;
        enemy.value = stats.killGold;
        enemy.deathCount = stats.leakDamage;
        enemy.transform.localScale *= stats.sizeMultiplier;
        enemy.RestoreValues();
        var path = enemy.GetComponent<EnemyPathFollower>();
        if (path != null) { path.hoverHeight = stats.hoverHeight; path.ResetPath(); }
    }

    public void ApplyScene(TabletopLevel level)
    {
        level.enemySpeedScale = enemySpeedScale;
        foreach (var mechanism in level.GetComponentsInChildren<TabletopMechanism>(true))
            foreach (var stats in mechanisms)
                if (mechanism.id == stats.id)
                {
                    mechanism.animationSeconds = stats.animationSeconds;
                    mechanism.cooldownSeconds = stats.cooldownSeconds;
                    break;
                }
        foreach (var tower in level.GetComponentsInChildren<TurretLevel>(true))
            if (tower.gameObject.activeInHierarchy) ApplyTower(tower);
    }

    public void ApplyTower(TurretLevel tower)
    {
        int index = Mathf.Clamp(tower.currentLevel - 1, 0, 2);
        switch (tower.name)
        {
            case "TurretShoot (1)": ApplyDirect(tower.GetComponent<TurretShoot>(), exitCrocodile, index); break;
            case "TurretShoot (2)": ApplyDirect(tower.GetComponent<TurretShoot>(), middleCrocodile, index); break;
            case "TurretShootAOE":
                var splash = tower.GetComponent<TurretShoot>();
                splash.range = octopus.range;
                splash.verticalRange = octopus.verticalRange;
                splash.coolDown = octopus.levels[index].cooldown;
                splash.projectileDamage = octopus.levels[index].damage;
                splash.projectileExplosionRadius = octopus.levels[index].radius;
                splash.projectileMaxTargets = octopus.levels[index].maxTargets;
                break;
            case "TurretThrowStone (1)":
                var stone = tower.GetComponent<TurretThrowStone>();
                stone.coolDown = chicken.levels[index].cooldown;
                stone.stoneDamage = chicken.levels[index].damage;
                stone.stoneMaxTargets = chicken.levels[index].maxTargets;
                stone.rollingSpeed = chicken.levels[index].rollingSpeed;
                break;
            case "TurretLazer Variant CircuitBoard":
                var laser = tower.GetComponent<TurretLazer>();
                laser.detectionRadius = penguins.detectionRadius;
                laser.checkingRate = penguins.checkingInterval;
                laser.burnWait = penguins.burnTriggerSeconds;
                laser.attackSeconds = penguins.attackSeconds;
                laser.dizzySeconds = penguins.dizzySeconds;
                laser.lazerDamage = penguins.levels[index].directDamage;
                laser.burnDamage = penguins.levels[index].burnDamage;
                laser.burnDuration = penguins.levels[index].burnDuration;
                break;
        }
    }

    static void ApplyDirect(TurretShoot shoot, DirectTower stats, int index)
    {
        shoot.range = stats.range;
        shoot.verticalRange = stats.verticalRange;
        shoot.coolDown = stats.levels[index].cooldown;
        shoot.projectileDamage = stats.levels[index].damage;
        shoot.projectileExplosionRadius = 0f;
    }

    public int UpgradeCost(TurretLevel tower, int nextLevel)
    {
        bool second = nextLevel == 2;
        switch (tower.name)
        {
            case "TurretShoot (1)": return second ? exitCrocodile.level2Cost : exitCrocodile.level3Cost;
            case "TurretShoot (2)": return second ? middleCrocodile.level2Cost : middleCrocodile.level3Cost;
            case "TurretShootAOE": return second ? octopus.level2Cost : octopus.level3Cost;
            case "TurretThrowStone (1)": return second ? chicken.level2Cost : chicken.level3Cost;
            case "TurretLazer Variant CircuitBoard": return second ? penguins.level2Cost : penguins.level3Cost;
            default: return 0;
        }
    }

    public bool TryGetRange(string towerName, out float horizontal, out float vertical)
    {
        DirectTower direct = null;
        if (towerName == "TurretShoot (1)") direct = exitCrocodile;
        if (towerName == "TurretShoot (2)") direct = middleCrocodile;
        if (direct != null)
        {
            horizontal = direct.range;
            vertical = direct.verticalRange;
            return true;
        }
        horizontal = octopus.range;
        vertical = octopus.verticalRange;
        return towerName == "TurretShootAOE";
    }

    public float EffectScale(string prefabName)
    {
        if (effects != null)
            foreach (var effect in effects)
                if (effect.prefabName == prefabName) return effect.sizeMultiplier;
        return 1f;
    }

    public List<RoundSpawner.Round> MakeRounds()
    {
        var result = new List<RoundSpawner.Round>();
        foreach (var round in rounds)
        {
            var waves = new List<Wave>();
            foreach (var group in round.groups)
                waves.Add(new Wave
                {
                    enemyPrefabName = PrefabName(group.enemy),
                    count = group.count,
                    rate = 1f / Mathf.Max(.01f, group.gapSeconds),
                    startAt = group.startAtSeconds
                });
            result.Add(new RoundSpawner.Round { waves = waves });
        }
        return result;
    }
}
