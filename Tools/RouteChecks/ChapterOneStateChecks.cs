using System;

public static class ChapterOneStateChecks
{
    static int count;
    static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
        count++;
    }
    static bool Near(float a, float b) => Math.Abs(a - b) < .0001f;
    public static void Main()
    {
        var bridge = new ChapterOneMechanismState(ChapterOneMechanismKind.M1);
        Check(bridge.TrySwitch(0), "empty bridge switches");
        Check(bridge.EntryRejection(1, .2f) == MechanismRejection.Moving, "moving arrival bypasses");
        Check(!bridge.TrySwitch(.3f), "cannot switch mid-animation");
        bridge.Tick(.6f);
        Check(bridge.Alternate && !bridge.Moving && Near(bridge.CooldownUntil, 4.6f), "cooldown starts at alignment");
        Check(bridge.EntryRejection(1, 4.59f) == MechanismRejection.Cooldown, "cooling arrival bypasses");
        Check(bridge.TryEnter(1, 4, 4.6f) && bridge.TryEnter(2, 2, 4.6f), "bridge accepts six units");
        Check(bridge.EntryRejection(1, 4.6f) == MechanismRejection.Capacity, "overcapacity arrival bypasses");
        Check(!bridge.TrySwitch(5) && bridge.LastRejection == MechanismRejection.Occupied && Near(bridge.CooldownUntil, 4.6f), "occupied rejection consumes no cooldown");
        bridge.Leave(1, 5); bridge.Leave(2, 5);
        Check(bridge.TrySwitch(5), "departures free bridge");
        bridge.Tick(20);
        Check(!bridge.Alternate && Near(bridge.CooldownUntil, 9.6f), "late tick uses completion deadline");

        var reserved = new ChapterOneMechanismState(ChapterOneMechanismKind.M1);
        Check(reserved.TryReserve(100, 6, 0) && reserved.ReservedUnits == 6 && reserved.OccupiedUnits == 0, "committed inlet reserves separately from bridge occupancy");
        Check(!reserved.TrySwitch(.1f) && reserved.CooldownUntil == 0, "inlet reservation locks switch without cooldown");
        Check(!reserved.TryReserve(101, 1, .1f), "reservations count toward bridge capacity");
        Check(reserved.TryEnter(100, 6, .2f) && reserved.ReservedUnits == 0 && reserved.OccupiedUnits == 6, "reservation converts exactly once at bridge entry");
        reserved.Leave(100, .3f);
        Check(reserved.TryReserve(102, 1, .4f), "next inlet reservation accepted");
        reserved.Leave(102, .5f);
        Check(reserved.ReservedUnits == 0 && reserved.TrySwitch(.6f), "dead or disabled inlet reservation releases lock");

        var gate = new ChapterOneMechanismState(ChapterOneMechanismKind.M5);
        Check(gate.EntryRejection(6, 0) == MechanismRejection.Capacity, "six-unit boss bypasses gate");
        Check(gate.TryEnter(1, 1, 0) && Near(gate.Deadline, 2), "first arrival starts absolute deadline");
        Check(gate.TryEnter(2, 1, .5f) && gate.TryEnter(3, 1, 1) && gate.TryEnter(4, 1, 1.5f), "four arrivals accepted");
        Check(Near(gate.Deadline, 2) && gate.EntryRejection(1, 1.6f) == MechanismRejection.Capacity, "full gate never extends deadline");
        Check(!gate.CanExit(1, 1.99f) && gate.CanExit(1, 2), "deadline opens automatically");
        Check(gate.EntryRejection(1, 2) == MechanismRejection.Releasing, "release arrivals bypass");
        Check(!gate.CanExit(2, 2) && Near(gate.CooldownUntil, 0), "blocked head prevents overtaking and cooldown");
        gate.Leave(1, 2.5f);
        Check(Near(gate.CooldownUntil, 0) && !gate.CanExit(2, 2.59f) && gate.CanExit(2, 2.6f), "at least 0.1 seconds between actual departures");
        gate.Leave(2, 2.6f); gate.Leave(3, 2.7f);
        Check(Near(gate.CooldownUntil, 0), "tail still inside means no cooldown");
        gate.Leave(4, 3);
        Check(Near(gate.CooldownUntil, 11) && gate.OccupiedUnits == 0 && !gate.Releasing, "last tail starts eight seconds");
        Check(gate.EntryRejection(1, 10.99f) == MechanismRejection.Cooldown && gate.TryEnter(5, 1, 11), "cooldown bypass then next group");
        Check(Near(gate.Deadline, 13) && gate.TryRelease(11.01f) && !gate.CanExit(5, 11.09f) && gate.CanExit(5, 11.1f), "early release never beats minimum first hold");
        Check(!gate.TryRelease(11.1f) && gate.LastRejection == MechanismRejection.Releasing, "repeated release does not restart interval");
        gate.Leave(5, 11.1f);
        Check(gate.OccupiedUnits == 0 && Near(gate.CooldownUntil, 19.1f), "death or pool release frees last occupant");
        Check(!gate.TryRelease(12) && gate.LastRejection == MechanismRejection.Cooldown, "cooling operation rejected");
        gate.Leave(5, 12);
        Check(Near(gate.CooldownUntil, 19.1f), "duplicate pool cleanup is idempotent");
        var death = new ChapterOneMechanismState(ChapterOneMechanismKind.M5);
        death.TryEnter(1, 1, 0); death.TryEnter(2, 1, .2f); death.Leave(1, .4f);
        Check(Near(death.Deadline, 2) && death.CanExit(2, 2), "head death does not restart hold");
        Check(!new ChapterOneMechanismState(ChapterOneMechanismKind.M5).TryRelease(0), "empty gate release rejected");
        Console.WriteLine("PASS ChapterOneStateChecks: " + count + " runtime-state assertions");
    }
}
