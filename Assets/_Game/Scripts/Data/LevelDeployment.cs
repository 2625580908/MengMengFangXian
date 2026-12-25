using System;
using UnityEngine;
namespace CuteDefense.Data
{
    [Serializable] public struct TowerAssignment
    {
        [InspectorName("塔位 ID")] public string slotId;
        [InspectorName("中文名称")] public string displayName;
        [InspectorName("炮塔定义与变体")] public TowerSelection tower;
        [InspectorName("起始升级节点 ID")] public string initialNodeId;
    }
    [Serializable] public struct MechanismAssignment
    {
        [InspectorName("机关实例 ID")] public string instanceId;
        [InspectorName("中文名称")] public string displayName;
        [InspectorName("机关定义")] public MechanismDefinition definition;
    }
    [CreateAssetMenu(menuName = "萌萌防线/关卡/塔位与机关部署")]
    public sealed class LevelDeployment : NamedDataAsset
    {
        [InspectorName("固定塔位")] public TowerAssignment[] towers = Array.Empty<TowerAssignment>();
        [InspectorName("机关分配")] public MechanismAssignment[] mechanisms = Array.Empty<MechanismAssignment>();
    }
}
