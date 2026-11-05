using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Rooms have changed place or turn: docking opens and closes the walls and doors (moving rooms, D-080).</summary>
    public class RoomEdgeApplierPlayTests : GrabArenaTests
    {
        private RoomMap map;
        private PlayerRig player;
        private ScriptedPlayerInput scripted;

        [TearDown]
        public void ApplierTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
        }

        private IEnumerator LoadFloor(ulong seed)
        {
            GrayboxBootstrap.StartFloor = 3;
            GrayboxBootstrap.SeedOverride = seed;
            yield return Load(1);
            game = GrayboxGame.Instance;
            map = game.Map;
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                each.gameObject.SetActive(false);
            }

            player = game.Players[0];
            scripted = new ScriptedPlayerInput();
            player.Controller.InputSource = scripted;
            player.Pressure.SetSafeSeconds(100000f);
        }

        private ArrangedLayout Layout => (ArrangedLayout)map.Layout;

        private RoomId ExitRoom => game.Map.RoomDoors.Rooms.First(r => Object.FindObjectsOfType<Room>().First(x => RoomMap.ToId(x) == r).Edges.Any(e => e.IsExit));

        /// <summary>Turns <paramref name="room"/> in place by <paramref name="steps"/> and docks (walls and doors follow the layout).</summary>
        private void Turn(Room room, int steps)
        {
            Place(room, room.Cell, room.Turn + steps);
        }

        private void Place(Room room, HexCell cell, int turn)
        {
            map.Arrangement.Place(RoomMap.ToId(room), cell, turn);
            ReconfigDirector.Settle(room, cell, turn);
            Layout.Refresh();
            RoomEdgeApplier.Apply(map, new (RoomId, int)[0]);
            RoomEdgeApplier.CloseWalls(map);
            Physics.SyncTransforms();
        }

        /// <summary>The first room (in a fixed order) and number of steps to turn it by for which <paramref name="wanted"/> holds on a world edge of it.</summary>
        private (Room Room, int Steps, int WorldEdge)? FindTurn(System.Func<RoomId, ResolvedEdge, ResolvedEdge, bool> wanted, bool sameLocalEdge = false)
        {
            RoomId exit = ExitRoom;
            foreach (Room room in Object.FindObjectsOfType<Room>().OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                RoomId id = RoomMap.ToId(room);
                if (id == exit)
                {
                    continue;
                }

                for (int steps = 1; steps < 6; steps++)
                {
                    FloorArrangement after = map.Arrangement.Clone();
                    after.Place(id, room.Cell, room.Turn + steps);
                    ArrangedLayout layoutAfter = new ArrangedLayout(after, map.RoomDoors);
                    for (int world = 0; world < 6; world++)
                    {
                        // The same place in the world, or (for a door that moves with its room) the same edge of the room.
                        int local = map.Arrangement.LocalEdge(id, world);
                        ResolvedEdge b = Layout.Edges(id)[local];
                        ResolvedEdge a = layoutAfter.Edges(id)[sameLocalEdge ? local : after.LocalEdge(id, world)];
                        if (wanted(id, b, a))
                        {
                            return (room, steps, sameLocalEdge ? after.WorldEdge(id, local) : world);
                        }
                    }
                }
            }

            return null;
        }

        /// <summary>The player stands <paramref name="metres"/> in front of the door on the side it faces from and presses forward.</summary>
        private IEnumerator WalkThrough(Door door, Vector3 from, Vector3 along, float seconds)
        {
            Vector3 start = door.Midpoint - along * from.magnitude;
            Teleport(player.Controller, new Vector3(start.x, 0.1f, start.z));
            player.transform.rotation = Quaternion.LookRotation(along);
            Physics.SyncTransforms();
            yield return null;
            scripted.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Seconds(seconds);
            scripted.Current = default;
        }

        [UnityTest]
        public IEnumerator ADoorMeetingAWallCutsItOpen()
        {
            yield return LoadFloor(41UL);
            var found = FindTurn((id, before, after) =>
                after.State == EdgeState.Open && after.HostsDoor && !after.Across.Value.Equals(id)
                && map.RoomDoors[after.Across.Value, after.AcrossLocalEdge] == EdgeDoorKind.None
                && map.RoomDoors[id, after.LocalEdge] == EdgeDoorKind.Swing && before.State != EdgeState.Open);
            Assert.IsTrue(found.HasValue, "the floor should have a door that can be turned onto a wall");
            Room a = found.Value.Room;
            RoomId aId = RoomMap.ToId(a);
            Turn(a, found.Value.Steps);
            ResolvedEdge edge = Layout.Edges(aId)[map.Arrangement.LocalEdge(aId, found.Value.WorldEdge)];
            Room b = map.Get(edge.Across.Value);
            Assert.IsFalse(b.Edges[edge.AcrossLocalEdge].PlugOn, "the wall that met the door is cut open");
            Door door = a.Edges[edge.LocalEdge].Door;
            Assert.IsTrue(door.gameObject.activeSelf);
            Assert.IsTrue(map.Doors.Contains(door));
            Assert.AreEqual(b.Coord, new Vector2Int(door.RoomB.Q, door.RoomB.R));
            yield return Seconds(0.3f);
            yield return WalkThrough(door, door.Normal * 2.5f, door.Normal, 4f);
            Assert.AreEqual(b, map.Nearest(player.Controller.PhysicalPosition), "the player walked from the turned room into the one it meets");
        }

        [UnityTest]
        public IEnumerator AWallMeetingAWallIsSolid()
        {
            yield return LoadFloor(41UL);
            var found = FindTurn((id, before, after) => before.State == EdgeState.Open && after.State == EdgeState.Wall && after.Across.HasValue);
            Assert.IsTrue(found.HasValue);
            Room a = found.Value.Room;
            RoomId aId = RoomMap.ToId(a);
            Turn(a, found.Value.Steps);
            ResolvedEdge edge = Layout.Edges(aId)[map.Arrangement.LocalEdge(aId, found.Value.WorldEdge)];
            Assert.AreEqual(EdgeState.Wall, edge.State);
            yield return Seconds(0.3f);
            RoomEdge own = a.Edges[edge.LocalEdge];
            Assert.IsTrue(own.PlugOn, "the wall is back");
            NavBlocks.EdgeAxis(a, edge.LocalEdge, out Vector3 mid, out Vector3 axis);
            Assert.IsTrue(Physics.Linecast(mid - axis * 3f + Vector3.up, mid + axis * 3f + Vector3.up, out RaycastHit hit, 1 << GrayboxLayers.TallWall, QueryTriggerInteraction.Ignore));
            Assert.AreEqual("Wall", hit.collider.name);
            Vector3 start = mid - axis * 2.5f;
            Teleport(player.Controller, new Vector3(start.x, 0.1f, start.z));
            player.transform.rotation = Quaternion.LookRotation(axis);
            Physics.SyncTransforms();
            scripted.Current = new PlayerInputFrame { MoveY = 1f, Sprint = true };
            yield return Seconds(3f);
            scripted.Current = default;
            Assert.AreEqual(a, map.Nearest(player.Controller.PhysicalPosition), "no way through");
        }

        [UnityTest]
        public IEnumerator TwoDoorsOnOneEdgeShowOne()
        {
            yield return LoadFloor(41UL);
            var found = FindTurn((id, before, after) =>
                after.State == EdgeState.Open && after.Across.HasValue && !after.Across.Value.Equals(id)
                && map.RoomDoors[id, after.LocalEdge] == EdgeDoorKind.Swing && map.RoomDoors[after.Across.Value, after.AcrossLocalEdge] == EdgeDoorKind.Swing);
            Assert.IsTrue(found.HasValue, "the floor should have two doors that can be turned onto each other");
            Room a = found.Value.Room;
            RoomId aId = RoomMap.ToId(a);
            Turn(a, found.Value.Steps);
            ResolvedEdge edge = Layout.Edges(aId)[map.Arrangement.LocalEdge(aId, found.Value.WorldEdge)];
            Room b = map.Get(edge.Across.Value);
            Door mine = a.Edges[edge.LocalEdge].Door;
            Door theirs = b.Edges[edge.AcrossLocalEdge].Door;
            Door shown = edge.HostsDoor ? mine : theirs;
            Door hidden = edge.HostsDoor ? theirs : mine;
            Assert.IsTrue(shown.gameObject.activeSelf);
            Assert.IsFalse(hidden.gameObject.activeSelf, "the other room's door is hidden");
            Assert.IsTrue(map.Doors.Contains(shown));
            Assert.IsFalse(map.Doors.Contains(hidden));
            yield return Seconds(0.3f);
            Vector3 along = (b.Center - a.Center).normalized;
            yield return WalkThrough(shown, along * 2.5f, along, 4f);
            Assert.AreEqual(b, map.Nearest(player.Controller.PhysicalPosition), "and the player walks through the one that shows");
        }

        [UnityTest]
        public IEnumerator ADoorTurnedOutIsSealed()
        {
            yield return LoadFloor(41UL);
            var found = FindTurn((id, before, after) =>
                after.State == EdgeState.Sealed && map.RoomDoors[id, after.LocalEdge] == EdgeDoorKind.Swing && before.State != EdgeState.Sealed);
            Assert.IsTrue(found.HasValue, "the floor should have a door that can be turned out");
            Room a = found.Value.Room;
            RoomId aId = RoomMap.ToId(a);
            Turn(a, found.Value.Steps);
            Door door = a.Edges[map.Arrangement.LocalEdge(aId, found.Value.WorldEdge)].Door;
            Assert.IsTrue(door.IsSealed);
            Assert.IsFalse(map.Doors.Contains(door));
            Assert.IsFalse(door.CanOniPass());
            yield return Seconds(0.3f);
            yield return WalkThrough(door, door.Normal * -2.5f, door.Normal, 2f);
            Assert.Less(Mathf.Abs(door.Angle), 2f, "locked: it does not give");

            RoomEdgeApplier.UnsealAll(map);
            Assert.IsFalse(door.IsSealed);
            Assert.IsTrue(map.Doors.Contains(door));
            yield return WalkThrough(door, door.Normal * -2.5f, door.Normal, 2f);
            Assert.Greater(Mathf.Abs(door.Angle) + Vector3.Dot(player.Controller.PhysicalPosition - door.Midpoint, door.Normal) * 10f, 5f, "unlocked it gives way");

            RoomEdgeApplier.Refresh(map, false);
            Assert.IsTrue(door.IsSealed, "docking locks it again");
        }

        [UnityTest]
        public IEnumerator AWallReturningOnSomeoneInAnOpeningPutsThemInTheRoom()
        {
            yield return LoadFloor(41UL);
            var found = FindTurn((id, before, after) =>
                before.State == EdgeState.Open && before.HostsDoor && map.RoomDoors[id, before.LocalEdge] == EdgeDoorKind.Swing
                && after.State == EdgeState.Wall && after.Across.HasValue);
            Assert.IsTrue(found.HasValue);
            Room a = found.Value.Room;
            RoomId aId = RoomMap.ToId(a);
            Door old = a.Edges[map.Arrangement.LocalEdge(aId, found.Value.WorldEdge)].Door;
            old.PlaceLeaves(88f);
            Vector3 centre = old.Midpoint;
            Teleport(player.Controller, new Vector3(centre.x, 0.1f, centre.z));
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            Turn(a, found.Value.Steps);
            float start = Time.time;
            float fastest = 0f;
            while (Time.time - start < 1f)
            {
                fastest = Mathf.Max(fastest, player.Controller.Rigid.linearVelocity.magnitude);
                yield return null;
            }

            Vector3 at = player.Controller.PhysicalPosition;
            Assert.Less(fastest, 2f, "carried out at a walking pace, not thrown");
            int wallMask = 1 << GrayboxLayers.TallWall;
            Assert.AreEqual(0, Physics.OverlapCapsule(at + Vector3.up * 0.35f, at + Vector3.up * 1.4f, 0.25f, wallMask, QueryTriggerInteraction.Ignore).Length, "nobody is in the wall");
            ResolvedEdge edge = Layout.Edges(aId)[map.Arrangement.LocalEdge(aId, found.Value.WorldEdge)];
            Assert.IsTrue(a.Edges[edge.LocalEdge].PlugOn && map.Get(edge.Across.Value).Edges[edge.AcrossLocalEdge].PlugOn, "both walls are back");
            Room inRoom = map.Nearest(at);
            Assert.IsTrue(inRoom == a || inRoom == map.Get(edge.Across.Value));
        }

        [UnityTest]
        public IEnumerator SealingADoorBeingPeekedLetsGo()
        {
            yield return LoadFloor(41UL);
            RoomId exit = ExitRoom;
            Door door = null;
            Room host = null;
            Room across = null;
            foreach (Room room in Object.FindObjectsOfType<Room>().OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                for (int e = 0; e < 6 && door == null; e++)
                {
                    ResolvedEdge edge = Layout.Edges(RoomMap.ToId(room))[e];
                    Room other = edge.Across.HasValue ? map.Get(edge.Across.Value) : null;
                    if (edge.State == EdgeState.Open && edge.HostsDoor && room.Edges[e].Door.Kind == DoorKind.StandardSwing && RoomMap.ToId(other) != exit && other != null)
                    {
                        door = room.Edges[e].Door;
                        host = room;
                        across = other;
                    }
                }
            }

            Assert.IsNotNull(door);
            Vector3 stand = door.Midpoint - door.Normal * 1.0f;
            Teleport(player.Controller, new Vector3(stand.x, 0.1f, stand.z));
            player.transform.rotation = Quaternion.LookRotation(door.Normal);
            Physics.SyncTransforms();
            player.Peek.Map = map;
            scripted.Current = new PlayerInputFrame { Peek = true };
            yield return Seconds(0.6f);
            Assert.IsTrue(player.Peek.IsPeeking, "peeking at the door");

            // The room across goes elsewhere: the door faces nothing and is locked.
            Place(across, new HexCell(60, 60), 0);
            yield return Seconds(0.4f);
            Assert.IsTrue(door.IsSealed);
            Assert.IsFalse(player.Peek.IsPeeking, "the hand lets go of a sealed door");
            Assert.Less(Mathf.Abs(door.Angle), 2f);
            scripted.Current = default;
            Assert.IsNotNull(host);
        }

        [UnityTest]
        public IEnumerator ARepairDoorIsAnOrdinaryDoorEverybodyMeets()
        {
            yield return LoadFloor(41UL);
            Room a = null;
            int local = -1;
            RoomId exit = ExitRoom;
            foreach (Room room in Object.FindObjectsOfType<Room>().OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                for (int e = 0; e < 6 && local < 0; e++)
                {
                    ResolvedEdge edge = Layout.Edges(RoomMap.ToId(room))[e];
                    if (edge.State == EdgeState.Wall && edge.Across.HasValue && RoomMap.ToId(room) != exit)
                    {
                        a = room;
                        local = e;
                    }
                }

                if (local >= 0)
                {
                    break;
                }
            }

            Assert.IsNotNull(a);
            RoomId aId = RoomMap.ToId(a);
            ResolvedEdge wall = Layout.Edges(aId)[local];
            Room b = map.Get(wall.Across.Value);
            map.RoomDoors[aId, local] = EdgeDoorKind.Swing;
            Layout.Refresh();
            RoomEdgeApplier.Apply(map, new[] { (aId, local) });
            RoomEdgeApplier.CloseWalls(map);
            Door door = a.Edges[local].Door;
            Assert.IsNotNull(door);
            Assert.AreEqual(DoorKind.StandardSwing, door.Kind);
            Assert.IsTrue(map.Doors.Contains(door));
            Assert.IsTrue(door.CanOniPass());
            Assert.IsTrue(door.Bodies.Contains(player.Controller), "the player is a body this door answers to");
            Assert.IsFalse(a.Edges[local].PlugOn);
            Assert.IsFalse(b.Edges[wall.AcrossLocalEdge].PlugOn);
            yield return Seconds(0.3f);
            yield return WalkThrough(door, door.Normal * 2.5f, door.Normal, 4f);
            Assert.AreEqual(b, map.Nearest(player.Controller.PhysicalPosition), "the new door lets the player through");
        }

        [UnityTest]
        public IEnumerator TheOldTurnstileStillGoesOneWay()
        {
            GrayboxBootstrap.PropsEnabled = true;
            bool done = false;
            for (ulong seed = 1; seed <= 12 && !done; seed++)
            {
                yield return LoadFloor(seed);
                var found = FindTurn((id, before, after) =>
                    before.State == EdgeState.Open && before.HostsDoor && map.RoomDoors[id, before.LocalEdge] == EdgeDoorKind.Turnstile
                    && after.State == EdgeState.Open && after.HostsDoor && map.RoomDoors[after.Across.Value, after.AcrossLocalEdge] == EdgeDoorKind.None
                    && !after.Across.Value.Equals(id), sameLocalEdge: true);
                if (!found.HasValue)
                {
                    continue;
                }

                done = true;
                Room a = found.Value.Room;
                RoomId aId = RoomMap.ToId(a);
                Turn(a, found.Value.Steps);
                ResolvedEdge edge = Layout.Edges(aId)[map.Arrangement.LocalEdge(aId, found.Value.WorldEdge)];
                Room b = map.Get(edge.Across.Value);
                Door gate = a.Edges[edge.LocalEdge].Door;
                Assert.AreEqual(DoorKind.TurnstileGate, gate.Kind);
                Assert.IsTrue(map.Doors.Contains(gate));
                Assert.AreEqual(new Vector2Int(aId.Q, aId.R), new Vector2Int(gate.RoomA.Q, gate.RoomA.R), "the turnstile's entry is still its own room");
                yield return Seconds(0.3f);

                Vector3 start = gate.Midpoint - gate.Normal * 1.6f;
                Teleport(player.Controller, new Vector3(start.x, 0.1f, start.z));
                player.transform.rotation = Quaternion.LookRotation(gate.Normal);
                Physics.SyncTransforms();
                yield return null;
                scripted.Current = new PlayerInputFrame { MoveY = 1f };
                float until = Time.time + 5f;
                while (Time.time < until && Vector3.Dot(player.transform.position - gate.Midpoint, gate.Normal) < 1f)
                {
                    yield return null;
                }

                scripted.Current = default;
                Assert.GreaterOrEqual(Vector3.Dot(player.transform.position - gate.Midpoint, gate.Normal), 1f, "in through the entry side");

                Vector3 back = gate.Midpoint + gate.Normal * 1.6f;
                Teleport(player.Controller, new Vector3(back.x, 0.1f, back.z));
                player.transform.rotation = Quaternion.LookRotation(-gate.Normal);
                Physics.SyncTransforms();
                yield return null;
                scripted.Current = new PlayerInputFrame { MoveY = 1f };
                yield return Seconds(2f);
                scripted.Current = default;
                Assert.GreaterOrEqual(Vector3.Dot(player.transform.position - gate.Midpoint, gate.Normal), 0f, "and not back out through the exit side");
                Assert.IsNotNull(b);
            }

            Assert.IsTrue(done, "one of the floors should have a turnstile that can be turned onto a doorless wall");
        }
    }
}
