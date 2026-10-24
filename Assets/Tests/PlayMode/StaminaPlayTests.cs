using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;

namespace HideNSeek.Tests
{
    public class StaminaPlayTests
    {
        private PlayerController player;
        private PlayerStamina stamina;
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
            stamina = player.GetComponent<PlayerStamina>();
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            Time.captureFramerate = 60;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator SprintingDrainsStaminaAndIsLoud()
        {
            yield return Setup();
            input.Current = new PlayerInputFrame { MoveY = 1f, Sprint = true };
            yield return Frames(60);

            Assert.AreEqual(Gait.Sprint, player.CurrentGait);
            Assert.AreEqual(80f, stamina.Pool.Current, 2f);
            Assert.AreEqual(1f, player.NoiseLevel);
        }

        [UnityTest]
        public IEnumerator WalkingMovesAtWalkSpeedIsQuietAndKeepsStamina()
        {
            yield return Setup();
            Vector3 start = player.transform.position;
            input.Current = new PlayerInputFrame { MoveY = 1f, Walk = true, Sprint = true };
            yield return Frames(60);

            float walked = Vector3.Distance(start, player.transform.position);
            Assert.AreEqual(Gait.Walk, player.CurrentGait);
            Assert.That(walked, Is.InRange(1.9f, 2.5f), "1 s from standing: about 0.5 s to get up to 2.8 m/s");
            Assert.Less(player.NoiseLevel, 0.2f);
            Assert.IsFalse(player.WasMovingRecently, "walking is silent to the oni");
            Assert.AreEqual(100f, stamina.Pool.Current, 0.01f);
        }

        [UnityTest]
        public IEnumerator EmptyStaminaBlocksSprintAndSlowsRunning()
        {
            yield return Setup();
            // Drain directly: sprinting for 6 s would run the player into a maze wall.
            stamina.Pool.Tick(6f, Gait.Sprint, stamina.Modifiers);
            Assert.AreEqual(0f, stamina.Pool.Current, 0.01f);

            input.Current = new PlayerInputFrame { MoveY = 1f, Sprint = true };
            yield return Frames(90); // tired legs take about 1 s to get going

            Vector3 before = player.transform.position;
            yield return Frames(30);
            Assert.AreEqual(Gait.Run, player.CurrentGait, "sprint falls back to run when empty");
            Assert.IsFalse(player.IsSprinting);

            Vector3 mid = player.transform.position;
            float speed = Vector3.Distance(before, mid) / 0.5f;
            Assert.That(speed, Is.InRange(2.5f, 3.1f), "a winded run drops to a walk (2.8 m/s), never slower");
        }

        [UnityTest]
        public IEnumerator JumpCostsStamina()
        {
            yield return Setup();
            yield return Frames(10);
            float before = stamina.Pool.Current;

            // isGrounded can read false for a frame, so keep pressing until a jump actually happens.
            for (int i = 0; i < 20 && stamina.Pool.Current > before - 5f; i++)
            {
                input.Current = new PlayerInputFrame { Jump = true };
                yield return null;
            }

            Assert.AreEqual(before - 15f, stamina.Pool.Current, 1.5f);
        }

        [UnityTest]
        public IEnumerator SpikeHitInjuresAndSlowsThenRoundResetClearsIt()
        {
            yield return Setup();
            PlayerPressure pressure = Object.FindObjectOfType<PlayerPressure>();
            GrayboxGame game = Object.FindObjectOfType<GrayboxGame>();

            float waited = 0f;
            while (stamina.InjuryCount == 0 && waited < 25f) // 16 s stay limit (D-041) plus the spike tick
            {
                yield return null;
                waited += Time.deltaTime;
            }

            Assert.GreaterOrEqual(stamina.InjuryCount, 1, "a spike hit should injure");
            Assert.Less(stamina.Modifiers.Multiplier(StatId.MoveSpeed), 1f);
            Assert.Less(stamina.Modifiers.Multiplier(StatId.StaminaRegen), 1f);

            game.ResetRound();
            Assert.AreEqual(0, stamina.InjuryCount);
            Assert.AreEqual(100f, stamina.Pool.Current, 0.001f);
            Assert.AreEqual(1f, stamina.Modifiers.Multiplier(StatId.MoveSpeed));
        }
    }
}
