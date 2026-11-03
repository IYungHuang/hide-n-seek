using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>The oni's hand on a player is a force-limited spring between the two bodies (D-061).</summary>
    public class GrabJointPlayTests : GrabArenaTests
    {
        private float Gap() => Vector3.ProjectOnPlane(oni.Rigid.position - rig.Controller.Rigid.position, Vector3.up).magnitude;

        [UnityTest]
        public IEnumerator AHeldPlayerStaysAtTheHoldDistance()
        {
            yield return Arena();
            Stand(rig, 1.2f, 0f);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            float hold = GrabGeometry.HoldDistance(oni.Body, rig.Controller.Body);
            yield return Seconds(1.0f);
            Assert.IsTrue(rig.Grab.IsHolding);

            float worstGap = 0f;
            float worstStep = 0f;
            Vector3 last = rig.Controller.Rigid.position;
            for (int i = 0; i < 50 && rig.Grab.IsHolding; i++)
            {
                yield return new WaitForFixedUpdate();
                worstGap = Mathf.Max(worstGap, Mathf.Abs(Gap() - hold));
                Vector3 now = rig.Controller.Rigid.position;
                worstStep = Mathf.Max(worstStep, (now - last).magnitude);
                last = now;
            }

            Debug.Log($"MEASURE hold distance {hold:F3} worst deviation {worstGap:F4} worst step {worstStep:F4}");
            Assert.LessOrEqual(worstGap, 0.03f, "held at the hold distance");
            Assert.Less(worstStep, 0.01f, "and not trembling");
        }

        [UnityTest]
        public IEnumerator TheGripHasALimit()
        {
            yield return Arena();
            // A weak grip for the test: 50 N of pull (the squeeze, 1000 N times the hand's 0.5, is more than that).
            oni.Body.Strength = new StrengthSpec { HoldForce = 245f, PullForce = 50f, GripForce = 1000f, HandFriction = 0.5f, SoleFriction = 0.8f };
            Stand(rig, 1.2f, 0f);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            float hold = GrabGeometry.HoldDistance(oni.Body, rig.Controller.Body);
            yield return Seconds(0.5f);
            Assert.IsTrue(rig.Grab.IsHolding);

            // The player pushes away with the legs (backwards: Stand faces the oni): 420 N against the 50 N grip.
            input.Current.MoveY = -1f;
            float strongest = 0f;
            float farthest = 0f;
            float start = Time.time;
            while (Time.time - start < 0.4f && rig.Grab.IsHolding)
            {
                yield return new WaitForFixedUpdate();
                strongest = Mathf.Max(strongest, rig.Grab.LastGripForce);
                farthest = Mathf.Max(farthest, Gap() - hold);
            }

            // Net 420 - 50 = 370 N on 70 kg for 0.4 s: 0.5 * 5.3 * 0.16 = 0.42 m past the hold distance (the oni gives a little).
            Debug.Log($"MEASURE weak grip: strongest {strongest:F1} N, pulled apart by {farthest:F3} m");
            Assert.LessOrEqual(strongest, 50.01f, "the grip never pulls harder than its limit");
            Assert.Greater(farthest, 0.3f, "the player's legs win and pull free of the hand");
        }
    }
}
