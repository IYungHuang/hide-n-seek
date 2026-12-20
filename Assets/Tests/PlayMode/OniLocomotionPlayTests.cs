using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// The heavy oni's legs play what its body does (D-061, the user's picks of 2026-11-02): a direct blend whose weights come from the
    /// angle of the body's travel against its facing (cos^2 forward gait, sin^2 side step, amplitude by speed), the measured ground speeds of the clips (<see cref="OniLocomotion"/>), playback faster than the run only
    /// when the body is; and its sight follows the way it travels while it steps sideways.
    /// </summary>
    public class OniLocomotionPlayTests : GrabArenaTests
    {
        private Animator animator;
        private HeavyOniCharacterView view;
        private readonly List<AnimatorClipInfo> infos = new List<AnimatorClipInfo>();
        private Vector3 facing = Vector3.forward;

        [TearDown]
        public void LocomotionTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.InteriorStructuresEnabled = true;
            GrayboxBootstrap.RoomArchetypesEnabled = true;
        }

        private IEnumerator HeavyArena(OniArchetype kind = OniArchetype.Standard)
        {
            GrayboxBootstrap.ArchetypesEnabled = kind == OniArchetype.Breaker;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.InteriorStructuresEnabled = false;
            GrayboxBootstrap.RoomArchetypesEnabled = false;
            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            oni = null;
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                if (oni == null && each.Archetype == kind)
                {
                    oni = each;
                }
                else
                {
                    each.gameObject.SetActive(false);
                }
            }

            Assert.IsNotNull(oni, "an oni of " + kind);
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            game.Run.MarkGrabbed();
            view = oni.GetComponentInChildren<HeavyOniCharacterView>();
            if (view == null)
            {
                Assert.Ignore("no heavy oni model in this scene");
            }

            animator = view.GetComponentInChildren<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            oni.HoldOff(600f);
            Teleport(rig.Controller, rig.Controller.transform.position + Vector3.right * 30f);
            Vector3 centre = game.Map.Get(new RoomId(1, 1)).Center;
            facing = Vector3.right;
            oni.transform.rotation = Quaternion.LookRotation(facing);
            oni.MoveTo(centre + Vector3.up * (oni.CurrentHeight * 0.5f + 0.02f));
            Physics.SyncTransforms();
            yield return Press(Vector3.zero, 0f, 0.5f);
        }

        /// <summary>Presses the oni along <paramref name="direction"/> for a while with its facing held (it would turn into its way).</summary>
        private IEnumerator Press(Vector3 direction, float speed, float seconds)
        {
            oni.ScriptedFacing = facing;
            oni.ScriptedPress = direction * speed;
            float until = Time.time + seconds;
            while (Time.time < until)
            {
                yield return null;
            }
        }

        /// <summary>The oni's right while its facing is the held one.</summary>
        private Vector3 Right => Vector3.Cross(Vector3.up, facing);

        private float Weight(string clip)
        {
            animator.GetCurrentAnimatorClipInfo(0, infos);
            float w = 0f;
            foreach (AnimatorClipInfo info in infos)
            {
                if (info.clip != null && info.clip.name == clip) w += info.weight;
            }

            return w;
        }

        /// <summary>The velocity the blend's clips add up to now (right, forward) at scale 1.</summary>
        private Vector2 BlendVelocity()
        {
            animator.GetCurrentAnimatorClipInfo(0, infos);
            Vector2 sum = Vector2.zero;
            foreach (AnimatorClipInfo info in infos)
            {
                if (info.clip != null && OniLocomotion.TryVelocityOf(info.clip.name, out float r, out float f))
                {
                    sum += new Vector2(r, f) * info.weight;
                }
            }

            return sum;
        }

        [UnityTest]
        public IEnumerator AStandingOniStandsOnItsFeet()
        {
            yield return HeavyArena();
            yield return Press(Vector3.zero, 0f, 1f);
            Assert.AreEqual(0f, view.LastLocal.x, 0.02f);
            Assert.AreEqual(0f, view.LastLocal.y, 0.02f);
            Assert.Greater(Weight(OniLocomotion.IdleClip), 0.97f, "idle only");
        }

        [UnityTest]
        public IEnumerator ASlowWalkIsTheBodysSpeedNotAFullStride()
        {
            yield return HeavyArena();
            yield return Press(facing, 0.5f, 1.5f);
            float speed = oni.PlanarVelocity.magnitude;
            Assert.AreEqual(0.5f, speed, 0.05f, "setup: the oni walks at 0.5 m/s");
            Assert.AreEqual(speed, view.LastLocal.y, 0.02f, "the view reads the body's forward velocity in m/s");
            Assert.AreEqual(0f, view.LastLocal.x, 0.02f);
            Vector2 blend = BlendVelocity();
            Assert.AreEqual(speed, blend.magnitude, 0.05f * speed, "the clips add up to the body's velocity");
            Assert.Greater(Weight(OniLocomotion.IdleClip), Weight(OniLocomotion.WalkClip), "mostly idle at a third of the walk's speed");
            Assert.AreEqual(1f, animator.GetFloat("LocoRate"), 1e-4f, "inside the clips' speeds the blend is the stride");
        }

        [UnityTest]
        public IEnumerator ASidewaysSlideBlendsTheSideStepNotAForwardWalk()
        {
            yield return HeavyArena();
            yield return Press(Right, OniLocomotion.SideStepSpeed, 1.5f);
            Vector3 local = oni.LocalPlanarVelocity;
            Assert.AreEqual(OniLocomotion.SideStepSpeed, local.x, 0.05f, "setup: the oni slides to its right");
            Assert.AreEqual(0f, local.z, 0.05f);
            Assert.IsTrue(oni.IsSideStepping);
            Assert.AreEqual(local.x, view.LastLocal.x, 0.02f);
            Assert.AreEqual(0f, view.LastLocal.y, 0.05f);
            Assert.Greater(Weight(OniLocomotion.SideStepRightClip), 0.8f, "the right side step plays");
            Assert.Less(Weight(OniLocomotion.WalkClip), 0.05f, "not a forward walk");

            yield return Press(-Right, OniLocomotion.SideStepSpeed, 1.5f);
            Assert.Less(oni.LocalPlanarVelocity.x, -0.6f * OniLocomotion.SideStepSpeed, "setup: now to its left");
            Assert.Greater(Weight(OniLocomotion.SideStepLeftClip), 0.8f, "the mirrored side step plays to the left");
            Assert.Less(Weight(OniLocomotion.SideStepRightClip), 0.1f);
        }

        [UnityTest]
        public IEnumerator AWalkThirtyDegreesOffTheFacingStillWalksAndOnlyALittleSideSteps()
        {
            yield return HeavyArena();
            Vector3 along = (facing * Mathf.Cos(30f * Mathf.Deg2Rad) + Right * Mathf.Sin(30f * Mathf.Deg2Rad));
            yield return Press(along, 1.2f, 2f);
            Vector3 local = oni.LocalPlanarVelocity;
            Assert.AreEqual(30f, Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, 3f, "setup: the body travels 30 degrees off its facing, local " + local);
            Assert.AreEqual(1.2f, oni.PlanarVelocity.magnitude, 0.1f, "setup: at 1.2 m/s");
            Assert.IsFalse(oni.IsSideStepping);
            OniLocomotion.Weights expected = OniLocomotion.Mix(view.LastLocal.x, view.LastLocal.y);
            Assert.AreEqual(expected.Walk, Weight(OniLocomotion.WalkClip), 0.02f, "the walk takes cos^2");
            Assert.AreEqual(expected.SideRight, Weight(OniLocomotion.SideStepRightClip), 0.02f, "the side step takes sin^2");
            Assert.Greater(Weight(OniLocomotion.WalkClip), 2f * Weight(OniLocomotion.SideStepRightClip), "a walk with its heading a little off");
            Assert.AreEqual(OniLocomotion.PlaybackRate(view.LastLocal.x, view.LastLocal.y), animator.GetFloat("LocoRate"), 0.02f);
        }

        [UnityTest]
        public IEnumerator ARunPastTheRunClipsSpeedPlaysFaster()
        {
            yield return HeavyArena();
            oni.MoveTo(oni.PhysicalPosition - facing * 5.5f);
            Physics.SyncTransforms();
            oni.ScriptedFacing = facing;
            oni.ScriptedPress = facing * oni.ChaseSpeed;
            yield return Until(() => oni.LocalPlanarVelocity.z > 1.2f * OniLocomotion.RunSpeed, 6f);
            yield return Seconds(0.2f);
            float speed = oni.LocalPlanarVelocity.z;
            Assert.Greater(speed, OniLocomotion.RunSpeed, "setup: faster than the run clip's ground speed");
            Assert.AreEqual(speed, view.LastLocal.y, 0.02f);
            Assert.AreEqual(speed / OniLocomotion.RunSpeed, animator.GetFloat("LocoRate"), 0.03f, "feet locked: the body's speed over the clip's");
        }

        [UnityTest]
        public IEnumerator AScaledOniReadsItsVelocityAtTheModelsScale()
        {
            yield return HeavyArena(OniArchetype.Breaker);
            yield return Press(facing, oni.PatrolSpeed, 2f);
            float speed = oni.LocalPlanarVelocity.z;
            Assert.AreEqual(speed / OniLooks.For(OniArchetype.Breaker).Scale, view.LastLocal.y, 0.02f,
                "the model is 1.18 times larger, so its clips' feet move 1.18 times as fast");
        }

        // ------------------------------------------------------------------ sight

        private void PlacePlayerRelativeToOni(Vector3 offset)
        {
            Teleport(rig.Controller, oni.PhysicalPosition + offset + Vector3.down * 0.9f);
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator AnOniLooksTheWayItSideStepsAndOtherwiseAheadOfItself()
        {
            yield return HeavyArena();
            yield return Seconds(0.2f);
            PlacePlayerRelativeToOni(Right * 5f);
            Physics.SyncTransforms();

            // Standing: the cone is ahead of the body, the player is 90 degrees off it (the half angle is 60).
            oni.transform.rotation = Quaternion.LookRotation(facing);
            Assert.IsFalse(oni.IsSideStepping);
            Assert.IsFalse(oni.EvaluateSight(rig), "the player is beside a standing oni, outside its cone");

            // Side-stepping toward the player: the body still faces ahead but the cone turns with the travel.
            yield return Press(Right, 1f, 1.0f);
            PlacePlayerRelativeToOni(Right * 5f);
            Assert.IsTrue(oni.IsSideStepping, "setup: the oni moves more sideways than forward");
            Assert.Less(Vector3.Angle(oni.transform.forward, facing), 1f, "the body keeps facing ahead");
            Assert.Greater(Vector3.Dot(oni.PlanarVelocity.normalized, Right), 0.99f, "and travels to its right");
            Assert.Less(Vector3.Angle(oni.SightDirection, oni.PlanarVelocity), 1f, "sight follows the travel");
            Assert.IsTrue(oni.EvaluateSight(rig), "the player ahead of the travel is seen");

            // Side-stepping away from the player: it is behind the cone now.
            yield return Press(-Right, 1f, 1.5f);
            PlacePlayerRelativeToOni(Right * 5f);
            Assert.IsTrue(oni.IsSideStepping);
            Assert.IsFalse(oni.EvaluateSight(rig), "stepping away from the player, the cone looks the other way");

            // Walking forward with a little drift: forward is greater than sideways, so the body's facing rules.
            yield return Press(facing, 1f, 1.0f);
            Assert.IsFalse(oni.IsSideStepping);
            Assert.Less(Vector3.Angle(oni.SightDirection, oni.transform.forward), 0.01f);
        }

        [UnityTest]
        public IEnumerator BelowTheStandingSpeedASidewaysDriftDoesNotTurnTheSight()
        {
            yield return HeavyArena();
            oni.transform.rotation = Quaternion.LookRotation(facing);
            yield return Press(Right, 0.06f, 4f);
            // At a few cm/s the contact jitter makes the direction of the drift itself unsteady (a forward component as large as the
            // pressed sideways one shows up in some runs), so the drift's direction is not asserted: below the standing speed the
            // sight is the facing whatever the drift does, which is what is checked.
            if (!oni.IsSideStepping)
            {
                Debug.Log("sight test: this run drifted mostly forward, local velocity " + oni.LocalPlanarVelocity);
            }

            float speed = oni.PlanarVelocity.magnitude;
            Assert.Greater(speed, 0.04f, "setup: it does move (" + speed.ToString("F3") + " m/s)");
            Assert.Less(speed, HeavyOniCharacterView.StandingSpeed, "setup: below the standing speed");
            Assert.Less(Vector3.Angle(oni.SightDirection, oni.transform.forward), 0.01f, "it looks along its facing");

            // Just above it the travel direction rules again.
            yield return Press(Right, 0.12f, 1.5f);
            Assert.Greater(oni.PlanarVelocity.magnitude, HeavyOniCharacterView.StandingSpeed, "setup: above the standing speed");
            Assert.Less(Vector3.Angle(oni.SightDirection, oni.PlanarVelocity), 1f);
        }
    }
}
