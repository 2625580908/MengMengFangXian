using System;
using UnityEngine;
namespace CuteDefense.Data
{
    [Serializable] public struct TowerNodeOverride
    {
        [InspectorName("节点 ID")] public string nodeId;
        [InspectorName("中文用途")] public string displayName;
        [InspectorName("伤害（光束为直接伤害）")] public OptionalFloat damage;
        [InspectorName("升级金币")] public OptionalInt cost;
        [InspectorName("攻击间隔（非光束）")] public OptionalFloat cooldown;
    }
    [CreateAssetMenu(menuName = "萌萌防线/数据/炮塔数值变体")]
    public sealed class TowerVariant : NamedDataAsset
    {
        [InspectorName("基础炮塔（不可引用另一变体）")] public TowerDefinition basis;
        [InspectorName("节点覆盖（未勾选的值继承基础）")] public TowerNodeOverride[] nodes = Array.Empty<TowerNodeOverride>();
        public TowerStage[] Resolve()
        {
            var stages=basis.GetStages();
            foreach(var item in nodes)
            {
                int i=Array.FindIndex(stages, s=>s.node.id==item.nodeId);
                if(i<0) throw new InvalidOperationException("变体节点不存在："+item.nodeId);
                stages[i].damage=item.damage.Resolve(stages[i].damage);
                stages[i].node.cost=item.cost.Resolve(stages[i].node.cost);
                stages[i].cooldown=item.cooldown.Resolve(stages[i].cooldown);
            }
            return stages;
        }
    }
}
