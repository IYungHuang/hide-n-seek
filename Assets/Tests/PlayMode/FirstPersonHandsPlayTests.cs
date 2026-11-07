using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>The player's own hands and what they hold are held back by walls and bodies (D-060, spec 5.5); the pose is authored and untouched.</summary>
    public class FirstPersonHandsPlayTests : GrabArenaTests
    {
        /// <summary>
        /// The test slabs sit on the door-leaf layer and must be something the hands meet but the body walks through. Leaves
        /// are solid to bodies in the game (D-061), so these tests switch the leaf layer against the body's layer off, the
        /// way it was before; the hands do not read the layer matrix, only per-collider ignores.
        /// </summary>
        [SetUp]
        public void HandsSetUp()
        {
            Physics.IgnoreLayerCollision(Door.LeafLayer, 0, true);
        }

        [TearDown]
        public void HandsTearDown()
        {
            PlayerBodyView.PullBackEnabled = true;
            BodyPartSolver.Enabled = true;
            Physics.IgnoreLayerCollision(Door.LeafLayer, 0, false);
        }

        /// <summary>A plain wall in the starting room, the way to it and how far it is from the room centre.</summary>
        private BoxCollider WallInRoom(out Vector3 toWall, out Vector3 wallPoint)
        {
            oni.gameObject.SetActive(false);
            Room room = game.Map.Nearest(rig.transform.position);
            Vector3 origin = new Vector3(room.Center.x, rig.transform.position.y, room.Center.z);
            BoxCollider wall = Walls.FindWall(origin, out toWall, out float distance);
            Assert.NotNull(wall, "a plain wall in the room");
            wallPoint = origin + toWall * distance;
            return wall;
        }

        private void StandAtWall(Vector3 toWall, Vector3 wallPoint, float gap)
        {
            Vector3 at = new Vector3(wallPoint.x, rig.transform.position.y, wallPoint.z) - toWall * gap;
            Teleport(rig.Controller, at);
            rig.transform.rotation = Quaternion.LookRotation(toWall);
            Physics.SyncTransforms();
        }

        /// <summary>A slab on the door-leaf layer (the body's controller ignores that layer) <paramref name="ahead"/> metres in front of the camera: something the pose can reach that the body cannot walk into.</summary>
        private BoxCollider SlabAhead(float ahead)
        {
            Transform cam = rig.Camera.transform;
            var slab = new GameObject("TestSlab");
            slab.layer = Door.LeafLayer;
            slab.transform.position = cam.position + cam.forward * (ahead + 0.1f);
            slab.transform.rotation = Quaternion.LookRotation(cam.forward);
            BoxCollider box = slab.AddComponent<BoxCollider>();
            box.size = new Vector3(3f, 3f, 0.2f);
            Physics.SyncTransforms();
            return box;
        }

        private static float TorchIntoWall(PlayerBodyView body, BoxCollider wall)
        {
            Transform torch = body.TorchRenderer.transform;
            Vector3 half = torch.up * torch.GetComponent<MeshFilter>().sharedMesh.bounds.max.y * torch.lossyScale.y;
            return Walls.DepthInto(wall, torch.position - half, torch.position + half, 0f);
        }

        private IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator TheFlashlightStopsAtTheWall()
        {
            yield return Arena();
            oni.gameObject.SetActive(false);
            Teleport(rig.Controller, rig.transform.position + new Vector3(0f, 0.05f, 0f));
            rig.Inventory.Slot = PickupType.TacticalFlashlight;
            // The pose fades in by time, not by frames.
            for (int i = 0; i < 2000 && rig.BodyView.PoseWeight < 1f; i++)
            {
                yield return null;
            }

            yield return Frames(10);
            Assert.IsTrue(rig.BodyView.ShowsTorch);
            Transform cam = rig.Camera.transform;
            Transform torch = rig.BodyView.TorchRenderer.transform;
            float tip = Vector3.Dot(torch.position + torch.up * torch.GetComponent<MeshFilter>().sharedMesh.bounds.max.y * torch.lossyScale.y - cam.position, cam.forward);
            Debug.Log("Flashlight tip " + tip.ToString("F3") + " m ahead of the lens");
            BoxCollider wall = SlabAhead(tip - 0.04f);

            // Without the pull-back the pose puts the torch into the wall, so the test means something.
            PlayerBodyView.PullBackEnabled = false;
            yield return Frames(30);
            float without = TorchIntoWall(rig.BodyView, wall);
            Debug.Log("Flashlight at a wall without the pull-back: tip " + without.ToString("F3") + " m inside");
            Assert.Greater(without, 0.02f, "the authored pose reaches into the wall by itself");

            PlayerBodyView.PullBackEnabled = true;
            float worst = 0f;
            for (int i = 0; i < 45; i++)
            {
                yield return null;
                worst = Mathf.Max(worst, TorchIntoWall(rig.BodyView, wall));
            }

            Debug.Log("Flashlight at a wall with the pull-back: tip " + worst.ToString("F3") + " m inside; hand drawn back " + rig.BodyView.HandRetraction(0).ToString("F3") + " m");
            Assert.LessOrEqual(worst, 0.0005f, "the torch's tip is not in the wall");
            Assert.Greater(rig.BodyView.HandRetraction(0), 0.02f, "the hand was drawn back");
            BodyPartShape hand = rig.BodyView.Parts.Find(BodyPartKind.Hand, 1);
            Assert.LessOrEqual(Walls.DepthInto(wall, hand.Start, hand.End, hand.Radius), 0.02f, "and the hand is not in the wall either");
            Object.Destroy(wall.gameObject);
        }

        [UnityTest]
        public IEnumerator HandsComeBackWhenTheWallIsGone()
        {
            yield return Arena();
            oni.gameObject.SetActive(false);
            Teleport(rig.Controller, rig.transform.position + new Vector3(0f, 0.05f, 0f));
            rig.Inventory.Slot = PickupType.TacticalFlashlight;
            yield return Frames(45);
            BoxCollider wall = SlabAhead(0.1f);
            yield return Frames(30);
            Assert.Greater(rig.BodyView.HandRetraction(0), 0.02f, "held back at the wall");

            wall.gameObject.SetActive(false);
            Physics.SyncTransforms();
            float start = Time.time;
            while (Time.time - start < 0.3f)
            {
                yield return null;
            }

            Transform cam = rig.Camera.transform;
            Vector3 hand = cam.InverseTransformPoint(rig.BodyView.Bone(HumanBodyBones.RightHand).position);
            float error = (hand - rig.BodyView.RightHandTarget).magnitude;
            Debug.Log("Hand against its pose 0.3 s after the wall is gone: " + error.ToString("F3") + " m, retraction " + rig.BodyView.HandRetraction(0).ToString("F3"));
            Assert.AreEqual(0f, rig.BodyView.HandRetraction(0), 1e-4f);
            Assert.Less(error, 0.02f, "the hand is back where the pose puts it");
            Object.Destroy(wall.gameObject);
        }

        [UnityTest]
        public IEnumerator SprintFistsAreStoppedByAWall()
        {
            yield return Arena();
            oni.gameObject.SetActive(false);
            Time.captureFramerate = 60;
            // Nothing to pick up on the way: a held item's pose wins over the sprint's, and the seed may leave one on the run.
            foreach (PickupItem pickup in Object.FindObjectsOfType<PickupItem>())
            {
                Object.Destroy(pickup.gameObject);
            }

            // A slab on the door-leaf layer along the run, as close to the right side as the swinging fist goes: the body runs along it
            // (leaves are solid to bodies, D-061, so the capsule keeps its radius off it) but the fist reaches into it.
            Room room = game.Map.Nearest(rig.transform.position);
            Vector3 along = Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, along);
            Vector3 start = new Vector3(room.Center.x, rig.transform.position.y, room.Center.z) - along * 4.5f;
            var slab = new GameObject("TestSlab");
            slab.layer = Door.LeafLayer;
            slab.transform.position = new Vector3(start.x, 1.5f, start.z) + along * 5f + right * (SlabSide + 0.1f);
            slab.transform.rotation = Quaternion.LookRotation(along);
            BoxCollider wall = slab.AddComponent<BoxCollider>();
            wall.size = new Vector3(0.2f, 3f, 14f);
            Physics.SyncTransforms();
            foreach (Animator animator in Object.FindObjectsOfType<Animator>())
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            float without = 0f;
            float with = 0f;
            int sprintFrames = 0;
            for (int round = 0; round < 2; round++)
            {
                BodyPartSolver.Enabled = round == 1;
                rig.Controller.Teleport(start + Vector3.up * 0.05f);
                rig.transform.rotation = Quaternion.LookRotation(along);
                Physics.SyncTransforms();
                input.Current = default;
                yield return Seconds(0.7f);
                input.Current.MoveY = 1f;
                input.Current.Sprint = true;
                float time = Time.time;
                while (Time.time - time < 1.8f)
                {
                    yield return null;
                    if (rig.BodyView.Pose == PlayerBodyView.ArmPose.Sprint)
                    {
                        sprintFrames++;
                        float depth = 0f;
                        for (int limb = 0; limb < 2; limb++)
                        {
                            BodyPartShape fist = rig.BodyView.Parts.Find(BodyPartKind.Hand, limb);
                            depth = Mathf.Max(depth, Walls.DepthInto(wall, fist.Start, fist.End, fist.Radius));
                        }

                        if (round == 0)
                        {
                            without = Mathf.Max(without, depth);
                        }
                        else
                        {
                            with = Mathf.Max(with, depth);
                        }
                    }
                }
            }

            Debug.Log("Sprint past a slab: fists " + without.ToString("F3") + " m inside without the solver, " + with.ToString("F3") + " m with it (" + sprintFrames + " sprint frames)");
            Assert.Greater(sprintFrames, 20, "the sprint pose was up");
            Assert.Greater(without, 0.02f, "the swing reaches into the slab by itself");
            Assert.LessOrEqual(with, 0.02f, "the fists stay out of the slab");
            Object.Destroy(slab);
        }

        /// <summary>How far to the right of the body's centre the slab's face is, metres.</summary>
        private const float SlabSide = 0.2f;
    }
}
