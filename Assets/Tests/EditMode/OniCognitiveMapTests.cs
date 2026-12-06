using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class OniCognitiveMapTests
    {
        private const float Dt = 0.1f;

        // Axial triangle: A(0,0), B(1,0), C(0,1); A-5<->B-2, A-0<->C-3, B-1<->C-4.
        private static readonly RoomId A = new RoomId(0, 0);
        private static readonly RoomId B = new RoomId(1, 0);
        private static readonly RoomId C = new RoomId(0, 1);
        private static readonly RoomId D = new RoomId(2, 0);

        [Test]
        public void BeforeReconfigDelegatesCompletelyToTruthAndExploredCountMatchesAllRooms()
        {
            HoneycombLayout truth = new HoneycombLayout(4, 4);
            OniCognitiveMap map = new OniCognitiveMap(truth);

            Assert.IsFalse(map.IsUncertain);
            Assert.AreEqual(truth.Rooms.Count, map.ExploredCount);
            Assert.IsTrue(map.IsExplored(new RoomId(3, 3)));
            CollectionAssert.AreEqual(truth.Neighbors(new RoomId(1, 1)), map.Neighbors(new RoomId(1, 1)));

            Assert.IsTrue(map.TryGetNeighbor(new RoomId(0, 0), 5, out RoomId nb));
            Assert.AreEqual(new RoomId(1, 0), nb);
            Assert.IsTrue(map.TryContinue(new RoomId(0, 0), new RoomId(1, 0), out RoomId next));
            Assert.AreEqual(new RoomId(2, 0), next);
        }

        [Test]
        public void AfterReconfigOnlyCurrentRoomAndItsExitsAreKnownAndUnexploredAreIsolated()
        {
            HoneycombLayout truth = new HoneycombLayout(4, 4);
            OniCognitiveMap map = new OniCognitiveMap(truth);
            RoomId start = new RoomId(0, 0);

            map.OnReconfigured(start);

            Assert.IsTrue(map.IsUncertain);
            Assert.AreEqual(1, map.ExploredCount);
            Assert.IsTrue(map.IsExplored(start));
            Assert.IsFalse(map.IsExplored(new RoomId(1, 0)));
            Assert.IsFalse(map.IsExplored(new RoomId(3, 3)));

            // Current room knows its live neighbors; unexplored neighbors are frontiers with empty outgoing lists.
            CollectionAssert.AreEquivalent(truth.Neighbors(start), map.Neighbors(start));
            Assert.AreEqual(0, map.Neighbors(new RoomId(1, 0)).Count);
            Assert.AreEqual(0, map.Neighbors(new RoomId(2, 2)).Count);
            Assert.IsTrue(map.IsFrontier(new RoomId(1, 0)));
            Assert.IsFalse(map.IsFrontier(new RoomId(2, 2)));
            Assert.IsFalse(map.IsFrontier(start));

            // Distant rooms are unreachable through the cognitive map until intermediate rooms are explored.
            Assert.IsFalse(RoomPathing.TryNextStep(map, start, new RoomId(2, 0), out _));
            Assert.IsFalse(RoomPathing.TryNextStep(map, start, new RoomId(3, 3), out _));

            // ResetFull restores complete knowledge.
            map.ResetFull();
            Assert.IsFalse(map.IsUncertain);
            Assert.AreEqual(truth.Rooms.Count, map.ExploredCount);
            Assert.IsTrue(RoomPathing.TryNextStep(map, start, new RoomId(3, 3), out _));
        }

        [Test]
        public void ObserveRoomExpandsExploredSetAndRefreshesChangedOrBrokenEdges()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B, C, D });
            doors[A, 5] = EdgeDoorKind.Swing; // A <-> B
            doors[B, 5] = EdgeDoorKind.Swing; // B <-> D
            ArrangedLayout floor = new ArrangedLayout(new FloorArrangement(doors.Rooms), doors);
            OniWayLayout truth = new OniWayLayout(floor);
            OniCognitiveMap map = new OniCognitiveMap(truth);

            map.OnReconfigured(A);
            Assert.IsFalse(map.TryContinue(A, B, out _), "B is not explored yet, so TryContinue must not peek past it");
            Assert.IsFalse(RoomPathing.TryNextStep(map, A, D, out _));

            // Stepping into B reveals B -> D and enables TryContinue(A -> B -> D).
            Assert.IsTrue(map.ObserveRoom(B));
            Assert.AreEqual(2, map.ExploredCount);
            Assert.IsTrue(map.TryContinue(A, B, out RoomId cont));
            Assert.AreEqual(D, cont);
            Assert.IsTrue(RoomPathing.TryNextStep(map, A, D, out RoomId step));
            Assert.AreEqual(B, step);

            // Second observation with no changes returns false.
            Assert.IsFalse(map.ObserveRoom(B));

            // A cracked wall on A -> C becomes known once A is observed again.
            doors.SetCracked(A, 0, true);
            Assert.IsTrue(map.ObserveRoom(A));
            CollectionAssert.Contains(map.Neighbors(A), C);

            // Removing A <-> B and re-observing A clears both A->B and B->A reverse edge.
            doors[A, 5] = EdgeDoorKind.None;
            doors[B, 2] = EdgeDoorKind.None;
            floor.Refresh();
            Assert.IsTrue(map.ObserveRoom(A));
            CollectionAssert.DoesNotContain(map.Neighbors(A), B);
            CollectionAssert.DoesNotContain(map.Neighbors(B), A);
        }

        [Test]
        public void CollectFrontiersStopsAtUnexploredRoomsAndRespectsCanTraverse()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B, C, D });
            doors[A, 5] = EdgeDoorKind.Swing; // A <-> B
            doors[A, 0] = EdgeDoorKind.Swing; // A <-> C
            doors[B, 5] = EdgeDoorKind.Swing; // B <-> D
            ArrangedLayout floor = new ArrangedLayout(new FloorArrangement(doors.Rooms), doors);
            OniCognitiveMap map = new OniCognitiveMap(floor);

            map.OnReconfigured(A);
            var frontiers = new List<(RoomId Room, int Distance)>();
            map.CollectFrontiers(A, frontiers);
            Assert.AreEqual(2, frontiers.Count);
            CollectionAssert.AreEquivalent(new[] { B, C }, new[] { frontiers[0].Room, frontiers[1].Room });

            // CanTraverse blocks A -> B so only C is returned.
            map.CollectFrontiers(A, frontiers, (u, v) => !(u == A && v == B));
            Assert.AreEqual(1, frontiers.Count);
            Assert.AreEqual(C, frontiers[0].Room);
            Assert.AreEqual(1, frontiers[0].Distance);

            // Observing B opens D at distance 2 while C remains at distance 1.
            map.ObserveRoom(B);
            map.CollectFrontiers(A, frontiers);
            Assert.AreEqual(2, frontiers.Count);
            Assert.AreEqual(C, frontiers[0].Room);
            Assert.AreEqual(1, frontiers[0].Distance);
            Assert.AreEqual(D, frontiers[1].Room);
            Assert.AreEqual(2, frontiers[1].Distance);
        }

        [Test]
        public void BeliefMapInvalidateResetsMovedRoomsAndPreservesUntouchedRatios()
        {
            HoneycombLayout layout = new HoneycombLayout(4, 4);
            BeliefMap belief = new BeliefMap(layout);
            RoomId moved = new RoomId(1, 1);
            RoomId untouchedHigh = new RoomId(3, 3);
            RoomId untouchedLow = new RoomId(0, 0);

            belief.Collapse(moved);
            belief.Invalidate(new[] { moved });

            Assert.AreEqual(1f / 16f, belief[moved], 1e-4f);
            Assert.AreEqual(1f, belief.Total, 1e-4f);
            Assert.AreEqual(1f / 16f, belief[untouchedHigh], 1e-4f);

            // Partial invalidation preserves relative ratio among untouched rooms.
            belief.Pull(untouchedHigh, 0.8f);
            float ratioBefore = belief[untouchedHigh] / belief[untouchedLow];
            belief.Invalidate(new[] { moved, new RoomId(2, 2) });
            float ratioAfter = belief[untouchedHigh] / belief[untouchedLow];

            Assert.AreEqual(1f / 16f, belief[moved], 1e-4f);
            Assert.AreEqual(ratioBefore, ratioAfter, 1e-3f);
            Assert.AreEqual(1f, belief.Total, 1e-4f);

            // Null invalidates the entire map.
            belief.Invalidate(null);
            Assert.AreEqual(1f / 16f, belief[untouchedHigh], 1e-4f);
        }

        [Test]
        public void RouteHabitsInvalidateDropsMovedTransitionsOnly()
        {
            RouteHabits habits = new RouteHabits();
            RoomId r0 = new RoomId(0, 0);
            RoomId r1 = new RoomId(1, 0);
            RoomId r2 = new RoomId(0, 1);
            RoomId r3 = new RoomId(1, 1);

            habits.Record(r0, r1); // leaves r0 to r1
            habits.Record(r0, r2); // untouched
            habits.Record(r2, r3); // untouched
            habits.Record(r1, r3); // leaves moved r1

            habits.Invalidate(new[] { r1 });

            Assert.AreEqual(0f, habits.Frequency(r0, r1), 1e-4f);
            Assert.AreEqual(0f, habits.Frequency(r1, r3), 1e-4f);
            Assert.AreEqual(1f, habits.Frequency(r0, r2), 1e-4f);
            Assert.AreEqual(1f, habits.Frequency(r2, r3), 1e-4f);
        }

        [Test]
        public void OniIntelOnReconfiguredBacksOffAmbushTimerWhileKeepingStagger()
        {
            HoneycombLayout layout = new HoneycombLayout(4, 4);
            BeliefTuning tuning = new BeliefTuning();
            OniIntel intel0 = new OniIntel(layout, tuning, new SeededRandom(1)) { ClockStart = OniIntel.StaggeredStart(0, 2, 24f) };
            OniIntel intel1 = new OniIntel(layout, tuning, new SeededRandom(2)) { ClockStart = OniIntel.StaggeredStart(1, 2, 24f) };
            intel0.Reset();
            intel1.Reset();

            intel0.Advance(30f);
            intel1.Advance(30f);

            intel0.OnReconfigured(new[] { new RoomId(0, 0) });
            intel1.OnReconfigured(new[] { new RoomId(0, 0) });

            Assert.Less(intel0.SecondsSinceEvidence, tuning.AmbushAfterSeconds);
            Assert.Less(intel1.SecondsSinceEvidence, tuning.AmbushAfterSeconds);
            Assert.Greater(intel1.SecondsSinceEvidence, intel0.SecondsSinceEvidence);
            Assert.IsFalse(intel0.TryBeginAmbush(0, new RoomId(0, 0), out _));
            Assert.IsFalse(intel1.TryBeginAmbush(1, new RoomId(3, 3), out _));
        }

        [Test]
        public void OniIntelNeverPicksUnreachableRoomOrAmbushesInUnexploredRoom()
        {
            HoneycombLayout truth = new HoneycombLayout(4, 4);
            OniCognitiveMap map = new OniCognitiveMap(truth);
            OniIntel intel = new OniIntel(map, new BeliefTuning(), new SeededRandom(9));
            RoomId start = new RoomId(0, 0);

            map.OnReconfigured(start);
            intel.Advance(30f);

            // Only explored room is start: ambush may only pick start (never an unexplored neighbor).
            Assert.IsTrue(intel.TryBeginAmbush(0, start, out AmbushSpot firstSpot));
            Assert.AreEqual(start, firstSpot.Room, "only the explored room is eligible for ambush");
            Assert.IsTrue(map.IsExplored(firstSpot.Room));
            intel.ReleaseClaim(0);

            // Collapse belief onto far unexplored room (3,3): PickRoom must never pick unreachable rooms.
            RoomId far = new RoomId(3, 3);
            intel.Belief.Collapse(far);
            for (int i = 0; i < 30; i++)
            {
                RoomId? picked = intel.PickRoom(0, start, new SeededRandom((ulong)(i + 1)));
                Assert.IsTrue(picked.HasValue);
                Assert.IsTrue(RoomPathing.TryNextStep(map, start, picked.Value, out _), "picked room must be reachable on cognitive map");
                intel.ReleaseClaim(0);
            }

            // Once neighbor (1,0) is observed, ambush becomes possible only in explored rooms (start or (1,0)).
            map.ObserveRoom(new RoomId(1, 0));
            intel.Advance(30f);
            for (int i = 0; i < 20; i++)
            {
                Assert.IsTrue(intel.TryBeginAmbush(0, start, out AmbushSpot spot));
                Assert.IsTrue(map.IsExplored(spot.Room));
                intel.ReleaseClaim(0);
            }
        }

        [Test]
        public void BrainExploresWholeConnectedMapAfterReconfigThenStopsExploring()
        {
            HoneycombLayout truth = new HoneycombLayout(4, 4);
            OniCognitiveMap map = new OniCognitiveMap(truth);
            OniBrain brain = new OniBrain(map, new SeededRandom(42), new OniTuning());
            RoomId at = new RoomId(0, 0);
            brain.Reset(at);
            brain.OnReconfigured(at, new[] { new RoomId(1, 1), new RoomId(2, 2) });

            List<PlayerObservation> nobody = new List<PlayerObservation>();
            int ticksSinceMove = 0;
            bool sawExploring = false;
            for (int t = 0; t < 6000 && map.ExploredCount < truth.Rooms.Count; t++)
            {
                OniIntent intent = brain.Tick(Dt, at, nobody);
                if (intent.Exploring)
                {
                    sawExploring = true;
                }

                if (!intent.Scan && !intent.Hold && !intent.PursueDirect)
                {
                    Assert.IsTrue(truth.Neighbors(at).Contains(intent.NextRoom) || intent.NextRoom == at);
                    ticksSinceMove++;
                    if (ticksSinceMove >= 5 && intent.NextRoom != at)
                    {
                        at = intent.NextRoom;
                        ticksSinceMove = 0;
                    }
                }
            }

            Assert.IsTrue(sawExploring);
            Assert.AreEqual(truth.Rooms.Count, map.ExploredCount, "oni explored every connected room");

            // Once every room is explored, patrol stops marking Exploring.
            OniIntent post = brain.Tick(Dt, at, nobody);
            Assert.IsFalse(post.Exploring);
            Assert.IsFalse(brain.IsExploring);
        }

        [Test]
        public void BrainHeardPlayerInUnknownRoomExploresSteadilyWithoutOscillating()
        {
            HoneycombLayout truth = new HoneycombLayout(4, 4);
            OniCognitiveMap map = new OniCognitiveMap(truth);
            OniBrain brain = new OniBrain(map, new SeededRandom(11), new OniTuning());
            RoomId at = new RoomId(0, 0);
            RoomId loudRoom = new RoomId(3, 3);
            brain.Reset(at);
            brain.OnReconfigured(at, null);

            PlayerObservation loud = new PlayerObservation
            {
                PlayerId = 0,
                Room = loudRoom,
                Distance = 20f,
                Sprinting = true,
                Moving = true,
                MovingRecently = true,
                NoiseLevel = 1f
            };

            OniIntent first = brain.Tick(Dt, at, new List<PlayerObservation> { loud });
            Assert.AreEqual(OniState.Chase, first.State);
            Assert.IsFalse(first.PursueDirect);
            Assert.IsTrue(first.Exploring, "target room is unknown on cognitive map so oni explores toward it");

            // Standing in the same room across several ticks without discovering new rooms must keep a steady NextRoom (no frame-to-frame flip).
            RoomId steadyStep = first.NextRoom;
            for (int t = 0; t < 10; t++)
            {
                OniIntent repeat = brain.Tick(Dt, at, new List<PlayerObservation> { loud });
                Assert.AreEqual(steadyStep, repeat.NextRoom, "committed frontier must not jitter");
                Assert.IsTrue(repeat.Exploring);
            }
        }

        [Test]
        public void BrainPursuesVisiblePlayerInSameRoomDirectlyRightAfterReconfig()
        {
            HoneycombLayout truth = new HoneycombLayout(4, 4);
            OniCognitiveMap map = new OniCognitiveMap(truth);
            OniBrain brain = new OniBrain(map, new SeededRandom(5), new OniTuning());
            RoomId at = new RoomId(1, 1);
            brain.Reset(at);
            brain.OnReconfigured(at, new[] { at });

            PlayerObservation seen = new PlayerObservation
            {
                PlayerId = 0,
                Room = at,
                Distance = 4f,
                Visible = true,
                NoiseLevel = 0.2f
            };

            OniIntent intent = brain.Tick(Dt, at, new List<PlayerObservation> { seen });
            Assert.AreEqual(OniState.Chase, intent.State);
            Assert.IsTrue(intent.PursueDirect);
            Assert.IsFalse(intent.Exploring);
        }

        [Test]
        public void BrainDoesNotAmbushImmediatelyAfterReconfigAndOnlyAmbushesInExploredRooms()
        {
            HoneycombLayout truth = new HoneycombLayout(4, 4);
            OniCognitiveMap map = new OniCognitiveMap(truth);
            OniBrain brain = new OniBrain(map, new SeededRandom(17), new OniTuning());
            RoomId at = new RoomId(0, 0);
            brain.Reset(at);

            List<PlayerObservation> nobody = new List<PlayerObservation>();
            for (int i = 0; i < 300; i++)
            {
                brain.Tick(Dt, at, nobody);
            }

            brain.OnReconfigured(at, null);
            OniIntent immediatelyAfter = brain.Tick(Dt, at, nobody);
            Assert.AreNotEqual(OniState.Ambush, immediatelyAfter.State);

            int ticksSinceMove = 0;
            int ambushesSeen = 0;
            for (int i = 0; i < 2000; i++)
            {
                OniIntent intent = brain.Tick(Dt, at, nobody);
                if (intent.State == OniState.Ambush)
                {
                    ambushesSeen++;
                    Assert.IsTrue(map.IsExplored(intent.AmbushRoom), "ambush room must already be explored");
                }

                if (!intent.Scan && !intent.Hold && !intent.PursueDirect)
                {
                    ticksSinceMove++;
                    if (ticksSinceMove >= 5 && intent.NextRoom != at)
                    {
                        at = intent.NextRoom;
                        ticksSinceMove = 0;
                    }
                }
            }

            Assert.Greater(ambushesSeen, 0);
        }

        [Test]
        public void MultiSeedMovingFloorSimulationExploresAndNeverStalls()
        {
            ProceduralHoneycombGenerator generator = new ProceduralHoneycombGenerator();
            List<PlayerObservation> nobody = new List<PlayerObservation>();

            for (ulong seed = 1; seed <= 8; seed++)
            {
                MazeGenParams genParams = MazeGenParams.Default(4, 4, seed);
                genParams.CarveRatio = 0.14f;
                MazeTopology topo = generator.Generate(genParams);
                FloorArrangement arrangement = new FloorArrangement(topo.Rooms, 4, 4);
                RoomDoors doors = RoomDoorPlanner.Plan(topo.Rooms, new SeededRandom(seed + 100));
                ArrangedLayout arranged = new ArrangedLayout(arrangement, doors);

                int exitLocalEdge = 0;
                for (int e = 0; e < 6; e++)
                {
                    if (arranged.Edges(topo.ExitCoord)[e].State == EdgeState.FacesNothing)
                    {
                        exitLocalEdge = e;
                        break;
                    }
                }

                ArrangementConnectivity.Repair(arranged, doors, topo.ExitCoord, new SeededRandom(seed + 200), false);
                arranged.Refresh();
                DoorFates.AtFloorStart(arranged, doors, seed + 300UL);

                IReadOnlyList<RoomMove> moves = ReconfigPlanner.Plan(
                    arrangement, topo.ExitCoord, exitLocalEdge, new HashSet<RoomId>(), ReconfigAmount.For(4),
                    new SeededRandom(seed + 400));

                var placements = new List<(RoomId, HexCell, int)>();
                var movedIds = new List<RoomId>();
                foreach (RoomMove move in moves)
                {
                    placements.Add((move.Room, move.To, move.ToTurn));
                    movedIds.Add(move.Room);
                }

                arrangement.PlaceAll(placements);
                arranged.Refresh();
                ArrangementConnectivity.Repair(arranged, doors, topo.ExitCoord, new SeededRandom(seed + 500), true);
                foreach ((RoomId crRoom, int crEdge) in CrackRules.ExtraCracks(arranged, doors, new SeededRandom(seed + 600), 0))
                {
                    doors.SetCracked(crRoom, crEdge, true);
                }

                OniWayLayout way = new OniWayLayout(arranged);
                OniCognitiveMap[] maps = { new OniCognitiveMap(way), new OniCognitiveMap(way) };
                OniBrain[] brains =
                {
                    new OniBrain(maps[0], new SeededRandom(seed + 700), new OniTuning(), null, 0),
                    new OniBrain(maps[1], new SeededRandom(seed + 800), new OniTuning(), null, 1)
                };

                RoomId[] pos = { topo.Rooms[0], topo.Rooms[topo.Rooms.Count - 1] };
                for (int i = 0; i < 2; i++)
                {
                    brains[i].Reset(pos[i]);
                    brains[i].OnReconfigured(pos[i], movedIds);
                    Assert.AreEqual(1, maps[i].ExploredCount);
                }

                int[] ticksInRoom = { 0, 0 };
                for (int step = 0; step < 3000; step++)
                {
                    for (int i = 0; i < 2; i++)
                    {
                        if (pos[0] == pos[1])
                        {
                            brains[i].SeeAlly(pos[1 - i], null);
                        }

                        OniIntent intent = brains[i].Tick(Dt, pos[i], nobody);
                        if (!intent.Scan && !intent.Hold && !intent.PursueDirect)
                        {
                            Assert.IsTrue(way.Neighbors(pos[i]).Contains(intent.NextRoom) || way.Neighbors(pos[i]).Count == 0,
                                "seed " + seed + " oni " + i + " stepped across a real edge");
                            ticksInRoom[i]++;
                            if (ticksInRoom[i] >= 5 && intent.NextRoom != pos[i])
                            {
                                pos[i] = intent.NextRoom;
                                ticksInRoom[i] = 0;
                            }
                        }
                    }
                }

                Assert.Greater(maps[0].ExploredCount, 5, "seed " + seed + " oni 0 explored outward");
                Assert.Greater(maps[1].ExploredCount, 5, "seed " + seed + " oni 1 explored outward");
            }
        }

        [Test]
        public void BlockedEdgeUnreachableTargetAfterFullExplorationUsesPersistentFallbackGoal()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B, C, D });
            doors[A, 5] = EdgeDoorKind.Swing; // A <-> B
            doors[A, 0] = EdgeDoorKind.Swing; // A <-> C
            doors[B, 5] = EdgeDoorKind.Swing; // B <-> D (will be locked)
            ArrangedLayout truth = new ArrangedLayout(new FloorArrangement(doors.Rooms), doors);
            OniCognitiveMap map = new OniCognitiveMap(truth);
            OniBrain brain = new OniBrain(map, new SeededRandom(3), new OniTuning());
            // B <-> D edge is physically locked/untraversable.
            brain.CanTraverseEdge = (u, v) => !((u == B && v == D) || (u == D && v == B));

            brain.Reset(A);
            brain.OnReconfigured(A, null);

            // Explore the entire traversable component {A, B, C}.
            brain.Tick(Dt, A, new List<PlayerObservation>());
            brain.Tick(Dt, B, new List<PlayerObservation>());
            brain.Tick(Dt, C, new List<PlayerObservation>());
            brain.Tick(Dt, A, new List<PlayerObservation>());

            // Heard player in D, which is unreachable due to CanTraverseEdge blocking B <-> D.
            PlayerObservation loudInD = new PlayerObservation
            {
                PlayerId = 0,
                Room = D,
                Distance = 20f,
                Sprinting = true,
                Moving = true,
                MovingRecently = true,
                NoiseLevel = 1f
            };

            OniIntent first = brain.Tick(Dt, A, new List<PlayerObservation> { loudInD });
            Assert.IsFalse(first.Exploring);
            Assert.AreNotEqual(A, first.NextRoom);
            Assert.IsTrue(first.NextRoom == B || first.NextRoom == C);

            for (int i = 0; i < 10; i++)
            {
                OniIntent next = brain.Tick(Dt, A, new List<PlayerObservation> { loudInD });
                Assert.AreEqual(first.NextRoom, next.NextRoom, "persistent fallbackGoal avoids per-frame neighbor oscillation");
            }
        }
    }
}
