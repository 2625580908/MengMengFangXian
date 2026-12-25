using UnityEngine;
namespace CuteDefense.Runtime
{
    [DisallowMultipleComponent]
    public sealed class SpawnPointBinding : MonoBehaviour
    {
        [InspectorName("稳定出生点 ID")] public string spawnPointId;
        [InspectorName("中文名称")] public string displayName;
        [Min(0), InspectorName("路线入口索引")] public int roadIndex;
    }
}
