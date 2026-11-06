using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// What a move does to the special doors of a real floor (D-081): the alarm opens every grate and bulkhead door, the rooms that changed
    /// place drop their turnstiles, each opened door closes again or stays open broken; a floor the oni would be penned in on begins with
    /// the cutting door already broken (floors that move) or an ordinary door there (floors that stay still).
    /// </summary>
    public class DoorFatesPlayTests : GrabArenaTests
    {
        private RoomMap map;

        [TearDown]
        public void FatesTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.ArchetypesEnabled = false;
            Time.timeScale = 1f;
        }

        private IEnumerator LoadFloor(int floor, ulong seed, bool props = true, bool onis = false)
        {
            GrayboxBootstrap.StartFloor = floor;
            GrayboxBootstrap.SeedOverride = seed;
            GrayboxBootstrap.PropsEnabled = props;
            yield return Load(1);
            game = GrayboxGame.Instance;
            map = game.Map;
            game.Players[0].Pressure.SetSafeSeconds(100000f);
            if (!onis)
            {
                foreach (OniController each in Object.FindObjectsOfType<OniController>())
                {
                    each.gameObject.SetActive(false);
                }
            }
        }

        private ArrangedLayout Layout => (ArrangedLayout)map.Layout;

        /// <summary>Every door of every room, in play or not, with the room that owns it and its own edge.</summary>
        private IEnumerable<(Room Room, int Edge, Door Door)> AllDoors()
        {
            foreach (Room room in map.Rooms.OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                for (int e = 0; e < 6; e++)
                {
                    if (room.Edges[e] != null && room.Edges[e].Door != null)
                    {
                        yield return (room, e, room.Edges[e].Door);
                    }
                }
            }
        }

        private List<Door> ShownOf(params DoorKind[] kinds) => AllDoors().Where(d => room_Shown(d.Room, d.Edge) && kinds.Contains(d.Door.Kind)).Select(d => d.Door).ToList();

        private bool room_Shown(Room room, int edge) => room.Edges[edge].DoorShown;

        private IEnumerator WaitForPhase(ReconfigPhase phase, float gameSeconds)
        {
            float start = Time.time;
            while (game.Reconfig.Phase != phase)
            {
                Assert.Less(Time.time - start, gameSeconds, "timed out waiting for " + phase);
                yield return null;
            }
        }

        private IEnumerator OneMove()
        {
            int done = game.Reconfig.Done;
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            float start = Time.time;
            while (game.Reconfig.Done == done && Time.time - start < 60f)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            Assert.AreEqual(done + 1, game.Reconfig.Done);
            yield return new WaitForFixedUpdate();
        }

        /// <summary>Loads floors from <paramref name="firstSeed"/> on until <paramref name="suits"/> says one is worth testing (at most 14 tries).</summary>
        private IEnumerator FindFloor(int floor, System.Func<bool> suits, ulong firstSeed = 1UL)
        {
            for (ulong seed = firstSeed; seed < firstSeed + 14UL; seed++)
            {
                yield return LoadFloor(floor, seed);
                if (suits())
                {
                    Debug.Log($"DOORFATES floor {floor} seed {seed}");
                    yield break;
                }
            }

            Assert.Fail("no suitable floor " + floor + " in 14 seeds");
        }

        private static bool IsBroken(Door door) => door.IsStuckOpen || door.IsCollapsed;

        [UnityTest]
        public IEnumerator WarningOpensEverySpecialDoorOnTheFloor()
        {
            yield return FindFloor(3, () => ShownOf(DoorKind.RollupGrate, DoorKind.BulkheadDoor).Count(d => !d.IsStuckOpen) >= 2);
            List<Door> doors = ShownOf(DoorKind.RollupGrate, DoorKind.BulkheadDoor).Where(d => !d.IsStuckOpen).ToList();
            game.Reconfig.TriggerNow();
            yield return WaitForPhase(ReconfigPhase.Warning, 5f);
            yield return null;
            foreach (Door door in doors)
            {
                Assert.IsTrue(door.IsCycling, door.name + " opens with the alarm");
            }

            Time.timeScale = 4f;
            yield return Seconds(3f);
            Assert.IsTrue(doors.All(d => d.Kind == DoorKind.RollupGrate ? d.IsGrateLifted : (d.IsBulkheadOpen || d.BulkheadSlideProgress > 0.9f)), "every one is open, whichever room it is in");
        }

        [UnityTest]
        public IEnumerator AfterTheMoveEachCycledDoorIsClosedOrJammed([Values(3, 6)] int floor)
        {
            yield return FindFloor(floor, () => ShownOf(DoorKind.RollupGrate, DoorKind.BulkheadDoor).Count(d => !d.IsStuckOpen) >= 2);
            List<(Room Room, int Edge, Door Door)> cycling = AllDoors().Where(d => room_Shown(d.Room, d.Edge) && !d.Door.IsStuckOpen
                && (d.Door.Kind == DoorKind.RollupGrate || d.Door.Kind == DoorKind.BulkheadDoor)).ToList();
            yield return OneMove();
            Time.timeScale = 4f;
            yield return Until(() => cycling.All(d => !d.Door.IsCycling), 8f);
            Time.timeScale = 1f;
            int jammed = 0;
            foreach ((Room room, int edge, Door door) in cycling)
            {
                bool shouldStick = map.RoomDoors.StuckOpen(RoomMap.ToId(room), edge);
                Assert.IsFalse(door.IsCycling, door.name);
                Assert.AreEqual(shouldStick, door.IsStuckOpen, door.name + " matches the rules' fate");
                if (shouldStick)
                {
                    jammed++;
                    Assert.IsTrue(door.CanOniPass() || door.FacesNothing, door.name + " is open for good");
                }
                else
                {
                    Assert.IsTrue(door.IsClosed, door.name + " is shut again");
                }
            }

            Debug.Log($"DOORFATES floor {floor}: {cycling.Count} cycled doors, {jammed} jammed");
        }

        [UnityTest]
        public IEnumerator OnlyMovedRoomsTurnstilesFall()
        {
            yield return FindFloor(3, () => ShownOf(DoorKind.TurnstileGate).Count(d => !d.IsCollapsed) >= 2 && DoorFates.OnisCanReachEverywhere(Layout, map.RoomDoors));
            List<(Room Room, int Edge, Door Door)> turnstiles = AllDoors().Where(d => d.Door.Kind == DoorKind.TurnstileGate && room_Shown(d.Room, d.Edge) && !d.Door.IsCollapsed).ToList();
            HashSet<RoomId> moved = new HashSet<RoomId>();
            game.Reconfig.TriggerNow();
            Time.timeScale = 4f;
            yield return WaitForPhase(ReconfigPhase.Swapping, 40f);
            foreach (RoomMove move in game.Reconfig.CurrentMoves)
            {
                if (move.From != move.To || move.FromTurn != move.ToTurn)
                {
                    moved.Add(move.Room);
                }
            }

            yield return WaitForPhase(ReconfigPhase.Idle, 40f);
            Time.timeScale = 1f;
            yield return new WaitForFixedUpdate();
            int fell = 0;
            int stood = 0;
            foreach ((Room room, int edge, Door door) in turnstiles)
            {
                RoomId id = RoomMap.ToId(room);
                bool hosting = Layout.Edges(id)[edge].HostsDoor;
                if (moved.Contains(id) && hosting)
                {
                    Assert.IsTrue(door.IsCollapsed, door.name + " is on a room that changed place");
                    fell++;
                }
                else if (!moved.Contains(id))
                {
                    stood += door.IsCollapsed ? 0 : 1;
                }
            }

            Debug.Log($"DOORFATES turnstiles: {turnstiles.Count}, moved rooms {moved.Count}, fell {fell}, stood on unmoved rooms {stood}");
            if (turnstiles.Any(t => !moved.Contains(RoomMap.ToId(t.Room))))
            {
                Assert.Greater(stood, 0, "a turnstile on a room that stayed is still standing when the oni had a way anyway");
            }
        }

        [UnityTest]
        public IEnumerator TheTurnstilesThatCreakAreTheOnesThatFall()
        {
            int verified = 0;
            for (ulong seed = 1; seed <= 12 && verified == 0; seed++)
            {
                yield return LoadFloor(3, seed);
                List<Door> turnstiles = ShownOf(DoorKind.TurnstileGate).Where(d => !d.IsCollapsed).ToList();
                if (turnstiles.Count == 0)
                {
                    continue;
                }

                game.Reconfig.TriggerNow();
                Time.timeScale = 4f;
                yield return WaitForPhase(ReconfigPhase.Swapping, 40f);
                yield return null;
                List<Door> creaking = turnstiles.Where(d => d.IsCollapseWarning).ToList();
                yield return WaitForPhase(ReconfigPhase.Idle, 40f);
                Time.timeScale = 1f;
                yield return new WaitForFixedUpdate();
                Debug.Log($"DOORFATES seed {seed}: creaking {creaking.Count} of {turnstiles.Count} turnstiles");
                foreach (Door door in creaking)
                {
                    Assert.IsTrue(door.IsCollapsed, door.name + " creaked, so it falls");
                    Assert.IsFalse(door.IsCollapseWarning, "and the warning is over");
                }

                foreach (Door door in turnstiles.Where(d => !d.IsCollapsed))
                {
                    Assert.IsFalse(creaking.Contains(door), door.name + " stands, so it did not creak");
                }

                verified += creaking.Count;
            }

            Assert.Greater(verified, 0, "some turnstile creaked and fell within 12 seeds");
        }

        public static ulong[] EightSeeds => new ulong[] { 1UL, 2UL, 3UL, 4UL, 5UL, 6UL, 7UL, 8UL };

        [UnityTest]
        public IEnumerator AFloorThatStartsCutOffForTheOniStartsWithABrokenDoor()
        {
            // Floor 3, seed 7: the one the earlier run left with an oni in Room_1_2 (D-080 follow-up).
            yield return LoadFloor(3, 7UL, onis: true);
            Assert.IsTrue(DoorFates.OnisCanReachEverywhere(Layout, map.RoomDoors), "every room has a way for the oni");
            Dictionary<string, bool> broken = AllDoors().ToDictionary(d => d.Door.name + d.Room.Coord + d.Edge, d => IsBroken(d.Door));
            Debug.Log($"DOORFATES floor 3 seed 7 starts with {broken.Count(b => b.Value)} broken doors");
            game.ResetRound();
            yield return null;
            yield return null;
            Assert.IsTrue(DoorFates.OnisCanReachEverywhere(Layout, map.RoomDoors));
            foreach (var d in AllDoors())
            {
                Assert.AreEqual(broken[d.Door.name + d.Room.Coord + d.Edge], IsBroken(d.Door), d.Door.name + " after the reset");
            }
        }

        [UnityTest]
        public IEnumerator OnStillFloorsOnisCanReachEveryRoom([Values(1, 2)] int floor)
        {
            int kept = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                yield return LoadFloor(floor, seed);
                RoomId start = RoomMap.ToId(map.Rooms.First());
                HashSet<RoomId> seen = new HashSet<RoomId> { start };
                Queue<RoomId> open = new Queue<RoomId>();
                open.Enqueue(start);
                while (open.Count > 0)
                {
                    RoomId room = open.Dequeue();
                    foreach (RoomId next in Layout.Neighbors(room))
                    {
                        if (!seen.Contains(next) && map.CanOniPassBetween(room, next))
                        {
                            seen.Add(next);
                            open.Enqueue(next);
                        }
                    }
                }

                Assert.AreEqual(map.Rooms.Count(), seen.Count, $"floor {floor} seed {seed}: the rooms an oni can walk between");
                kept += ShownOf(DoorKind.TurnstileGate, DoorKind.RollupGrate, DoorKind.BulkheadDoor).Count;
            }

            Debug.Log($"DOORFATES still floor {floor}: average special doors left {kept / 20f:F2}");
        }

        [UnityTest]
        public IEnumerator NoCrankOrCardForADoorThatWasReplaced([Values(1, 2)] int floor)
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                yield return LoadFloor(floor, seed);
                bool grate = map.Doors.Any(d => d.Kind == DoorKind.RollupGrate && !d.IsStuckOpen);
                bool bulkhead = map.Doors.Any(d => d.Kind == DoorKind.BulkheadDoor && !d.IsStuckOpen);
                List<PickupItem> items = Object.FindObjectsOfType<PickupItem>().ToList();
                if (!grate)
                {
                    Assert.IsFalse(items.Any(i => i.Type == PickupType.ManualCrank), $"floor {floor} seed {seed}: no grate, no crank");
                }

                if (!bulkhead)
                {
                    Assert.IsFalse(items.Any(i => i.Type == PickupType.BlueKeycard || i.Type == PickupType.RedKeycard || i.Type == PickupType.FuseCell),
                        $"floor {floor} seed {seed}: no bulkhead door, no card or fuse");
                }
            }
        }

        [UnityTest]
        public IEnumerator StillFloorsKeepSomeSpecialDoors()
        {
            float[] average = new float[2];
            for (int floor = 1; floor <= 2; floor++)
            {
                int total = 0;
                for (ulong seed = 1; seed <= 20; seed++)
                {
                    yield return LoadFloor(floor, seed);
                    total += ShownOf(DoorKind.TurnstileGate, DoorKind.RollupGrate, DoorKind.BulkheadDoor).Count;
                }

                average[floor - 1] = total / 20f;
            }

            Debug.Log($"DOORFATES average special doors left: floor 1 {average[0]:F2}, floor 2 {average[1]:F2}");
            Assert.GreaterOrEqual(average[1], 2f, "floor 2 keeps at least two special doors on average (BLOCKED rule)");
        }

        [UnityTest]
        public IEnumerator ResettingAfterTheFatesPutsEveryDoorBack()
        {
            yield return FindFloor(3, () => ShownOf(DoorKind.TurnstileGate, DoorKind.RollupGrate, DoorKind.BulkheadDoor).Count(d => !IsBroken(d)) >= 3);
            Dictionary<Door, bool> first = AllDoors().ToDictionary(d => d.Door, d => IsBroken(d.Door));
            yield return OneMove();
            Time.timeScale = 4f;
            yield return Until(() => AllDoors().All(d => !d.Door.IsCycling), 8f);
            Time.timeScale = 1f;
            int brokenNow = AllDoors().Count(d => IsBroken(d.Door) && !first[d.Door]);
            Debug.Log($"DOORFATES the move broke {brokenNow} doors");
            game.ResetRound();
            yield return null;
            yield return null;
            foreach (var d in AllDoors())
            {
                Assert.AreEqual(first[d.Door], IsBroken(d.Door), d.Door.name + " is as the floor began");
                Assert.IsFalse(d.Door.IsCycling, d.Door.name);
                if (d.Door.Kind == DoorKind.TurnstileGate && !d.Door.IsCollapsed)
                {
                    Assert.IsNull(d.Door.FrameWreck, "no wreck of a turnstile that stands");
                }
            }

            Assert.AreEqual(first.Count(f => f.Value), AllDoors().Count(d => IsBroken(d.Door)));
        }

        [UnityTest]
        public IEnumerator ResettingMidCycleLeavesNoDoorHalfOpen()
        {
            yield return FindFloor(3, () => ShownOf(DoorKind.RollupGrate, DoorKind.BulkheadDoor).Count(d => !d.IsStuckOpen) >= 1);
            game.Reconfig.TriggerNow();
            yield return WaitForPhase(ReconfigPhase.Warning, 5f);
            yield return Seconds(0.4f);
            Assert.IsTrue(AllDoors().Any(d => d.Door.IsCycling), "setup: the alarm has doors moving");
            game.ResetRound();
            yield return null;
            yield return null;
            foreach (var d in AllDoors().Where(d => d.Door.Kind == DoorKind.RollupGrate || d.Door.Kind == DoorKind.BulkheadDoor))
            {
                Assert.IsFalse(d.Door.IsCycling, d.Door.name);
                if (!d.Door.IsStuckOpen)
                {
                    float progress = d.Door.Kind == DoorKind.RollupGrate ? d.Door.GrateLiftProgress : d.Door.BulkheadSlideProgress;
                    Assert.AreEqual(0f, progress, 1e-4f, d.Door.name + " is shut");
                }
            }

            Assert.AreEqual(ReconfigPhase.Idle, game.Reconfig.Phase);
        }

        [UnityTest]
        public IEnumerator TheSecondMoveLeavesBrokenDoorsBrokenAndWrecksOnTheirRoom()
        {
            yield return FindFloor(6, () => ShownOf(DoorKind.TurnstileGate, DoorKind.RollupGrate, DoorKind.BulkheadDoor).Count(d => !IsBroken(d)) >= 3);
            yield return OneMove();
            Time.timeScale = 4f;
            yield return Until(() => AllDoors().All(d => !d.Door.IsCycling), 8f);
            Time.timeScale = 1f;
            List<Door> brokenAfterFirst = AllDoors().Where(d => IsBroken(d.Door)).Select(d => d.Door).ToList();
            yield return Seconds(2f);
            yield return OneMove();
            Time.timeScale = 4f;
            yield return Until(() => AllDoors().All(d => !d.Door.IsCycling), 8f);
            Time.timeScale = 1f;
            foreach (Door door in brokenAfterFirst)
            {
                Assert.IsTrue(IsBroken(door), door.name + " stays broken (it does not roll again)");
            }

            foreach (var d in AllDoors().Where(d => d.Door.IsCollapsed && d.Door.FrameWreck != null))
            {
                GameObject wreck = d.Door.FrameWreck;
                if (wreck.GetComponent<Rigidbody>() == null && wreck.GetComponent<TurnstileWreck>() == null)
                {
                    Room under = map.Nearest(wreck.transform.position);
                    Assert.IsTrue(wreck.transform.IsChildOf(under.transform), d.Door.name + " wreck is part of the room it lies in");
                }
            }
        }

        [UnityTest]
        public IEnumerator TheSameSeedBreaksTheSameDoorsAfterAReset()
        {
            yield return FindFloor(3, () => ShownOf(DoorKind.TurnstileGate, DoorKind.RollupGrate, DoorKind.BulkheadDoor).Count(d => !IsBroken(d)) >= 3);
            yield return OneMove();
            Time.timeScale = 4f;
            yield return Until(() => AllDoors().All(d => !d.Door.IsCycling), 8f);
            Time.timeScale = 1f;
            string one = string.Join(",", AllDoors().Where(d => IsBroken(d.Door)).Select(d => d.Room.Coord + ":" + d.Edge));
            game.ResetRound();
            yield return null;
            yield return null;
            yield return OneMove();
            Time.timeScale = 4f;
            yield return Until(() => AllDoors().All(d => !d.Door.IsCycling), 8f);
            Time.timeScale = 1f;
            string two = string.Join(",", AllDoors().Where(d => IsBroken(d.Door)).Select(d => d.Room.Coord + ":" + d.Edge));
            Assert.AreEqual(one, two);
        }
    }
}
