using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>The thrown can moves like a metal can: tumbles end over end, bounces, then lies still.</summary>
    public class ThrowableCanisterPlayTests
    {
        private GameObject floor;

        [TearDown]
        public void TearDown()
        {
            if (floor != null)
            {
                Object.Destroy(floor);
            }

            foreach (ThrowableCanister can in Object.FindObjectsOfType<ThrowableCanister>())
            {
                Object.Destroy(can.gameObject);
            }
        }

        /// <summary>What was in the hand flies: the same model, and a body that fits it.</summary>
        [Test]
        public void TheThrownCanIsTheModelFromTheHand([Values(ThrownPayload.Smoke, ThrownPayload.Decoy)] ThrownPayload payload)
        {
            ThrowableCanister can = ThrowableCanister.Launch(new Vector3(0f, -48.5f, -20f), Vector3.forward, null, payload);
            string expected = payload == ThrownPayload.Smoke ? "Smoke" : "Beacon";
            MeshFilter shown = can.transform.Find("CanisterModel").GetComponent<MeshFilter>();
            Assert.AreEqual(Resources.Load<Mesh>("Items/" + expected), shown.sharedMesh);
            Assert.IsFalse(can.Body.GetComponent<MeshRenderer>().enabled, "the body is only a collider");
            Assert.AreEqual(shown.sharedMesh.bounds.size.y, can.Body.transform.localScale.y * 2f, 1e-4f, "as tall as the model");
            Assert.AreEqual(ThrowableCanister.Diameter, can.Body.transform.localScale.x, 1e-4f);
        }

        /// <summary>What lies on the floor is what will be in the hand: every item has its model and no placeholder parts.</summary>
        [Test]
        public void APickupOnTheFloorIsTheModelFromTheHand([Values] HideNSeek.Core.PickupType item)
        {
            if (item == HideNSeek.Core.PickupType.None)
            {
                return;
            }

            PickupItem pickup = PickupItem.Create(new Vector3(0f, -48.5f, -20f), item, null);
            try
            {
                MeshFilter[] shown = pickup.GetComponentsInChildren<MeshFilter>();
                Assert.AreEqual(1, shown.Length, "the model and nothing else");
                Assert.AreEqual(Resources.Load<Mesh>("Items/" + ItemGrips.Model(item).Value.Mesh), shown[0].sharedMesh);
            }
            finally
            {
                Object.DestroyImmediate(pickup.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator ATappedCanTumblesBouncesAndComesToRest()
        {
            // A flat floor far below the maze, so no wall, door or prop is in the way.
            floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, -50.5f, 0f);
            floor.transform.localScale = new Vector3(80f, 1f, 80f);
            Physics.SyncTransforms();

            Vector3 velocity = Vector3.forward * 13f + Vector3.up * 3.2f;
            ThrowableCanister can = ThrowableCanister.Launch(new Vector3(0f, -48.5f, -20f), velocity, null, ThrownPayload.Decoy);
            Rigidbody rb = can.GetComponent<Rigidbody>();
            Assert.IsInstanceOf<MeshCollider>(can.Body, "a cylinder, not a ball");
            Assert.AreEqual(RigidbodyInterpolation.Interpolate, rb.interpolation);
            yield return new WaitForFixedUpdate();

            // In flight: a real end-over-end spin about the throw's right axis, not a random wobble.
            Vector3 w = rb.angularVelocity;
            Assert.Greater(w.magnitude, 10f, "spin " + w.magnitude.ToString("0.0") + " rad/s");
            Assert.Greater(Mathf.Abs(Vector3.Dot(w.normalized, Vector3.right)), 0.8f, "about the throw's right axis");

            // It bounces up off the floor after the first impact.
            float maxUpAfterImpact = 0f;
            bool impacted = false;
            float start = Time.time;
            while (Time.time - start < 2f)
            {
                yield return new WaitForFixedUpdate();
                if (!impacted && can.ImpactPoint != Vector3.zero)
                {
                    impacted = true;
                }
                else if (impacted)
                {
                    maxUpAfterImpact = Mathf.Max(maxUpAfterImpact, rb.linearVelocity.y);
                }
            }

            Assert.IsTrue(impacted, "it reached the floor");
            Assert.Greater(maxUpAfterImpact, 0.3f, "it bounced");

            // Lies still well before its 6 s lifetime ends.
            while (Time.time - start < 4.5f)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.NotNull(can, "still there to look at");
            TestContext.WriteLine("first impact z " + can.ImpactPoint.z.ToString("0.00") + ", rest z " + can.transform.position.z.ToString("0.00"));
            Assert.Less(rb.linearVelocity.magnitude, 0.1f, "linear " + rb.linearVelocity.magnitude.ToString("0.00"));
            Assert.Less(rb.angularVelocity.magnitude, 0.3f, "angular " + rb.angularVelocity.magnitude.ToString("0.00"));
            Assert.Greater(can.transform.position.y, -50.1f, "on the floor, not through it");
        }
    }
}
