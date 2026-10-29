using System.Collections;
using HideNSeek.Core;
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

        /// <summary>Playtest CSV 2026-10-29: 11 grabs, 0 escapes. A chased player at 30 % stamina who sprints the right way gets free.</summary>
        [UnityTest]
        public IEnumerator AChasedPlayerSprintingAwayGetsFree()
        {
            yield return Arena();
            rig.Stamina.EnsurePool().Drain(70f);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            input.Current.MoveY = -1f;
            input.Current.Sprint = true;
            yield return Until(() => !rig.Grab.IsBusy, 2.7f);
            Assert.IsFalse(rig.Grab.IsKnockedDown, "broke free on adrenaline");
            Assert.IsFalse(rig.Grab.IsBusy);
        }

        [UnityTest]
        public IEnumerator ASpentPlayerWalkingIsKnockedDown()
        {
            yield return Arena();
            rig.Stamina.EnsurePool().Drain(100f);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            input.Current.MoveY = -1f;
            yield return Until(() => rig.Grab.IsKnockedDown || !rig.Grab.IsBusy, 2.7f);
            // Spent at the grab: the knockdown is a failure (「被抓時太累」), so the player may already be out.
            Assert.IsTrue(rig.Grab.IsKnockedDown || !rig.IsActive, "too spent to walk free");
        }

        /// <summary>Playtest CSV: ten grazes in 14 s after throws. A throwing oni touches nobody for a second.</summary>
        [UnityTest]
        public IEnumerator AThrowLeavesTheOniUnableToTouchForASecond()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Stalker);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            yield return Until(() => !rig.Grab.IsBusy, 3f);
            Assert.IsTrue(rig.Grab.LastFlung, "the light oni threw the player");
            int hp = rig.Health.CurrentHealth;
            Stand(rig, 0.9f, 0f);
            yield return Seconds(0.8f);
            Assert.AreEqual(hp, rig.Health.CurrentHealth, "no graze while it steadies itself");
        }

        /// <summary>Playtest 2026-10-29: the drag tell was a half-second growl and nothing to see.</summary>
        [UnityTest]
        public IEnumerator ADragTellLastsASecondAndCanBeSeen()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Stalker);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            yield return Seconds(0.6f);
            Assert.IsTrue(rig.Grab.Struggle.IsDragTell, "still telling at 0.6 s");
            Assert.IsTrue(oni.Hunched, "the oni bends low to haul");
            Assert.Less(oni.CurrentHeight, oni.Body.Height - 0.1f, "and it shows in its height");
            Assert.Less(UnityEngine.Time.time - rig.Controller.ScaredAt, 1f, "the growl startles the player");
            yield return Seconds(0.6f);
            Assert.IsFalse(oni.Hunched, "up again once the haul starts");
        }

        [UnityTest]
        public IEnumerator AFrightSlowsTheLegsBriefly()
        {
            yield return Arena();
            oni.enabled = false;
            rig.Controller.Scare(1f);
            Assert.IsTrue(rig.Controller.IsStaggered);
            yield return Seconds(0.7f);
            Assert.IsFalse(rig.Controller.IsStaggered, "the fright passes");
            rig.Controller.Scare(0f);
            Assert.IsFalse(rig.Controller.IsStaggered, "a scream out of range does nothing");
        }
    }
}
