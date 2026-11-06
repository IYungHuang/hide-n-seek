using System.Collections;
using System.Reflection;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// The line-up point in front of a door is somewhere the oni can stand. In the spawn room the cooling tower, inflated by the
    /// Breaker's clearance, took the plain point (a leaf length plus the body's half width in front of the door); the route planner
    /// then had no way there and left the Breaker standing still in front of the door (the user's recording, 2026-11-02).
    /// </summary>
    public class OniDoorLineUpPlayTests : GrabArenaTests
    {
        [TearDown]
        public void LineUpTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxBootstrap.PropsEnabled = false;
        }

        [UnityTest]
        public IEnumerator EveryDoorOfTheSpawnRoomHasAFreeLineUpPointForEveryOni()
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            GrayboxBootstrap.PropsEnabled = true;
            yield return Load(1);
            game = GrayboxGame.Instance;
            RoomMap map = game.Map;
            Room spawn = map.Nearest(game.SpawnPosition);
            MethodInfo gridFor = typeof(OniController).GetMethod("GridFor", BindingFlags.NonPublic | BindingFlags.Instance);
            int checkedDoors = 0;
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.HoldOff(600f);
                oni.MoveTo(spawn.Center + Vector3.up * (oni.CurrentHeight * 0.5f + 0.02f) + Vector3.right * 3f);
                Physics.SyncTransforms();
                yield return Seconds(0.2f);
                Assert.AreEqual(spawn, oni.CurrentRoom, "setup: the oni is in the spawn room");
                var grid = (RoomNavGrid)gridFor.Invoke(oni, new object[] { spawn });
                Assert.IsNotNull(grid, "setup: the spawn room has props (the cooling tower), so a grid");
                foreach (Door door in map.Doors)
                {
                    Room other = RoomMap.ToId(spawn).Equals(door.RoomA) ? map.Get(door.RoomB) : RoomMap.ToId(spawn).Equals(door.RoomB) ? map.Get(door.RoomA) : null;
                    if (other == null || door.Kind != DoorKind.StandardSwing || door.FacesNothing)
                    {
                        continue;
                    }

                    Assert.IsTrue(oni.LineUpPoint(other, out Vector3 point), oni.Archetype + ": a line-up point toward " + door.RoomB);
                    Assert.IsFalse(grid.IsBlocked(point.x, point.z, true), oni.Archetype + ": where it lines up it can stand (" + point + ")");
                    checkedDoors++;
                }

                oni.gameObject.SetActive(false);
            }

            Assert.Greater(checkedDoors, 0, "setup: the spawn room has swing doors");
        }
    }
}
