# MVP-ROUTE-01 integration

Graph/follower legacy behavior is preserved with `graph.chapterOneRules = false` (default).
Enable `graph.chapterOneRules = true` only on Chapter 1 graphs. Distances/radii are LU;
world positions are converted using `TabletopLevel.UnitScale`. Set `Road.lane` to the
same value for physically interacting roads, including both branches and their merge.
All Chapter 1 roads should be continuous, nonzero, non-portal polylines without reverseMechanism.
Each spawn road's first segment extends backwards to stage excess spawns without overlap.

## M1 example (indices local to this example)

Set `TabletopMechanism.id = 1`, `chapterOneKind = ChapterOneMechanismKind.M1`,
`rotate = true`, `endpointTurnDegrees = -90`. Its transform origin is the fixed inlet
P=(-3,0,0), with identity local rotation; parent mesh at local (+1,0,0), length 2.
Only the bridge mesh/road points are children of that pivot; all fixed road points use
an independent fixed frame. M1 runtime uses .6s action, 4s cooldown and capacity 6.
`animationSeconds` / `cooldownSeconds` remain legacy data fields; Chapter 1 uses the
specified state-machine constants. Use Rotor definition + rotate=true for the existing data validator.

```csharp
// Point(frame, local) denotes new TabletopRouteGraph.Point { frame=frame, local=local }.
// World coordinate triples below are local to the fixed level frame.
roads[0] = new Road { points = EntryToP, next = new[] { 1 }, bypass = 4 };
roads[1] = new Road {
    points = new[] { Point(pivot, Vector3.zero), Point(pivot, new Vector3(2,0,0)) },
    mechanism = 1, next = new[] { 2, 3 }
};
roads[2] = new Road { points = FixedA, condition = 1, alternate = false, next = AContinuation };
roads[3] = new Road { points = FixedB, condition = 1, alternate = true, next = BContinuation };
roads[4] = new Road { points = FixedBypassFromP, next = AContinuation };
```

Here `Road` aliases `TabletopRouteGraph.Road`. FixedA begins (-1,0,0), FixedB begins
(-3,0,2). Both conditions belong on the *exit roads*, not on roads[0]/[1]. The bypass
must start at the same fixed junction and physically avoid the rotating bridge.
Do not put the bypass in `roads[0].next`: `bypass` is a fallback, not a shorter route
that competes with an available controlled branch. Mark only the bridge road with
`mechanism=1`; fixed exit roads retain mechanism=-1. Accepted entrants keep their road;
occupancy is held until the rear clears onto the successor (or death/disable).

## M5 example

Set `id=5`, `chapterOneKind=M5`, `rotate=false`; mesh stays stationary. Existing data
validation accepts Slide definition + rotate=false. The holding road must be the actual
single lane inside the desired tower coverage; the head waits at its downstream end,
followers queue behind it with geometric spacing. Its length must fit four actual body
radii/gaps, not just four capacity units. A >=2LU lane fits four radius-.2 bodies.

```csharp
roads[junction] = new Road { points = ToHoldingEntry, next = new[] { holding }, bypass = direct };
roads[holding] = new Road { points = HoldingPolyline, mechanism = 5, next = new[] { outlet } };
roads[outlet] = new Road { points = FixedOutlet, next = Continuation };
roads[direct] = new Road { points = FixedBypass, next = Continuation };
```

Do not mark outlet or bypass with mechanism=5. No condition/alternate flags are needed.
First accepted center at entry starts the absolute 2s deadline, never extended. Early
release changes the gate to releasing immediately; exit attempts cannot start before
first entry+.1s and subsequent rear departures+.1s. Outlet space and control status still
limit movement. Release/capacity/cooldown/boss arrivals use the fixed bypass. The cooldown
starts at the actual final rear exit (or final occupant death/disable), not the head exit.
A physical frozen enemy covering a shared fork can still block traffic: author the
junction/bypass outside the holding area's body clearance; bypassing never teleports through bodies.

`TabletopMechanism.Start` registers automatically. For an edit-mode builder/check that
needs to operate immediately after creation call `InitializeChapterOne(graph)` *after*
setting kind/id/pose and enabling graph.chapterOneRules. Do not initialize before posing.
No changes to LevelContext or TabletopLevel are required. Definitions/bindings remain
compatible; scene builders explicitly enable chapter behavior on the component.

## UI/API

`Activate(int selectedId)` remains the existing event callback. `TryActivate(float now)`
returns acceptance: M1 switch, M5 early release. Read `LastOperationRejection`,
`LastEntryRejection`, `OccupiedUnits`, `OccupantCount`, `Capacity`, `IsMoving`, `Alternate`,
`IsReleasing`, `HoldDeadline` (absolute game time), `RemainingHold`, `RemainingCooldown`,
`ExitBlocked`. `ChapterState` additionally exposes `CooldownUntil`, `MovingUntil`.
Rejections include Occupied/Moving/Cooldown/Capacity/Releasing/Empty. ExitBlocked is
reported when a releasing occupant cannot move because of physical traffic. Waiting
followers remain ordinary EnemyBase targets, with no invulnerability flag.
`EnemyPathFollower.Advance(deltaTime, now)` is the deterministic check entry point;
normal LateUpdate calls it with scaled game time. It consumes EnemyBase's BodyRadius,
CapacityUnits, FloorId, IsCrowdControlled, MovementSpeedMultiplier public APIs.

## Checks and actual evidence

From this Unity project root (explicit workdir):

```sh
mcs -out:/tmp/chapter-one-state-checks.exe Assets/_Game/Scripts/Tabletop/ChapterOneMechanismState.cs Tools/RouteChecks/ChapterOneStateChecks.cs
mono /tmp/chapter-one-state-checks.exe
```

Executed: PASS 28 assertions using the same state class used by the components.
Also executed: PASS 5 assertions invoking the actual `TabletopRouteGraph.ClearFraction`
through managed Unity Vector3/Mathf (Tools/RouteChecks/ChapterOneSweepChecks.cs).
Limited compilation of the four runtime files plus the Editor check against installed
Unity 6000.6 managed assemblies passed, with small temporary stubs for unrelated project
types. This is not full project/Unity compilation. GetInstanceID is an error in this
installed Unity version; follower reservations use their own unique integer tokens.

Master's next mandatory check: Unity edit-mode `-executeMethod ChapterOneRouteChecks.Run`.
It creates/destroys an unsaved additive fixture; does not change existing scene assets,
open tool windows, or register MenuItem. It runs actual Graph/Follower/Mechanism objects,
including frozen/spawn/corner spacing, physical M1 90-degree alignment, admission/bypass,
M5 early release/tail cooldown/blocked exit, targetability, boss bypass, death and pool
reuse. It throws on failure and logs its assertion count on success. **Not executed by
this worker** (Unity launch prohibited by contract). Full project compile, Play Mode,
five-level authored layouts, frame pacing, headset/controller/hand tests remain unverified.
