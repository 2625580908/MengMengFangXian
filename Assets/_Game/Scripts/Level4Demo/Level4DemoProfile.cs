using UnityEngine;

// Only the explicitly configured contest scene opts into the revised demo rules.
[DefaultExecutionOrder(-7000)]
public sealed class Level4DemoProfile : MonoBehaviour
{
    public static Level4DemoProfile Current { get; private set; }
    public static bool Active => Current != null && Current.isActiveAndEnabled;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() { Current = null; }
    void Awake()
    {
        if (gameObject.scene.name == "Level_4") Current = this;
    }
    void OnDestroy() { if (Current == this) Current = null; }
}
