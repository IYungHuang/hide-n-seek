using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    [TestFixture]
    public class OniArchetypeSpecTests
    {
        [Test]
        public void BodySpecHasSpikeAndFlashlightVulnerabilitiesByDefault()
        {
            var body = new BodySpec();
            Assert.IsTrue(body.VulnerableToFloorSpikes);
            Assert.AreEqual(0.5f, body.SpikeSlowFactor);
            Assert.AreEqual(4.0f, body.SpikeSlowDuration);

            Assert.IsTrue(body.VulnerableToFlashlightStun);
            Assert.AreEqual(2.5f, body.FlashlightStunDuration);
        }

        [Test]
        public void FutureArchetypesCanBeImmuneToSpikesOrFlashlight()
        {
            var floatingOni = new BodySpec
            {
                VulnerableToFloorSpikes = false,
                VulnerableToFlashlightStun = true
            };
            Assert.IsFalse(floatingOni.VulnerableToFloorSpikes);

            var blindGoliath = new BodySpec
            {
                VulnerableToFloorSpikes = true,
                VulnerableToFlashlightStun = false
            };
            Assert.IsFalse(blindGoliath.VulnerableToFlashlightStun);
        }
    }
}
