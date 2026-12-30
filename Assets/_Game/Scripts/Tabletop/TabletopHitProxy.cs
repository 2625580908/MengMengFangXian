using UnityEngine;

// Authored in the visible model's local frame, never derived from stale world physics bounds.
public sealed class TabletopHitProxy : MonoBehaviour
{
    public TabletopTarget target;
    [SerializeField] bool useAuthoredSize;
    BoxCollider box;
    Vector3 authoredSize;
    public void RefreshSize()
    {
        if (target == null || target.id < 0 || useAuthoredSize) return;
        if (box == null) { box = GetComponent<BoxCollider>(); if (box == null) return; authoredSize = box.size; }
        var scale = transform.lossyScale;
        box.size = new Vector3(Mathf.Max(authoredSize.x, .06f / Mathf.Abs(scale.x)),
            Mathf.Max(authoredSize.y, .06f / Mathf.Abs(scale.y)), Mathf.Max(authoredSize.z, .06f / Mathf.Abs(scale.z)));
    }
}
