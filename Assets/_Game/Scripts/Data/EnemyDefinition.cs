using System;
using UnityEngine;

namespace CuteDefense.Data
{
    [Serializable]
    public struct EnemyStats
    {
        [Min(.01f), InspectorName("生命值")] public float health;
        [Min(.01f), InspectorName("速度（逻辑单位/秒）")] public float speed;
        [Range(0, 1), InspectorName("护甲比例（0.35 = 35%）")] public float armorRatio;
        [Min(0), InspectorName("击杀金币")] public int killGold;
        [Min(0), InspectorName("漏怪扣除生命")] public int leakDamage;
        [Min(.01f), InspectorName("体型倍率（含碰撞体）")] public float sizeMultiplier;
        [InspectorName("离路面高度（逻辑单位）")] public float hoverHeight;
        [InspectorName("自身属性（不等于附着状态）")] public CombatElement element;
        [InspectorName("首领抗控")] public bool isBoss;
        [Min(0), InspectorName("身体半径（LU，0沿用0.2）")] public float bodyRadius;
        [Min(0), InspectorName("占用容量（0沿用1）")] public int capacityUnits;
        [InspectorName("初始楼层 ID")] public int floorId;
    }

    [CreateAssetMenu(menuName = "萌萌防线/数据/敌人定义")]
    public sealed class EnemyDefinition : NamedDataAsset
    {
        [InspectorName("基础数值")] public EnemyStats stats;
        [InspectorName("模型与图标")] public UnitVisualProfile visual;
    }

    [Serializable]
    public struct OptionalFloat
    {
        [InspectorName("覆盖基础值")] public bool enabled;
        [InspectorName("覆盖值")] public float value;
        public float Resolve(float basis) => enabled ? value : basis;
    }
    [Serializable]
    public struct OptionalInt
    {
        [InspectorName("覆盖基础值")] public bool enabled;
        [InspectorName("覆盖值")] public int value;
        public int Resolve(int basis) => enabled ? value : basis;
    }
    [Serializable]
    public struct EnemySelection
    {
        [InspectorName("基础敌人")] public EnemyDefinition definition;
        [InspectorName("可选数值变体")] public EnemyVariant variant;
        public EnemyStats Resolve()
        {
            if (definition == null) throw new InvalidOperationException("缺少敌人定义");
            if (variant != null && variant.basis != definition) throw new InvalidOperationException("敌人变体与基础定义不匹配");
            return variant != null ? variant.Resolve() : definition.stats;
        }
        public string Id => variant != null ? variant.id : definition.id;
        public string Name => variant != null ? variant.displayName : definition.displayName;
    }
}
