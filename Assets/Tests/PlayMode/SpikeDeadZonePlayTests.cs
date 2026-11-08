using System.Collections;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>The strip in front of a cracked wall where the spikes do not rise (D-082).</summary>
    public class SpikeDeadZonePlayTests : GrabArenaTests
    {
        private RoomMap map;
        private PlayerRig player;

        [TearDown]
        public void ZoneTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
        }

        private IEnumerator LoadFloor(int floor, ulong seed)
        {
            GrayboxBootstrap.StartFloor = floor;
            GrayboxBootstrap.SeedOverride = seed;
            yield return Load(1);
            game = GrayboxGame.Instance;
            map = game.Map;
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                each.gameObject.SetActive(false);
            }

            player = game.Players[0];
            player.Controller.InputSource = new ScriptedPlayerInput();
        }

        private ArrangedLayout Layout => (ArrangedLayout)map.Layout;

        private (Room Room, int Edge) FindWall()
        {
            foreach (Room room in Object.FindObjectsOfType<Room>().OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                RoomId id = RoomMap.ToId(room);
                for (int e = 0; e < 6; e++)
                {
                    ResolvedEdge edge = Layout.Edges(id)[e];
                    if (edge.State == EdgeState.Wall && edge.Across.HasValue && room.Edges[e] != null && room.Edges[e].Panels != null)
                    {
                        return (room, e);
                    }
                }
            }

            Assert.Fail("no wall to crack");
            return default;
        }

        private CrackedWall Crack(Room room, int edge)
        {
            map.RoomDoors.SetCracked(RoomMap.ToId(room), edge, true);
            game.Reconfig.SyncCracks();
            CrackedWall crack = map.Cracks.Single(c => c.Room == room && c.LocalEdge == edge);
            crack.Dock();
            return crack;
        }

        /// <summary>Stands the player <paramref name="metres"/> out from the wall, inside its room.</summary>
        private IEnumerator StandBy(CrackedWall crack, float metres)
        {
            Vector3 at = crack.Midpoint - crack.Normal * metres;
            Teleport(player.Controller, new Vector3(at.x, 0.1f, at.z));
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
        }

        [UnityTest]
        public IEnumerator NoSpikeDamageInTheZoneButTheClockRuns()
        {
            yield return LoadFloor(3, 41UL);
            (Room room, int edge) = FindWall();
            CrackedWall crack = Crack(room, edge);
            yield return StandBy(crack, 1.0f);
            Assert.AreSame(room, player.Pressure.CurrentRoom);
            Assert.IsTrue(room.IsDeadZone(player.Controller.PhysicalPosition));
            player.Pressure.SetSafeSeconds(0.3f);
            player.Health.ResetHealth();
            int full = player.Health.CurrentHealth;
            yield return Seconds(0.6f);
            Assert.IsTrue(player.Pressure.IsOverstay, "the clock ran and the spikes are up (the overstay noise is made)");
            Assert.IsFalse(player.Pressure.IsStandingOnSpikeFloor);
            yield return Seconds(player.Pressure.DamageInterval * 2f + 0.3f);
            Assert.AreEqual(full, player.Health.CurrentHealth, "no spike tick in the zone");

            // Four metres out the same cycle hurts.
            yield return StandBy(crack, 4.5f);
            Assert.IsFalse(room.IsDeadZone(player.Controller.PhysicalPosition));
            yield return Seconds(player.Pressure.DamageInterval + 0.6f);
            Assert.Less(player.Health.CurrentHealth, full, "outside the zone the spikes still hurt");
        }

        [UnityTest]
        public IEnumerator SpikesInTheZoneStayDown()
        {
            yield return LoadFloor(3, 42UL);
            // The floors that move keep their spike tiles 2.2 m from every edge's middle, so a strip in front of a wall holds none; a strip across the middle does.
            (Room room, int edge) = FindWall();
            room.AddDeadZone(new SpikeDeadZone(0f, 0f, 1f, 0f, 6f, 3f));
            room.Hazard.SetActiveState(true);
            yield return Seconds(1.5f);
            Transform[] spikes = room.Hazard.GetComponentsInChildren<Transform>().Where(t => t.name == "Spike").ToArray();
            Assert.Greater(spikes.Length, 0);
            int inside = 0, outsideUp = 0;
            foreach (Transform spike in spikes)
            {
                if (room.IsDeadZone(spike.position))
                {
                    inside++;
                    Assert.AreEqual(room.Hazard.HiddenY, spike.localPosition.y, 1e-3f, "a spike in the zone stays down");
                }
                else if (Mathf.Abs(spike.localPosition.y - room.Hazard.ActiveY) < 1e-3f)
                {
                    outsideUp++;
                }
            }

            Assert.Greater(inside, 0, "some spike tile lies in the zone");
            Assert.Greater(outsideUp, 0, "the rest are up");
        }

        [UnityTest]
        public IEnumerator TheZoneStaysAfterTheWallBreaks()
        {
            yield return LoadFloor(3, 43UL);
            (Room room, int edge) = FindWall();
            RoomId id = RoomMap.ToId(room);
            ResolvedEdge across = Layout.Edges(id)[edge];
            Room other = map.Get(across.Across.Value);
            CrackedWall crack = Crack(room, edge);
            Vector3 mine = crack.Midpoint - crack.Normal * 1f;
            Vector3 theirs = crack.Midpoint + crack.Normal * 1f;
            Assert.IsTrue(room.IsDeadZone(mine));
            Assert.IsTrue(other.IsDeadZone(theirs), "the room across has its own strip");
            crack.Break();
            Assert.IsTrue(room.IsDeadZone(mine));
            Assert.IsTrue(other.IsDeadZone(theirs));
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheZoneTurnsWithItsRoom()
        {
            yield return LoadFloor(3, 44UL);
            (Room room, int edge) = FindWall();
            CrackedWall crack = Crack(room, edge);
            Vector3 spot = crack.Midpoint - crack.Normal * 1f;
            Vector3 local = room.transform.InverseTransformPoint(spot);
            Assert.IsTrue(room.IsDeadZone(spot));
            RoomId id = RoomMap.ToId(room);
            map.Arrangement.Place(id, room.Cell, room.Turn + 1);
            ReconfigDirector.Settle(room, room.Cell, room.Turn + 1);
            Layout.Refresh();
            yield return Seconds(0.3f);
            Physics.SyncTransforms();
            Vector3 turned = room.transform.TransformPoint(local);
            Assert.Greater(Vector3.Distance(turned, spot), 1f, "the spot moved with the room");
            Assert.IsTrue(room.IsDeadZone(turned), "the zone went with it");
            Assert.IsFalse(room.IsDeadZone(spot), "and left its old place");
        }

        [UnityTest]
        public IEnumerator ARoundResetClearsTheZones()
        {
            yield return LoadFloor(3, 45UL);
            (Room room, int edge) = FindWall();
            Crack(room, edge);
            Assert.Greater(room.DeadZones.Count, 0);
            game.ResetRound();
            yield return null;
            foreach (Room each in Object.FindObjectsOfType<Room>())
            {
                Assert.AreEqual(0, each.DeadZones.Count);
            }
        }
    }
}
