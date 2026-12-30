using System;
using UnityEngine;

public static class TabletopAim
{
    public const float MaxDistance = 3f;
    public struct Hit
    {
        public RaycastHit physics;
        public TabletopTarget target;
        public TabletopHandle handle;
        public bool blocked;
    }
    static bool Relevant(Collider collider, TabletopLevel level)
    {
        if (!collider.transform.IsChildOf(level.transform)) return false;
        if (collider.GetComponent<TabletopHitProxy>() != null || collider.GetComponentInParent<TabletopHandle>() != null) return true;
        if (collider.isTrigger) return false;
        var renderer = collider.GetComponent<Renderer>();
        return renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy;
    }
    public static bool Visible(Vector3 origin, Vector3 point, TabletopTarget target, TabletopLevel level)
    {
        var delta = point - origin;
        foreach (var h in Physics.RaycastAll(origin, delta.normalized, delta.magnitude - .002f, ~0, QueryTriggerInteraction.Collide))
        {
            if (!Relevant(h.collider, level)) continue;
            if (h.collider.GetComponentInParent<TabletopTarget>() == target) continue;
            if (h.collider.GetComponent<TabletopHitProxy>()?.target == target) continue;
            return false;
        }
        return true;
    }
    public static Hit Resolve(Ray ray, TabletopLevel level)
    {
        var result = new Hit();
        var hits = Physics.RaycastAll(ray, MaxDistance, ~0, QueryTriggerInteraction.Collide);
        Array.Sort(hits, (a,b) => a.distance.CompareTo(b.distance));
        foreach (var h in hits)
        {
            if (!Relevant(h.collider, level)) continue;
            result.physics = h;
            result.target = h.collider.GetComponent<TabletopHitProxy>()?.target;
            if (result.target == null) result.target = h.collider.GetComponentInParent<TabletopTarget>();
            result.handle = h.collider.GetComponentInParent<TabletopHandle>();
            result.blocked = result.target == null && result.handle == null;
            break;
        }
        if (result.target != null) return result;
        float bestOffset = float.PositiveInfinity, bestDistance = float.PositiveInfinity;
        // Assist authored controls and the chapter towers, never the whole board.
        foreach (var h in Physics.SphereCastAll(ray, .02f, MaxDistance, ~0, QueryTriggerInteraction.Collide))
        {
            var proxy = h.collider.GetComponent<TabletopHitProxy>();
            if (proxy == null || proxy.target == null || (proxy.target.id < 0 && !level.ChapterBoardControls) ||
                !proxy.transform.IsChildOf(level.transform)) continue;
            float along = Vector3.Dot(h.point - ray.origin, ray.direction);
            float offset = Vector3.Distance(h.point, ray.GetPoint(along));
            if (!Visible(ray.origin, h.point, proxy.target, level)) continue;
            if (offset > bestOffset + .0001f || Mathf.Abs(offset - bestOffset) <= .0001f && along >= bestDistance) continue;
            bestOffset = offset; bestDistance = along;
            result = new Hit { physics = h, target = proxy.target };
        }
        return result;
    }
}
