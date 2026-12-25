using UnityEngine;
#if UNITY_EDITOR
using System;
using UnityEditor;
#endif

[ExecuteAlways]
public sealed class TabletopRangePreview : MonoBehaviour
{
#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        var level = GetComponent<TabletopLevel>();
        if (level == null) return;
        foreach (var tower in GetComponentsInChildren<TurretShoot>(true))
        {
            if (!tower.gameObject.activeInHierarchy) continue;
            var slot = tower.GetComponent<CuteDefense.Runtime.TowerSlotBinding>();
            var config = slot != null ? slot.Preview() : null;
            float shownRange = config != null ? config.Range : tower.range;
            float shownVertical = config != null ? config.VerticalRange : tower.verticalRange;
            var projectile = tower.bulletPrefab != null ? tower.bulletPrefab.GetComponent<Projectile>() : null;
            bool octopus = config != null ? config.Kind == CuteDefense.Data.AttackKind.Splash : projectile != null && projectile.explosionRadius > 0;
            float explosion = config != null ? config.Stage(slot.PreviewLevel()).radius : projectile != null ? projectile.explosionRadius : 0;
            Color color = octopus ? new Color(1f, .3f, .28f, .9f) : new Color(.1f, .75f, 1f, .9f);
            float radius = shownRange * level.transform.lossyScale.x;
            float yRadius = (shownVertical > 0f ? shownVertical : shownRange) * level.transform.lossyScale.x;
            Handles.color = color;
            Gizmos.color = color;
            Gizmos.matrix = Matrix4x4.TRS(tower.transform.position, level.transform.rotation,
                new Vector3(radius, yRadius, radius));
            Gizmos.DrawWireSphere(Vector3.zero, 1f);
            Gizmos.matrix = Matrix4x4.identity;
            Handles.DrawWireDisc(tower.transform.position, level.transform.up, radius);
            Handles.DrawLine(tower.transform.position - level.transform.up * yRadius,
                tower.transform.position + level.transform.up * yRadius);
            float localY = level.transform.InverseTransformPoint(tower.transform.position).y;
            Handles.Label(tower.transform.position + level.transform.up * .025f,
                octopus ? $"章鱼 椭球 {shownRange:0.0}×{shownVertical:0.0} / 命中爆炸 {explosion:0.0}"
                    : $"射击塔 椭球 {shownRange:0.0}×{shownVertical:0.0}");
            Vector3 center = level.transform.InverseTransformPoint(tower.transform.position);
            float localYRadius = shownVertical > 0f ? shownVertical : shownRange;
            DrawCoveredRoads(level, p =>
            {
                Vector3 d = level.transform.InverseTransformPoint(p) - center;
                return (d.x * d.x + d.z * d.z) / (shownRange * shownRange) +
                    d.y * d.y / (localYRadius * localYRadius) <= 1f;
            }, color);
        }
        foreach (var tower in GetComponentsInChildren<TurretThrowStone>(true))
        {
            if (!tower.gameObject.activeInHierarchy) continue;
            var trigger = tower.GetComponent<BoxCollider>();
            if (trigger == null) continue;
            Gizmos.color = new Color(1f, .7f, .15f, .85f);
            Gizmos.matrix = trigger.transform.localToWorldMatrix;
            Gizmos.DrawWireCube(trigger.center, trigger.size);
            Gizmos.matrix = Matrix4x4.identity;
            Handles.color = Gizmos.color;
            Handles.ArrowHandleCap(0, tower.transform.position,
                Quaternion.LookRotation(tower.transform.forward),
                1.2f * level.transform.lossyScale.x, EventType.Repaint);
            Handles.Label(tower.transform.position + level.transform.up * .025f,
                $"小鸡 定向触发盒 {trigger.size.z:0.0}×{trigger.size.x:0.0}×{trigger.size.y:0.0}");
            DrawCoveredRoads(level, p =>
            {
                Vector3 q = trigger.transform.InverseTransformPoint(p) - trigger.center;
                Vector3 half = trigger.size * .5f;
                return Mathf.Abs(q.x) <= half.x && Mathf.Abs(q.y) <= half.y && Mathf.Abs(q.z) <= half.z;
            }, Gizmos.color);
        }
        foreach (var laser in GetComponentsInChildren<TurretLazer>(true))
        {
            if (!laser.gameObject.activeInHierarchy) continue;
            var slot = laser.GetComponent<CuteDefense.Runtime.TowerSlotBinding>();
            var config = slot != null ? slot.Preview() : null;
            float shownRadius = config != null ? config.Range : laser.detectionRadius;
            Vector3 a = laser.beacon_0.position, b = laser.beacon_1.position;
            float radius = shownRadius * level.transform.lossyScale.x;
            Handles.color = new Color(1f, .85f, .2f, .9f);
            Gizmos.color = Handles.color;
            Gizmos.DrawWireSphere(a, radius);
            Gizmos.DrawWireSphere(b, radius);
            Gizmos.DrawLine(a + level.transform.up * radius, b + level.transform.up * radius);
            Gizmos.DrawLine(a - level.transform.up * radius, b - level.transform.up * radius);
            Handles.Label((a + b) * .5f + level.transform.up * radius,
                $"激光 胶囊半径 {shownRadius:0.0}");
            DrawCoveredRoads(level, p =>
            {
                Vector3 ab = b - a;
                Vector3 closest = a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
                return Vector3.Distance(p, closest) <= radius;
            }, Gizmos.color);
        }
        Gizmos.matrix = Matrix4x4.identity;
    }

    static void DrawCoveredRoads(TabletopLevel level, Func<Vector3, bool> inside, Color color)
    {
        Handles.color = color;
        foreach (var road in level.Graph.roads)
        for (int i = 1; i < road.points.Length; i++)
        {
            Vector3 a = road.points[i - 1].World, b = road.points[i].World;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) /
                (level.transform.lossyScale.x * .2f)));
            Vector3 previous = a;
            for (int step = 1; step <= steps; step++)
            {
                Vector3 current = Vector3.Lerp(a, b, (float)step / steps);
                if (inside(previous) && inside(current))
                    Handles.DrawAAPolyLine(3f, previous + level.transform.up * .003f,
                        current + level.transform.up * .003f);
                previous = current;
            }
        }
    }
#endif
}
