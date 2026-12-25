using UnityEngine;
namespace CuteDefense.Data
{
    [CreateAssetMenu(menuName = "萌萌防线/数据/战斗规则")]
    public sealed class CombatRules : NamedDataAsset
    {
        public const string SupportedVersion = "tabletop-1";
        [InspectorName("行为规则版本（必须有代码支持）")] public string rulesVersion = SupportedVersion;
        [Range(0,1), InspectorName("降级退款比例（1 = 全额）")] public float refundRatio = 1;
    }
}
