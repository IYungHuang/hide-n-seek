using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>The head bob runs on the camera pivot; the camera's own pose (height, lean, pitch) stays the controller's.</summary>
    public class CameraBobPlayTests
    {
        private PlayerController player;
        private PlayerCameraBob bob;
        private ScriptedPlayerInput input;

        private IEnumerator Setup()
        {
            PlayerCameraBob.Enabled = true;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }

            player = Object.FindObjectOfType<PlayerController>();
            bob = player.GetComponent<PlayerCameraBob>();
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            Time.captureFramerate = 60;
        }

        [TearDown]
        public void TearDown()
        {
            PlayerCameraBob.Enabled = false;
            PlayerCameraBob.ReduceMotion = false;
            Time.captureFramerate = 0;
        }

        private struct Sample
        {
            public float MinX, MaxX, MinY, MaxY, MaxStep;
        }

        private IEnumerator Record(int frames, Sample[] result)
        {
            Sample s = new Sample { MinX = float.MaxValue, MaxX = float.MinValue, MinY = float.MaxValue, MaxY = float.MinValue };
            // The sprint's eye drop (the eyes following the crouched, leaning body) is a posture, not sway: added back.
            Vector3 prev = bob.Pivot.localPosition + Vector3.up * bob.EyeDrop;
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                Vector3 p = bob.Pivot.localPosition + Vector3.up * bob.EyeDrop;
                Assert.IsFalse(float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z), "no NaN");
                Assert.IsFalse(float.IsNaN(bob.Pivot.localRotation.x), "no NaN rotation");
                Vector3 bobbed = p - (player.Cam.transform.localPosition - bob.Pivot.localRotation * player.Cam.transform.localPosition);
                s.MinX = Mathf.Min(s.MinX, bobbed.x);
                s.MaxX = Mathf.Max(s.MaxX, bobbed.x);
                s.MinY = Mathf.Min(s.MinY, bobbed.y);
                s.MaxY = Mathf.Max(s.MaxY, bobbed.y);
                s.MaxStep = Mathf.Max(s.MaxStep, (p - prev).magnitude);
                prev = p;
            }

            result[0] = s;
        }

        [UnityTest]
        public IEnumerator TheCameraSitsUnderAPivotTheBobMoves()
        {
            yield return Setup();
            Assert.IsNotNull(bob);
            Assert.AreSame(bob.Pivot, player.Cam.transform.parent);
            Assert.AreSame(player.transform, bob.Pivot.parent);

            Sample[] idle = new Sample[1];
            yield return Record(240, idle);
            Assert.AreEqual(player.Body.CameraHeight, player.Cam.transform.localPosition.y, 1e-4f,
                "the camera keeps its own height; the bob only moves the pivot");
            Assert.Greater(idle[0].MaxY - idle[0].MinY, 0.01f, "breathing at rest");
            Assert.Less(idle[0].MaxY - idle[0].MinY, 0.04f);
            Assert.Less(idle[0].MaxX - idle[0].MinX, 0.002f, "no stride at rest");
            Assert.Less(idle[0].MaxStep, 0.005f);
        }

        [UnityTest]
        public IEnumerator WalkingAndSprintingSwayWithinRangeWithoutJumps()
        {
            yield return Setup();
            Sample[] walk = new Sample[1];
            input.Current = new PlayerInputFrame { MoveY = 1f, Walk = true, Sprint = true };
            yield return Record(60, walk);
            Assert.Greater(walk[0].MaxX - walk[0].MinX, 0.015f, "figure-8 sway while walking");
            Assert.Less(walk[0].MaxX - walk[0].MinX, 0.06f);
            Assert.Less(walk[0].MaxStep, 0.03f);

            player.Teleport(GrayboxGame.Instance.SpawnPosition);
            Sample[] sprint = new Sample[1];
            input.Current = new PlayerInputFrame { MoveY = 1f, Sprint = true };
            yield return Record(50, sprint);
            // How wide a sprint sways depends on how far it gets before a wall; the curves are checked in EditMode.
            Assert.Greater(sprint[0].MaxX - sprint[0].MinX, 0.015f, "sprinting sways too");
            Assert.Less(sprint[0].MaxX - sprint[0].MinX, 0.12f);
            Assert.Less(sprint[0].MaxY - sprint[0].MinY, 0.12f);
            Assert.Less(sprint[0].MaxStep, 0.04f, "no jumps");
        }

        [UnityTest]
        public IEnumerator DisabledLeavesThePivotAtRest()
        {
            yield return Setup();
            yield return null;
            PlayerCameraBob.Enabled = false;
            yield return null;
            Assert.AreEqual(Vector3.zero, bob.Pivot.localPosition);
            Assert.AreEqual(Quaternion.identity, bob.Pivot.localRotation);
        }

        [UnityTest]
        public IEnumerator AGrabPullsTheViewTowardTheOni()
        {
            yield return Setup();
            OniController oni = Object.FindObjectOfType<OniController>();
            GrayboxGame.Instance.Run.MarkGrabbed();
            oni.enabled = true;
            // Facing the player as a grabbing oni does, a metre away at its own centre height: turned any other way, the
            // heavy oni's chest armour reaches past a metre at its corners and would shove the player before the grab.
            oni.transform.rotation = Quaternion.LookRotation(Vector3.left);
            oni.MoveTo(player.transform.position + Vector3.right * 1f + Vector3.up * (oni.CurrentHeight * 0.5f));
            PlayerRig rig = player.GetComponent<PlayerRig>();
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));

            yield return Record(15, new Sample[1]);
            // The shake and tremor are zero-mean noise on top of the pull, so one frame can dip below it: the mean is the drift.
            float sum = 0f;
            for (int i = 0; i < 15; i++)
            {
                yield return null;
                sum += bob.Pivot.localPosition.x;
            }

            Assert.Greater(sum / 15f, 0.01f, "the view drifts toward the oni (to the right)");
            // Bounded: the pull plus the grab's jolt and the hold's tremor (playtest 2026-10-29), nothing wild.
            Assert.LessOrEqual(bob.Pivot.localPosition.x, PlayerCameraBob.PullDrift + PlayerCameraBob.ShakeMetres * 2.5f + PlayerCameraBob.TremorMetres + 0.02f);
            Assert.IsTrue(rig.Grab.IsHolding);
        }

        [UnityTest]
        public IEnumerator ReduceMotionScalesTheBob()
        {
            yield return Setup();
            Sample[] full = new Sample[1];
            input.Current = new PlayerInputFrame { MoveY = 1f, Walk = true, Sprint = true };
            yield return Record(60, full);

            player.Teleport(GrayboxGame.Instance.SpawnPosition);
            PlayerCameraBob.ReduceMotion = true;
            Sample[] reduced = new Sample[1];
            yield return Record(60, reduced);

            float fullWidth = full[0].MaxX - full[0].MinX;
            float reducedWidth = reduced[0].MaxX - reduced[0].MinX;
            Assert.Greater(fullWidth, 0.015f);
            Assert.LessOrEqual(reducedWidth, fullWidth * 0.35f);
        }
    }
}
