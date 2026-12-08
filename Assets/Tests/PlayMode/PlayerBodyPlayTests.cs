using System.Linq;
using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>The players' full-body model (plan 2): animation from the rules, two looks, authored arm poses. Nothing here may change a rule (D-039).</summary>
    public class PlayerBodyPlayTests
    {
        private PlayerRig rig;
        private ScriptedPlayerInput input;

        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.BodiesEnabled = true;
            GrayboxBootstrap.StartDifficulty = DifficultyCatalog.Default;
            Time.captureFramerate = 0;
        }

        private IEnumerator Load(int players)
        {
            GrayboxBootstrap.PlayerCount = players;
            GrayboxBootstrap.StartDifficulty = DifficultyCatalog.Default;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }

            rig = GrayboxGame.Instance.Players[0];
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
        }

        private static IEnumerator Seconds(float seconds)
        {
            float start = Time.time;
            while (Time.time - start < seconds)
            {
                yield return null;
            }
        }

        private static bool Sees(Camera camera, int layer) => (camera.cullingMask & (1 << layer)) != 0;

        /// <summary>Starts near one side of the room facing across it, so a sprint and a slide have room.</summary>
        private IEnumerator RunUp()
        {
            Time.captureFramerate = 60;
            Room room = GrayboxGame.Instance.Map.Nearest(rig.transform.position);
            Vector3 across = Vector3.forward;
            Vector3 start = new Vector3(room.Center.x, rig.transform.position.y, room.Center.z) - across * 5.5f;
            rig.Controller.Teleport(start + Vector3.up * 0.05f);
            rig.transform.rotation = Quaternion.LookRotation(across, Vector3.up);
            Physics.SyncTransforms();
            yield return Seconds(0.7f);
        }

        private float HipsHeight => rig.BodyView.Hips.position.y - rig.transform.position.y;

        // ---- Task 3: animation from rule state ----

        [UnityTest]
        public IEnumerator EachPlayerGetsABodyWithAnAnimator()
        {
            yield return Load(1);
            Assert.NotNull(rig.BodyView, "the scene assigns the survivor model");
            Assert.IsTrue(rig.BodyView.transform.IsChildOf(rig.transform));
            Assert.NotNull(rig.BodyView.Animator);
            Assert.IsTrue(rig.BodyView.Animator.avatar.isHuman);
            Assert.IsFalse(rig.BodyView.Animator.applyRootMotion, "the physics moves the body, not the clip");
            Assert.IsNull(rig.GetComponent<GrayboxCharacterView>(), "no capsule look");
        }

        [UnityTest]
        public IEnumerator WalkingSetsSpeed()
        {
            yield return Load(1);
            yield return Seconds(0.5f);
            Assert.AreEqual(0f, rig.BodyView.Animator.GetFloat("Speed"), 0.2f, "standing still");
            input.Current.MoveY = 1f;
            yield return Seconds(1.2f);
            float speed = rig.Controller.PlanarVelocity.magnitude;
            Assert.Greater(speed, 1.5f);
            Assert.AreEqual(speed, rig.BodyView.Animator.GetFloat("Speed"), 0.5f, "the clip speed follows the real speed");
        }

        [UnityTest]
        public IEnumerator SprintPlaysFastRun()
        {
            yield return Load(1);
            yield return RunUp();
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            yield return Seconds(1.2f);
            Assert.GreaterOrEqual(rig.Controller.PlanarVelocity.magnitude, 5.5f);
            Assert.GreaterOrEqual(rig.BodyView.Animator.GetFloat("Speed"), 5.5f, "at the fast-run end of the blend");
            Assert.IsTrue(rig.BodyView.Animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"));
        }

        [UnityTest]
        public IEnumerator CrouchAndSlideLowerTheBody()
        {
            yield return Load(1);
            yield return RunUp();
            float standing = HipsHeight;
            Assert.Greater(standing, 0.8f, "hips about a metre off the floor when standing");

            input.Current.Crouch = true;
            yield return Seconds(1.0f);
            Assert.AreEqual(Posture.Crouch, rig.Controller.Posture);
            Assert.IsTrue(rig.BodyView.Animator.GetBool("Crouched"));
            Assert.Less(HipsHeight, standing - 0.2f, "crouched hips are lower");

            input.Current.Crouch = true;
            yield return Seconds(1.0f);
            Assert.AreEqual(Posture.Stand, rig.Controller.Posture);
            Assert.AreEqual(standing, HipsHeight, 0.1f, "back on both feet");

            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            yield return Seconds(1.0f);
            input.Current.Crouch = true;
            float lowest = standing;
            float until = Time.time + 0.8f;
            while (Time.time < until)
            {
                yield return null;
                lowest = Mathf.Min(lowest, HipsHeight);
            }

            Assert.IsTrue(rig.BodyView.Animator.GetBool("Sliding") || rig.Controller.IsSliding || lowest < standing - 0.3f);
            Assert.Less(lowest, standing - 0.3f, "a slide drops the hips well below standing");
        }

        [UnityTest]
        public IEnumerator OnlyTheCrouchingPlayersBodyLowers()
        {
            yield return Load(2);
            PlayerRig first = GrayboxGame.Instance.Players[0];
            PlayerRig second = GrayboxGame.Instance.Players[1];
            ScriptedPlayerInput pad = new ScriptedPlayerInput();
            second.Controller.InputSource = pad;
            first.Controller.InputSource = new ScriptedPlayerInput();
            yield return Seconds(0.6f);
            float firstStanding = first.BodyView.Hips.position.y - first.transform.position.y;
            float secondStanding = second.BodyView.Hips.position.y - second.transform.position.y;
            pad.Current.Crouch = true;
            yield return Seconds(1.0f);
            Assert.AreEqual(1.8f, first.Controller.CurrentHeight, 0.02f);
            Assert.AreEqual(1.1f, second.Controller.CurrentHeight, 0.02f);
            Assert.AreEqual(firstStanding, first.BodyView.Hips.position.y - first.transform.position.y, 0.05f, "the standing player's body is unchanged");
            Assert.Less(second.BodyView.Hips.position.y - second.transform.position.y, secondStanding - 0.2f, "the crouching one's is lower");
            Assert.AreEqual(GrayboxLayers.FirstBody + 1, second.BodyView.HeadRenderer.gameObject.layer, "still hidden from its own camera");
        }

        [UnityTest]
        public IEnumerator TheOwnArmsFollowTheHandMode()
        {
            yield return Load(1);
            yield return Seconds(0.5f);
            int hanging = GrayboxLayers.SelfBody + rig.Id;
            int hands = GrayboxLayers.SelfHands + rig.Id;
            Assert.AreEqual(hanging, rig.BodyView.ArmsRenderer.gameObject.layer, "arms hang on the self body layer, drawn by the main camera");
            Assert.IsTrue(Sees(rig.Camera, hanging));
            rig.Inventory.Slot = PickupType.MedicalInjector;
            yield return Seconds(0.1f);
            Assert.AreEqual(hands, rig.BodyView.ArmsRenderer.gameObject.layer, "a hand mode puts them on the hands layer at once");
            Assert.IsTrue(rig.BodyView.ArmsOnHandsLayer);
            yield return Seconds(0.5f);
            Assert.AreEqual(hands, rig.BodyView.ArmsRenderer.gameObject.layer);
            rig.Inventory.Slot = PickupType.None;
            yield return Seconds(0.6f);
            Assert.AreEqual(hanging, rig.BodyView.ArmsRenderer.gameObject.layer, "and back once the IK weight is zero again");
            Assert.IsFalse(Sees(rig.Camera, hands));
        }

        [UnityTest]
        public IEnumerator NoWorldCameraDrawsTheHandsLayers()
        {
            yield return Load(2);
            foreach (PlayerRig each in GrayboxGame.Instance.Players)
            {
                foreach (Camera camera in new[] { each.Camera, each.SpectateCamera, each.GodView.Camera })
                {
                    Assert.IsFalse(Sees(camera, GrayboxLayers.SelfHands), camera.name + " layer 19");
                    Assert.IsFalse(Sees(camera, GrayboxLayers.SelfHands + 1), camera.name + " layer 20");
                }

                Assert.AreEqual(1 << (GrayboxLayers.SelfHands + each.Id), each.Viewmodel.HandsCamera.cullingMask, "the hands camera draws only its own player's");
            }

            Assert.AreEqual(1 << GrayboxLayers.SelfHands, GrayboxGame.Instance.Players[0].Viewmodel.HandsCamera.cullingMask & ~(1 << (GrayboxLayers.SelfHands + 1)));
        }

        [UnityTest]
        public IEnumerator TheHandsCameraSitsAtTheEyeWithTheDraftsFov()
        {
            yield return Load(1);
            Camera hands = rig.Viewmodel.HandsCamera;
            Assert.AreEqual(60f, ViewmodelCamera.HandFov, 1e-4f, "the approved drafts were rendered at vertical FOV 60");
            Assert.AreEqual(0f, ViewmodelCamera.HandCameraBack, 1e-4f, "not pulled back");
            Assert.AreEqual(ViewmodelCamera.HandFov, hands.fieldOfView, 1e-3f);
            Assert.AreEqual(0f, hands.transform.localPosition.z, 1e-4f, "at the eye");
            Assert.AreEqual(CameraClearFlags.Depth, hands.clearFlags, "depth cleared: hands never clip walls");
            Assert.IsFalse(hands.enabled, "rendered inside the main frame, never on its own");
            Assert.AreSame(hands, rig.PostProcess.HandsOverlay);
            Assert.AreSame(rig.Viewmodel.Camera, rig.PostProcess.Overlay, "the arc pass still uses the main FOV");
            Assert.AreEqual(rig.Camera.fieldOfView, rig.Viewmodel.Camera.fieldOfView, 1e-3f);
        }

        [UnityTest]
        public IEnumerator PlaceholdersAreOnTheHandsLayerAndTheArcOnTheViewmodelLayer()
        {
            yield return Load(1);
            rig.Inventory.Slot = PickupType.SmokeGrenade;
            yield return Seconds(0.5f);
            Assert.AreEqual(GrayboxLayers.SelfHands, rig.BodyView.ItemRenderer.gameObject.layer);
            Assert.AreEqual(GrayboxLayers.SelfHands, rig.BodyView.TorchRenderer.gameObject.layer);
            input.Current.UseItemHeld = true;
            yield return Seconds(0.6f);
            Assert.IsTrue(rig.ThrowAim.IsAiming);
            bool arc = false;
            foreach (LineRenderer line in Object.FindObjectsOfType<LineRenderer>())
            {
                arc |= line.gameObject.layer == GrayboxLayers.FirstViewmodel;
            }

            Assert.IsTrue(arc, "the aim arc is still drawn on layer 15 with the world's FOV");
            Assert.AreEqual(GrayboxLayers.SelfHands, rig.BodyView.ItemRenderer.gameObject.layer);
        }

        [UnityTest]
        public IEnumerator FeetStayOnTheFloorWhileCrouched()
        {
            yield return Load(1);
            yield return RunUp();
            input.Current.Crouch = true;
            yield return Seconds(1.0f);
            float floor = rig.transform.position.y;
            foreach (HumanBodyBones foot in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
            {
                float y = rig.BodyView.Bone(foot).position.y - floor;
                Assert.That(y, Is.InRange(-0.05f, 0.35f), foot + " near the floor, not sunk and not floating");
            }
        }

        [UnityTest]
        public IEnumerator AKnockdownFallsFaceFirstAndRisesLikeAThrow()
        {
            yield return Load(1);
            GrayboxGame.Instance.Run.MarkGrabbed();
            OniController oni = Object.FindObjectOfType<OniController>();
            oni.enabled = true;
            oni.transform.position = rig.transform.position + Vector3.right * 1f + Vector3.up * 0.9f;
            Physics.SyncTransforms();
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            yield return Seconds(0.3f);
            Assert.IsTrue(rig.BodyView.Animator.GetBool("Held"), "grabbed");
            float until = Time.time + 4f;
            while (Time.time < until && !rig.Grab.IsKnockedDown)
            {
                yield return null;
            }

            Assert.IsTrue(rig.Grab.IsKnockedDown);
            yield return Seconds(0.4f);
            // Borne down, the body falls face first as a thrown one does and rises the same way (the user, 2026-11-09).
            Assert.IsTrue(rig.BodyView.Animator.GetCurrentAnimatorStateInfo(0).IsName("Fall"), "the face-first fall plays");
            float rising = Time.time + FlingRules.DownSeconds + 1f;
            while (Time.time < rising && !rig.BodyView.Animator.GetCurrentAnimatorStateInfo(0).IsName("Rise"))
            {
                yield return null;
            }
            Assert.IsTrue(rig.BodyView.Animator.GetCurrentAnimatorStateInfo(0).IsName("Rise"), "and the same rise (GettingUp2) follows");
        }

        /// <summary>Down on the floor the view follows the head; its near plane must never go into a wall or under the floor (the user's playtest, 2026-11-09).</summary>
        [UnityTest]
        public IEnumerator DownOnTheFloorTheViewStaysOutOfWallsAndFloor()
        {
            yield return Load(1);
            GrayboxGame.Instance.Run.MarkGrabbed();
            OniController oni = Object.FindObjectOfType<OniController>();
            oni.enabled = true;
            // Against a wall: a room's edge 0.7 m behind the player, the oni in front, so the face-first fall goes toward it.
            Door door = GrayboxGame.Instance.Map.Doors.First(d => d.Kind == DoorKind.StandardSwing);
            Vector3 along = door.Direction;
            Vector3 inward = -door.Normal;
            Vector3 spot = door.Midpoint + along * 2.0f + inward * 0.7f;
            rig.Controller.MoveTo(new Vector3(spot.x, door.Midpoint.y + 0.1f, spot.z));
            rig.transform.rotation = Quaternion.LookRotation(inward, Vector3.up);
            oni.MoveTo(rig.Controller.PhysicalPosition + inward * 1f + Vector3.up * 0.9f);
            Physics.SyncTransforms();
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            float until = Time.time + 4f;
            while (Time.time < until && !rig.Grab.IsKnockedDown)
            {
                yield return null;
            }

            Assert.IsTrue(rig.Grab.IsKnockedDown);
            Camera lens = rig.Controller.Cam;
            float halfHeight = Mathf.Tan(lens.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float nearCorner = lens.nearClipPlane * Mathf.Sqrt(1f + halfHeight * halfHeight * (1f + lens.aspect * lens.aspect));
            LensProbe probe = new GameObject("LensProbe").AddComponent<LensProbe>();
            probe.Lens = lens;
            probe.Body = rig.Controller.transform;
            probe.Feet = () => rig.Controller.PhysicalPosition.y;
            probe.Radius = nearCorner;
            while (rig.Grab.IsKnockedDown)
            {
                yield return null;
            }

            Object.Destroy(probe.gameObject);
            int frames = probe.Frames, bad = probe.Bad;
            float lowest = probe.Lowest;
            Debug.Log($"DOWNLENS frames {frames} in something {bad} lowest eye {lowest:F3} m over the feet");
            Assert.Greater(frames, 30);
            Assert.AreEqual(0, bad, "the lens's near plane went into something solid");
            Assert.Greater(lowest, nearCorner, "and the eye stayed above the floor");
        }

        /// <summary>Reads the lens after every look has been written this frame (the body view sets the eyes in its LateUpdate).</summary>
        [DefaultExecutionOrder(11000)]
        private sealed class LensProbe : MonoBehaviour
        {
            public Camera Lens;
            public Transform Body;
            public System.Func<float> Feet;
            public float Radius;
            public int Frames, Bad;
            public float Lowest = float.MaxValue;

            private void LateUpdate()
            {
                if (Lens == null)
                {
                    return;
                }

                Frames++;
                Vector3 eye = Lens.transform.position;
                Lowest = Mathf.Min(Lowest, eye.y - Feet());
                foreach (Collider c in Physics.OverlapSphere(eye, Radius, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore))
                {
                    if (!c.transform.IsChildOf(Body))
                    {
                        Bad++;
                        Debug.Log("DOWNLENS in " + c.name + " at " + eye);
                        break;
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator TheBodyHasNoColliders()
        {
            yield return Load(2);
            foreach (PlayerRig each in GrayboxGame.Instance.Players)
            {
                Assert.AreEqual(0, each.BodyView.GetComponentsInChildren<Collider>(true).Length);
                Assert.AreEqual(0, each.BodyView.GetComponentsInChildren<Rigidbody>(true).Length);
            }
        }

        [UnityTest]
        public IEnumerator TheBodyFacesWhereThePlayerLooksAndSitsUnderTheCamera()
        {
            yield return Load(1);
            yield return Seconds(0.5f);
            Transform head = rig.BodyView.Bone(HumanBodyBones.Head);
            Transform toes = rig.BodyView.Bone(HumanBodyBones.LeftToes);
            Transform foot = rig.BodyView.Bone(HumanBodyBones.LeftFoot);
            Assert.Greater(Vector3.Dot(toes.position - foot.position, rig.transform.forward), 0.02f, "the feet point the way the player faces");
            Vector3 flat = head.position - rig.Camera.transform.position;
            flat.y = 0f;
            Assert.Less(flat.magnitude, 0.3f, "the head is under the camera");
            Assert.AreEqual(rig.Camera.transform.position.y, head.position.y, 0.2f, "at eye height");
        }

        // ---- Task 4: two looks ----

        [UnityTest]
        public IEnumerator TheOwnCameraNeverSeesTheHead()
        {
            yield return Load(2);
            foreach (PlayerRig each in GrayboxGame.Instance.Players)
            {
                PlayerBodyView body = each.BodyView;
                Camera camera = each.Camera;
                Assert.IsFalse(Sees(camera, body.HeadRenderer.gameObject.layer), "the head is not on a layer the owner draws");
                Assert.IsTrue(Sees(camera, body.SelfRenderer.gameObject.layer), "the headless body is");
                Assert.AreEqual(GrayboxLayers.SelfBody + each.Id, body.SelfRenderer.gameObject.layer);
            }

            // At standing and crouched heights, and every pitch, nothing the owner draws reaches up to the eyes.
            PlayerBodyView own = rig.BodyView;
            Mesh baked = new Mesh();
            foreach (bool crouched in new[] { false, true })
            {
                if (crouched)
                {
                    input.Current.Crouch = true;
                    yield return Seconds(1.2f);
                }
                else
                {
                    yield return Seconds(0.5f);
                }

                own.SelfRenderer.BakeMesh(baked);
                Matrix4x4 toWorld = own.SelfRenderer.transform.localToWorldMatrix;
                float top = float.MinValue;
                foreach (Vector3 vertex in baked.vertices)
                {
                    top = Mathf.Max(top, toWorld.MultiplyPoint3x4(vertex).y);
                }

                float eye = rig.Camera.transform.position.y;
                Assert.Less(top, eye - 0.02f, (crouched ? "crouched" : "standing") + ": the neck stump stays below the eyes");
                foreach (float pitch in new[] { -80f, 0f, 80f })
                {
                    rig.Camera.transform.localEulerAngles = new Vector3(pitch, 0f, 0f);
                    yield return null;
                    Assert.IsFalse(Sees(rig.Camera, own.HeadRenderer.gameObject.layer), "pitch " + pitch);
                }
            }

            // Sliding: the lens is low and the body is on its back, yet the owner still draws no head.
            input.Current.Crouch = true;
            yield return Seconds(1.0f);
            Assert.AreEqual(Posture.Stand, rig.Controller.Posture);
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            yield return Seconds(1.0f);
            input.Current.Crouch = true;
            float slideUntil = Time.time + 0.6f;
            bool slid = false;
            // The test resumes after Update and before the body's LateUpdate, so the hole is still where last frame's lens was.
            Vector3 lastLens = rig.Camera.transform.position;
            while (Time.time < slideUntil)
            {
                yield return null;
                slid |= rig.Controller.IsSliding;
                foreach (float pitch in new[] { -80f, 0f, 80f })
                {
                    rig.Camera.transform.localEulerAngles = new Vector3(pitch, 0f, 0f);
                    Assert.IsFalse(Sees(rig.Camera, own.HeadRenderer.gameObject.layer), "sliding, pitch " + pitch);
                }

                Assert.IsTrue(own.SelfRenderer.enabled, "the body is never switched off for a slide");
                MaterialPropertyBlock block = new MaterialPropertyBlock();
                own.SelfRenderer.GetPropertyBlock(block);
                Assert.GreaterOrEqual(block.GetFloat("_EyeClip"), PlayerBodyView.EyeClipRadius - 1e-4f, "anything within 0.12 m of the eye is not drawn");
                Assert.That(Vector3.Distance(block.GetVector("_EyePos"), lastLens), Is.LessThan(0.05f), "the hole is around the lens");
                lastLens = rig.Camera.transform.position;
            }

            Assert.IsTrue(slid, "the slide happened");
        }

        [UnityTest]
        public IEnumerator TheTeammateSeesTheWholeBody()
        {
            yield return Load(2);
            for (int i = 0; i < 2; i++)
            {
                PlayerRig each = GrayboxGame.Instance.Players[i];
                PlayerRig other = GrayboxGame.Instance.Players[1 - i];
                PlayerBodyView body = each.BodyView;
                Assert.AreSame(body.gameObject, each.Body);
                Assert.AreEqual(GrayboxLayers.FirstBody + i, body.HeadRenderer.gameObject.layer, "head on the others' layer");
                Assert.AreEqual(GrayboxLayers.FirstBody + i, body.OthersBodyRenderer.gameObject.layer, "a full torso copy on the others' layer");
                Assert.AreSame(body.SelfRenderer.sharedMesh, body.OthersBodyRenderer.sharedMesh, "the same mesh");
                Assert.IsTrue(Sees(other.Camera, GrayboxLayers.FirstBody + i), "your teammate sees the whole person");
                Assert.IsFalse(Sees(other.Camera, GrayboxLayers.SelfBody + i), "and never the headless copy");
                Assert.IsFalse(Sees(each.Camera, GrayboxLayers.FirstBody + i), "you do not see your own full body");
                Assert.IsTrue(body.HeadRenderer.enabled && body.OthersBodyRenderer.enabled);
                Assert.AreEqual(GrayboxLayers.OthersArms + i, body.ArmsOthersRenderer.gameObject.layer, "the forearms and hands as others see them");
                Assert.AreSame(body.ArmsRenderer.sharedMesh, body.ArmsOthersRenderer.sharedMesh, "the same arms mesh");
                Assert.IsTrue(Sees(other.Camera, GrayboxLayers.OthersArms + i), "the teammate sees the arms");
                Assert.IsFalse(Sees(each.Camera, GrayboxLayers.OthersArms + i), "the owner draws their own arms from their own layers");
                Assert.IsTrue(body.ArmsOthersRenderer.enabled);
            }
        }

        [UnityTest]
        public IEnumerator SpectateAndGodViewShowTheRightBodies()
        {
            yield return Load(2);
            PlayerRig one = GrayboxGame.Instance.Players[0];
            PlayerRig two = GrayboxGame.Instance.Players[1];
            // Looking through the teammate's eyes shows what they see (the headless body: their own head would fill the lens).
            Assert.IsTrue(Sees(one.SpectateCamera, GrayboxLayers.SelfBody + 1), "the teammate's body as they see it");
            Assert.IsFalse(Sees(one.SpectateCamera, GrayboxLayers.FirstBody + 1), "not the head around the lens");
            Assert.IsFalse(Sees(one.SpectateCamera, GrayboxLayers.SelfBody), "never the own headless copy");
            Assert.IsTrue(Sees(one.SpectateCamera, GrayboxLayers.OthersArms + 1), "the teammate's arms through the others' arms layer");
            Assert.IsTrue(Sees(two.SpectateCamera, GrayboxLayers.OthersArms));
            Assert.IsFalse(Sees(one.SpectateCamera, GrayboxLayers.OthersArms), "not their own");
            Assert.IsTrue(Sees(two.SpectateCamera, GrayboxLayers.SelfBody));
            Assert.IsFalse(Sees(two.SpectateCamera, GrayboxLayers.SelfBody + 1));
            // The map from above shows whole people, never a headless copy.
            foreach (PlayerRig each in new[] { one, two })
            {
                Camera map = each.GodView.Camera;
                Assert.IsTrue(Sees(map, GrayboxLayers.FirstBody), "player 1's whole body");
                Assert.IsTrue(Sees(map, GrayboxLayers.FirstBody + 1), "player 2's whole body");
                Assert.IsTrue(Sees(map, GrayboxLayers.OthersArms) && Sees(map, GrayboxLayers.OthersArms + 1), "whole people include their arms");
                Assert.IsFalse(Sees(map, GrayboxLayers.SelfBody));
                Assert.IsFalse(Sees(map, GrayboxLayers.SelfBody + 1));
            }
        }

        [UnityTest]
        public IEnumerator PlayerTwoHasItsOwnColour()
        {
            yield return Load(2);
            Material one = GrayboxGame.Instance.Players[0].BodyView.SelfRenderer.sharedMaterial;
            Material two = GrayboxGame.Instance.Players[1].BodyView.SelfRenderer.sharedMaterial;
            Assert.AreNotSame(one, two);
            Assert.AreNotSame(one.mainTexture, two.mainTexture, "the second survivor is dressed blue-grey");
            Assert.AreSame(two, GrayboxGame.Instance.Players[1].BodyView.HeadRenderer.sharedMaterial);
            Assert.AreSame(two, GrayboxGame.Instance.Players[1].BodyView.OthersBodyRenderer.sharedMaterial);
        }

        [UnityTest]
        public IEnumerator NoBodyModelKeepsTheCapsule()
        {
            GrayboxBootstrap.BodiesEnabled = false;
            yield return Load(2);
            foreach (PlayerRig each in GrayboxGame.Instance.Players)
            {
                Assert.IsNull(each.BodyView);
                Assert.NotNull(each.GetComponent<GrayboxCharacterView>());
                Assert.AreEqual(GrayboxLayers.FirstBody + each.Id, each.Body.layer);
            }

            input.Current.MoveY = 1f;
            yield return Seconds(0.5f);
            Assert.IsTrue(rig.Controller.IsMoving, "the game runs as before");
        }

        [UnityTest]
        public IEnumerator ASinglePlayerShowsNoWholeBodyToAnyone()
        {
            yield return Load(1);
            Assert.IsNull(rig.Body);
            Assert.IsFalse(rig.BodyView.HeadRenderer.enabled, "nobody would see it");
            Assert.IsNull(rig.BodyView.OthersBodyRenderer);
            Assert.IsTrue(Sees(rig.Camera, GrayboxLayers.SelfBody));
        }

        [UnityTest]
        public IEnumerator LookingDownShowsTheFeet()
        {
            yield return Load(1);
            yield return Seconds(0.5f);
            rig.Camera.transform.localEulerAngles = new Vector3(70f, 0f, 0f);
            yield return null;
            int seen = 0;
            foreach (HumanBodyBones bone in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes })
            {
                Vector3 view = rig.Camera.WorldToViewportPoint(rig.BodyView.Bone(bone).position);
                if (view.z > 0.2f && view.x > 0f && view.x < 1f && view.y > 0f && view.y < 1f)
                {
                    seen++;
                }
            }

            // No hand is required: retargeted against the model's own rest, the idle arms hang at the sides, beside and behind
            // the eye (they only reached forward into this view while the clips' avatars had a bad rest pose).
            Assert.GreaterOrEqual(seen, 2, "both feet are in the lower view when looking down");
        }

        // ---- Task 5: hand IK ----

        private Vector3 RightHandInCamera() => rig.Camera.transform.InverseTransformPoint(rig.BodyView.Bone(HumanBodyBones.RightHand).position);

        [UnityTest]
        public IEnumerator AHeldItemStaysInView()
        {
            yield return Load(1);
            yield return RunUp();
            rig.Inventory.Slot = PickupType.MedicalInjector;
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            for (int step = 0; step < 4; step++)
            {
                yield return Seconds(0.3f);
                Assert.IsTrue(rig.BodyView.ShowsItem, "the held item is drawn");
                Renderer item = rig.BodyView.ItemRenderer;
                Assert.AreEqual(ViewmodelCamera.HandsLayerFor(rig.Id), item.gameObject.layer, "on the hands layer, never clipped by a wall");
                Vector3 view = rig.Viewmodel.HandsCamera.WorldToViewportPoint(item.bounds.center);
                Assert.Greater(view.z, 0.25f, "not inside the lens");
                Assert.Greater(view.x, 0.5f, "right half");
                Assert.Less(view.x, 1f);
                Assert.Greater(view.y, 0f);
                Assert.Less(view.y, 0.5f, "lower half");
            }
        }

        [Test]
        public void EveryItemHasAGrip()
        {
            foreach (PickupType item in System.Enum.GetValues(typeof(PickupType)))
            {
                if (item == PickupType.None)
                {
                    Assert.AreEqual(GripKind.None, ItemGrips.For(item).Grip);
                    continue;
                }

                Assert.AreNotEqual(GripKind.None, ItemGrips.For(item).Grip, item + " has a grip");
            }

            Assert.AreEqual(GripKind.Reverse, ItemGrips.For(PickupType.TacticalFlashlight).Grip);
            Assert.AreEqual(GripKind.Syringe, ItemGrips.For(PickupType.MedicalInjector).Grip);
            Assert.AreEqual(GripKind.Syringe, ItemGrips.For(PickupType.AdrenalineShot).Grip);
            foreach (PickupType item in new[] { PickupType.DecoyBeacon, PickupType.SmokeGrenade })
            {
                Assert.AreEqual(GripKind.Canister, ItemGrips.For(item).Grip, item.ToString());
            }

            Assert.AreEqual(GripKind.Card, ItemGrips.For(PickupType.BlueKeycard).Grip);
            Assert.AreEqual(GripKind.Card, ItemGrips.For(PickupType.RedKeycard).Grip);
            Assert.AreEqual(GripKind.Tool, ItemGrips.For(PickupType.LockpickKit).Grip, "the penknife grip");
            foreach (PickupType item in new[] { PickupType.FuseCell, PickupType.DoorJammer, PickupType.ManualCrank })
            {
                Assert.AreEqual(GripKind.Bar, ItemGrips.For(item).Grip, item.ToString());
            }
        }

        /// <summary>How far the middle finger bends at its knuckle (degrees between the hand-to-knuckle line and the next bone).</summary>
        private float MiddleBend()
        {
            Vector3 a = rig.BodyView.Bone(HumanBodyBones.RightMiddleProximal).position - rig.BodyView.Bone(HumanBodyBones.RightHand).position;
            Vector3 b = rig.BodyView.Bone(HumanBodyBones.RightMiddleIntermediate).position - rig.BodyView.Bone(HumanBodyBones.RightMiddleProximal).position;
            Vector3 c = rig.BodyView.Bone(HumanBodyBones.RightMiddleDistal).position - rig.BodyView.Bone(HumanBodyBones.RightMiddleIntermediate).position;
            return Vector3.Angle(a, b) + Vector3.Angle(b, c);
        }

        [UnityTest]
        public IEnumerator TheFingersComeFromThePoseNotFromCode()
        {
            yield return Load(1);
            yield return Seconds(0.6f);
            float open = MiddleBend();
            rig.Inventory.Slot = PickupType.SmokeGrenade;
            yield return Seconds(0.6f);
            Assert.AreEqual(PlayerBodyView.ArmPose.Canister, rig.BodyView.Pose);
            Assert.Greater(MiddleBend(), open + 30f, "the canister pose closes the fingers around it");
            rig.Inventory.Slot = PickupType.None;
            yield return Seconds(0.6f);
            Assert.AreEqual(PlayerBodyView.ArmPose.None, rig.BodyView.Pose);
            Assert.AreEqual(open, MiddleBend(), 8f, "empty hands go back to the clip's fingers");
            Assert.IsNull(typeof(PlayerBodyView).GetMethod("FingerCurl"), "the fingers are not curled by code any more");
        }

        [UnityTest]
        public IEnumerator ThePoseWeightFollowsTheHandMode()
        {
            yield return Load(1);
            yield return Seconds(0.5f);
            PlayerBodyView body = rig.BodyView;
            Assert.AreEqual(0f, body.RightPoseWeight, 1e-4f, "nothing held: no pose");
            Assert.AreEqual(0f, body.BothPoseWeight, 1e-4f);
            rig.Inventory.Slot = PickupType.MedicalInjector;
            yield return Seconds(0.1f);
            float early = body.RightPoseWeight;
            Assert.IsTrue(early > 0f && early < 1f, "fades in over 0.2 s, not at once");
            yield return Seconds(0.4f);
            Assert.AreEqual(1f, body.RightPoseWeight, 1e-3f);
            Assert.AreEqual(0f, body.BothPoseWeight, 1e-3f, "one item poses only the right arm");
            input.Current.UseItemHeld = true;
            rig.Inventory.Slot = PickupType.DecoyBeacon;
            yield return Seconds(0.8f);
            Assert.IsTrue(rig.ThrowAim.IsAiming);
            Assert.AreEqual(PlayerBodyView.ArmPose.Aim, body.Pose);
            Assert.AreEqual(1f, body.BothPoseWeight, 1e-3f, "aiming poses both arms");
            Assert.AreEqual(0f, body.RightPoseWeight, 1e-3f);
            input.Current.UseItemHeld = false;
            rig.Inventory.Slot = PickupType.None;
            yield return Seconds(0.8f);
            Assert.AreEqual(0f, body.RightPoseWeight, 1e-3f);
            Assert.AreEqual(0f, body.BothPoseWeight, 1e-3f, "and back to none");
            Assert.AreEqual(PlayerBodyView.ArmPose.None, body.Pose);
        }

        [Test]
        public void TheBakedPosesCoverEveryTakeAndBothArmsOnlyWhereTheyShould()
        {
            ArmPoseSet set = Resources.Load<ArmPoseSet>(ArmPoseSet.ResourceName);
            Assert.IsNotNull(set, "SurvivorImport bakes the poses into Resources");
            var bothArms = new System.Collections.Generic.HashSet<string> { "push", "aim", "push_far", "push_pulled", "aim_start", "aim_release", "carry", "lean", "inject_raise", "inject_stab", "kick_guard", "pry_insert", "pry_heave", "gel_press", "gel_pinch", "gel_pull" };
            Assert.AreEqual(33, set.Poses.Length, "twelve item / push / aim takes, the eight sprint takes, the carry, the lean, the two of the climb, the peek, the two of the injection, the kick's guard, the two of the pry and the three of the gel");
            foreach (string name in new[] { "flashlight", "push", "syringe", "canister", "bar", "penknife", "card", "aim", "push_far", "push_pulled", "aim_start", "aim_release", "carry", "lean" })
            {
                ArmPoseSet.Pose pose = set.Find(name);
                Assert.IsNotNull(pose, name);
                Assert.Greater(pose.Bones.Length, 20, name + " poses the arm and every finger");
                bool anyLeft = System.Array.Exists(pose.Bones, b => b.Bone.Contains("Left"));
                Assert.IsTrue(anyLeft || !bothArms.Contains(name), name + " poses the left arm");
                Assert.IsTrue(System.Array.Exists(pose.Bones, b => b.Bone.Contains("Shoulder")), name + " bakes the shoulders");
            }
        }

        [UnityTest]
        public IEnumerator EachItemPlaysItsPose()
        {
            yield return Load(1);
            yield return Seconds(0.5f);
            var expected = new System.Collections.Generic.Dictionary<PickupType, PlayerBodyView.ArmPose>
            {
                { PickupType.TacticalFlashlight, PlayerBodyView.ArmPose.Flashlight },
                { PickupType.MedicalInjector, PlayerBodyView.ArmPose.Syringe },
                { PickupType.AdrenalineShot, PlayerBodyView.ArmPose.Syringe },
                { PickupType.DecoyBeacon, PlayerBodyView.ArmPose.Canister },
                { PickupType.SmokeGrenade, PlayerBodyView.ArmPose.Canister },
                { PickupType.FuseCell, PlayerBodyView.ArmPose.Bar },
                { PickupType.DoorJammer, PlayerBodyView.ArmPose.Bar },
                { PickupType.ManualCrank, PlayerBodyView.ArmPose.Bar },
                { PickupType.LockpickKit, PlayerBodyView.ArmPose.Penknife },
                { PickupType.BlueKeycard, PlayerBodyView.ArmPose.Card },
                { PickupType.RedKeycard, PlayerBodyView.ArmPose.Card }
            };
            foreach (var pair in expected)
            {
                rig.Inventory.Slot = pair.Key;
                yield return Seconds(0.45f);
                Assert.AreEqual(pair.Value, rig.BodyView.Pose, pair.Key.ToString());
            }
        }

        [UnityTest]
        public IEnumerator TheTorsoTiltsWithThePitchWhileAPoseIsUp()
        {
            yield return Load(1);
            yield return Seconds(0.5f);
            rig.Camera.transform.localEulerAngles = new Vector3(40f, 0f, 0f);
            yield return Seconds(0.3f);
            Assert.AreEqual(0f, rig.BodyView.AimPitch, 1e-3f, "no pose, no tilt");
            rig.Inventory.Slot = PickupType.SmokeGrenade;
            rig.Camera.transform.localEulerAngles = new Vector3(40f, 0f, 0f);
            yield return Seconds(0.6f);
            Assert.AreEqual(40f, rig.BodyView.AimPitch, 0.5f, "follows the pitch");
            rig.Camera.transform.localEulerAngles = new Vector3(-30f, 0f, 0f);
            yield return Seconds(0.1f);
            Assert.AreEqual(-30f, rig.BodyView.AimPitch, 0.5f, "up is negative");
            rig.Camera.transform.localEulerAngles = new Vector3(85f, 0f, 0f);
            yield return Seconds(0.1f);
            Assert.AreEqual(PlayerBodyView.MaxAimPitch, rig.BodyView.AimPitch, 0.5f, "clamped at 60");
            // The held item stays in the lens at a steep look, which the unpitched body would have left behind.
            rig.Camera.transform.localEulerAngles = new Vector3(45f, 0f, 0f);
            yield return Seconds(0.2f);
            Vector3 view = rig.Viewmodel.HandsCamera.WorldToViewportPoint(rig.BodyView.ItemRenderer.bounds.center);
            Assert.IsTrue(view.z > 0.1f && view.x > 0f && view.x < 1f && view.y > 0f && view.y < 1f, "the item follows the look");
        }

        [UnityTest]
        public IEnumerator EachGripPlacesItsPlaceholderInThePalm()
        {
            yield return Load(1);
            yield return Seconds(0.5f);
            Transform hand = rig.BodyView.Bone(HumanBodyBones.RightHand);
            foreach (PickupType item in System.Enum.GetValues(typeof(PickupType)))
            {
                if (item == PickupType.None)
                {
                    continue;
                }

                rig.Inventory.Slot = item;
                yield return Seconds(0.45f);
                Assert.IsTrue(item == PickupType.TacticalFlashlight ? rig.BodyView.ShowsTorch : rig.BodyView.ShowsItem, item + " is drawn");
                Renderer prop = item == PickupType.TacticalFlashlight ? rig.BodyView.TorchRenderer : rig.BodyView.ItemRenderer;
                Assert.Less(Vector3.Distance(prop.bounds.center, hand.position), 0.22f, item + " is in the hand (wrist to fingertips is about 0.19 m; a card is pinched at the fingertips), not floating beside it");
            }
        }

        [UnityTest]
        public IEnumerator TheFlashlightIsHeldBesideTheHead()
        {
            yield return Load(1);
            rig.Inventory.Slot = PickupType.TacticalFlashlight;
            yield return Seconds(0.7f);
            Assert.IsTrue(rig.BodyView.ShowsTorch);
            Assert.IsFalse(rig.BodyView.ShowsItem);
            Assert.AreEqual(GripKind.Reverse, rig.BodyView.Grip);
            Transform hand = rig.BodyView.Bone(HumanBodyBones.RightHand);
            Assert.Greater(hand.position.y, rig.BodyView.Bone(HumanBodyBones.Chest).position.y, "raised above the chest");
            Assert.Less(Vector3.Distance(hand.position, rig.Camera.transform.position), 0.45f, "the authored pose holds it about a forearm ahead of the eye, low right (was 0.25 m with the IK targets)");
            float angle = Vector3.Angle(rig.BodyView.TorchDirection, rig.Camera.transform.forward);
            Assert.Less(angle, 15f, "the beam leaves the fist along the view");
            Vector3 view = rig.Viewmodel.HandsCamera.WorldToViewportPoint(rig.BodyView.TorchRenderer.bounds.center);
            Assert.IsTrue(view.z > 0f && view.x > 0.6f && view.x < 1f && view.y > 0f && view.y < 1f, "in view at the right edge");
            rig.Inventory.Slot = PickupType.None;
            yield return Seconds(0.6f);
            Assert.IsFalse(rig.BodyView.ShowsTorch);
        }

        [UnityTest]
        public IEnumerator SlidingShowsTheLegs()
        {
            yield return Load(1);
            yield return RunUp();
            BodyPartSolver.ResetCost();
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            yield return Seconds(1.0f);
            input.Current.Crouch = true;
            yield return Seconds(0.1f);
            Assert.IsTrue(rig.Controller.IsSliding);
            Assert.IsTrue(rig.BodyView.SelfRenderer.enabled, "never switched off");
            yield return Seconds(0.3f);
            foreach (float pitch in new[] { 0f, 30f })
            {
                rig.Camera.transform.localEulerAngles = new Vector3(pitch, 0f, 0f);
                yield return null;
                Assert.IsTrue(rig.Controller.IsSliding, "still sliding at pitch " + pitch);
                int visible = 0;
                foreach (HumanBodyBones bone in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
                {
                    Vector3 view = rig.Camera.WorldToViewportPoint(rig.BodyView.Bone(bone).position);
                    if (view.z > 0.2f && view.x > 0f && view.x < 1f && view.y > 0f && view.y < 1f)
                    {
                        visible++;
                    }
                }

                Assert.GreaterOrEqual(visible, 1, "a boot is in view ahead while sliding, pitch " + pitch);
            }

            Debug.Log($"SLIDETURN largest hip turn in one correction while sprinting and sliding: {BodyPartSolver.LargestUpperTurnDegrees:F1} degrees");
        }

        // ---- sprint fists ----

        private bool InView(string hand, out Vector3 view)
        {
            // The fist (middle finger's knuckle), as the owner's hands camera frames it (pulled back while sprinting).
            Camera hands = rig.Camera.GetComponentInChildren<ViewmodelCamera>().HandsCamera;
            view = hands.WorldToViewportPoint(rig.BodyView.Bone(hand == "R" ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal).position);
            return view.z > 0f && view.x >= 0f && view.x <= 1f && view.y >= 0f && view.y <= 1f;
        }

        private IEnumerator Sprint(float settle)
        {
            yield return RunUp();
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            yield return Seconds(settle);
        }

        [UnityTest]
        public IEnumerator SprintingWithEmptyHandsPumpsTheFistsIntoViewAlternately()
        {
            yield return Load(1);
            yield return Sprint(1.2f);
            PlayerBodyView body = rig.BodyView;
            Assert.AreEqual(PlayerBodyView.ArmPose.Sprint, body.Pose);
            Assert.AreEqual(1f, body.BothPoseWeight, 1e-3f, "both arms are posed");
            Assert.AreEqual(0f, body.RightPoseWeight, 1e-3f);
            int frames = 0, right = 0, left = 0, both = 0;
            float topR = -9f, topL = -9f;
            float until = Time.time + 1f;
            while (Time.time < until)
            {
                yield return null;
                frames++;
                bool r = InView("R", out Vector3 rv);
                bool l = InView("L", out Vector3 lv);
                topR = Mathf.Max(topR, rv.y);
                topL = Mathf.Max(topL, lv.y);
                right += r ? 1 : 0;
                left += l ? 1 : 0;
                both += r && l ? 1 : 0;
            }

            Debug.Log("FISTLOG highest fist in hands view: right " + topR.ToString("F2") + " left " + topL.ToString("F2") + ", frames in view right " + right + " left " + left + " both " + both + " of " + frames);
            Assert.Greater(right, 3, "the right fist comes into view");
            Assert.Greater(left, 3, "the left fist comes into view");
            Assert.Less(both, frames / 2, "alternately: both fists are rarely up at once (" + both + " of " + frames + ")");
        }

        [UnityTest]
        public IEnumerator WalkingAndRunningHaveNoArmPose()
        {
            yield return Load(1);
            yield return RunUp();
            PlayerBodyView body = rig.BodyView;
            input.Current.MoveY = 1f;
            input.Current.Walk = true;
            for (int i = 0; i < 40; i++)
            {
                yield return null;
                Assert.AreEqual(0f, body.PoseWeight, 1e-4f, "walking");
                Assert.AreEqual(PlayerBodyView.ArmPose.None, body.Pose);
            }

            input.Current.Walk = false;
            yield return Seconds(0.8f);
            Assert.AreEqual(Gait.Run, rig.Controller.CurrentGait);
            for (int i = 0; i < 40; i++)
            {
                yield return null;
                Assert.AreEqual(0f, body.PoseWeight, 1e-4f, "running");
                Assert.AreEqual(PlayerBodyView.ArmPose.None, body.Pose);
            }
        }

        [UnityTest]
        public IEnumerator AnItemBeatsTheSprintFistsAndASlideEndsThem()
        {
            yield return Load(1);
            yield return RunUp();
            Vector3 runStart = rig.transform.position;
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            yield return Seconds(1.2f);
            PlayerBodyView body = rig.BodyView;
            Assert.AreEqual(PlayerBodyView.ArmPose.Sprint, body.Pose);
            rig.Inventory.Slot = PickupType.DecoyBeacon;
            yield return Seconds(0.5f);
            Assert.AreEqual(PlayerBodyView.ArmPose.Canister, body.Pose, "the item pose, not the sprint");
            Assert.AreEqual(1f, body.RightPoseWeight, 1e-3f);
            Assert.AreEqual(0f, body.BothPoseWeight, 1e-3f, "the left arm is back with the clip");
            rig.Inventory.Slot = PickupType.None;
            // Back to the far wall's start so the sprint has room for the rest of the test.
            rig.Controller.Teleport(runStart);
            Physics.SyncTransforms();
            yield return Seconds(1.5f);
            Assert.AreEqual(PlayerBodyView.ArmPose.Sprint, body.Pose, "empty hands, still sprinting");
            Assert.AreEqual(1f, body.BothPoseWeight, 1e-3f);

            input.Current.Crouch = true;
            yield return Seconds(0.1f);
            Assert.IsTrue(rig.Controller.IsSliding);
            yield return Seconds(0.4f);
            Assert.AreEqual(0f, body.BothPoseWeight, 1e-3f, "no sprint fists in a slide");
            Assert.AreEqual(0f, body.PoseWeight, 1e-3f);
        }

        [UnityTest]
        public IEnumerator TheSprintPhaseLinesUpWithTheLegs()
        {
            yield return Load(1);
            yield return Sprint(1.2f);
            PlayerBodyView body = rig.BodyView;
            Assert.AreEqual(1f, body.BothPoseWeight, 1e-3f);
            PlayerBodyView.ProbeSprintPhase = true;
            var clip = new System.Collections.Generic.List<float>();
            var posed = new System.Collections.Generic.List<float>();
            try
            {
                for (int i = 0; i < 90; i++)
                {
                    yield return null;
                    clip.Add(body.ProbeAnimatedHandForward);
                    posed.Add(body.ProbePosedHandForward);
                }
            }
            finally
            {
                PlayerBodyView.ProbeSprintPhase = false;
            }

            float meanA = 0f, meanB = 0f;
            for (int i = 0; i < clip.Count; i++)
            {
                meanA += clip[i];
                meanB += posed[i];
            }

            meanA /= clip.Count;
            meanB /= clip.Count;
            float cov = 0f, varA = 0f, varB = 0f;
            for (int i = 0; i < clip.Count; i++)
            {
                cov += (clip[i] - meanA) * (posed[i] - meanB);
                varA += (clip[i] - meanA) * (clip[i] - meanA);
                varB += (posed[i] - meanB) * (posed[i] - meanB);
            }

            float correlation = cov / Mathf.Sqrt(varA * varB);
            Debug.Log("SPRINTCORR " + correlation.ToString("F3") + " clip range " + Mathf.Min(clip.ToArray()).ToString("F3") + ".." + Mathf.Max(clip.ToArray()).ToString("F3") + " posed range " + Mathf.Min(posed.ToArray()).ToString("F3") + ".." + Mathf.Max(posed.ToArray()).ToString("F3"));
            Assert.Greater(correlation, 0.5f, "the fists pump in step with the legs (correlation of the right hand's forward reach)");
        }

        [UnityTest]
        public IEnumerator RealisticHandsStayDownWhenNothingIsHeld()
        {
            yield return Load(1);
            yield return RunUp();
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            yield return Seconds(1.0f);
            for (int i = 0; i < 12; i++)
            {
                yield return null;
                Vector3 view = rig.Camera.WorldToViewportPoint(rig.BodyView.Bone(HumanBodyBones.RightHand).position);
                Debug.Log("HANDLOG z " + view.z.ToString("F3") + " y " + view.y.ToString("F3"));
                if (view.z > 0.05f)
                {
                    Assert.Less(view.y, 0.3f, "a running fist is at the very bottom of the view, not raised into it");
                }
            }
        }

        [UnityTest]
        public IEnumerator AimingPlaysTheAimPoseAndSnapsBackOnRelease()
        {
            yield return Load(1);
            rig.Inventory.Slot = PickupType.DecoyBeacon;
            yield return Seconds(0.6f);
            Assert.AreEqual(PlayerBodyView.ArmPose.Canister, rig.BodyView.Pose);
            input.Current.UseItemHeld = true;
            yield return Seconds(1.0f);
            Assert.IsTrue(rig.ThrowAim.IsAiming);
            Assert.AreEqual(PlayerBodyView.ArmPose.Aim, rig.BodyView.Pose);
            Assert.IsTrue(rig.BodyView.ShowsItem, "the throwable is in it");
            input.Current.UseItemHeld = false;
            yield return Seconds(0.1f);
            Assert.AreEqual(PlayerBodyView.ArmPose.AimRelease, rig.BodyView.Pose, "the release pose holds for the snap");
            yield return Seconds(0.8f);
            Assert.AreNotEqual(PlayerBodyView.ArmPose.Aim, rig.BodyView.Pose);
        }

        [UnityTest]
        public IEnumerator GrabbedHandsPushForward()
        {
            yield return Load(1);
            // Gaining ground (the arms go out); the pulled-in look has its own test.
            yield return GrabbedWithFrozenStruggle(0.5f, 1f);
            yield return Seconds(0.5f);
            Assert.IsTrue(rig.Grab.IsHolding);
            Assert.AreEqual(PlayerBodyView.ArmPose.Push, rig.BodyView.Pose);
            Assert.AreEqual(1f, rig.BodyView.BothPoseWeight, 1e-3f, "both arms are posed");
            // Held the eyes follow the head during the frame: read the hands against the camera where the frame leaves them.
            HumanBodyBones[] hands = { HumanBodyBones.RightHand, HumanBodyBones.LeftHand };
            float[] forward = new float[2];
            Vector3[] view = new Vector3[2];
            yield return AtFrameEnd(() =>
            {
                Transform chest = rig.BodyView.Bone(HumanBodyBones.Chest);
                for (int i = 0; i < 2; i++)
                {
                    forward[i] = Vector3.Dot(rig.BodyView.Bone(hands[i]).position - chest.position, rig.transform.forward);
                    HumanBodyBones knuckle = i == 0 ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal;
                    Camera camera = rig.Viewmodel.HandsCamera;
                    camera.transform.SetPositionAndRotation(rig.Camera.transform.position, rig.Camera.transform.rotation);
                    view[i] = camera.WorldToViewportPoint(rig.BodyView.Bone(knuckle).position);
                }
            });
            for (int i = 0; i < 2; i++)
            {
                Assert.Greater(forward[i], 0.3f, hands[i] + " is thrust out in front of the chest");
                Assert.IsTrue(view[i].z > 0.25f && view[i].x > 0f && view[i].x < 1f && view[i].y > 0f && view[i].y < 1f, hands[i] + " is in view");
                Assert.Greater(view[i].z, 0.22f, hands[i] + " is not right at the lens (the arm is nearly straight; the knuckle is a reach away)");
            }

            Assert.Greater(GrabPushRules.Reach(0.8f, 1f), GrabPushRules.Reach(0.1f, 1f), "and farther as the escape advances");
        }

        [UnityTest]
        public IEnumerator TheOwnerSeesAWholeBodysShadow([Values(1, 2)] int players)
        {
            yield return Load(players);
            for (int i = 0; i < players; i++)
            {
                PlayerRig who = GrayboxGame.Instance.Players[i];
                Assert.AreEqual(3, who.BodyView.ShadowCopies.Count, "body, head and arms");
                foreach (SkinnedMeshRenderer shadow in who.BodyView.ShadowCopies)
                {
                    Assert.IsTrue(shadow.enabled);
                    Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly, shadow.shadowCastingMode);
                    Assert.AreEqual(GrayboxLayers.SelfBody + i, shadow.gameObject.layer);
                    Assert.AreNotEqual(0, who.Camera.cullingMask & (1 << shadow.gameObject.layer), "on a layer the owner's camera takes");
                }
            }
        }

        /// <summary>Runs after every LateUpdate of a frame, where the camera and the bones really are (a coroutine sees the controller's camera).</summary>
        [DefaultExecutionOrder(11000)]
        private sealed class FrameEndProbe : MonoBehaviour
        {
            public System.Action Act;

            private void LateUpdate()
            {
                Act?.Invoke();
                Act = null;
            }
        }

        private IEnumerator AverageHandDepth(System.Action<float> result)
        {
            float sum = 0f;
            int samples = 0;
            float until = Time.time + 0.5f;
            while (Time.time < until)
            {
                yield return AtFrameEnd(() =>
                {
                    sum += RightHandInCamera().z;
                    samples++;
                });
            }

            result(sum / Mathf.Max(1, samples));
        }

        private static IEnumerator AtFrameEnd(System.Action read)
        {
            GameObject holder = new GameObject("FrameEndProbe");
            FrameEndProbe probe = holder.AddComponent<FrameEndProbe>();
            probe.Act = read;
            yield return new WaitUntil(() => probe.Act == null);
            Object.Destroy(holder);
        }

        // ---- plan 3: the push gives, the aim winds up, the torso moves ----

        private IEnumerator GrabbedWithFrozenStruggle(float progress, float rate)
        {
            GrayboxGame.Instance.Run.MarkGrabbed();
            yield return Seconds(0.3f);
            OniController oni = Object.FindObjectOfType<OniController>();
            oni.enabled = true;
            oni.transform.position = rig.transform.position + Vector3.right * 1f + Vector3.up * 0.9f;
            Physics.SyncTransforms();
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            // Stop the struggle ticking, so the look can be read at an exact progress and rate.
            rig.Grab.enabled = false;
            SetStruggle(progress, rate);
        }

        private void SetStruggle(float progress, float rate)
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(GrabStruggle).GetField("<Progress>k__BackingField", flags).SetValue(rig.Grab.Struggle, progress);
            typeof(GrabStruggle).GetField("<ProgressRate>k__BackingField", flags).SetValue(rig.Grab.Struggle, rate);
        }

        [UnityTest]
        public IEnumerator ThePushGivesWhenNotGainingAndReachesWhenGaining()
        {
            yield return Load(1);
            yield return GrabbedWithFrozenStruggle(0f, 0f);
            yield return Seconds(0.8f);
            Assert.AreEqual(PlayerBodyView.ArmPose.Push, rig.BodyView.Pose);
            Assert.AreEqual(1f, rig.BodyView.PushPulled, 1e-3f, "not gaining: pulled in");
            // The held body now sways with its clip, so one frame says little: the wrist's depth averaged over a stretch of the struggle.
            float pulled = 0f;
            yield return AverageHandDepth(value => pulled = value);
            SetStruggle(0.5f, 1f);
            yield return Seconds(0.8f);
            SetStruggle(1f, 1f);
            yield return Seconds(0.8f);
            Assert.AreEqual(0f, rig.BodyView.PushPulled, 1e-3f, "gaining: not pulled");
            float reaching = 0f;
            yield return AverageHandDepth(value => reaching = value);
            Debug.Log("PUSHLOG pulled " + pulled + " reaching " + reaching);
            Assert.GreaterOrEqual(reaching - pulled, 0.08f, "the wrist is farther ahead of the lens (camera depth) when the arms go out");
        }

        [UnityTest]
        public IEnumerator TheAimDrawsTheHandBackAndReleaseIsItsOwnPose()
        {
            yield return Load(1);
            rig.Inventory.Slot = PickupType.DecoyBeacon;
            yield return Seconds(0.6f);
            input.Current.UseItemHeld = true;
            yield return Seconds(0.25f);
            Assert.IsTrue(rig.ThrowAim.IsAiming);
            Assert.AreEqual(0f, rig.BodyView.AimCharge, 0.1f);
            float early = RightHandInCamera().z;
            yield return Seconds(1.0f);
            Assert.AreEqual(1f, rig.BodyView.AimCharge, 1e-3f, "fully drawn after the tap time and the charge time");
            float drawn = RightHandInCamera().z;
            Debug.Log("AIMLOG early " + early + " drawn " + drawn);
            Assert.Less(drawn, early, "the right hand has gone back");
            input.Current.UseItemHeld = false;
            yield return Seconds(0.05f);
            Assert.IsTrue(rig.BodyView.Animator.GetCurrentAnimatorStateInfo(1).IsName("Throw"), "right after the throw");
            yield return Seconds(0.8f);
            Assert.AreEqual(PlayerBodyView.ArmPose.None, rig.BodyView.Pose);
        }

        [UnityTest]
        public IEnumerator ATapThrowGoesStraightToTheReleasePose()
        {
            yield return Load(1);
            rig.Inventory.Slot = PickupType.DecoyBeacon;
            yield return Seconds(0.6f);
            int before = rig.ThrowAim.ThrowCount;
            input.Current.UseItemHeld = true;
            yield return null;
            input.Current.UseItemHeld = false;
            yield return Seconds(0.1f);
            Assert.Greater(rig.ThrowAim.ThrowCount, before, "the tap threw");
            Assert.IsTrue(rig.BodyView.Animator.GetCurrentAnimatorStateInfo(1).IsName("Throw"));
            Assert.AreEqual(0f, rig.BodyView.AimCharge, 1e-3f, "never wound up");
        }

        [UnityTest]
        public IEnumerator TheTorsoSwaysWhileWalkingButTheHandStaysNearItsPlaceInTheView()
        {
            yield return Load(1);
            yield return RunUp();
            rig.Inventory.Slot = PickupType.SmokeGrenade;
            input.Current.MoveY = 1f;
            yield return Seconds(0.8f);
            Assert.AreEqual(PlayerBodyView.ArmPose.Canister, rig.BodyView.Pose);
            Transform spineBone = rig.BodyView.Bone(HumanBodyBones.Spine);
            ArmPoseSet.Pose baked = Resources.Load<ArmPoseSet>(ArmPoseSet.ResourceName).Find("canister");
            Quaternion rest = System.Array.Find(baked.Bones, b => b.Bone == spineBone.name).Rotation;
            float maxFromRest = 0f;
            float minAngle = 999f;
            float maxAngle = 0f;
            float maxHandError = 0f;
            float until = Time.time + 1.0f;
            while (Time.time < until)
            {
                yield return null;
                float angle = Quaternion.Angle(spineBone.localRotation, rest);
                maxFromRest = Mathf.Max(maxFromRest, angle);
                minAngle = Mathf.Min(minAngle, angle);
                maxAngle = Mathf.Max(maxAngle, angle);
                maxHandError = Mathf.Max(maxHandError, (RightHandInCamera() - rig.BodyView.RightHandTarget).magnitude);
            }

            Debug.Log("SWAYLOG lean " + SpineLean().ToString("F1") + " fromRest " + maxFromRest + " range " + (maxAngle - minAngle) + " handError " + maxHandError);
            Assert.Greater(maxFromRest, 0.5f, "the spine is not locked at the rig's rest");
            Assert.Greater(maxAngle - minAngle, 0.3f, "and it moves over a stride");
            // Foot IK on the clips (2026-10-31) deepens the walking lean (about 7 degrees); the hand drifts up to ~0.08 m with it.
            Assert.Less(maxHandError, 0.09f, "while the right hand stays near its authored place in the view");
        }

        /// <summary>Degrees the neck leans forward of the hips (the whole trunk), in the body's own up/forward plane (what a teammate sees).</summary>
        private float SpineLean()
        {
            Transform hips = rig.BodyView.Hips;
            Transform neck = rig.BodyView.Bone(HumanBodyBones.Neck);
            Vector3 v = neck.position - hips.position;
            return Mathf.Atan2(Vector3.Dot(v, rig.transform.forward), Vector3.Dot(v, Vector3.up)) * Mathf.Rad2Deg;
        }

        [UnityTest]
        public IEnumerator TheSprintingTorsoLeansForwardAndTheFistsStayNearTheirPlace()
        {
            yield return Load(1);
            yield return Sprint(1.2f);
            PlayerBodyView body = rig.BodyView;
            Assert.AreEqual(PlayerBodyView.ArmPose.Sprint, body.Pose);
            Assert.AreEqual(1f, body.LeanBlend, 1e-3f);
            float minLean = 999f, maxLean = -999f, sumLean = 0f, maxRight = 0f, maxLeft = 0f, lowestFoot = 9f, footsLowest = 0f, maxLift = -9f, headDrop = 0f, headAhead = 0f;
            for (int i = 0; i < 60; i++)
            {
                yield return null;
                float lean = SpineLean();
                minLean = Mathf.Min(minLean, lean);
                maxLean = Mathf.Max(maxLean, lean);
                sumLean += lean;
                Transform cam = rig.Camera.transform;
                maxRight = Mathf.Max(maxRight, (cam.InverseTransformPoint(body.Bone(HumanBodyBones.RightHand).position) - body.RightHandTarget).magnitude);
                maxLeft = Mathf.Max(maxLeft, (cam.InverseTransformPoint(body.Bone(HumanBodyBones.LeftHand).position) - body.LeftHandTarget).magnitude);
                float floorY = rig.transform.position.y;
                lowestFoot = Mathf.Min(lowestFoot, Mathf.Min(body.Bone(HumanBodyBones.LeftFoot).position.y, body.Bone(HumanBodyBones.RightFoot).position.y) - floorY);
                footsLowest += Mathf.Min(body.Bone(HumanBodyBones.LeftFoot).position.y, body.Bone(HumanBodyBones.RightFoot).position.y) - floorY;
                maxLift = Mathf.Max(maxLift, body.transform.position.y - floorY);

                headDrop += rig.Camera.transform.position.y - body.Bone(HumanBodyBones.Head).position.y;
                headAhead += rig.Camera.transform.InverseTransformPoint(body.Bone(HumanBodyBones.Head).position).z;
            }

            Debug.Log("FEETLOG lowest ankle above floor " + lowestFoot.ToString("F3") + " mean lower ankle " + (footsLowest / 60f).ToString("F3") + " max body lift " + maxLift.ToString("F3") + " mean head below lens " + (headDrop / 60f).ToString("F3") + " head z in cam " + (headAhead / 60f).ToString("F3"));
            Debug.Log("LEANLOG sprint lean " + minLean.ToString("F1") + ".." + maxLean.ToString("F1") + " deg mean " + (sumLean / 60f).ToString("F1") + ", hand error right " + maxRight.ToString("F3") + " left " + maxLeft.ToString("F3"));
            Assert.GreaterOrEqual(sumLean / 60f, 5f, "the trunk leans forward of the hips on average while sprinting (it swings over a stride)");
            // The ankle bone stands 0.12-0.14 m above the floor with the sole flat (measured standing).
            Assert.Less(lowestFoot, 0.16f, "the feet come down to the floor (the body is not lifted while sprinting)");
            Assert.AreEqual(0.10f, headDrop / 60f, 0.05f, "the eyes come down with the sprinting head (0.10 m above the head bone, as standing)");
        }

        [UnityTest]
        public IEnumerator TheTorsoIsBracedWhileStandingStillWithAnItem()
        {
            yield return Load(1);
            rig.Inventory.Slot = PickupType.SmokeGrenade;
            yield return Seconds(1.0f);
            Assert.AreEqual(0f, rig.BodyView.LeanBlend, 1e-3f, "no lean without moving");
        }

        [UnityTest]
        public IEnumerator AnOutPlayersBodyStaysAnEscapedOnesGoes()
        {
            yield return Load(2);
            PlayerRig one = GrayboxGame.Instance.Players[0];
            PlayerRig two = GrayboxGame.Instance.Players[1];
            one.SetOut();
            two.SetEscaped();
            yield return null;
            Assert.IsTrue(one.BodyView.gameObject.activeSelf, "the teammate sees where someone died");
            Assert.IsFalse(two.BodyView.gameObject.activeSelf, "someone who got out is gone");
        }
    }
}
