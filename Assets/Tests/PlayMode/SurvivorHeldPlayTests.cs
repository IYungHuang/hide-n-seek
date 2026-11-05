using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>The survivor's whole body while an oni holds it: the yank, the struggle, the drag and the collapse.</summary>
    public class SurvivorHeldPlayTests : GrabArenaTests
    {
        private PlayerRig rig;
        private OniController oni;
        private Animator body;

        private IEnumerator Grab(int which)
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            yield return Load(1);
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxGame game = GrayboxGame.Instance;
            game.Run.MarkGrabbed();
            rig = game.Players[0];
            rig.Pressure.SetSafeSeconds(100000f);
            rig.Controller.InputSource = new ScriptedPlayerInput();
            body = rig.GetComponentInChildren<PlayerBodyView>().GetComponent<Animator>();
            oni = game.Onis[which];
            foreach (OniController each in game.Onis)
            {
                each.gameObject.SetActive(each == oni);
            }

            Room room = game.Map.Nearest(rig.Controller.PhysicalPosition);
            rig.Controller.MoveTo(room.Center);
            oni.MoveTo(room.Center + new Vector3(1.2f, oni.Body.Height * 0.5f + 0.05f, 0f));
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
        }

        private bool InState(string name) => body.GetCurrentAnimatorStateInfo(0).IsName(name);

        private float LowerFootAboveFloor()
        {
            float floor = rig.Controller.PhysicalPosition.y;
            return Mathf.Min(body.GetBoneTransform(HumanBodyBones.LeftFoot).position.y, body.GetBoneTransform(HumanBodyBones.RightFoot).position.y) - floor;
        }

        [UnityTest]
        public IEnumerator AGrabYanksThenTheBodyStrugglesLeaningBackWithItsFeetDown()
        {
            yield return Grab(0);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            float begun = Time.time;
            while (!InState("HeldYank") && Time.time - begun < PlayerGrab.HandOnLatestSeconds + 0.2f)
            {
                yield return null;
            }

            Assert.IsTrue(InState("HeldYank"), "the yank plays first");
            yield return new WaitForSeconds(0.9f);
            Assert.IsTrue(InState("HeldStruggle"), "then the struggle");
            yield return new WaitForEndOfFrameOrLate();
            float foot = LowerFootAboveFloor();
            Assert.Less(Mathf.Abs(foot - 0.1f), 0.25f, "the feet stay on the floor as the knees bend");
            Vector3 hips = body.GetBoneTransform(HumanBodyBones.Hips).position;
            Vector3 neck = body.GetBoneTransform(HumanBodyBones.Neck).position;
            Vector3 toOni = oni.PhysicalPosition - rig.Controller.PhysicalPosition;
            toOni.y = 0f;
            Assert.Less(Vector3.Dot(neck - hips, toOni.normalized), 0.05f, "the trunk does not lean into the oni");
        }

        private IEnumerator GrabFrom(bool behind)
        {
            yield return Grab(0);
            Vector3 toOni = oni.PhysicalPosition - rig.Controller.PhysicalPosition;
            toOni.y = 0f;
            rig.Controller.FaceToward(behind ? -toOni : toOni);
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
        }

        [UnityTest]
        public IEnumerator TakenFromBehindTheHandsGoToTheThroatNotOutAhead()
        {
            yield return GrabFrom(true);
            Assert.IsTrue(rig.Grab.FromBehind);
            yield return new WaitForSeconds(1.2f);
            yield return new WaitForEndOfFrameOrLate();
            Assert.AreEqual(PlayerBodyView.HandMode.None, rig.BodyView.Mode, "nothing ahead to push");
            Vector3 neck = body.GetBoneTransform(HumanBodyBones.Neck).position;
            Assert.Less(Vector3.Distance(body.GetBoneTransform(HumanBodyBones.RightHand).position, neck), 0.35f, "the right hand at the throat");
            Assert.Less(Vector3.Distance(body.GetBoneTransform(HumanBodyBones.LeftHand).position, neck), 0.35f, "the left hand at the throat");
        }

        [UnityTest]
        public IEnumerator TakenFromInFrontTheHandsPush()
        {
            yield return GrabFrom(false);
            Assert.IsFalse(rig.Grab.FromBehind);
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(PlayerBodyView.HandMode.Push, rig.BodyView.Mode);
        }

        [UnityTest]
        public IEnumerator TurningTheHeadMidStruggleDoesNotChangeWhichGrabItIs()
        {
            yield return GrabFrom(true);
            yield return new WaitForSeconds(0.2f);
            rig.Controller.FaceToward(oni.PhysicalPosition - rig.Controller.PhysicalPosition);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(rig.Grab.FromBehind);
        }

        [UnityTest]
        public IEnumerator TheBodyDoesNotReactBeforeTheHandArrives([Values(0, 1)] int which, [Values(false, true)] bool behind)
        {
            yield return Grab(which);
            Vector3 room = rig.Controller.PhysicalPosition;
            Vector3 toOni = oni.PhysicalPosition - room;
            toOni.y = 0f;
            toOni.Normalize();
            oni.MoveTo(new Vector3(room.x, oni.PhysicalPosition.y, room.z) + toOni * 1f);
            rig.Controller.FaceToward(behind ? -toOni : toOni);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            float begun = Time.time;
            while (!InState("HeldYank") && Time.time - begun < 1f)
            {
                yield return null;
            }

            Assert.IsTrue(InState("HeldYank"), "the yank came");
            Vector3 gap = oni.PhysicalPosition - rig.Controller.PhysicalPosition;
            gap.y = 0f;
            Debug.Log($"HANDON {oni.Archetype} behind {behind}: {Time.time - begun:F2} s after the grab, {gap.magnitude:F2} m apart");
            Assert.IsTrue(rig.Grab.HandOn);
            Assert.GreaterOrEqual(Time.time - begun, PlayerGrab.HandOnEarliestSeconds, "not before the oni's arms are up");
        }

        [UnityTest, Explicit]
        public IEnumerator DiagHandsOnTheBody([Values(0, 1)] int which, [Values(false, true)] bool behind)
        {
            yield return Grab(which);
            Vector3 toOni = oni.PhysicalPosition - rig.Controller.PhysicalPosition;
            toOni.y = 0f;
            rig.Controller.FaceToward(behind ? -toOni : toOni);
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            Animator oniBody = oni.GetComponentInChildren<Animator>();
            foreach (float wait in new[] { 0.4f, 0.3f, 0.5f })
            {
                yield return new WaitForSeconds(wait);
                yield return new WaitForEndOfFrameOrLate();
                Transform hand = oniBody.GetBoneTransform(HumanBodyBones.RightHand);
                Transform shoulder = oniBody.GetBoneTransform(HumanBodyBones.RightUpperArm);
                Transform lower = oniBody.GetBoneTransform(HumanBodyBones.RightLowerArm);
                Vector3 neck = body.GetBoneTransform(HumanBodyBones.Neck).position;
                Vector3 chest = body.GetBoneTransform(HumanBodyBones.Chest).position;
                float arm = Vector3.Distance(shoulder.position, lower.position) + Vector3.Distance(lower.position, hand.position);
                Vector3 gap = oni.PhysicalPosition - rig.Controller.PhysicalPosition;
                gap.y = 0f;
                Debug.Log($"HANDDIAG {oni.Archetype} behind {behind} state oniHunched {oni.Hunched} apart {gap.magnitude:F2} hand-neck {Vector3.Distance(hand.position, neck):F2} hand-chest {Vector3.Distance(hand.position, chest):F2} shoulder-neck {Vector3.Distance(shoulder.position, neck):F2} arm {arm:F2} handY {hand.position.y - rig.Controller.PhysicalPosition.y:F2} neckY {neck.y - rig.Controller.PhysicalPosition.y:F2} shoulderY {shoulder.position.y - rig.Controller.PhysicalPosition.y:F2}");
            }
        }

        [UnityTest]
        public IEnumerator AfterAThrowTheOniWalksSlowlyWatchingThenComesBack()
        {
            yield return Grab(1);
            Room here = GrayboxGame.Instance.Map.Nearest(oni.PhysicalPosition);
            Room target = here.Neighbors[0];
            oni.enabled = true;
            oni.LastIntent = new OniIntent { State = OniState.Patrol, NextRoom = RoomMap.ToId(target) };
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            float begun = Time.time;
            while (!oni.IsWatching && Time.time - begun < 4f)
            {
                yield return null;
            }

            Assert.IsTrue(oni.IsWatching, "on its guard after the throw");
            float fastest = 0f;
            float walked = 0f;
            float sightOff = 0f;
            Vector3 last = oni.PhysicalPosition;
            int frames = 0;
            yield return new WaitForSeconds(0.6f);
            while (oni.IsWatching)
            {
                yield return null;
                if (!oni.IsWatching)
                {
                    break;
                }

                Vector3 step = oni.PhysicalPosition - last;
                step.y = 0f;
                walked += step.magnitude;
                last = oni.PhysicalPosition;
                fastest = Mathf.Max(fastest, oni.PlanarVelocity.magnitude);
                Vector3 to = rig.Controller.PhysicalPosition - oni.PhysicalPosition;
                to.y = 0f;
                sightOff = Mathf.Max(sightOff, Vector3.Angle(oni.SightDirection, to));
                frames++;
                Assert.IsFalse(oni.IsGrabbing, "it does not take hold while on its guard");
            }

            Debug.Log($"WATCH walked {walked:F2} m in {frames} frames, fastest {fastest:F2} m/s, sight off by at most {sightOff:F1} deg");
            Assert.Greater(walked, 1f, "it keeps walking");
            Assert.Less(fastest, WatchRules.Speed + 0.3f, "slowly");
            Assert.Less(sightOff, 1f, "its eyes on the body");
            float chaseStart = Time.time;
            while (!rig.Grab.IsHolding && Time.time - chaseStart < 5f)
            {
                yield return null;
            }

            Assert.IsTrue(rig.Grab.IsHolding, "and then it comes back for the body");
        }

        [UnityTest]
        public IEnumerator AfterAKnockdownABreakerGoesOnItsGuardAroundTheBody()
        {
            yield return Grab(0);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            float begun = Time.time;
            while (!rig.Grab.IsKnockedDown && Time.time - begun < 4f)
            {
                yield return null;
            }

            Assert.IsTrue(rig.Grab.IsKnockedDown);
            yield return null;
            Assert.IsTrue(oni.IsWatching, "on its guard");
            Assert.IsFalse(oni.IsGrabbing, "it has let go");
            Vector3 bodyAt = rig.Controller.PhysicalPosition;
            float nearest = float.MaxValue;
            float walked = 0f;
            Vector3 last = oni.PhysicalPosition;
            yield return new WaitForSeconds(0.4f);
            while (oni.IsWatching)
            {
                yield return null;
                if (!oni.IsWatching)
                {
                    break;
                }

                Vector3 gap = oni.PhysicalPosition - rig.Controller.PhysicalPosition;
                gap.y = 0f;
                nearest = Mathf.Min(nearest, gap.magnitude);
                walked += Vector3.Distance(oni.PhysicalPosition, last);
                last = oni.PhysicalPosition;
                Assert.IsFalse(oni.IsStunned, "no stun on top");
            }

            Debug.Log($"WATCHBREAKER walked {walked:F2} m, nearest {nearest:F2} m, body pushed {Vector3.Distance(rig.Controller.PhysicalPosition, bodyAt):F2} m");
            Assert.Greater(walked, 0.5f, "it walks");
            Assert.IsFalse(rig.Grab.IsBusy, "the body is up by the end of it");
        }

        [UnityTest]
        public IEnumerator AnOniRunningFlatOutSeesANarrowerConeThanWalking()
        {
            yield return Grab(0);
            oni.enabled = true;
            Assert.AreEqual(oni.Tuning.VisionHalfAngleDegrees, oni.VisionHalfAngle, 1e-3f, "at a stand, the full width");
            oni.ScriptedPress = Vector3.right * oni.ChaseSpeed;
            float widest = oni.VisionHalfAngle;
            float narrowest = widest;
            float until = Time.time + 1.5f;
            while (Time.time < until)
            {
                yield return null;
                narrowest = Mathf.Min(narrowest, oni.VisionHalfAngle);
            }

            oni.ScriptedPress = null;
            Assert.Less(narrowest, widest * 0.9f, "narrower at speed");
            Assert.GreaterOrEqual(narrowest, oni.Tuning.VisionHalfAngleDegrees * VisionRules.AtFullSpeed - 1e-3f, "by a fifth at most");
        }

        [UnityTest]
        public IEnumerator LetGoTheBodyWalksAgain()
        {
            yield return Grab(0);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            yield return new WaitForSeconds(0.4f);
            rig.Grab.Clear();
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(InState("Locomotion"));
        }

        private IEnumerator Drag(bool facingTheWay)
        {
            yield return Grab(1);
            Room here = GrayboxGame.Instance.Map.Nearest(oni.PhysicalPosition);
            Room target = here.Neighbors[0];
            oni.LastIntent = new OniIntent { State = OniState.Patrol, NextRoom = RoomMap.ToId(target) };
            Vector3 way = target.Center - here.Center;
            way.y = 0f;
            rig.Controller.FaceToward(facingTheWay ? way : -way);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
        }

        private IEnumerator SeesDrag(string stumble, string loop)
        {
            bool sawStumble = false;
            bool sawLoop = false;
            float highest = 0f;
            float until = Time.time + 2.4f;
            while (Time.time < until && rig.Grab.IsHolding)
            {
                yield return null;
                sawStumble |= InState(stumble);
                sawLoop |= InState(loop);
                if (InState(loop))
                {
                    highest = Mathf.Max(highest, LowerFootAboveFloor());
                }
            }

            Debug.Log($"DRAGFOOT {loop} lower ankle at most {highest:F3} m above the floor");

            Assert.IsTrue(sawStumble, "the first stumble");
            Assert.IsTrue(sawLoop, "then the dragged loop");
        }

        [UnityTest]
        public IEnumerator DraggedTheWayItFacesTheBodyStumblesForward()
        {
            yield return Drag(true);
            yield return SeesDrag("DragStumbleForward", "DraggedForward");
        }

        [UnityTest]
        public IEnumerator DraggedTheWayBehindItTheBodyStumblesBack()
        {
            yield return Drag(false);
            yield return SeesDrag("DragStumbleBack", "DraggedBack");
        }

        [UnityTest]
        public IEnumerator AFailedGrabLeavesTheBodyCollapsingUntilTheRoundResets()
        {
            yield return Grab(0);
            rig.Health.TakeDamage(rig.Health.CurrentHealth - 10, "test");
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            float until = Time.time + 4f;
            while (rig.IsActive && Time.time < until)
            {
                yield return null;
            }

            Assert.IsFalse(rig.IsActive, "the grab ended the run");
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(rig.BodyView.gameObject.activeSelf, "the body stays");
            Assert.IsTrue(InState("HeldCollapse"), "and collapses");
            GrayboxGame.Instance.ResetRound();
            yield return new WaitForSeconds(0.2f);
            Assert.IsTrue(InState("Locomotion"));
        }

        /// <summary>Waits past the frame's LateUpdates, where the body is where it shows (a coroutine resumes before them).</summary>
        private sealed class WaitForEndOfFrameOrLate : CustomYieldInstruction
        {
            private readonly int frame = Time.frameCount;

            public override bool keepWaiting => Time.frameCount < frame + 2;
        }
    }
}
