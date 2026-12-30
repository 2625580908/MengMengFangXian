using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(200)]
public sealed class EnemyPathFollower : MonoBehaviour
{
    public int RoadIndex { get; private set; }
    float roadProgress;
    // A straight transfer deck stretches between its endpoints as either slider moves.
    // Store a fraction there so a waiting enemy stays on the same part of the deck.
    bool OnSlideTransfer => graph != null && graph.roads[RoadIndex] is
        { slideLinks: not 0, mechanism: -1, points: { Length: 2 } };
    public float Distance
    {
        get => OnSlideTransfer ? roadProgress * graph.Length(RoadIndex) : roadProgress;
        private set => roadProgress = OnSlideTransfer ? value / Mathf.Max(.00001f, graph.Length(RoadIndex)) : value;
    }
    public float speed;
    public float hoverHeight;
    public bool Paused { get; set; }
    public bool Waiting { get; private set; }
    public float slowUntil;
    static int nextReservationToken;
    readonly int reservationToken = System.Threading.Interlocked.Increment(ref nextReservationToken);
    TabletopRouteGraph graph;
    EnemyBase enemy;
    bool reverse;
    int occupiedMechanism = -1;
    int reservedMechanism = -1;
    int committedNext = -2;
    sealed class Departing { public int id; public float clearance; }
    readonly List<Departing> departing = new List<Departing>();
    public Vector3 SurfaceLocalPosition => graph != null ? TabletopLevel.Local(graph.Sample(RoadIndex, Distance)) : TabletopLevel.Local(transform.position);
    public int ReservedMechanismId => reservedMechanism;
    public int OccupiedMechanismId => occupiedMechanism;
    public bool HasMechanismReservation(int id) => id >= 0 && reservedMechanism == id;
    public float BodyRadius => enemy != null ? enemy.BodyRadius : .2f;
    public int CapacityUnits => enemy != null ? enemy.CapacityUnits : 1;
    public int FloorId => enemy != null ? enemy.FloorId : 0;
    public bool IsOnRoad => this != null && isActiveAndEnabled && enemy != null && !enemy.isdead;
    internal int TrafficOrder => reservationToken;
    internal float TrafficSpeed => enemy != null ? Mathf.Max(0,speed*enemy.MovementSpeedMultiplier) : 0;
    internal bool CanAdvanceTraffic => IsOnRoad && !Paused && !enemy.IsCrowdControlled && TrafficSpeed > 0;
    public float RemainingDistance
    {
        get
        {
            if (graph == null) return float.PositiveInfinity;
            int next = committedNext >= 0 ? committedNext : graph.chapterOneRules ? graph.NextFor(this, Time.time) : graph.Next(RoadIndex);
            return Mathf.Max(0, graph.Length(RoadIndex) - Distance) +
                (next >= 0 ? graph.DistanceToEnd(next) : graph.roads[RoadIndex].next.Length == 0 ? 0 : float.PositiveInfinity);
        }
    }
    public void ResetPath()
    {
        ReleaseOccupancy();
        graph = TabletopLevel.Instance.Graph;
        enemy = GetComponent<EnemyBase>();
        speed = enemy.speed * TabletopLevel.Instance.enemySpeedScale;
        RoadIndex = 0; Distance = 0; slowUntil = 0; committedNext = -2;
        Paused = Waiting = reverse = false;
        if (graph.chapterOneRules) { graph.Register(this); Distance = graph.EntryDistance(this, RoadIndex); }
        ApplyPose();
    }
    public void Slow(float duration) => slowUntil = Mathf.Max(slowUntil, Time.time + duration);
    public void TeleportTo(int road)
    {
        ReleaseOccupancy();
        RoadIndex = road; Distance = 0; reverse = false; committedNext = -2;
        if (graph.chapterOneRules) { graph.Register(this); Distance = graph.EntryDistance(this, road); }
        ApplyPose();
    }
    void OnDisable() { ReleaseOccupancy(); }
    void ReleaseOccupancy() { ReleaseOccupancy(Time.time); }
    void ReleaseOccupancy(float now)
    {
        if (graph == null) return;
        graph.Mechanism(occupiedMechanism)?.Leave(reservationToken, now);
        graph.Mechanism(reservedMechanism)?.Leave(reservationToken, now);
        reservedMechanism = -1;
        foreach (var item in departing) graph.Mechanism(item.id)?.Leave(reservationToken, now);
        departing.Clear(); occupiedMechanism = -1;
        graph.Unregister(this);
    }
    void LateUpdate() { Advance(Time.deltaTime, Time.time); }
    public void Advance(float deltaTime, float now)
    {
        if (graph == null || enemy == null) return;
        if (enemy.isdead) { ReleaseOccupancy(now); return; }
        if (graph.chapterOneRules) AdvanceChapterOne(deltaTime, now);
        else AdvanceLegacy(deltaTime, now);
        if (enemy.isdead) return;
        enemy.remainingDistance = RemainingDistance;
        ApplyPose();
    }
    void AdvanceChapterOne(float deltaTime, float now)
    {
        graph.Mechanism(occupiedMechanism)?.TickChapterOne(now);
        Waiting = Paused || enemy.IsCrowdControlled || graph.SlideRoadMoving(RoadIndex);
        if (Waiting) return;
        var current = graph.roads[RoadIndex];
        float length = graph.Length(RoadIndex);
        float requested = Mathf.Max(0, speed * enemy.MovementSpeedMultiplier * deltaTime);
        if (current.next.Length == 0)
            requested = Mathf.Min(requested, Mathf.Max(0, length - BodyRadius - .05f - Distance));
        float moved = graph.LimitAdvance(this, requested,deltaTime);
        Distance = Mathf.Min(length, Distance + moved);
        graph.CompleteTrafficMove(this,RoadIndex);
        for (int i = departing.Count - 1; i >= 0; i--)
        {
            departing[i].clearance -= moved;
            if (departing[i].clearance > .00001f) continue;
            graph.Mechanism(departing[i].id)?.Leave(reservationToken, now); departing.RemoveAt(i);
        }
        Waiting = moved + .00001f < requested;
        if (Waiting && occupiedMechanism >= 0 && graph.Mechanism(occupiedMechanism).IsReleasing)
            graph.Mechanism(occupiedMechanism).ReportExitBlocked(now);
        // The base receives the leading body edge; converging lanes never need coincident centers.
        bool arrived = current.next.Length == 0 && length - Distance <= BodyRadius + .05f + .00001f;
        if (!arrived && Distance < length - .00001f) return;
        var mechanism = graph.Mechanism(occupiedMechanism);
        if (mechanism != null && !mechanism.CanExit(reservationToken, now)) { Waiting = true; return; }
        if (current.next.Length == 0) { ApplyPose(); ReleaseOccupancy(now); enemy.EndPath(); return; }
        if (committedNext == -2) committedNext = graph.NextFor(this, now);
        int next = committedNext;
        if (next < 0 || graph.SlideRoadMoving(next) || !graph.CanPlace(this, next, 0, OnSlideTransfer))
        {
            if (mechanism != null) mechanism.ReportExitBlocked(now);
            // No route is committed while waiting upstream of W. Re-read the player's current choice next frame.
            if (graph.compactChoiceSample && reservedMechanism < 0) committedNext = -2;
            Waiting = true; return;
        }
        int admission = graph.roads[next].admissionMechanism;
        if (admission >= 0 && reservedMechanism != admission)
        {
            if (!graph.Mechanism(admission).TryReserve(reservationToken, CapacityUnits, now))
            {
                if (graph.compactChoiceSample) { committedNext = -2; Waiting = true; return; }
                if (current.bypass < 0) throw new System.InvalidOperationException("Missing reserved-inlet bypass: " + current.name);
                committedNext = current.bypass; Waiting = true; return;
            }
            reservedMechanism = admission;
        }
        int nextMechanism = graph.roads[next].mechanism;
        if (nextMechanism != occupiedMechanism)
        {
            var entrance = graph.Mechanism(nextMechanism);
            if (entrance != null && !entrance.TryEnter(reservationToken, CapacityUnits, now))
            {
                // Decision is made at the junction; once entered, a bridge route is never changed.
                if (graph.compactChoiceSample) { committedNext = -2; Waiting = true; return; }
                if (current.bypass < 0) throw new System.InvalidOperationException("Missing first-chapter bypass: " + current.name);
                committedNext = current.bypass; Waiting = true; return;
            }
            if (occupiedMechanism >= 0) departing.Add(new Departing { id = occupiedMechanism, clearance = BodyRadius + graph.Mechanism(occupiedMechanism).exitClearance });
            occupiedMechanism = entrance != null ? nextMechanism : -1;
            if (reservedMechanism == nextMechanism) reservedMechanism = -1;
        }
        int previousRoad = RoadIndex;
        RoadIndex = next; Distance = 0; committedNext = -2;
        graph.CompleteTrafficMove(this,previousRoad);
    }
    void AdvanceLegacy(float deltaTime, float now)
    {
        var road = graph.roads[RoadIndex];
        bool moving = graph.IsMoving(road.mechanism);
        bool desiredReverse = road.reverseMechanism >= 0 && graph.State(road.reverseMechanism);
        if (!moving && desiredReverse != reverse) { Distance = graph.Length(RoadIndex) - Distance; reverse = desiredReverse; }
        bool demo = Level4DemoProfile.Active;
        Waiting = moving || Paused || (demo && enemy.IsCrowdControlled);
        if (!Waiting)
        {
            float length = graph.Length(RoadIndex);
            float multiplier = now < slowUntil ? 0.5f : 1f;
            if (demo) multiplier = now < slowUntil ? Mathf.Min(multiplier, enemy.MovementSpeedMultiplier) : enemy.MovementSpeedMultiplier;
            float step = speed * multiplier * deltaTime;
            Distance = road.portal ? length : Mathf.Min(length, Distance + step);
            if (demo && Distance >= length - .00001f) Distance = length;
            if (Distance >= length)
            {
                if (road.next.Length == 0) { enemy.EndPath(); return; }
                int next = graph.Next(RoadIndex);
                if (next >= 0)
                {
                    RoadIndex = next; Distance = 0;
                    reverse = graph.roads[next].reverseMechanism >= 0 && graph.State(graph.roads[next].reverseMechanism);
                }
                else Waiting = true;
            }
        }
    }
    void ApplyPose()
    {
        Vector3 world = graph.Sample(RoadIndex, Distance, reverse);
        Vector3 ahead = graph.Sample(RoadIndex, Distance + 0.03f, reverse) - world;
        transform.position = world + TabletopLevel.Instance.transform.up * TabletopLevel.Metres(hoverHeight);
        if (ahead.sqrMagnitude > 0.00000001f) transform.rotation = Quaternion.LookRotation(ahead, TabletopLevel.Instance.transform.up);
    }
}
