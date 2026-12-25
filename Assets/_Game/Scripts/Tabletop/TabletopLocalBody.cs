using UnityEngine;
using System.Collections.Generic;

// Rolling projectiles integrate in board space; rotating the board cannot leave them behind.
public sealed class TabletopLocalBody : MonoBehaviour
{
    public Vector3 velocity;
    public bool gravity;
    public bool followRouteSurface;
    void OnEnable() { velocity = Vector3.zero; }
    void FixedUpdate()
    {
        if (TabletopLevel.Instance == null) return;
        Vector3 p = TabletopLevel.Local(transform.position);
        if (followRouteSurface && TryRouteSurface(p + velocity * Time.fixedDeltaTime, out float surface))
        {
            Vector3 onRoad = p + velocity * Time.fixedDeltaTime;
            onRoad.y = surface + .12f;
            velocity.y = 0;
            transform.position = TabletopLevel.World(onRoad);
            return;
        }
        if (gravity) velocity += Vector3.down * 9.81f * Time.fixedDeltaTime;
        Vector3 next = p + velocity * Time.fixedDeltaTime;
        Vector3 delta = TabletopLevel.World(next) - transform.position;
        if (delta.sqrMagnitude > 0 && Physics.Raycast(transform.position, delta.normalized, out var hit, delta.magnitude + TabletopLevel.Metres(0.08f), LayerMask.GetMask("Ground", "Lu"), QueryTriggerInteraction.Ignore))
        {
            next = TabletopLevel.Local(hit.point + hit.normal * TabletopLevel.Metres(0.08f));
            velocity = Vector3.ProjectOnPlane(velocity, TabletopLevel.Instance.transform.InverseTransformDirection(hit.normal));
        }
        transform.position = TabletopLevel.World(next);
    }

    static bool TryRouteSurface(Vector3 point, out float height)
    {
        height = 0;
        float best = float.PositiveInfinity;
        foreach (var road in TabletopLevel.Instance.Graph.roads)
        for (int i = 1; i < road.points.Length; i++)
        {
            Vector3 a = TabletopLevel.Local(road.points[i - 1].World);
            Vector3 b = TabletopLevel.Local(road.points[i].World);
            Vector2 ab = new Vector2(b.x - a.x, b.z - a.z);
            float t = ab.sqrMagnitude > 0 ? Mathf.Clamp01(Vector2.Dot(
                new Vector2(point.x - a.x, point.z - a.z), ab) / ab.sqrMagnitude) : 0;
            Vector3 nearest = Vector3.Lerp(a, b, t);
            float horizontal = Vector2.Distance(new Vector2(point.x, point.z),
                new Vector2(nearest.x, nearest.z));
            float vertical = Mathf.Abs(point.y - nearest.y);
            if (horizontal > .65f || vertical > 1.3f) continue;
            float score = horizontal + vertical * .2f;
            if (score < best) { best = score; height = nearest.y; }
        }
        return best < float.PositiveInfinity;
    }

    // A rolling egg keeps its horizontal direction, while its height follows the connected road.
    // Keeping the source segment prevents an overlapping lower floor from becoming a landing shortcut.
    public sealed class StraightRollPath
    {
        struct Section
        {
            public int road;
            public float from, to, firstHeight, lastHeight;
        }
        readonly List<Section> sections = new List<Section>();
        readonly TabletopRouteGraph graph;
        readonly bool flatFixture;
        readonly float flatHeight;
        public float EndDistance { get; private set; }
        public bool Grounded => !flatFixture;

        public StraightRollPath(Vector3 start, Vector3 direction, float distance)
        {
            graph = TabletopLevel.Instance != null ? TabletopLevel.Instance.Graph : null;
            flatFixture = graph == null;
            flatHeight = start.y - .55f;
            if (flatFixture) { EndDistance = distance; return; }
            direction.y = 0; direction.Normalize();
            int firstRoad = -1, firstSegment = -1;
            float best = float.PositiveInfinity;
            for (int road = 0; road < graph.roads.Length; road++)
            {
                if (!PhysicalRoad(road)) continue;
                var points = graph.roads[road].points;
                for (int segment = 1; segment < points.Length; segment++)
                {
                    Vector3 a = TabletopLevel.Local(points[segment - 1].World), b = TabletopLevel.Local(points[segment].World);
                    Vector3 horizontal = new Vector3(b.x - a.x, 0, b.z - a.z);
                    if (horizontal.sqrMagnitude < .000001f || Vector3.Dot(horizontal.normalized, direction) < .999f) continue;
                    float t = Mathf.Clamp01(Vector3.Dot(new Vector3(start.x - a.x, 0, start.z - a.z), horizontal) / horizontal.sqrMagnitude);
                    Vector3 nearest = Vector3.Lerp(a, b, t);
                    float lateral = Vector2.Distance(new Vector2(start.x, start.z), new Vector2(nearest.x, nearest.z));
                    float vertical = Mathf.Abs(start.y - nearest.y);
                    if (lateral > .65f || vertical > 1.3f || nearest.y > start.y + .2f) continue;
                    float score = lateral + vertical * 2f;
                    if (score < best) { best = score; firstRoad = road; firstSegment = segment; }
                }
            }
            if (firstRoad < 0) return;
            var visited = new HashSet<int>();
            int current = firstRoad, part = firstSegment;
            while (current >= 0 && visited.Add(current))
            {
                var points = graph.roads[current].points;
                for (; part < points.Length; part++)
                {
                    Vector3 a = TabletopLevel.Local(points[part - 1].World), b = TabletopLevel.Local(points[part].World);
                    Vector3 horizontal = new Vector3(b.x - a.x, 0, b.z - a.z);
                    if (horizontal.sqrMagnitude < .000001f)
                    {
                        if (Mathf.Abs(b.y - a.y) > .001f) return;
                        continue;
                    }
                    if (Vector3.Dot(horizontal.normalized, direction) < .999f) return;
                    float from = Vector3.Dot(a - start, direction), to = Vector3.Dot(b - start, direction);
                    if (to <= 0) continue;
                    if (sections.Count > 0 && from > EndDistance + .02f) return;
                    sections.Add(new Section { road = current, from = from, to = to, firstHeight = a.y, lastHeight = b.y });
                    EndDistance = Mathf.Min(distance, to);
                    if (to >= distance) return;
                }
                int nextRoad = -1;
                Vector3 end = points[points.Length - 1].World;
                foreach (int next in graph.roads[current].next)
                {
                    if (!graph.Available(next) || !PhysicalRoad(next) || !ForwardEntry(next, direction)) continue;
                    if (Vector3.Distance(end, graph.roads[next].points[0].World) / TabletopLevel.UnitScale <= .03f)
                    { nextRoad = next; break; }
                }
                current = nextRoad; part = 1;
            }
        }
        bool PhysicalRoad(int index)
        {
            var road = graph.roads[index];
            return road.mechanism < 0 || graph.Available(index);
        }
        bool ForwardEntry(int index, Vector3 direction)
        {
            var points = graph.roads[index].points;
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 step = TabletopLevel.Local(points[i].World) - TabletopLevel.Local(points[i - 1].World);
                Vector3 horizontal = new Vector3(step.x, 0, step.z);
                if (horizontal.sqrMagnitude > .000001f) return Vector3.Dot(horizontal.normalized, direction) >= .999f;
                if (Mathf.Abs(step.y) > .001f) return false;
            }
            return false;
        }
        public bool TryHeight(float along, out float height)
        {
            height = flatHeight;
            if (flatFixture) return along >= 0 && along <= EndDistance + .0001f;
            if (along < 0 || along > EndDistance + .0001f) return false;
            foreach (var section in sections)
            {
                // The initial short offset is the original throw position beside the road lip.
                if (along > section.to + .0001f) continue;
                if (!PhysicalRoad(section.road)) return false;
                height = Mathf.Lerp(section.firstHeight, section.lastHeight,
                    Mathf.Clamp01((along - section.from) / (section.to - section.from)));
                return true;
            }
            return false;
        }
        public bool CanAdvance(float first, float last)
        {
            if (flatFixture) return true;
            foreach (var section in sections)
                if (section.to >= first - .0001f && section.from <= last + .0001f && !PhysicalRoad(section.road)) return false;
            return true;
        }
        public bool Contains(Vector3 start, Vector3 direction, Vector3 enemySurface, float first, float last)
        {
            direction.y = 0; direction.Normalize();
            Vector3 delta = enemySurface - start;
            float along = Vector3.Dot(delta, direction);
            if (along < first - .0001f || along > last + .0001f || !TryHeight(along, out float height)) return false;
            Vector3 lateral = new Vector3(delta.x, 0, delta.z) - direction * along;
            return lateral.sqrMagnitude <= .09f + .000001f && Mathf.Abs(enemySurface.y - height) <= .3f;
        }
    }
}
