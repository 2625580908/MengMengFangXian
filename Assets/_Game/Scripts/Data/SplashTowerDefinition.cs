using System;
using UnityEngine;
namespace CuteDefense.Data
{
    [Serializable] public struct SplashStage
    {
        [InspectorName("升级身份与费用")] public UpgradeNode node;
        [Min(0), InspectorName("每个目标伤害")] public float damage;
        [Min(.01f), InspectorName("攻击间隔（秒）")] public float cooldown;
        [Min(.01f), InspectorName("爆炸半径（逻辑单位）")] public float radius;
        [Min(1), InspectorName("最多命中目标数")] public int maxTargets;
    }
    [CreateAssetMenu(menuName = "萌萌防线/数据/炮塔/范围伤害塔")]
    public sealed class SplashTowerDefinition : TowerDefinition
    {
        [Min(.01f), InspectorName("水平射程（逻辑单位）")] public float range;
        [Min(.01f), InspectorName("垂直射程（逻辑单位）")] public float verticalRange;
        [InspectorName("升级路线")] public SplashStage[] levels;
        public override AttackKind Kind => AttackKind.Splash;
        public override TowerStage[] GetStages() => Array.ConvertAll(levels, x => new TowerStage { node=x.node, damage=x.damage, cooldown=x.cooldown, radius=x.radius, maxTargets=x.maxTargets });
    }
}
