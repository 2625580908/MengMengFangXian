using UnityEngine;

/// <summary>
/// Keeps PICO native hand components disabled in desktop Play Mode, where the
/// Android-only PxrPlatform library is unavailable, and enables them on device.
/// </summary>
[DefaultExecutionOrder(-10000)]
public sealed class PicoRuntimeHandGate : MonoBehaviour
{
    [SerializeField]
    private Behaviour[] picoHandBehaviours;

    private void Awake()
    {
#if UNITY_ANDROID && !UNITY_EDITOR && !USE_ROKID_OPENXR
        SetHandBehavioursEnabled(true);
#else
        SetHandBehavioursEnabled(false);
#endif
    }

    private void SetHandBehavioursEnabled(bool enabled)
    {
        if (picoHandBehaviours == null)
            return;

        foreach (var behaviour in picoHandBehaviours)
        {
            if (behaviour != null)
                behaviour.enabled = enabled;
        }
    }
}
