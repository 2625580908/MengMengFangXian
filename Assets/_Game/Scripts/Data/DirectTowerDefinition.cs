using System;
using UnityEngine;
namespace CuteDefense.Data
{
    [Serializable] public struct DirectStage
    {
        [InspectorName("升级身份与费用")] public UpgradeNode node;
        [Min(0), InspectorName("单发伤害")] public float damage;
        [Min(.01f), InspectorName("攻击间隔（秒）")] public float cooldown;
    }
    [CreateAssetMenu(menuName = "萌萌防线/数据/炮塔/直射塔")]
    public sealed class DirectTowerDefinition : TowerDefinition
    {
        [Min(.01f), InspectorName("水平射程（逻辑单位）")] public float range;
        [Min(.01f), InspectorName("垂直射程（逻辑单位）")] public float verticalRange;
        [InspectorName("升级路线（当前支持线性升级）")] public DirectStage[] levels;
        public override AttackKind Kind => AttackKind.Direct;
        public override TowerStage[] GetStages() => Array.ConvertAll(levels, x => new TowerStage { node=x.node, damage=x.damage, cooldown=x.cooldown });
    }
}
