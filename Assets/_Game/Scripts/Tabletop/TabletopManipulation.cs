using UnityEngine;

[DefaultExecutionOrder(150)]
public sealed class TabletopManipulation : MonoBehaviour
{
    public enum Mode { Idle, Moving, Rotating }
    public Mode State => first == null ? Mode.Idle : second == null ? Mode.Moving : Mode.Rotating;
    public TabletopHandle handle;
    TabletopPointer first, second;
    Vector3 handStart, rootStart, direction;
    Quaternion rotationStart;
    bool validDirection;
    float sizeStart, handDistance;
    Vector3 centerStart;
    TabletopLevel level;
    void Awake() { level = GetComponent<TabletopLevel>(); }
    public bool Contains(TabletopPointer pointer) => first == pointer || second == pointer;
    public bool Begin(TabletopPointer pointer)
    {
        if (Contains(pointer) || second != null || level.InteractionBlocked) return false;
        if (first == null) { first = pointer; RebaseMove(); }
        else { second = pointer; RebaseRotation(); }
        Debug.Log($"[MR input] manipulation {State}");
        return true;
    }
    public void End(TabletopPointer pointer)
    {
        if (!Contains(pointer)) return;
        if (pointer == first) first = second;
        second = null;
        if (first != null) RebaseMove();
        Debug.Log($"[MR input] manipulation {State}");
    }
    public void Cancel()
    {
        var a = first; var b = second;
        first = second = null;
        if (a != null) a.CancelGesture();
        if (b != null) b.CancelGesture();
    }
    void RebaseMove() { handStart = first.HandPosition; rootStart = transform.position; rotationStart = transform.rotation; }
    Vector3 HandDirection() => Vector3.ProjectOnPlane(second.HandPosition - first.HandPosition, Vector3.up);
    void RebaseRotation() { direction = HandDirection(); validDirection = direction.magnitude >= .1f; rotationStart = transform.rotation; rootStart = transform.position; sizeStart = level.SizeRatio; handDistance = direction.magnitude; centerStart = handle.transform.position; }
    void LateUpdate()
    {
        if (level.InteractionBlocked) { Cancel(); return; }
        if (first == null) return;
        if (second == null) level.SetWorldPose(rootStart + first.HandPosition - handStart, rotationStart);
        else
        {
            var current = HandDirection();
            if (current.magnitude < .1f) validDirection = false;
            else if (!validDirection) RebaseRotation();
            else
            {
                float desiredSize = Mathf.Clamp(sizeStart * current.magnitude / handDistance, .5f, 1f);
                level.SetSize(Mathf.Lerp(level.SizeRatio, desiredSize, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime)));
                var rotation = Quaternion.AngleAxis(Vector3.SignedAngle(direction, current, Vector3.up), Vector3.up) * rotationStart;
                level.SetWorldPose(transform.position, rotation);
                level.SetWorldPose(transform.position + centerStart - handle.transform.position, rotation);
            }
        }
        if (handle != null) handle.Hover();
    }
    void OnDisable() { Cancel(); }
}
