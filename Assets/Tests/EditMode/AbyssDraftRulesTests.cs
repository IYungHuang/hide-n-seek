using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class AbyssDraftRulesTests
    {
        [Test]
        public void AShutDoorLetsALittleThroughAndAPeekAllOfIt()
        {
            Assert.AreEqual(AbyssDraftRules.ShutStrength, AbyssDraftRules.Strength(0f), 1e-4f);
            Assert.AreEqual(1f, AbyssDraftRules.Strength(18.4f), 0.1f);
            Assert.AreEqual(1f, AbyssDraftRules.Strength(-AbyssDraftRules.FullOpenDegrees), 1e-4f);
            Assert.AreEqual(1f, AbyssDraftRules.Strength(90f), 1e-4f);
        }
    }
}
