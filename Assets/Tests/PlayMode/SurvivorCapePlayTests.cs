using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class SurvivorCapePlayTests
    {
        private PlayerRig rig;
        private ScriptedPlayerInput input;

        [SetUp]
        public void SetUp()
        {
            PlayerBodyView.CapeEnabled = true;
        }

        [TearDown]
        public void TearDown()
        {
            PlayerBodyView.CapeEnabled = false;
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.BodiesEnabled = true;
            GrayboxBootstrap.StartDifficulty = DifficultyCatalog.Default;
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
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

        [UnityTest]
        public IEnumerator PlayersSpawnWithCapeCorrectLayersAndUnchangedBodyShadowCount([Values(1, 2)] int players)
        {
            yield return Load(players);
            for (int i = 0; i < players; i++)
            {
                PlayerRig who = GrayboxGame.Instance.Players[i];
                PlayerBodyView body = who.BodyView;
                Assert.NotNull(body.CapeSpringBones, "player has SpringBoneGroup");
                Assert.AreEqual(3, body.CapeSpringBones.ChainCount);
                Assert.NotNull(body.CapeRenderer);
                Assert.AreEqual(GrayboxLayers.SelfBody + i, body.CapeRenderer.gameObject.layer);
                Assert.AreEqual(3, body.ShadowCopies.Count, "body, head, arms ShadowCopies contract unchanged");

                if (players == 2)
                {
                    Assert.NotNull(body.CapeOthersRenderer);
                    Assert.AreEqual(GrayboxLayers.FirstBody + i, body.CapeOthersRenderer.gameObject.layer);
                }
                else
                {
                    Assert.IsNull(body.CapeOthersRenderer);
                }
            }
        }

        [UnityTest]
        public IEnumerator SprintingBillowsCapeBackwardAndKeepsNodesOutsideLegAndTorsoCapsules()
        {
            yield return Load(1);
            Time.captureFramerate = 60;
            Room room = GrayboxGame.Instance.Map.Nearest(rig.transform.position);
            Vector3 across = Vector3.forward;
            Vector3 start = new Vector3(room.Center.x, rig.transform.position.y, room.Center.z) - across * 5.5f;
            rig.Controller.Teleport(start + Vector3.up * 0.05f);
            rig.transform.rotation = Quaternion.LookRotation(across, Vector3.up);
            Physics.SyncTransforms();
            yield return Seconds(0.5f);

            SpringBoneGroup cape = rig.BodyView.CapeSpringBones;
            Transform upperChest = rig.BodyView.Bone(HumanBodyBones.UpperChest);
            float idleTrail = Vector3.Dot(upperChest.position - cape.GetNodeWorldPosition(1, 4), across);

            // Sprint forward for 0.8s, sampling inside a [DefaultExecutionOrder(11000)] LateUpdate probe after SpringBoneGroup (10100)
            var probeObj = new GameObject("CapeFrameEndProbe");
            var probe = probeObj.AddComponent<CapeFrameEndProbe>();
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            var colliderBuffer = new SpringCapsule[9];
            float maxSprintTrail = idleTrail;
            float worstPenetration = 0f;

            for (int f = 0; f < 48; f++)
            {
                bool sampled = false;
                probe.Act = () =>
                {
                    sampled = true;
                    float trail = Vector3.Dot(upperChest.position - cape.GetNodeWorldPosition(1, 4), across);
                    maxSprintTrail = Mathf.Max(maxSprintTrail, trail);

                    int count = cape.GetColliderSnapshot(colliderBuffer);
                    float minRequiredOffset = cape.Solver.Config.NodeRadius;
                    for (int c = 0; c < cape.ChainCount; c++)
                    {
                        for (int n = 1; n <= 4; n++)
                        {
                            Vector3 p = cape.GetNodeWorldPosition(c, n);
                            var sv = new SpringVec3(p.x, p.y, p.z);
                            for (int k = 0; k < count; k++)
                            {
                                SpringVec3 ab = colliderBuffer[k].B - colliderBuffer[k].A;
                                float abLenSq = ab.LengthSq;
                                float t = abLenSq > 1e-10f ? Mathf.Clamp01(SpringVec3.Dot(sv - colliderBuffer[k].A, ab) / abLenSq) : 0f;
                                SpringVec3 q = colliderBuffer[k].A + ab * t;
                                float pen = (colliderBuffer[k].Radius + minRequiredOffset) - SpringVec3.Distance(sv, q);
                                worstPenetration = Mathf.Max(worstPenetration, pen);
                            }
                        }
                    }
                };
                while (!sampled)
                {
                    yield return null;
                }
            }

            Object.Destroy(probeObj);

            Assert.Greater(maxSprintTrail - idleTrail, 0.12f, $"cape should billow backward during sprint (idle {idleTrail:F3}, sprint {maxSprintTrail:F3})");
            Assert.LessOrEqual(worstPenetration, 0.005f, $"cape nodes stayed clear of torso/leg capsules (worst pen {worstPenetration:F4}m)");

            // Brake and verify recovery (overdamped heavy canvas settles smoothly without snapping)
            input.Current.MoveY = 0f;
            input.Current.Sprint = false;
            yield return Seconds(2.0f);
            float settledTrail = Vector3.Dot(upperChest.position - cape.GetNodeWorldPosition(1, 4), across);
            Assert.Less(Mathf.Abs(settledTrail - idleTrail), 0.08f, "cape settles back toward idle hang after stopping");
        }

        [UnityTest]
        public IEnumerator SimulationPauseFreezesCapeAndTeleportSnapsCleanly()
        {
            yield return Load(1);
            Time.captureFramerate = 60;
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            yield return Seconds(0.4f);

            SpringBoneGroup cape = rig.BodyView.CapeSpringBones;
            Vector3 beforePause = cape.GetNodeWorldPosition(1, 4);

            // Pause simulation via GrayboxGame
            GrayboxGame.Instance.TogglePause();
            Assert.IsFalse(GrayboxGame.Instance.IsSimulationRunning);
            yield return null;
            yield return null;
            yield return null;
            Vector3 duringPause = cape.GetNodeWorldPosition(1, 4);
            Assert.Less(Vector3.Distance(beforePause, duringPause), 1e-5f, "cape freezes when IsSimulationRunning is false");

            GrayboxGame.Instance.TogglePause();
            input.Current.MoveY = 0f;
            input.Current.Sprint = false;

            // Teleport 4m: cape must snap cleanly without stretching
            Vector3 target = rig.transform.position + Vector3.forward * 4f;
            rig.Controller.Teleport(target);
            yield return null;
            yield return null;

            float distToBody = Vector3.Distance(rig.BodyView.Bone(HumanBodyBones.UpperChest).position, cape.GetNodeWorldPosition(1, 4));
            Assert.Less(distToBody, 0.95f, "cape snaps cleanly to teleported character");
        }

        [UnityTest]
        public IEnumerator DefaultGameplayLeavesCapeUnattachedUntilOptedIn()
        {
            PlayerBodyView.CapeEnabled = false;
            yield return Load(1);
            Assert.IsNull(rig.BodyView.CapeRenderer, "cape is not auto-bound by default");
            Assert.IsNull(rig.BodyView.CapeSpringBones, "no SpringBoneGroup attached until opted in");
        }

        [UnityTest]
        public IEnumerator BackwardAndStrafeMovementAlignsHeadWithViewAndSkipsForwardSprintPose()
        {
            yield return Load(1);
            Time.captureFramerate = 60;
            Room room = GrayboxGame.Instance.Map.Nearest(rig.transform.position);
            Vector3 across = Vector3.forward;
            rig.Controller.Teleport(new Vector3(room.Center.x, rig.transform.position.y, room.Center.z) + Vector3.up * 0.05f);
            rig.transform.rotation = Quaternion.LookRotation(across, Vector3.up);
            Physics.SyncTransforms();

            // Backward sprint must NOT trigger forward fist-pumping ArmPose.Sprint
            input.Current.MoveY = -1f;
            input.Current.Sprint = true;
            yield return Seconds(0.6f);
            Assert.AreNotEqual(PlayerBodyView.ArmPose.Sprint, rig.BodyView.Pose, "backward sprint skips forward sprint arm pose");

            // Left strafe sprint must keep head aligned with player view and skip forward sprint pose
            input.Current.MoveY = 0f;
            input.Current.MoveX = -1f;
            input.Current.Sprint = true;
            yield return Seconds(0.4f);
            Assert.AreNotEqual(PlayerBodyView.ArmPose.Sprint, rig.BodyView.Pose, "strafe sprint skips forward sprint arm pose");

            Transform head = rig.BodyView.HeadBone;
            Vector3 headFlat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (headFlat.sqrMagnitude > 1e-4f)
            {
                float yawDiff = Vector3.Angle(headFlat.normalized, rig.transform.forward);
                Assert.Less(yawDiff, 20f, $"head stays aligned with player camera view during strafe (yawDiff={yawDiff:F1}°)");
            }
        }

        [DefaultExecutionOrder(11000)]
        private sealed class CapeFrameEndProbe : MonoBehaviour
        {
            public System.Action Act;

            private void LateUpdate()
            {
                Act?.Invoke();
                Act = null;
            }
        }
    }
}
