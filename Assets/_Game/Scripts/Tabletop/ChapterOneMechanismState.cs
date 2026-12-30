using System;
using System.Collections.Generic;

public enum ChapterOneMechanismKind { Legacy, M1, M5 }
public enum MechanismRejection { None, Occupied, Moving, Cooldown, Capacity, Releasing, Empty, Inactive }

// Clock and occupant IDs are explicit so the exact runtime state machine can run without Unity.
public sealed class ChapterOneMechanismState
{
    readonly Dictionary<int, int> occupants = new Dictionary<int, int>();
    readonly Dictionary<int, int> reservations = new Dictionary<int, int>();
    readonly List<int> order = new List<int>();
    public ChapterOneMechanismKind Kind { get; }
    public int Capacity { get; }
    public int OccupiedUnits { get; private set; }
    public int OccupantCount => occupants.Count;
    public int ReservedUnits { get; private set; }
    public int ReservationCount => reservations.Count;
    public bool Alternate { get; private set; }
    public bool Moving { get; private set; }
    public bool Releasing { get; private set; }
    public float Deadline { get; private set; }
    public float CooldownUntil { get; private set; }
    public float MovingUntil { get; private set; }
    public MechanismRejection LastRejection { get; private set; }
    float nextReleaseAt;
    readonly bool useCooldown;
    public ChapterOneMechanismState(ChapterOneMechanismKind kind, int capacity = 0, bool initialAlternate = false, bool useCooldown = true)
    {
        Kind = kind; Capacity = capacity > 0 ? capacity : kind == ChapterOneMechanismKind.M5 ? 4 : 6;
        Alternate = initialAlternate;
        this.useCooldown = useCooldown;
    }
    public void Tick(float now)
    {
        if (Moving && now >= MovingUntil)
        {
            Moving = false; Alternate = !Alternate; CooldownUntil = useCooldown ? MovingUntil + 4f : 0;
        }
        if (Kind == ChapterOneMechanismKind.M5 && OccupantCount > 0 && now >= Deadline) Releasing = true;
    }
    public bool TrySwitch(float now)
    {
        Tick(now);
        LastRejection = OccupantCount > 0 || ReservationCount > 0 ? MechanismRejection.Occupied : Moving ? MechanismRejection.Moving :
            now < CooldownUntil ? MechanismRejection.Cooldown : MechanismRejection.None;
        if (LastRejection != MechanismRejection.None) return false;
        Moving = true; MovingUntil = now + .6f; return true;
    }
    public MechanismRejection EntryRejection(int units, float now)
    {
        Tick(now);
        return Moving ? MechanismRejection.Moving : now < CooldownUntil ? MechanismRejection.Cooldown :
            Releasing ? MechanismRejection.Releasing : OccupiedUnits + ReservedUnits + units > Capacity ? MechanismRejection.Capacity : MechanismRejection.None;
    }
    public bool TryReserve(int token, int units, float now)
    {
        if (Kind != ChapterOneMechanismKind.M1) throw new InvalidOperationException("Only M1 reserves a fixed inlet throat");
        if (units < 1) throw new ArgumentOutOfRangeException(nameof(units));
        if (reservations.ContainsKey(token) || occupants.ContainsKey(token)) return true;
        LastRejection = EntryRejection(units, now);
        if (LastRejection != MechanismRejection.None) return false;
        reservations.Add(token, units); ReservedUnits += units; return true;
    }
    public bool TryEnter(int token, int units, float now)
    {
        if (occupants.ContainsKey(token)) return true;
        if (units < 1) throw new ArgumentOutOfRangeException(nameof(units));
        reservations.TryGetValue(token, out int reserved);
        LastRejection = EntryRejection(units - reserved, now);
        if (LastRejection != MechanismRejection.None) return false;
        if (reserved > 0) { reservations.Remove(token); ReservedUnits -= reserved; }
        if (Kind == ChapterOneMechanismKind.M5 && OccupantCount == 0) { Deadline = now + 2f; nextReleaseAt = now + .1f; }
        occupants.Add(token, units); order.Add(token); OccupiedUnits += units; return true;
    }
    public bool TryRelease(float now)
    {
        Tick(now);
        LastRejection = now < CooldownUntil ? MechanismRejection.Cooldown : OccupantCount == 0 ? MechanismRejection.Empty :
            Releasing ? MechanismRejection.Releasing : MechanismRejection.None;
        if (LastRejection != MechanismRejection.None) return false;
        Releasing = true; return true;
    }
    public bool CanExit(int token, float now)
    {
        Tick(now);
        return Kind != ChapterOneMechanismKind.M5 || (Releasing && order.Count > 0 && order[0] == token && now >= nextReleaseAt);
    }
    public void Leave(int token, float now)
    {
        if (reservations.TryGetValue(token, out int reserved)) { reservations.Remove(token); ReservedUnits -= reserved; }
        if (!occupants.TryGetValue(token, out int units)) return;
        bool head = order[0] == token;
        occupants.Remove(token); order.Remove(token); OccupiedUnits -= units;
        if (Kind != ChapterOneMechanismKind.M5) return;
        if (head) nextReleaseAt = Math.Max(nextReleaseAt, now + .1f);
        if (OccupantCount == 0) { CooldownUntil = useCooldown ? now + 8f : 0; Deadline = 0; Releasing = false; }
    }
}
