using System.Collections;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>On a floor that reconfigures each room is a kinematic platform that carries everything it owns.</summary>
    public class RoomPlatformPlayTests : GrabArenaTests
    {
        [TearDown]
        public void PlatformTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
        }

        private static IEnumerator LoadFloor(int floor)
        {
            GrayboxBootstrap.StartFloor = floor;
            yield return Load(1);
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                each.gameObject.SetActive(false);
            }
        }

        /// <summary>A room that is not the spawn room and owns a door.</summary>
        private static Room RoomWithADoor(out Door door)
        {
            GrayboxGame game = GrayboxGame.Instance;
            foreach (Door each in game.Map.Doors)
            {
                if (each.Kind != DoorKind.StandardSwing)
                {
                    continue;
                }

                Room owner = each.GetComponentInParent<Room>();
                if (owner != null && Vector3.Distance(owner.Center, game.SpawnPosition) > 20f)
                {
                    door = each;
                    return owner;
                }
            }

            door = null;
            return null;
        }

        [UnityTest]
        public IEnumerator FloorsWithoutReconfigurationHaveNoPlatforms()
        {
            yield return LoadFloor(1);
            Room[] rooms = Object.FindObjectsOfType<Room>();
            Assert.Greater(rooms.Length, 4);
            Assert.IsTrue(rooms.All(r => r.Platform == null));
            Assert.IsTrue(rooms.All(r => r.GetComponent<Rigidbody>() == null));
        }

        [UnityTest]
        public IEnumerator ARoomMovesWithAllItOwns()
        {
            yield return LoadFloor(3);
            Room room = RoomWithADoor(out Door door);
            Assert.IsNotNull(room);
            Assert.IsNotNull(room.Platform);
            BoxCollider wall = room.GetComponentsInChildren<BoxCollider>().First(b => b.name == "Wall");
            Vector3 center0 = room.Center, wall0 = wall.bounds.center, mid0 = door.Midpoint;

            float seconds = 1f, start = Time.time;
            while (Time.time - start < seconds)
            {
                float u = (Time.time - start) / seconds;
                room.Platform.MoveTo(new Vector3(5f * u * u * (3f - 2f * u), 0f, 0f));
                yield return null;
            }

            room.Platform.MoveTo(new Vector3(5f, 0f, 0f));
            yield return Seconds(0.3f);
            Physics.SyncTransforms();
            Assert.AreEqual(5f, (room.Center - center0).x, 0.01f, "Room.Center");
            Assert.AreEqual(5f, (wall.bounds.center - wall0).x, 0.01f, "a wall");
            Assert.AreEqual(5f, (door.Midpoint - mid0).x, 0.01f, "the door");
        }

        [UnityTest]
        public IEnumerator ADoorStillSwingsOnItsMovingHinges()
        {
            yield return LoadFloor(3);
            Room room = RoomWithADoor(out Door door);
            Assert.IsNotNull(room);
            Rigidbody leaf = door.LeafCollider(0).attachedRigidbody;
            float torqueSign = 1f;
            float maxAngle = 0f, maxHingeError = 0f;
            float start = Time.time;
            float total = 2.5f;
            Vector3 hinge0 = door.Hinge(0);
            while (Time.time - start < total)
            {
                float t = Time.time - start;
                // 2 m/s along the wall after a gentle start.
                float distance = t < 0.8f ? 2f * t * t / (2f * 0.8f) : 0.8f + 2f * (t - 0.8f);
                room.Platform.MoveTo(new Vector3(distance, 0f, 0f));
                if (t > 0.3f)
                {
                    // A push on the leaf: a steady torque well past the closer's spring.
                    leaf.AddTorque(Vector3.up * torqueSign * 120f);
                }

                Vector3 hingeNow = door.Hinge(0);
                maxAngle = Mathf.Max(maxAngle, Mathf.Abs(door.Angle));
                // The hinge is where the door says it is: the leaf's own pivot (its hinge line) moved with the room.
                maxHingeError = Mathf.Max(maxHingeError, Vector3.Distance(new Vector3(leaf.position.x, 0f, leaf.position.z), new Vector3(hingeNow.x, 0f, hingeNow.z)));
                yield return new WaitForFixedUpdate();
            }

            Assert.Greater(Vector3.Distance(door.Hinge(0), hinge0), 1.5f, "the hinge moved with the room");
            Assert.Greater(maxAngle, 20f, "the leaf opened while the room moved");
            Assert.Less(maxHingeError, 0.02f, "the leaf stays on its hinge");
        }

        [UnityTest]
        public IEnumerator SnapHomePutsItBackExactly()
        {
            yield return LoadFloor(3);
            Room room = RoomWithADoor(out Door door);
            BoxCollider wall = room.GetComponentsInChildren<BoxCollider>().First(b => b.name == "Wall");
            Vector3 wall0 = wall.bounds.center, hinge0 = door.Hinge(0);
            room.Platform.MoveTo(new Vector3(3f, 0f, -2f));
            yield return Seconds(0.4f);
            Assert.Greater(Vector3.Distance(room.Center, room.Platform.Home), 3f);
            room.Platform.SnapHome();
            Physics.SyncTransforms();
            yield return Seconds(0.2f);
            Assert.Less(Vector3.Distance(room.Center, room.Platform.Home), 1e-4f);
            Assert.Less(Vector3.Distance(room.transform.position, room.Platform.Home), 1e-4f);
            Assert.Less(Vector3.Distance(wall.bounds.center, wall0), 1e-3f);
            Assert.Less(Vector3.Distance(door.Hinge(0), hinge0), 1e-3f);
        }
    }
}
