using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class GrabNoisePlayTests : GrabArenaTests
    {
        /// <summary>A second oni <paramref name="metres"/> from the struggle, facing away from it so it cannot see anything.</summary>
        private OniController PlaceListener(float metres)
        {
            OniController other = null;
            foreach (OniController candidate in Object.FindObjectsOfType<OniController>())
            {
                if (candidate != oni)
                {
                    other = candidate;
                    break;
                }
            }

            Assert.NotNull(other, "a second oni exists");
            // Forget whatever it noticed while the arena was set up: only the struggle may alert it.
            other.ResetOni();
            other.enabled = true;
            Vector3 centre = rig.transform.position;
            for (int angle = 0; angle < 360; angle += 45)
            {
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                Vector3 spot = new Vector3(centre.x, other.transform.position.y, centre.z) + dir * metres;
                Room room = game.Map.Nearest(spot);
                if (Vector3.Distance(new Vector3(room.Center.x, 0f, room.Center.z), new Vector3(spot.x, 0f, spot.z)) < 5f)
                {
                    other.transform.position = spot;
                    other.transform.rotation = Quaternion.LookRotation(dir);
                    Physics.SyncTransforms();
                    return other;
                }
            }

            // The maze is random: a run without an open room centre at this range proves nothing either way.
            Assert.Inconclusive("no open spot " + metres + " m away in this maze");
            return other;
        }

        private static bool IsAlert(OniController o) => o.LastIntent.State == OniState.Chase || o.LastIntent.State == OniState.Investigate;

        [UnityTest]
        public IEnumerator ASecondOniHearsAStruggleWithinTwelveMeters()
        {
            yield return Arena(1, true);
            foreach (OniController o in Object.FindObjectsOfType<OniController>())
            {
                if (o != oni)
                {
                    o.enabled = false;
                }
            }

            // Let the landing noise of the arena teleport die away first.
            oni.enabled = false;
            yield return Seconds(1f);
            OniController listener = PlaceListener(10f);
            yield return Seconds(0.2f);
            Assert.IsFalse(IsAlert(listener), "calm before the grab");
            oni.enabled = true;
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            yield return Until(() => IsAlert(listener), 2f);
            Assert.IsTrue(IsAlert(listener), "heard the struggle from 10 m");
        }

        [UnityTest]
        public IEnumerator AStruggleIsNotHeardFromFarAway()
        {
            yield return Arena(1, true);
            foreach (OniController o in Object.FindObjectsOfType<OniController>())
            {
                if (o != oni)
                {
                    o.enabled = false;
                }
            }

            // Let the landing noise of the arena teleport die away first.
            oni.enabled = false;
            yield return Seconds(1f);
            OniController listener = PlaceListener(20f);
            yield return Seconds(0.2f);
            Assert.IsFalse(IsAlert(listener), "calm before the grab");
            oni.enabled = true;
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            yield return Seconds(1.5f);
            Assert.IsFalse(IsAlert(listener), "20 m is out of earshot");
        }

        /// <summary>Past 12 m but inside the 16 m a sprint carries: the struggle's own noise must not reach it.</summary>
        [UnityTest]
        public IEnumerator AStruggleIsNotHeardAtFourteenMeters()
        {
            yield return Arena(1, true);
            foreach (OniController o in Object.FindObjectsOfType<OniController>())
            {
                if (o != oni)
                {
                    o.enabled = false;
                }
            }

            // Let the landing noise of the arena teleport die away first.
            oni.enabled = false;
            yield return Seconds(1f);
            OniController listener = PlaceListener(14f);
            yield return Seconds(0.2f);
            Assert.IsFalse(IsAlert(listener), "calm before the grab");
            oni.enabled = true;
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            // Short wait: the listener keeps patrolling, and given long enough it walks inside 12 m on its own.
            yield return Seconds(0.5f);
            Assert.Greater(Vector3.Distance(listener.transform.position, rig.transform.position), 12.5f, "still out of earshot");
            Assert.IsFalse(IsAlert(listener), "a struggle carries only 12 m");
        }

        [UnityTest]
        public IEnumerator ASecondOniCannotGrabRightAfterAnEscape()
        {
            yield return Arena(1, true);
            OniController second = null;
            foreach (OniController o in Object.FindObjectsOfType<OniController>())
            {
                if (o != oni)
                {
                    if (second == null) second = o; else o.enabled = false;
                }
            }

            second.enabled = false;
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            input.Current.MoveY = -1f;
            input.Current.Sprint = true;
            yield return Until(() => !rig.Grab.IsBusy, 2.6f);
            Assert.IsFalse(rig.Grab.IsBusy, "got free");
            input.Current = default;
            oni.enabled = false;

            Assert.IsFalse(rig.Grab.CanBeGrabbed);
            Assert.IsFalse(rig.Grab.Begin(second, 0f), "no new grab in the first second");
            second.MoveTo(rig.transform.position + new Vector3(0.8f, 0.9f, 0f));
            second.transform.rotation = Quaternion.LookRotation(Vector3.left);
            Physics.SyncTransforms();
            second.enabled = true;
            yield return Seconds(0.8f);
            Assert.IsFalse(rig.Grab.IsBusy, "only grazes while the guard runs");
            yield return Until(() => rig.Grab.IsBusy, 2.0f);
            Assert.IsTrue(rig.Grab.IsBusy, "after the guard the second oni grabs");
            Assert.AreSame(second, rig.Grab.GrabbedBy);
        }

        [UnityTest]
        public IEnumerator TheGrabbingOniIgnoresTheStruggleNoiseOfItsOwnHold()
        {
            yield return Arena();
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            yield return Seconds(1.0f);
            Assert.IsTrue(oni.IsGrabbing);
            Assert.IsTrue(rig.Grab.IsHolding || rig.Grab.IsKnockedDown);
            Assert.AreSame(rig, oni.Holding);
        }
    }
}
