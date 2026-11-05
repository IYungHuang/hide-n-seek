using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>A move really changes places: rooms travel apart to their new cells, turn, dock, and the walls and doors follow (moving rooms, D-080).</summary>
    public class ReconfigSwapPlayTests : GrabArenaTests
    {
        [TearDown]
        public void SwapTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
            Time.timeScale = 1f;
        }

        private static IEnumerator LoadFloor(int floor, ulong? seed = null)
        {
            GrayboxBootstrap.StartFloor = floor;
            GrayboxBootstrap.SeedOverride = seed;
            yield return Load(1);
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                each.gameObject.SetActive(false);
            }
        }

        private static IEnumerator Until(System.Func<bool> done, float gameSeconds, string what)
        {
            float start = Time.time;
            while (!done())
            {
                Assert.Less(Time.time - start, gameSeconds, "timed out waiting for " + what);
                yield return null;
            }
        }

        private static IEnumerator RunOneMove(GrayboxGame game, System.Action each = null)
        {
            int done = game.Reconfig.Done;
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            yield return Until(() =>
            {
                each?.Invoke();
                return game.Reconfig.Done > done && game.Reconfig.Phase == ReconfigPhase.Idle;
            }, 60f, "the move to finish");
            Time.timeScale = 1f;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
        }

        private static float YawOf(Room room) => Mathf.DeltaAngle(0f, room.transform.eulerAngles.y);

        [UnityTest]
        public IEnumerator AfterAMoveTheRoomsAreWhereTheArrangementSays([Values(3, 6)] int floor)
        {
            yield return LoadFloor(floor, 52UL);
            GrayboxGame game = GrayboxGame.Instance;
            RoomMap map = game.Map;
            Dictionary<RoomId, (HexCell Cell, int Turn)> before = map.Arrangement.Rooms.ToDictionary(r => r, r => (map.Arrangement.CellOf(r), map.Arrangement.TurnOf(r)));
            yield return RunOneMove(game);
            int changed = 0;
            foreach (Room room in Object.FindObjectsOfType<Room>())
            {
                RoomId id = RoomMap.ToId(room);
                HexCell cell = map.Arrangement.CellOf(id);
                int turn = map.Arrangement.TurnOf(id);
                (float x, float z) = HexGeometry.CellCenter(cell);
                Assert.AreEqual(x, room.transform.position.x, 0.01f, room.Coord + " x");
                Assert.AreEqual(z, room.transform.position.z, 0.01f, room.Coord + " z");
                Assert.AreEqual(cell, room.Cell);
                Assert.AreEqual(turn, room.Turn);
                Assert.AreEqual(Mathf.DeltaAngle(-60f * turn, YawOf(room)), 0f, 0.5f, room.Coord + " yaw");
                changed += before[id] != (cell, turn) ? 1 : 0;
            }

            Assert.Greater(changed, 0, "something moved");
        }

        [UnityTest]
        public IEnumerator ATurnedRoomsEdgesFaceWhereTheRulesSay()
        {
            yield return LoadFloor(3, 52UL);
            GrayboxGame game = GrayboxGame.Instance;
            RoomMap map = game.Map;
            ArrangedLayout layout = (ArrangedLayout)map.Layout;
            yield return RunOneMove(game);
            int turned = 0;
            foreach (Room room in Object.FindObjectsOfType<Room>())
            {
                RoomId id = RoomMap.ToId(room);
                turned += room.Turn != 0 ? 1 : 0;
                for (int e = 0; e < 6; e++)
                {
                    NavBlocks.EdgeAxis(room, e, out Vector3 mid, out Vector3 axis);
                    int world = map.Arrangement.WorldEdge(id, e);
                    float angle = Mathf.Atan2(axis.z, axis.x) * Mathf.Rad2Deg;
                    Assert.AreEqual(0f, Mathf.DeltaAngle(60f + 60f * world, angle), 0.5f, room.Coord + " edge " + e + " should face world edge " + world);
                    Vector3 expected = room.Center + new Vector3(Mathf.Cos((60f + 60f * world) * Mathf.Deg2Rad), 0f, Mathf.Sin((60f + 60f * world) * Mathf.Deg2Rad)) * (7.5f * Mathf.Sqrt(3f) * 0.5f);
                    Assert.Less(Vector3.Distance(mid, expected), 0.1f);
                    ResolvedEdge edge = layout.Edges(id)[e];
                    if (edge.State == EdgeState.Open)
                    {
                        NavBlocks.EdgeAxis(map.Get(edge.Across.Value), edge.AcrossLocalEdge, out Vector3 other, out _);
                        Assert.Less(Vector3.Distance(mid, other), 0.01f, room.Coord + " edge " + e + " meets its neighbour's");
                    }
                }
            }

            Assert.AreEqual(3, turned, "floor three turns three rooms");
        }

        private static Vector2[] Corners(Room room)
        {
            Vector2[] result = new Vector2[6];
            for (int k = 0; k < 6; k++)
            {
                float a = (30f + 60f * k) * Mathf.Deg2Rad;
                Vector3 p = room.transform.TransformPoint(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 7.5f);
                result[k] = new Vector2(p.x, p.z);
            }

            return result;
        }

        private static float Separation(Vector2[] a, Vector2[] b)
        {
            float best = float.MinValue;
            foreach (Vector2[] poly in new[] { a, b })
            {
                for (int i = 0; i < 6; i++)
                {
                    Vector2 edge = poly[(i + 1) % 6] - poly[i];
                    Vector2 n = new Vector2(edge.y, -edge.x).normalized;
                    float minA = a.Min(p => Vector2.Dot(p, n)), maxA = a.Max(p => Vector2.Dot(p, n));
                    float minB = b.Min(p => Vector2.Dot(p, n)), maxB = b.Max(p => Vector2.Dot(p, n));
                    best = Mathf.Max(best, Mathf.Max(minB - maxA, minA - maxB));
                }
            }

            return best;
        }

        [UnityTest]
        public IEnumerator DuringASwapNoRoomTouchesAnother()
        {
            yield return LoadFloor(6, 52UL);
            GrayboxGame game = GrayboxGame.Instance;
            Room[] rooms = Object.FindObjectsOfType<Room>();
            float nextCheck = 0f;
            float smallest = float.MaxValue;
            int checks = 0;
            yield return RunOneMove(game, () =>
            {
                if (Time.time < nextCheck)
                {
                    return;
                }

                nextCheck = Time.time + 0.05f;
                Vector2[][] corners = rooms.Select(Corners).ToArray();
                for (int i = 0; i < rooms.Length; i++)
                {
                    for (int j = i + 1; j < rooms.Length; j++)
                    {
                        smallest = Mathf.Min(smallest, Separation(corners[i], corners[j]));
                    }
                }

                checks++;
            });
            Debug.Log($"SWAPGAP smallest gap between any two rooms over {checks} checks: {smallest:F3} m");
            Assert.Greater(checks, 20);
            Assert.Greater(smallest, -0.02f, "rooms may close up on each other at the end, never pass through");
            Assert.AreEqual(1, game.Reconfig.Done);
        }

        private IEnumerator SteerTo(PlayerController player, ScriptedPlayerInput scripted, Vector3 target, float reach, float seconds, string what, Door door = null)
        {
            float start = Time.time;
            while (true)
            {
                Vector3 flat = target - player.transform.position;
                flat.y = 0f;
                if (flat.magnitude < reach)
                {
                    break;
                }

                Assert.Less(Time.time - start, seconds, "timed out walking to " + what + "; player at " + player.transform.position + " target " + target
                    + (door != null ? "; door " + door.name + " angle " + door.Angle + " jammed " + door.IsJammed + " solid " + door.LeavesBlockMovement + " sealed " + door.IsSealed + " at " + door.Midpoint + " normal " + door.Normal + " repair " + door.GetComponentInParent<Room>().Edges.Any(e => e != null && e.Door == door && e.DoorBuiltLater) : ""));
                Assert.Greater(player.Rigid.position.y, -1f, "the player fell on the way to " + what);
                player.transform.rotation = Quaternion.LookRotation(flat.normalized);
                scripted.Current = new PlayerInputFrame { MoveY = 1f };
                yield return null;
            }

            scripted.Current = default;
        }

        [UnityTest]
        public IEnumerator EveryRoomReachesTheExitAfterAMove([Values(3, 6)] int floor, [Values(1UL, 2UL, 3UL, 4UL, 5UL, 6UL)] ulong seed)
        {
            yield return LoadFloor(floor, seed);
            GrayboxGame game = GrayboxGame.Instance;
            RoomMap map = game.Map;
            ArrangedLayout layout = (ArrangedLayout)map.Layout;
            PlayerController player = game.Players[0].Controller;
            ScriptedPlayerInput scripted = new ScriptedPlayerInput();
            player.InputSource = scripted;
            game.Players[0].Pressure.SetSafeSeconds(100000f);
            yield return RunOneMove(game);
            Time.timeScale = 1f;

            RoomId exit = RoomMap.ToId(ExitGate.Instance.ExitRoom);

            HashSet<RoomId> reaching = ArrangementConnectivity.RoomsThatReach(layout, map.RoomDoors, exit);
            System.Text.StringBuilder report = new System.Text.StringBuilder("exit " + exit + " at " + map.Arrangement.CellOf(exit) + ";");
            foreach (RoomId stranded in layout.Rooms.Where(r => !reaching.Contains(r)))
            {
                report.Append(" [" + stranded + " at " + map.Arrangement.CellOf(stranded) + " turn " + map.Arrangement.TurnOf(stranded) + ":");
                for (int e = 0; e < 6; e++)
                {
                    ResolvedEdge edge = layout.Edges(stranded)[e];
                    report.Append(" " + e + "=" + edge.State + (edge.Across.HasValue ? "->" + edge.Across.Value + (reaching.Contains(edge.Across.Value) ? "(in)" : "") : "") + "/" + map.RoomDoors[stranded, e]);
                }

                report.Append("]");
            }

            Assert.AreEqual(layout.Rooms.Count, reaching.Count, "every room reaches the exit on paper: " + report);

            // From the farthest room, on foot, door by door.
            Dictionary<RoomId, RoomId> next = new Dictionary<RoomId, RoomId>();
            Dictionary<RoomId, int> distance = new Dictionary<RoomId, int> { [exit] = 0 };
            Queue<RoomId> queue = new Queue<RoomId>(new[] { exit });
            while (queue.Count > 0)
            {
                RoomId at = queue.Dequeue();
                foreach (RoomId n in layout.Neighbors(at))
                {
                    if (!distance.ContainsKey(n))
                    {
                        distance[n] = distance[at] + 1;
                        next[n] = at;
                        queue.Enqueue(n);
                    }
                }
            }

            RoomId far = distance.OrderByDescending(p => p.Value).ThenBy(p => p.Key.Q).ThenBy(p => p.Key.R).First().Key;
            Teleport(player, new Vector3(map.Get(far).Center.x, 0.1f, map.Get(far).Center.z));
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            RoomId current = far;
            while (current != exit)
            {
                RoomId step = next[current];
                Door door = map.GetDoorBetween(current, step);
                Assert.IsNotNull(door, "a door joins " + current + " and " + step);
                Vector3 along = (map.Get(step).Center - map.Get(current).Center).normalized;
                yield return SteerTo(player, scripted, map.Get(current).Center, 0.8f, 12f, "the middle of " + current);
                yield return SteerTo(player, scripted, door.Midpoint - along * 1.8f, 0.6f, 12f, "the door before " + step);
                yield return SteerTo(player, scripted, door.Midpoint + along * 2.2f, 0.6f, 12f, "through the door into " + step, door);
                current = step;
            }

            if (map.Get(exit).Edges.Any(e => e.IsExit))
            {
                // The gate stands in a wall of the room, facing outward: walk up to it from inside.
                Vector3 gate = ExitGate.Instance.transform.position - ExitGate.Instance.transform.forward * 3f;
                yield return SteerTo(player, scripted, map.Get(exit).Center, 0.8f, 12f, "the middle of the exit room");
                yield return SteerTo(player, scripted, gate, 0.8f, 12f, "the exit gate");
            }
            else
            {
                // No edge faces the outside: the gate stands in the middle of the room; being in the room is as far as the walk goes.
                Assert.AreEqual(map.Get(exit), map.Nearest(player.PhysicalPosition));
            }
        }

        [UnityTest]
        public IEnumerator TheSecondMoveStartsFromWhereTheFirstLeftThem()
        {
            yield return LoadFloor(6, 52UL);
            GrayboxGame game = GrayboxGame.Instance;
            RoomMap map = game.Map;
            List<RoomMove> first = new List<RoomMove>();
            yield return RunOneMove(game, () =>
            {
                if (game.Reconfig.CurrentMoves.Count > 0 && first.Count == 0)
                {
                    first.AddRange(game.Reconfig.CurrentMoves);
                }
            });
            Assert.Greater(first.Count, 0);
            Dictionary<RoomId, (HexCell, int)> where = map.Arrangement.Rooms.ToDictionary(r => r, r => (map.Arrangement.CellOf(r), map.Arrangement.TurnOf(r)));
            List<RoomMove> second = new List<RoomMove>();
            yield return RunOneMove(game, () =>
            {
                if (game.Reconfig.CurrentMoves.Count > 0 && second.Count == 0)
                {
                    second.AddRange(game.Reconfig.CurrentMoves);
                }
            });
            Assert.AreEqual(2, game.Reconfig.Done);
            Assert.Greater(second.Count, 0);
            foreach (RoomMove move in second)
            {
                Assert.AreEqual(where[move.Room].Item1, move.From, move.Room + " starts where the first move left it");
                Assert.AreEqual(where[move.Room].Item2, move.FromTurn);
                RoomMove firstMove = first.FirstOrDefault(m => m.Room == move.Room);
                if (firstMove.Room == move.Room && first.Any(m => m.Room == move.Room))
                {
                    Assert.AreEqual(firstMove.To, move.From);
                    Assert.AreEqual(firstMove.ToTurn, move.FromTurn);
                }
            }
        }

        [UnityTest]
        public IEnumerator ResettingMidSwapRestoresTheFirstArrangement([Values(ReconfigPhase.Swapping, ReconfigPhase.Closing)] ReconfigPhase when)
        {
            yield return LoadFloor(6, 52UL);
            GrayboxGame game = GrayboxGame.Instance;
            RoomMap map = game.Map;
            FloorArrangement first = map.Arrangement.Clone();
            int doorsBefore = map.Doors.Count;
            int platesBefore = map.Rooms.Sum(r => r.Edges.Count(e => e != null && e.PlugOn));
            List<string> doorNames = map.Doors.Select(d => d.name).OrderBy(n => n).ToList();
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            yield return Until(() => game.Reconfig.Phase == when && (when == ReconfigPhase.Swapping || game.Reconfig.Spread01 < 0.7f), 60f, "the phase to reset in");
            Time.timeScale = 1f;
            game.ResetRound();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(ReconfigPhase.Idle, game.Reconfig.Phase);
            foreach (Room room in map.Rooms)
            {
                RoomId id = RoomMap.ToId(room);
                Assert.AreEqual(first.CellOf(id), map.Arrangement.CellOf(id));
                Assert.AreEqual(first.TurnOf(id), map.Arrangement.TurnOf(id));
                Assert.AreEqual(first.CellOf(id), room.Cell);
                (float x, float z) = HexGeometry.CellCenter(first.CellOf(id));
                Assert.AreEqual(x, room.transform.position.x, 0.01f);
                Assert.AreEqual(z, room.transform.position.z, 0.01f);
                Assert.AreEqual(0f, Mathf.DeltaAngle(-60f * first.TurnOf(id), YawOf(room)), 0.5f);
            }

            Assert.AreEqual(doorsBefore, map.Doors.Count);
            CollectionAssert.AreEqual(doorNames, map.Doors.Select(d => d.name).OrderBy(n => n).ToList(), "the doors in play are the first ones again");
            Assert.AreEqual(platesBefore, map.Rooms.Sum(r => r.Edges.Count(e => e != null && e.PlugOn)), "and so are the walls");
            Assert.IsFalse(map.Rooms.Any(r => r.Edges.Any(e => e != null && e.DoorBuiltLater)), "no door a repair opened is left");
        }

        [UnityTest]
        public IEnumerator PausingMidSwapResumesWhereItWas()
        {
            yield return LoadFloor(6, 52UL);
            GrayboxGame game = GrayboxGame.Instance;
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            yield return Until(() => game.Reconfig.Phase == ReconfigPhase.Swapping && game.Reconfig.CurrentMoves.Count > 0, 60f, "the swap");
            yield return Seconds(1f);
            Time.timeScale = 1f;
            game.TogglePause();
            yield return new WaitForSecondsRealtime(0.2f);
            Room mover = Object.FindObjectsOfType<Room>().First(r => r.Center != r.Platform.Home && game.Reconfig.CurrentMoves.Any(m => m.Room == RoomMap.ToId(r)));
            Vector3 frozen = mover.Center;
            float yaw = YawOf(mover);
            yield return new WaitForSecondsRealtime(2f);
            Assert.Less(Vector3.Distance(mover.Center, frozen), 1e-4f, "the room did not move while paused");
            Assert.AreEqual(yaw, YawOf(mover), 1e-3f);
            game.TogglePause();
            Time.timeScale = 4f;
            yield return Until(() => game.Reconfig.Done == 1, 60f, "the move to finish after the pause");
            Time.timeScale = 1f;
            foreach (Room room in Object.FindObjectsOfType<Room>())
            {
                (float x, float z) = HexGeometry.CellCenter(room.Cell);
                Assert.Less(Vector2.Distance(new Vector2(x, z), new Vector2(room.transform.position.x, room.transform.position.z)), 0.05f);
            }
        }

        [UnityTest]
        public IEnumerator FloorTwoHasNoDirector()
        {
            yield return LoadFloor(2, 52UL);
            Assert.IsNull(GrayboxGame.Instance.Reconfig);
            Assert.IsEmpty(Object.FindObjectsOfType<Room>().Where(r => r.GetComponent<Rigidbody>() != null));
            Assert.IsEmpty(Object.FindObjectsOfType<RoomPlatform>());
        }
    }
}
