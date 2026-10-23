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
            Assert.AreEqual(0f, stamina.Ratio, 0.001f);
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
