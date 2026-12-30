using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class TabletopRouteGraph : MonoBehaviour
{
    const float ContactTolerance = .00001f; // In tabletop units.

    [Serializable] public class Point
    {
        public Transform frame;
        public Vector3 local;
        public Vector3 World => frame.TransformPoint(local);
    }
    [Serializable] public class Road
    {
        public string name;
        public Point[] points;
        public int[] next = Array.Empty<int>();
        public int mechanism = -1;
        public int condition = -1;
        public bool alternate;
        public int condition2 = -1;
        public bool alternate2;
        public bool portal;
        public int reverseMechanism = -1;
        // First-chapter junction: next contains the controlled route; bypass is always a fixed road.
        public int bypass = -1;
        public int lane;
        // Reserve the downstream M1 before traversing its fixed approach; the bridge itself owns occupancy.
        public int admissionMechanism = -1;
        // Fixed transfer deck meets one or both moving slopes; bit i refers to slider i.
        public int slideLinks;
    }
    public Road[] roads;
    public bool chapterOneRules;
    // Only the compact 1-1 sample waits at W instead of taking the historical fixed bypass.
    public bool compactChoiceSample;
    readonly List<EnemyPathFollower> followers = new List<EnemyPathFollower>();
    sealed class JunctionPass
    {
        public EnemyPathFollower owner;
        public int incomingRoad;
        public bool entered, crossed;
        public float clearance;
    }
    readonly Dictionary<int,JunctionPass> junctions = new Dictionary<int,JunctionPass>();
    public int JunctionOwnerCount => junctions.Count;
    readonly Dictionary<int, TabletopMechanism> mechanisms = new Dictionary<int, TabletopMechanism>();
    public void Register(TabletopMechanism mechanism) { mechanisms[mechanism.id] = mechanism; }
    public TabletopMechanism Mechanism(int id) => mechanisms.TryGetValue(id, out var value) ? value : null;
    public void Register(EnemyPathFollower follower)
    {
        followers.RemoveAll(other => other == null);
        if (!followers.Contains(follower)) followers.Add(follower);
    }
    public void Unregister(EnemyPathFollower follower)
    {
        followers.Remove(follower);
        var released = new List<int>();
        foreach (var pair in junctions)
            if (pair.Value.owner == follower && !ContinueIncoming(pair.Value,pair.Key)) released.Add(pair.Key);
        foreach (int key in released) junctions.Remove(key);
    }
    float JunctionClearance(EnemyPathFollower follower)
    {
        float radius = follower.BodyRadius;
        foreach (var other in followers)
            if (other != null && other.IsOnRoad && other.FloorId == follower.FloorId && roads[other.RoadIndex].lane == roads[follower.RoadIndex].lane)
                radius = Mathf.Max(radius,other.BodyRadius);
        return follower.BodyRadius + radius + .05f;
    }
    bool Feeds(int road,int junction)
    {
        foreach (int next in roads[road].next) if (next == junction) return true;
        return roads[road].bypass == junction;
    }
    bool IsMerge(int junction)
    {
        int incoming = 0;
        for (int i=0;i<roads.Length;i++) if (Feeds(i,junction) && ++incoming > 1) return true;
        return false;
    }
    float JunctionStopDistance(int road,int junction,float clearance)
    {
        clearance += .001f; // Positive numerical guard; the collision spacing itself is unchanged.
        var node = roads[junction].points[0].World;
        var points = roads[road].points;
        float distance = 0;
        // Arc distance alone is unsafe across a slope/corner: stop at the actual sphere boundary.
        for (int i=1;i<points.Length;i++)
        {
            var from = points[i-1].World; var to = points[i].World;
            if (Vector3.Distance(from,node)/TabletopLevel.UnitScale <= clearance) return distance;
            float length = Vector3.Distance(from,to)/TabletopLevel.UnitScale;
            float fraction = ClearFraction(from,to,node,TabletopLevel.Metres(clearance));
            if (fraction < 1 || Vector3.Distance(to,node)/TabletopLevel.UnitScale <= clearance)
                return distance + length*fraction;
            distance += length;
        }
        return distance;
    }
    public string DescribeJunctions()
    {
        var descriptions = new List<string>();
        foreach (var pair in junctions)
        {
            var pass = pair.Value; var owner = pass.owner;
            descriptions.Add("merge="+pair.Key+" owner="+(owner == null ? "destroyed" : owner.TrafficOrder+" road="+owner.RoadIndex+" distance="+owner.Distance.ToString("F6"))+
                " incoming="+pass.incomingRoad+" entered="+pass.entered+" crossed="+pass.crossed+" clearance="+pass.clearance.ToString("F6"));
        }
        return string.Join(" | ",descriptions);
    }
    bool ContinueIncoming(JunctionPass pass,int junction)
    {
        if (!Level4DemoProfile.Active) return false;
        EnemyPathFollower following = null;
        foreach (var candidate in followers)
        {
            if (candidate == null || !candidate.IsOnRoad || candidate.RoadIndex != pass.incomingRoad) continue;
            float boundary = JunctionStopDistance(candidate.RoadIndex,junction,JunctionClearance(candidate));
            if (candidate.Distance <= boundary + .00001f) continue;
            if (following == null || candidate.Distance > following.Distance) following = candidate;
        }
        if (following == null) return false;
        // This body already entered under the old pass, even if it is now paused or frozen.
        pass.owner = following; pass.entered = true; pass.crossed = false;
        pass.clearance = JunctionClearance(following);
        return true;
    }
    public void CompleteTrafficMove(EnemyPathFollower follower,int previousRoad)
    {
        var released = new List<int>();
        foreach (var pair in junctions)
        {
            var pass = pair.Value;
            if (pass.owner == null || !pass.owner.IsOnRoad)
            { if (!ContinueIncoming(pass,pair.Key)) released.Add(pair.Key); continue; }
            if (pass.owner != follower) continue;
            pass.clearance = Mathf.Max(pass.clearance,JunctionClearance(follower));
            float gap = Vector3.Distance(Sample(follower.RoadIndex,follower.Distance),roads[pair.Key].points[0].World)/TabletopLevel.UnitScale;
            if (gap <= pass.clearance + .00001f) pass.entered = true;
            if (follower.RoadIndex == pair.Key && previousRoad != pair.Key) pass.crossed = true;
            if (pass.crossed && gap >= pass.clearance)
            {
                if (!ContinueIncoming(pass,pair.Key)) released.Add(pair.Key);
            }
            else if (!pass.entered && gap > pass.clearance + .00001f) released.Add(pair.Key);
        }
        foreach (int key in released) junctions.Remove(key);
    }
    float LimitForJunction(EnemyPathFollower follower,float requested,float deltaTime)
    {
        if (requested <= 0) return requested;
        foreach (int junction in roads[follower.RoadIndex].next)
        {
            if (!Available(junction) || !IsMerge(junction)) continue;
            float stop = JunctionClearance(follower);
            float stopDistance = JunctionStopDistance(follower.RoadIndex,junction,stop);
            if (follower.Distance+requested < stopDistance) continue;
            if (junctions.TryGetValue(junction,out var pass) && (pass.owner == null || !pass.owner.IsOnRoad))
            { if (!ContinueIncoming(pass,junction)) { junctions.Remove(junction); pass = null; } }
            // A following body on the same approach is already separated by SweepAdvance.
            // Holding it behind the empty-node clearance again doubles the outgoing queue gap.
            if (Level4DemoProfile.Active && pass != null && pass.crossed && follower.RoadIndex == pass.incomingRoad) continue;
            if (pass == null)
            {
                EnemyPathFollower first = null; float best = float.PositiveInfinity;
                foreach (var candidate in followers)
                {
                    if (candidate == null || !candidate.CanAdvanceTraffic || !Feeds(candidate.RoadIndex,junction)) continue;
                    float distance = Mathf.Max(0,JunctionStopDistance(candidate.RoadIndex,junction,JunctionClearance(candidate))-candidate.Distance);
                    if (distance > candidate.TrafficSpeed*deltaTime + .00001f) continue;
                    bool behind = false;
                    foreach (var other in followers)
                        if (other != null && other != candidate && other.IsOnRoad && other.RoadIndex == candidate.RoadIndex && other.Distance > candidate.Distance)
                        { behind = true; break; }
                    if (behind) continue;
                    float eta = distance/Mathf.Max(.00001f,candidate.TrafficSpeed);
                    if (eta < best-.00001f || (Mathf.Abs(eta-best)<=.00001f && (first == null || candidate.TrafficOrder < first.TrafficOrder)))
                    { first = candidate; best = eta; }
                }
                // Only actual movement commits a pass; previews and waiting candidates never allocate one.
                if (first == follower) { pass = new JunctionPass { owner=follower,incomingRoad=follower.RoadIndex,clearance=stop }; junctions.Add(junction,pass); }
            }
            if (pass == null || pass.owner != follower) requested = Mathf.Min(requested,Mathf.Max(0,stopDistance-follower.Distance));
        }
        return requested;
    }
    public int UncommittedEntrantCount
    {
        get
        {
            int count = 0;
            foreach (var follower in followers)
                if (follower != null && follower.IsOnRoad && follower.RoadIndex == 0) count++;
            return count;
        }
    }
    public bool CanSpawn(int road, float radius, int floor)
    {
        var point = Sample(road, 0);
        foreach (var other in followers)
            if (other != null && other.IsOnRoad && other.FloorId == floor && roads[other.RoadIndex].lane == roads[road].lane &&
                Vector3.Distance(point, Sample(other.RoadIndex, other.Distance)) / TabletopLevel.UnitScale < radius + other.BodyRadius + .05f - .00001f)
                return false;
        return true;
    }
    public float EntryDistance(EnemyPathFollower follower, int road)
    {
        if (roads[road].points.Length < 2 || Vector3.Distance(roads[road].points[0].World, roads[road].points[1].World) < .000001f)
            throw new InvalidOperationException("Spawn road requires a nonzero first segment: " + roads[road].name);
        if (compactChoiceSample)
        {
            if (!CanPlace(follower, road, 0)) throw new InvalidOperationException("Compact source must hold an enemy until its spawn point is clear");
            return 0;
        }
        float distance = 0;
        foreach (var other in followers)
            if (other != follower && other.IsOnRoad && other.RoadIndex == road && other.Distance < distance + follower.BodyRadius + other.BodyRadius + .05f)
                distance = Mathf.Min(distance, other.Distance - follower.BodyRadius - other.BodyRadius - .05f);
        while (!CanPlace(follower, road, distance)) distance -= follower.BodyRadius * 2 + .05f;
        return distance;
    }
    public int NextFor(EnemyPathFollower follower, float now)
    {
        var road = roads[follower.RoadIndex];
        int selected = Next(follower.RoadIndex);
        if (selected >= 0)
        {
            int admission = roads[selected].admissionMechanism >= 0 ? roads[selected].admissionMechanism : roads[selected].mechanism;
            var mechanism = Mechanism(admission);
            if (mechanism == null || admission == road.mechanism || follower.HasMechanismReservation(admission) ||
                (mechanism.EntryRejection(follower.CapacityUnits, now) == MechanismRejection.None && CanPlace(follower, selected, 0))) return selected;
        }
        if (selected < 0)
            foreach (int candidate in road.next)
            {
                var unavailable = Mechanism(roads[candidate].admissionMechanism >= 0 ? roads[candidate].admissionMechanism : roads[candidate].mechanism);
                if (unavailable != null) { unavailable.EntryRejection(follower.CapacityUnits, now); break; }
            }
        if (compactChoiceSample) return -1;
        if (road.bypass >= 0) return road.bypass;
        if (road.next.Length > 0 && (selected < 0 || roads[selected].mechanism >= 0))
            throw new InvalidOperationException("First-chapter junction requires an available fixed bypass: " + road.name);
        return selected;
    }
    public bool CanPlace(EnemyPathFollower follower, int road, float distance, bool crossingSlideSeam = false)
    {
        var point = Sample(road, distance);
        foreach (var other in followers)
        {
            // A shortening transfer can compress the queue. Let its front step off the
            // seam so the followers behind it have room to separate again.
            if (crossingSlideSeam && other != null && other.RoadIndex == follower.RoadIndex && other.Distance < follower.Distance)
                continue;
            if (other != follower && other.IsOnRoad && roads[other.RoadIndex].lane == roads[road].lane && other.FloorId == follower.FloorId &&
                Vector3.Distance(point, Sample(other.RoadIndex, other.Distance)) / TabletopLevel.UnitScale < follower.BodyRadius + other.BodyRadius + .05f - ContactTolerance) return false;
        }
        return true;
    }
    // ponytail: scan active enemies for the MVP; add spatial buckets only if profiling larger waves requires them.
    public float LimitAdvance(EnemyPathFollower follower, float requested,float deltaTime=0)
    {
        return SweepAdvance(follower,chapterOneRules || Level4DemoProfile.Active ? LimitForJunction(follower,requested,deltaTime) : requested);
    }
    float SweepAdvance(EnemyPathFollower follower,float requested)
    {
        float start = follower.Distance;
        float target = Mathf.Min(Length(follower.RoadIndex), start + requested);
        var road = roads[follower.RoadIndex];
        float cursor = start;
        // Sweep each authored straight segment so large frames cannot skip a frozen enemy or a corner.
        while (cursor < target - .000001f)
        {
            float boundary = 0;
            for (int i = 1; i < road.points.Length; i++)
            {
                boundary += Vector3.Distance(road.points[i - 1].World, road.points[i].World) / TabletopLevel.UnitScale;
                if (boundary > cursor + .000001f) break;
            }
            float end = Mathf.Min(target, boundary);
            if (end <= cursor) break;
            Vector3 from = Sample(follower.RoadIndex, cursor), to = Sample(follower.RoadIndex, end);
            float fraction = 1;
            foreach (var other in followers)
            {
                if (other == follower || !other.IsOnRoad || roads[other.RoadIndex].lane != road.lane || other.FloorId != follower.FloorId) continue;
                float radius = TabletopLevel.Metres(follower.BodyRadius + other.BodyRadius + .05f);
                fraction = Mathf.Min(fraction, ClearFraction(from, to, Sample(other.RoadIndex, other.Distance), radius));
            }
            cursor += (end - cursor) * fraction;
            if (fraction < 1) break;
        }
        return Mathf.Max(0, cursor - start);
    }
    static float ClearFraction(Vector3 from, Vector3 to, Vector3 obstacle, float radius)
    {
        Vector3 delta = to - from, offset = from - obstacle;
        float a = delta.sqrMagnitude, b = Vector3.Dot(offset, delta), c = offset.sqrMagnitude - radius * radius;
        if (a < .0000000001f || b >= 0) return 1;
        float discriminant = b * b - a * c;
        // A nearly tangent turn can start microscopically inside the contact sphere
        // after the following enemy sweeps to its edge. Treat that graze as clear.
        float tolerance = TabletopLevel.Metres(ContactTolerance);
        if (discriminant <= a * tolerance * (2 * radius - tolerance)) return 1;
        return c <= 0 ? 0 : Mathf.Clamp01((-b - Mathf.Sqrt(discriminant)) / a);
    }
    readonly Dictionary<int, bool> states = new Dictionary<int, bool>();
    readonly HashSet<int> moving = new HashSet<int>();
    public int Revision { get; private set; }
    public bool State(int id) => states.TryGetValue(id, out bool value) && value;
    public bool IsMoving(int id) => moving.Contains(id);
    public bool SlideRoadMoving(int index)
    {
        var road = roads[index];
        return ((road.slideLinks & 1) != 0 && IsMoving(0)) || ((road.slideLinks & 2) != 0 && IsMoving(1));
    }
    public void Begin(int id) { moving.Add(id); Revision++; }
    public void Complete(int id, bool alternate) { moving.Remove(id); states[id] = alternate; Revision++; }
    public bool Available(int index)
    {
        Road road = roads[index];
        // Slider routes stay reachable during motion; enemies wait at the physical seam instead.
        return (road.slideLinks != 0 || !IsMoving(road.mechanism)) && (road.condition < 0 || State(road.condition) == road.alternate) && (road.condition2 < 0 || State(road.condition2) == road.alternate2);
    }
    public float Length(int index)
    {
        var p = roads[index].points;
        float length = 0;
        for (int i = 1; i < p.Length; i++)
            length += Vector3.Distance(p[i - 1].World, p[i].World) / TabletopLevel.UnitScale;
        return length;
    }
    public Vector3 Sample(int index, float distance, bool reverse = false)
    {
        var p = roads[index].points;
        float remaining = reverse ? Mathf.Max(0, Length(index) - distance) : distance;
        for (int i = 1; i < p.Length; i++)
        {
            float length = Vector3.Distance(p[i - 1].World, p[i].World) / TabletopLevel.UnitScale;
            if (remaining <= length) return Vector3.LerpUnclamped(p[i - 1].World, p[i].World, length > 0 ? remaining / length : 1);
            remaining -= length;
        }
        return p[p.Length - 1].World;
    }
    // Small, explicitly authored directed graph: shortest remaining route, no proximity connections.
    public float DistanceToEnd(int index, HashSet<int> visiting = null)
    {
        if (!Available(index)) return float.PositiveInfinity;
        visiting = visiting ?? new HashSet<int>();
        if (!visiting.Add(index)) return float.PositiveInfinity;
        float tail = roads[index].next.Length == 0 ? 0 : float.PositiveInfinity;
        foreach (int next in roads[index].next) tail = Mathf.Min(tail, DistanceToEnd(next, visiting));
        if (chapterOneRules && roads[index].bypass >= 0) tail = Mathf.Min(tail, DistanceToEnd(roads[index].bypass, visiting));
        visiting.Remove(index);
        return (roads[index].portal ? 0 : Length(index)) + tail;
    }
    public int Next(int index)
    {
        int selected = -1;
        float best = float.PositiveInfinity;
        foreach (int next in roads[index].next)
        {
            float distance = DistanceToEnd(next);
            if (distance < best) { selected = next; best = distance; }
        }
        return selected;
    }
}
