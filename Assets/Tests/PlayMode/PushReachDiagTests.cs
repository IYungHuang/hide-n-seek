using System.Collections;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Diagnostic (the user, 2026-11-03: the interactions look odd from outside): a player walks into the gas cylinder array and
    /// leans on it. Logs, along the way the player faces, where the capsule's axis, the camera, the drawn shoulders and palms, the
    /// arms box's front face and the array's face are, so the gap between the rule's hands and the drawn hands is a number.
    /// </summary>
    public class PushReachDiagTests : PropArenaTests
    {
        [UnityTest, Explicit, Timeout(120000)]
        public IEnumerator DiagLeaningOnTheArray()
        {
            yield return PropArena();
            PhysicalProp prop = SpawnProp(PropKind.GasCylinder, InSpawnRoom(3f, 0f));
            yield return Seconds(1f);
            Vector3 at = prop.transform.position + new Vector3(0f, 0f, -(PropShapes.GasCylinderHalfZ + rig.Controller.Body.Radius + 0.6f));
            Teleport(rig.Controller, new Vector3(at.x, 0.05f, at.z));
            rig.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            input.Current.MoveY = 1f;
            yield return Seconds(2f);
            Animator animator = rig.Controller.GetComponentInChildren<Animator>();
            Assert.IsNotNull(animator);
            float face = prop.transform.position.z - PropShapes.GasCylinderHalfZ;
            float axis = rig.Controller.PhysicalPosition.z;
            float Z(Vector3 p) => p.z - axis;
            var log = new StringBuilder("PUSHREACH (m ahead of the capsule's axis, +z is toward the array)");
            log.Append($"\n array face {face - axis:F3}");
            log.Append($"\n camera {Z(rig.Camera.transform.position):F3}");
            PushHands hands = rig.Controller.GetComponentInChildren<PushHands>();
            if (hands != null && hands.Collider != null)
            {
                log.Append($"\n arms box out {hands.IsOut}, its front face {Z(hands.Collider.bounds.max):F3}");
                Collider pc = prop.GetComponentInChildren<Collider>();
                Collider box = hands.Collider;
                log.Append($"\n box layer {box.gameObject.layer} trigger {box.isTrigger} rb {(box.attachedRigidbody != null ? box.attachedRigidbody.name : "-")}; prop layer {pc.gameObject.layer}; ignore pair {Physics.GetIgnoreCollision(box, pc)}; ignore layers {Physics.GetIgnoreLayerCollision(box.gameObject.layer, pc.gameObject.layer)}");
            }

            foreach (var b in new[] { HumanBodyBones.Head, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightHand, HumanBodyBones.LeftHand, HumanBodyBones.RightMiddleProximal, HumanBodyBones.Hips })
            {
                Transform t = animator.GetBoneTransform(b);
                log.Append($"\n {b} {Z(t.position):F3} (height {t.position.y:F2})");
            }

            PlayerBodyView view = rig.Controller.GetComponentInChildren<PlayerBodyView>();
            log.Append($"\n pose {view?.Pose}, mode {view?.Mode}, pushing with hands {rig.Controller.IsPushingWithHands}");
            Debug.Log(log.ToString());
        }
    }
}
