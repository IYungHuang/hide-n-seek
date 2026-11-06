using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Every room owns six edges, each a wall in three pieces with a plug and, where the room has one, its own door (moving rooms, D-080).</summary>
    public class RoomEdgePlayTests : GrabArenaTests
    {
        [TearDown]
        public void EdgeTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.ArchetypesEnabled = false;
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

        private static ArrangedLayout LayoutOf(RoomMap map) => (ArrangedLayout)map.Layout;

        [UnityTest]
        public IEnumerator EveryRoomHasSixEdgesEachWithAWallOrAnOpening([Values(1, 3)] int floor)
        {
            yield return LoadFloor(floor, 21UL);
            RoomMap map = GrayboxGame.Instance.Map;
            ArrangedLayout layout = LayoutOf(map);
            int walls = 0;
            int openings = 0;
            foreach (Room room in Object.FindObjectsOfType<Room>())
            {
                RoomId id = RoomMap.ToId(room);
                Assert.AreEqual(6, room.Edges.Length);
                for (int e = 0; e < 6; e++)
                {
                    RoomEdge edge = room.Edges[e];
                    Assert.IsNotNull(edge, room.Coord + " edge " + e);
                    if (edge.IsExit)
                    {
                        continue;
                    }

                    ResolvedEdge resolved = layout.Edges(id)[e];
                    Assert.IsNotNull(edge.WallLeft, room.Coord + " edge " + e);
                    Assert.IsNotNull(edge.WallRight);
                    Assert.IsNotNull(edge.Plug);
                    if (floor == 3)
                    {
                        // A floor that moves rooms: the plug is two panels, shut or open, already there on the first frame.
                        Assert.IsNotNull(edge.Panels, room.Coord + " edge " + e);
                        Assert.AreEqual(resolved.State == EdgeState.Wall, edge.PlugOn, room.Coord + " edge " + e + " " + resolved.State);
                        Assert.AreEqual(resolved.State == EdgeState.Wall, edge.PlugFullyShut);
                        Assert.IsFalse(edge.Panels.IsMoving);
                    }
                    else
                    {
                        Assert.IsNull(edge.Panels, "a floor that stays still keeps one block of wall");
                        Assert.AreEqual(resolved.State == EdgeState.Wall, edge.Plug.activeSelf, room.Coord + " edge " + e + " " + resolved.State);
                        Assert.AreEqual(resolved.State == EdgeState.Wall, edge.PlugMap.activeSelf);
                    }

                    walls += resolved.State == EdgeState.Wall ? 1 : 0;
                    openings += resolved.State == EdgeState.Open ? 1 : 0;
                    if (resolved.State == EdgeState.Wall)
                    {
                        Assert.IsNull(edge.Door, "a wall has no door on either side");
                    }
                }
            }

            Assert.Greater(walls, 5);
            Assert.Greater(openings, 5);
        }

        [UnityTest]
        public IEnumerator FloorOneIsTheSameMapAsBefore()
        {
            const ulong seed = 31UL;
            yield return LoadFloor(1, seed);
            RoomMap map = GrayboxGame.Instance.Map;
            FloorState floor = new FloorState(1, seed);
            MazeTopology maze = new ProceduralHoneycombGenerator().Generate(new MazeGenParams
            {
                GridWidth = floor.GridWidth, GridHeight = floor.GridHeight, Seed = floor.FloorSeed, CarveRatio = floor.CarveRatio, LoopRatio = floor.LoopRatio
            });

            int open = maze.Edges.Count(e => e.Value == MazeEdgeKind.OpenDoor);
            Door[] ways = map.Doors.Where(d => !d.FacesNothing).ToArray();
            Assert.AreEqual(open, ways.Length);
            foreach (Door door in ways)
            {
                Assert.IsTrue(maze.HasDoor(door.RoomA, door.RoomB), door.RoomA + "-" + door.RoomB);
                Vector3 mid = (map.Get(door.RoomA).Center + map.Get(door.RoomB).Center) * 0.5f;
                Assert.Less(Vector3.Distance(door.Midpoint, mid), 0.01f);
            }

            Assert.AreEqual(maze.Rooms.Count, map.RoomCount);
            for (int i = 0; i < 100; i++)
            {
                RoomId pick = maze.Rooms[i % maze.Rooms.Count];
                float angle = i * 0.7f;
                Vector3 p = map.Get(pick).Center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (i % 5);
                Assert.AreEqual(new Vector2Int(pick.Q, pick.R), map.Nearest(p).Coord, "point " + i);
            }
        }

        [UnityTest]
        public IEnumerator AClosedEdgeHasNoGapALaterOpenedOneHasTheFullOpening()
        {
            yield return LoadFloor(3, 41UL);
            RoomMap map = GrayboxGame.Instance.Map;
            ArrangedLayout layout = LayoutOf(map);
            Room room = null;
            int local = -1;
            foreach (Room each in Object.FindObjectsOfType<Room>().OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                for (int e = 0; e < 6 && local < 0; e++)
                {
                    if (!each.Edges[e].IsExit && layout.Edges(RoomMap.ToId(each))[e].State == EdgeState.Wall)
                    {
                        room = each;
                        local = e;
                    }
                }

                if (local >= 0)
                {
                    break;
                }
            }

            Assert.IsNotNull(room);
            Physics.SyncTransforms();
            NavBlocks.EdgeAxis(room, local, out Vector3 mid, out Vector3 axis);
            Vector3 along = Vector3.Cross(Vector3.up, axis);
            int mask = 1 << GrayboxLayers.TallWall;
            Vector3 up = Vector3.up;
            foreach (float offset in new[] { -3f, -2.1f, 0f, 2.1f, 3f })
            {
                Vector3 from = mid + along * offset - axis * 3f + up;
                Vector3 to = mid + along * offset - axis * 0.05f + up;
                Assert.IsTrue(Physics.Linecast(from, to, out RaycastHit hit, mask, QueryTriggerInteraction.Ignore), "closed: ray at " + offset + " meets nothing");
                Assert.AreEqual("Wall", hit.collider.name);
            }

            RoomEdge edge = room.Edges[local];
            edge.Panels.Snap(true);
            Physics.SyncTransforms();
            foreach (float offset in new[] { -3f, -2.1f, 2.1f, 3f })
            {
                Assert.IsTrue(Physics.Linecast(mid + along * offset - axis * 3f + up, mid + along * offset - axis * 0.05f + up, mask, QueryTriggerInteraction.Ignore),
                    "open: the pieces beside the opening still stop a ray at " + offset);
            }

            foreach (float offset in new[] { -1.0f, -0.5f, 0f, 0.5f, 1.0f })
            {
                Assert.IsFalse(Physics.Linecast(mid + along * offset - axis * 3f + up, mid + along * offset - axis * 0.05f + up, mask, QueryTriggerInteraction.Ignore),
                    "open: the full opening is clear at " + offset);
            }
        }

        [UnityTest]
        public IEnumerator ADoorFacingOutOpensAndWhoGoesThroughFalls()
        {
            yield return LoadFloor(3, 41UL);
            GrayboxGame game = GrayboxGame.Instance;
            RoomMap map = game.Map;
            ArrangedLayout layout = LayoutOf(map);
            Door outerDoor = null;
            Room owner = null;
            foreach (Room each in Object.FindObjectsOfType<Room>().OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                for (int e = 0; e < 6 && outerDoor == null; e++)
                {
                    if (!each.Edges[e].IsExit && layout.Edges(RoomMap.ToId(each))[e].State == EdgeState.FacesNothing && each.Edges[e].Door != null)
                    {
                        outerDoor = each.Edges[e].Door;
                        owner = each;
                    }
                }
            }

            Assert.IsNotNull(outerDoor, "the floor should have a door facing out");
            Assert.IsTrue(map.Doors.Contains(outerDoor), "a door like any other");
            Assert.IsFalse(outerDoor.CanOniPass(), "no way for an oni");

            PlayerRig rig = game.Players[0];
            ScriptedPlayerInput scripted = new ScriptedPlayerInput();
            rig.Controller.InputSource = scripted;
            Vector3 start = outerDoor.Midpoint - outerDoor.Normal * 2.5f;
            rig.Controller.MoveTo(new Vector3(start.x, 0.1f, start.z));
            rig.transform.rotation = Quaternion.LookRotation(outerDoor.Normal);
            Physics.SyncTransforms();
            scripted.Current = new PlayerInputFrame { MoveY = 1f, Sprint = true };
            float start2 = Time.time;
            while (rig.Controller.Rigid.position.y > -1f && Time.time - start2 < 6f)
            {
                yield return null;
            }

            Assert.Less(rig.Controller.Rigid.position.y, -1f, "through the door is the abyss");
            Assert.IsNotNull(owner);
        }

        [UnityTest]
        public IEnumerator ARimDoorOnFloorOneDropsYouAndTheFloorStartsOverOnANewMap()
        {
            GrayboxBootstrap.PropsEnabled = true;
            yield return LoadFloor(1, 41UL);
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxGame game = GrayboxGame.Instance;
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.gameObject.SetActive(false);
            }

            Door outer = game.Map.Doors.FirstOrDefault(d => d.FacesNothing);
            Assert.IsNotNull(outer, "floor one has doors on its rim too");
            Assert.IsFalse(outer.CanOniPass());
            int falls = game.Run.Rerolls;

            PlayerRig rig = game.Players[0];
            ScriptedPlayerInput scripted = new ScriptedPlayerInput();
            rig.Controller.InputSource = scripted;
            Vector3 start = outer.Midpoint - outer.Normal * 2.5f;
            rig.Controller.MoveTo(new Vector3(start.x, 0.1f, start.z));
            rig.transform.rotation = Quaternion.LookRotation(outer.Normal);
            Physics.SyncTransforms();
            scripted.Current = new PlayerInputFrame { MoveY = 1f, Sprint = true };
            float begin = Time.time;
            while (game.Run.Rerolls == falls && Time.time - begin < 12f)
            {
                yield return null;
            }

            Assert.AreEqual(falls + 1, game.Run.Rerolls, "the fall starts the floor over");
            Assert.AreEqual(1, game.Run.CurrentFloor);
        }

        public static ulong[] Seeds => MapDoorwayPlayTests.Seeds;

        [UnityTest]
        public IEnumerator EverySideCanBecomeADoorForEveryOni([ValueSource(nameof(Seeds))] ulong seed)
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            GrayboxBootstrap.PropsEnabled = true;
            yield return LoadFloor(3, seed);
            RoomMap map = GrayboxGame.Instance.Map;
            BodySpec widest = DoorwayClearance.WidestOni();
            List<string> bad = new List<string>();
            foreach (Room room in Object.FindObjectsOfType<Room>())
            {
                RoomNavGrid grid = NavBlocks.Grid(map, room, widest, 1f, null, null, true);
                for (int e = 0; e < 6; e++)
                {
                    if (!room.Edges[e].IsExit && !NavBlocks.EdgeFits(grid, room, e, widest, true))
                    {
                        bad.Add(room.Coord + "/" + e);
                    }
                }
            }

            Assert.IsEmpty(bad, "edges the widest oni could not line up at: " + string.Join(", ", bad));
        }
    }
}
