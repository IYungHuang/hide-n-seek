using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class OniStaminaTests
    {
        [Test]
        public void StartsFullAndRested()
        {
            OniStamina stamina = new OniStamina();
            Assert.AreEqual(1f, stamina.Ratio, 0.001f);
            Assert.IsFalse(stamina.IsExhausted);
        }

        [Test]
        public void ChasingForEightSecondsExhaustsIt()
        {
            OniStamina stamina = new OniStamina();
            for (int i = 0; i < 79; i++)
            {
                stamina.Tick(0.1f, true);
            }

            Assert.IsFalse(stamina.IsExhausted, "7.9 s in: still running");

            for (int i = 0; i < 3; i++)
            {
                stamina.Tick(0.1f, true);
            }

            Assert.IsTrue(stamina.IsExhausted);
            // Spent at 8 s (a tick later with float sums); after that it walks and gets a little breath back.
            Assert.Less(stamina.Ratio, 0.1f / 8f + 0.001f);
        }

        [Test]
        public void ItStaysTiredUntilHalfRecovered()
        {
            OniStamina stamina = new OniStamina();
            stamina.Tick(9f, true);
            Assert.IsTrue(stamina.IsExhausted);

            for (int i = 0; i < 39; i++)
            {
                stamina.Tick(0.1f, false);
            }

            Assert.IsTrue(stamina.IsExhausted, "3.9 s of rest is not enough");

            for (int i = 0; i < 3; i++)
            {
                stamina.Tick(0.1f, false);
            }

            Assert.IsFalse(stamina.IsExhausted, "half back after about 4 s");
        }

        [Test]
        public void ASpentOniThatKeepsChasingGetsItsBreathBackAtAWalk()
        {
            OniStamina stamina = new OniStamina();
            stamina.Tick(9f, true);
            Assert.IsTrue(stamina.IsExhausted);
            for (int i = 0; i < 79; i++)
            {
                stamina.Tick(0.1f, true);
            }

            Assert.IsTrue(stamina.IsExhausted, "7.9 s walking after the player: not yet");
            for (int i = 0; i < 2; i++)
            {
                stamina.Tick(0.1f, true);
            }

            Assert.IsFalse(stamina.IsExhausted, "half back after about 8 s at a walk, half the resting rate");
            for (int i = 0; i < 39; i++)
            {
                stamina.Tick(0.1f, true);
            }

            Assert.IsFalse(stamina.IsExhausted, "then it runs again for about 4 s");
            for (int i = 0; i < 3; i++)
            {
                stamina.Tick(0.1f, true);
            }

            Assert.IsTrue(stamina.IsExhausted, "and is spent again");
        }

        [Test]
        public void EachKindCarriesItsOwnWind()
        {
            var spec = new OniStaminaSpec { MaxSeconds = 4f, WalkingRegenPerSecond = 0f, RecoverFraction = 1f };
            OniStamina stamina = new OniStamina();
            stamina.Configure(spec);
            Assert.AreEqual(1f, stamina.Ratio, 1e-4f, "starts full");
            stamina.Tick(4.1f, true);
            Assert.IsTrue(stamina.IsExhausted, "a 4 s tank runs dry in 4 s");
            stamina.Tick(10f, true);
            Assert.IsTrue(stamina.IsExhausted, "a kind that does not recover at a walk stays spent while it chases");

            foreach (OniArchetypeDefinition kind in OniArchetypeCatalog.All)
            {
                Assert.IsInstanceOf<OniStamina>(kind.Endurance?.Invoke(), kind.Id + " breathes (all three kinds today)");
            }
        }

        [Test]
        public void ATirelessKindIsAlwaysAllOut()
        {
            IEndurance machine = new Tireless();
            for (int i = 0; i < 600; i++)
            {
                machine.Tick(0.1f, Exertion.Chase);
            }

            Assert.AreEqual(1f, machine.Effort);
            Assert.IsFalse(machine.IsSpent);
        }

        [Test]
        public void TheEnduranceStepWaitsTheRestDelayBeforeRefilling()
        {
            IEndurance wind = new OniStamina();
            wind.Tick(4f, Exertion.Chase);
            Assert.AreEqual(0.5f, wind.Ratio, 1e-3f);
            Assert.AreEqual(1f, wind.Effort, 1e-3f, "half a tank is still all out");
            wind.Tick(1f, Exertion.Walk);
            Assert.AreEqual(0.5f, wind.Ratio, 1e-3f, "within the rest delay nothing comes back");
            wind.Tick(0.5f, Exertion.Walk);
            wind.Tick(1f, Exertion.Rest);
            Assert.Greater(wind.Ratio, 0.5f, "then it does");
            wind.Tick(2f, Exertion.Hold);
            Assert.Less(wind.Effort, 1f, "holding someone draws on it too");
        }

        [Test]
        public void RestingRefillsButNeverPastFull()
        {
            OniStamina stamina = new OniStamina();
            stamina.Tick(3f, true);
            Assert.AreEqual(5f / 8f, stamina.Ratio, 0.001f);
            stamina.Tick(60f, false);
            Assert.AreEqual(1f, stamina.Ratio, 0.001f);
        }

        [Test]
        public void ResetRestsItFully()
        {
            OniStamina stamina = new OniStamina();
            stamina.Tick(9f, true);
            stamina.Reset();
            Assert.IsFalse(stamina.IsExhausted);
            Assert.AreEqual(1f, stamina.Ratio, 0.001f);
        }
    }
}
