using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Spec 5.7: hold the grip button to take the prop in front; light ones are carried, heavy ones pushed or dragged.</summary>
    public class PropGripPlayTests : PropArenaTests
    {
        private PhysicalProp prop;

        private void StandFacing(Vector3 at, Vector3 direction)
        {
            Teleport(rig.Controller, new Vector3(at.x, 0.05f, at.z));
            rig.transform.rotation = Quaternion.LookRotation(direction);
            Physics.SyncTransforms();
        }

        private IEnumerator CrateInFront(bool grip = true)
        {
            yield return PropArena();
            Vector3 at = InSpawnRoom(-2f, -3f);
            StandFacing(at, Vector3.forward);
            prop = SpawnProp(PropKind.SmallCrate, at + Vector3.forward * 0.6f);
            yield return Seconds(1f);
            input.Current.GripHeld = grip;
        }

        [UnityTest]
        public IEnumerator HoldingRightMouseLiftsTheSmallCrate()
        {
            yield return CrateInFront();
            yield return Seconds(0.5f);

            Assert.AreEqual(GripMode.Carry, rig.Grip.Mode);
            Assert.Greater(prop.transform.position.y, 0.5f, "off the floor");
            Assert.Greater(prop.transform.position.z, rig.transform.position.z + 0.3f, "in front of the player");
        }

        [UnityTest]
        public IEnumerator ACarriedCrateDoesNotPassThroughAWall()
        {
            yield return PropArena();
            Teleport(rig.Controller, InSpawnRoom(0f, 0f) + Vector3.up * 30f);
            Physics.SyncTransforms();
            Vector3 centre = InSpawnRoom(0f, 0f) + Vector3.up * 0.5f;
            Vector3 direction = Vector3.zero;
            float wall = 0f;
            for (int k = 0; k < 12 && direction == Vector3.zero; k++)
            {
                Vector3 dir = Quaternion.Euler(0f, 30f * k, 0f) * Vector3.forward;
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                bool solid = true;
                float distance = 0f;
                foreach (float offset in new[] { -0.8f, 0f, 0.8f })
                {
                    solid &= Physics.Raycast(centre + side * offset, dir, out RaycastHit hit, 12f, ~0, QueryTriggerInteraction.Ignore)
                             && hit.distance > 5.5f && hit.distance < 7.7f;
                    distance = hit.distance;
                }

                if (solid)
                {
                    direction = dir;
                    wall = distance;
                }
            }

            Assert.AreNotEqual(Vector3.zero, direction, "the spawn room has a plain wall");
            Vector3 at = centre + direction * (wall - 3.5f);
            StandFacing(new Vector3(at.x, 0f, at.z), direction);
            prop = SpawnProp(PropKind.SmallCrate, new Vector3(at.x, 0f, at.z) + direction * 0.6f);
            yield return Seconds(1f);
            input.Current.GripHeld = true;
            yield return Seconds(0.6f);
            input.Current.MoveY = 1f;
            yield return Seconds(2.5f);

            Vector3 crate = prop.transform.position;
            Assert.IsTrue(Physics.Raycast(new Vector3(crate.x, 0.5f, crate.z), direction, out RaycastHit wallHit, 3f, ~0, QueryTriggerInteraction.Ignore),
                "the wall is still ahead of the crate");
            Assert.GreaterOrEqual(wallHit.distance, PropShapes.SmallCrateHalfZ - 0.02f, "the crate stopped at the wall");
            Assert.AreEqual(GripMode.Carry, rig.Grip.Mode, "and the player still holds it");
        }

        [UnityTest]
        public IEnumerator ReleasingDropsTheCrate()
        {
            yield return CrateInFront();
            yield return Seconds(0.6f);
            input.Current.GripHeld = false;
            yield return Seconds(1f);

            Assert.AreEqual(GripMode.None, rig.Grip.Mode);
            Assert.Less(prop.transform.position.y, 0.3f, "back on the floor");
        }

        [UnityTest]
        public IEnumerator DraggingTheSingleCylinderBackwards()
        {
            yield return PropArena();
            // The same walk backwards with nothing in hand, for comparison.
            StandFacing(InSpawnRoom(-2f, 4f), Vector3.forward);
            Vector3 freeStart = rig.transform.position;
            input.Current.MoveY = -1f;
            yield return Seconds(2f);
            float freeMoved = freeStart.z - rig.transform.position.z;
            input.Current.MoveY = 0f;
            yield return Seconds(1f);

            Vector3 at = InSpawnRoom(-2f, -2.5f);
            StandFacing(at, Vector3.forward);
            Vector3 lyingAt = at + Vector3.forward * 0.8f;
            prop = SpawnProp(PropKind.SingleCylinder, lyingAt);
            yield return Seconds(0.5f);
            float radius = PropShapes.SingleCylinderRadius;
            prop.Apply(new PropState { Position = new Vector3(lyingAt.x, radius, lyingAt.z), Rotation = Quaternion.Euler(90f, 0f, 0f), Asleep = true });
            yield return Seconds(0.5f);
            Vector3 cylinderStart = prop.transform.position;
            Vector3 playerStart = rig.transform.position;
            input.Current.GripHeld = true;
            yield return null;
            input.Current.MoveY = -1f;
            yield return Seconds(2f);
            float cylinderMoved = cylinderStart.z - prop.transform.position.z;
            float playerMoved = playerStart.z - rig.transform.position.z;

            Assert.AreEqual(GripMode.Drag, rig.Grip.Mode);
            Assert.Greater(cylinderMoved, 1f, "the cylinder followed");
            Assert.Less(playerMoved, freeMoved - 0.5f, "dragging slowed the player");
        }

        [UnityTest]
        public IEnumerator TheArrayCannotBeDragged()
        {
            yield return PropArena();
            Vector3 at = InSpawnRoom(-2f, -3f);
            StandFacing(at, Vector3.forward);
            prop = SpawnProp(PropKind.GasCylinder, at + Vector3.forward * (PropShapes.GasCylinderHalfZ + 0.4f));
            yield return Seconds(1f);
            Vector3 arrayStart = prop.transform.position;
            Vector3 playerStart = rig.transform.position;
            input.Current.GripHeld = true;
            yield return null;
            input.Current.MoveY = -1f;
            yield return Seconds(2f);

            Assert.AreEqual(GripMode.Drag, rig.Grip.Mode);
            Assert.Less(Vector3.Distance(prop.transform.position, arrayStart), 0.05f);
            Assert.Less(Vector3.Distance(rig.transform.position, playerStart), 0.15f, "the rope holds the player");
        }

        [UnityTest]
        public IEnumerator BeingGrabbedLetsGo()
        {
            yield return CrateInFront();
            yield return Seconds(0.6f);
            Assert.AreEqual(GripMode.Carry, rig.Grip.Mode);
            yield return PropArenaOniGrabs();

            Assert.AreEqual(GripMode.None, rig.Grip.Mode);
            Assert.IsNull(rig.Grip.Held);
        }

        private IEnumerator PropArenaOniGrabs()
        {
            // The arena switched every oni off; wake the first so it can hold the player.
            oni.enabled = true;
            Assert.IsTrue(rig.Grab.Begin(oni, 0f), "the oni grabs the player");
            yield return null;
        }
    }
}
