using UnityEngine;
namespace CuteDefense.Runtime
{
    [DisallowMultipleComponent, RequireComponent(typeof(TabletopMechanism))]
    public sealed class MechanismBinding : MonoBehaviour
    {
        [InspectorName("稳定机关实例 ID")] public string instanceId;
        [InspectorName("中文名称")] public string displayName;
        // Existing int id stays on TabletopMechanism to bridge graph/events without changing geometry.
    }
}
