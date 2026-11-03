using HideNSeek.Core;
using HideNSeek.EditorTools;
using NUnit.Framework;
using UnityEditor.Animations;
using UnityEngine;

namespace HideNSeek.Tests.EditMode
{
    /// <summary>The heavy oni's locomotion follows what the body does (D-061, the user's picks of 2026-11-02).</summary>
    [TestFixture]
    public class OniLocomotionTests
    {
        [Test]
        public void TheClipSpeedsInCoreAreTheOnesMeasuredFromTheClips()
        {
            OniClipSpeeds m = OniLocomotionMeasure.Measure();
            Assert.AreEqual(m.Walk, OniLocomotion.WalkSpeed, 0.01f, "walk (copy from Hide-N-Seek > Measure Oni Locomotion Speeds)");
            Assert.AreEqual(m.Run, OniLocomotion.RunSpeed, 0.01f, "run");
            Assert.AreEqual(m.SideStepRight, OniLocomotion.SideStepSpeed, 0.01f, "side step");
            // The narrowed side step reads 0.064 forward against 0.134 sideways; by foot it ranges 0.03 to 0.10 (band 1 to 3 cm: 0.05 to 0.07).
            Assert.AreEqual(0f, m.SideStepForward, 0.1f, "the side step goes sideways only, within the method's foot-to-foot spread");
            Assert.AreEqual(-m.WalkBack, OniLocomotion.WalkBackSpeed, 0.01f, "walk back");
            Assert.AreEqual(-m.RunBack, OniLocomotion.RunBackSpeed, 0.01f, "run back");
        }

        [Test]
        public void TheStalkersClipSpeedsAreTheOnesMeasuredOnItsModel()
        {
            OniClipSpeeds m = OniLocomotionMeasure.MeasureStalker();
            Assert.AreEqual(m.Walk, OniLocomotion.StalkerWalkSpeed, 0.01f, "walk (copy from Hide-N-Seek > Measure Oni Locomotion Speeds)");
            Assert.AreEqual(m.Run, OniLocomotion.StalkerRunSpeed, 0.01f, "run");
            Assert.AreEqual(m.SideStepRight, OniLocomotion.StalkerSideStepSpeed, 0.01f, "side step");
            Assert.AreEqual(-m.WalkBack, OniLocomotion.StalkerWalkBackSpeed, 0.01f, "walk back");
            Assert.AreEqual(-m.RunBack, OniLocomotion.StalkerRunBackSpeed, 0.01f, "run back");
        }

        [Test]
        public void MovingBackwardsPlaysTheBackwardWalkAndRun()
        {
            AssertBack(OniLocomotion.Mix(0f, -OniLocomotion.WalkBackSpeed / 2f), 0.5f, 0.5f, 0f, "half the backward walk");
            AssertBack(OniLocomotion.Mix(0f, -OniLocomotion.WalkBackSpeed), 0f, 1f, 0f, "the backward walk");
            float mid = (OniLocomotion.WalkBackSpeed + OniLocomotion.RunBackSpeed) / 2f;
            AssertBack(OniLocomotion.Mix(0f, -mid), 0f, 0.5f, 0.5f, "between walk and run backwards");
            AssertBack(OniLocomotion.Mix(0f, -2f * OniLocomotion.RunBackSpeed), 0f, 0f, 1f, "faster than the backward run");
            Assert.AreEqual(1f, OniLocomotion.PlaybackRate(0f, -OniLocomotion.WalkBackSpeed), 1e-4f, "the backward walk at its own speed plays at rate 1");

            // Backwards and a little sideways: the backward gait keeps cos^2, the side step sin^2, no forward clip.
            OniLocomotion.Weights w = OniLocomotion.Mix(0.3f, -1f);
            Assert.AreEqual(0f, w.Walk + w.Run, 1e-6f);
            Assert.AreEqual(1f, w.Sum, 1e-4f);
            Assert.Greater(w.SideRight, 0f);
        }

        private static void AssertBack(OniLocomotion.Weights w, float idle, float walkBack, float runBack, string what)
        {
            Assert.AreEqual(idle, w.Idle, 1e-4f, what + ": idle");
            Assert.AreEqual(walkBack, w.WalkBack, 1e-4f, what + ": walk back");
            Assert.AreEqual(runBack, w.RunBack, 1e-4f, what + ": run back");
            Assert.AreEqual(0f, w.Walk + w.Run + w.SideRight + w.SideLeft, 1e-6f, what + ": nothing forward or sideways");
            Assert.AreEqual(1f, w.Sum, 1e-4f, what + ": sum");
        }

        [Test]
        public void AnimatorHasTheDirectBlendWithOneWeightPerClip()
        {
            var controller = UnityEditor.AssetDatabase.LoadAssetAtPath<AnimatorController>(
                CharacterPipeline.AnimDir + "/HeavyOni_Animator.controller");
            Assert.IsNotNull(controller);
            BlendTree tree = null;
            foreach (ChildAnimatorState state in controller.layers[0].stateMachine.states)
            {
                if (state.state.name == "Locomotion")
                {
                    tree = state.state.motion as BlendTree;
                }
            }

            Assert.IsNotNull(tree, "Locomotion is a blend tree");
            Assert.AreEqual(BlendTreeType.Direct, tree.blendType);
            Assert.AreEqual(OniLocomotion.Clips.Length, tree.children.Length);
            foreach (OniLocomotion.ClipVelocity point in OniLocomotion.Clips)
            {
                bool found = false;
                foreach (ChildMotion child in tree.children)
                {
                    if (child.motion != null && child.motion.name == point.Clip)
                    {
                        found = true;
                        Assert.AreEqual(point.Parameter, child.directBlendParameter, point.Clip + " weight parameter");
                    }
                }

                Assert.IsTrue(found, point.Clip + " is in the blend");
                bool parameter = false;
                foreach (AnimatorControllerParameter p in controller.parameters)
                {
                    parameter |= p.name == point.Parameter && p.type == AnimatorControllerParameterType.Float;
                }

                Assert.IsTrue(parameter, point.Parameter + " is a float parameter");
            }
        }

        [Test]
        public void TheMirroredSideStepIsTheSameTakeThroughHumanoidMirror()
        {
            var importer = UnityEditor.AssetImporter.GetAtPath(CharacterPipeline.AnimDir + "/HeavyOni_SideStep.fbx") as UnityEditor.ModelImporter;
            Assert.IsNotNull(importer);
            Assert.AreEqual(UnityEditor.ModelImporterAnimationType.Human, importer.animationType);
            bool right = false, left = false;
            foreach (UnityEditor.ModelImporterClipAnimation clip in importer.clipAnimations)
            {
                Assert.IsTrue(clip.loopTime, clip.name + " loops");
                Assert.IsFalse(clip.lockRootPositionXZ, clip.name + " has no baked travel");
                if (clip.name == OniLocomotion.SideStepRightClip) { right = true; Assert.IsFalse(clip.mirror); }
                if (clip.name == OniLocomotion.SideStepLeftClip) { left = true; Assert.IsTrue(clip.mirror); }
            }

            Assert.IsTrue(right && left);
            var avatar = UnityEditor.AssetDatabase.LoadAssetAtPath<Avatar>(CharacterPipeline.AnimDir + "/HeavyOni_SideStep.fbx");
            Assert.IsTrue(avatar != null && avatar.isValid && avatar.isHuman, "the mixamorig names map to a valid humanoid avatar");
        }

        private static void AssertWeights(OniLocomotion.Weights w, float idle, float walk, float run, float right, float left, string what)
        {
            Assert.AreEqual(idle, w.Idle, 1e-4f, what + " idle");
            Assert.AreEqual(walk, w.Walk, 1e-4f, what + " walk");
            Assert.AreEqual(run, w.Run, 1e-4f, what + " run");
            Assert.AreEqual(right, w.SideRight, 1e-4f, what + " side right");
            Assert.AreEqual(left, w.SideLeft, 1e-4f, what + " side left");
            Assert.AreEqual(1f, w.Sum, 1e-4f, what + " sum");
        }

        [Test]
        public void StraightAheadTheForwardGaitGoesIdleWalkRunBySpeed()
        {
            AssertWeights(OniLocomotion.Mix(0f, 0f), 1f, 0f, 0f, 0f, 0f, "still");
            AssertWeights(OniLocomotion.Mix(0f, OniLocomotion.WalkSpeed / 2f), 0.5f, 0.5f, 0f, 0f, 0f, "half the walk");
            AssertWeights(OniLocomotion.Mix(0f, OniLocomotion.WalkSpeed), 0f, 1f, 0f, 0f, 0f, "the walk");
            float mid = (OniLocomotion.WalkSpeed + OniLocomotion.RunSpeed) / 2f;
            AssertWeights(OniLocomotion.Mix(0f, mid), 0f, 0.5f, 0.5f, 0f, 0f, "between walk and run");
            AssertWeights(OniLocomotion.Mix(0f, OniLocomotion.RunSpeed), 0f, 0f, 1f, 0f, 0f, "the run");
            AssertWeights(OniLocomotion.Mix(0f, 2f * OniLocomotion.RunSpeed), 0f, 0f, 1f, 0f, 0f, "faster than the run");
        }

        [Test]
        public void SidewaysTheSideStepGoesIdleToFullByItsOwnSpeedAndMirrors()
        {
            float half = OniLocomotion.SideStepSpeed / 2f;
            AssertWeights(OniLocomotion.Mix(half, 0f), 0.5f, 0f, 0f, 0.5f, 0f, "half the side step to the right");
            AssertWeights(OniLocomotion.Mix(-half, 0f), 0.5f, 0f, 0f, 0f, 0.5f, "to the left");
            AssertWeights(OniLocomotion.Mix(1f, 0f), 0f, 0f, 0f, 1f, 0f, "faster than the side step");
        }

        [Test]
        public void ADiagonalWalkStillWalksTheSharesAreCosAndSinSquared()
        {
            // 30 degrees off the facing at 1.2 m/s: forward share 0.75, side share 0.25.
            float theta = 30f * Mathf.Deg2Rad;
            float speed = 1.2f;
            float right = speed * Mathf.Sin(theta);
            float forward = speed * Mathf.Cos(theta);
            Assert.AreEqual(0.75f, OniLocomotion.ForwardShare(right, forward), 1e-5f);
            Assert.AreEqual(0.25f, OniLocomotion.SideShare(right, forward), 1e-5f);
            float walk = speed / OniLocomotion.WalkSpeed;
            AssertWeights(OniLocomotion.Mix(right, forward), 0.75f * (1f - walk), 0.75f * walk, 0f, 0.25f, 0f, "30 degrees at 1.2 m/s");

            // A Breaker walking at 1.16 m/s that gains 0.15 m/s sideways (7 degrees): the side step is a sliver (about 1.7 %).
            Assert.Less(OniLocomotion.Mix(0.15f, 1.16f).SideRight, 0.02f);
        }

        [Test]
        public void TheSharesAreSymmetricAboutTheFacingAndSumToOne()
        {
            for (float deg = 0f; deg <= 180f; deg += 15f)
            {
                float t = deg * Mathf.Deg2Rad;
                float r = 2f * Mathf.Sin(t), f = 2f * Mathf.Cos(t);
                Assert.AreEqual(1f, OniLocomotion.ForwardShare(r, f) + OniLocomotion.SideShare(r, f), 1e-5f);
                Assert.AreEqual(Mathf.Cos(t) * Mathf.Cos(t), OniLocomotion.ForwardShare(r, f), 1e-5f);
                var mirrored = OniLocomotion.Mix(-r, f);
                var plain = OniLocomotion.Mix(r, f);
                Assert.AreEqual(plain.SideRight, mirrored.SideLeft, 1e-5f);
                Assert.AreEqual(plain.Walk, mirrored.Walk, 1e-5f);
                Assert.AreEqual(1f, plain.Sum, 1e-4f);
            }
        }

        [Test]
        public void ARunningBodyPlaysTheRunAtItsOwnSpeed()
        {
            // The mix at (0, run) is the run itself: rate 1. Faster than the run, the rate is the ratio.
            Assert.AreEqual(1f, OniLocomotion.PlaybackRate(0f, OniLocomotion.RunSpeed), 1e-5f);
            Assert.AreEqual(4.5f / OniLocomotion.RunSpeed, OniLocomotion.PlaybackRate(0f, 4.5f), 1e-5f);
        }

        [Test]
        public void InsideTheClipSpeedsGoingStraightTheMixCarriesTheBodysSpeedAndTheRateIsOne()
        {
            foreach (float speed in new[] { 0.01f, 0.3f, 1f, OniLocomotion.WalkSpeed, 2.5f, OniLocomotion.RunSpeed })
            {
                Assert.AreEqual(speed, OniLocomotion.Mix(0f, speed).Velocity.Forward, 1e-4f, "the mix carries " + speed);
                Assert.AreEqual(1f, OniLocomotion.PlaybackRate(0f, speed), 1e-5f, "rate at " + speed);
            }

            Assert.AreEqual(1f, OniLocomotion.PlaybackRate(0f, 0f), "standing");
            Assert.AreEqual(1f, OniLocomotion.PlaybackRate(OniLocomotion.SideStepSpeed, 0f), 1e-5f, "a side step at its own speed");
            Assert.AreEqual(1f, OniLocomotion.PlaybackRate(OniLocomotion.SideStepSpeed / 3f, 0f), 1e-5f);
        }

        [Test]
        public void ASideStepFasterThanItsClipPlaysFasterByTheRatio()
        {
            Assert.AreEqual(0.5f / OniLocomotion.SideStepSpeed, OniLocomotion.PlaybackRate(0.5f, 0f), 1e-4f);
        }

        [Test]
        public void ADiagonalWalksRateIsTheBodysSpeedOverWhatTheMixCarries()
        {
            // The rate is derived, not tuned: speed / |ground velocity the weights add up to|.
            float theta = 30f * Mathf.Deg2Rad;
            float r = 1.2f * Mathf.Sin(theta), f = 1.2f * Mathf.Cos(theta);
            var carried = OniLocomotion.Mix(r, f).Velocity;
            float expected = 1.2f / Mathf.Sqrt(carried.Right * carried.Right + carried.Forward * carried.Forward);
            Assert.AreEqual(expected, OniLocomotion.PlaybackRate(r, f), 1e-4f);
            Assert.GreaterOrEqual(OniLocomotion.PlaybackRate(r, f), 1f);
        }

        [Test]
        public void SideSteppingMeansTheSideShareIsTheLarger()
        {
            Assert.IsTrue(OniLocomotion.IsSideStepping(1f, 0.5f));
            Assert.IsTrue(OniLocomotion.IsSideStepping(-1f, 0.5f));
            Assert.IsFalse(OniLocomotion.IsSideStepping(0.5f, 1f));
            Assert.IsFalse(OniLocomotion.IsSideStepping(0.5f, -1f), "backwards is not a side step");
            Assert.IsFalse(OniLocomotion.IsSideStepping(0f, 0f));
            Assert.IsFalse(OniLocomotion.IsSideStepping(1f, 1f), "45 degrees: equal shares are not more");
            Assert.IsTrue(OniLocomotion.IsSideStepping(1f, 0.99f));
            Assert.IsTrue(OniLocomotion.IsSideStepping(1f, 0.9f) == (OniLocomotion.SideShare(1f, 0.9f) > OniLocomotion.ForwardShare(1f, 0.9f)));
        }

        [Test]
        public void EveryClipOfTheBlendHasAVelocity()
        {
            foreach (OniLocomotion.ClipVelocity point in OniLocomotion.Clips)
            {
                Assert.IsTrue(OniLocomotion.TryVelocityOf(point.Clip, out float right, out float forward));
                Assert.AreEqual(point.Right, right);
                Assert.AreEqual(point.Forward, forward);
            }

            Assert.IsFalse(OniLocomotion.TryVelocityOf("HeavyOni_Roar", out _, out _));
        }
    }
}
