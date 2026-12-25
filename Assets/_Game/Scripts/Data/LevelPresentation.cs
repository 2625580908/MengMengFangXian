using System;
using UnityEngine;
namespace CuteDefense.Data
{
    [CreateAssetMenu(menuName = "萌萌防线/表现/关卡效果组合")]
    public sealed class LevelPresentation : NamedDataAsset
    {
        [InspectorName("生成单位使用无光照材质")] public bool makeSpawnedUnlit = true;
        [InspectorName("本关效果引用")] public EffectVisualProfile[] effects = Array.Empty<EffectVisualProfile>();
    }
}
