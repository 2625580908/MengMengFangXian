using UnityEngine;

namespace CuteDefense.Data
{
    public abstract class NamedDataAsset : ScriptableObject
    {
        [InspectorName("稳定 ID（创建后保持不变）")] public string id;
        [InspectorName("中文名称")] public string displayName;
        [TextArea, InspectorName("用途说明")] public string description;
    }
}
