using UnityEngine;
namespace CuteDefense.Data
{
    public enum MechanismKind { [InspectorName("平移")] Slide, [InspectorName("旋转")] Rotor }
    [CreateAssetMenu(menuName = "萌萌防线/数据/机关定义")]
    public sealed class MechanismDefinition : NamedDataAsset
    {
        [InspectorName("运动类型")] public MechanismKind kind;
        [Min(.01f), InspectorName("动作时间（秒）")] public float animationSeconds;
        [Min(0), InspectorName("动作结束后冷却（秒）")] public float cooldownSeconds;
    }
}
