using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Plan 3b task 3: the leaves of a swing door are real bodies on hinges; the rules say where they should go, the motors turn them.</summary>
    public class DoorHingePlayTests : PropArenaTests
    {
        private Door door;
        private Vector3 toward;

        private void FindDoor()
        {
            RoomId spawn = RoomMap.ToId(map.Nearest(game.SpawnPosition));
            foreach (Door each in map.Doors)
            {
                if (each.Kind != DoorKind.StandardSwing)
                {
                    continue;
                }

                if (each.RoomA.Equals(spawn))
                {
                    door = each;
                    toward = each.Normal;
                    break;
                }

                if (each.RoomB.Equals(spawn))
                {
                    door = each;
                    toward = -each.Normal;
                    break;
                }
            }

            Assert.IsNotNull(door, "the spawn room has a swing door");
            toward.y = 0f;
            toward.Normalize();
            foreach (Door each in map.Doors)
            {
                each.ForceClose();
            }
        }

        private IEnumerator Arena()
        {
            yield return PropArena(1, true);
            FindDoor();
            oni.enabled = false;
        }

        private void StandBack(float metres)
        {
            Vector3 at = door.Midpoint - toward * metres;
            Teleport(rig.Controller, new Vector3(at.x, 0.05f, at.z));
            rig.transform.rotation = Quaternion.LookRotation(toward);
            Physics.SyncTransforms();
        }

        private PhysicalProp ArrayBehind(float gap = 0.3f)
        {
            Vector3 at = door.Midpoint + toward * (gap + PropShapes.GasCylinderHalfZ);
            float yaw = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg;
            return SpawnProp(PropKind.GasCylinder, new Vector3(at.x, 0f, at.z), yaw);
        }

        private float LeafYaw(int i) => Mathf.DeltaAngle(0f, door.LeafCollider(i).attachedRigidbody.rotation.eulerAngles.y);

        [UnityTest]
        public IEnumerator AnIdleLeafStaysShut()
        {
            yield return Arena();
            Rigidbody[] bodies = { door.LeafCollider(0).attachedRigidbody, door.LeafCollider(1).attachedRigidbody };
            Vector3[] start = { bodies[0].position, bodies[1].position };
            float fastest = 0f;
            float widest = 0f;
            float until = Time.time + 2f;
            while (Time.time < until)
            {
                yield return new WaitForFixedUpdate();
                for (int i = 0; i < 2; i++)
                {
                    fastest = Mathf.Max(fastest, bodies[i].angularVelocity.magnitude + bodies[i].linearVelocity.magnitude);
                    widest = Mathf.Max(widest, Mathf.Abs(LeafYaw(i)));
                }
            }

            Assert.Less(fastest, 1e-3f, "nothing moves");
            Assert.Less(widest, 0.01f, "degrees");
            Assert.Less((bodies[0].position - start[0]).magnitude + (bodies[1].position - start[1]).magnitude, 1e-3f, "the hinge holds the leaf in place");
        }

        [UnityTest]
        public IEnumerator TheDoorClosesUnderItsOwnTorque()
        {
            yield return Arena();
            door.PlaceLeaves(90f);
            yield return new WaitForFixedUpdate();

            // The closer is a spring hinge, torque = -k theta - c omega, k from CloseSeconds (2 s), c = 2 sqrt(k I) (critical): from
            // rest at theta0 the angle is theta0 (1 + w t) exp(-w t), w = sqrt(k / I). Time until it is under 2 degrees:
            float inertia = door.LeafInertia(0);
            float k = door.ClosingStiffness;
            float omega = Mathf.Sqrt(k / inertia);
            float ratio = 2f / 90f;
            float lo = 0f, hi = 30f;
            for (int n = 0; n < 60; n++)
            {
                float mid = 0.5f * (lo + hi);
                if ((1f + mid) * Mathf.Exp(-mid) > ratio) lo = mid; else hi = mid;
            }

            float expected = hi / omega;
            float start = Time.time;
            float took = -1f;
            while (Time.time - start < 2f * expected + 2f)
            {
                yield return new WaitForFixedUpdate();
                if (Mathf.Abs(door.Model.Angle) < 2f)
                {
                    took = Time.time - start;
                    break;
                }
            }

            float alpha = k / inertia;
            Debug.Log($"DOORNUM closing inertia {door.LeafInertia(0)} alpha {alpha} expected {expected} took {took}");
            Assert.AreEqual(door.Definition.CloseSeconds, expected, 0.01f, "the stiffness is the one that closes in CloseSeconds");
            Assert.AreEqual(expected, took, expected * 0.15f, "seconds from 90 degrees to under 2");
        }

        [UnityTest]
        public IEnumerator PeekHoldsTheLeaf()
        {
            yield return Arena();
            var peeker = new PeekStub { Position = door.Midpoint - toward * 1.0f };
            door.AddBody(peeker);
            door.SetPeek(peeker, -1, true);
            float wanted = door.Definition.PeekAngle;
            float start = Time.time;
            float lowest = 999f;
            float highest = 0f;
            while (Time.time - start < 3f)
            {
                yield return new WaitForFixedUpdate();
                if (Time.time - start > 1f)
                {
                    lowest = Mathf.Min(lowest, Mathf.Abs(door.Angle));
                    highest = Mathf.Max(highest, Mathf.Abs(door.Angle));
                }
            }

            // Holding takes the closer's torque at the held angle over the arm, under the hand's share (half the hold force).
            Assert.Less(door.ClosingStiffness * Mathf.Abs(wanted) * Mathf.Deg2Rad / door.LeafLength, peeker.HoldForce / 2f, "the hand is strong enough");
            // The hand is a spring against the closer: it settles short of the crack by the closer's share (HeldPeekAngle).
            Assert.AreEqual(door.HeldPeekAngle, lowest, 1f);
            Assert.AreEqual(door.HeldPeekAngle, highest, 1f);
            door.SetPeek(peeker, -1, false);
            door.RemoveBody(peeker);
        }

        private sealed class PeekStub : IDoorBody, IPushSource
        {
            public Vector3 Position { get; set; }
            public Vector3 Velocity => Vector3.zero;
            public Vector3 Pressing => Vector3.zero;
            public float PushLoudness => 0f;
            public float Radius => 0.3f;
            public float PushForce => BodySpec.Player().DriveForce;
            public float HoldForce => BodySpec.Player().Strength.HoldForce;
            public void TakeDoorImpulse(float newtonSeconds) { }
        }

        [UnityTest]
        public IEnumerator OnePlayerCannotShoveTheArray()
        {
            yield return Arena();
            PhysicalProp array = ArrayBehind();
            yield return Seconds(1f);
            Vector3 start = array.transform.position;

            // Pressing on the leaves from where the body touches them (0.9 m from each hinge, centred) and meeting the array at the tips
            // (0.93 m): the array feels the push times the ratio of the arms. It has to stay under the array's static friction.
            BodySpec body = rig.Controller.Body;
            float pusherArm = door.Definition.OpeningWidth * 0.5f;
            float contactArm = door.LeafLength;
            float atArray = body.DriveForce * pusherArm / contactArm;
            float friction = array.Spec.Friction * array.Spec.Mass * TipRules.Gravity;
            Assert.Less(atArray, friction, "setup: a single push cannot move the array (" + atArray + " N against " + friction + " N)");

            // Touching the leaves already, so the push is not an impact.
            StandBack(body.Radius + 0.06f);
            input.Current.MoveY = 1f;
            input.Current.Walk = true;
            float startAcross = Vector3.Dot(rig.Controller.PhysicalPosition - door.Midpoint, toward);
            float travel = -1f;
            float t0 = Time.time;
            float movedEarly = 0f;
            while (Time.time - t0 < 3f)
            {
                yield return new WaitForFixedUpdate();
                if (travel < 0f && door.IsJammed)
                {
                    travel = Vector3.Dot(rig.Controller.PhysicalPosition - door.Midpoint, toward) - startAcross;
                }

                if (Time.time - t0 < 1.5f)
                {
                    movedEarly = Vector3.Distance(array.transform.position, start);
                }
            }

            // The push is 407 N at the array, under its friction, so it cannot be shoved along. It can take a knock: the body and the
            // leaves arrive with the work the legs did on the way, F * travel, and the array slides at most that over its friction.
            float knock = body.DriveForce * travel / friction;
            float moved = Vector3.Distance(array.transform.position, start);
            Assert.Greater(travel, 0f, "the leaves reached the array");
            Assert.LessOrEqual(moved, knock, "no more than the knock (" + knock + " m) moves it");
            Assert.Less(moved - movedEarly, 0.005f, "and nothing keeps pushing it afterwards");
            Assert.IsTrue(door.IsJammed, "and the door is jammed against it");
        }

        [UnityTest]
        public IEnumerator ALightCrateIsPushedAlong()
        {
            yield return Arena();
            Vector3 at = door.Midpoint + toward * (0.3f + PropShapes.SmallCrateHalfZ);
            float yaw = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg;
            PhysicalProp crate = SpawnProp(PropKind.SmallCrate, new Vector3(at.x, 0f, at.z), yaw);
            yield return Seconds(1f);
            Vector3 start = crate.transform.position;
            StandBack(2f);
            input.Current.MoveY = 1f;
            input.Current.Walk = true;
            yield return Seconds(2f);

            Assert.Greater(Vector3.Distance(crate.transform.position, start), 0.3f, "the door pushes the crate along");
        }

        [UnityTest]
        public IEnumerator TheLeafNeverPassesTheFrame()
        {
            yield return Arena();
            ArrayBehind();
            yield return Seconds(1f);
            StandBack(2f);
            input.Current.MoveY = 1f;
            float widest = 0f;
            float fastest = 0f;
            float fastestAllowed = 0f;
            float drift = 0f;
            Vector3[] hinges = { door.LeafCollider(0).attachedRigidbody.position, door.LeafCollider(1).attachedRigidbody.position };
            float until = Time.time + 3f;
            while (Time.time < until)
            {
                yield return new WaitForFixedUpdate();
                for (int i = 0; i < 2; i++)
                {
                    Rigidbody leaf = door.LeafCollider(i).attachedRigidbody;
                    widest = Mathf.Max(widest, Mathf.Abs(LeafYaw(i)));
                    fastest = Mathf.Max(fastest, Mathf.Abs(leaf.angularVelocity.y) * Mathf.Rad2Deg);
                    drift = Mathf.Max(drift, (leaf.position - hinges[i]).magnitude);
                }

                fastestAllowed = Mathf.Max(fastestAllowed, door.Model.DriveSpeed);
            }

            Assert.LessOrEqual(widest, door.Definition.MaxAngle + 0.5f, "never past the frame's end of travel");
            Assert.Less(drift, Physics.defaultContactOffset, "the hinge holds (to within the engine's contact offset)");
            Assert.LessOrEqual(fastest, fastestAllowed * 1.1f, "and never faster than the rules ask for, plus a tenth");
        }
    }
}
