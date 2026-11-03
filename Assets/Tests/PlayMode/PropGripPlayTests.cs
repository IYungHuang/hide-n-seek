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

        /// <summary>Waits out the pick-up off the floor (LiftRules) and a moment for the spring to settle.</summary>
        private static IEnumerator PickedUp(float settle = 0.3f) => Seconds(LiftRules.StandSeconds + settle);

        /// <summary>
        /// The user's report (2026-11-04): a crate on the floor flew up into the hands. Picked up, it stays where it lies until the
        /// squatting body's hands have it (LiftRules.GraspSeconds), then rises with the body, and the legs do not walk meanwhile.
        /// </summary>
        [UnityTest]
        public IEnumerator ACrateOnTheFloorIsPickedUpNotPulledUp()
        {
            yield return CrateInFront();
            Vector3 lying = prop.Body.worldCenterOfMass;
            Vector3 standing = rig.Controller.PhysicalPosition;
            input.Current.MoveY = 1f;
            yield return Seconds(LiftRules.GraspSeconds * 0.8f);
            Assert.IsTrue(rig.Grip.IsLifting, "picking it up");
            Assert.Less(Vector3.Distance(prop.Body.worldCenterOfMass, lying), 0.03f, "it lies where it was until the hands have it");
            yield return Seconds(LiftRules.StandSeconds - LiftRules.GraspSeconds * 0.8f + 0.3f);
            Assert.IsFalse(rig.Grip.IsLifting, "up");
            Assert.Greater(prop.Body.worldCenterOfMass.y, lying.y + 0.5f, "and then it came up with the body");
            Vector3 flat = rig.Controller.PhysicalPosition - standing;
            flat.y = 0f;
            Assert.Less(flat.magnitude, 0.6f, "the player did not walk off while picking it up (only after)");
            input.Current.MoveY = 0f;
        }

        [UnityTest]
        public IEnumerator HoldingRightMouseLiftsTheSmallCrate()
        {
            yield return CrateInFront();
            yield return PickedUp();

            Assert.AreEqual(GripMode.Carry, rig.Grip.Mode);
            Assert.Greater(prop.transform.position.y, 0.5f, "off the floor");
            Assert.Greater(prop.Body.worldCenterOfMass.z, rig.transform.position.z + PropGrip.CarryAhead * 0.5f, "in front of the player");
        }

        [UnityTest]
        public IEnumerator ACarriedCrateNeverPassesAWall()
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

        /// <summary>
        /// The carry pose (the user's report, 2026-11-03: "the hands are neither under the object nor on its sides"): standing and
        /// walking, each palm (between the wrist and the middle finger's root) is at the crate's side face, within its height and depth.
        /// </summary>
        [UnityTest]
        public IEnumerator CarryingTheCrateKeepsBothPalmsOnItsSides()
        {
            yield return CrateInFront();
            yield return PickedUp(0.5f);
            Assert.AreEqual(GripMode.Carry, rig.Grip.Mode);
            Animator animator = rig.Controller.GetComponentInChildren<Animator>();
            Assert.IsNotNull(animator, "the test needs the survivor's body");
            yield return CheckPalms(animator, "standing");
            input.Current.MoveY = 1f;
            yield return Seconds(0.8f);
            yield return CheckPalms(animator, "walking");
            input.Current.MoveY = 0f;
        }

        private IEnumerator CheckPalms(Animator animator, string when)
        {
            // After yield null the bones still hold last frame's LateUpdate (the Animator has not run yet this frame).
            yield return null;
            foreach (var side in new[] { (HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal, -1f), (HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal, 1f) })
            {
                Vector3 palm = (animator.GetBoneTransform(side.Item1).position + animator.GetBoneTransform(side.Item2).position) * 0.5f;
                Vector3 local = prop.transform.InverseTransformPoint(palm);
                // The bone line runs through the middle of the hand, about 2 cm off the palm's skin.
                Assert.AreEqual(side.Item3 * PropShapes.SmallCrateHalfX, local.x, 0.04f, $"{when}: the palm is at the side face");
                Assert.That(local.y, Is.InRange(0f, PropShapes.SmallCrateHeight), $"{when}: within the crate's height");
                Assert.That(local.z, Is.InRange(-PropShapes.SmallCrateHalfZ, PropShapes.SmallCrateHalfZ), $"{when}: within its depth");
            }
        }

        [UnityTest]
        public IEnumerator ACarriedCrateSagsByItsWeight()
        {
            yield return CrateInFront();
            yield return PickedUp(1.0f);

            Assert.AreEqual(GripMode.Carry, rig.Grip.Mode);
            // At rest the spring holds the weight: k * sag = m * g with k = m * w^2 (up and down the player's feet are the fixed end),
            // so sag = g / w^2 whatever the mass.
            float omega = 1f / GripSpring.Seconds;
            float expected = TipRules.Gravity / (omega * omega);
            float target = rig.Controller.PhysicalPosition.y + PropGrip.CarryHeight;
            float sag = target - prop.Body.worldCenterOfMass.y;
            Assert.AreEqual(expected, sag, 0.01f, "the crate hangs below the place the hands want it");
            Assert.AreEqual(prop.Body.mass * TipRules.Gravity, rig.Grip.LastForce, 1.5f, "and the hands give exactly its weight");
        }

        [UnityTest]
        public IEnumerator TooHeavyToHoldFallsOutOfTheHands()
        {
            yield return CrateInFront();
            yield return PickedUp(0.5f);
            Assert.AreEqual(GripMode.Carry, rig.Grip.Mode);

            // Weigh 26 kg: 255 N is more than the 245 N the arms hold with.
            prop.Body.mass = 26f;
            float limit = rig.Controller.Body.Strength.HoldForce;
            Assert.Greater(prop.Body.mass * TipRules.Gravity, limit, "the weight beats the arms");
            float highestForce = 0f;
            float startY = prop.Body.position.y;
            float widest = 0f;
            float until = Time.time + 6f;
            while (rig.Grip.Mode == GripMode.Carry && Time.time < until)
            {
                yield return new WaitForFixedUpdate();
                highestForce = Mathf.Max(highestForce, rig.Grip.LastForce);
                widest = Mathf.Max(widest, rig.Grip.LastHandDistance);
            }

            Assert.AreEqual(GripMode.None, rig.Grip.Mode, "the hands let go");
            Assert.LessOrEqual(highestForce, limit + 1f, "never more than the arms hold with");
            Assert.Less(prop.Body.position.y, startY - 0.4f, "the crate sank out of the hands");
            Assert.Greater(widest, 0.3f, "it slid down toward arm's length first");
            Assert.LessOrEqual(widest, rig.Controller.Body.ArmReach + 0.1f, "and the hands let go once past an arm's length");
        }

        [UnityTest]
        public IEnumerator DraggingTheCylinderPullsAtMostFourHundredNewtons()
        {
            yield return PropArena();
            Vector3 at = InSpawnRoom(-2f, -2.5f);
            StandFacing(at, Vector3.forward);
            Vector3 lyingAt = at + Vector3.forward * 0.8f;
            prop = SpawnProp(PropKind.SingleCylinder, lyingAt);
            yield return Seconds(0.5f);
            prop.Apply(new PropState { Position = new Vector3(lyingAt.x, PropShapes.SingleCylinderRadius, lyingAt.z), Rotation = Quaternion.Euler(90f, 0f, 0f), Asleep = true });
            yield return Seconds(0.5f);
            input.Current.GripHeld = true;
            yield return null;
            input.Current.MoveY = -1f;
            float highest = 0f;
            float until = Time.time + 2f;
            while (Time.time < until)
            {
                yield return new WaitForFixedUpdate();
                highest = Mathf.Max(highest, rig.Grip.LastForce);
            }

            float limit = PushRules.GripLimit(rig.Controller.Body.Strength);
            Assert.AreEqual(400f, limit, 1e-3f, "the arms pull with 400 N");
            Assert.Greater(highest, 0f);
            Assert.LessOrEqual(highest, limit + 1f);
        }

        private IEnumerator WalkBackwardsFor(float seconds)
        {
            input.Current.MoveY = -1f;
            float start = Time.time;
            while (Time.time - start < seconds)
            {
                yield return new WaitForFixedUpdate();
            }
        }

        [UnityTest]
        public IEnumerator DraggingSlowsThePlayer()
        {
            yield return PropArena();
            StandFacing(InSpawnRoom(-2f, 4f), Vector3.forward);
            yield return WalkBackwardsFor(1.5f);
            float freeSpeed = -rig.Controller.Velocity.z;
            input.Current.MoveY = 0f;
            yield return Seconds(1f);

            Vector3 at = InSpawnRoom(-2f, -2.5f);
            StandFacing(at, Vector3.forward);
            Vector3 lyingAt = at + Vector3.forward * 0.8f;
            prop = SpawnProp(PropKind.SingleCylinder, lyingAt);
            yield return Seconds(0.5f);
            // Lying along the way it is dragged (axis along Z), so it slides on its side instead of rolling.
            prop.Apply(new PropState { Position = new Vector3(lyingAt.x, PropShapes.SingleCylinderRadius, lyingAt.z), Rotation = Quaternion.Euler(90f, 0f, 0f), Asleep = true });
            yield return Seconds(0.5f);
            input.Current.GripHeld = true;
            yield return null;
            yield return WalkBackwardsFor(1.5f);
            float draggedSpeed = -rig.Controller.Velocity.z;

            // The legs push 420 N and the arms pass on at most 400 N. The cylinder slides against mu m g and the rolling
            // resistance of its own (c m g); the player and the cylinder speed up together:
            // a = (drive - (mu + c) m g) / (m_player + m_cylinder), v = a t at t = 1.5 s (the arms carry it: 309 + 14 < 400 N).
            BodySpec body = rig.Controller.Body;
            PhysicalPropSpec spec = prop.Spec;
            float resisting = (spec.Friction + spec.RollingResistance) * spec.Mass * TipRules.Gravity;
            Assert.Less(resisting, PushRules.GripLimit(body.Strength), "the arms can pull it");
            float acceleration = (body.DriveForce - resisting) / (body.Mass + spec.Mass);
            Assert.AreEqual(acceleration * 1.5f, draggedSpeed, acceleration * 1.5f * 0.15f, "dragged speed after 1.5 s");
            Assert.Less(draggedSpeed, freeSpeed * 0.5f, "much slower than walking free");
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

        /// <summary>
        /// The user's report (2026-11-04): dragging, the first-person eyes stayed at the standing height while the "Pull Heavy Object"
        /// clip bent the body low. The eyes go down with the head, as they do picking something up.
        /// </summary>
        [UnityTest]
        public IEnumerator DraggingBringsTheEyesDownWithTheHead()
        {
            yield return PropArena();
            Vector3 at = InSpawnRoom(-2f, -2.5f);
            StandFacing(at, Vector3.forward);
            Vector3 lyingAt = at + Vector3.forward * 0.8f;
            prop = SpawnProp(PropKind.SingleCylinder, lyingAt);
            yield return Seconds(0.5f);
            prop.Apply(new PropState { Position = new Vector3(lyingAt.x, PropShapes.SingleCylinderRadius, lyingAt.z), Rotation = Quaternion.Euler(90f, 0f, 0f), Asleep = true });
            yield return Seconds(0.5f);
            Animator animator = rig.Controller.GetComponentInChildren<Animator>();
            Assert.IsNotNull(animator, "the test needs the survivor's body");
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            // Read after every LateUpdate (the controller puts the lens back at the standing height in its Update each frame).
            EyeProbe probe = rig.gameObject.AddComponent<EyeProbe>();
            probe.Lens = rig.Camera.transform;
            probe.Head = head;
            yield return null;
            float standingEye = probe.Eye;
            float standingHead = probe.HeadY;
            input.Current.GripHeld = true;
            yield return null;
            input.Current.MoveY = -1f;
            yield return Seconds(1.5f);
            Assert.AreEqual(GripMode.Drag, rig.Grip.Mode);
            float eye = probe.Eye;
            Debug.Log($"DRAGEYES standing eye {standingEye:F3} head {standingHead:F3}; dragging eye {eye:F3} head {probe.HeadY:F3}; eye from head in the body's frame {probe.EyeFromHead}");
            Assert.Less(eye, standingEye - 0.1f, "the eyes came down with the bent body");
            Assert.AreEqual(standingEye - standingHead, eye - probe.HeadY, 0.08f, "and sit over the head as they do standing");
            Assert.Less(new Vector2(probe.EyeFromHead.x, probe.EyeFromHead.z - 0.14f).magnitude, 0.08f, "not off to the side of it");
            input.Current = default;
        }

        [DefaultExecutionOrder(10000)]
        private sealed class EyeProbe : MonoBehaviour
        {
            public Transform Lens;
            public Transform Head;
            public float Eye;
            public float HeadY;
            public Vector3 EyeFromHead;

            private void LateUpdate()
            {
                Eye = Lens.position.y;
                HeadY = Head.position.y;
                EyeFromHead = Quaternion.Inverse(transform.rotation) * (Lens.position - Head.position);
            }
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
            input.Current.GripHeld = true;
            yield return null;
            Assert.AreEqual(GripMode.Push, rig.Grip.Mode, "grabbed, not yet pulling");
            input.Current.MoveY = -1f;
            float highest = 0f;
            bool dragged = false;
            float until = Time.time + 3f;
            while (Time.time < until && rig.Grip.Mode != GripMode.None)
            {
                yield return new WaitForFixedUpdate();
                dragged |= rig.Grip.Mode == GripMode.Drag;
                highest = Mathf.Max(highest, rig.Grip.LastForce);
            }

            float limit = PushRules.GripLimit(rig.Controller.Body.Strength);
            Assert.IsTrue(dragged, "the player pulled");
            Assert.AreEqual(limit, highest, 1f, "the arms pulled with all they have, and no more");
            Assert.Less(limit, prop.Spec.Friction * prop.Spec.Mass * TipRules.Gravity, "less than the array's static friction");
            Assert.Less(Vector3.Distance(prop.transform.position, arrayStart), 0.05f, "so the array stayed");
            Assert.AreEqual(GripMode.None, rig.Grip.Mode, "and past an arm's length the hands let go");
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
