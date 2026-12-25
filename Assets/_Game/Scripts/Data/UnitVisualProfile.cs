using UnityEngine;
namespace CuteDefense.Data
{
    [CreateAssetMenu(menuName = "萌萌防线/表现/单位模型与图标")]
    public sealed class UnitVisualProfile : NamedDataAsset
    {
        [InspectorName("实体预制体")] public GameObject prefab;
        [InspectorName("预览图标")] public Sprite icon;
    }
}
