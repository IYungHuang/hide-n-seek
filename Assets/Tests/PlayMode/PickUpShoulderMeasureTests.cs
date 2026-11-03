using System.Collections;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Measurement (explicit): the drawn survivor's shoulders through a pick-up as the game plays the PickUp clip (the Humanoid
    /// retarget leans the trunk less than the clip in Blender), against the body's axis: height above the floor and how far ahead,
    /// sampled every 5 clip frames from the grasp. LiftRules.ShoulderHeight / ShoulderAhead are these numbers.
    /// </summary>
    public class PickUpShoulderMeasureTests : PropArenaTests
    {
        [UnityTest, Explicit, Timeout(120000)]
        public IEnumerator MeasureTheShouldersThroughAPickUp()
        {
            yield return PropArena();
            Time.captureFramerate = 120;
            Vector3 at = InSpawnRoom(-2f, -3f);
            Teleport(rig.Controller, new Vector3(at.x, 0.05f, at.z));
            rig.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            Physics.SyncTransforms();
            SpawnProp(PropKind.SmallCrate, at + Vector3.forward * 0.6f);
            yield return Seconds(1f);
            input.Current.GripHeld = true;
            Animator animator = rig.Controller.GetComponentInChildren<Animator>();
            var log = new StringBuilder("PICKSHOULDERS frame,height,ahead");
            int next = LiftRules.GraspFrame;
            float t0 = Time.time;
            while (Time.time - t0 < LiftRules.StandSeconds + 0.2f)
            {
                yield return null;
                AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
                if (!state.IsName("PickUp"))
                {
                    continue;
                }

                float frame = 1f + rig.Grip.LiftSeconds * LiftRules.Fps * LiftRules.Playback;
                if (frame >= next && next <= LiftRules.StandFrame + 5)
                {
                    Vector3 shoulders = (animator.GetBoneTransform(HumanBodyBones.LeftUpperArm).position + animator.GetBoneTransform(HumanBodyBones.RightUpperArm).position) * 0.5f;
                    Vector3 rel = shoulders - rig.Controller.PhysicalPosition;
                    log.Append($"\n{next},{shoulders.y - rig.Controller.PhysicalPosition.y:F3},{Vector3.Dot(rel, rig.transform.forward):F3}");
                    next += 5;
                }
            }

            Time.captureFramerate = 0;
            Debug.Log(log.ToString());
        }
    }
}
