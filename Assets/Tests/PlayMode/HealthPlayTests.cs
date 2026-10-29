using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class HealthPlayTests
    {
        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.StartDifficulty = DifficultyCatalog.Default;
            Time.captureFramerate = 0;
        }

        private static IEnumerator Load(int players)
        {
            GrayboxBootstrap.PlayerCount = players;
            GrayboxBootstrap.StartDifficulty = DifficultyCatalog.Default;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator APlayerStartsAtOneHundred()
        {
            yield return Load(1);
            PlayerHealth health = GrayboxGame.Instance.Health;
            Assert.AreEqual(100, health.MaxHealth);
            Assert.AreEqual(100, health.CurrentHealth);
            Assert.IsFalse(health.IsCritical);
        }

        [UnityTest]
        public IEnumerator ChangingMaxThenResetUsesTheNewMax()
        {
            yield return Load(1);
            PlayerHealth health = GrayboxGame.Instance.Health;
            health.MaxHealth = 999;
            health.ResetHealth();
            Assert.AreEqual(999, health.CurrentHealth);
        }

        [UnityTest]
        public IEnumerator ApplyRemovesTheEventAmountAndRemembersIt()
        {
            yield return Load(1);
            PlayerHealth health = GrayboxGame.Instance.Health;
            health.InvulnerabilitySeconds = 0f;
            bool applied = health.Apply(DamageEvent.FromContact(DamageTier.Hit, 0f, "oni", new DamageTuning()));
            Assert.IsTrue(applied);
            Assert.AreEqual(80, health.CurrentHealth);
            Assert.AreEqual(DamageTier.Hit, health.LastDamage.Tier);
        }

        [UnityTest]
        public IEnumerator DownFiresOnceAtZero()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerHealth health = game.Health;
            health.InvulnerabilitySeconds = 0f;
            Assert.IsTrue(health.TakeDamage(100, "test"));
            Assert.AreEqual(PlayerStatus.Out, game.Players[0].Status);
            Assert.IsTrue(game.RoundOver);
            Assert.IsFalse(health.TakeDamage(10, "test"), "nothing hits a player already at zero");
        }

        [UnityTest]
        public IEnumerator CriticalAtAQuarter()
        {
            yield return Load(1);
            PlayerHealth health = GrayboxGame.Instance.Health;
            health.InvulnerabilitySeconds = 0f;
            health.TakeDamage(75, "test");
            Assert.IsTrue(health.IsCritical);

            health.ResetHealth();
            health.TakeDamage(74, "test");
            Assert.IsFalse(health.IsCritical);
        }

        [UnityTest]
        public IEnumerator HealNeverRevivesAnOutPlayer()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerHealth health = game.Health;
            health.InvulnerabilitySeconds = 0f;
            health.TakeDamage(100, "test");
            Assert.AreEqual(PlayerStatus.Out, game.Players[0].Status);
            Assert.AreEqual(0, health.Heal(35));
            Assert.AreEqual(0, health.CurrentHealth);
            Assert.AreEqual(PlayerStatus.Out, game.Players[0].Status);
        }

        private static void Teleport(PlayerController player, Vector3 position)
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            cc.enabled = false;
            player.transform.position = position;
            cc.enabled = true;
        }

        [UnityTest]
        public IEnumerator AnOniTouchGrabsAndCostsAGraze()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerController player = game.Player;
            PlayerRig rig = game.Players[0];
            PlayerHealth health = game.Health;
            OniController oni = Object.FindObjectOfType<OniController>();
            Assert.NotNull(oni);

            // In front of the oni so it sees the player, as in OniChaseTests.
            Teleport(player, oni.transform.position + oni.transform.forward * 3f + new Vector3(0f, -0.9f, 0f));
            float start = Time.time;
            while (Time.time - start < 5f && !rig.Grab.IsHolding)
            {
                yield return null;
            }

            Assert.IsTrue(rig.Grab.IsHolding, "an oni touch is a grab, not a flat hit");
            int removed = health.MaxHealth - health.CurrentHealth;
            Assert.GreaterOrEqual(removed, 3, "a grab costs a graze");
            Assert.LessOrEqual(removed, 8, "the hand arrives on a body that is not running: a grab first time, costing only its own graze");
            Assert.AreEqual(DamageTier.Graze, health.LastDamage.Tier);
            Assert.AreEqual("oni", health.LastDamage.Source);
        }

        [UnityTest]
        public IEnumerator SpikesTakeFifteenPerTick()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }

            game.Player.InputSource = new ScriptedPlayerInput();
            PlayerHealth health = game.Health;
            Assert.AreEqual(15, game.Pressure.DamagePerTick);

            game.Pressure.SetSafeSeconds(0.1f);
            float start = Time.time;
            while (Time.time - start < 4f && health.CurrentHealth == health.MaxHealth)
            {
                yield return null;
            }

            Assert.AreEqual(85, health.CurrentHealth, "the first spike tick removes 15");
        }

        [UnityTest]
        public IEnumerator TheInjectorHealsThirtyFive()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig rig = game.Players[0];
            rig.Health.InvulnerabilitySeconds = 0f;
            rig.Health.TakeDamage(50, "test");
            Assert.AreEqual(50, rig.Health.CurrentHealth);

            rig.Inventory.Slots[0] = PickupType.MedicalInjector;
            rig.UseTacticalItem();
            Assert.AreEqual(85, rig.Health.CurrentHealth);
        }

        [UnityTest]
        public IEnumerator TheHeartbeatFollowsTheCriticalZone()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig rig = game.Players[0];
            RetroIndustrialCameraEffect effect = rig.Camera.GetComponent<RetroIndustrialCameraEffect>();
            Assert.NotNull(effect);
            rig.Health.InvulnerabilitySeconds = 0f;

            rig.Health.TakeDamage(74, "test");
            yield return null;
            Assert.IsFalse(effect.HeartbeatActive, "26 HP is not critical");

            rig.Health.TakeDamage(1, "test");
            yield return null;
            Assert.IsTrue(effect.HeartbeatActive, "25 HP is critical");
        }
    }
}
