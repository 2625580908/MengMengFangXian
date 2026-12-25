using System;
using UnityEngine;
namespace CuteDefense.Data
{
    [Serializable] public struct RollingStage
    {
        [InspectorName("升级身份与费用")] public UpgradeNode node;
        [Min(0), InspectorName("滚石伤害")] public int damage;
        [Min(.01f), InspectorName("攻击间隔（秒）")] public float cooldown;
        [Min(.01f), InspectorName("滚石速度（逻辑单位/秒）")] public float rollingSpeed;
        [Min(1), InspectorName("最多命中目标数")] public int maxTargets;
    }
    [CreateAssetMenu(menuName = "萌萌防线/数据/炮塔/滚石塔")]
    public sealed class RollingTowerDefinition : TowerDefinition
    {
        [InspectorName("升级路线")] public RollingStage[] levels;
        public override AttackKind Kind => AttackKind.Rolling;
        public override TowerStage[] GetStages() => Array.ConvertAll(levels, x => new TowerStage { node=x.node, damage=x.damage, cooldown=x.cooldown, rollingSpeed=x.rollingSpeed, maxTargets=x.maxTargets });
    }
}
