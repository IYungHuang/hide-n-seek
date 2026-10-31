using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Playtest 2026-10-29: no camera shake was felt when grabbed or thrown. With the bob on, a grab must jolt the view.</summary>
    public class GrabJoltPlayTests : GrabArenaTests
    {
        [UnityTest]
        public IEnumerator AGrabJoltsTheView()
        {
            yield return Arena();
            bool was = PlayerCameraBob.Enabled;
            PlayerCameraBob.Enabled = true;
            try
            {
                PlayerCameraBob bob = rig.GetComponent<PlayerCameraBob>();
                Assert.NotNull(bob.Pivot, "the bob drives a pivot");
                oni.enabled = false;
                yield return Seconds(0.3f);
                oni.enabled = true;
                Assert.IsTrue(rig.Grab.Begin(oni, 0f));
                float most = 0f;
                float start = Time.time;
                while (Time.time - start < 0.4f)
                {
                    Vector3 e = bob.Pivot.localEulerAngles;
                    most = Mathf.Max(most, Mathf.Abs(Mathf.DeltaAngle(0f, e.x)), Mathf.Abs(Mathf.DeltaAngle(0f, e.z)));
                    yield return null;
                }

                // The shake is noise on Time.time, so its peak in a 0.4 s window varies with when the test starts
                // (nominal 8 deg, one run peaked at 4.92); 3 deg is still far above a walking bob.
                Assert.Greater(most, 3f, "the view shook (peak " + most.ToString("0.00") + " deg)");
            }
            finally
            {
                PlayerCameraBob.Enabled = was;
            }
        }

        /// <summary>The real path: the oni walks in and grabs on its own (not a scripted Begin), with the bob on as in the build.</summary>
        [UnityTest]
        public IEnumerator ANaturalGrabJoltsTheView()
        {
            yield return Arena();
            bool was = PlayerCameraBob.Enabled;
            PlayerCameraBob.Enabled = true;
            try
            {
                PlayerCameraBob bob = rig.GetComponent<PlayerCameraBob>();
                Stand(rig, 2.5f, 0f);
                yield return Until(() => rig.Grab.IsHolding, 6f);
                Assert.IsTrue(rig.Grab.IsHolding, "the oni grabbed");
                float most = 0f;
                float start = Time.time;
                while (Time.time - start < 0.5f)
                {
                    Vector3 e = bob.Pivot.localEulerAngles;
                    most = Mathf.Max(most, Mathf.Abs(Mathf.DeltaAngle(0f, e.x)), Mathf.Abs(Mathf.DeltaAngle(0f, e.z)));
                    yield return null;
                }

                Assert.Greater(most, 3f, "the view shook (peak " + most.ToString("0.00") + " deg, reduce " + PlayerCameraBob.ReduceMotion + ")");
            }
            finally
            {
                PlayerCameraBob.Enabled = was;
            }
        }

        /// <summary>Playtest 2026-10-29 (second time): the shake still was not felt. Being held must keep trembling, not only jolt once.</summary>
        [UnityTest]
        public IEnumerator BeingHeldKeepsTheViewTrembling()
        {
            yield return Arena();
            bool was = PlayerCameraBob.Enabled;
            PlayerCameraBob.Enabled = true;
            try
            {
                PlayerCameraBob bob = rig.GetComponent<PlayerCameraBob>();
                oni.enabled = false;
                yield return Seconds(0.2f);
                oni.enabled = true;
                Assert.IsTrue(rig.Grab.Begin(oni, 0f));
                yield return Seconds(1.0f);
                Assert.IsTrue(rig.Grab.IsHolding);
                float lo = 999f, hi = -999f;
                float start = Time.time;
                while (Time.time - start < 0.5f)
                {
                    float roll = Mathf.DeltaAngle(0f, bob.Pivot.localEulerAngles.z);
                    lo = Mathf.Min(lo, roll);
                    hi = Mathf.Max(hi, roll);
                    yield return null;
                }

                Assert.Greater(hi - lo, 1f, "still trembling a second into the hold (range " + (hi - lo).ToString("0.00") + " deg)");
            }
            finally
            {
                PlayerCameraBob.Enabled = was;
            }
        }
    }
}
