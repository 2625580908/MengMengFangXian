using UnityEngine;
namespace CuteDefense.Data
{
    [CreateAssetMenu(menuName = "萌萌防线/表现/池化效果")]
    public sealed class EffectVisualProfile : NamedDataAsset
    {
        [InspectorName("效果预制体")] public GameObject prefab;
        [Min(.01f), InspectorName("显示尺寸倍率")] public float sizeMultiplier = 1;
    }
}
