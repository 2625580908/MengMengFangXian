using System;
using UnityEngine;
namespace CuteDefense.Data
{
    public enum AttackKind { [InspectorName("直射")] Direct, [InspectorName("范围爆炸")] Splash, [InspectorName("滚石")] Rolling, [InspectorName("光束")] Beam }

    [Serializable]
    public struct UpgradeNode
    {
        [InspectorName("升级节点 ID")] public string id;
        [InspectorName("中文名称")] public string displayName;
        [InspectorName("前置节点 ID（初级留空）")] public string parentId;
        [Min(0), InspectorName("升入此级所需金币")] public int cost;
    }
    // Plain value snapshot; only the resolver builds these. Authoring stays in typed definitions.
    public struct TowerStage
    {
        public UpgradeNode node;
        public float damage;
        public int maxTargets, burnDamage;
        public float cooldown, radius, rollingSpeed, burnDuration;
    }
    public abstract class TowerDefinition : NamedDataAsset
    {
        [InspectorName("攻击属性（旧关默认无）")] public CombatElement element;
        [InspectorName("第一章专属行为（旧关默认无）")] public Chapter1TowerSpecial special;
        public abstract AttackKind Kind { get; }
        public abstract TowerStage[] GetStages();
    }
    [Serializable]
    public struct TowerSelection
    {
        [InspectorName("基础炮塔")] public TowerDefinition definition;
        [InspectorName("可选数值变体")] public TowerVariant variant;
    }
}
