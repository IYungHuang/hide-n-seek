using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class GrabDistancePlayTests : GrabArenaTests
    {
        private float Flat() => Vector3.ProjectOnPlane(oni.transform.position - rig.transform.position, Vector3.up).magnitude;

        [UnityTest]
        public IEnumerator TheHoldDistanceFollowsTheOniWhenTooClose()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Breaker);
            Stand(rig, 0.9f, 0f);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            float hold = GrabGeometry.HoldDistance(oni.Body, rig.Controller.Body);
            yield return Seconds(1.0f);
            Assert.IsTrue(rig.Grab.IsHolding);
            Assert.AreEqual(hold, Flat(), 0.05f, "pushed out to the Breaker's hold distance");
        }

        [UnityTest]
        public IEnumerator TheHoldDistanceFollowsTheOniWhenTooFar()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Stalker);
            Stand(rig, 1.1f, 0f);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            float hold = GrabGeometry.HoldDistance(oni.Body, rig.Controller.Body);
            yield return Seconds(1.0f);
            Assert.IsTrue(rig.Grab.IsHolding);
            Assert.AreEqual(hold, Flat(), 0.05f, "pulled in to the Stalker's hold distance");
        }
    }
}
