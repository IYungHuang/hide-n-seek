using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Bodies and props on a room that moves: the soles' grip (legs against the floor's velocity) carries them, so what they feel is
    /// the engine's inertia, and a floor that speeds up or slows down too hard throws a standing player off balance.
    /// </summary>
    public class RidingPlatformPlayTests : PropArenaTests
    {
        private RoomPlatform platform;
        private Vector3 along = Vector3.right;

        [TearDown]
        public void RidingTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
        }

        private IEnumerator OnFloor(int floor, bool keepOni = false)
        {
            GrayboxBootstrap.StartFloor = floor;
            yield return PropArena(1, keepOni);
            Room spawn = null;
            foreach (Room room in Object.FindObjectsOfType<Room>())
            {
                if (spawn == null || Vector3.Distance(room.Center, game.SpawnPosition) < Vector3.Distance(spawn.Center, game.SpawnPosition))
                {
                    spawn = room;
                }
            }

            platform = spawn.Platform;
            // The room moves away from its neighbours (alone into one it would interpenetrate it).
            along = RoomPlatformPlayTests.FreeDirection(spawn) ?? Vector3.right;
        }

        private Vector3 RoomOffset => platform != null ? platform.Offset : Vector3.zero;

        /// <summary>Moves the platform along <see cref="along"/>, one physics step at a time: speeds up at <paramref name="accel"/> to <paramref name="speed"/>.</summary>
        private IEnumerator Accelerate(float speed, float accel, System.Action each = null)
        {
            float v = Vector3.Dot(platform.Velocity, along);
            float sign = speed >= v ? 1f : -1f;
            float dt = Time.fixedDeltaTime;
            Vector3 offset = platform.Offset;
            while ((speed - v) * sign > 1e-4f)
            {
                v += sign * Mathf.Min(accel * dt, Mathf.Abs(speed - v));
                offset += along * v * dt;
                platform.MoveTo(offset);
                each?.Invoke();
                yield return new WaitForFixedUpdate();
            }
        }

        private IEnumerator Cruise(float seconds, float speed)
        {
            float dt = Time.fixedDeltaTime;
            Vector3 offset = platform.Offset;
            for (float t = 0f; t < seconds; t += dt)
            {
                offset += along * speed * dt;
                platform.MoveTo(offset);
                yield return new WaitForFixedUpdate();
            }
        }

        private IEnumerator StandOnTheFloor()
        {
            Teleport(rig.Controller, new Vector3(game.SpawnPosition.x, 0.05f, game.SpawnPosition.z));
            Physics.SyncTransforms();
            yield return Seconds(0.5f);
        }

        /// <summary>Where a body is against its room, along the way the room moves.</summary>
        private float InTheRoom(Vector3 world) => Vector3.Dot(world - platform.Offset, along);

        [UnityTest]
        public IEnumerator ABodyStandingOnAMovingRoomRidesIt()
        {
            yield return OnFloor(3);
            yield return StandOnTheFloor();
            float before = InTheRoom(rig.Controller.PhysicalPosition);
            yield return Accelerate(2f, 1f);
            yield return Cruise(1f, 2f);
            Assert.Greater(Vector3.Dot(platform.Offset, along), 3f, "the room moved");
            Assert.AreEqual(before, InTheRoom(rig.Controller.PhysicalPosition), 0.2f, "the player kept its place in the room");
        }

        [UnityTest]
        public IEnumerator WalkingOnAMovingRoomIsWalkingInTheRoom()
        {
            yield return OnFloor(3);
            yield return StandOnTheFloor();
            float still = 0f;
            for (int run = 0; run < 2; run++)
            {
                // The same run from the same place, first on the still floor, then with the room at 2 m/s.
                input.Current.MoveY = 0f;
                Teleport(rig.Controller, new Vector3(game.SpawnPosition.x, 0.05f, game.SpawnPosition.z) - along * 4.5f + platform.Offset);
                Physics.SyncTransforms();
                rig.transform.rotation = Quaternion.LookRotation(along);
                if (run == 1)
                {
                    yield return Accelerate(2f, 1f);
                }

                yield return Seconds(0.8f);
                input.Current.MoveY = 1f;
                yield return run == 0 ? Seconds(0.5f) : Cruise(0.5f, 2f);
                float from = InTheRoom(rig.Controller.PhysicalPosition);
                yield return run == 0 ? Seconds(0.6f) : Cruise(0.6f, 2f);
                float speed = (InTheRoom(rig.Controller.PhysicalPosition) - from) / 0.6f;
                if (run == 0)
                {
                    still = speed;
                    Assert.Greater(still, 1f, "it walked on the still floor");
                }
                else
                {
                    Assert.AreEqual(still, speed, still * 0.1f, "walking against the room is walking");
                }
            }

            input.Current.MoveY = 0f;
        }

        [UnityTest]
        public IEnumerator AHardStopUnbalancesAStander()
        {
            yield return OnFloor(3);
            yield return StandOnTheFloor();
            yield return Accelerate(2f, 1f);
            yield return Cruise(0.5f, 2f);
            Assert.IsFalse(rig.Controller.IsStaggered);
            bool unbalanced = false;
            yield return Accelerate(0f, 5f, () => unbalanced |= rig.Controller.IsStaggered);
            yield return Seconds(0.1f);
            Assert.IsTrue(unbalanced || rig.Controller.IsStaggered, "5 m/s^2 is past the 1.5 m/s^2 a standing body keeps its balance on");
        }

        [UnityTest]
        public IEnumerator AGentleStartDoesNot()
        {
            yield return OnFloor(3);
            yield return StandOnTheFloor();
            bool unbalanced = false;
            yield return Accelerate(2f, 1f, () => unbalanced |= rig.Controller.IsStaggered);
            yield return Cruise(0.5f, 2f);
            yield return Accelerate(0f, 1f, () => unbalanced |= rig.Controller.IsStaggered);
            Assert.IsFalse(unbalanced);
        }

        [UnityTest]
        public IEnumerator ACrateOnTheFloorRidesByFrictionAndSlidesOnAHardStop()
        {
            yield return OnFloor(3);
            Vector3 at = InSpawnRoom(2f, 3f);
            PhysicalProp crate = SpawnProp(PropKind.SmallCrate, at);
            yield return Settled(crate, 3f);
            float before = InTheRoom(crate.Body.position);
            yield return Accelerate(2f, 1f);
            yield return Cruise(1f, 2f);
            Assert.Greater(Vector3.Dot(platform.Offset, along), 3f, "the room moved");
            Assert.AreEqual(before, InTheRoom(crate.Body.position), 0.05f, "it rode the gentle start");

            float friction = PropCatalog.For(PropKind.SmallCrate).Friction;
            float hard = friction * 9.81f * 2f;
            yield return Accelerate(0f, hard);
            yield return Seconds(0.8f);
            Assert.Greater(InTheRoom(crate.Body.position) - before, 0.1f, "past what the friction holds it slides on against the room");
        }

        [UnityTest]
        public IEnumerator ACarriedCrateRidesWithItsCarrier()
        {
            yield return OnFloor(3);
            Vector3 at = InSpawnRoom(-2f, -3f);
            Teleport(rig.Controller, new Vector3(at.x, 0.05f, at.z));
            rig.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            Physics.SyncTransforms();
            PhysicalProp crate = SpawnProp(PropKind.SmallCrate, at + Vector3.forward * 0.6f);
            yield return Seconds(1f);
            input.Current.GripHeld = true;
            yield return Seconds(LiftRules.StandSeconds + 0.3f);
            Assert.AreEqual(GripMode.Carry, rig.Grip.Mode);
            yield return Accelerate(2f, 1f);
            yield return Cruise(0.5f, 2f);
            yield return Accelerate(0f, 5f);
            yield return Seconds(0.5f);
            Assert.AreEqual(GripMode.Carry, rig.Grip.Mode, "the crate stayed in the hands through the hard stop");
            input.Current.GripHeld = false;
        }

        [UnityTest]
        public IEnumerator AnOniStandingOnAMovingRoomRidesIt()
        {
            yield return OnFloor(3, keepOni: true);
            oni.enabled = true;
            oni.HoldOff(600f);
            oni.ScriptedPress = Vector3.zero;
            Vector3 spot = new Vector3(game.SpawnPosition.x + 3f, 0f, game.SpawnPosition.z + 3f);
            oni.MoveTo(spot + Vector3.up * oni.Body.Height * 0.5f);
            Physics.SyncTransforms();
            yield return Seconds(0.6f);
            float before = InTheRoom(oni.PhysicalPosition);
            yield return Accelerate(2f, 1f);
            yield return Cruise(1f, 2f);
            Assert.Greater(Vector3.Dot(platform.Offset, along), 3f, "the room moved");
            Assert.AreEqual(before, InTheRoom(oni.PhysicalPosition), 0.3f, "the oni kept its place in the room");
        }

        [UnityTest]
        public IEnumerator AStillFloorIsNoChange()
        {
            yield return OnFloor(1);
            yield return StandOnTheFloor();
            Assert.IsNull(platform);
            rig.transform.rotation = Quaternion.LookRotation(along);
            input.Current.MoveY = 1f;
            yield return Seconds(0.8f);
            Vector3 start = rig.Controller.PhysicalPosition;
            yield return Seconds(1f);
            float speed = Vector3.Distance(start, rig.Controller.PhysicalPosition);
            input.Current.MoveY = 0f;
            Assert.AreEqual(rig.Controller.PlanarVelocity.magnitude, rig.Controller.Velocity.magnitude, 0.5f);
            Assert.Greater(speed, 1f);
            Assert.AreEqual(Vector3.zero, rig.Controller.GroundAcceleration);
        }
    }
}
