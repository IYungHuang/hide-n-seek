using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Every wall, door post, beam and door belongs to a room (so a floor that reconfigures can move rooms with all they carry).
    /// Where two rooms meet and there is no door each owns a half-thickness wall on its own side.
    /// </summary>
    public class RoomOwnershipPlayTests : GrabArenaTests
    {
        private static readonly string[] OwnedNames = { "Wall", "MapWall", "DoorPost", "DoorBeam" };

        [UnityTest]
        public IEnumerator EveryWallAndDoorBelongsToARoom()
        {
            yield return Load(1);
            Transform maze = GameObject.Find("Maze").transform;
            int counted = 0;
            foreach (Transform t in Object.FindObjectsOfType<Transform>())
            {
                bool owned = System.Array.IndexOf(OwnedNames, t.name) >= 0 || t.GetComponent<Door>() != null;
                if (!owned)
                {
                    continue;
                }

                counted++;
                Assert.AreNotSame(maze, t.parent, t.name + " hangs straight under Maze");
                Assert.IsNotNull(t.parent != null ? t.parent.GetComponent<Room>() : null, t.name + " is not directly under a room");
            }

            Assert.Greater(counted, 100, "walls were counted");
        }

        [UnityTest]
        public IEnumerator AnInteriorWallIsTwoHalvesThatMeet()
        {
            yield return Load(1);
            int checkedEdges = 0;
            foreach (var pair in DoorlessNeighbours(GrayboxGame.Instance))
            {
                Room a = pair.Item1, b = pair.Item2;
                Vector3 mid = (a.Center + b.Center) * 0.5f;
                Vector3 n = (b.Center - a.Center).normalized;
                BoxCollider wallA = WallAt(a, mid);
                BoxCollider wallB = WallAt(b, mid);
                Assert.IsNotNull(wallA, $"room {a.Coord} has no wall on the edge to {b.Coord}");
                Assert.IsNotNull(wallB, $"room {b.Coord} has no wall on the edge to {a.Coord}");
                float cA = Vector3.Dot(wallA.bounds.center - mid, n);
                float cB = Vector3.Dot(wallB.bounds.center - mid, n);
                float half = WallHalf(wallA);
                Assert.AreEqual(0.25f, half * 2f, 1e-3f, "each half is half of a 0.5 m wall");
                Assert.AreEqual(0f, cA + half, 1e-3f, "the inner face of A's half is on the edge line");
                Assert.AreEqual(0f, cB - WallHalf(wallB), 1e-3f, "the inner face of B's half is on the edge line");
                Assert.AreEqual(0.5f, (cB + WallHalf(wallB)) - (cA - half), 1e-3f, "the outer faces are 0.5 m apart");
                checkedEdges++;
            }

            Assert.Greater(checkedEdges, 5);
        }

        [UnityTest]
        public IEnumerator NothingCrossesAWallThatUsedTo()
        {
            yield return Load(1);
            Physics.SyncTransforms();
            int mask = 1 << GrayboxLayers.TallWall;
            int checkedEdges = 0;
            foreach (var pair in DoorlessNeighbours(GrayboxGame.Instance))
            {
                Vector3 mid = (pair.Item1.Center + pair.Item2.Center) * 0.5f;
                Vector3 n = (pair.Item2.Center - pair.Item1.Center).normalized;
                Vector3 from = mid - n * 3f + Vector3.up;
                Assert.IsTrue(Physics.Raycast(from, n, out RaycastHit hit, 6f, mask, QueryTriggerInteraction.Ignore),
                    $"a ray across {pair.Item1.Coord}-{pair.Item2.Coord} meets nothing");
                Assert.AreEqual("Wall", hit.collider.name);
                checkedEdges++;
            }

            Assert.Greater(checkedEdges, 5);
        }

        /// <summary>Pairs of touching rooms (one room width apart) that no door joins.</summary>
        private static IEnumerable<(Room, Room)> DoorlessNeighbours(GrayboxGame game)
        {
            List<Room> rooms = new List<Room>(Object.FindObjectsOfType<Room>());
            for (int i = 0; i < rooms.Count; i++)
            {
                for (int j = i + 1; j < rooms.Count; j++)
                {
                    Vector3 d = rooms[j].Center - rooms[i].Center;
                    d.y = 0f;
                    if (Mathf.Abs(d.magnitude - 7.5f * Mathf.Sqrt(3f)) > 0.1f)
                    {
                        continue;
                    }

                    bool door = game.Map.Doors.Exists(x =>
                        (x.RoomA == new RoomId(rooms[i].Coord.x, rooms[i].Coord.y) && x.RoomB == new RoomId(rooms[j].Coord.x, rooms[j].Coord.y))
                        || (x.RoomB == new RoomId(rooms[i].Coord.x, rooms[i].Coord.y) && x.RoomA == new RoomId(rooms[j].Coord.x, rooms[j].Coord.y)));
                    if (!door)
                    {
                        yield return (rooms[i], rooms[j]);
                    }
                }
            }
        }

        /// <summary>The room's wall box centred on the edge midpoint (a doorless edge has one whole run).</summary>
        private static BoxCollider WallAt(Room room, Vector3 edgeMidpoint)
        {
            foreach (BoxCollider box in room.GetComponentsInChildren<BoxCollider>())
            {
                if (box.name != "Wall")
                {
                    continue;
                }

                Vector3 d = box.bounds.center - edgeMidpoint;
                d.y = 0f;
                if (d.magnitude < 0.3f)
                {
                    return box;
                }
            }

            return null;
        }

        private static float WallHalf(BoxCollider box)
        {
            return box.transform.lossyScale.z * box.size.z * 0.5f;
        }
    }
}
