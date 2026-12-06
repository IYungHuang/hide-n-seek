using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class FloorCurveTests
    {
        private static readonly int[] ExpectedOnis = { 0, 2, 2, 2, 3, 3, 3, 4, 4, 5, 5, 6, 7 };
        private static readonly int[] TargetRooms = { 6, 16, 14, 14, 17, 17, 21, 24, 27, 30, 33, 36, 40 };

        [Test]
        public void TwelveFloorCurveMatchesB032Targets()
        {
            Assert.AreEqual(12, FloorState.MaxFloor);
            Assert.AreEqual(1.25f, FloorState.MaxOniSpeedMultiplier, 1e-5f);

            for (int floor = 1; floor <= 13; floor++)
            {
                FloorState state = new FloorState(floor, 42UL);
                int clamped = Math.Min(floor, FloorState.MaxFloor);
                Assert.AreEqual(ExpectedOnis[clamped], state.OniCount, "floor " + floor + " oni count");

                float expectedSpeed = Math.Min(1.25f, 1.0f + 0.03f * (floor - 1));
                Assert.AreEqual(expectedSpeed, state.OniSpeedMultiplier, 1e-5f, "floor " + floor + " speed");
                Assert.AreEqual(20f, state.SpikeSafeSeconds, 1e-5f, "floor " + floor + " spike timer");
                Assert.AreEqual(floor >= 12, state.IsFinalFloor, "floor " + floor + " final flag");

                if (floor >= 10)
                {
                    Assert.AreEqual(1.25f, state.OniSpeedMultiplier, 1e-5f, "speed caps from floor 10");
                }

                if (floor >= 6 && floor <= 12)
                {
                    float roomsPerPickup = (float)TargetRooms[floor] / state.PickupCount;
                    Assert.That(roomsPerPickup, Is.InRange(6f, 8f), "floor " + floor + " pickup density");
                }
            }
        }

        [Test]
        public void ProceduralGenerationHitsTargetRoomCountsAndConnectivityAcrossAllTwelveFloors()
        {
            ProceduralHoneycombGenerator generator = new ProceduralHoneycombGenerator();
            for (int floor = 1; floor <= 12; floor++)
            {
                int minRooms = int.MaxValue;
                int maxRooms = 0;
                int sumRooms = 0;
                FloorState sample = null;

                for (ulong seed = 1; seed <= 20; seed++)
                {
                    FloorState state = new FloorState(floor, seed * 977UL);
                    sample = state;
                    MazeTopology topo = generator.Generate(new MazeGenParams
                    {
                        GridWidth = state.GridWidth,
                        GridHeight = state.GridHeight,
                        Seed = state.FloorSeed,
                        CarveRatio = state.CarveRatio,
                        LoopRatio = state.LoopRatio
                    });

                    int count = topo.Rooms.Count;
                    minRooms = Math.Min(minRooms, count);
                    maxRooms = Math.Max(maxRooms, count);
                    sumRooms += count;

                    Assert.AreNotEqual(topo.SpawnCoord, topo.ExitCoord, $"floor {floor} seed {seed}");
                    foreach (RoomId room in topo.Rooms)
                    {
                        if (room != topo.ExitCoord)
                        {
                            Assert.IsTrue(RoomPathing.TryNextStep(topo, room, topo.ExitCoord, out _),
                                $"floor {floor} seed {seed} room {room} reaches exit");
                        }
                    }

                    if (floor >= 6)
                    {
                        Assert.LessOrEqual(Math.Abs(count - TargetRooms[floor]), 2,
                            $"floor {floor} seed {seed} rooms {count} near target {TargetRooms[floor]}");
                    }
                }

                double avg = sumRooms / 20.0;
                TestContext.WriteLine(
                    $"CURVE Floor {floor,2}: rooms {minRooms}..{maxRooms} (avg {avg:F1}, target {TargetRooms[floor]}), " +
                    $"onis {sample.OniCount}, speed {sample.OniSpeedMultiplier:F2}x, pickups {sample.PickupCount}");
            }
        }

        [Test]
        public void MovingFloorsSixToTwelveSurviveTwoReconfigurationsWithConnectivityAndOniReach()
        {
            ProceduralHoneycombGenerator generator = new ProceduralHoneycombGenerator();
            for (int floor = 6; floor <= 12; floor++)
            {
                for (ulong seed = 1; seed <= 6; seed++)
                {
                    FloorState state = new FloorState(floor, seed * 1319UL);
                    MazeTopology topo = generator.Generate(new MazeGenParams
                    {
                        GridWidth = state.GridWidth,
                        GridHeight = state.GridHeight,
                        Seed = state.FloorSeed,
                        CarveRatio = state.CarveRatio,
                        LoopRatio = state.LoopRatio
                    });

                    FloorArrangement arrangement = new FloorArrangement(topo.Rooms, state.GridWidth, state.GridHeight);
                    RoomDoors doors = RoomDoorPlanner.Plan(topo.Rooms, new SeededRandom(state.FloorSeed ^ 0x1001UL));
                    ArrangedLayout arranged = new ArrangedLayout(arrangement, doors);

                    int exitEdge = FindExitEdge(arranged, topo.ExitCoord);
                    ArrangementConnectivity.Repair(arranged, doors, topo.ExitCoord, SeededRandom.Derive(state.FloorSeed, 1UL), false);
                    arranged.Refresh();
                    DoorFates.AtFloorStart(arranged, doors, state.FloorSeed);
                    Assert.IsTrue(DoorFates.OnisCanReachEverywhere(arranged, doors), $"floor {floor} seed {seed} initial oni reach");

                    for (int move = 0; move < 2; move++)
                    {
                        IReadOnlyList<RoomMove> moves = ReconfigPlanner.Plan(
                            arrangement,
                            topo.ExitCoord,
                            exitEdge,
                            new HashSet<RoomId>(),
                            ReconfigAmount.For(floor),
                            SeededRandom.Derive(state.FloorSeed, 0x5E0000UL + (ulong)move));

                        Assert.Greater(moves.Count, 0, $"floor {floor} seed {seed} move {move} planned non-empty moves");
                        Assert.Greater(ReconfigPlanner.SmallestGap(arrangement, moves), ReconfigPlanner.MinClearance,
                            $"floor {floor} seed {seed} move {move} clears other rooms");

                        IReadOnlyList<(RoomId Room, int LocalEdge)> falling = DoorFates.TurnstilesThatWillFall(arrangement, doors, moves);
                        List<(RoomId, HexCell, int)> placements = new List<(RoomId, HexCell, int)>(moves.Count);
                        foreach (RoomMove m in moves)
                        {
                            placements.Add((m.Room, m.To, m.ToTurn));
                        }

                        arrangement.PlaceAll(placements);
                        arranged.Refresh();

                        int cracksBefore = doors.CrackCount;
                        ArrangementConnectivity.Repair(arranged, doors, topo.ExitCoord, SeededRandom.Derive(state.FloorSeed, 0xA10000UL + (ulong)move), true);
                        foreach ((RoomId crRoom, int crEdge) in CrackRules.ExtraCracks(
                            arranged, doors, SeededRandom.Derive(state.FloorSeed, 0xC40000UL + (ulong)move), doors.CrackCount - cracksBefore))
                        {
                            doors.SetCracked(crRoom, crEdge, true);
                        }

                        DoorFates.AfterMove(arranged, doors, falling, new (RoomId, int)[0], state.FloorSeed, move);

                        HashSet<RoomId> reaching = ArrangementConnectivity.RoomsThatReach(arranged, doors, topo.ExitCoord);
                        Assert.AreEqual(arranged.Rooms.Count, reaching.Count,
                            $"floor {floor} seed {seed} move {move} all rooms reach exit");
                        Assert.IsTrue(DoorFates.OnisCanReachEverywhere(arranged, doors),
                            $"floor {floor} seed {seed} move {move} onis reach everywhere");
                    }
                }
            }
        }

        [Test]
        public void FloorTwelveFortyRoomsSevenOnisCoreStress()
        {
            ProceduralHoneycombGenerator generator = new ProceduralHoneycombGenerator();
            List<PlayerObservation> nobody = new List<PlayerObservation>();
            List<(float X, float Z)> hexNormals = new List<(float, float)>(6);
            for (int e = 0; e < 6; e++)
            {
                double angle = e * Math.PI / 3.0;
                hexNormals.Add(((float)Math.Cos(angle), (float)Math.Sin(angle)));
            }

            for (ulong seed = 1; seed <= 3; seed++)
            {
                Stopwatch totalWatch = Stopwatch.StartNew();
                FloorState state = new FloorState(12, seed * 4211UL);
                Assert.AreEqual(7, state.OniCount);

                Stopwatch genWatch = Stopwatch.StartNew();
                MazeTopology topo = generator.Generate(new MazeGenParams
                {
                    GridWidth = state.GridWidth,
                    GridHeight = state.GridHeight,
                    Seed = state.FloorSeed,
                    CarveRatio = state.CarveRatio,
                    LoopRatio = state.LoopRatio
                });
                FloorArrangement arrangement = new FloorArrangement(topo.Rooms, state.GridWidth, state.GridHeight);
                RoomDoors doors = RoomDoorPlanner.Plan(topo.Rooms, new SeededRandom(state.FloorSeed ^ 0x55UL));
                ArrangedLayout arranged = new ArrangedLayout(arrangement, doors);
                int exitEdge = FindExitEdge(arranged, topo.ExitCoord);
                ArrangementConnectivity.Repair(arranged, doors, topo.ExitCoord, SeededRandom.Derive(state.FloorSeed, 1UL), false);
                arranged.Refresh();
                DoorFates.AtFloorStart(arranged, doors, state.FloorSeed);
                genWatch.Stop();

                Assert.That(topo.Rooms.Count, Is.InRange(38, 42));

                Stopwatch reconfigWatch = Stopwatch.StartNew();
                IReadOnlyList<RoomMove> moves = ReconfigPlanner.Plan(
                    arrangement, topo.ExitCoord, exitEdge, new HashSet<RoomId>(), ReconfigAmount.For(12),
                    SeededRandom.Derive(state.FloorSeed, 0x5E0000UL));
                List<(RoomId, HexCell, int)> placements = new List<(RoomId, HexCell, int)>(moves.Count);
                foreach (RoomMove m in moves)
                {
                    placements.Add((m.Room, m.To, m.ToTurn));
                }

                arrangement.PlaceAll(placements);
                arranged.Refresh();
                ArrangementConnectivity.Repair(arranged, doors, topo.ExitCoord, SeededRandom.Derive(state.FloorSeed, 0xA10000UL), true);
                foreach ((RoomId crRoom, int crEdge) in CrackRules.ExtraCracks(
                    arranged, doors, SeededRandom.Derive(state.FloorSeed, 0xC40000UL), 0))
                {
                    doors.SetCracked(crRoom, crEdge, true);
                }

                DoorFates.AfterMove(arranged, doors, new (RoomId, int)[0], new (RoomId, int)[0], state.FloorSeed, 0);
                reconfigWatch.Stop();

                OniWayLayout way = new OniWayLayout(arranged);
                OniBrain[] brains = new OniBrain[state.OniCount];
                RoomId[] positions = new RoomId[state.OniCount];
                HashSet<RoomId>[] visited = new HashSet<RoomId>[state.OniCount];

                List<RoomId> candidates = topo.Rooms.Where(r => r != topo.SpawnCoord).ToList();
                for (int i = 0; i < state.OniCount; i++)
                {
                    OniIntel intel = new OniIntel(way, new BeliefTuning(), SeededRandom.Derive(state.FloorSeed, (ulong)(100 + i)))
                    {
                        ClockStart = OniIntel.StaggeredStart(i, state.OniCount, 24f)
                    };
                    brains[i] = new OniBrain(way, SeededRandom.Derive(state.FloorSeed, (ulong)(200 + i)), new OniTuning(), intel, i);
                    positions[i] = candidates[(i * 5) % candidates.Count];
                    brains[i].Reset(positions[i]);
                    visited[i] = new HashSet<RoomId> { positions[i] };
                }

                SmokeField smoke = new SmokeField();
                foreach (RoomId r in arranged.Rooms)
                {
                    smoke.AddRoom(r, new SmokeGrid(6.25f, hexNormals));
                }

                smoke.AddSource(1, arranged.Rooms[0], 0f, 0f, SmokeRules.SourceRate);
                smoke.AddSource(2, arranged.Rooms[arranged.Rooms.Count / 2], 0f, 0f, SmokeRules.SourceRate);

                double aiMs = 0.0;
                double smokeMs = 0.0;
                const int ticks = 300;
                int[] ticksSinceMove = new int[state.OniCount];

                for (int t = 0; t < ticks; t++)
                {
                    Stopwatch aiWatch = Stopwatch.StartNew();
                    for (int i = 0; i < state.OniCount; i++)
                    {
                        OniIntent intent = brains[i].Tick(0.1f, positions[i], nobody);
                        if (!intent.Scan && !intent.Hold && !intent.PursueDirect)
                        {
                            Assert.IsTrue(way.Neighbors(positions[i]).Contains(intent.NextRoom) || intent.NextRoom == positions[i]);
                            ticksSinceMove[i]++;
                            if (ticksSinceMove[i] >= 5 && intent.NextRoom != positions[i])
                            {
                                positions[i] = intent.NextRoom;
                                visited[i].Add(positions[i]);
                                ticksSinceMove[i] = 0;
                            }
                        }
                    }

                    aiWatch.Stop();
                    aiMs += aiWatch.Elapsed.TotalMilliseconds;

                    Stopwatch smWatch = Stopwatch.StartNew();
                    smoke.ClearOpenings();
                    foreach (RoomId r in arranged.Rooms)
                    {
                        IReadOnlyList<ResolvedEdge> edges = arranged.Edges(r);
                        for (int local = 0; local < 6; local++)
                        {
                            ResolvedEdge edge = edges[local];
                            if (edge.State == EdgeState.Open && edge.HostsDoor && edge.Across.HasValue)
                            {
                                int wA = arrangement.WorldEdge(r, local);
                                int wB = (wA + 3) % 6;
                                smoke.Open(r, wA, edge.Across.Value, wB, 1.8f, 0.7f);
                            }
                        }
                    }

                    smoke.Step(SmokeRules.StepSeconds);
                    smWatch.Stop();
                    smokeMs += smWatch.Elapsed.TotalMilliseconds;
                }

                totalWatch.Stop();
                for (int i = 0; i < state.OniCount; i++)
                {
                    Assert.AreEqual(1f, brains[i].Intel.Belief.Total, 1e-3f);
                    Assert.Greater(visited[i].Count, 3, $"seed {seed} oni {i} patrolled across multiple rooms");
                }

                float totalSmoke = 0f;
                foreach (RoomId r in arranged.Rooms)
                {
                    float roomSmoke = smoke.TotalIn(r);
                    Assert.IsFalse(float.IsNaN(roomSmoke) || float.IsInfinity(roomSmoke));
                    Assert.GreaterOrEqual(roomSmoke, 0f);
                    totalSmoke += roomSmoke;
                }

                Assert.Greater(totalSmoke, 0f);
                TestContext.WriteLine(
                    $"STRESS F12 seed={seed}: rooms={topo.Rooms.Count}, gen={genWatch.Elapsed.TotalMilliseconds:F1}ms, " +
                    $"reconfig={reconfigWatch.Elapsed.TotalMilliseconds:F1}ms, 7xAI/tick={aiMs / ticks:F3}ms, " +
                    $"40roomSmoke/tick={smokeMs / ticks:F3}ms, total={totalWatch.Elapsed.TotalMilliseconds:F1}ms");
                Assert.Less(totalWatch.Elapsed.TotalSeconds, 25.0, "40-room 7-oni 30s simulation finishes faster than real time even under Editor Mono");
            }
        }

        private static int FindExitEdge(ArrangedLayout arranged, RoomId exitRoom)
        {
            IReadOnlyList<ResolvedEdge> edges = arranged.Edges(exitRoom);
            for (int e = 0; e < 6; e++)
            {
                if (edges[e].State == EdgeState.FacesNothing)
                {
                    return e;
                }
            }

            return 0;
        }
    }
}
