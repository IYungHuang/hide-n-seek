using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;

namespace HideNSeek.Tests
{
    public class PlayerInputTests
    {
        private PlayerController player;
        private ScriptedPlayerInput input;

        private IEnumerator Setup()
        {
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
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            Time.captureFramerate = 60;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
        }

        private IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ScriptedForwardInputMovesPlayerWithoutSprint()
        {
            yield return Setup();
            Vector3 start = player.transform.position;
            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Frames(60);

            Assert.IsTrue(player.IsMoving);
            Assert.IsFalse(player.IsSprinting);
            float walked = Vector3.Distance(start, player.transform.position);
            Assert.That(walked, Is.InRange(2.4f, 3.1f), "1 s from standing: about 0.8 s to get up to 4.6 m/s");
        }

        [UnityTest]
        public IEnumerator SprintOnlyCountsWhenMovingForward()
        {
            yield return Setup();
            input.Current = new PlayerInputFrame { MoveY = 1f, Sprint = true };
            yield return Frames(5);
            Assert.IsTrue(player.IsSprinting);

            input.Current = new PlayerInputFrame { MoveX = 1f, Sprint = true };
            yield return Frames(5);
            Assert.IsFalse(player.IsSprinting, "sideways sprint is not sprinting");

            input.Current = new PlayerInputFrame { Sprint = true };
            yield return Frames(5);
            Assert.IsFalse(player.IsMoving);
            Assert.IsFalse(player.IsSprinting);
        }

        [UnityTest]
        public IEnumerator JumpLeavesTheGroundOnlyOnce()
        {
            yield return Setup();
            yield return Frames(10);

            float groundY = player.transform.position.y;
            float peak = groundY;
            for (int i = 0; i < 40; i++)
            {
                // isGrounded can read false for a frame; press until the jump takes, then stop pressing (no double jump).
                if (peak - groundY < 0.05f)
                {
                    input.Current = new PlayerInputFrame { Jump = true };
                }

                yield return null;
                peak = Mathf.Max(peak, player.transform.position.y);
            }

            Assert.Greater(peak - groundY, 0.5f, "jump should rise");
            Assert.Less(peak - groundY, 1.1f, "single jump height is about 0.9 m");
        }

        [UnityTest]
        public IEnumerator DefaultInputSourceIsKeyboardAndMouse()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            PlayerController fresh = Object.FindObjectOfType<PlayerController>();
            Assert.IsInstanceOf<KeyboardMouseInput>(fresh.InputSource);
        }

        [UnityTest]
        public IEnumerator InputSwitchesInventorySlots()
        {
            yield return Setup();
            PlayerRig rig = player.GetComponent<PlayerRig>();
            Assert.IsNotNull(rig.Inventory);
            rig.Inventory.HasBackpack = true;
            Assert.AreEqual(0, rig.Inventory.SelectedIndex);

            // Select slot 3 (1-indexed input: 3)
            input.Current = new PlayerInputFrame { SelectSlot = 3 };
            yield return null;
            yield return null;
            Assert.AreEqual(2, rig.Inventory.SelectedIndex);

            // Cycle next (+1) -> slot 4 (index 3)
            input.Current = new PlayerInputFrame { CycleSlot = 1 };
            yield return null;
            yield return null;
            Assert.AreEqual(3, rig.Inventory.SelectedIndex);

            // Cycle next (+1) -> wraps to slot 1 (index 0)
            input.Current = new PlayerInputFrame { CycleSlot = 1 };
            yield return null;
            yield return null;
            Assert.AreEqual(0, rig.Inventory.SelectedIndex);

            // Cycle prev (-1) -> wraps to slot 4 (index 3)
            input.Current = new PlayerInputFrame { CycleSlot = -1 };
            yield return null;
            yield return null;
            Assert.AreEqual(3, rig.Inventory.SelectedIndex);
        }
    }
}
