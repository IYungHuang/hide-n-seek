using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Playtest 2026-10-29: players could not tell whether their push did anything. Gaining ground is heard; pushing wrong is silent.</summary>
    public class GrabFeedbackPlayTests : GrabArenaTests
    {
        [UnityTest]
        public IEnumerator PushingAwayIsHeard()
        {
            yield return Arena();
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            input.Current.MoveY = -1f;
            yield return Seconds(0.8f);
            Assert.Greater(rig.Grab.EffortCues, 0, "a push that gains ground makes a sound");
        }

        [UnityTest]
        public IEnumerator PushingTowardTheOniIsSilent()
        {
            yield return Arena();
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            yield return Seconds(0.8f);
            Assert.AreEqual(0, rig.Grab.EffortCues, "pushing into the oni gains nothing, so nothing is heard");
        }

        [UnityTest]
        public IEnumerator ARestedPlayerWalkingAwayGetsFree()
        {
            yield return Arena();
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            input.Current.MoveY = -1f;
            yield return Until(() => !rig.Grab.IsBusy, 2.7f);
            Assert.IsFalse(rig.Grab.IsKnockedDown, "walked free without sprinting");
            Assert.IsFalse(rig.Grab.IsBusy);
        }
    }
}
