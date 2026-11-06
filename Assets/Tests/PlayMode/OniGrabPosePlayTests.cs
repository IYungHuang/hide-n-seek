using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>An oni's hands are on the body it holds (the user's approval of the drafts, 2026-11-05).</summary>
    public class OniGrabPosePlayTests : GrabArenaTests
    {
        private PlayerRig rig;
        private OniController oni;

        private IEnumerator Grab(int which, bool onCrate)
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            yield return Load(1);
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxGame game = GrayboxGame.Instance;
            game.Run.MarkGrabbed();
            rig = game.Players[0];
            rig.Pressure.SetSafeSeconds(100000f);
            rig.Controller.InputSource = new ScriptedPlayerInput();
            oni = game.Onis[which];
            foreach (OniController each in game.Onis)
            {
                each.gameObject.SetActive(each == oni);
            }

            Room room = game.Map.Nearest(rig.Controller.PhysicalPosition);
            float up = 0f;
            if (onCrate)
            {
                GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crate.transform.localScale = Vector3.one * PropShapes.CrateSize;
                crate.transform.position = room.Center + Vector3.up * PropShapes.CrateSize * 0.5f;
                up = PropShapes.CrateSize + 0.02f;
            }

            rig.Controller.MoveTo(room.Center + Vector3.up * up);
            oni.MoveTo(room.Center + new Vector3(1.2f, oni.Body.Height * 0.5f + 0.05f, 0f));
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            // On the crate the oni's own hand may have got there in those two steps.
            Assert.IsTrue(rig.Grab.IsBusy || rig.Grab.Begin(oni, 0f));
        }

        private float FartherHandFrom(float height)
        {
            Animator body = oni.GetComponentInChildren<Animator>();
            Vector3 place = rig.Controller.PhysicalPosition + Vector3.up * height;
            return Mathf.Max(Vector3.Distance(body.GetBoneTransform(HumanBodyBones.LeftHand).position, place),
                Vector3.Distance(body.GetBoneTransform(HumanBodyBones.RightHand).position, place));
        }

        [UnityTest]
        public IEnumerator OnTheFloorABreakersHandsAreOnTheChest()
        {
            yield return Grab(0, false);
            yield return new WaitForSeconds(0.5f);
            yield return null;
            float far = FartherHandFrom(rig.Controller.Body.ShoulderHeight - 0.2f);
            Debug.Log($"GRABHANDS {oni.Archetype} floor: farther hand {far:F2} m from the middle of the chest");
            // The Breaker holds at arm's length: its hands stop about 0.4 m from the front of the chest.
            Assert.Less(far, 0.7f);
        }

        [UnityTest]
        public IEnumerator TheStalkersTellIsNotACrawl()
        {
            yield return Grab(1, false);
            float start = Time.time;
            while (!oni.Hunched && Time.time - start < 1f)
            {
                yield return null;
            }

            Assert.IsTrue(oni.Hunched, "a Stalker's grab is a drag and tells it");
            yield return new WaitForSeconds(0.7f);
            yield return null;
            Animator body = oni.GetComponentInChildren<Animator>();
            AnimatorStateInfo state = body.GetCurrentAnimatorStateInfo(0);
            Vector3 hips = body.GetBoneTransform(HumanBodyBones.Hips).position;
            float foot = Mathf.Min(body.GetBoneTransform(HumanBodyBones.LeftFoot).position.y, body.GetBoneTransform(HumanBodyBones.RightFoot).position.y);
            Debug.Log($"TELL hips y {hips.y:F2} lower foot {foot:F2} head y {body.GetBoneTransform(HumanBodyBones.Head).position.y:F2} hands y {body.GetBoneTransform(HumanBodyBones.RightHand).position.y:F2}");
            Assert.IsTrue(state.IsName("DragTell"), "plays the tell");
            Assert.Greater(hips.y, 0.5f, "on its legs, not on the floor");
            Assert.Less(Mathf.Abs(foot - 0.1f), 0.15f, "the feet on the floor");
        }

        [UnityTest]
        public IEnumerator UpOnACrateTheHandsGoForTheLegs([Values(0, 1)] int which)
        {
            yield return Grab(which, true);
            Assert.IsTrue(rig.Grab.IsPullingDown);
            yield return new WaitForSeconds(0.35f);
            yield return null;
            float far = FartherHandFrom(0.35f);
            Debug.Log($"GRABHANDS {oni.Archetype} crate: farther hand {far:F2} m from the shins");
            Assert.Less(far, 0.65f);
        }
    }
}
