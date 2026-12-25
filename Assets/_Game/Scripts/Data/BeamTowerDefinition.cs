using System;
using UnityEngine;
namespace CuteDefense.Data
{
    [Serializable] public struct BeamStage
    {
        [InspectorName("升级身份与费用")] public UpgradeNode node;
        [Min(0), InspectorName("直接伤害（沿用现有结算规则）")] public float directDamage;
        [Min(0), InspectorName("每次灼烧伤害")] public int burnDamage;
        [Min(.01f), InspectorName("灼烧持续时间（秒）")] public float burnDuration;
    }
    [CreateAssetMenu(menuName = "萌萌防线/数据/炮塔/光束塔")]
    public sealed class BeamTowerDefinition : TowerDefinition
    {
        [InspectorName("光束命中楼层 ID（第一章）")] public int floorId;
        [Min(.01f), InspectorName("检测半径（逻辑单位）")] public float detectionRadius;
        [Min(.01f), InspectorName("检测间隔（秒，非伤害间隔）")] public float checkingInterval;
        [Min(0), InspectorName("灼烧触发累计照射时间（秒）")] public float burnTriggerSeconds;
        [Min(.01f), InspectorName("连续攻击时间（秒）")] public float attackSeconds;
        [Min(.01f), InspectorName("眩晕休息时间（秒）")] public float dizzySeconds;
        [InspectorName("升级路线")] public BeamStage[] levels;
        public override AttackKind Kind => AttackKind.Beam;
        public override TowerStage[] GetStages() => Array.ConvertAll(levels, x => new TowerStage { node=x.node, damage=x.directDamage, burnDamage=x.burnDamage, burnDuration=x.burnDuration });
    }
}
